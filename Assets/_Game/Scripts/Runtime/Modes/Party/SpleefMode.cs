using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Spleef with cars: a configurable floor hanging in the sky, each cell two car lengths
    /// across. A cell a car has driven off crumbles (it flashes) and is gone two seconds later (sooner with every ring
    /// the floor has lost); one a car sits on too
    /// long goes the same way. Fall through and you are out; the last car on the floor scores.
    /// A few inner cells are launchers (<see cref="LauncherLabel"/>): drive onto one and the car is dropped in from
    /// above some other solid cell, the launcher gone behind it.
    /// The host decides the cells (<see cref="PartyModeNet"/>), every machine draws them and takes the gone ones out
    /// of its physics.
    /// </summary>
    public partial class SpleefMode : GameMode
    {
        [Header("Floor")]
        [SerializeField] Vector3 center = new(-500f, 300f, 400f);
        [Tooltip("Maximum arena width; the round uses a smaller floor for smaller rooms.")]
        [SerializeField, Min(9)] int cellsPerSide = 25;
        int activeSide;
        public int ArenaSide => activeSide > 0 ? activeSide : cellsPerSide;
        [Tooltip("Two car lengths (a car is about 4 m).")]
        [SerializeField] float cellSize = 8f;
        [SerializeField] float cellThickness = 1f;

        [Header("Rules")]
        [Tooltip("Seconds from a car leaving a cell until the cell is gone.")]
        [SerializeField] float crumbleTime = 2f;
        [Tooltip("Share of the crumble time left once every ring has closed: the floor goes faster as it shrinks.")]
        [SerializeField, Range(0.3f, 1f)] float finalCrumbleShare = 0.6f;
        [Tooltip("A car parked on one cell this long crumbles it too.")]
        [SerializeField] float campTime = 3f;
        [SerializeField] float fallDepth = 8f;

        [Header("Sudden death")]
        [Tooltip("Playing seconds before the outermost ring starts collapsing. Countdown does not count.")]
        [SerializeField, Min(1f)] float firstShrinkAfter = 35f;
        [SerializeField, Min(1f)] float shrinkInterval = 8f;
        [Tooltip("Warning time before a closing ring loses collision.")]
        [SerializeField, Min(1f)] float shrinkWarning = 4f;
        [SerializeField, Min(3)] int minimumSafeSide = 5;

        // Launchers: the cell label that marks one (plain cells carry 0), the share of the inner floor they take,
        // how far at least the car goes (in cells), how high above the landing cell it is dropped, the time a car
        // cannot be flung again, and the fling's hit effect.
        public const int LauncherLabel = 1;
        const float LauncherShare = 0.08f;
        const int LauncherMinimumHop = 3;
        const float LauncherDropHeight = 4f;
        const float LauncherCooldown = 1.5f;
        const float LauncherHitImpact = 12f;
        const float LauncherZapSize = 3f;
        const float ChaosCrackWarning = 1f;

        // Bots by a hole: the speed they keep beside one, and the look at where the car is really going.
        const float BotNearHoleSpeed = 7f;
        const float BotSlideMinimumSpeed = 4f;
        const float BotSlideLook = 0.7f;

        readonly List<NetworkPlayer> alive = new();
        readonly Dictionary<NetworkPlayer, int> standingOn = new();
        readonly Dictionary<NetworkPlayer, double> standingSince = new();
        readonly Dictionary<int, double> crumbleAt = new();
        readonly List<int> expiredCells = new();
        readonly Dictionary<NetworkPlayer, float> botRethink = new();
        readonly Dictionary<NetworkPlayer, float> aliveFor = new(); // seconds each car stayed on the floor (for the match's titles)
        readonly Dictionary<NetworkPlayer, double> flungAt = new(); // server time each car was last flung by a launcher
        readonly List<int> landingCells = new();
        int startingPlayers;
        int closingRings;

        Transform root;
        GameObject[] cellObjects;
        SpleefFloorView floorView;

        public override string DisplayName => "ÇÖKEN ZEMİN";
        public override ChaosKind Chaos => ChaosKind.Crack;

        // The floor's top: through a hole a drone would aim at the cells that fell (or the crystal cave's lower floor).
        public override bool ChaosAimHeight(out float y)
        {
            y = center.y;
            return true;
        }
        public override string Instructions => TwoFloors ? CrystalInstructions : ArenaName + ": Geçtiğin kareler 2 saniyede çöker, zemin daraldıkça daha da hızlı! Parlayan halkalı kareler seni zeminin başka bir yerine fırlatır. Zemin dıştan daralır; son kalan kazanır. Süre biterse beraberlik." + GreenhouseHint + (Arena == OperaArena ? OperaTip : string.Empty);
        public override bool IsRoundOver =>
            TimeRemaining <= 0f || alive.Count == 0 || (startingPlayers > 1 && alive.Count == 1 && Supported(alive[0]));

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, seconds) in aliveFor)
                if (p && seconds > 0f) yield return ("Hayatta Kalan", "saniye", p, seconds);
        }

        float Half => ArenaSide * cellSize * 0.5f;
        int CellCount => ArenaSide * ArenaSide;
        int MaximumClosingRings => Arena == PuzzleArena ? PuzzleClosingRings : Mathf.Max(0, (ArenaSide - Mathf.Max(3, minimumSafeSide)) / 2);
        float Elapsed => roundTimeLimit - TimeRemaining;
        float NextShrinkAt => firstShrinkAfter + closingRings * Mathf.Max(1f, shrinkInterval);

        // A driven-over cell goes quicker with every ring that has closed: the end game is not a slow tiptoe to the bell.
        float CrumbleTimeNow => crumbleTime * Mathf.Lerp(1f, finalCrumbleShare,
            MaximumClosingRings > 0 ? closingRings / (float)MaximumClosingRings : 0f);

        // Do not award a falling last car a win while another falling car has just crossed the kill plane.
        bool Supported(NetworkPlayer player)
        {
            if (!player || !player.IsInWorld || player.TeleportPending || !player.Car || player.Car.GroundedWheelCount == 0) return false;
            int cell = CellAt(player.transform.position);
            var net = PartyModeNet.Instance;
            return GreenhouseOnPlanter(player) || (cell >= 0 && net && PartyModeNet.StateOf(net.Cell(cell)) != PartyModeNet.Gone);
        }

        protected override bool BuildsMap => true;
        protected override void BuildMap() => BuildFloor();

        public override void PrepareRound()
        {
            int count = NetworkPlayer.All.Count(p => p);
            int desired = Arena == PuzzleArena ? PuzzleSide : count <= 4 ? 13 : count <= 8 ? 17 : count <= 12 ? 21 : 25;
            // Keep the centre on a tile, including when an inspector override is even.
            SetArenaSide(Mathf.Min(desired, (Mathf.Max(9, cellsPerSide) - 1) | 1));
        }

        void SetArenaSide(int side)
        {
            if (ArenaSide == side) return;
            bool rebuild = MapShown;
            if (rebuild) ClearMap();
            activeSide = side;
            if (rebuild) BuildFloor();
        }

        float ClosingTimeLeft(float elapsed)
        {
            if (elapsed < firstShrinkAfter || MaximumClosingRings == 0) return 0f;
            int ring = Mathf.FloorToInt((elapsed - firstShrinkAfter) / Mathf.Max(1f, shrinkInterval));
            return ring < MaximumClosingRings
                ? Mathf.Max(0f, firstShrinkAfter + ring * Mathf.Max(1f, shrinkInterval) + shrinkWarning - elapsed) : 0f;
        }

        int PreviewRing(float elapsed)
        {
            int ring = elapsed < firstShrinkAfter ? 0
                : Mathf.FloorToInt((elapsed - firstShrinkAfter) / Mathf.Max(1f, shrinkInterval)) + 1;
            float left = firstShrinkAfter + ring * Mathf.Max(1f, shrinkInterval) - elapsed;
            return ring < MaximumClosingRings && left > 0f && left <= 3f ? ring : -1;
        }

        protected override void ClearMap()
        {
            DisposeScenery();
            floorView?.Dispose();
            floorView = null;
            if (root)
            {
                root.gameObject.SetActive(false);
                Destroy(root.gameObject);
            }
            root = null;
            cellObjects = null; // Update waits for a floor again
        }

        // ================= Floor (every machine) =================

        void BuildFloor()
        {
            root = ArenaKit.Root("SpleefArena");
            cellObjects = new GameObject[TotalCells];
            for (int z = 0; z < ArenaSide; z++)
            for (int x = 0; x < ArenaSide; x++)
            {
                int i = z * ArenaSide + x;
                var cell = ArenaKit.Box(root, $"Cell_{x}_{z}", CellCenter(i) - Vector3.up * cellThickness * 0.5f,
                    new Vector3(cellSize - 0.08f, cellThickness, cellSize - 0.08f), CellColor(x, z), CellTurn(x, z), art: CellArt);
                if (Arena == PuzzleArena) PuzzleDressCell(cell, x, z);
                cellObjects[i] = cell;
            }
            BuildScenery();
            floorView = new SpleefFloorView(cellObjects, CellCount, TwoFloors ? ArenaKit.Lit(CrystalA) : null);
        }

        public Vector3 CellCenter(int index)
        {
            if (TwoFloors && index >= CellCount) return CrystalLowerCellCenter(index);
            int x = index % ArenaSide, z = index / ArenaSide;
            return center + new Vector3((x + 0.5f) * cellSize - Half, 0f, (z + 0.5f) * cellSize - Half);
        }

        /// <summary>A replicated cell that is a launcher: still solid, and carrying the launcher label.</summary>
        public static bool IsLauncher(byte cell) =>
            PartyModeNet.StateOf(cell) == PartyModeNet.Solid && PartyModeNet.LabelOf(cell) == LauncherLabel;

        /// <summary>The floor cell under a point (-1 off the floor).</summary>
        public int CellAt(Vector3 position)
        {
            if (CrystalAtLowerFloor(position)) return CrystalLowerCellAt(position);
            Vector3 local = position - center;
            int x = Mathf.FloorToInt((local.x + Half) / cellSize);
            int z = Mathf.FloorToInt((local.z + Half) / cellSize);
            if (x < 0 || z < 0 || x >= ArenaSide || z >= ArenaSide) return -1;
            return z * ArenaSide + x;
        }

        void Update()
        {
            if (cellObjects == null) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool current = net && gm && gm.IsSpawned && gm.Mode == this &&
                (gm.State == GameState.Countdown || gm.State == GameState.Playing || gm.State == GameState.RoundEnd || gm.State == GameState.MatchEnd);
            // The host fixes the width before spawning. Clients follow its replicated cell count,
            // never their changing local roster (disconnects must not resize a live arena).
            if (current && net.CellCount > 0 && net.CellCount != TotalCells)
            {
                int side = SideForCells(net.CellCount);
                if (side >= 9) SetArenaSide(side);
            }
            bool mine = current && net.CellCount == TotalCells;
            var camera = Camera.main;
            floorView?.Draw(net, mine, mine && gm.State == GameState.Playing,
                camera ? camera.transform.position : center,
                mine && gm.State == GameState.Playing ? PreviewRing(roundTimeLimit - gm.RoundTimeRemaining) : -1);
        }

        // ================= Round (host) =================

        public override Pose GetSpawnPose(int slot)
        {
            if (IsGreenhouse) return GreenhouseSpawn(slot);
            if (Arena == OperaArena) return OperaSpawnPose(slot);
            if (Arena == PuzzleArena) return PuzzleSpawnPose(slot);
            // Rank participants rather than dividing slot IDs: disconnected slots must not leave a gap in the ring.
            var players = NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot).ToList();
            int count = Mathf.Max(1, players.Count);
            int rank = players.FindIndex(p => p.Slot == slot);
            if (rank < 0) rank = 0;
            float angle = rank / (float)count * Mathf.PI * 2f;
            float radius = count == 1 ? 0f : Mathf.Min(3.5f, (ArenaSide - 3) * 0.5f);
            int middle = ArenaSide / 2;
            int x = Mathf.Clamp(middle + Mathf.RoundToInt(Mathf.Sin(angle) * radius), 1, ArenaSide - 2);
            int z = Mathf.Clamp(middle + Mathf.RoundToInt(Mathf.Cos(angle) * radius), 1, ArenaSide - 2);
            Vector3 position = CellCenter(z * ArenaSide + x) + Vector3.up * 0.6f;
            return new Pose(position, ArenaKit.Flat(center - position));
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            alive.Clear();
            alive.AddRange(players);
            startingPlayers = players.Count;
            closingRings = 0;
            standingOn.Clear();
            standingSince.Clear();
            crumbleAt.Clear();
            aliveFor.Clear();
            flungAt.Clear();
            botRoutes.Clear();
            botRethink.Clear();
            var net = PartyModeNet.Instance;
            if (!net) return;
            CrystalBeginRound();
            net.ResetCells(TotalCells);
            CarveFloor(net);
            if (Arena == OperaArena) OperaBeginRound();
            PlaceLaunchers(net, players);
            if (Arena == PuzzleArena) PuzzleClearBridgeLaunchers(net);
        }

        // Host: scatter the launchers over the inner floor, clear of the edge ring and of every car's start cell
        // and its neighbours (nobody is flung before the countdown is over).
        void PlaceLaunchers(PartyModeNet net, IReadOnlyList<NetworkPlayer> players)
        {
            if (!net.IsServer) return;
            var starts = new List<int>();
            foreach (var p in players)
                if (p) starts.Add(CellAt(GetSpawnPose(p.Slot).position));
            var candidates = new List<int>();
            for (int i = 0; i < CellCount; i++)
            {
                if (RingOf(i) < 1 || PartyModeNet.StateOf(net.Cell(i)) != PartyModeNet.Solid) continue;
                int x = i % ArenaSide, z = i / ArenaSide;
                bool nearStart = false;
                foreach (int s in starts)
                    if (s >= 0 && Mathf.Abs(s % ArenaSide - x) <= 1 && Mathf.Abs(s / ArenaSide - z) <= 1)
                    {
                        nearStart = true;
                        break;
                    }
                if (!nearStart) candidates.Add(i);
            }
            int count = Mathf.RoundToInt(candidates.Count * LauncherShare);
            for (int n = 0; n < count; n++)
            {
                int k = Random.Range(n, candidates.Count);
                (candidates[n], candidates[k]) = (candidates[k], candidates[n]);
                net.SetCell(candidates[n], PartyModeNet.MakeCell(PartyModeNet.Solid, LauncherLabel));
            }
            Debug.Log($"[CarParty] Spleef: {count} launcher cells on a {ArenaSide}x{ArenaSide} floor");
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var net = PartyModeNet.Instance;
            if (!net) return;
            double now = net.ServerNow;

            for (int n = alive.Count - 1; n >= 0; n--)
            {
                var p = alive[n];
                if (!p)
                {
                    alive.RemoveAt(n);
                    continue;
                }
                if (Fell(p, KillPlaneY))
                {
                    p.SetInWorld(false);
                    alive.RemoveAt(n);
                    continue;
                }
                aliveFor[p] = aliveFor.GetValueOrDefault(p) + deltaTime;
                int cell = CellAt(p.transform.position);
                standingOn.TryGetValue(p, out int previous);
                bool known = standingOn.ContainsKey(p);
                if (!known || cell != previous)
                {
                    // Off a cell: it starts to go.
                    if (known && previous >= 0) Crumble(previous, now);
                    standingOn[p] = cell;
                    standingSince[p] = now; // a launcher counts as moving too: the camp clock starts over
                    if (cell >= 0 && IsLauncher(net.Cell(cell))
                        && (!flungAt.TryGetValue(p, out double lastFling) || now - lastFling >= LauncherCooldown))
                        Fling(p, cell, net, now);
                }
                else if (cell >= 0 && now - standingSince[p] > CampTimeAt(cell) * SunbeamShare(cell))
                {
                    // Parked: the cell under it goes too.
                    Crumble(cell, now);
                    standingSince[p] = now;
                }
            }

            GreenhouseTick(net, now);

            while (closingRings < MaximumClosingRings && Elapsed >= NextShrinkAt)
            {
                for (int i = 0; i < CellCount; i++)
                    if (RingOf(i) == closingRings) Crumble(i, now, shrinkWarning);
                closingRings++;
            }

            CrystalCloseLowerRings(now);
            if (Arena == OperaArena) OperaTick(net, now);

            expiredCells.Clear();
            foreach (var pair in crumbleAt)
                if (now >= pair.Value) expiredCells.Add(pair.Key);
            foreach (int i in expiredCells) Collapse(i, net);
        }

        // The cell is gone, now: collision off everywhere, its warning (if any) over.
        void Collapse(int index, PartyModeNet net)
        {
            crumbleAt.Remove(index);
            net.SetCell(index, PartyModeNet.MakeCell(PartyModeNet.Gone, 0));
        }

        // A car onto a launcher: a zap and a knock at the launcher, the car dropped in from above a solid cell
        // elsewhere on the floor (a blast upward lands anywhere; a teleport lands where it should), the launcher
        // spent - gone at once, no warning.
        void Fling(NetworkPlayer p, int launcher, PartyModeNet net, double now)
        {
            int target = PickLandingCell(launcher, net);
            if (target < 0) return; // nowhere to land: an ordinary cell for now
            flungAt[p] = now;
            p.PlayHitEverywhere(p.transform.position, LauncherHitImpact);
            net.Splash(PartyModeNet.SplashZap, CellCenter(launcher), LauncherZapSize);
            p.Teleport(CellCenter(target) + Vector3.up * LauncherDropHeight, p.transform.rotation);
            Collapse(launcher, net);
            Debug.Log($"[CarParty] Spleef: launcher {launcher} flung {p.DisplayName} to cell {target}");
        }

        // A random solid cell (never another launcher) at least LauncherMinimumHop cells away, -1 if there is none.
        int PickLandingCell(int launcher, PartyModeNet net)
        {
            landingCells.Clear();
            int lx = launcher % ArenaSide, lz = launcher / ArenaSide;
            for (int i = 0; i < CellCount; i++)
            {
                byte cell = net.Cell(i);
                if (PartyModeNet.StateOf(cell) != PartyModeNet.Solid || PartyModeNet.LabelOf(cell) == LauncherLabel) continue;
                if (Mathf.Max(Mathf.Abs(i % ArenaSide - lx), Mathf.Abs(i / ArenaSide - lz)) < LauncherMinimumHop) continue;
                landingCells.Add(i);
            }
            return landingCells.Count > 0 ? landingCells[Random.Range(0, landingCells.Count)] : -1;
        }

        int RingOf(int index)
        {
            int x = index % ArenaSide, z = index / ArenaSide;
            return Mathf.Min(Mathf.Min(x, z), Mathf.Min(ArenaSide - 1 - x, ArenaSide - 1 - z));
        }

        // A drone's charge: the cell under it and the four beside it, on a short warning.
        public override void ChaosCrack(Vector3 at)
        {
            var net = PartyModeNet.Instance;
            int cell = CellAt(at);
            if (!net || cell < 0) return;
            double now = net.ServerNow;
            Crumble(cell, now, ChaosCrackWarning);
            if (cell >= CellCount) return; // the lower floor of the crystal cave: that cell alone
            int x = cell % ArenaSide, z = cell / ArenaSide;
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = x + dx, nz = z + dz;
                if (nx >= 0 && nz >= 0 && nx < ArenaSide && nz < ArenaSide) Crumble(nz * ArenaSide + nx, now, ChaosCrackWarning);
            }
        }

        void Crumble(int index, double now, float warning = -1f)
        {
            if (crumbleAt.ContainsKey(index)) return;
            var net = PartyModeNet.Instance;
            if (PartyModeNet.StateOf(net.Cell(index)) != PartyModeNet.Solid) return;
            double deadline = now + (warning > 0f ? warning : CrumbleTimeAt(index) * SunbeamShare(index));
            crumbleAt[index] = deadline;
            net.WarnCell(index, deadline);
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            alive.Remove(player);
            standingOn.Remove(player);
            standingSince.Remove(player);
            flungAt.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            crumbleAt.Clear();
            // Preserve the final board during results. BeginRound restores it before play resumes.
            // Multiple survivors at the hard deadline draw; an unsupported last car is still falling, not a winner.
            return alive.Count == 1 && Supported(alive[0]) ? new List<NetworkPlayer> { alive[0] } : new List<NetworkPlayer>();
        }

        // ================= The HUD as data (every machine, replicated state only; task M-03) =================
        // Standing is being in the world; when each car fell is noted here. The rings' closing follows the round's
        // clock alike on every machine (the host's own count while no round runs, as the tests drive it).

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudFell = new();
        int hudPreview = -1;

        public override HudArchetype HudLayout => HudArchetype.Elimination;

        // Seconds into the round: the host's own count (it runs the rings), a client's from the shared clock.
        float HudElapsed
        {
            get
            {
                var gm = GameManager.Instance;
                bool client = gm && gm.IsSpawned && !gm.IsServer && gm.Mode == this && gm.State == GameState.Playing;
                return client ? roundTimeLimit - gm.RoundTimeRemaining : Elapsed;
            }
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            hudFell.Clear();
            hud.ObserveFalls(hudFell);
            if (!quiet) RaceHudKit.RaiseFalls(hudFell);
            // The next ring marked: once, in the middle.
            int preview = MaximumClosingRings > 0 ? PreviewRing(HudElapsed) : -1;
            if (preview >= 0 && preview != hudPreview && !quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.spleef.shrink.big"), new HudText("hud.spleef.shrink.sub")));
            hudPreview = preview;
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (player) hud.EliminationRow(ref entry);
            return entry;
        }

        // Up top: how many still stand, and the floor's next squeeze - the ring collapsing now, or the next one's countdown.
        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = "map.spleef." + Arena;
            into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.derby.left", Value = RaceHudKit.Standing, Team = -1 });
            if (MaximumClosingRings == 0) return;
            float elapsed = HudElapsed;
            float collapsing = ClosingTimeLeft(elapsed);
            int closed = elapsed < firstShrinkAfter ? 0 : Mathf.FloorToInt((elapsed - firstShrinkAfter) / Mathf.Max(1f, shrinkInterval)) + 1;
            if (collapsing > 0f) into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.spleef.collapse", collapsing));
            else if (closed < MaximumClosingRings)
                into.Chips.Add(new HudChip(HudChipKind.Event, "hud.spleef.shrink", Mathf.Max(0f, firstShrinkAfter + closed * Mathf.Max(1f, shrinkInterval) - elapsed)));
            else into.Chips.Add(new HudChip(HudChipKind.Event, "hud.spleef.final"));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into) => hud.EliminationPlate(local, into);

        // The opera's chandelier while it falls; the ring collapsing under the cars.
        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            if (Arena == OperaArena && OperaCenterKeys(out float chandelier)) return (new HudText("hud.spleef.chandelier"), new HudText("hud.spleef.chandelier.sub", Mathf.Ceil(chandelier)));
            if (MaximumClosingRings == 0) return default;
            float left = ClosingTimeLeft(HudElapsed);
            return left > 0f ? (new HudText("hud.spleef.collapse.big"), new HudText("hud.spleef.collapse.sub", Mathf.Ceil(left))) : default;
        }

        // Bots: a route over solid ground - breadth-first over the cells, never through a warning or gone one, and
        // round the launchers unless there is no other way - to a
        // solid cell a few cells away, the middle preferred and the other cars and the next ring to close avoided; the next cells of it are the
        // way. Replanned every second or so, and at once when the way ahead starts to crumble.
        // No map of the arena for bots: the floor falls away as it goes.
        public override bool BotsUseGrid => false;

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var net = PartyModeNet.Instance;
            if (!net || !alive.Contains(bot)) return BotGoal.None;
            int here = CellAt(bot.transform.position);
            if (CrystalAtLowerFloor(bot.transform.position)) return CrystalLowerBotGoal(bot, here, net);
            if (here < 0) return BotGoal.DriveTo(center, 8f);
            if (BotSlidingOff(bot, here, net, out var back)) return back;
            // The cells already driven over are crumbling behind it: off the route first, then is the rest still good?
            botRoutes.TryGetValue(bot, out var route);
            int at = route != null ? route.IndexOf(here) : -1;
            if (at >= 0) route.RemoveRange(0, at + 1);
            bool broken = route == null || route.Count == 0 || Time.time > botRethink.GetValueOrDefault(bot)
                          || route.Any(i => PartyModeNet.StateOf(net.Cell(i)) != PartyModeNet.Solid);
            if (broken)
            {
                route = PlanRoute(here, net, bot);
                botRoutes[bot] = route;
                botRethink[bot] = Time.time + Random.Range(0.8f, 1.4f);
            }
            if (route.Count == 0) return BotGoal.DriveTo(CellCenter(here), 4f); // boxed in: keep rolling on the spot
            // Two cells ahead only where the way runs straight on: across a bend the line to it cuts the corner cell,
            // which may already be gone.
            bool straight = route.Count > 1 && route[1] - route[0] == route[0] - here;
            Vector3 next = CellCenter(route[straight ? 1 : 0]);
            return BotGoal.DriveTo(next, BotRouteSpeed(here, route, straight, net));
        }

        // How fast along the route: slower with a hole beside the cell it is on or the next one, where the car has to
        // be able to turn without sliding off.
        float BotRouteSpeed(int here, List<int> route, bool straight, PartyModeNet net)
        {
            float speed = straight && route.Count > 2 ? 12f : 9f;
            return NearHole(here, net) || NearHole(route[0], net) ? Mathf.Min(speed, BotNearHoleSpeed) : speed;
        }

        // Where the car is really going (a car sliding through a bend is not going where it points, which is all the
        // driver's look ahead sees): about to go into a hole, it comes back to the middle of its cell, slowly.
        bool BotSlidingOff(NetworkPlayer bot, int here, PartyModeNet net, out BotGoal goal)
        {
            goal = BotGoal.None;
            var body = bot.Car ? bot.Car.Body : null;
            if (!body || PartyModeNet.StateOf(net.Cell(here)) == PartyModeNet.Gone) return false;
            Vector3 velocity = Flat(body.linearVelocity);
            if (velocity.sqrMagnitude < BotSlideMinimumSpeed * BotSlideMinimumSpeed) return false;
            int ahead = CellAt(bot.transform.position + velocity * BotSlideLook);
            if (ahead == here || (ahead >= 0 && PartyModeNet.StateOf(net.Cell(ahead)) != PartyModeNet.Gone)) return false;
            goal = BotGoal.DriveTo(CellCenter(here), 4f);
            return true;
        }

        // A hole (or the floor's end) right beside this cell, on whichever floor it is.
        bool NearHole(int cell, PartyModeNet net)
        {
            int first = TwoFloors && cell >= CellCount ? CellCount : 0;
            int side = first > 0 ? CrystalLowerSide : ArenaSide;
            int x = (cell - first) % side, z = (cell - first) / side;
            return x == 0 || z == 0 || x == side - 1 || z == side - 1
                   || PartyModeNet.StateOf(net.Cell(cell - 1)) == PartyModeNet.Gone
                   || PartyModeNet.StateOf(net.Cell(cell + 1)) == PartyModeNet.Gone
                   || PartyModeNet.StateOf(net.Cell(cell - side)) == PartyModeNet.Gone
                   || PartyModeNet.StateOf(net.Cell(cell + side)) == PartyModeNet.Gone;
        }

        readonly Dictionary<NetworkPlayer, List<int>> botRoutes = new();

        // Launchers are no part of a bot's way (a fling is a gamble); only a bot cornered by them takes one.
        List<int> PlanRoute(int start, PartyModeNet net, NetworkPlayer bot)
        {
            // A worthwhile way that keeps a cell clear of every hole first; along the holes only when there is none.
            var route = PlanRoute(start, net, bot, avoidLaunchers: true, avoidHoles: true);
            if (route.Count >= 3) return route;
            route = PlanRoute(start, net, bot, avoidLaunchers: true, avoidHoles: false);
            return route.Count > 0 ? route : PlanRoute(start, net, bot, avoidLaunchers: false, avoidHoles: false);
        }

        List<int> PlanRoute(int start, PartyModeNet net, NetworkPlayer bot, bool avoidLaunchers, bool avoidHoles)
        {
            int n = CellCount;
            var from = new int[n];
            var depth = new int[n];
            for (int i = 0; i < n; i++) depth[i] = -1;
            var queue = new Queue<int>();
            queue.Enqueue(start);
            depth[start] = 0;
            from[start] = -1;
            int goal = -1;
            float bestScore = float.MinValue;
            var others = alive.Where(p => p && p != bot).Select(p => p.transform.position).ToList();
            // The bold ones play to cut: a crumbling trail across the nearest rival's way to the middle (where it will
            // want to go) leaves it less floor.
            float bold = Aggression(bot);
            Vector3 me = bot.transform.position;
            Vector3? prey = bold > 0.5f ? others.Where(o => Vector3.Distance(Flat(o), Flat(me)) < 20f)
                .OrderBy(o => Vector3.Distance(Flat(o), Flat(me))).Select(o => (Vector3?)o).FirstOrDefault() : null;
            // The next ring to close, once it is close to going: its cells are no place to head for.
            int closingSoon = closingRings < MaximumClosingRings && NextShrinkAt - Elapsed < 6f ? closingRings : -1;
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                // Any reachable cell will do (a bot hemmed in by holes must still leave the cell it is on, or it is
                // camping and that cell goes), but one a few cells away is far better.
                if (depth[c] >= 1)
                {
                    Vector3 middle = CellCenter(c);
                    float score = -Vector3.Distance(Flat(middle), Flat(center)) * 0.3f - depth[c] * 0.5f + Random.value * 2f;
                    if (prey is Vector3 rival && DistanceToSegment(Flat(middle), Flat(rival), Flat(center)) < 5f) score += 6f * bold;
                    if (depth[c] >= 3) score += 20f;
                    if (RingOf(c) <= closingSoon) score -= 12f;
                    if (Arena == PuzzleArena) score += PuzzleRouteBonus(c, start, net, bold, others);
                    foreach (var o in others) score -= Mathf.Max(0f, 16f - Vector3.Distance(Flat(o), Flat(middle))) * 0.4f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        goal = c;
                    }
                }
                if (depth[c] >= 9) continue;
                int x = c % ArenaSide, z = c / ArenaSide;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), nz = z + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || nz < 0 || nx >= ArenaSide || nz >= ArenaSide) continue;
                    int next = nz * ArenaSide + nx;
                    byte state = net.Cell(next);
                    if (depth[next] >= 0 || PartyModeNet.StateOf(state) != PartyModeNet.Solid) continue;
                    if (avoidLaunchers && IsLauncher(state)) continue;
                    // A bridge has holes beside it by nature, and is the only way across.
                    if (avoidHoles && NearHole(next, net) && !(Arena == PuzzleArena && PuzzleOnBridge(nx, nz))) continue;
                    depth[next] = depth[c] + 1;
                    from[next] = c;
                    queue.Enqueue(next);
                }
            }
            var route = new List<int>();
            for (int c = goal; c >= 0 && c != start; c = from[c]) route.Add(c);
            route.Reverse();
            return route;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        public override string DescribeForPlayer(NetworkPlayer player) =>
            CrystalAtLowerFloor(player.transform.position) && player.IsInWorld ? CrystalLowerHint : player.IsInWorld ? "Hep hareket et: geçtiğin ve üstünde beklediğin kareler çöker!" : "Düştün! Diğerlerini izle.";
    }
}

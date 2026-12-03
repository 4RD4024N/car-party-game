using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using CarParty.Localization;

namespace CarParty.Modes
{
    /// <summary>Collapsing-floor mode: driven-over cells crumble and go two seconds later (sooner per lost ring), launchers drop a car onto another cell, last car on the floor scores. Host decides the cells (<see cref="PartyModeNet"/>)</summary>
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

        // launcher label (plain cells carry 0), share of the inner floor, minimum hop in cells, drop height, fling cooldown, hit effect
        public const int LauncherLabel = 1;
        const float LauncherShare = 0.08f;
        const int LauncherMinimumHop = 3;
        const float LauncherDropHeight = 4f;
        const float LauncherCooldown = 1.5f;
        const float LauncherHitImpact = 12f;
        const float LauncherZapSize = 3f;
        const float ChaosCrackWarning = 1f;

        // bots by a hole: speed kept beside one, and the look at the real heading
        const float BotNearHoleSpeed = 7f;
        const float BotSlideMinimumSpeed = 4f;
        const float BotSlideLook = 0.7f;

        readonly List<NetworkPlayer> alive = new();
        readonly Dictionary<NetworkPlayer, int> standingOn = new();
        readonly Dictionary<NetworkPlayer, double> standingSince = new();
        readonly Dictionary<int, double> crumbleAt = new();
        readonly List<int> expiredCells = new();
        readonly Dictionary<NetworkPlayer, float> botRethink = new();
        readonly Dictionary<NetworkPlayer, float> aliveFor = new();
        readonly Dictionary<NetworkPlayer, double> flungAt = new();
        readonly List<int> landingCells = new();
        int startingPlayers;
        int closingRings;

        Transform root;
        GameObject[] cellObjects;
        SpleefFloorView floorView;

        public override string DisplayName => Loc.T("mode.spleef.name");
        public override ChaosKind Chaos => ChaosKind.Crack;

        // floor's top: through a hole a drone aims at the cells that fell (or the crystal lower floor)
        public override bool ChaosAimHeight(out float y)
        {
            y = center.y;
            return true;
        }
        public override string Instructions => TwoFloors ? Loc.T("mode.spleef.rules.crystal")
            : Loc.T("mode.spleef.rules") + GreenhouseHint + (Arena == OperaArena ? " " + Loc.T("mode.spleef.tip.opera") : string.Empty);
        public override bool IsRoundOver =>
            TimeRemaining <= 0f || alive.Count == 0 || (startingPlayers > 1 && alive.Count == 1 && Supported(alive[0]));

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, seconds) in aliveFor)
                if (p && seconds > 0f) yield return ("feat.spleef.alive", "featunit.spleef.alive", p, seconds);
        }

        float Half => ArenaSide * cellSize * 0.5f;
        int CellCount => ArenaSide * ArenaSide;
        int MaximumClosingRings => Arena == PuzzleArena ? PuzzleClosingRings : Mathf.Max(0, (ArenaSide - Mathf.Max(3, minimumSafeSide)) / 2);
        float Elapsed => roundTimeLimit - TimeRemaining;
        float NextShrinkAt => firstShrinkAfter + closingRings * Mathf.Max(1f, shrinkInterval);

        // a driven-over cell goes quicker with each closed ring, so the end game is no tiptoe
        float CrumbleTimeNow => crumbleTime * Mathf.Lerp(1f, finalCrumbleShare,
            MaximumClosingRings > 0 ? closingRings / (float)MaximumClosingRings : 0f);

        // no win for a falling last car while another has just crossed the kill plane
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
            cellObjects = null;
        }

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

        public static bool IsLauncher(byte cell) =>
            PartyModeNet.StateOf(cell) == PartyModeNet.Solid && PartyModeNet.LabelOf(cell) == LauncherLabel;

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
            // host fixes the width before spawning; clients follow the replicated count (disconnects must not resize a live arena)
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

        public override Pose GetSpawnPose(int slot)
        {
            if (IsGreenhouse) return GreenhouseSpawn(slot);
            if (Arena == OperaArena) return OperaSpawnPose(slot);
            if (Arena == PuzzleArena) return PuzzleSpawnPose(slot);
            // rank participants, not slot IDs: disconnected slots must not leave a gap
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

        // scatter launchers over the inner floor, clear of the edge ring and every start cell and its neighbours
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
                    if (known && previous >= 0) Crumble(previous, now);
                    standingOn[p] = cell;
                    standingSince[p] = now;  // launcher counts as moving too
                    if (cell >= 0 && IsLauncher(net.Cell(cell))
                        && (!flungAt.TryGetValue(p, out double lastFling) || now - lastFling >= LauncherCooldown))
                        Fling(p, cell, net, now);
                }
                else if (cell >= 0 && now - standingSince[p] > CampTimeAt(cell) * SunbeamShare(cell))
                {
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

        void Collapse(int index, PartyModeNet net)
        {
            crumbleAt.Remove(index);
            net.SetCell(index, PartyModeNet.MakeCell(PartyModeNet.Gone, 0));
        }

        // car onto a launcher: zap and knock, car dropped in above another solid cell, launcher spent at once
        void Fling(NetworkPlayer p, int launcher, PartyModeNet net, double now)
        {
            int target = PickLandingCell(launcher, net);
            if (target < 0) return;
            flungAt[p] = now;
            p.PlayHitEverywhere(p.transform.position, LauncherHitImpact);
            net.Splash(PartyModeNet.SplashZap, CellCenter(launcher), LauncherZapSize);
            p.Teleport(CellCenter(target) + Vector3.up * LauncherDropHeight, p.transform.rotation);
            Collapse(launcher, net);
            Debug.Log($"[CarParty] Spleef: launcher {launcher} flung {p.DisplayName} to cell {target}");
        }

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

        // drone charge: the cell under it and the four beside
        public override void ChaosCrack(Vector3 at)
        {
            var net = PartyModeNet.Instance;
            int cell = CellAt(at);
            if (!net || cell < 0) return;
            double now = net.ServerNow;
            Crumble(cell, now, ChaosCrackWarning);
            if (cell >= CellCount) return;  // crystal cave lower floor: that cell alone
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
            // keep the final board during results; BeginRound restores it
            // several survivors at the hard deadline draw; an unsupported last car still falling is no winner
            return alive.Count == 1 && Supported(alive[0]) ? new List<NetworkPlayer> { alive[0] } : new List<NetworkPlayer>();
        }

        // HUD data from replicated state only (task M-03); rings follow the round clock, the host's own count when no round runs

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudFell = new();
        int hudPreview = -1;

        public override HudArchetype HudLayout => HudArchetype.Elimination;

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

        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            if (Arena == OperaArena && OperaCenterKeys(out float chandelier)) return (new HudText("hud.spleef.chandelier"), new HudText("hud.spleef.chandelier.sub", Mathf.Ceil(chandelier)));
            if (MaximumClosingRings == 0) return default;
            float left = ClosingTimeLeft(HudElapsed);
            return left > 0f ? (new HudText("hud.spleef.collapse.big"), new HudText("hud.spleef.collapse.sub", Mathf.Ceil(left))) : default;
        }

        // bot route: breadth-first over solid cells, never through a warning or gone cell, round launchers if possible, to a solid cell a few away (middle preferred, other cars and next ring avoided); replanned every second or when the way crumbles
        public override bool BotsUseGrid => false;

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var net = PartyModeNet.Instance;
            if (!net || !alive.Contains(bot)) return BotGoal.None;
            int here = CellAt(bot.transform.position);
            if (CrystalAtLowerFloor(bot.transform.position)) return CrystalLowerBotGoal(bot, here, net);
            if (here < 0) return BotGoal.DriveTo(center, 8f);
            if (BotSlidingOff(bot, here, net, out var back)) return back;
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
            if (route.Count == 0) return BotGoal.DriveTo(CellCenter(here), 4f);
            // two cells ahead only where the way runs straight on: across a bend the line cuts the corner cell, maybe gone
            bool straight = route.Count > 1 && route[1] - route[0] == route[0] - here;
            Vector3 next = CellCenter(route[straight ? 1 : 0]);
            return BotGoal.DriveTo(next, BotRouteSpeed(here, route, straight, net));
        }

        // slower with a hole beside the current or next cell so the car can turn without sliding off
        float BotRouteSpeed(int here, List<int> route, bool straight, PartyModeNet net)
        {
            float speed = straight && route.Count > 2 ? 12f : 9f;
            return NearHole(here, net) || NearHole(route[0], net) ? Mathf.Min(speed, BotNearHoleSpeed) : speed;
        }

        // a car sliding through a bend is not going where it points: about to enter a hole, it returns slowly to its cell middle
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
            // bold bots cut a crumbling trail across the nearest rival's way to the middle
            float bold = Aggression(bot);
            Vector3 me = bot.transform.position;
            Vector3? prey = bold > 0.5f ? others.Where(o => Vector3.Distance(Flat(o), Flat(me)) < 20f)
                .OrderBy(o => Vector3.Distance(Flat(o), Flat(me))).Select(o => (Vector3?)o).FirstOrDefault() : null;
            // next ring to close: its cells are no place to head for
            int closingSoon = closingRings < MaximumClosingRings && NextShrinkAt - Elapsed < 6f ? closingRings : -1;
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                // any reachable cell will do (a hemmed-in bot must leave its cell or it camps), a few cells away is better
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
            CrystalAtLowerFloor(player.transform.position) && player.IsInWorld ? Loc.T("mode.spleef.lower")
            : player.IsInWorld ? Loc.T("mode.spleef.keepmoving") : Loc.T("mode.spleef.fell");
    }
}

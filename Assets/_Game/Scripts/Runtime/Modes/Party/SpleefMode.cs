using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using CarParty.Localization;

namespace CarParty.Modes
{
    /// <summary>
    /// Collapsing-floor mode: the floor is many small pieces about a tyre across (<see cref="PieceFloor"/>), what a car drives over goes two seconds later (sooner per lost ring), last car on the floor scores.
    /// The pieces are cut out of blocks, the "cells" here: the floor's pattern, its closing rings and the maps' own rules go by those. Host decides (<see cref="PartyModeNet"/>)
    /// </summary>
    public partial class SpleefMode : GameMode
    {
        [Header("Floor")]
        [SerializeField] Vector3 center = new(-500f, 300f, 400f);
        [Tooltip("Maximum arena width; the round uses a smaller floor for smaller rooms.")]
        [SerializeField, Min(9)] int cellsPerSide = 25;
        int activeSide;
        public int ArenaSide => activeSide > 0 ? activeSide : cellsPerSide;
        [Tooltip("A square block of the floor's pattern; cars break it out in small pieces (Map.Split).")]
        [SerializeField] float cellSize = 8f;
        [Tooltip("A six-sided block, flat side to flat side; the pieces cars break out are far smaller (Map.Split).")]
        [SerializeField, Range(4.5f, 8f)] float hexCellSize = 6f;
        [SerializeField] float cellThickness = 1f;

        [Header("Rules")]
        [Tooltip("Seconds from a car leaving a spot of the floor until it is gone.")]
        [SerializeField] float crumbleTime = 2f;
        [Tooltip("Share of the crumble time left once every ring has closed: the floor goes faster as it shrinks.")]
        [SerializeField, Range(0.3f, 1f)] float finalCrumbleShare = 0.6f;
        [Tooltip("A spot a car stays on this long goes too.")]
        [SerializeField] float campTime = 3f;
        [SerializeField] float fallDepth = 8f;

        [Header("Sudden death")]
        [Tooltip("Playing seconds before the outermost ring starts collapsing. Countdown does not count.")]
        [SerializeField, Min(1f)] float firstShrinkAfter = 35f;
        [SerializeField, Min(1f)] float shrinkInterval = 8f;
        [Tooltip("Warning time before a closing ring loses collision.")]
        [SerializeField, Min(1f)] float shrinkWarning = 4f;
        [SerializeField, Min(3)] int minimumSafeSide = 5;

        const float ChaosCrackWarning = 1f;
        // in blocks from the charge
        const float ChaosCrackReach = 1.5f;

        // what of the floor a car is on: half its width and length (m), and how far under the top it no longer counts
        const float CarHalfWidth = 0.95f, CarHalfLength = 2f, CarBelow = 1.5f;
        // what a car breaks: from the outside of one tyre to the other's, in rounds every so many metres of its way, as soon as its rear axle (whichever comes last) is this far past
        const float TyreHalf = 0.1f, TrailStep = 0.8f, TrailBehind = 0.4f;
        // where one stays too long all that is under it goes, not a hole between its wheels
        const float CampReach = 2.1f;
        // share of the car's width its wheels break out of the floor
        const float TrailShare = 0.8f;
        // bumpers reach this far past the axles: what they rest on goes with the rest, so no car is left hanging on them
        const float Overhang = 0.75f;
        // wheels in the air and hardly moving for this long: hung up on the edge of a hole, which then gives way this soon
        const float HungAfter = 0.8f, HungSpeed = 1.5f, HungWarning = 0.35f;
        // the pieces a driven-over spot is made of are checked with the clients this often (s), so many blocks at a time
        const float VerifyEvery = 0.25f;
        const int VerifyBlocks = 2;

        // bots by a hole: speed kept beside one, and the look at the real heading
        const float BotNearHoleSpeed = 7f;
        const float BotSlideMinimumSpeed = 4f;
        const float BotSlideLook = 0.7f;

        readonly List<NetworkPlayer> alive = new();
        // where each car was and when, until the floor there is told to go
        readonly Dictionary<NetworkPlayer, List<(Vector3 at, double since)>> trails = new();
        // blocks a rule of the map takes, with their moments
        readonly Dictionary<int, double> blocksDue = new();
        double nextVerify;
        readonly List<int> expiredCells = new();
        readonly Dictionary<NetworkPlayer, float> botRethink = new();
        readonly Dictionary<NetworkPlayer, float> aliveFor = new();
        int startingPlayers;
        int closingRings;

        Transform root;
        SpleefFloorView floorView;

        public override string DisplayName => Loc.T("mode.spleef.name");
        public override ChaosKind Chaos => ChaosKind.Crack;

        // floor's top: through a hole a drone aims at the cells that fell
        public override bool ChaosAimHeight(out float y)
        {
            y = center.y;
            return true;
        }
        public override string Instructions => Loc.T("mode.spleef.rules") + (Current.TipKey is { } tip ? " " + Loc.T(tip) : string.Empty);
        public override bool IsRoundOver =>
            TimeRemaining <= 0f || alive.Count == 0 || (startingPlayers > 1 && alive.Count == 1 && Supported(alive[0]));

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, seconds) in aliveFor)
                if (p && seconds > 0f) yield return ("feat.spleef.alive", "featunit.spleef.alive", p, seconds);
        }

        CellFloor floor;
        /// <summary>The cells of the current arena at the current size</summary>
        CellFloor Floor
        {
            get
            {
                var plan = Current.Layout;
                return plan.Fits(floor, ArenaSide) ? floor : floor = plan.Lay(ArenaSide);
            }
        }

        PieceFloor pieceFloor;
        /// <summary>The small pieces of the current floor</summary>
        PieceFloor Pieces
        {
            get
            {
                var blocks = Floor;
                return pieceFloor != null && pieceFloor.Blocks == blocks ? pieceFloor : pieceFloor = new PieceFloor(blocks, Current.Split, Current.Stands);
            }
        }

        ChipFloor chipFloor;
        /// <summary>A coarser grid over the floor, about two metres: what the bots find their way on</summary>
        ChipFloor Chips
        {
            get
            {
                var blocks = Floor;
                return chipFloor != null && chipFloor.Blocks == blocks ? chipFloor : chipFloor = new ChipFloor(blocks, blocks.Hex ? 3 : 4);
            }
        }

        int ChipAt(Vector3 position) => Chips.At(position - center);
        Vector3 ChipCenter(int index) => center + Chips.Middle(index);

        static float FloorNow(PartyModeNet net) => (float)(net.ServerNow - net.Floor.Start);

        byte[] chipState;
        float[] chipSeen;

        // of a spot of the bots' grid: whole, going, or no longer to be driven over; looked at anew ten times a second
        byte Chip(int index, PartyModeNet net)
        {
            if (chipState == null || chipState.Length != Chips.Count)
            {
                chipState = new byte[Chips.Count];
                chipSeen = new float[Chips.Count];
                System.Array.Fill(chipSeen, -1f);
            }
            if (chipSeen[index] >= 0f && Time.time >= chipSeen[index] && Time.time - chipSeen[index] < 0.1f) return chipState[index];
            chipSeen[index] = Time.time;
            float now = FloorNow(net);
            Vector3 middle = Chips.Middle(index);
            int gone = 0, going = 0;
            for (int k = 0; k < 7; k++)
            {
                float a = k * Mathf.PI / 3f;
                int piece = Pieces.At(k == 6 ? middle : middle + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Chips.Pitch * 0.38f));
                if (piece < 0) continue;
                if (net.Floor.Gone(piece, now)) gone += k == 6 ? 2 : 1;
                else if (!net.Floor.Solid(piece)) going++;
            }
            return chipState[index] = gone >= 2 ? PartyModeNet.Gone : gone + going > 0 ? PartyModeNet.Warning : PartyModeNet.Solid;
        }

        /// <summary>One cell to the next, in metres</summary>
        public float CellPitch => Current.Layout.Pitch;
        const float Seam = CellFloor.Seam;
        float Half => Floor.Half;
        /// <summary>For the map's moving parts: its cells are hexagons</summary>
        public bool HexCell => Floor.Hex;
        public int CellCount => Floor.Count;
        int TotalCells => CellCount;
        float KillPlaneY => center.y - Current.FallDepth;
        int MaximumClosingRings => Mathf.Max(0, (ArenaSide - Current.Layout.Safe) / 2);
        float Elapsed => roundTimeLimit - TimeRemaining;
        float NextShrinkAt => firstShrinkAfter + closingRings * Mathf.Max(1f, shrinkInterval);

        // a driven-over cell goes quicker with each closed ring, so the end game is no tiptoe
        float CrumbleTimeNow => crumbleTime * Mathf.Lerp(1f, finalCrumbleShare,
            MaximumClosingRings > 0 ? closingRings / (float)MaximumClosingRings : 0f);

        // no win for a falling last car while another has just crossed the kill plane
        bool Supported(NetworkPlayer player)
        {
            if (!player || !player.IsInWorld || player.TeleportPending || !player.Car || player.Car.GroundedWheelCount == 0) return false;
            var net = PartyModeNet.Instance;
            if (!net) return false;
            Vector3 at = player.transform.position;
            if (at.y < center.y - CarBelow) return false;
            Vector3 ahead = Flat(player.transform.forward).normalized;
            var aside = new Vector3(ahead.z, 0f, -ahead.x);
            float now = FloorNow(net);
            for (int a = -2; a <= 2; a++)
                for (int b = -1; b <= 1; b++)
                {
                    int piece = Pieces.At(at + ahead * (a * 0.5f * CarHalfLength) + aside * (b * CarHalfWidth) - center);
                    if (piece >= 0 && !net.Floor.Gone(piece, now)) return true;
                }
            return false;
        }

        protected override bool BuildsMap => true;
        protected override void BuildMap() => BuildFloor();

        public override void PrepareRound()
        {
            int count = NetworkPlayer.All.Count(p => p);
            SetArenaSide(Current.Layout.AcrossFor(count));
        }

        // the floors the arenas are laid with: one place for their cells' size
        FloorPlan squares, shipSquares, hexagons;

        /// <summary>104, 136, 168, 200 m of 8 m squares, not more than <see cref="cellsPerSide"/> across</summary>
        FloorPlan Squares
        {
            get
            {
                int most = (Mathf.Max(9, cellsPerSide) - 1) | 1;
                return squares ??= FloorPlan.Squares(cellSize, Mathf.Min(13, most), Mathf.Min(17, most), Mathf.Min(21, most), Mathf.Min(25, most), Mathf.Max(3, minimumSafeSide));
            }
        }

        /// <summary>One size up from <see cref="Squares"/>: 136, 168, 200 m, for a floor that is cut down to a ship's outline</summary>
        FloorPlan ShipSquares
        {
            get
            {
                int most = (Mathf.Max(9, cellsPerSide) - 1) | 1;
                return shipSquares ??= FloorPlan.Squares(cellSize, Mathf.Min(17, most), Mathf.Min(21, most), Mathf.Min(25, most), Mathf.Min(25, most), Mathf.Max(3, minimumSafeSide));
            }
        }

        /// <summary>102, 126, 150, 174 m of 6 m hexagons, 42 m left at the end</summary>
        FloorPlan Hexagons => hexagons ??= FloorPlan.Hexagons(hexCellSize, 17, 21, 25, 29, 7);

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
        }

        void BuildFloor()
        {
            root = ArenaKit.Root("SpleefArena");
            int side = Floor.Across;
            var pictures = new Vector2[side * side];
            for (int i = 0; i < CellCount; i++)
            {
                var (x, z) = Floor.Spot(i);
                pictures[z * side + x] = new Vector2(Current.CellPicture(x, z), Current.CellTurn(x, z) * Mathf.Deg2Rad);
            }
            var look = Current.CellLook;
            floorView = new SpleefFloorView(root, Pieces, center, cellThickness, Enumerable.Range(0, CellCount).Select(RingOf).ToArray(),
                look ? look : ArenaKit.Lit(Current.CellColor(0, 0)), pictures, Current.DustColor);
            var props = Scenery("OnTheFloor");
            for (int i = 0; i < CellCount; i++)
            {
                if (Pieces.Lack(i) > 0) continue;
                var (x, z) = Floor.Spot(i);
                Current.DressCell(props, CellCenter(i), x, z);
            }
            foreach (Transform thing in props) floorView.Lay(thing);
            if (Surfaces.DriveSurfaces.Registry.Find(Current.Ground) is { } ground) Surfaces.DriveSurfaceTag.Set(root.gameObject, ground);
            BuildScenery();
        }

        public Vector3 CellCenter(int index) => center + Floor.Middle(index);
        public int CellAt(Vector3 position) => Floor.At(position - center);
        // rings from the edge in: 0 goes first
        int RingOf(int index) => Floor.RingOf(index);

        void Update()
        {
            if (floorView == null) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool current = net && gm && gm.IsSpawned && gm.Mode == this &&
                (gm.State == GameState.Countdown || gm.State == GameState.Playing || gm.State == GameState.RoundEnd || gm.State == GameState.MatchEnd);
            // host fixes the width before spawning; clients follow the replicated count (disconnects must not resize a live arena)
            if (current && net.CellCount > 0 && net.CellCount != TotalCells)
            {
                int side = Current.Layout.AcrossForCells(net.CellCount);
                if (side >= 9) SetArenaSide(side);
            }
            bool mine = current && net.CellCount == TotalCells && net.Floor.Count == Pieces.Count;
            if (mine) net.Floor.Bind(Pieces);
            var camera = Camera.main;
            if (mine) Current.Frame(net, net.ServerNow);
            floorView?.Draw(net, mine, mine && gm.State == GameState.Playing,
                camera ? camera.transform.position : center,
                mine && gm.State == GameState.Playing ? PreviewRing(roundTimeLimit - gm.RoundTimeRemaining) : -1, mine ? Current.Heat : null);
        }

        public override Pose GetSpawnPose(int slot)
        {
            // rank participants, not slot IDs: disconnected slots must not leave a gap
            var players = NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot).ToList();
            int count = Mathf.Max(1, players.Count);
            int rank = players.FindIndex(p => p.Slot == slot);
            if (rank < 0) rank = 0;
            float angle = rank / (float)count * Mathf.PI * 2f;
            float reach = count == 1 ? 0f : Mathf.Min(28f, (ArenaSide / 2 - 1) * CellPitch);
            Vector3 wanted = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * reach;
            Vector3 spot = CellCenter(WholeCellNear(wanted)) + Vector3.up * 0.6f;
            return new Pose(spot, ArenaKit.Flat(center - spot));
        }

        // the block nearest a point that the map has not left open, with none of those right beside it
        int WholeCellNear(Vector3 local)
        {
            int best = -1, fallback = -1;
            float bestFar = float.MaxValue, fallbackFar = float.MaxValue;
            for (int i = 0; i < CellCount; i++)
            {
                if (IsCarved(i)) continue;
                float far = (Floor.Middle(i) - local).sqrMagnitude;
                if (far < fallbackFar) (fallbackFar, fallback) = (far, i);
                if (far >= bestFar) continue;
                bool open = false;
                foreach (int next in Floor.Beside(i)) open |= IsCarved(next);
                if (!open) (bestFar, best) = (far, i);
            }
            return best >= 0 ? best : Mathf.Max(0, fallback);
        }

        bool IsCarved(int index)
        {
            var (x, z) = Floor.Spot(index);
            return Pieces.Lack(index) > 0 || Current.Carved(x, z);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            alive.Clear();
            alive.AddRange(players);
            startingPlayers = players.Count;
            closingRings = 0;
            trails.Clear();
            hungSince.Clear();
            blocksDue.Clear();
            nextVerify = 0;
            chipState = null;
            aliveFor.Clear();
            botRoutes.Clear();
            botRethink.Clear();
            var net = PartyModeNet.Instance;
            if (!net) return;
            net.ResetCells(TotalCells);
            if (net.IsServer) net.Floor.Reset(Pieces, net.ServerNow);
            CarveFloor(net);
            if (net.IsServer) Current.ServerBeginRound(net);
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
                Tread(p, now);
            }

            if (net.IsServer && floorView != null) Current.ServerTick(net, now);

            while (closingRings < MaximumClosingRings && Elapsed >= NextShrinkAt)
            {
                net.Floor.GoRing(closingRings, FloorNow(net) + shrinkWarning);
                closingRings++;
            }
            if (net.IsServer && now >= nextVerify)
            {
                nextVerify = now + VerifyEvery;
                net.Floor.Verify(FloorNow(net), VerifyBlocks);
            }

            expiredCells.Clear();
            foreach (var pair in blocksDue)
                if (now >= pair.Value) expiredCells.Add(pair.Key);
            foreach (int i in expiredCells)
            {
                blocksDue.Remove(i);
                net.SetCell(i, PartyModeNet.MakeCell(PartyModeNet.Gone, 0));
            }
        }

        // wherever a car was goes: once it is off it, or has been about too long
        void Tread(NetworkPlayer player, double now)
        {
            if (!trails.TryGetValue(player, out var trail)) trails[player] = trail = new List<(Vector3, double)>();
            var net = PartyModeNet.Instance;
            Vector3 at = player.transform.position - center;
            float y = at.y;
            at.y = 0f;
            Vector3 ahead = Flat(player.transform.forward).normalized;
            WheelsOf(player, out float across, out float front, out float rear);
            for (int i = trail.Count - 1; i >= 0; i--)
            {
                Vector3 off = trail[i].at - at;
                off -= ahead * Mathf.Clamp(Vector3.Dot(off, ahead), rear, front);
                bool left = off.sqrMagnitude > TrailBehind * TrailBehind;
                if (!left && now - trail[i].since < campTime) continue;
                if (left) net.Floor.GoRound(trail[i].at, across * TrailShare, FloorNow(net) + CrumbleTimeNow);
                else BreakUnder(net, at, ahead, front, rear, CrumbleTimeNow);
                trail.RemoveAt(i);
            }
            bool hung = y > -CarBelow && player.Car && player.Car.GroundedWheelCount <= 1 && !player.TeleportPending
                        && player.Car.Velocity.sqrMagnitude < HungSpeed * HungSpeed;
            if (!hung) hungSince.Remove(player);
            else if (!hungSince.TryGetValue(player, out double since)) hungSince[player] = now;
            else if (now - since > HungAfter)
            {
                hungSince[player] = now;
                BreakUnder(net, at, ahead, front, rear, HungWarning);
            }
            // down a hole it breaks nothing any more
            if (y > -CarBelow && Pieces.At(at) >= 0 && (trail.Count == 0 || (trail[^1].at - at).sqrMagnitude >= TrailStep * TrailStep)) trail.Add((at, now));
        }

        readonly Dictionary<NetworkPlayer, double> hungSince = new();

        // all a car rests on, bumper to bumper
        static void BreakUnder(PartyModeNet net, Vector3 at, Vector3 ahead, float front, float rear, float warning)
        {
            float when = FloorNow(net) + warning;
            net.Floor.GoRound(at, CampReach, when);
            net.Floor.GoRound(at + ahead * (front + Overhang * 0.5f), CampReach * 0.7f, when);
            net.Floor.GoRound(at + ahead * (rear - Overhang * 0.5f), CampReach * 0.7f, when);
        }

        // from its middle: to the outside of its tyres, and to its axles
        static void WheelsOf(NetworkPlayer player, out float across, out float front, out float rear)
        {
            across = front = rear = 0f;
            if (player.Car)
                foreach (var wheel in player.Car.Wheels)
                {
                    if (!wheel.anchor) continue;
                    Vector3 at = player.transform.InverseTransformPoint(wheel.anchor.position);
                    across = Mathf.Max(across, Mathf.Abs(at.x));
                    front = Mathf.Max(front, at.z);
                    rear = Mathf.Min(rear, at.z);
                }
            across = across > 0f ? across + TyreHalf : CarHalfWidth;
        }

        // drone charge: the pieces round it
        public override void ChaosCrack(Vector3 at)
        {
            var net = PartyModeNet.Instance;
            if (net && net.IsServer && CellAt(at) >= 0) net.Floor.GoRound(at - center, ChaosCrackReach * CellPitch, FloorNow(net) + ChaosCrackWarning);
        }

        // a whole block at once: its own cell tells every machine when, for the map's effects
        void CrumbleBlock(int index, double now, float warning)
        {
            var net = PartyModeNet.Instance;
            if (blocksDue.ContainsKey(index) || PartyModeNet.StateOf(net.Cell(index)) != PartyModeNet.Solid) return;
            blocksDue[index] = now + warning;
            net.WarnCell(index, now + warning);
            net.Floor.GoBlock(index, FloorNow(net) + warning);
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            alive.Remove(player);
            trails.Remove(player);
            hungSince.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            blocksDue.Clear();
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
            var net = PartyModeNet.Instance;
            if (net && Current.CenterText(net.ServerNow, out var main, out var sub)) return (main, sub);
            if (MaximumClosingRings == 0) return default;
            float left = ClosingTimeLeft(HudElapsed);
            return left > 0f ? (new HudText("hud.spleef.collapse.big"), new HudText("hud.spleef.collapse.sub", Mathf.Ceil(left))) : default;
        }

        // bot route: breadth-first over solid pieces to one some way off, replanned each second or when the way crumbles
        public override bool BotsUseGrid => false;

        // m ahead on its route a bot steers for, and how far off the route it may be before another is planned
        const float BotLook = 9f, BotOffRoute = 5f;

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var net = PartyModeNet.Instance;
            if (!net || !alive.Contains(bot)) return BotGoal.None;
            Vector3 me = bot.transform.position;
            int here = ChipAt(me);
            if (here < 0) return BotGoal.DriveTo(center, 8f);
            if (BotSlidingOff(bot, here, net, out var back)) return back;
            botRoutes.TryGetValue(bot, out var route);
            float off = float.MaxValue;
            if (route != null)
            {
                int nearest = -1;
                for (int i = 0; i < route.Count; i++)
                {
                    float d = Flat(ChipCenter(route[i]) - me).magnitude;
                    if (d >= off) continue;
                    off = d;
                    nearest = i;
                }
                if (nearest >= 0) route.RemoveRange(0, nearest + 1);
            }
            bool broken = route == null || route.Count == 0 || off > BotOffRoute || Time.time > botRethink.GetValueOrDefault(bot)
                          || route.Any(i => Chip(i, net) != PartyModeNet.Solid);
            if (broken)
            {
                route = PlanRoute(here, net, bot);
                botRoutes[bot] = route;
                botRethink[bot] = Time.time + Random.Range(0.8f, 1.4f);
            }
            if (route.Count == 0) return BotGoal.DriveTo(SolidGround(here, net), 4f);
            // the furthest point of the route with whole floor straight to it: across a bend the line would cut a hole
            int aim = 0;
            for (int i = 1; i < route.Count && Flat(ChipCenter(route[i]) - me).magnitude <= BotLook && ClearTo(me, ChipCenter(route[i]), net); i++) aim = i;
            float speed = aim * Chips.Pitch > BotLook * 0.6f ? 12f : 9f;
            if (NearHole(here, net) || NearHole(route[aim], net)) speed = Mathf.Min(speed, BotNearHoleSpeed);
            return BotGoal.DriveTo(ChipCenter(route[aim]), speed);
        }

        bool ClearTo(Vector3 from, Vector3 to, PartyModeNet net)
        {
            Vector3 way = Flat(to - from);
            Vector3 aside = new Vector3(way.z, 0f, -way.x).normalized * CarHalfWidth;
            int steps = Mathf.CeilToInt(way.magnitude / (Chips.Pitch * 0.5f));
            for (int i = 2; i <= steps; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    int chip = ChipAt(from + way * (i / (float)steps) + aside * side);
                    if (chip < 0 || Chip(chip, net) == PartyModeNet.Gone) return false;
                }
            return true;
        }

        // away from the holes round a piece: towards the middle of what still stands there
        Vector3 SolidGround(int here, PartyModeNet net)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (int next in Chips.Beside(here))
                foreach (int far in Chips.Beside(next))
                    if (Chip(far, net) == PartyModeNet.Solid)
                    {
                        sum += Chips.Middle(far) - Chips.Middle(here);
                        n++;
                    }
            return n == 0 ? center : ChipCenter(here) + sum / n * 3f;
        }

        // a car sliding through a bend is not going where it points: about to enter a hole, it turns back slowly to whole floor
        bool BotSlidingOff(NetworkPlayer bot, int here, PartyModeNet net, out BotGoal goal)
        {
            goal = BotGoal.None;
            var body = bot.Car ? bot.Car.Body : null;
            if (!body || Chip(here, net) == PartyModeNet.Gone) return false;
            Vector3 velocity = Flat(body.linearVelocity);
            if (velocity.sqrMagnitude < BotSlideMinimumSpeed * BotSlideMinimumSpeed) return false;
            int ahead = ChipAt(bot.transform.position + velocity * BotSlideLook);
            if (ahead == here || (ahead >= 0 && Chip(ahead, net) != PartyModeNet.Gone)) return false;
            goal = BotGoal.DriveTo(SolidGround(here, net), 4f);
            return true;
        }

        bool NearHole(int chip, PartyModeNet net)
        {
            foreach (int next in Chips.Beside(chip))
                if (Chip(next, net) == PartyModeNet.Gone) return true;
            return false;
        }

        // no room for a car: a hole, a piece on its way down or the floor's edge right beside
        bool Tight(int chip, PartyModeNet net)
        {
            var around = Chips.Beside(chip);
            if (around.Length < Chips.Sides) return true;
            foreach (int next in around)
                if (Chip(next, net) != PartyModeNet.Solid) return true;
            return false;
        }

        readonly Dictionary<NetworkPlayer, List<int>> botRoutes = new();
        int[] planFrom, planDepth;
        readonly Queue<int> planQueue = new();
        readonly List<Vector3> planOthers = new();

        List<int> PlanRoute(int start, PartyModeNet net, NetworkPlayer bot)
        {
            var route = PlanRoute(start, net, bot, roomy: true);
            return route.Count * Chips.Pitch >= 8f ? route : PlanRoute(start, net, bot, roomy: false);
        }

        List<int> PlanRoute(int start, PartyModeNet net, NetworkPlayer bot, bool roomy)
        {
            int n = Chips.Count;
            // the same metres ahead whatever the pieces' size
            int enough = Mathf.RoundToInt(24f / Chips.Pitch), furthest = enough * 2;
            if (planFrom == null || planFrom.Length != n)
            {
                planFrom = new int[n];
                planDepth = new int[n];
            }
            int[] from = planFrom, depth = planDepth;
            System.Array.Fill(depth, -1);
            var queue = planQueue;
            queue.Clear();
            queue.Enqueue(start);
            depth[start] = 0;
            from[start] = -1;
            int goal = -1;
            float bestScore = float.MinValue;
            planOthers.Clear();
            foreach (var p in alive)
                if (p && p != bot) planOthers.Add(Flat(p.transform.position));
            // bold bots cut a crumbling trail across the nearest rival's way to the middle
            float bold = Aggression(bot);
            Vector3 me = Flat(bot.transform.position), heading = Flat(bot.transform.forward).normalized;
            Vector3? prey = bold > 0.5f ? planOthers.Where(o => Vector3.Distance(o, me) < 20f)
                .OrderBy(o => Vector3.Distance(o, me)).Select(o => (Vector3?)o).FirstOrDefault() : null;
            // next ring to close: its cells are no place to head for
            int closingSoon = closingRings < MaximumClosingRings && NextShrinkAt - Elapsed < 6f ? closingRings : -1;
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                // any reachable piece will do (a hemmed-in bot must keep moving), one some way off is better
                if (depth[c] >= 1)
                {
                    Vector3 middle = Flat(ChipCenter(c)), way = middle - me;
                    float metres = depth[c] * Chips.Pitch;
                    float score = -Vector3.Distance(middle, Flat(center)) * 0.3f - metres * 0.08f + Random.value * 2f;
                    // its own trail falls in behind it: on ahead rather than round
                    score += Vector3.Dot(way.normalized, heading) * 6f;
                    if (prey is Vector3 rival && DistanceToSegment(middle, rival, Flat(center)) < 5f) score += 6f * bold;
                    score += depth[c] >= enough ? 20f : 12f * depth[c] / enough;
                    if (RingOf(Chips.BlockOf(c)) <= closingSoon) score -= 12f;
                    foreach (var o in planOthers) score -= Mathf.Max(0f, 16f - Vector3.Distance(o, middle)) * 0.4f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        goal = c;
                    }
                }
                if (depth[c] >= furthest) continue;
                foreach (int next in Chips.Beside(c))
                {
                    if (depth[next] >= 0 || Chip(next, net) != PartyModeNet.Solid) continue;
                    // close by, its own trail is always beside it
                    if (roomy && depth[c] >= 2 && Tight(next, net)) continue;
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
            player.IsInWorld ? Loc.T("mode.spleef.keepmoving") : Loc.T("mode.spleef.fell");
    }
}

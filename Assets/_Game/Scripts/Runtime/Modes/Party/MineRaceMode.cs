using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The minefield race: a long, walled strip of dirt marked in squares, mines hidden under many of them, the finish at
    /// the far end. A car on a mine is thrown back and up and stalls for a moment; the mine is spent, its crater left
    /// for all to see. Every square a car has crossed safely is marked with its tyre tracks, so the ones behind learn the
    /// way from the ones in front - or from where they blew up. There is always a way through. The first car over the
    /// finish line scores; the rest get a little longer to come in.
    /// <para>
    /// Where the mines are is the host's alone; the squares as everyone sees them - untouched, crossed, blown - are
    /// <see cref="PartyModeNet"/> cells, and the blasts its <see cref="PartyModeNet.Boom"/>.
    /// </para>
    /// </summary>
    public class MineRaceMode : GameMode
    {
        [Header("Track")]
        [SerializeField] Vector3 center = new(-2800f, 300f, 0f);
        [SerializeField] int columns = 8;
        [SerializeField] int rows = 100;
        [SerializeField] float cell = 5f;

        [Header("Rules")]
        [Tooltip("Share of the squares off the safe ways that hide a mine.")]
        [SerializeField, Range(0f, 0.6f)] float mineShare = 0.3f;
        [SerializeField] float stallSeconds = 1.2f;
        [Tooltip("Seconds the others get to finish once the first car is in.")]
        [SerializeField] float afterFirst = 20f;

        const byte Untouched = 0, Crossed = 1, Blown = 2;

        static readonly Color Dirt = new(0.4f, 0.33f, 0.24f);
        static readonly Color GridLine = new(0.5f, 0.42f, 0.3f);
        static readonly Color Track = new(0.25f, 0.2f, 0.15f);
        static readonly Color Concrete = new(0.5f, 0.5f, 0.5f);
        static readonly Color Warning = new(0.9f, 0.75f, 0.1f);

        Transform root;
        GameObject[] marks;
        byte[] shown;

        // Host
        bool[] mines;
        readonly List<NetworkPlayer> finished = new();
        readonly Dictionary<NetworkPlayer, Vector3> lastSafe = new();
        readonly Dictionary<NetworkPlayer, float> stalledUntil = new();
        readonly Dictionary<NetworkPlayer, int> blownUp = new(); // mines driven onto, per player, for the match's titles
        bool playing;

        float HalfWidth => columns * cell * 0.5f;
        float HalfLength => rows * cell * 0.5f;
        int CellCount => columns * rows;

        public override string DisplayName => "MAYIN TARLASI";
        public override string Instructions =>
            "Bitişe ilk sen var! Karelerin altında mayın var. Geçilen kareler teker iziyle, patlayanlar kraterle belli olur: öndekinin yolunu izle.";

        public override bool IsRoundOver
        {
            get
            {
                if (TimeRemaining <= 0f) return true;
                if (!playing) return false;
                var racing = (Players ?? new List<NetworkPlayer>()).Where(p => p && p.IsInWorld).ToList();
                return racing.Count > 0 && racing.All(finished.Contains);
            }
        }

        public override string Status
        {
            get
            {
                var leader = (Players ?? new List<NetworkPlayer>()).Where(p => p).OrderByDescending(p => p.ModeValue).FirstOrDefault();
                string lead = finished.Count > 0 ? $"{finished[0].DisplayName} bitirdi!" : leader ? $"Önde: {leader.DisplayName} %{leader.ModeValue}" : string.Empty;
                return $"{lead}   ·   {Seconds(TimeRemaining)} sn";
            }
        }

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in finished)
                if (p) yield return ("Tarla Geçen", "bitiş", p, 1f);
            foreach (var (p, count) in blownUp)
                if (p && count > 0) yield return ("Mayın Yiyen", "mayın", p, count);
        }

        protected override bool BuildsMap => true;
        protected override void BuildMap() => BuildTrack();

        protected override void ClearMap()
        {
            if (root) Destroy(root.gameObject);
            root = null;
            marks = null;
            shown = null;
        }

        // ================= The track (every machine) =================

        Vector3 CellMiddle(int index)
        {
            int c = index % columns, r = index / columns;
            return center + new Vector3((c + 0.5f) * cell - HalfWidth, 0f, (r + 0.5f) * cell - HalfLength);
        }

        int CellAt(Vector3 position)
        {
            Vector3 local = position - center;
            int c = Mathf.FloorToInt((local.x + HalfWidth) / cell), r = Mathf.FloorToInt((local.z + HalfLength) / cell);
            if (c < 0 || r < 0 || c >= columns || r >= rows) return -1;
            return r * columns + c;
        }

        void BuildTrack()
        {
            root = ArenaKit.Root("MineField");
            float length = HalfLength * 2f + 70f;
            ArenaKit.Box(root, "Floor", center + new Vector3(0f, -0.5f, 5f), new Vector3(HalfWidth * 2f + 12f, 1f, length), Dirt, art: "MineFloor");
            var flat = new FlatMarks();
            for (int c = 0; c <= columns; c++)
                flat.Add(GridLine, center + new Vector3(c * cell - HalfWidth, 0.02f, 0f), 0.15f, HalfLength * 2f);
            for (int r = 0; r <= rows; r++)
                flat.Add(GridLine, center + new Vector3(0f, 0.021f, r * cell - HalfLength), HalfWidth * 2f, 0.15f);
            // The start and the finish: concrete strips, a chequered line, an arch over each.
            flat.Add(Concrete, center + new Vector3(0f, 0.015f, -HalfLength - 15f), HalfWidth * 2f, 30f);
            flat.Add(Concrete, center + new Vector3(0f, 0.015f, HalfLength + 20f), HalfWidth * 2f, 40f);
            for (int k = 0; k < columns * 2; k++)
                for (int row = 0; row < 2; row++)
                    flat.Add((k + row) % 2 == 0 ? Color.white : Color.black,
                        center + new Vector3((k + 0.5f) * cell * 0.5f - HalfWidth, 0.03f, HalfLength + (row + 0.5f) * 1.25f), cell * 0.5f, 1.25f);
            flat.Build(root);
            foreach (float z in new[] { -HalfLength, HalfLength })
            {
                foreach (float s in new[] { -1f, 1f })
                    ArenaKit.Box(root, "ArchPost", center + new Vector3(s * (HalfWidth + 1.5f), 4f, z), new Vector3(1.5f, 8f, 1.5f), Concrete, art: "MineArchPost");
                ArenaKit.Box(root, "Arch", center + new Vector3(0f, 8.5f, z), new Vector3(HalfWidth * 2f + 5f, 1.5f, 1.5f), Warning, collider: false,
                    art: z > 0f ? "MineFinishArch" : "MineStartArch");
            }

            // The walls the whole way, warning signs and wire beyond them, an end wall behind the start and the finish.
            foreach (float s in new[] { -1f, 1f })
            {
                ArenaKit.Box(root, "MineWall", center + new Vector3(s * (HalfWidth + 0.6f), 1f, 5f), new Vector3(1.2f, 2f, length), Concrete, art: "MineWall");
                for (float z = -HalfLength; z <= HalfLength; z += 40f)
                    ArenaKit.Box(root, "MineSign", center + new Vector3(s * (HalfWidth + 3f), 1.5f, z + 20f), new Vector3(1.4f, 3f, 0.2f), Warning,
                        Quaternion.LookRotation(new Vector3(-s, 0f, 0f)), collider: false, art: "MineSign");
                for (float z = -HalfLength; z <= HalfLength; z += 20f)
                    ArenaKit.Box(root, "Wire", center + new Vector3(s * (HalfWidth + 5f), 0.75f, z), new Vector3(0.6f, 1.5f, 20f), Concrete, collider: false, art: "MineWire");
            }
            ArenaKit.LongBox(root, "EndWall", center + new Vector3(0f, 1f, -HalfLength - 30.6f), new Vector3(HalfWidth * 2f + 2.4f, 2f, 1.2f), Concrete, "MineWall");
            ArenaKit.LongBox(root, "EndWall", center + new Vector3(0f, 1f, HalfLength + 40.6f), new Vector3(HalfWidth * 2f + 2.4f, 2f, 1.2f), Concrete, "MineWall");

            marks = new GameObject[CellCount];
            shown = new byte[CellCount];
        }

        // Every machine: tyre tracks on the squares crossed, a crater where a mine went off.
        void Update()
        {
            if (marks == null) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool mine = net && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd
                        && net.CellCount == CellCount;
            for (int i = 0; i < CellCount; i++)
            {
                byte state = mine ? net.Cell(i) : Untouched;
                if (state == shown[i]) continue;
                shown[i] = state;
                if (marks[i]) Destroy(marks[i]);
                marks[i] = state switch
                {
                    Crossed => Tracks(i),
                    Blown => Crater(i),
                    _ => null,
                };
            }
        }

        GameObject Tracks(int index)
        {
            var go = ArenaKit.Box(root, "Tracks", CellMiddle(index) + Vector3.up * 0.025f, new Vector3(cell - 0.6f, 0.02f, cell - 0.6f), Track, collider: false, art: "MineTracks");
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        GameObject Crater(int index)
        {
            var go = ArenaKit.Box(root, "Crater", CellMiddle(index) + Vector3.up * 0.2f, new Vector3(4f, 0.4f, 4f), new Color(0.12f, 0.1f, 0.09f),
                Quaternion.Euler(0f, index * 37f, 0f), collider: false, art: "MineCrater");
            return go;
        }

        // ================= Round (host) =================

        public override Pose GetSpawnPose(int slot)
        {
            int i = Mathf.Abs(slot);
            float x = ((i % columns) + 0.5f) * cell - HalfWidth;
            float z = -HalfLength - 8f - (i / columns) * 7f;
            return new Pose(center + new Vector3(x, 0.6f, z), Quaternion.identity);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            finished.Clear();
            lastSafe.Clear();
            stalledUntil.Clear();
            blownUp.Clear();
            playing = false;
            LayMines();
            var net = PartyModeNet.Instance;
            if (net) net.ResetCells(CellCount);
        }

        // Two winding safe ways from start to finish, mines under a share of everything else (none in the first and
        // last rows).
        void LayMines()
        {
            mines = new bool[CellCount];
            var safe = new bool[CellCount];
            for (int way = 0; way < 2; way++)
            {
                int c = Random.Range(0, columns);
                for (int r = 0; r < rows; r++)
                {
                    safe[r * columns + c] = true;
                    float roll = Random.value;
                    int next = Mathf.Clamp(c + (roll < 0.25f ? -1 : roll > 0.75f ? 1 : 0), 0, columns - 1);
                    if (next != c) safe[r * columns + next] = true; // a sideways step is safe on both squares
                    c = next;
                }
            }
            for (int i = 0; i < CellCount; i++)
            {
                int r = i / columns;
                if (r < 2 || r >= rows - 1 || safe[i]) continue;
                mines[i] = Random.value < mineShare;
            }
        }

        public override void OnPlayingStarted() => playing = true;

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var net = PartyModeNet.Instance;
            if (!playing || !net || net.CellCount != CellCount || mines == null) return;
            float now = Time.time;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || p.TeleportPending) continue;
                if (stalledUntil.TryGetValue(p, out float until) && now >= until)
                {
                    stalledUntil.Remove(p);
                    p.SetInputEnabled(true);
                }
                Vector3 position = p.transform.position;
                if (position.y < center.y - 10f)
                {
                    Respawn(p);
                    continue;
                }
                if (!finished.Contains(p) && position.z > center.z + HalfLength)
                {
                    finished.Add(p);
                    p.SetModeValue(100);
                    if (finished.Count == 1) TimeRemaining = Mathf.Min(TimeRemaining, afterFirst);
                    continue;
                }
                int index = CellAt(position);
                if (index < 0) continue;
                if (!finished.Contains(p)) p.SetModeValue(Mathf.Max(p.ModeValue, Mathf.Min(99, (index / columns) * 100 / rows)));
                if (mines[index])
                {
                    Blow(index, p);
                    continue;
                }
                if (net.Cell(index) == Untouched) net.SetCell(index, Crossed);
                lastSafe[p] = CellMiddle(index);
            }
        }

        void Blow(int index, NetworkPlayer victim)
        {
            var net = PartyModeNet.Instance;
            mines[index] = false;
            net.SetCell(index, Blown);
            Vector3 point = CellMiddle(index);
            net.Boom(point + Vector3.up * 0.5f, 5f);
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                // From its body, not its middle: a car beside the mine is caught by the flank nearest it.
                float d = Blasts.BodyDistance(p, point);
                float share = p == victim ? 1f : Mathf.Clamp01(1f - d / 6f);
                if (share <= 0f) continue;
                // Felt where it meets the hull: under the nose it tips the nose up, beside a flank it throws the car aside.
                Blasts.Strike(p, point, 6f * share, 9f * share, Mathf.Lerp(1f, 0.15f, share));
                p.PlayHitEverywhere(p.transform.position + Vector3.up * 0.5f, 10f + 20f * share);
            }
            victim.SetInputEnabled(false);
            stalledUntil[victim] = Time.time + stallSeconds;
            blownUp[victim] = blownUp.GetValueOrDefault(victim) + 1;
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (playing && player.IsInWorld) Respawn(player);
        }

        void Respawn(NetworkPlayer p)
        {
            if (lastSafe.TryGetValue(p, out var safe)) p.Teleport(safe + Vector3.up * 0.6f, Quaternion.identity);
            else PlaceAtSpawn(p);
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            finished.Remove(player);
            lastSafe.Remove(player);
            stalledUntil.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            foreach (var p in stalledUntil.Keys.Where(p => p)) p.SetInputEnabled(true);
            stalledUntil.Clear();
            var net = PartyModeNet.Instance;
            if (net) net.ResetCells(CellCount);
            if (finished.Count > 0) return new List<NetworkPlayer> { finished[0] };
            var all = (Players ?? new List<NetworkPlayer>()).Where(p => p).ToList();
            int best = all.Count > 0 ? all.Max(p => p.ModeValue) : 0;
            return best > 0 ? all.Where(p => p.ModeValue == best).ToList() : new List<NetworkPlayer>();
        }

        // The places behind the winner: the ones in, in the order they came in, then the rest by how far up the strip.
        public override float Placing(NetworkPlayer player)
        {
            int through = finished.IndexOf(player);
            return through >= 0 ? 1000f - through : player ? player.ModeValue : 0f;
        }

        /// <summary>Bots: how many rows ahead they plan their way through the squares.</summary>
        const int PlanRows = 10;
        // Bots, what a square costs to drive over: crossed or blown is known safe (a mine under a square goes off the
        // first time a car is on it), an untouched one may hide a mine; a step sideways costs a little on its own.
        const float BlownCost = 0.3f, SideStepCost = 1.2f;
        // What an untouched square costs the bot planning now: the bold ones break new ground sooner than follow the
        // tracks (so they don't all queue in one line).
        float untouchedCost = 5f;
        float[] planCost = System.Array.Empty<float>();
        int[] planFrom = System.Array.Empty<int>();
        int[] planPath = System.Array.Empty<int>();

        // Bots: a way through the next rows over the fewest untouched squares - the tyre tracks of the cars in front and
        // the craters they left - then onto its next square (the first one to the side, or two rows on while it goes
        // straight). Quicker on a way known to be safe. Past the finish: on to its far end, out of the way.
        // No map of the arena for bots: a long strip the mode routes square by square.
        public override bool BotsUseGrid => false;

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            untouchedCost = Mathf.Lerp(6f, 2.5f, Aggression(bot));
            var net = PartyModeNet.Instance;
            if (!playing || !net || net.CellCount != CellCount) return BotGoal.None;
            Vector3 position = bot.transform.position;
            if (finished.Contains(bot))
            {
                float lane = ((Mathf.Abs(bot.Slot) % columns) + 0.5f) * cell - HalfWidth;
                return BotGoal.DriveTo(center + new Vector3(lane, 0f, HalfLength + 28f), 0f).AvoidingCars();
            }
            Vector3 local = position - center;
            int column = Mathf.Clamp(Mathf.FloorToInt((local.x + HalfWidth) / cell), 0, columns - 1);
            int here = CellAt(position);
            // Still before the field (row -1) or on it.
            int row = here >= 0 ? here / columns : local.z < -HalfLength ? -1 : rows - 1;
            if (row >= rows - 1) return BotGoal.DriveTo(center + new Vector3(local.x, 0f, HalfLength + 20f), 14f).AvoidingCars();

            int depth = Mathf.Min(PlanRows, rows - 1 - row);
            if (planCost.Length < depth * columns)
            {
                planCost = new float[PlanRows * columns];
                planFrom = new int[PlanRows * columns];
            }
            for (int k = 0; k < depth; k++)
            {
                int r = row + 1 + k;
                for (int c = 0; c < columns; c++)
                {
                    float best = float.MaxValue;
                    int from = c;
                    for (int pc = Mathf.Max(0, c - 1); pc <= Mathf.Min(columns - 1, c + 1); pc++)
                    {
                        float before = k == 0 ? (pc == column ? 0f : float.MaxValue) : planCost[(k - 1) * columns + pc];
                        if (before == float.MaxValue) continue;
                        // A step to the side passes a corner: over one of the two squares beside it, the safer one.
                        float step = pc == c ? 0f : SideStepCost + Mathf.Min(SquareCost(net, r - 1, c), SquareCost(net, r, pc));
                        float total = before + step + (pc == column ? -0.01f : 0f); // ties: the way it already goes
                        if (total < best)
                        {
                            best = total;
                            from = pc;
                        }
                    }
                    planCost[k * columns + c] = best == float.MaxValue ? best : best + SquareCost(net, r, c);
                    planFrom[k * columns + c] = from;
                }
            }
            int end = column;
            for (int c = 0; c < columns; c++)
                if (planCost[(depth - 1) * columns + c] < planCost[(depth - 1) * columns + end] - 0.01f) end = c;
            // Back along the way, square by square, to the rows just ahead.
            if (planPath.Length < PlanRows) planPath = new int[PlanRows];
            for (int k = depth - 1; k >= 0; k--)
            {
                planPath[k] = end;
                end = planFrom[k * columns + end];
            }
            // Straight on: two rows ahead while the way goes straight there. The first square off to the side: there
            // first, not cutting across to the one beyond it.
            int ahead = depth > 1 && planPath[0] == column && planPath[1] == column ? 1 : 0;
            int target = row + 1 + ahead, aimColumn = planPath[ahead];
            bool safe = true;
            for (int k = 0; k <= ahead; k++) safe &= net.Cell((row + 1 + k) * columns + planPath[k]) != Untouched;
            Vector3 aim = CellMiddle(target * columns + aimColumn);
            if (target >= rows - 1) aim += Vector3.forward * 20f;
            // The risk is per square, not per second: no point crawling over them.
            return BotGoal.DriveTo(aim, safe ? 24f : 18f, boost: safe && ahead == 1).AvoidingCars();
        }

        // Bots: what one square costs on the way (outside the field: nothing).
        float SquareCost(PartyModeNet net, int r, int c)
        {
            if (r < 0 || r >= rows || c < 0 || c >= columns) return 0f;
            byte state = net.Cell(r * columns + c);
            return state == Crossed ? 0f : state == Blown ? BlownCost : untouchedCost;
        }

        public override string DescribeForPlayer(NetworkPlayer player)
        {
            if (player.ModeValue >= 100) return "Bitirdin!";
            return $"Yol: %{player.ModeValue}   ·   Teker izli kareler güvenli, krater olanlar patlamış   ·   R: son güvenli kareye dön";
        }
    }
}

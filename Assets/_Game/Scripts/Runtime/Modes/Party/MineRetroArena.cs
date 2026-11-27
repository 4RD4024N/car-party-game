using CarParty.Localization;
using System.Collections.Generic;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The rules of "Dev Mayın Avcısı" (MAYIN TARLASI) with no arena in them: a 16 x 16 square of 5 m cells (the strip's
    /// width twice over), start in the (0, 0) corner, finish in the opposite one. <see cref="Band"/> is a cell's distance
    /// along the diagonal; the corners' triangles hold no mines. A crossed cell's network byte carries the count of mines
    /// round it (<see cref="Opened"/>), so every machine shows the same number without knowing where the mines are.
    /// </summary>
    public static class MineRetroGrid
    {
        public const int Side = 16, Count = Side * Side;
        public const float Cell = 5f;
        public const int StartBand = 5, FinishBand = 25;
        /// <summary>Always this many, so every machine's counter knows what is left from the blown cells alone.</summary>
        public const int Mines = 56;
        public const byte Crossed = 1, Blown = 2;

        public static int Band(int index) => index % Side + index / Side;
        public static bool IsStart(int index) => Band(index) <= StartBand;
        public static bool IsFinish(int index) => Band(index) >= FinishBand;
        public static byte Opened(int count) => (byte)(Crossed | (count << 2));
        public static int StateOf(byte cell) => cell & 3;
        public static int CountOf(byte cell) => cell >> 2;

        /// <summary>Half way along the field, from its middle.</summary>
        public static Vector3 Middle(int index) =>
            new((index % Side + 0.5f) * Cell - Side * Cell * 0.5f, 0f, (index / Side + 0.5f) * Cell - Side * Cell * 0.5f);

        /// <summary>The field's progress on this cell, 0..99.</summary>
        public static int Progress(int index) =>
            Mathf.Clamp((Band(index) - StartBand) * 100 / (FinishBand - StartBand), 0, 99);

        // Sixteen starts in the start corner's triangle, in rows across the diagonal: 7, 5, 3 and 1. (distance along the
        // diagonal, the number in the row): 4.6 m apart across it.
        static readonly (float along, int count)[] StartRows = { (19f, 7), (13.5f, 5), (8.2f, 3), (3.4f, 1) };

        /// <summary>Where a slot starts, from the field's middle (facing the far corner, a yaw of 45).</summary>
        public static Vector3 StartOffset(int slot)
        {
            int i = Mathf.Abs(slot) % 16;
            foreach (var (along, count) in StartRows)
            {
                if (i >= count) { i -= count; continue; }
                float across = (i - (count - 1) * 0.5f) * 4.6f;
                const float S = 0.70711f;
                float half = Side * Cell * 0.5f;
                return new Vector3(-half + (along + across) * S, 0f, -half + (along - across) * S);
            }
            return Vector3.zero;
        }

        /// <summary>Host: where the mines are. Two safe ways from corner to corner, the rest shared out at random.</summary>
        public static bool[] Lay()
        {
            var safe = new bool[Count];
            SafeWay(safe, 0.62f);
            SafeWay(safe, 0.38f);
            var candidates = new List<int>(Count);
            for (int i = 0; i < Count; i++)
                if (!safe[i] && !IsStart(i) && !IsFinish(i)) candidates.Add(i);
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }
            var mines = new bool[Count];
            for (int i = 0; i < Mines && i < candidates.Count; i++) mines[candidates[i]] = true;
            return mines;
        }

        // A staircase from corner to corner, cell to side-by-side cell, so a car can always drive it square by square. It
        // leans to one side and now and then swaps, so the two ways wander apart.
        static void SafeWay(bool[] safe, float eastLean)
        {
            int c = 0, r = 0;
            safe[0] = true;
            while (c < Side - 1 || r < Side - 1)
            {
                if (Random.value < 0.2f) eastLean = 1f - eastLean;
                bool east = r == Side - 1 || (c < Side - 1 && Random.value < eastLean);
                if (east) c++;
                else r++;
                safe[r * Side + c] = true;
            }
        }

        /// <summary>The count of mines round every cell (a mine's neighbours), the classic eight.</summary>
        public static byte[] Counts(bool[] mines)
        {
            var counts = new byte[Count];
            for (int i = 0; i < Count; i++)
            {
                if (!mines[i]) continue;
                int c = i % Side, r = i / Side;
                for (int y = Mathf.Max(0, r - 1); y <= Mathf.Min(Side - 1, r + 1); y++)
                    for (int x = Mathf.Max(0, c - 1); x <= Mathf.Min(Side - 1, c + 1); x++)
                        if (x != c || y != r) counts[y * Side + x]++;
            }
            return counts;
        }

        /// <summary>Host: opens a cell; a cell with no mines round it opens its neighbours too (they cannot hold one).</summary>
        public static void Open(PartyModeNet net, byte[] counts, int index)
        {
            if (!net || counts == null || net.Cell(index) != 0) return;
            net.SetCell(index, Opened(counts[index]));
            if (counts[index] != 0) return;
            var open = new Stack<int>();
            open.Push(index);
            while (open.Count > 0)
            {
                int i = open.Pop();
                int c = i % Side, r = i / Side;
                for (int y = Mathf.Max(0, r - 1); y <= Mathf.Min(Side - 1, r + 1); y++)
                    for (int x = Mathf.Max(0, c - 1); x <= Mathf.Min(Side - 1, c + 1); x++)
                    {
                        int n = y * Side + x;
                        if (net.Cell(n) != 0) continue;
                        net.SetCell(n, Opened(counts[n]));
                        if (counts[n] == 0) open.Push(n);
                    }
            }
        }
    }

    /// <summary>
    /// Bots on the square: they read the numbers as a player would. Round an open number the unopened cells share its
    /// mines (less those already blown): none left means those cells are safe, as many left as cells means certain mines,
    /// else a share each. Each bot has a cost-to-finish over the whole grid from that, and takes the cheapest next cell.
    /// </summary>
    public sealed class MineRetroBots
    {
        const float ReplanSeconds = 0.35f;
        readonly float[] risk = new float[MineRetroGrid.Count];
        float riskUntil = -1f;

        sealed class Plan
        {
            public readonly float[] cost = new float[MineRetroGrid.Count], togo = new float[MineRetroGrid.Count];
            public float until = -1f;
        }
        readonly Dictionary<NetworkPlayer, Plan> plans = new();

        public void Clear()
        {
            plans.Clear();
            riskUntil = -1f;
        }

        static bool IsSafeGround(PartyModeNet net, int i) =>
            MineRetroGrid.IsFinish(i) || MineRetroGrid.StateOf(net.Cell(i)) != 0;

        void ReadNumbers(PartyModeNet net)
        {
            for (int i = 0; i < MineRetroGrid.Count; i++)
            {
                if (IsSafeGround(net, i))
                {
                    risk[i] = MineRetroGrid.StateOf(net.Cell(i)) == MineRetroGrid.Blown ? 0.03f : 0f;
                    continue;
                }
                bool proven = false;
                float share = 0f;
                bool seen = false;
                int c = i % MineRetroGrid.Side, r = i / MineRetroGrid.Side;
                for (int y = Mathf.Max(0, r - 1); y <= Mathf.Min(MineRetroGrid.Side - 1, r + 1); y++)
                    for (int x = Mathf.Max(0, c - 1); x <= Mathf.Min(MineRetroGrid.Side - 1, c + 1); x++)
                    {
                        int n = y * MineRetroGrid.Side + x;
                        byte number = net.Cell(n);
                        if (n == i || MineRetroGrid.StateOf(number) != MineRetroGrid.Crossed || MineRetroGrid.IsFinish(n)) continue;
                        Tally(net, n, out int blown, out int closed);
                        int left = MineRetroGrid.CountOf(number) - blown;
                        seen = true;
                        if (left <= 0) proven = true;
                        else share = Mathf.Max(share, closed > 0 ? (float)left / closed : 0f);
                    }
                risk[i] = proven ? 0.02f : !seen ? 0.25f : Mathf.Clamp01(share);
            }
        }

        static void Tally(PartyModeNet net, int number, out int blown, out int closed)
        {
            blown = closed = 0;
            int c = number % MineRetroGrid.Side, r = number / MineRetroGrid.Side;
            for (int y = Mathf.Max(0, r - 1); y <= Mathf.Min(MineRetroGrid.Side - 1, r + 1); y++)
                for (int x = Mathf.Max(0, c - 1); x <= Mathf.Min(MineRetroGrid.Side - 1, c + 1); x++)
                {
                    int n = y * MineRetroGrid.Side + x;
                    if (n == number) continue;
                    int state = MineRetroGrid.StateOf(net.Cell(n));
                    if (state == MineRetroGrid.Blown) blown++;
                    else if (state == 0 && !MineRetroGrid.IsFinish(n)) closed++;
                }
        }

        // Going to n from a side or a corner: its length, what n costs, and past a corner a share of the safer of the two
        // cells it clips.
        static float Step(float[] cost, int from, int to)
        {
            int dc = to % MineRetroGrid.Side - from % MineRetroGrid.Side, dr = to / MineRetroGrid.Side - from / MineRetroGrid.Side;
            if (dc == 0 || dr == 0) return 1f + cost[to];
            float clip = Mathf.Min(cost[from + dc], cost[from + dr * MineRetroGrid.Side]);
            return 1.41f + cost[to] + 0.35f * clip;
        }

        void Refresh(PartyModeNet net, Plan plan, float bold)
        {
            for (int i = 0; i < MineRetroGrid.Count; i++)
            {
                float danger = risk[i];
                plan.cost[i] = danger <= 0f ? 0f : danger >= 0.999f ? 60f : bold * (0.15f + danger * 2.2f);
                plan.togo[i] = MineRetroGrid.IsFinish(i) ? 0f : float.MaxValue;
            }
            // Sweeps both ways over the grid: settled after a few, as the costs run corner to corner.
            for (int pass = 0; pass < 6; pass++)
            {
                bool changed = false;
                int from = pass % 2 == 0 ? MineRetroGrid.Count - 1 : 0, to = pass % 2 == 0 ? -1 : MineRetroGrid.Count, by = pass % 2 == 0 ? -1 : 1;
                for (int i = from; i != to; i += by)
                {
                    if (MineRetroGrid.IsFinish(i)) continue;
                    int c = i % MineRetroGrid.Side, r = i / MineRetroGrid.Side;
                    float best = plan.togo[i];
                    for (int y = Mathf.Max(0, r - 1); y <= Mathf.Min(MineRetroGrid.Side - 1, r + 1); y++)
                        for (int x = Mathf.Max(0, c - 1); x <= Mathf.Min(MineRetroGrid.Side - 1, c + 1); x++)
                        {
                            int n = y * MineRetroGrid.Side + x;
                            if (n == i || plan.togo[n] == float.MaxValue) continue;
                            float via = Step(plan.cost, i, n) + plan.togo[n];
                            if (via < best) best = via;
                        }
                    if (best < plan.togo[i])
                    {
                        plan.togo[i] = best;
                        changed = true;
                    }
                }
                if (!changed) break;
            }
        }

        static int Next(Plan plan, int i)
        {
            int c = i % MineRetroGrid.Side, r = i / MineRetroGrid.Side;
            int pick = i;
            float best = float.MaxValue;
            for (int y = Mathf.Max(0, r - 1); y <= Mathf.Min(MineRetroGrid.Side - 1, r + 1); y++)
                for (int x = Mathf.Max(0, c - 1); x <= Mathf.Min(MineRetroGrid.Side - 1, c + 1); x++)
                {
                    int n = y * MineRetroGrid.Side + x;
                    if (n == i || plan.togo[n] == float.MaxValue) continue;
                    float via = Step(plan.cost, i, n) + plan.togo[n];
                    if (via < best)
                    {
                        best = via;
                        pick = n;
                    }
                }
            return pick;
        }

        /// <summary>
        /// Host: this bot's way on from <paramref name="local"/> (from the field's middle). <paramref name="bold"/> is what an unknown
        /// cell is worth to it, as the strip's bots have (the bolder ones break new ground).
        /// </summary>
        public BotGoal Goal(PartyModeNet net, NetworkPlayer bot, Vector3 centre, Vector3 local, float bold)
        {
            float now = Time.time;
            if (now >= riskUntil)
            {
                ReadNumbers(net);
                riskUntil = now + ReplanSeconds * 0.5f;
            }
            if (!plans.TryGetValue(bot, out var plan)) plans[bot] = plan = new Plan();
            if (now >= plan.until)
            {
                Refresh(net, plan, bold);
                plan.until = now + ReplanSeconds;
            }

            float half = MineRetroGrid.Side * MineRetroGrid.Cell * 0.5f;
            int c = Mathf.Clamp(Mathf.FloorToInt((local.x + half) / MineRetroGrid.Cell), 0, MineRetroGrid.Side - 1);
            int r = Mathf.Clamp(Mathf.FloorToInt((local.z + half) / MineRetroGrid.Cell), 0, MineRetroGrid.Side - 1);
            int here = r * MineRetroGrid.Side + c;
            int next = Next(plan, here);
            if (MineRetroGrid.IsFinish(next))
                return BotGoal.DriveTo(centre + MineRetroGrid.Middle(next), 13f).AvoidingCars();
            bool safe = IsSafeGround(net, next);
            int after = Next(plan, next);
            bool straight = after - next == next - here && !MineRetroGrid.IsFinish(after) && IsSafeGround(net, after);
            // Cells are short: a straight known way may run, a turn or the unknown is taken in hand.
            if (safe && straight) return BotGoal.DriveTo(centre + MineRetroGrid.Middle(after), 16f, boost: true).AvoidingCars();
            return BotGoal.DriveTo(centre + MineRetroGrid.Middle(next), safe ? 12f : 9f).AvoidingCars();
        }
    }

    /// <summary>
    /// The arena of "Dev Mayın Avcısı", a retro 90s desktop: a grey bevelled giant grid in a window frame, a title bar, red
    /// counters, a pixel smiley at the finish, a giant cursor drifting over it all, far windows and icons in a teal void.
    /// The view of the square lives here too: on every machine it reads the cells from <see cref="PartyModeNet"/> and swaps a raised
    /// key for an open one with its number, or the red one with its mine. Its only link back to the mode is the mode's
    /// own (this object is destroyed with the map).
    /// </summary>
    public sealed class MineRetroArena : MonoBehaviour
    {
        static readonly Color Grey = new(0.788f, 0.804f, 0.824f);     // #C9CDD2
        static readonly Color Pale = new(0.902f, 0.902f, 0.902f);     // #E6E6E6
        static readonly Color Seam = new(0.29f, 0.306f, 0.329f);      // #4A4E54
        static readonly Color Red = new(0.8f, 0.122f, 0.102f);        // #CC1F1A
        static readonly Color Ink = new(0.071f, 0.071f, 0.078f);      // #121214
        static readonly Color Lcd = new(0.949f, 0.2f, 0.2f);          // #F23333
        static readonly Color Teal = new(0f, 0.502f, 0.502f);         // the old desktop's own
        static readonly Color Blue = new(0.122f, 0.278f, 0.722f);     // #1F47B8
        static readonly Color Yellow = new(1f, 0.8f, 0.2f);           // #FFCC33
        static readonly Color[] NumberColours =
        {
            new(0.149f, 0.298f, 0.698f), new(0.2f, 0.451f, 0.259f), new(0.8f, 0.122f, 0.102f), new(0.09f, 0.141f, 0.22f),
            new(0.478f, 0.125f, 0.141f), new(0.29f, 0.647f, 0.557f), new(0.071f, 0.071f, 0.078f), new(0.42f, 0.451f, 0.502f),
        };

        const float WallHeight = 3.5f, WallBottom = -0.5f;
        const float DeadSeconds = 2.5f;

        GameMode mode;
        Vector3 centre;
        readonly GameObject[] raised = new GameObject[MineRetroGrid.Count];
        readonly GameObject[] overlay = new GameObject[MineRetroGrid.Count], number = new GameObject[MineRetroGrid.Count];
        readonly byte[] shown = new byte[MineRetroGrid.Count];
        readonly List<(Transform t, float speed)> spinners = new();

        Transform smileyHolder, cursor;
        Vector3 smileyRest;
        GameObject smile, dead, cool;
        float deadUntil;
        Vector3 cursorTarget;
        float clickUntil;
        TextMesh minesLabel, timeLabel;
        int minesShown = -1, timeShown = -1;
        float nextFinishCheck;
        bool someoneFinished;

        /// <summary>Every machine: the whole arena under <paramref name="root"/>, its centre at <paramref name="centre"/>.</summary>
        public static MineRetroArena Build(Transform root, Vector3 centre, GameMode mode)
        {
            var view = root.gameObject.AddComponent<MineRetroArena>();
            view.mode = mode;
            view.centre = centre;
            view.BuildFloor(root);
            view.BuildFrame(root);
            view.BuildSetPieces(root);
            view.BuildDesktop(root);
            view.BuildAir(root);
            return view;
        }

        // Invisible: stops cars, shows nothing.
        static GameObject Solid(Transform root, string name, Vector3 at, Vector3 size)
        {
            var go = ArenaKit.Box(root, name, at, size, Color.gray);
            go.GetComponent<Renderer>().enabled = false;
            return go;
        }

        void BuildFloor(Transform root)
        {
            float span = MineRetroGrid.Side * MineRetroGrid.Cell;
            // The floor the cars drive on: a flat top at 0, whatever the cells above and below it show. The plate in
            // the seams below it is the dark line between two keys.
            Solid(root, "RetroFloor", centre + new Vector3(0f, -0.5f, 0f), new Vector3(span + 4f, 1f, span + 4f));
            ArenaKit.Box(root, "RetroPlate", centre + new Vector3(0f, -0.8f, 0f), new Vector3(span + 3.6f, 1f, span + 3.6f), Seam, collider: false);
            for (int i = 0; i < MineRetroGrid.Count; i++)
            {
                Vector3 at = centre + MineRetroGrid.Middle(i);
                if (MineRetroGrid.IsFinish(i))
                {
                    Plate(root, "RetroFinish", at, 0.22f, -0.14f, Pale, "MineRetroCellFinish");
                    continue;
                }
                raised[i] = Plate(root, "RetroCell", at, 0.25f, -0.125f, Grey, "MineRetroCell");
            }
        }

        static GameObject Plate(Transform root, string name, Vector3 at, float height, float y, Color colour, string art) =>
            ArenaKit.Box(root, name, at + new Vector3(0f, y, 0f), new Vector3(4.97f, height, 4.97f), colour, collider: false, art: art);

        void BuildFrame(Transform root)
        {
            float half = MineRetroGrid.Side * MineRetroGrid.Cell * 0.5f;
            // Each wall's -X (its field side) to the field: east is unturned, the others a quarter on each.
            for (int k = 0; k < 4; k++)
            {
                float along = -half + 10f + k * 20f;
                Wall(root, new Vector3(half + 1f, 0f, along), 0f);
                Wall(root, new Vector3(-half - 1f, 0f, along), 180f);
                Wall(root, new Vector3(along, 0f, half + 1f), -90f);
                Wall(root, new Vector3(along, 0f, -half - 1f), 90f);
            }
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    ArenaKit.Box(root, "RetroCorner", centre + new Vector3(sx * (half + 1f), 1.3f, sz * (half + 1f)), new Vector3(2.3f, 3.6f, 2.3f), Grey,
                        art: "MineRetroCorner");
            // The shell over the frame: taller than any throw, closed by a roof.
            float reach = half + 4.2f;
            Solid(root, "RetroShell", centre + new Vector3(reach, 12.5f, 0f), new Vector3(2f, 26f, reach * 2f + 2f));
            Solid(root, "RetroShell", centre + new Vector3(-reach, 12.5f, 0f), new Vector3(2f, 26f, reach * 2f + 2f));
            Solid(root, "RetroShell", centre + new Vector3(0f, 12.5f, reach), new Vector3(reach * 2f + 2f, 26f, 2f));
            Solid(root, "RetroShell", centre + new Vector3(0f, 12.5f, -reach), new Vector3(reach * 2f + 2f, 26f, 2f));
            Solid(root, "RetroRoof", centre + new Vector3(0f, 25.5f, 0f), new Vector3(reach * 2f + 2f, 1f, reach * 2f + 2f));
        }

        void Wall(Transform root, Vector3 at, float yaw) =>
            ArenaKit.Box(root, "RetroWall", centre + at + new Vector3(0f, WallBottom + WallHeight * 0.5f, 0f), new Vector3(2f, WallHeight, 20f), Grey,
                Quaternion.Euler(0f, yaw, 0f), art: "MineRetroWall");

        void BuildSetPieces(Transform root)
        {
            float half = MineRetroGrid.Side * MineRetroGrid.Cell * 0.5f;
            // The title bar over the north wall. Its front (the model's -Y, the box's -Z) to the field; left of the smiley.
            Vector3 bar = centre + new Vector3(-2f, 7.05f, half + 3.4f);
            ArenaKit.Box(root, "RetroTitle", bar, new Vector3(80f, 8f, 1.2f), Blue, collider: false, art: "MineRetroTitleBar");
            // 5 cm before the bar's blue plane, 0.4 off the box's middle.
            ArenaKit.Label(root, "RetroTitleText", bar + new Vector3(-22f, 0f, -0.45f), Quaternion.identity, Loc.T("map.mine.1"), 0.55f, Color.white);

            // The two red counters on the east wall, facing the field.
            Quaternion toWest = Quaternion.Euler(0f, 90f, 0f);
            minesLabel = Counter(root, new Vector3(half + 3f, 6.4f, -18f), toWest);
            timeLabel = Counter(root, new Vector3(half + 3f, 6.4f, 18f), toWest);

            // The smiley above the finish corner, turned to the start corner: three faces, one shown.
            smileyRest = centre + new Vector3(half + 4f, 9.2f, half + 4f);
            var holder = new GameObject("RetroSmiley");
            holder.transform.SetParent(root, false);
            holder.transform.position = smileyRest;
            smileyHolder = holder.transform;
            smile = Smiley("MineRetroSmiley");
            dead = Smiley("MineRetroSmileyDead");
            cool = Smiley("MineRetroSmileyCool");
            dead.SetActive(false);
            cool.SetActive(false);

            // The cursor, tip up, tilted toward the start corner. It flies free of the cars' cameras (see Update).
            cursorTarget = centre + new Vector3(0f, 16f, 0f);
            cursor = ArenaKit.Box(root, "RetroCursor", cursorTarget, new Vector3(12f, 1.5f, 19f), Pale,
                Quaternion.Euler(-38f, 45f, 0f), collider: false, art: "MineRetroCursor").transform;
        }

        GameObject Smiley(string art) =>
            ArenaKit.Box(smileyHolder, art, smileyRest, new Vector3(10f, 10f, 2f), Yellow, Quaternion.Euler(0f, 45f, 0f), collider: false, art: art);

        TextMesh Counter(Transform root, Vector3 at, Quaternion facing)
        {
            ArenaKit.Box(root, "RetroLcd", centre + at, new Vector3(14f, 6f, 1.5f), Ink, facing, collider: false, art: "MineRetroLcd");
            // 5 cm before the housing's black plate, which is 0.5 off the box's middle.
            return ArenaKit.Label(root, "RetroLcdText", centre + at + facing * new Vector3(0f, 0f, -0.55f), facing, "000", 0.6f, Lcd);
        }

        void BuildDesktop(Transform root)
        {
            // The void: a desktop 40 m below, the fog and the sky its colour.
            ArenaKit.Box(root, "RetroDesktop", centre + new Vector3(0f, -40.5f, 0f), new Vector3(1600f, 1f, 1600f), Teal, collider: false);
            // Far windows, facing the field, above the frame from any place on the floor.
            foreach (var at in new[] { new Vector3(-70f, 58f, 190f), new Vector3(200f, 32f, -60f), new Vector3(-190f, 28f, 40f), new Vector3(30f, 28f, -200f) })
                Far(root, "MineRetroWindow", at, new Vector3(70f, 50f, 2f), Grey);
            // The bar along the eastern horizon.
            Far(root, "MineRetroTaskbar", new Vector3(250f, 4f, 0f), new Vector3(400f, 10f, 3.1f), Grey);
            // The icons, turning slowly.
            var icons = new (string key, Vector3 at, Vector3 size)[]
            {
                ("MineRetroIconFolder", new Vector3(118f, 26f, 118f), new Vector3(16f, 13f, 3f)),
                ("MineRetroIconDisk", new Vector3(170f, 34f, 62f), new Vector3(14f, 14f, 2.1f)),
                ("MineRetroIconBin", new Vector3(58f, 36f, 165f), new Vector3(10f, 14f, 10f)),
                ("MineRetroIconFolder", new Vector3(-132f, 20f, 112f), new Vector3(16f, 13f, 3f)),
                ("MineRetroIconDisk", new Vector3(140f, 18f, -128f), new Vector3(14f, 14f, 2.1f)),
                ("MineRetroIconBin", new Vector3(-118f, 16f, -132f), new Vector3(10f, 14f, 10f)),
            };
            for (int k = 0; k < icons.Length; k++)
            {
                var icon = ArenaKit.Box(root, icons[k].key, centre + icons[k].at, icons[k].size, Grey, Quaternion.Euler(0f, k * 67f, 0f), collider: false, art: icons[k].key);
                spinners.Add((icon.transform, k % 2 == 0 ? 14f : -11f));
            }
        }

        void Far(Transform root, string key, Vector3 at, Vector3 size, Color colour)
        {
            Vector3 away = new(at.x, 0f, at.z);
            ArenaKit.Box(root, key, centre + at, size, colour, Quaternion.LookRotation(away.normalized), collider: false, art: key);
        }

        void BuildAir(Transform root)
        {
            var air = new GameObject("Atmosphere");
            air.transform.SetParent(root, false);
            air.transform.position = centre;
            // A flat office light from up-left, teal air and no real sky: the screen's own colours.
            air.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky()
                .Configure(new Vector3(52f, -35f, 0f), new Color(1f, 0.98f, 0.95f), 1.15f, Teal, 0.0016f, Teal,
                    new Color(0.62f, 0.72f, 0.72f), new Color(0.62f, 0.66f, 0.66f), new Color(0.4f, 0.5f, 0.5f), 1.1f);
        }

        // ================= The view, every machine =================

        void Update()
        {
            float now = Time.time;
            for (int k = 0; k < spinners.Count; k++) spinners[k].t.Rotate(0f, spinners[k].speed * Time.deltaTime, 0f, Space.World);

            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool live = net && gm && gm.IsSpawned && gm.Mode == mode && net.CellCount == MineRetroGrid.Count
                        && (gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd);
            int blown = 0;
            for (int i = 0; i < MineRetroGrid.Count; i++)
            {
                byte cell = live ? net.Cell(i) : (byte)0;
                if (MineRetroGrid.StateOf(cell) == MineRetroGrid.Blown) blown++;
                if (cell == shown[i] || MineRetroGrid.IsFinish(i)) continue;
                bool newlyBlown = MineRetroGrid.StateOf(cell) == MineRetroGrid.Blown && MineRetroGrid.StateOf(shown[i]) != MineRetroGrid.Blown;
                shown[i] = cell;
                ShowCell(i, cell);
                if (newlyBlown)
                {
                    deadUntil = now + DeadSeconds;
                    cursorTarget = centre + MineRetroGrid.Middle(i) + new Vector3(0f, 12f, 0f);
                    clickUntil = now + DeadSeconds;
                }
            }

            if (now >= nextFinishCheck)
            {
                nextFinishCheck = now + 0.25f;
                someoneFinished = false;
                if (live)
                    foreach (var p in NetworkPlayer.All)
                        if (p && p.ModeValue >= 100) { someoneFinished = true; break; }
            }
            bool isDead = now < deadUntil && live;
            SetActiveIfChanged(dead, isDead);
            SetActiveIfChanged(cool, !isDead && someoneFinished);
            SetActiveIfChanged(smile, !isDead && !someoneFinished);
            smileyHolder.position = smileyRest + new Vector3(0f, Mathf.Sin(now * 1.4f) * 0.35f, 0f);

            // The cursor: a slow drift across the screen, off to a cell that just blew and back.
            Vector3 drift = centre + new Vector3(Mathf.Sin(now * 0.21f) * 30f, 16f + Mathf.Sin(now * 1.1f) * 1.5f, Mathf.Sin(now * 0.13f + 1f) * 30f);
            Vector3 goal = now < clickUntil ? cursorTarget + new Vector3(0f, Mathf.Sin(now * 9f) * 0.8f, 0f) : drift;
            cursor.position = Vector3.Lerp(cursor.position, goal, 1f - Mathf.Exp(-Time.deltaTime * (now < clickUntil ? 3f : 0.8f)));

            int left = Mathf.Max(0, MineRetroGrid.Mines - blown);
            if (left != minesShown)
            {
                minesShown = left;
                minesLabel.text = left.ToString("000");
            }
            int seconds = live && mode ? Mathf.Clamp(Mathf.CeilToInt(mode.TimeRemaining), 0, 999) : 0;
            if (seconds != timeShown)
            {
                timeShown = seconds;
                timeLabel.text = seconds.ToString("000");
            }
        }

        static void SetActiveIfChanged(GameObject go, bool on)
        {
            if (go.activeSelf != on) go.SetActive(on);
        }

        void ShowCell(int i, byte cell)
        {
            int state = MineRetroGrid.StateOf(cell);
            if (raised[i]) raised[i].SetActive(state == 0);
            if (overlay[i])
            {
                Destroy(overlay[i]);
                overlay[i] = null;
            }
            if (number[i])
            {
                Destroy(number[i]);
                number[i] = null;
            }
            if (state == 0) return;
            Vector3 at = centre + MineRetroGrid.Middle(i);
            var parent = transform;
            if (state == MineRetroGrid.Blown)
            {
                overlay[i] = Plate(parent, "RetroBlown", at, 0.27f, -0.115f, Red, "MineRetroCellBlown");
                return;
            }
            overlay[i] = Plate(parent, "RetroOpen", at, 0.22f, -0.14f, Pale, "MineRetroCellOpen");
            int count = MineRetroGrid.CountOf(cell);
            if (count < 1 || count > 8) return;
            // The decal rung: 3 cm over the open cell's top (-0.03), 2 cm thick. Its "up" along the grid's +Z.
            number[i] = ArenaKit.Box(parent, "RetroNumber", at + new Vector3(0f, 0.01f, 0f), new Vector3(3f, 0.02f, 3.8f), NumberColours[count - 1],
                collider: false, art: "MineRetroNumber" + count);
        }
    }
}

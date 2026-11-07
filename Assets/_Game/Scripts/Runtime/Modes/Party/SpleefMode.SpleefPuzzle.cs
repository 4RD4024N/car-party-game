using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Dev Yapboz: the collapsing floor as a giant jigsaw on a wooden table, under a banker's lamp, its picture half done.
    /// Four islands of (side - 3) / 2 cells a side (11 x 11 on the 25 x 25 floor), three cells apart, joined in a ring by
    /// four bridges two cells wide and three long: the only links, so breaking them strands whoever is across. The rest of
    /// the grid is carved away at the start of the round. ArtSource/Maps/_build/SpleefPuzzle.py makes the models.
    /// The cell's collider stays the game's plain square; its look is a true jigsaw piece, wider than the cell by its two
    /// knobs (they lie in the sockets of the two neighbours, every other cell turned a quarter so they meet).
    /// </summary>
    public partial class SpleefMode
    {
        const int PuzzleArena = 3;
        const int PuzzleSide = 25;

        // The table's top under the floor: the kill plane (fallDepth 8) and 20 m of air below it.
        const float PuzzleTableTop = -28f;
        const float PuzzleSink = 0.06f; // props with no bottom face go through the plank tops (the table's top is 5 cm above them)
        static readonly Vector3 PuzzlePieceSize = new(10.52f, 1f, 7.92f);

        // A cell's look, by where it lies in the picture: the two north islands are sky and peaks, the south-west a lake,
        // the south-east a meadow; the outer corner of each is still the bare card. Keys of SpleefPuzzle.py; colours for the shards.
        const string PuzzleBack = "SpleefPuzzleCell", PuzzleBridge = "SpleefPuzzleCellBridge", PuzzleSky = "SpleefPuzzleCellSky",
            PuzzleCloud = "SpleefPuzzleCellCloud", PuzzleSun = "SpleefPuzzleCellSun", PuzzlePeak = "SpleefPuzzleCellPeak",
            PuzzleForest = "SpleefPuzzleCellForest", PuzzleMeadow = "SpleefPuzzleCellMeadow", PuzzleFlower = "SpleefPuzzleCellFlower",
            PuzzleLake = "SpleefPuzzleCellLake";

        static Color PuzzlePaintColor(string key) => key switch
        {
            PuzzleBridge => new Color(0.78f, 0.25f, 0.23f),
            PuzzleSky => new Color(0.55f, 0.75f, 0.9f),
            PuzzleCloud => new Color(0.66f, 0.82f, 1f),
            PuzzleSun => new Color(0.98f, 0.85f, 0.25f),
            PuzzlePeak => new Color(0.44f, 0.5f, 0.58f),
            PuzzleForest => new Color(0.24f, 0.54f, 0.28f),
            PuzzleMeadow or PuzzleFlower => new Color(0.56f, 0.76f, 0.35f),
            PuzzleLake => new Color(0.2f, 0.5f, 0.75f),
            _ => new Color(0.71f, 0.65f, 0.52f),
        };

        // ================= The shape =================

        int PuzzleIsland => (ArenaSide - 3) / 2;
        int PuzzleBridgeRow => PuzzleIsland * 2 / 3;

        // Which side of the gap a row of cells is on: 0, 1, or -1 in the gap.
        int PuzzleBand(int i) => i < PuzzleIsland ? 0 : i >= PuzzleIsland + 3 ? 1 : -1;

        // The island a cell is on, 0-3 (south-west, south-east, north-west, north-east), or -1 on a bridge or in the gap.
        int PuzzleIslandOf(int x, int z)
        {
            int bx = PuzzleBand(x), bz = PuzzleBand(z);
            return bx < 0 || bz < 0 ? -1 : bx + bz * 2;
        }

        int PuzzleIslandAt(int cell) => cell < 0 ? -1 : PuzzleIslandOf(cell % ArenaSide, cell / ArenaSide);

        bool PuzzleOnBridgeLane(int i)
        {
            int b = PuzzleBridgeRow, far = ArenaSide - 1 - b;
            return i == b || i == b + 1 || i == far || i == far - 1;
        }

        bool PuzzleOnBridge(int x, int z)
        {
            bool gapX = PuzzleBand(x) < 0, gapZ = PuzzleBand(z) < 0;
            return gapX != gapZ && PuzzleOnBridgeLane(gapX ? z : x);
        }

        /// <summary>The cells this floor never had: everything between the islands but the bridges.</summary>
        bool PuzzleCarved(int x, int z) => PuzzleIslandOf(x, z) < 0 && !PuzzleOnBridge(x, z);

        // Bridge k (0 south, 1 north, 2 west, 3 east), a step along it, a lane across it.
        int PuzzleBridgeCell(int k, int step, int lane)
        {
            int along = PuzzleIsland + step, b = PuzzleBridgeRow;
            return k switch
            {
                0 => (b + lane) * ArenaSide + along,
                1 => (ArenaSide - 1 - b - lane) * ArenaSide + along,
                2 => along * ArenaSide + b + lane,
                _ => along * ArenaSide + (ArenaSide - 1 - b - lane),
            };
        }

        static readonly (int a, int b)[] PuzzleBridgeJoins = { (0, 1), (2, 3), (0, 2), (1, 3) };

        /// <summary>Host, after the launchers are placed: a bridge is a plain way across, never a launcher.</summary>
        void PuzzleClearBridgeLaunchers(PartyModeNet net)
        {
            if (!net.IsServer) return;
            for (int k = 0; k < 4; k++)
            for (int step = 0; step < 3; step++)
            for (int lane = 0; lane < 2; lane++)
            {
                int cell = PuzzleBridgeCell(k, step, lane);
                if (IsLauncher(net.Cell(cell))) net.SetCell(cell, PartyModeNet.MakeCell(PartyModeNet.Solid, 0));
            }
        }

        // Every ring but the last two: what is left is 2 x 2 at each island's inner corner, the bridges gone at rings 7 and 8.
        int PuzzleClosingRings => Mathf.Max(0, (ArenaSide - 7) / 2);

        /// <summary>Round the islands in turn, opposite corners first, so even two cars start across the map.</summary>
        Pose PuzzleSpawnPose(int slot)
        {
            var players = new List<int>();
            foreach (var p in CarParty.Players.NetworkPlayer.All)
                if (p) players.Add(p.Slot);
            players.Sort();
            int rank = Mathf.Max(0, players.IndexOf(slot));
            int island = PuzzleSpawnOrder[rank % 4];
            var spot = PuzzleSpawnSpots[rank / 4 % PuzzleSpawnSpots.Length];
            int n = PuzzleIsland, reach = Mathf.Max(1, n / 2 - 1);
            int x = (island % 2 == 0 ? 0 : n + 3) + n / 2 + Mathf.Clamp(spot.x, -reach, reach);
            int z = (island / 2 == 0 ? 0 : n + 3) + n / 2 + Mathf.Clamp(spot.y, -reach, reach);
            Vector3 position = CellCenter(z * ArenaSide + x) + Vector3.up * 0.6f;
            return new Pose(position, ArenaKit.Flat(center - position));
        }

        static readonly int[] PuzzleSpawnOrder = { 0, 3, 1, 2 };
        static readonly Vector2Int[] PuzzleSpawnSpots =
        {
            new(0, 0), new(2, 2), new(-2, -2), new(2, -2), new(-2, 2), new(0, 3),
        };

        // ================= A piece's look =================

        string PuzzlePaint(int x, int z)
        {
            if (PuzzleOnBridge(x, z)) return PuzzleBridge;
            int bx = PuzzleBand(x), bz = PuzzleBand(z), n = PuzzleIsland;
            if (bx < 0 || bz < 0) return PuzzleBack;
            int u = bx == 0 ? x : x - n - 3, v = bz == 0 ? z : z - n - 3;
            float h = Hash(x, z), up = v / (float)Mathf.Max(1, n - 1);
            // The sun, whole, on the north-east island: two by two, inward of that island's bare corner.
            int sun = n / 2;
            if (bx == 1 && bz == 1 && (u == sun || u == sun + 1) && (v == sun || v == sun + 1)) return PuzzleSun;
            // Not done yet: the outer corner (a different size each island) and a few gaps here and there.
            int fromOuterX = bx == 0 ? u : n - 1 - u, fromOuterZ = bz == 0 ? v : n - 1 - v;
            if (fromOuterX + fromOuterZ < 3 + (bx + bz) || h < 0.06f) return PuzzleBack;
            if (bz == 1)
            {
                if (up > 0.62f) return h < 0.4f ? PuzzleCloud : PuzzleSky;
                if (up > 0.25f) return h < 0.72f ? PuzzlePeak : PuzzleSky;
                return h < 0.72f ? PuzzleForest : PuzzlePeak;
            }
            if (bx == 0) return up > 0.7f ? PuzzleForest : h < 0.85f ? PuzzleLake : PuzzleForest;
            if (up > 0.7f) return PuzzleLake;
            if (up > 0.35f) return PuzzleMeadow;
            return h < 0.5f ? PuzzleFlower : PuzzleMeadow;
        }

        /// <summary>
        /// Puts the jigsaw piece on a floor cell (built with no art): a look of its own size inside the cell, so the
        /// collider stays the plain square and the floor view carries the look with the cell's panel.
        /// </summary>
        void PuzzleDressCell(GameObject cell, int x, int z)
        {
            string key = PuzzlePaint(x, z);
            if (!ArenaKit.HasModel(key))
            {
                cell.GetComponent<Renderer>().sharedMaterial = ArenaKit.Lit(PuzzlePaintColor(key));
                return;
            }
            var turn = Quaternion.Euler(0f, (x + z) % 2 == 0 ? 0f : 90f, 0f);
            var look = Prop(root, "Piece", cell.transform.position, PuzzlePieceSize, PuzzlePaintColor(key), turn, key);
            look.transform.SetParent(cell.transform, true);
            cell.GetComponent<Renderer>().enabled = false;
        }

        // ================= Bots: the chokepoints =================

        readonly int[] puzzleLand = new int[4];
        readonly bool[] puzzleBridgeUp = new bool[4];
        int puzzleCountedAt = -1;

        const int PuzzleLowLand = 30;

        void PuzzleCount(PartyModeNet net)
        {
            if (puzzleCountedAt == Time.frameCount) return;
            puzzleCountedAt = Time.frameCount;
            for (int i = 0; i < 4; i++) puzzleLand[i] = 0;
            for (int i = 0; i < CellCount; i++)
            {
                int island = PuzzleIslandAt(i);
                if (island >= 0 && PartyModeNet.StateOf(net.Cell(i)) == PartyModeNet.Solid) puzzleLand[island]++;
            }
            for (int k = 0; k < 4; k++)
            {
                bool up = true;
                for (int step = 0; step < 3; step++)
                    up &= PartyModeNet.StateOf(net.Cell(PuzzleBridgeCell(k, step, 0))) == PartyModeNet.Solid
                          || PartyModeNet.StateOf(net.Cell(PuzzleBridgeCell(k, step, 1))) == PartyModeNet.Solid;
                puzzleBridgeUp[k] = up;
            }
        }

        /// <summary>
        /// A bot's liking for ending its route on a cell here. A bridge is for crossing, not for stopping, unless a bold
        /// bot means to break it behind a rival; more land is better than less; on an island running out of land the way
        /// to a bridge still up is the way to go. (The route itself is the mode's: breadth-first over solid cells, so it
        /// already goes round a broken lane and never over a broken bridge.)
        /// </summary>
        float PuzzleRouteBonus(int cell, int start, PartyModeNet net, float bold, List<Vector3> others)
        {
            PuzzleCount(net);
            int mine = PuzzleIslandAt(start), there = PuzzleIslandAt(cell);
            if (there < 0)
            {
                if (bold <= 0.5f || mine < 0) return -10f;
                foreach (var o in others)
                {
                    int theirs = PuzzleIslandAt(CellAt(o));
                    if (theirs >= 0 && theirs != mine && puzzleLand[theirs] <= puzzleLand[mine]) return 6f * bold;
                }
                return -10f;
            }
            int land = mine >= 0 ? puzzleLand[mine] : 0;
            float bonus = Mathf.Clamp((puzzleLand[there] - land) * 0.12f, -6f, 10f);
            if (there == mine && land < PuzzleLowLand)
            {
                float nearest = float.MaxValue;
                Vector3 at = CellCenter(cell);
                for (int k = 0; k < 4; k++)
                {
                    var (a, b) = PuzzleBridgeJoins[k];
                    if (!puzzleBridgeUp[k] || (a != mine && b != mine)) continue;
                    nearest = Mathf.Min(nearest, Vector3.Distance(at, CellCenter(PuzzleBridgeCell(k, 1, 0))));
                }
                if (nearest < float.MaxValue) bonus -= nearest * 0.25f;
            }
            return bonus;
        }

        // ================= Scenery (every machine) =================

        Vector3 PuzzleOnTable(float x, float height, float z) => center + new Vector3(x, PuzzleTableTop + height, z);

        void PuzzleTable()
        {
            var s = Scenery("PuzzleTable");
            var wood = new Color(0.6f, 0.44f, 0.25f);

            // The table, its legs going down into the dark room; a carpet far below that.
            Prop(s, "Table", PuzzleOnTable(0f, -120f, 0f), new Vector3(720f, 240f, 720f), wood, art: "SpleefPuzzleTable", shadows: false);
            Sheet(s, "RoomFloor", -PuzzleTableTop + 245f, 3000f, new Color(0.12f, 0.06f, 0.05f), 0.5f);

            PuzzlePegs(s, wood);
            PuzzleLid(s);
            PuzzleProps(s);
            PuzzleLoosePieces(s);
            PuzzleLamp(s);

            // Dust in the lamplight, over each island.
            for (int i = 0; i < 4; i++)
            {
                int n = PuzzleIsland;
                int x = (i % 2 == 0 ? 0 : n + 3) + n / 2, z = (i / 2 == 0 ? 0 : n + 3) + n / 2;
                var motes = new GameObject("Dust").transform;
                motes.SetParent(s, false);
                motes.position = CellCenter(z * ArenaSide + x) + Vector3.up * 10f;
                FxEmitters.Sparkle(motes, Half * 0.4f, new Color(1f, 0.85f, 0.55f));
            }

            // Evening indoors: one warm light from the lamp's side, the room's brown dark all round, the picture still readable.
            var air = new GameObject("Atmosphere");
            air.transform.SetParent(root, false);
            air.transform.position = center;
            air.AddComponent<DriftAtmosphere>().Within(800f).ClearToSky()
                .Configure(new Vector3(58f, 130f, 0f), new Color(1f, 0.82f, 0.58f), 1.25f, new Color(0.16f, 0.1f, 0.07f), 0.0028f,
                    new Color(0.12f, 0.075f, 0.05f), new Color(0.55f, 0.42f, 0.32f), new Color(0.5f, 0.36f, 0.24f), new Color(0.3f, 0.2f, 0.13f), 1f);
        }

        // Wooden pegs from the table up to the islands' undersides: thin, so a hole in the floor shows no ledge to land on.
        void PuzzlePegs(Transform s, Color wood)
        {
            float top = -1.25f, height = top - PuzzleTableTop + 0.5f;
            void Peg(Vector3 over)
            {
                Vector3 at = new(over.x, center.y + top - height * 0.5f, over.z);
                ArenaKit.Cylinder(s, "Peg", at, 5f, height, wood);
            }
            int n = PuzzleIsland;
            for (int i = 0; i < 4; i++)
            {
                int ox = i % 2 == 0 ? 0 : n + 3, oz = i / 2 == 0 ? 0 : n + 3;
                foreach (var (u, v) in new[] { (n / 2, n / 2), (1, 1), (n - 2, 1), (1, n - 2), (n - 2, n - 2) })
                    Peg(CellCenter((oz + v) * ArenaSide + ox + u));
            }
            for (int k = 0; k < 4; k++) Peg(CellCenter(PuzzleBridgeCell(k, 1, 0)));
        }

        // The box lid with the finished picture, leaning on its strut at the north end, facing the floor. Its origin in
        // SpleefPuzzle.py is the front bottom edge; the report gives the box round it.
        void PuzzleLid(Transform s)
        {
            float edgeZ = Half + 70f;
            Prop(s, "BoxLid", PuzzleOnTable(0f, 56.551f, edgeZ + 37.995f), new Vector3(170f, 119.942f, 75.99f), new Color(0.78f, 0.25f, 0.23f),
                art: "SpleefPuzzleBox");
            // On the band at the top of the lid: 106 m up its slope, leaning back 20 degrees, 1 m off its face.
            float lean = 20f * Mathf.Deg2Rad, v = 106f, off = 1f;
            Vector3 at = PuzzleOnTable(0f, Mathf.Cos(lean) * v + Mathf.Sin(lean) * off, edgeZ + Mathf.Sin(lean) * v - Mathf.Cos(lean) * off);
            ArenaKit.Label(s, "BoxTitle", at, Quaternion.Euler(20f, 0f, 0f), "DEV YAPBOZ", 2f, new Color(1f, 0.87f, 0.4f));
        }

        void PuzzleProps(Transform s)
        {
            // A Turkish tea glass, steaming, on the east side.
            Vector3 glass = PuzzleOnTable(Half + 65f, 36f - PuzzleSink, -20f);
            Prop(s, "TeaGlass", glass, new Vector3(72f, 72f, 72f), new Color(0.59f, 0.19f, 0.16f), art: "SpleefPuzzleTea");
            FxEmitters.SmokeColumn(s, glass + Vector3.up * 37f, 3f);
            // Two pencils down on the south side.
            var pencil = new Vector3(150f, 12.124f, 14f);
            Prop(s, "Pencil", PuzzleOnTable(-50f, 6.062f - PuzzleSink, -Half - 70f), pencil, new Color(0.96f, 0.8f, 0.1f), Quaternion.Euler(0f, 20f, 0f), "SpleefPuzzlePencil");
            Prop(s, "Pencil", PuzzleOnTable(96f, 6.062f - PuzzleSink, -Half - 78f), pencil, new Color(0.96f, 0.8f, 0.1f), Quaternion.Euler(0f, -35f, 0f), "SpleefPuzzlePencil");
        }

        // The rest of the jigsaw on the table: a corner already put together, and pieces waiting about.
        void PuzzleLoosePieces(Transform s)
        {
            float lift = 0.52f;
            for (int a = 0; a < 6; a++)
            for (int b = 0; b < 5; b++)
            {
                string key = PuzzlePaint(a + 1, b + 1);
                var turn = Quaternion.Euler(0f, (a + b) % 2 == 0 ? 0f : 90f, 0f);
                Prop(s, "Done", PuzzleOnTable(180f + a * cellSize, lift, -190f + b * cellSize), PuzzlePieceSize, PuzzlePaintColor(key), turn, key, false);
            }
            var rng = new System.Random(23);
            string[] keys = { PuzzleSky, PuzzleLake, PuzzleMeadow, PuzzleBack, PuzzlePeak, PuzzleForest, PuzzleCloud, PuzzleBack };
            Vector2[] places =
            {
                new(-140f, -150f), new(-168f, -132f), new(-190f, -168f), new(-120f, -205f), new(215f, 30f), new(240f, -10f), new(230f, 70f), new(200f, 95f),
                new(-230f, -40f), new(-255f, 10f), new(-215f, -90f), new(120f, 190f), new(150f, 175f), new(-130f, 205f), new(-150f, 170f), new(20f, -225f),
            };
            for (int i = 0; i < places.Length; i++)
            {
                string key = keys[i % keys.Length];
                // Far enough apart never to overlap, each a little higher all the same.
                var turn = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                Prop(s, "Loose", PuzzleOnTable(places[i].x, lift + 0.02f * (i % 5), places[i].y), PuzzlePieceSize, PuzzlePaintColor(key), turn, key, false);
            }
        }

        // The signature piece: a brass banker's lamp, its foot off the west side, its green shade out over the floor.
        // Its light trembles, its pull chain sways, moths go round under it.
        void PuzzleLamp(Transform s)
        {
            const float foot = 60f; // z
            float footX = -Half - 70f;
            Prop(s, "Lamp", PuzzleOnTable(footX + 56.8f, 78f - PuzzleSink, foot), new Vector3(165.6f, 156f, 69.2f), new Color(0.71f, 0.54f, 0.13f), art: "SpleefPuzzleLamp");
            Vector3 bulb = PuzzleOnTable(footX + 105f, 128f, foot);

            var light = new GameObject("LampLight").AddComponent<Light>();
            light.transform.SetParent(s, false);
            light.transform.position = bulb + Vector3.down * 6f;
            light.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(center - bulb, Vector3.down * 100f, 0.5f));
            light.type = LightType.Spot;
            light.spotAngle = 130f;
            light.innerSpotAngle = 70f;
            light.range = 340f;
            light.intensity = 14000f;
            light.color = new Color(1f, 0.8f, 0.52f);
            light.shadows = LightShadows.None;

            // The chain hangs from inside the shade, past its rim.
            var chain = new GameObject("PullChain").transform;
            chain.SetParent(s, false);
            chain.position = bulb + new Vector3(20f, 6f, 0f);
            var brass = new Color(0.85f, 0.7f, 0.15f);
            ArenaKit.Cylinder(chain, "Links", chain.position + Vector3.down * 16f, 0.9f, 32f, brass);
            ArenaKit.Cylinder(chain, "Bob", chain.position + Vector3.down * 33f, 4f, 3.4f, brass);

            var moths = new Transform[3];
            for (int i = 0; i < moths.Length; i++)
                moths[i] = Prop(s, "Moth", bulb, new Vector3(5f, 0.3f, 2.4f), new Color(0.7f, 0.62f, 0.5f), shadows: false).transform;
            s.gameObject.AddComponent<SpleefPuzzleLampMotion>().Init(light, chain, moths, bulb + Vector3.down * 26f);
        }
    }
}

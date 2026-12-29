using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The looks' modular kits (docs/MazeKitSpec.md): MZ_&lt;CODE&gt;_* models in Resources/MazeKit/&lt;Theme&gt;/. Walls are collider-only boxes; the kit
    /// is one wall segment per cell edge plus a node piece per grid corner, floor tiles, rim and exit pieces;
    /// a smashed wall leaves debris and its end nodes are picked again</summary>
    public partial class LabyrinthMode
    {
        // a node's arms as bits: +Z, +X, -Z, -X (a quarter turn moves each one bit up)
        const int ArmN = 1, ArmE = 2, ArmS = 4, ArmW = 8;
        // node pieces as modelled (walls attach on Blender -Y = Unity -Z, +Y = +Z, +X = +X)
        static readonly (string piece, int arms)[] NodeShapes =
        {
            ("NodeEnd", ArmS), ("NodeStraight", ArmN | ArmS), ("NodeCorner", ArmS | ArmE), ("NodeTee", ArmS | ArmN | ArmE), ("NodeCross", ArmN | ArmE | ArmS | ArmW),
        };
        const float KitBeaconOut = 0.65f;
        const float KitFloorTile = 14f, KitRimLength = 7f, KitRimHeight = 5f;

        // grid edges open (true) or walled, as east[x, z] / north[x, z] in BuildWalls
        bool kitOn;
        bool[,] kitEast, kitNorth;
        readonly HashSet<Vector2Int> kitBlocks = new();
        // corners whose node another piece takes (the temple's door posts), and the nodes laid
        readonly HashSet<Vector2Int> kitNodeTaken = new();
        readonly Dictionary<Vector2Int, GameObject> kitNodes = new();
        // library edges whose shelf has a niche one sees through (WallC, over the bust)
        readonly HashSet<(bool east, int x, int z)> kitNiches = new();
        // every inner wall edge by its template index (one per region)
        readonly Dictionary<int, List<(bool east, int x, int z)>> kitInnerEdges = new();

        string ThemeCode => Arena switch { CornArena => "CRN", TempleArena => "TPL", LibraryArena => "LIB", _ => "GDN" };

        /// <summary>Art key of one of this look's kit pieces</summary>
        string Kit(string piece) => $"{PartyArt.MazeKitPrefix}{ThemeCode}_{piece}";

        bool KitHas(string piece) => ArenaKit.HasModel(Kit(piece));

        bool KitWallsReady => KitHas("WallA") && KitHas("NodeEnd");

        /// <summary>A box a car hits and nothing shows</summary>
        static GameObject Solid(Transform parent, string name, Vector3 middle, Vector3 size, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(middle, rotation ?? Quaternion.identity);
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        Vector3 CornerWorld(int i, int j) => center + new Vector3((i - Q) * cellSize, 0f, (j - Q) * cellSize);

        Vector3 EdgeWorld(bool east, int x, int z) => east
            ? center + new Vector3((x - Q) * cellSize, 0f, (z + 0.5f - Q) * cellSize)
            : center + new Vector3((x + 0.5f - Q) * cellSize, 0f, (z - Q) * cellSize);

        static Quaternion EdgeTurn(bool east) => east ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);

        bool GridCell(int x, int z) => x >= 0 && z >= 0 && x < N && z < N && !kitBlocks.Contains(new Vector2Int(x, z));

        /// <summary>A closed grid edge with a cell of a region on at least one side</summary>
        bool KitWall(bool east, int x, int z)
        {
            if (east)
            {
                if (x < 0 || x > N || z < 0 || z >= N || kitEast[x, z]) return false;
                return GridCell(x - 1, z) || GridCell(x, z);
            }
            if (x < 0 || x >= N || z < 0 || z > N || kitNorth[x, z]) return false;
            return GridCell(x, z - 1) || GridCell(x, z);
        }

        int KitArms(int i, int j) =>
            (KitWall(true, i, j) ? ArmN : 0) | (KitWall(false, i, j) ? ArmE : 0) | (KitWall(true, i, j - 1) ? ArmS : 0) | (KitWall(false, i - 1, j) ? ArmW : 0);

        static int TurnArms(int arms, int quarters) => ((arms << quarters) | (arms >> (4 - quarters))) & 15;

        /// <summary>Segment variant of a wall, alike in all eight regions</summary>
        string KitSegment(int hash)
        {
            uint h = (uint)hash * 2654435761u;
            h ^= h >> 15;
            int roll = (int)(h % 10u);
            string piece = roll < 6 ? "WallA" : roll < 8 ? "WallB" : "WallC";
            return KitHas(piece) ? Kit(piece) : Kit("WallA");
        }

        /// <summary>One hash for an edge's midpoint and its seven images in the other regions</summary>
        int KitEdgeHash(bool east, int x, int z)
        {
            Vector2 p = east ? new Vector2(x - Q, z + 0.5f - Q) : new Vector2(x + 0.5f - Q, z - Q);
            long best = long.MaxValue;
            for (int region = 0; region < Regions; region++)
            {
                Vector2 t = UnmapPoint(p, region);
                long key = (long)Mathf.RoundToInt(t.x * 2f + 1000f) * 4096 + Mathf.RoundToInt(t.y * 2f + 1000f);
                if (key < best) best = key;
            }
            return (int)(best ^ (best >> 21)) + 7919;
        }

        void KitBegin(bool[,] east, bool[,] north)
        {
            kitEast = east;
            kitNorth = north;
            kitBlocks.Clear();
            kitNodeTaken.Clear();
            kitNodes.Clear();
            kitInnerEdges.Clear();
            kitNiches.Clear();
            for (int region = 0; region < Regions; region++)
                for (int i = 0; i < Q; i++)
                    kitBlocks.Add(MapCell(new Vector2Int(i, i), region));
            // the temple's door posts stand at both ends of each doorway, in place of the node
            if (Arena == TempleArena)
                foreach (var gate in mazeTempleGates)
                {
                    if (!gate.door) continue;
                    Vector2 middle = MazeTempleEdgeMiddle(gate.a, gate.b);
                    Vector2 toPocket = (MazeTempleEdgeMiddle(gate.pocketA, gate.pocketB) - middle).normalized;
                    for (int end = -1; end <= 1; end += 2)
                        for (int region = 0; region < Regions; region++)
                        {
                            Vector2 p = MapPoint(middle + toPocket * (end * 0.5f), region);
                            kitNodeTaken.Add(new Vector2Int(Mathf.RoundToInt(p.x) + Q, Mathf.RoundToInt(p.y) + Q));
                        }
                }
        }

        /// <summary>A breakable inner wall: its collider with the kit's segment inside</summary>
        GameObject KitInnerWall(bool east, int x, int z, int index, Vector3 size)
        {
            Vector3 at = EdgeWorld(east, x, z);
            var wall = Solid(wallRoot, "Wall", at + Vector3.up * size.y * 0.5f, size);
            KitShow(wall.transform, index, east, x, z);
            if (!kitInnerEdges.TryGetValue(index, out var edges)) kitInnerEdges[index] = edges = new List<(bool, int, int)>();
            edges.Add((east, x, z));
            return wall;
        }

        void KitShow(Transform parent, int hash, bool east, int x, int z)
        {
            string piece = KitSegment(hash);
            if (Arena == LibraryArena && piece.EndsWith("WallC")) kitNiches.Add((east, x, z));
            ArenaKit.Place(parent, piece, EdgeWorld(east, x, z), EdgeTurn(east));
        }

        /// <summary>The fixed walls' segments and every corner's node</summary>
        void KitFixedWalls(Dictionary<(bool east, int x, int z), int> innerEdges)
        {
            var fixedWalls = new GameObject("KitWalls").transform;
            fixedWalls.SetParent(wallRoot, false);
            for (int x = 0; x <= N; x++)
                for (int z = 0; z < N; z++)
                    if (KitWall(true, x, z) && !innerEdges.ContainsKey((true, x, z)))
                        KitShow(fixedWalls, KitEdgeHash(true, x, z), true, x, z);
            for (int z = 0; z <= N; z++)
                for (int x = 0; x < N; x++)
                    if (KitWall(false, x, z) && !innerEdges.ContainsKey((false, x, z)))
                        KitShow(fixedWalls, KitEdgeHash(false, x, z), false, x, z);
            for (int i = 0; i <= N; i++)
                for (int j = 0; j <= N; j++)
                    KitNode(i, j);
        }

        /// <summary>Node piece for corner (i, j) as its walls stand now (none with no wall or a door post)</summary>
        void KitNode(int i, int j)
        {
            var corner = new Vector2Int(i, j);
            if (kitNodes.TryGetValue(corner, out var old))
            {
                if (old) Destroy(old);
                kitNodes.Remove(corner);
            }
            if (kitNodeTaken.Contains(corner)) return;
            int arms = KitArms(i, j);
            if (arms == 0) return;
            foreach (var (piece, shape) in NodeShapes)
                for (int quarters = 0; quarters < 4; quarters++)
                {
                    if (TurnArms(shape, quarters) != arms) continue;
                    var node = ArenaKit.Place(wallRoot, Kit(piece), CornerWorld(i, j), Quaternion.Euler(0f, quarters * 90f, 0f));
                    if (node) kitNodes[corner] = node;
                    return;
                }
        }

        /// <summary>Exit mark and the two beacons beside the gap</summary>
        void KitExit(Vector2Int exit, Vector2 outward, Vector3 mark)
        {
            Vector3 out3 = new(outward.x, 0f, outward.y);
            var turn = Quaternion.LookRotation(out3);
            ArenaKit.Place(wallRoot, Kit("ExitFloor"), new Vector3(mark.x, center.y + 0.002f, mark.z), turn);
            bool east = Mathf.Abs(outward.x) > 0.5f;
            int line = east ? (outward.x > 0f ? exit.x + 1 : exit.x) : (outward.y > 0f ? exit.y + 1 : exit.y);
            for (int end = 0; end <= 1; end++)
            {
                Vector3 corner = east ? CornerWorld(line, exit.y + end) : CornerWorld(exit.x + end, line);
                // clear of the node pier and its leaves, outside
                ArenaKit.Place(wallRoot, Kit("ExitBeacon"), corner + out3 * KitBeaconOut, turn);
            }
        }

        /// <summary>Every machine, after a smashed wall's pieces are gone: debris and the end nodes picked again</summary>
        void KitBreak(int index)
        {
            if (!wallRoot || kitEast == null || !kitInnerEdges.TryGetValue(index, out var edges)) return;
            foreach (var (east, x, z) in edges)
            {
                if (east) kitEast[x, z] = true;
                else kitNorth[x, z] = true;
                ArenaKit.Place(wallRoot, Kit("WallBroken"), EdgeWorld(east, x, z), EdgeTurn(east));
                KitNode(x, z);
                if (east) KitNode(x, z + 1);
                else KitNode(x + 1, z);
            }
            kitInnerEdges.Remove(index);
            HideBehindWalls();
        }

        // m: the core every wall and node piece keeps solid (docs/MazeKitSpec.md 3.3), a little under it, and what its top may lack
        const float KitCore = 0.4f, KitTopLack = 0.15f;

        /// <summary>The straight runs of wall as they stand now, for the culling of what is behind them. The corn is seen through between its
        /// stalks, the library over its busts, and its turning shelves come out of their wall.</summary>
        void HideBehindWalls()
        {
            var runs = new List<Bounds>();
            if (kitOn && Arena != CornArena)
            {
                var open = new HashSet<(bool, int, int)>(kitNiches);
                if (Arena == LibraryArena)
                    foreach (var door in libraryDoors)
                        if (kitInnerEdges.TryGetValue(door.index, out var edges)) open.UnionWith(edges);
                float height = wallHeight - KitTopLack;
                for (int line = 0; line <= N; line++)
                    foreach (bool east in new[] { true, false })
                        Runs(k => east ? KitWall(true, line, k) && !open.Contains((true, line, k)) : KitWall(false, k, line) && !open.Contains((false, k, line)), N, (from, to) =>
                        {
                            Vector3 a = east ? CornerWorld(line, from) : CornerWorld(from, line), b = east ? CornerWorld(line, to) : CornerWorld(to, line);
                            float length = (to - from) * cellSize;
                            runs.Add(new Bounds((a + b) * 0.5f + Vector3.up * height * 0.5f, east ? new Vector3(KitCore, height, length) : new Vector3(length, height, KitCore)));
                        });
            }
            Fx.MapCulling.HideBehind(this, runs);
        }

        /// <summary>Floor collider and tiles (edges on cell lines), unturned</summary>
        void KitFloor(float span)
        {
            Solid(floorRoot, "Floor", center - Vector3.up * 0.5f, new Vector3(span, 1f, span));
            int tiles = Mathf.RoundToInt(span / KitFloorTile);
            bool hasB = KitHas("FloorB");
            for (int k = 0; k < tiles; k++)
                for (int l = 0; l < tiles; l++)
                {
                    uint h = (uint)(k * 73856093 ^ l * 19349663) * 2654435761u;
                    string piece = hasB && (h >> 16) % 4u == 0u ? "FloorB" : "FloorA";
                    Vector3 at = center + new Vector3((k + 0.5f) * KitFloorTile - span * 0.5f, 0f, (l + 0.5f) * KitFloorTile - span * 0.5f);
                    ArenaKit.Place(floorRoot, Kit(piece), at, Quaternion.identity);
                }
        }

        /// <summary>A square wall <paramref name="half"/> out from the middle: colliders and the kit's rim segments with corner caps</summary>
        void KitRim(Transform parent, float half, float height)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(half * 2f / KitRimLength));
            float each = half * 2f / count;
            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                Vector3 normal = turn * Vector3.forward;
                Vector3 along = turn * Vector3.right;
                var look = Quaternion.LookRotation(Vector3.Cross(normal, Vector3.up));
                Solid(parent, "Rim", center + normal * half + Vector3.up * height * 0.5f, new Vector3(1f, height, half * 2f + 1f), look);
                for (int i = 0; i < count; i++)
                    ArenaKit.Place(parent, Kit("Rim"), center + normal * half + along * ((i + 0.5f) * each - half), look);
                ArenaKit.Place(parent, Kit("RimCorner"), center + normal * half + along * half, look);
            }
        }

        /// <summary>Garden dead ends: fountain, topiary or bench against the end wall, same cells in every region</summary>
        void GardenDecor()
        {
            var props = new List<(string piece, Vector3 size)>();
            if (KitHas("Fountain")) props.Add(("Fountain", new Vector3(3f, 2.2f, 3f)));
            if (KitHas("Topiary")) props.Add(("Topiary", new Vector3(1.8f, 3.2f, 1.8f)));
            if (KitHas("Bench")) props.Add(("Bench", new Vector3(2.6f, 1.1f, 0.9f)));
            if (props.Count == 0) return;
            var onPath = new HashSet<Vector2Int>(templatePath ?? new List<Vector2Int>());
            var deadEnds = new List<Vector2Int>();
            foreach (var kv in templateLinks)
                if (kv.Value.Count == 1 && !onPath.Contains(kv.Key) && kv.Key.x >= 2) deadEnds.Add(kv.Key);
            deadEnds.Sort((a, b) => (a.x * 97 + a.y).CompareTo(b.x * 97 + b.y));
            for (int k = 0; k < deadEnds.Count; k += 2)
            {
                var cell = deadEnds[k];
                var (piece, size) = props[(k / 2) % props.Count];
                var open = templateLinks[cell][0] - cell;
                for (int region = 0; region < Regions; region++)
                {
                    Vector3 world = CellWorld(MapCell(cell, region));
                    Vector3 toOpen = (CellWorld(MapCell(cell + open, region)) - world).normalized;
                    // against the end wall's face (3 m from the cell's middle)
                    Vector3 at = world - toOpen * (cellSize * 0.5f - wallThickness * 0.5f - size.z * 0.5f - 0.15f);
                    ArenaKit.Box(wallRoot, piece, at + Vector3.up * size.y * 0.5f, size, new Color(0.6f, 0.6f, 0.55f),
                        Quaternion.LookRotation(toOpen), art: Kit(piece));
                }
            }
        }
    }
}

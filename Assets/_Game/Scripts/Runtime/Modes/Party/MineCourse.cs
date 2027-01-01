using System;
using System.Collections.Generic;
using System.IO;
using CarParty.Surfaces;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>A recipe's minefield (ArtSource/Maps/_build/PartyMine.py): the squares, heights and cover its course was worked out with, read from Resources/PartyMaps.
    /// It lays the ground cars drive on in stretches of 32 m, one point a metre, and digs the mines into it.</summary>
    public sealed class MineCourse : MineField
    {
        const int Tile = 32, FarStep = 2, Version = 1;
        // the mode's mine share the recipes' numbers are meant for
        const float UsualShare = 0.45f;
        const float HeightStep = 0.002f, EdgeStep = 0.125f, Lift = 0.0001f;

        struct Square
        {
            public int x, z;
            public float along, yaw, share;
            public byte way;
        }

        sealed class Stretch
        {
            public int x, z;
            public Mesh near, far;
            public MeshCollider floor;
        }

        float cornerX, cornerZ, cell;
        int tilesX, tilesZ, wide, deep, columns, rows;
        float startAlong, endAlong, finishHalf;
        Vector3 finish, onward;
        Square[] squares;
        int[] grid;
        float[] untouched, heights;
        sbyte[] edge;
        byte[] churned, stones, water;
        Vector4[] blast;
        readonly List<Stretch> stretches = new();
        readonly Dictionary<int, MineCrater> craters = new();
        readonly List<MineCrater> near = new();
        int dugWith;
        Pose[] starts;
        Vector3[] rests;

        public int Ways { get; private set; }
        public float FinishHalf => finishHalf;
        public Vector3 Finish => transform.TransformPoint(finish);

        /// <summary>The course of a recipe map on that map, its ground laid; null (said aloud) without its numbers.</summary>
        public static MineCourse On(PartyMap map, string id)
        {
            var numbers = Resources.Load<TextAsset>($"PartyMaps/{id}_course");
            if (!numbers)
            {
                Debug.LogError($"[MineCourse] {id} has no course: run ArtSource/Maps/_build/PartyMaps.py -- {id}");
                return null;
            }
            var course = map.gameObject.AddComponent<MineCourse>();
            course.Read(numbers.bytes, map);
            Resources.UnloadAsset(numbers);
            return course;
        }

        void Read(byte[] bytes, PartyMap map)
        {
            using var from = new BinaryReader(new MemoryStream(bytes));
            if (new string(from.ReadChars(4)) != "MINE" || from.ReadInt32() != Version) throw new InvalidDataException("not a course of this version");
            (cornerX, cornerZ, tilesX, tilesZ, cell) = (from.ReadSingle(), from.ReadSingle(), from.ReadInt32(), from.ReadInt32(), from.ReadSingle());
            string Text() => new(from.ReadChars(from.ReadByte()));
            Color Hue() => ColorUtility.TryParseHtmlString("#" + Text(), out var c) ? c : Color.grey;
            string surface = Text();
            Dust = Hue();
            var trail = Hue();
            Trail = new Color(trail.r, trail.g, trail.b, 0.42f);
            (startAlong, endAlong) = (from.ReadSingle(), from.ReadSingle());
            for (int i = 0; i < 4; i++) from.ReadSingle(); // the start line: drawn by the recipe
            finish = new Vector3(from.ReadSingle(), 0f, from.ReadSingle());
            onward = Quaternion.Euler(0f, from.ReadSingle(), 0f) * Vector3.forward;
            finishHalf = from.ReadSingle();
            var live = from.ReadBytes(tilesX * tilesZ);
            (wide, deep) = (tilesX * Tile + 1, tilesZ * Tile + 1);
            int samples = wide * deep;
            untouched = new float[samples];
            for (int i = 0; i < samples; i++) untouched[i] = from.ReadInt16() * HeightStep;
            heights = (float[])untouched.Clone();
            edge = new sbyte[samples];
            Buffer.BlockCopy(from.ReadBytes(samples), 0, edge, 0, samples);
            (churned, stones, water) = (from.ReadBytes(samples), from.ReadBytes(samples), from.ReadBytes(samples));
            blast = new Vector4[samples];
            for (int i = 0; i < samples; i++) blast[i] = new Vector4(0f, water[i] / 255f, 0f, 1f);
            (columns, rows) = (Mathf.FloorToInt(tilesX * Tile / cell), Mathf.FloorToInt(tilesZ * Tile / cell));
            grid = new int[columns * rows];
            Array.Fill(grid, -1);
            squares = new Square[from.ReadInt32()];
            for (int i = 0; i < squares.Length; i++)
            {
                var s = squares[i] = new Square
                {
                    x = from.ReadUInt16(), z = from.ReadUInt16(), along = from.ReadSingle(), yaw = from.ReadSingle(), way = from.ReadByte(), share = from.ReadByte() / 200f,
                };
                grid[s.z * columns + s.x] = i;
                Ways = Mathf.Max(Ways, s.way + 1);
            }
            finish.y = Sample(heights, finish.x, finish.z);
            starts = new List<Pose>(map.Points("start")).ToArray();
            rests = new List<Pose>(map.Points("rest")).ConvertAll(p => p.position).ToArray();
            Lay(map, live, surface);
        }

        // ---- the ground

        void Lay(PartyMap map, byte[] live, string surface)
        {
            // the far land already wears what this ground is made of
            Material look = null;
            foreach (var r in map.GetComponentsInChildren<MeshRenderer>())
                if (r.name.StartsWith("DECO_land") && r.sharedMaterial) { look = r.sharedMaterial; break; }
            var root = new GameObject("Ground").transform;
            root.SetParent(transform, false);
            var kind = DriveSurfaces.Registry.Find(surface);
            if (kind) DriveSurfaceTag.Set(root.gameObject, kind);
            else Debug.LogError("[MineCourse] no drive surface " + surface);
            int[] fine = Triangles(Tile, 1), coarse = Triangles(Tile / FarStep, 1);
            for (int z = 0; z < tilesZ; z++)
            for (int x = 0; x < tilesX; x++)
            {
                if (live[z * tilesX + x] == 0) continue;
                var go = new GameObject($"Ground_{x}_{z}");
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(cornerX + x * Tile, 0f, cornerZ + z * Tile);
                var s = new Stretch { x = x * Tile, z = z * Tile, near = NewMesh("MineGround", 1, fine), far = NewMesh("MineGroundFar", FarStep, coarse) };
                s.floor = go.AddComponent<MeshCollider>();
                // a plain grid has nothing to clean or weld, and a blast cooks it anew in the middle of the race
                s.floor.cookingOptions &= ~(MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices);
                stretches.Add(s);
                Draw(s);
                // the coarse one throws the shadows, a little lower so as not to fall on the fine one it stands for
                var shade = Show(go.transform, s.far, look, ShadowCastingMode.ShadowsOnly);
                shade.transform.localPosition = Vector3.down * 0.15f;
                var group = go.AddComponent<LODGroup>();
                group.SetLODs(new[]
                {
                    new LOD(0.52f, new Renderer[] { Show(go.transform, s.near, look, ShadowCastingMode.Off), shade }),
                    new LOD(0.0001f, new Renderer[] { Show(go.transform, s.far, look, ShadowCastingMode.Off) }),
                });
                group.RecalculateBounds();
            }
            DriveSurfaces.Forget();
        }

        static MeshRenderer Show(Transform parent, Mesh mesh, Material look, ShadowCastingMode shadows)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = look;
            r.shadowCastingMode = shadows;
            return r;
        }

        static Mesh NewMesh(string name, int step, int[] triangles)
        {
            int side = Tile / step + 1;
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            mesh.vertices = new Vector3[side * side];
            mesh.triangles = triangles;
            return mesh;
        }

        static int[] Triangles(int quads, int step)
        {
            var t = new int[quads * quads * 6];
            for (int z = 0, k = 0; z < quads; z += step)
            for (int x = 0; x < quads; x += step)
            {
                int v = z * (quads + 1) + x, up = v + quads + 1;
                (t[k++], t[k++], t[k++]) = (v, up, v + 1);
                (t[k++], t[k++], t[k++]) = (v + 1, up, up + 1);
            }
            return t;
        }

        void Draw(Stretch s)
        {
            Fill(s, s.near, 1);
            Fill(s, s.far, FarStep);
            s.floor.sharedMesh = null;
            s.floor.sharedMesh = s.near;
        }

        void Fill(Stretch s, Mesh mesh, int step)
        {
            int side = Tile / step + 1;
            var at = new Vector3[side * side];
            var up = new Vector3[at.Length];
            var cover = new Vector2[at.Length];
            var torn = new Vector4[at.Length];
            for (int z = 0, v = 0; z < side; z++)
            for (int x = 0; x < side; x++, v++)
            {
                int i = (s.z + z * step) * wide + s.x + x * step;
                at[v] = new Vector3(x * step, heights[i], z * step);
                up[v] = Up(s.x + x * step, s.z + z * step);
                cover[v] = new Vector2(churned[i] / 255f, stones[i] / 255f);
                torn[v] = blast[i];
            }
            mesh.vertices = at;
            mesh.normals = up;
            mesh.uv = cover;
            mesh.SetUVs(1, torn);
            mesh.RecalculateBounds();
        }

        // from the heights, not from the triangles: no seam between two stretches
        Vector3 Up(int x, int z)
        {
            int x0 = Mathf.Max(0, x - 1), x1 = Mathf.Min(wide - 1, x + 1), z0 = Mathf.Max(0, z - 1), z1 = Mathf.Min(deep - 1, z + 1);
            return new Vector3((heights[z * wide + x0] - heights[z * wide + x1]) / (x1 - x0), 1f, (heights[z0 * wide + x] - heights[z1 * wide + x]) / (z1 - z0)).normalized;
        }

        // on the very triangles that are drawn
        float Sample(float[] of, float x, float z)
        {
            float u = Mathf.Clamp(x - cornerX, 0f, wide - 1.001f), v = Mathf.Clamp(z - cornerZ, 0f, deep - 1.001f);
            int i = (int)u, j = (int)v, k = j * wide + i;
            (u, v) = (u - i, v - j);
            return u + v <= 1f ? of[k] + (of[k + 1] - of[k]) * u + (of[k + wide] - of[k]) * v
                : of[k + wide + 1] + (of[k + wide] - of[k + wide + 1]) * (1f - u) + (of[k + 1] - of[k + wide + 1]) * (1f - v);
        }

        /// <summary>Metres past the border (less than 0 inside), up to some 15 m.</summary>
        public float Outside(Vector3 world)
        {
            var p = transform.InverseTransformPoint(world);
            int i = Mathf.Clamp(Mathf.RoundToInt(p.x - cornerX), 0, wide - 1), j = Mathf.Clamp(Mathf.RoundToInt(p.z - cornerZ), 0, deep - 1);
            return edge[j * wide + i] * EdgeStep;
        }

        public override Vector3 OnGround(Vector3 world)
        {
            var p = transform.InverseTransformPoint(world);
            p.y = Sample(heights, p.x, p.z) + Lift;
            return transform.TransformPoint(p);
        }

        public override Vector3 Normal(Vector3 world)
        {
            var p = transform.InverseTransformPoint(world);
            return transform.TransformDirection(Up(Mathf.Clamp(Mathf.RoundToInt(p.x - cornerX), 0, wide - 1), Mathf.Clamp(Mathf.RoundToInt(p.z - cornerZ), 0, deep - 1)));
        }

        public override bool Covers(Vector3 world) => Outside(world) < 2f;

        // ---- the holes

        public override float Bowl(int index, Vector3 world)
        {
            if (!craters.TryGetValue(index, out var crater)) return 0f;
            var p = transform.InverseTransformPoint(world);
            return crater.Bowl(p.x, p.z, out _, out _);
        }

        public override void Dig(IReadOnlyList<int> blown, IReadOnlyList<int> whole, int seed)
        {
            var spots = new List<Vector2>();
            foreach (int index in whole)
                if (craters.Remove(index, out var gone)) spots.Add(gone.middle);
            // squares may come in ahead of the round's seed: the holes dug with the old one are moved
            if (dugWith != seed)
                foreach (int index in new List<int>(craters.Keys))
                {
                    spots.Add(craters[index].middle);
                    craters[index] = MineCrater.Of(Spot(index, seed), index, seed);
                    spots.Add(craters[index].middle);
                }
            dugWith = seed;
            foreach (int index in blown)
            {
                craters[index] = MineCrater.Of(Spot(index, seed), index, seed);
                spots.Add(craters[index].middle);
            }
            foreach (var spot in spots) Redraw(spot);
            foreach (var s in stretches)
                foreach (var spot in spots)
                {
                    float x = spot.x - cornerX - s.x, z = spot.y - cornerZ - s.z;
                    const float Edge = MineCrater.Reach + 1f;
                    if (x < -Edge || z < -Edge || x > Tile + Edge || z > Tile + Edge) continue;
                    Draw(s);
                    break;
                }
        }

        // the ground round a hole anew from the untouched one: holes may overlap
        void Redraw(Vector2 spot)
        {
            const float Reach = MineCrater.Reach;
            near.Clear();
            foreach (var crater in craters.Values)
                if (Mathf.Abs(crater.middle.x - spot.x) < 2f * Reach && Mathf.Abs(crater.middle.y - spot.y) < 2f * Reach) near.Add(crater);
            int x0 = Mathf.Max(0, Mathf.CeilToInt(spot.x - Reach - cornerX)), x1 = Mathf.Min(wide - 1, Mathf.FloorToInt(spot.x + Reach - cornerX));
            int z0 = Mathf.Max(0, Mathf.CeilToInt(spot.y - Reach - cornerZ)), z1 = Mathf.Min(deep - 1, Mathf.FloorToInt(spot.y + Reach - cornerZ));
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                float down = 0f, up = 0f, deepest = 0f, flung = 0f;
                foreach (var crater in near)
                {
                    float bowl = crater.Bowl(cornerX + x, cornerZ + z, out float rim, out float thrown);
                    down += bowl * crater.depth;
                    up = Mathf.Max(up, rim * MineCrater.RimHeight);
                    deepest = Mathf.Max(deepest, bowl);
                    flung = Mathf.Max(flung, thrown);
                }
                int i = z * wide + x;
                heights[i] = untouched[i] + up - Mathf.Min(down, 2.4f);
                blast[i] = new Vector4(deepest, water[i] / 255f * (1f - Mathf.Clamp01(flung * 1.5f)), flung, 1f - Mathf.Clamp01(deepest * 0.5f + flung * 0.55f));
            }
        }

        void OnDestroy()
        {
            foreach (var s in stretches)
                foreach (var mesh in new[] { s.near, s.far })
                    if (Application.isPlaying) Destroy(mesh);
                    else DestroyImmediate(mesh);
        }

        // ---- the squares

        public override int Count => squares.Length;
        public override float Length => endAlong - startAlong;
        public int WayOf(int index) => squares[index].way;
        public float ShareOf(int index) => squares[index].share;
        public override float Along(int index) => squares[index].along - startAlong;

        Vector3 MiddleHere(int index) => new(cornerX + (squares[index].x + 0.5f) * cell, 0f, cornerZ + (squares[index].z + 0.5f) * cell);

        // where in its square a mine lies, by the round's seed
        Vector3 Spot(int index, int seed) =>
            MiddleHere(index) + new Vector3(MineLane.Chance(index, seed, 11) - 0.5f, 0f, MineLane.Chance(index, seed, 12) - 0.5f) * (cell * 0.7f);

        public override Vector3 Middle(int index) => OnGround(transform.TransformPoint(MiddleHere(index)));

        public override Vector3 MinePosition(int index, int seed) => OnGround(transform.TransformPoint(Spot(index, seed)));

        int At(int x, int z) => x < 0 || z < 0 || x >= columns || z >= rows ? -1 : grid[z * columns + x];

        public override int CellAt(Vector3 world)
        {
            var p = transform.InverseTransformPoint(world);
            return At(Mathf.FloorToInt((p.x - cornerX) / cell), Mathf.FloorToInt((p.z - cornerZ) / cell));
        }

        public override int Beside(int index, int across, int up) => At(squares[index].x + across, squares[index].z + up);

        /// <summary>Winding ways from the start to the finish that stay free, two along the main way and one along each branch; of the other squares each 40 m of a way hides the share the recipe gives it.</summary>
        public override bool[] LayMines(float share, int seed)
        {
            var random = new System.Random(seed);
            var mines = new bool[Count];
            var safe = new bool[Count];
            for (int way = 0; way < Ways; way++)
                for (int k = 0; k < (way == 0 ? 2 : 1); k++)
                    if (!Free(way, random, safe)) Debug.LogError($"[MineCourse] {name}: no way through along way {way}");
            var stretches = new SortedDictionary<int, List<int>>();
            for (int i = 0; i < Count; i++)
            {
                if (squares[i].share <= 0f) continue;
                int key = squares[i].way * 100000 + Mathf.RoundToInt(squares[i].share * 200f) * 100 + Mathf.FloorToInt(squares[i].along / 40f);
                if (!stretches.TryGetValue(key, out var all)) stretches[key] = all = new List<int>();
                all.Add(i);
            }
            foreach (var all in stretches.Values)
            {
                int quota = Mathf.RoundToInt(all.Count * squares[all[0]].share * share / UsualShare);
                all.RemoveAll(i => safe[i]);
                for (int i = 0; i < quota && i < all.Count; i++)
                {
                    int j = random.Next(i, all.Count);
                    (all[i], all[j]) = (all[j], all[i]);
                    mines[all[i]] = true;
                }
            }
            return mines;
        }

        // the cheapest way where every square has a price of its own; a corner is never cut over a square that may be mined
        bool Free(int way, System.Random random, bool[] safe)
        {
            float from = float.MaxValue, to = float.MinValue;
            if (way > 0)
                foreach (var s in squares)
                    if (s.way == way) (from, to) = (Mathf.Min(from, s.along), Mathf.Max(to, s.along));
            // kept to its branch where the ways are apart; where they meet both are one floor
            const float Mouth = 22f;
            var price = new float[Count];
            var cost = new float[Count];
            var came = new int[Count];
            var done = new bool[Count];
            for (int i = 0; i < Count; i++)
            {
                var s = squares[i];
                bool shut = way == 0 ? s.way != 0 : s.way != way && s.along > from + Mouth && s.along < to - Mouth;
                price[i] = shut ? float.MaxValue : 1f + 4f * (float)random.NextDouble();
                (cost[i], came[i]) = (float.MaxValue, -1);
            }
            var open = new SortedSet<(float cost, int index)>();
            var first = new List<int>();
            for (int i = 0; i < Count; i++)
                if (squares[i].along < startAlong && price[i] < float.MaxValue) first.Add(i);
            if (first.Count == 0) return false;
            int begin = first[random.Next(first.Count)];
            cost[begin] = 0f;
            open.Add((0f, begin));
            while (open.Count > 0)
            {
                var (_, i) = open.Min;
                open.Remove(open.Min);
                if (done[i]) continue;
                done[i] = true;
                if (squares[i].along > endAlong)
                {
                    for (; i >= 0; i = came[i]) safe[i] = true;
                    return true;
                }
                for (int side = 0; side < 4; side++)
                {
                    int j = Beside(i, side == 0 ? 1 : side == 1 ? -1 : 0, side == 2 ? 1 : side == 3 ? -1 : 0);
                    if (j < 0 || done[j] || price[j] == float.MaxValue || cost[i] + price[j] >= cost[j]) continue;
                    cost[j] = cost[i] + price[j];
                    came[j] = i;
                    open.Add((cost[j], j));
                }
            }
            return false;
        }

        // ---- the race

        public override Pose Start(int slot) => starts.Length > 0 ? starts[Mathf.Abs(slot) % starts.Length] : new Pose(transform.position + Vector3.up * 2f, Quaternion.identity);

        public override Vector3 Rest(int slot) => rests.Length > 0 ? rests[Mathf.Abs(slot) % rests.Length] : Finish;

        public override bool PastFinish(Vector3 world)
        {
            var p = transform.InverseTransformPoint(world) - finish;
            float past = p.x * onward.x + p.z * onward.z, aside = p.x * onward.z - p.z * onward.x;
            return past > 0f && past < 60f && Mathf.Abs(aside) < finishHalf + 12f;
        }

        public override Quaternion Facing(Vector3 world)
        {
            int index = CellAt(world);
            if (index < 0) index = Nearest(world);
            return transform.rotation * Quaternion.Euler(0f, index < 0 ? 0f : squares[index].yaw, 0f);
        }

        public override bool Lost(Vector3 world)
        {
            float ground = OnGround(world).y;
            return world.y < ground - 5f || Outside(world) > 1.9f && world.y < ground + 2f;
        }

        public override Vector3 Onward(Vector3 world) => Finish + transform.TransformDirection(onward) * 20f;
    }
}

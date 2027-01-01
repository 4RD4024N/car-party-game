using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cities.EditorTools;
using CarParty.Cameras;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Surfaces;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.ParkGen.EditorTools
{
    /// <summary>
    /// What every car park (PARK USTASI) is made of, in the race tracks' and the city's shared materials: level ground, bay lines with their numbers, wheel
    /// stops, bay lamps in one draw, kerbed islands, walls, lamp masts, gates. Each kind is one mesh for the whole lot; solid shapes are boxes.
    /// </summary>
    public static class ParkKit
    {
        // the city palette's cells
        static Vector2Int C(int x, int y) => new(x, y);
        public static readonly Vector2Int Asphalt = C(3, 10), Kerb = C(4, 11), Paving = C(14, 11), Slabs = C(11, 4), Turf = C(5, 15), Earth = C(0, 8), White = C(15, 15), Yellow = C(12, 8),
            Stone = C(10, 9), StoneDark = C(13, 1), StonePale = C(11, 4), StoneGrey = C(15, 11), Wood = C(4, 1), WoodDark = C(7, 1), Concrete = C(6, 11), Dark = C(13, 8), Black = C(12, 14);

        // the coat's paints (sRGB)
        public static readonly Color32 Steel = new(74, 84, 92, 255), Pale = new(184, 190, 192, 255), Coal = new(34, 38, 44, 255), Cream = new(236, 232, 220, 255), Red = new(200, 48, 40, 255),
            Amber = new(246, 176, 44, 255), Teal = new(24, 112, 122, 255), Grey = new(150, 148, 142, 255), Glass = new(38, 56, 68, 255), Warm = new(255, 214, 150, 255), Green = new(28, 118, 66, 255);

        public const float BayWidth = 3.2f, BayDepth = 6f, PaintHeight = 0.022f, Rise = 0.14f;

        public static Material Ground => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/CityGen/Cities/City_Palette.mat");
        /// <summary>The city's road paint, worn.</summary>
        public static Material Paint => Own("Assets/_Game/ParkGen/Kit/M_Park_Paint.mat", () => new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/CityGen/Cities/City_Paint.mat")), m => m.SetFloat("_PaintWear", 0.62f));
        static Material WearLook => Own("Assets/_Game/ParkGen/Kit/M_Park_Wear.mat", () => new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Game/Shaders/ParkWear.shader")), null);

        static Material Own(string path, Func<Material> make, Action<Material> set)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = make(), path);
            set?.Invoke(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Windows => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/CityGen/Cities/City_Windows.mat");
        static Material Marks => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/TrackGen/Materials/M_TrackGen_Marks.mat");

        // ---------- faces in palette cells ----------

        /// <summary>One mesh in palette cells; hard edges, faces outwards.</summary>
        public sealed class Cells
        {
            readonly List<Vector3> vertices = new(), normals = new();
            readonly List<Vector2> uvs = new();
            readonly List<Color> colours = new();
            readonly List<int> triangles = new();

            public void Face(Vector2Int cell, params Vector3[] p)
            {
                var normal = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
                int from = vertices.Count;
                foreach (var v in p)
                {
                    vertices.Add(v);
                    normals.Add(normal);
                    uvs.Add(new Vector2((cell.x + 0.5f) / 16f, (cell.y + 0.5f) / 16f));
                }
                for (int i = 1; i < p.Length - 1; i++) triangles.AddRange(new[] { from, from + i, from + i + 1 });
            }

            /// <summary>A level shape without hollows, seen from above.</summary>
            public void Flat(Vector2Int cell, float y, params Vector2[] p)
            {
                var q = Array.ConvertAll(p, v => new Vector3(v.x, y, v.y));
                if (Vector3.Cross(q[1] - q[0], q[2] - q[0]).y < 0f) Array.Reverse(q);
                Face(cell, q);
            }

            public void Rect(Vector2Int cell, float y, float x0, float x1, float z0, float z1) => Flat(cell, y, new(x0, z0), new(x0, z1), new(x1, z1), new(x1, z0));

            public void Line(Vector2 a, Vector2 b, float width, float y, Vector2Int cell)
            {
                var side = Vector2.Perpendicular((b - a).normalized) * width * 0.5f;
                Flat(cell, y, a - side, a + side, b + side, b - side);
            }

            public void Box(Vector3 middle, Vector3 size, Vector2Int cell, Quaternion? turn = null, bool under = false, Vector2Int? top = null)
            {
                var q = turn ?? Quaternion.identity;
                Vector3 P(float x, float y, float z) => middle + q * Vector3.Scale(new Vector3(x, y, z), size * 0.5f);
                Vector3 a = P(-1, -1, -1), b = P(1, -1, -1), c = P(1, -1, 1), d = P(-1, -1, 1), e = P(-1, 1, -1), f = P(1, 1, -1), g = P(1, 1, 1), h = P(-1, 1, 1);
                Face(cell, a, e, f, b);
                Face(cell, b, f, g, c);
                Face(cell, c, g, h, d);
                Face(cell, d, h, e, a);
                Face(top ?? cell, e, h, g, f);
                if (under) Face(cell, a, b, c, d);
            }

            /// <summary>A box of field stones: courses of blocks of uneven length, tone and depth in a dark joint, laid along its longer level side.</summary>
            public void Masonry(Vector3 middle, Vector3 size, Quaternion? turn = null, float course = 0.5f, float block = 1.1f)
            {
                var q = turn ?? Quaternion.identity;
                bool alongX = size.x > size.z;
                float length = alongX ? size.x : size.z, deep = alongX ? size.z : size.x;
                Box(middle, new Vector3(size.x - 0.07f, size.y - 0.02f, size.z - 0.07f), StoneDark, q);
                int rows = Mathf.Max(1, Mathf.RoundToInt(size.y / course));
                float high = size.y / rows;
                var random = new System.Random(Mathf.RoundToInt((middle.x * 7f + middle.z * 13f + middle.y) * 10f));
                float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
                var tones = new[] { Stone, StonePale, StoneGrey, Stone, StoneGrey };
                for (int row = 0; row < rows; row++)
                {
                    float at = -length * 0.5f;
                    while (at < length * 0.5f - 0.01f)
                    {
                        float next = at + block * Next(0.65f, 1.35f);
                        if (next > length * 0.5f - block * 0.45f) next = length * 0.5f;
                        float mid = (at + next) * 0.5f, wide = next - at - 0.035f, out1 = deep + Next(-0.03f, 0.05f), y = -size.y * 0.5f + (row + 0.5f) * high;
                        Box(middle + q * (alongX ? new Vector3(mid, y, 0f) : new Vector3(0f, y, mid)), alongX ? new Vector3(wide, high - 0.035f, out1) : new Vector3(out1, high - 0.035f, wide), tones[random.Next(tones.Length)], q);
                        at = next;
                    }
                }
            }

            /// <summary>Raised ground with a kerb of cut stone round it: <paramref name="ring"/> its outer edge, without hollows, any way round.</summary>
            public void Island(Vector2[] ring, float high, Vector2Int fill, float kerb = 0.34f, float bevel = 0.07f)
            {
                float area = 0f;
                for (int i = 0; i < ring.Length; i++) area += Cross(ring[i], ring[(i + 1) % ring.Length]);
                if (area < 0f) ring = ring.Reverse().ToArray();
                Vector2[] a = ring, b = Inset(ring, bevel), c = Inset(ring, kerb);
                for (int i = 0; i < ring.Length; i++)
                {
                    int j = (i + 1) % ring.Length;
                    Face(Kerb, Up(a[j], 0f), Up(a[i], 0f), Up(a[i], high - bevel), Up(a[j], high - bevel));
                    Face(Kerb, Up(a[j], high - bevel), Up(a[i], high - bevel), Up(b[i], high), Up(b[j], high));
                    Face(Kerb, Up(b[j], high), Up(b[i], high), Up(c[i], high), Up(c[j], high));
                }
                Flat(fill, high - 0.012f, c);
            }

            static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
            static Vector3 Up(Vector2 p, float y) => new(p.x, y, p.y);

            static Vector2[] Inset(Vector2[] ring, float by)
            {
                int n = ring.Length;
                var inner = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    Vector2 u = (ring[i] - ring[(i + n - 1) % n]).normalized, v = (ring[(i + 1) % n] - ring[i]).normalized;
                    Vector2 nu = Vector2.Perpendicular(u), nv = Vector2.Perpendicular(v), mid = (nu + nv).normalized;
                    inner[i] = ring[i] + mid * (by / Mathf.Max(0.3f, Vector2.Dot(mid, nu)));
                }
                return inner;
            }

            /// <summary>Tyre marks from the tracks' own sheet along a path; they fade in and out.</summary>
            public void Skid(IReadOnlyList<Vector2> path, float width, float strength, float ground = 0f)
            {
                float length = 0f;
                int from = vertices.Count;
                for (int i = 0; i < path.Count; i++)
                {
                    if (i > 0) length += Vector2.Distance(path[i - 1], path[i]);
                    var side = Vector2.Perpendicular((path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized) * width * 0.5f;
                    float fade = Mathf.Sin(Mathf.PI * i / (path.Count - 1f));
                    foreach (int s in new[] { 1, -1 })
                    {
                        var p = path[i] + side * s;
                        vertices.Add(new Vector3(p.x, ground + PaintHeight + 0.006f, p.y));
                        normals.Add(Vector3.up);
                        uvs.Add(new Vector2(length / 6f, s > 0 ? 0.01f : 0.24f));
                        colours.Add(new Color(1f, 1f, 1f, strength * fade));
                    }
                    if (i > 0) triangles.AddRange(new[] { from + i * 2 - 2, from + i * 2, from + i * 2 - 1, from + i * 2 - 1, from + i * 2, from + i * 2 + 1 });
                }
            }

            /// <summary>A mark for CarParty/Park Wear, <paramref name="half"/> metres each way along and across <paramref name="along"/>.</summary>
            public void Mark(Vector3 at, Vector3 along, Vector2 half, int kind, float seed, float strength)
            {
                Vector3 side = Right(along);
                int from = vertices.Count;
                foreach (var (x, y) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
                {
                    vertices.Add(at + along * (x * half.x) + side * (y * half.y));
                    normals.Add(Vector3.up);
                    uvs.Add(new Vector2(x, y));
                    colours.Add(new Color(seed, kind * 0.25f, 0f, strength));
                }
                bool up = Vector3.Cross(vertices[from + 1] - vertices[from], vertices[from + 2] - vertices[from]).y > 0f;
                triangles.AddRange(up ? new[] { from, from + 1, from + 2, from, from + 2, from + 3 } : new[] { from, from + 2, from + 1, from, from + 3, from + 2 });
            }

            public Mesh Loose(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                if (colours.Count == vertices.Count) mesh.SetColors(colours);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>A rectangle with round corners.</summary>
        public static Vector2[] Round(float x0, float x1, float z0, float z1, float r, int steps = 4)
        {
            var ring = new List<Vector2>();
            foreach (var (cx, cz, turn) in new[] { (x1 - r, z1 - r, 0f), (x0 + r, z1 - r, 90f), (x0 + r, z0 + r, 180f), (x1 - r, z0 + r, 270f) })
                for (int i = 0; i <= steps; i++)
                {
                    float a = (turn + 90f * i / steps) * Mathf.Deg2Rad;
                    ring.Add(new Vector2(cx + Mathf.Cos(a) * r, cz + Mathf.Sin(a) * r));
                }
            return ring.ToArray();
        }

        // ---------- lettering ----------

        // strokes on a grid of 4 by 6: x0 y0 x1 y1
        static readonly Dictionary<char, string> Strokes = new()
        {
            ['A'] = "0004 0426 2644 4440 0343", ['B'] = "0006 0636 3645 4544 4433 3303 3342 4241 4130 3000", ['C'] = "4536 3616 1605 0501 0110 1030 3041",
            ['D'] = "0006 0626 2644 4442 4220 2000", ['E'] = "0006 0646 0333 0040", ['F'] = "0006 0646 0333", ['G'] = "4536 3616 1605 0501 0110 1030 3041 4143 4323",
            ['Ç'] = "4536 3616 1605 0501 0110 1030 3041 2.2/", ['Ö'] = "1030 3041 4145 4536 3616 1605 0501 0110 1818 3838", ['Ş'] = "4536 3616 1605 0504 0413 1333 3342 4241 4130 3010 1001 2.2/",
            ['Ü'] = "0601 0110 1030 3041 4146 1818 3838", ['J'] = "4641 4130 3010 1001", ['X'] = "0640 0046", ['Ğ'] = "4536 3616 1605 0501 0110 1030 3041 4143 4323 1827 2738", ['H'] = "0006 4046 0343", ['I'] = "2026", ['İ'] = "2026 2828", ['K'] = "0006 0246 1340", ['L'] = "0600 0040",
            ['M'] = "0006 0623 2346 4640", ['N'] = "0006 0640 4046", ['O'] = "1030 3041 4145 4536 3616 1605 0501 0110", ['P'] = "0006 0636 3645 4544 4433 3303",
            ['R'] = "0006 0636 3645 4544 4433 3303 2340", ['S'] = "4536 3616 1605 0504 0413 1333 3342 4241 4130 3010 1001", ['T'] = "0646 2620", ['U'] = "0601 0110 1030 3041 4146",
            ['V'] = "0620 2046", ['Y'] = "0623 4623 2320", ['Z'] = "0646 4600 0040", ['0'] = "1030 3041 4145 4536 3616 1605 0501 0110", ['1'] = "1526 2620",
            ['2'] = "0516 1636 3645 4544 4400 0040", ['3'] = "0516 1636 3645 4544 4433 3313 3342 4241 4130 3010 1001", ['4'] = "3036 3602 0242",
            ['5'] = "4606 0603 0333 3342 4241 4130 3001", ['6'] = "4536 3616 1605 0501 0110 1030 3041 4142 4233 3303", ['7'] = "0646 4610",
            ['8'] = "1333 3344 4445 4536 3616 1605 0504 0413 1302 0201 0110 1030 3041 4142 4233", ['9'] = "0110 1030 3041 4145 4536 3616 1605 0504 0413 1343", ['.'] = "2020", ['-'] = "1333",
        };

        /// <summary>Words in thick strokes, their middle at <paramref name="at"/>; each stroke is handed on as a face looking at the reader.</summary>
        public static void Letters(string words, Vector3 at, Vector3 right, Vector3 up, float height, Action<Vector3[]> face, float weight = 0.95f)
        {
            float unit = height / 6f, step = 5.6f, half = weight * 0.5f;
            float x = -(words.Length * step - 1.6f) * 0.5f;
            foreach (char c in words)
            {
                if (Strokes.TryGetValue(c, out string strokes))
                    foreach (string s in strokes.Split(' '))
                    {
                        Vector2 a = new(s[0] - '0', s[1] - '0'), b = new(s[2] - '0', s[3] - '0');
                        Vector2 d = a == b ? Vector2.up : (b - a).normalized, n = new(d.y, -d.x);
                        // a dot is a square; a stroke runs a little past its corners, enough to close them
                        a -= d * (s[0] == s[2] && s[1] == s[3] ? half : half * 0.4f);
                        b += d * (s[0] == s[2] && s[1] == s[3] ? half : half * 0.4f);
                        Vector3 P(Vector2 p) => at + (right * (p.x + x) + up * (p.y - 3f)) * unit;
                        face(new[] { P(a - n * half), P(b - n * half), P(b + n * half), P(a + n * half) });
                    }
                x += step;
            }
        }

        public enum Symbol { Arrow, Cross, Warning, Peaks, Bus }

        /// <summary>What a sign says without words, its middle at <paramref name="at"/> and about <paramref name="height"/> tall; the maps carry no written
        /// words, the game speaks several languages. Faces look at the reader as those of <see cref="Letters"/> do.</summary>
        public static void Sign(Symbol symbol, Vector3 at, Vector3 right, Vector3 up, float height, Action<Vector3[]> face)
        {
            void Put(params (float x, float y)[] p) => face(p.Select(q => at + (right * q.x + up * q.y) * height).ToArray());
            void Rect(float x0, float x1, float y0, float y1) => Put((x0, y0), (x0, y1), (x1, y1), (x1, y0));
            switch (symbol)
            {
                case Symbol.Arrow:
                    Rect(-0.13f, 0.13f, -0.5f, 0.06f);
                    Put((-0.42f, 0.04f), (0f, 0.5f), (0.42f, 0.04f));
                    break;
                case Symbol.Cross:
                    Put((-0.5f, -0.36f), (0.36f, 0.5f), (0.5f, 0.36f), (-0.36f, -0.5f));
                    Put((-0.5f, 0.36f), (-0.36f, 0.5f), (0.5f, -0.36f), (0.36f, -0.5f));
                    break;
                case Symbol.Warning:
                    (float x, float y)[] outer = { (-0.58f, -0.5f), (0f, 0.5f), (0.58f, -0.5f) }, inner = { (-0.38f, -0.385f), (0f, 0.27f), (0.38f, -0.385f) };
                    for (int i = 0; i < 3; i++) Put(outer[i], outer[(i + 1) % 3], inner[(i + 1) % 3], inner[i]);
                    Rect(-0.05f, 0.05f, -0.17f, 0.1f);
                    Rect(-0.05f, 0.05f, -0.32f, -0.23f);
                    break;
                case Symbol.Peaks:
                    Put((-0.8f, -0.4f), (-0.26f, 0.5f), (0.28f, -0.4f));
                    Put((0.12f, 0.02f), (0.36f, 0.3f), (0.8f, -0.4f), (0.37f, -0.4f));
                    break;
                case Symbol.Bus:
                    Rect(-0.36f, 0.36f, 0.36f, 0.5f);
                    Rect(-0.36f, -0.28f, -0.02f, 0.36f);
                    Rect(-0.04f, 0.04f, -0.02f, 0.36f);
                    Rect(0.28f, 0.36f, -0.02f, 0.36f);
                    Rect(-0.36f, 0.36f, -0.34f, -0.02f);
                    Rect(-0.3f, -0.14f, -0.5f, -0.34f);
                    Rect(0.14f, 0.3f, -0.5f, -0.34f);
                    break;
            }
        }

        // ---------- a mesh into the scene ----------

        /// <summary>The asset file a lot's meshes are kept in: one there already is filled again and keeps its identity.</summary>
        public static Mesh Keep(Mesh mesh, string path)
        {
            var all = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToList();
            var old = all.FirstOrDefault(m => m.name == mesh.name);
            if (!old)
            {
                if (all.Count == 0) AssetDatabase.CreateAsset(mesh, path);
                else AssetDatabase.AddObjectToAsset(mesh, path);
                return mesh;
            }
            old.Clear();
            old.indexFormat = mesh.indexFormat;
            old.vertices = mesh.vertices;
            old.normals = mesh.normals;
            old.tangents = mesh.tangents;
            old.colors32 = mesh.colors32;
            old.uv = mesh.uv;
            old.uv2 = mesh.uv2;
            old.subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++) old.SetTriangles(mesh.GetTriangles(i), i);
            old.RecalculateBounds();
            old.UploadMeshData(false);
            EditorUtility.SetDirty(old);
            UnityEngine.Object.DestroyImmediate(mesh);
            return old;
        }

        public static GameObject Show(Transform parent, string name, Mesh kept, bool shadow, params Material[] materials)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = kept;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        public static GameObject Solid(Transform parent, string name, Vector3 middle, Vector3 size, DriveSurface surface, Quaternion? turn = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(middle, turn ?? Quaternion.identity);
            go.AddComponent<BoxCollider>().size = size;
            if (surface) DriveSurfaceTag.Set(go, surface);
            return go;
        }

        public static DriveSurface Surface(string name) => DriveSurfaceRegistry.Instance.Find(name);

        /// <summary>What is wrong with a lot's bays and starts, a line each: no floor, a car's box that touches something solid.</summary>
        public static List<string> Check(ParkingHallView hall)
        {
            Physics.SyncTransforms();
            var bad = new List<string>();
            var root = hall.transform;
            bool Floor(Vector3 local) => Physics.Raycast(root.TransformPoint(local) + Vector3.up, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.point.y - root.TransformPoint(local).y) < 0.06f;
            void Try(string what, Vector3 local, Vector3 ahead)
            {
                if (!Floor(local)) bad.Add(what + " has no floor");
                foreach (var c in Physics.OverlapBox(root.TransformPoint(local + Vector3.up * 0.9f), new Vector3(1f, 0.65f, 2.4f), root.rotation * Quaternion.LookRotation(ahead), ~0, QueryTriggerInteraction.Ignore))
                    bad.Add($"{what} touches {c.name}");
            }
            for (int i = 0; i < hall.Bays.Length; i++) Try($"bay {i + 1} {hall.Bays[i].position}", hall.Bays[i].position, hall.Bays[i].into);
            for (int i = 0; i < hall.Starts.Length; i++) Try($"start {i}", hall.Starts[i].position - Vector3.up * 0.6f, hall.Starts[i].forward);
            return bad;
        }

        // ---------- bays ----------

        static Vector2 Flat(Vector3 v) => new(v.x, v.z);
        internal static Vector3 Right(Vector3 into) => new(into.z, 0f, -into.x);

        /// <summary>The bays' side lines (one between two neighbours), their numbers at the mouth, wheel stops at the head and the marks of the tyres that turn in.</summary>
        public static void Bays(ParkingHallView.Bay[] bays, Cells paint, Cells stops, Cells marks, Func<int, bool> stopped)
        {
            var drawn = new HashSet<(int, int, int, int)>();
            var random = new System.Random(11);
            for (int i = 0; i < bays.Length; i++)
            {
                Vector2 at = Flat(bays[i].position), into = Flat(bays[i].into), right = Flat(Right(bays[i].into));
                float ground = bays[i].position.y; // a deck's own height
                foreach (int side in new[] { -1, 1 })
                {
                    Vector2 a = at + right * (side * BayWidth * 0.5f) - into * (BayDepth * 0.5f), b = a + into * BayDepth;
                    var key = (Mathf.RoundToInt(a.x * 4f), Mathf.RoundToInt(a.y * 4f), Mathf.RoundToInt(b.x * 4f), Mathf.RoundToInt(b.y * 4f));
                    if (drawn.Add(key)) paint.Line(a, b, 0.13f, ground + PaintHeight, White);
                }
                Vector2 number = at - into * 2.3f;
                Letters((i + 1).ToString(), new Vector3(number.x, ground + PaintHeight, number.y), Right(bays[i].into), bays[i].into, 0.62f, f => paint.Face(White, f), 1.1f);
                if (stopped(i))
                {
                    Vector2 head = at + into * 2.62f;
                    var turn = Quaternion.LookRotation(bays[i].into);
                    stops.Box(new Vector3(head.x, ground + 0.055f, head.y), new Vector3(1.9f, 0.11f, 0.2f), Kerb, turn);
                    foreach (float x in new[] { -0.62f, 0f, 0.62f })
                        stops.Box(new Vector3(head.x, ground + 0.056f, head.y) + turn * new Vector3(x, 0f, 0f), new Vector3(0.22f, 0.116f, 0.208f), Yellow, turn);
                }
                // every third or so has been turned into in a hurry
                if (random.NextDouble() > 0.42 || ground > 0.1f) continue;
                float swing = random.NextDouble() < 0.5 ? -1f : 1f, strength = 0.22f + 0.3f * (float)random.NextDouble();
                foreach (float wheel in new[] { -0.72f, 0.72f })
                {
                    var path = new List<Vector2>();
                    for (int k = 0; k <= 12; k++)
                    {
                        float t = k / 12f, bend = Mathf.Pow(1f - t, 2.2f);
                        path.Add(at + into * Mathf.Lerp(-6.6f, 1f, Mathf.Pow(t, 0.75f)) + right * (swing * bend * 5.5f + wheel * Mathf.Lerp(0.55f, 1f, t)));
                    }
                    marks.Skid(path, 0.21f, strength);
                }
            }
        }

        /// <summary>What the years left on the ground: oil under the engines, drains and covers in the lanes, cracks run over with tar. One draw for the lot.</summary>
        public static void Wear(ParkingHallView hall, string assets)
        {
            var marks = new Cells();
            var random = new System.Random(29);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            var bays = hall.Bays;
            for (int i = 0; i < bays.Length; i++)
            {
                Vector3 into = bays[i].into, side = Right(into), at = bays[i].position;
                at.y += PaintHeight + 0.008f;
                // most park nose first, some back in
                if (random.NextDouble() < 0.72)
                {
                    float size = R(0.35f, 0.85f);
                    marks.Mark(at + into * (random.NextDouble() < 0.75 ? R(0.9f, 1.7f) : R(-1.7f, -0.9f)) + side * R(-0.35f, 0.35f), into, new Vector2(size * R(1f, 1.5f), size), 0, R(0f, 1f), R(0.45f, 0.95f));
                }
                Vector3 lane = at - into * (BayDepth * 0.5f);
                if (i % 11 == 5) marks.Mark(lane - into * 0.55f + side * (BayWidth * 0.5f), side, new Vector2(0.55f, 0.32f), 1, 0f, 1f);
                if (i % 23 == 9) marks.Mark(lane - into * R(2f, 3.2f), side, Vector2.one * 0.42f, 3, 0f, 1f);
                if (i % 7 == 2) marks.Mark(lane - into * R(0.6f, 3.4f), Quaternion.Euler(0f, R(-28f, 28f), 0f) * side, new Vector2(R(2.4f, 4.6f), 0.42f), 2, R(0f, 1f), R(0.6f, 0.9f));
            }
            Show(hall.transform, "Wear", Keep(marks.Loose("Wear"), assets), false, WearLook);
        }

        /// <summary>A stout post at each bay's head with a lamp a car's roof does not hide, seen from the aisle and from behind. The lamps are one mesh, bay after bay.
        /// Under a roof (<paramref name="roof"/>: its height) it hangs over the bay's mouth instead, seen over the cars' roofs the length of the aisle.</summary>
        public static void BayLamps(ParkingHallView hall, Vector3[] at, string assets, float roof = 0f)
        {
            Shape posts = new(), lamps = new();
            for (int i = 0; i < at.Length; i++)
            {
                var turn = Quaternion.LookRotation(-hall.Bays[i].into);
                float ground = hall.Bays[i].position.y;
                Vector3 foot = new(at[i].x, ground, at[i].z), head = new(at[i].x, ground + 2.1f, at[i].z);
                if (roof > 0f)
                {
                    Vector3 over = hall.Bays[i].position - hall.Bays[i].into * 2.75f + Vector3.up * 4.62f;
                    posts.Box(new Vector3(over.x, (over.y + ground + roof) * 0.5f, over.z), new Vector3(0.14f, ground + roof - over.y, 0.14f), Pale, turn, 0.35f);
                    posts.Box(over + Vector3.up * 0.12f, new Vector3(1.2f, 0.1f, 0.3f), Pale, turn, 0.35f);
                    lamps.Box(over, new Vector3(1.14f, 0.17f, 0.26f), Coal, turn);
                    continue;
                }
                posts.Box(foot + Vector3.up * 0.12f, new Vector3(0.34f, 0.24f, 0.34f), Grey, turn, 0.15f, 0f, 0.18f);
                posts.Box(foot + Vector3.up * 1.05f, new Vector3(0.17f, 1.7f, 0.17f), Coal, turn, 0.35f);
                posts.Box(head, new Vector3(0.62f, 0.4f, 0.2f), Coal, turn, 0.35f);
                lamps.Box(head, new Vector3(0.52f, 0.3f, 0.26f), Coal, turn);
            }
            var coat = CoatBaker.Coat(true);
            var stands = Show(hall.transform, "Bay posts", Keep(posts.Loose("BayPosts"), assets), true, coat);
            var mesh = lamps.Loose("BayLamps");
            int corners = mesh.vertexCount / at.Length;
            var go = Show(hall.transform, "Bay lamps", Keep(mesh, assets), false, coat);
            hall.Lamps = go.AddComponent<ParkBayLamps>();
            hall.Lamps.Corners = corners;
            // a car leans the standing ones over; the ones under a roof hang out of its reach
            if (roof <= 0f) hall.Lamps.Posts = stands.GetComponent<MeshFilter>();
            for (int i = 0; i < at.Length; i++) hall.Bays[i].indicators = Array.Empty<Renderer>();
        }

        public static void Arrow(Cells paint, Vector2 at, Vector2 ahead, float ground = 0f)
        {
            float y = ground + PaintHeight;
            Vector2 r = new(ahead.y, -ahead.x);
            paint.Line(at - ahead * 1.5f, at + ahead * 0.5f, 0.26f, y, White);
            paint.Flat(White, y, at + ahead * 0.5f - r * 0.55f, at + ahead * 1.7f, at + ahead * 0.5f + r * 0.55f);
        }

        /// <summary>Marks where tyres always go: a smooth line through the points.</summary>
        public static void Track(Cells marks, float width, float strength, params Vector2[] p)
        {
            var line = new List<Vector2>();
            for (int i = 0; i < p.Length - 1; i++)
            for (int k = 0; k < 10; k++)
            {
                Vector2 a = p[Mathf.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Mathf.Min(p.Length - 1, i + 2)];
                float t = k / 10f;
                line.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t));
            }
            line.Add(p[^1]);
            marks.Skid(line, width, strength);
        }

        // ---------- street things ----------

        /// <summary>A field-stone wall under a coping with two rails of heavy timber on it, along a line; its solid boxes go to <paramref name="solid"/>.</summary>
        public static void Wall(Cells cells, Transform solid, DriveSurface surface, Vector2 a, Vector2 b, float thick = 0.7f, float high = 1.05f)
        {
            var d = (b - a).normalized;
            var turn = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y));
            float length = Vector2.Distance(a, b);
            Vector3 On(float along, float y) => new(a.x + d.x * along, y, a.y + d.y * along);
            cells.Masonry(On(length * 0.5f, high * 0.5f), new Vector3(thick, high, length), turn, 0.52f);
            cells.Box(On(length * 0.5f, high + 0.06f), new Vector3(thick + 0.14f, 0.14f, length + 0.07f), Kerb, turn, true);
            int bays = Mathf.Max(1, Mathf.RoundToInt(length / 4f));
            for (int i = 0; i <= bays; i++)
                cells.Box(On(length * i / bays, high + 0.65f), new Vector3(0.26f, 1.2f, 0.26f), WoodDark, turn);
            foreach (float y in new[] { 0.5f, 0.98f }) cells.Box(On(length * 0.5f, high + y), new Vector3(0.12f, 0.24f, length), Wood, turn, true);
            Solid(solid, "Wall", On(length * 0.5f, 1.55f), new Vector3(thick, 3.1f, length), surface, turn);
        }

        /// <summary>A lamp mast on a plinth, an arm to each way named (yaw).</summary>
        public static void Mast(Shape shape, Vector3 foot, float high, params float[] yaws)
        {
            shape.Box(foot + Vector3.up * 0.35f, new Vector3(0.5f, 0.7f, 0.5f), Grey, null, 0.15f, 0f, 0.12f);
            shape.Bar(foot + Vector3.up * 0.7f, foot + Vector3.up * high, 0.15f, 0.1f, Steel, 8);
            foreach (float yaw in yaws)
            {
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 top = foot + Vector3.up * (high - 0.08f), tip = top + turn * new Vector3(0f, 0.28f, 1.5f);
                shape.Bar(top, tip, 0.07f, 0.07f, Steel, 6);
                shape.Box(tip + turn * new Vector3(0f, 0.02f, 0.45f), new Vector3(0.46f, 0.15f, 1.1f), Steel, turn);
                shape.Box(tip + turn * new Vector3(0f, -0.07f, 0.45f), new Vector3(0.36f, 0.04f, 0.94f), Warm, turn, 0.3f, 1.8f);
            }
        }

        /// <summary>A gate's beam: red and white, lying toward -Z from its pivot.</summary>
        public static Shape Boom(float length)
        {
            var shape = new Shape();
            int n = Mathf.RoundToInt(length / 0.85f);
            for (int i = 0; i < n; i++)
                shape.Box(new Vector3(0f, 0f, -(i + 0.5f) * length / n), new Vector3(0.12f, 0.2f, length / n), i % 2 == 0 ? Red : Cream, null, 0.45f);
            shape.Box(new Vector3(0f, 0f, 0.35f), new Vector3(0.24f, 0.46f, 0.7f), Coal);
            return shape;
        }

        // ---------- things from the shelf ----------

        public static GameObject Prop(Transform parent, string path, Vector3 at, float yaw, float size = 1f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new InvalidOperationException("No model at " + path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = prefab.transform.localScale * size;
            return go;
        }

        /// <summary>Many models as one mesh, a submesh to a material: for what stands in rows and is always seen together. <paramref name="lod"/>: which of their levels.</summary>
        public static GameObject Merged(Transform parent, string name, string assets, bool shadow, IEnumerable<(string path, Vector3 at, float yaw, float size)> things, int lod = 0)
        {
            var pieces = new Dictionary<Material, List<CombineInstance>>();
            foreach (var (path, at, yaw, size) in things)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab) throw new InvalidOperationException("No model at " + path);
                var place = Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), prefab.transform.localScale * size) * prefab.transform.worldToLocalMatrix;
                var levels = prefab.TryGetComponent(out LODGroup group) ? group.GetLODs() : null;
                var looks = levels != null ? levels[Mathf.Min(lod, levels.Length - 1)].renderers : prefab.GetComponentsInChildren<Renderer>();
                foreach (var r in looks)
                {
                    if (!r || !r.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) continue;
                    for (int s = 0; s < filter.sharedMesh.subMeshCount; s++)
                    {
                        var material = r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)];
                        if (!pieces.TryGetValue(material, out var list)) pieces[material] = list = new List<CombineInstance>();
                        list.Add(new CombineInstance { mesh = filter.sharedMesh, subMeshIndex = s, transform = place * r.transform.localToWorldMatrix });
                    }
                }
            }
            var parts = pieces.Values.Select(l =>
            {
                var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                m.CombineMeshes(l.ToArray(), true, true);
                return new CombineInstance { mesh = m };
            }).ToArray();
            var whole = new Mesh { name = name.Replace(" ", ""), indexFormat = parts.Sum(p => p.mesh.vertexCount) > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            whole.CombineMeshes(parts, false, false);
            foreach (var p in parts) UnityEngine.Object.DestroyImmediate(p.mesh);
            return Show(parent, name, Keep(whole, assets), shadow, pieces.Keys.ToArray());
        }

        /// <summary>A model of many paints in the shared coat: one draw for its paint, its glass apart. <paramref name="without"/>: a paint left out (the one its lettering is in).</summary>
        public static (Mesh mesh, Material[] materials) Coated(string path, string assets, string without = null)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!model) throw new InvalidOperationException("No model at " + path);
            var (whole, paints) = CoatBaker.Whole(model);
            for (int i = 0; without != null && i < whole.subMeshCount; i++)
                if (paints[i].name == without) whole.SetTriangles(Array.Empty<int>(), i);
            var (mesh, materials) = CoatBaker.Bake(whole, paints, CoatBaker.Coat());
            mesh.name = model.name;
            if (mesh != whole) UnityEngine.Object.DestroyImmediate(whole);
            return (Keep(mesh, assets), materials);
        }

        public static GameObject PutTruck(Transform root, GameObject prefab, string name, Vector3 at, float yaw)
        {
            var shell = new GameObject(name);
            shell.transform.SetParent(root, false);
            shell.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            PrefabUtility.InstantiatePrefab(prefab, shell.transform);
            CarParty.Surfaces.DriveSurfaceTag.Set(shell, Surface("Metal"));
            return shell;
        }

        /// <summary>Something solid nobody sees, and the camera looks through.</summary>
        public static void Unseen(Transform solid, string name, Vector3 middle, Vector3 size, Quaternion? turn = null) => Solid(solid, name, middle, size, null, turn).AddComponent<CameraPassThrough>();

        /// <summary>The lid over the lot (named so that the hall view adds no garage ceiling) and what catches a car that fell out.</summary>
        public static void Lid(Transform root, float x0, float x1, float z0, float z1)
        {
            Solid(root, "CeilingCollision", new Vector3((x0 + x1) * 0.5f, 26f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 2f, z1 - z0), null).AddComponent<CameraPassThrough>();
            var kill = Solid(root, "KillVolume", Vector3.down * 30f, new Vector3(1400f, 10f, 1000f), null);
            kill.layer = 2; // Ignore Raycast
            kill.GetComponent<BoxCollider>().isTrigger = true;
        }

        /// <summary>The lot's hall handed to the mode when the map is loaded.</summary>
        public static void Links(ParkingHallView hall) => new GameObject("MapLinks").AddComponent<MapLinks>().SetLinks(new List<MapLinks.Link>
        {
            new() { target = "GameSystems", component = $"{typeof(ParkingMode).FullName}, {typeof(ParkingMode).Assembly.GetName().Name}", field = "hall", values = new UnityEngine.Object[] { hall } },
        });
    }
}

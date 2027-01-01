using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.EditorTools;
using CarParty.Fx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CarParty.FlagGen.EditorTools.FlagGround;
using static CarParty.ParkGen.EditorTools.ParkKit;
using static CarParty.PitchGen.EditorTools.PitchPlace;

namespace CarParty.FlagGen.EditorTools
{
    /// <summary>
    /// CAPTURE THE FLAG's Map_Flag_Mars: a research station in a basin of pale dust, by day. A landing pad on a table four metres up at either end, two ramps up to
    /// each (one of earth, one plated); between them a crater with the lander in it, a greenhouse to drive through on one hand (-Z), a rock arch on the other.
    /// The field is the same left and right.
    /// </summary>
    public static partial class FlagMars
    {
        public const string Scene = "Map_Flag_Mars";
        const string Folder = "Assets/_Game/FlagGen/Mars", Assets = Folder + "/Mars_Meshes.asset", Lands = Folder + "/Mars_Land.asset";
        const float Table = 4f, BaseX = 57f, PadR = 7.5f, RampFrom = 27f, RampTo = 45.5f, RampAt = 26.5f, HouseX = 15.5f, HouseNear = 28.1f, HouseFar = 35.4f;

        [MenuItem("Car Party/Maps/Ctf/Build Map_Flag_Mars")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build() => FlagKit.Scene(Scene, Folder, root =>
        {
            Ground(root);
            Walls(root);
            Middle(root);
            Greenhouse(root);
            foreach (int k in new[] { 1, -1 }) Station(root, k);
            Knocked(root);
            Around(root);
            Visitors(root);
            // ahead, the outer ones turned a little toward their ramp
            (float x, float z, float turn)[] starts = { (51.5f, -10f, 0f), (51.5f, 10f, 0f), (51.5f, -19f, -25f), (51.5f, 19f, 25f), (60.5f, -15.5f, -45f), (60.5f, 15.5f, 45f) };
            FlagKit.Marks(root, new Vector3(-BaseX, Table, 0f), new Vector3(BaseX, Table, 0f), starts.Select(p => (new Vector3(-p.x, Table, p.z), 90f - p.turn)), starts.Select(p => (new Vector3(p.x, Table, p.z), 270f + p.turn)));
            // a clear day: dust in the air makes the sky the colour of butterscotch, paler than the ground
            root.gameObject.AddComponent<DriftAtmosphere>().Within(1500f).ClearToSky().Sky(SkyStyle.Day).Configure(new Vector3(38f, 156f, 0f), new Color(1f, 0.93f, 0.86f), 1.3f,
                new Color(0.89f, 0.75f, 0.68f), 0.0013f, new Color(0.68f, 0.58f, 0.58f), new Color(0.72f, 0.68f, 0.7f), new Color(0.74f, 0.62f, 0.58f), new Color(0.42f, 0.31f, 0.29f), 1.05f);
        });

        /// <summary>A place on the red (1) or blue (-1) half as the plan has it: x out from the middle, y toward the greenhouse.</summary>
        static Vector3 On(int k, float x, float y, float high = 0f) => new(-k * x, high, -y);

        static Quaternion Turn(int k, float degrees) => Quaternion.LookRotation(On(k, Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)));

        // ---------- the lie of the land ----------

        static float Edge(float x, float z)
        {
            var d = new Vector2(Mathf.Abs(x), -z).normalized;
            const float e = 4.5f;
            float r = Mathf.Pow(Mathf.Pow(d.x / 70f, e) + Mathf.Pow(Mathf.Abs(d.y) / 38f, e), -1f / e);
            float t = Mathf.Atan2(Mathf.Sign(d.y) * Mathf.Pow(r * Mathf.Abs(d.y) / 38f, e * 0.5f), Mathf.Pow(r * d.x / 70f, e * 0.5f));
            return r * (1f - 0.009f * (1f + Mathf.Cos(5f * t + 0.7f)) - 0.006f * (1f + Mathf.Cos(11f * t + 2.1f)));
        }

        static float Off(float x, float z) => new Vector2(x, z).magnitude - Edge(x, z);

        static Vector2[] Ring(float beyond, int n) => Enumerable.Range(0, n).Select(i =>
        {
            // even along the edge rather than in angle: the long sides get their share
            float t = (i + 0.5f) * Mathf.PI * 2f / n, c = Mathf.Cos(t), s = Mathf.Sin(t);
            var d = new Vector2(70f * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.62f), 38f * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.62f)).normalized;
            return d * (Edge(d.x, d.y) + beyond);
        }).ToArray();

        /// <summary>The table's front edge: a prow toward the middle.</summary>
        static float Front(float y) => 46f - 2.2f * Mathf.Cos(Mathf.PI * y / 53f) + 0.7f * Mathf.Sin(0.5f * y + 1f) + 0.35f * Mathf.Sin(1.3f * y);

        static float RampTop(float a)
        {
            float u = Mathf.Clamp01((a - RampFrom) / (RampTo - RampFrom));
            return Table * (u + 0.5f * (Smooth(0f, 1f, u) - u));
        }

        static float RampSide(float a, float y)
        {
            float to = Front(Mathf.Sign(y) * RampAt);
            return RampAt - 1.2f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((a - RampFrom) / (to - RampFrom)));
        }

        /// <summary>Under 0 on a table or its ramps.</summary>
        static float High(float x, float z)
        {
            float a = Mathf.Abs(x), y = -z;
            return Mathf.Min(Mathf.Max(RampFrom - a, RampSide(a, y) - Mathf.Abs(y)), Front(Mathf.Clamp(y, -RampAt, RampAt)) - a);
        }

        static float TopAt(float x, float z) => Mathf.Lerp(Table, RampTop(Mathf.Abs(x)), Smooth(22f, 26f, Mathf.Abs(z)));

        static float Round(float x, float z)
        {
            float t = Mathf.Atan2(-z, Mathf.Abs(x));
            return new Vector2(x, z).magnitude / (1f + 0.06f * Mathf.Cos(3f * t) + 0.04f * Mathf.Cos(5f * t + 1f));
        }

        static readonly Vector2[] Bowl = { new(9f, -2.4f), new(13.5f, -1.45f), new(19.5f, 0.3f), new(24.5f, 0f) };

        static float LowAt(float x, float z)
        {
            float a = Mathf.Abs(x), y = -z, r = Round(x, z), bowl = r <= Bowl[0].x ? Bowl[0].y : 0f;
            for (int i = 1; i < Bowl.Length; i++) if (r > Bowl[i - 1].x && r <= Bowl[i].x) bowl = Mathf.Lerp(Bowl[i - 1].y, Bowl[i].y, (r - Bowl[i - 1].x) / (Bowl[i].x - Bowl[i - 1].x));
            float roll = Smooth(24.5f, 30.5f, r) * Smooth(0f, 3f, new Vector2(Mathf.Max(a - HouseX, 0f), Mathf.Max(HouseNear - y, 0f)).magnitude) * (1f - Smooth(19f, 23f, y) * Smooth(20f, 24f, a));
            return bowl + 0.44f * (Mathf.PerlinNoise(a / 7f + 5f, y / 7f + 40f) - 0.5f) * roll;
        }

        static float HighAt(float x, float z)
        {
            float t = TopAt(x, z);
            return t + LowAt(x, z) * (1f - Smooth(0f, 1.5f, t));
        }

        static float FieldAt(float x, float z) => High(x, z) < 0f ? HighAt(x, z) : LowAt(x, z);

        static float RimAt(float x, float z) => 13f + 4f * (Mathf.PerlinNoise(x / 34f + 3f, z / 34f + 8f) - 0.4f) + 2.5f * Smooth(52f, 66f, Mathf.Abs(x));

        static readonly (float x, float z, float wide, float high)[] Hills = { (160f, -590f, 210f, 130f), (-470f, -330f, 150f, 70f), (560f, -120f, 170f, 85f), (-380f, 470f, 190f, 95f), (330f, 520f, 160f, 75f), (-640f, 80f, 150f, 60f) };

        /// <summary>The plain the basin lies in.</summary>
        static float PlainAt(float x, float z)
        {
            float off = Mathf.Max(0f, Off(x, z)), y = RimAt(x, z) - 6f * Smooth(24f, 130f, off);
            y += 2.6f * (Mathf.PerlinNoise(x / 26f + 1f, z / 26f + 6f) - 0.5f) * Smooth(6f, 40f, off);
            y += 22f * (Mathf.PerlinNoise(x / 150f + 11f, z / 150f + 4f) - 0.45f) * Smooth(140f, 420f, off);
            foreach (var (hx, hz, w, h) in Hills) y += h * Mathf.Exp(-new Vector2(x - hx, z - hz).sqrMagnitude / (2f * w * w));
            return y;
        }

        static Material Dusty(string name, string hex, int kind, float amount = 0.8f, float drift = 0.55f, float smooth = 0.05f, float rim = 1f) => FlagKit.Matt($"{Folder}/M_Mars_{name}.mat", hex, kind, amount, drift, smooth: smooth, rim: rim);
        static Material Rock => Dusty("Rock", "A06A58", 6, 0.9f, 0.6f, 0f, 0.12f);
        static Material land, far;

        static void Ground(Transform root)
        {
            land = Copy(Folder + "/M_Mars_Land.mat", "Assets/_Game/ParkGen/Arizona/M_Park_Arizona_Land.mat",
                new[] { ("_GrassLush", "CB9684"), ("_GrassDry", "D9AC9A"), ("_GrassDark", "B67E6E"), ("_DirtColor", "A87362"), ("_RockColor", "B4745E"), ("_RockDark", "74443A") }, ("_Strata", 0.9f), ("_Flowers", 0f), ("_Lichen", 0f), ("_SlopeRock", 1f), ("_GrassSmoothness", 0f), ("_RockSmoothness", 0f), ("_Relief", 0.3f));
            FlagKit.Bare(land);
            land.SetVector("_RockSet", new Vector4(11f, 0.2533f, 0.1519f, 1f));
            // the same land with its rock drawn larger, for tables seen from far
            far = Copy(Folder + "/M_Mars_Far.mat", Folder + "/M_Mars_Land.mat", new (string, string)[0]);
            FlagKit.Bare(far);
            far.SetVector("_RockSet", new Vector4(34f, 0.2533f, 0.1519f, 1f));
            Kind dust = new() { material = Dusty("Dust", "CF9A88", 4), surface = "Dirt" },
                bowl = new() { material = Dusty("Bowl", "B57F70", 4), surface = "Dirt" },
                burnt = new() { material = Dusty("Burnt", "745850", 3, 0.8f, 0.8f), surface = "Dirt" },
                trail = new() { material = Dusty("Trail", "B98675", 3, 0.7f), surface = "Dirt" },
                floor = new() { material = Dusty("Plate", "8E969C", 11, 0.8f, 0.2f, 0.25f), surface = "Metal" },
                slab = new() { material = Dusty("Slab", "B9B4AA", 8, 0.7f, 0.3f), surface = "Concrete" },
                dark = new() { material = Dusty("SlabDark", "5E6368", 8, 0.7f, 0.3f), surface = "Concrete" },
                red = new() { material = Dusty("TeamRed", ColorUtility.ToHtmlStringRGB(FlagKit.TeamRed), 8, 0.4f, 0f), surface = "Concrete" },
                blue = new() { material = Dusty("TeamBlue", ColorUtility.ToHtmlStringRGB(FlagKit.TeamBlue), 8, 0.4f, 0f), surface = "Concrete" };

            var area = Rect.MinMaxRect(-76f, -44f, 76f, 44f);
            // the low ground stops at the tables' foot: under them the bots' map would read it as their floor
            var low = new FlagGround((x, z) => LowAt(x, z) - 0.06f * Smooth(0f, 0.4f, -High(x, z)), area, 2f, dust);
            low.Lay(null, (x, z) => 1.2f - Off(x, z));
            low.Lay(null, (x, z) => High(x, z) + 0.15f);
            low.Lay(bowl, (x, z) => Round(x, z) - 19.5f - 0.9f * (Mathf.PerlinNoise(x / 4f, z / 4f + 9f) - 0.5f));
            low.Lay(burnt, (x, z) => Round(x, z) - 8.2f - 2.2f * (Mathf.PerlinNoise(x / 2.2f + 30f, z / 2.2f) - 0.5f));
            low.Lay(trail, (x, z) => Trail(x, z), dust);
            low.Lay(floor, (x, z) => Mathf.Max(Mathf.Abs(x) - HouseX - 0.6f, HouseNear + z));
            int count = low.Show(root, "Low ground", Lands);

            var high = new FlagGround(HighAt, area, 2f, dust);
            high.Lay(null, (x, z) => 1.2f - Off(x, z));
            high.Lay(null, (x, z) => -High(x, z));
            high.Lay(trail, (x, z) => Mathf.Max(24f - z, Mathf.Abs(x) - RampTo));
            high.Lay(floor, (x, z) => Mathf.Max(24f + z, Mathf.Abs(x) - Front(RampAt)));
            foreach (var (team, side) in new[] { (red, -1f), (blue, 1f) })
            {
                float R(float x, float z) => new Vector2(x - side * BaseX, z).magnitude;
                high.Lay(team, (x, z) => R(x, z) - PadR);
                high.Lay(slab, (x, z) => R(x, z) - 6.6f, team);
                high.Lay(team, (x, z) => R(x, z) - 3f, slab);
                high.Lay(dark, (x, z) => R(x, z) - 2.2f, team);
            }
            Debug.Log($"[FlagMars] ground {count + high.Show(root, "High ground", Lands)} triangles");

            // the plain, from the basin's rim out
            var plain = new FlagGround(PlainAt, Rect.MinMaxRect(-104f, -72f, 104f, 72f), 4f, new Kind { material = land, surface = "Dirt", hollow = true });
            plain.Lay(null, (x, z) => Off(x, z) - 4.6f);
            plain.Show(root, "Plain", Lands, false);
            Land(root, "Land", Lands, land, (x, z) =>
            {
                float inside = Mathf.Min(104f - Mathf.Abs(x), 72f - Mathf.Abs(z));
                return PlainAt(x, z) - (inside > 0f ? 1.4f * Smooth(0f, 6f, inside) + 14f * Smooth(8f, 20f, inside) + 0.03f : 0f);
            }, 70f, 1100f, 200, 44, -20f);
        }

        // where wheels go: round the crater and up to the ramps
        static readonly Line[] Trails = new[]
        {
            Spline(6, new(-29f, 30.5f), new(-22f, 27f), new(-10f, 24.5f), new(0f, 24f), new(10f, 24.5f), new(22f, 27f), new(29f, 30.5f)),
            Spline(6, new(-28f, -30.8f), new(-21f, -31.6f), new(-15f, -31.8f)), Spline(6, new(28f, -30.8f), new(21f, -31.6f), new(15f, -31.8f)),
            Spline(6, new(-29f, 29f), new(-27f, 15f), new(-25f, 3f), new(-25f, -12f), new(-29f, -29f)), Spline(6, new(29f, 29f), new(27f, 15f), new(25f, 3f), new(25f, -12f), new(29f, -29f)),
        }.Select(p => new Line(p)).ToArray();

        static float Trail(float x, float z) => Trails.Min(t => t.Off(x, z)) - 1.7f - 0.5f * (Mathf.PerlinNoise(x / 3f + 7f, z / 3f + 4f) - 0.5f);

        // ---------- walls of rock ----------

        /// <summary>A face of rock in beds: columns of points from foot to top, every bed's edge kept crisp, round along the wall.</summary>
        static Mesh Face(string name, Vector3[][] columns, bool closed, bool[] seam)
        {
            var at = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            int n = columns.Length, rows = columns[0].Length;
            for (int j = 0; j < rows - 1; j++)
            {
                int first = at.Count;
                for (int i = 0; i <= (closed ? n : n - 1); i++)
                    foreach (int r in new[] { j, j + 1 })
                    {
                        at.Add(columns[i % n][r]);
                        uv.Add(new Vector2(i, r));
                    }
                for (int i = 0; i < (closed ? n : n - 1); i++)
                {
                    int a = first + i * 2, b = a + 1, c = a + 2, d = a + 3;
                    tris.AddRange((i + j) % 2 == 0 ? new[] { a, b, d, a, d, c } : new[] { a, b, c, b, d, c });
                }
            }
            var mesh = new Mesh { name = name, vertices = at.ToArray(), uv = uv.ToArray(), triangles = tris.ToArray() };
            mesh.RecalculateNormals();
            // a closed face meets itself: its first and last corners share their light
            if (closed)
            {
                var normals = mesh.normals;
                int row = (n + 1) * 2;
                for (int j = 0; j < rows - 1; j++)
                    foreach (int e in new[] { 0, 1 })
                    {
                        int a = j * row + e, b = a + n * 2;
                        normals[a] = normals[b] = (normals[a] + normals[b]).normalized;
                    }
                mesh.normals = normals;
            }
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Walls(Transform root)
        {
            // the basin's side: three beds with ledges on them
            var beds = new[] { (0f, -0.04f), (0.35f, 0.15f), (0.6f, 0.31f), (1.5f, 0.335f), (1.8f, 0.5f), (2.1f, 0.665f), (3f, 0.695f), (3.3f, 0.84f), (3.6f, 0.96f), (5.4f, 1f) };
            var ring = Ring(0f, 190);
            var columns = ring.Select(p =>
            {
                var way = p.normalized;
                float foot = FieldAt(p.x * 0.999f, p.y * 0.999f), lean = 0.65f + 0.8f * Mathf.PerlinNoise(p.x / 8f + 2f, p.y / 8f + 3f);
                return beds.Select((b, j) =>
                {
                    var q = p + way * (b.Item1 * lean * (0.8f + 0.4f * Mathf.PerlinNoise(p.x / 3.4f + j * 7f, p.y / 3.4f)) - 0.1f);
                    if (j == beds.Length - 1) q = p + way * 5.2f;
                    float share = j == 0 || j == beds.Length - 1 ? b.Item2 : b.Item2 + 0.05f * (Mathf.PerlinNoise(p.x / 6f, p.y / 6f + j * 5f) - 0.5f);
                    return new Vector3(q.x, j == beds.Length - 1 ? PlainAt(q.x, q.y) + 0.03f : foot + (RimAt(p.x, p.y) - foot) * share - (j == 0 ? 0.4f : 0f), q.y);
                }).ToArray();
            }).ToArray();
            Show(root, "Basin wall", Keep(Turned(Face("BasinWall", columns, true, null), p => -new Vector3(p.x, 0f, p.z)), Assets), true, land);
            FlagKit.Cage(root, Assets, Ring(0f, 120), -6f);

            // the tables' fronts and their ramps' sides
            foreach (int k in new[] { 1, -1 })
            {
                var line = new List<Vector2>();
                foreach (int e in new[] { -1, 1 })
                {
                    float to = Front(e * RampAt);
                    var side = Enumerable.Range(0, 13).Select(i => Mathf.Lerp(RampFrom + 0.05f, to, i / 13f)).Select(a => new Vector2(a, e * RampSide(a, e)));
                    if (e < 0) { line.AddRange(side); line.AddRange(Enumerable.Range(0, 37).Select(i => Mathf.Lerp(-RampAt, RampAt, i / 36f)).Select(y => new Vector2(Front(y), y))); }
                    else line.AddRange(side.Reverse());
                }
                var walls = line.Select((p, i) =>
                {
                    Vector2 d = (line[Mathf.Min(line.Count - 1, i + 1)] - line[Mathf.Max(0, i - 1)]).normalized, o = new(-d.y, d.x);
                    if (High(p.x + o.x * 0.4f, -(p.y + o.y * 0.4f)) < 0f) o = -o;
                    float top = HighAt(p.x, -p.y), foot = LowAt(p.x, -p.y), rise = top - foot, wide = Mathf.Clamp01(rise / 1.6f), rough = 0.8f + 0.45f * Mathf.PerlinNoise(p.x / 2.6f + 4f, p.y / 2.6f + 30f);
                    Vector3 P(float beyond, float share) { var q = p + o * (beyond * wide * (beyond > 0f ? rough : 1f)); return On(k, q.x, q.y, foot + rise * share); }
                    var outer = P(1.75f, 0f);
                    outer.y = LowAt(outer.x, outer.z) - 0.25f;
                    return new[] { outer, P(1.5f, 0.36f), P(1.05f, 0.42f), P(0.75f, 0.74f), P(0.3f, 0.8f), P(0.06f, 1f) + Vector3.up * 0.02f, P(-0.75f, 1f) + Vector3.up * 0.02f };
                }).ToArray();
                var mesh = Keep(Turned(Face(k > 0 ? "TableRed" : "TableBlue", walls, false, null), p => new Vector3(k, 0.4f, 0f)), Assets);
                Show(root, "Table front", mesh, true, land);
                var solid = new GameObject("Table solid");
                solid.transform.SetParent(root, false);
                solid.AddComponent<MeshCollider>().sharedMesh = mesh;
                FlagKit.Tag(solid, "Stone");
            }

            // blocks fallen from the walls, along their foot
            var rocks = new FlagRock();
            var random = new System.Random(12);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            foreach (var p in Ring(0f, 84))
            {
                if (Mathf.Abs(p.x) < HouseX + 3f && p.y < 0f || Mathf.Abs(p.y) < 11f && Mathf.Abs(p.x) > 60f || Next(0f, 1f) < 0.35f) continue;
                float s = Next(0.5f, 1.5f);
                var q = p + p.normalized * (s * 0.75f + 0.1f);
                rocks.Add(new Vector3(q.x, FieldAt(p.x * 0.999f, p.y * 0.999f), q.y), new Vector3(s * 1.2f, s * Next(0.7f, 1.3f), s), Next(0f, 360f), random.Next(400), 0.6f, 0.06f, 11, 6);
            }
            for (int i = 0; i < 46; i++)
            {
                float t = Next(0f, Mathf.PI * 2f);
                var d = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
                var q = d * (Edge(d.x, d.y) + Next(8f, 34f));
                float s = Next(0.6f, 2.2f);
                rocks.Add(new Vector3(q.x, PlainAt(q.x, q.y), q.y), new Vector3(s * 1.2f, s * Next(0.6f, 1.1f), s), Next(0f, 360f), 500 + i, 0.5f, 0.07f, 10, 6);
            }
            Show(root, "Blocks", Keep(rocks.Loose("Blocks"), Assets), true, Rock);
        }

        /// <summary>The face turned to look along <paramref name="to"/>.</summary>
        static Mesh Turned(Mesh mesh, Func<Vector3, Vector3> to)
        {
            Vector3[] at = mesh.vertices, normals = mesh.normals;
            float sum = 0f;
            for (int i = 0; i < at.Length; i++) sum += Vector3.Dot(normals[i], to(at[i]).normalized);
            if (sum >= 0f) return mesh;
            mesh.triangles = mesh.triangles.Reverse().ToArray();
            mesh.normals = normals.Select(n => -n).ToArray();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}

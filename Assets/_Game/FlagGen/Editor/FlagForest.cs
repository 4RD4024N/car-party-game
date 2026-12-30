using System.Collections.Generic;
using System.Linq;
using CarParty.EditorTools;
using CarParty.Fx;
using CarParty.ParkGen.EditorTools;
using CarParty.PitchGen.EditorTools;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CarParty.FlagGen.EditorTools.FlagGround;
using static CarParty.ParkGen.EditorTools.ParkKit;
using static CarParty.PitchGen.EditorTools.PitchPlace;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.FlagGen.EditorTools
{
    /// <summary>
    /// CAPTURE THE FLAG's Map_Flag_Forest: two camps on the floor of a granite valley on a clear morning. A river in a gully between them, under a wide log bridge
    /// and two narrow ones, with slips down to its bed; it comes out of the falls at the foot of the great wall (+Z) and goes under the rocks at the other end.
    /// The field turned half round is itself.
    /// </summary>
    public static partial class FlagForest
    {
        public const string Scene = "Map_Flag_Forest";
        const string Folder = "Assets/_Game/FlagGen/Forest", Assets = Folder + "/Forest_Meshes.asset", Lands = Folder + "/Forest_Land.asset";
        static readonly Vector2 Base = new(-55f, -3f);

        [MenuItem("Car Party/Maps/Ctf/Build Map_Flag_Forest")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build() => FlagKit.Scene(Scene, Folder, root =>
        {
            Ground(root);
            River(root);
            Massifs(root);
            Bridges(root);
            Fence(root);
            Cover(root);
            Pines(root);
            Knocked(root);
            Around(root);
            // six starts on a ring round the flag, looking out of the camp
            var reds = new[] { 167f, 193f, 141f, 219f, 115f, 245f }.Select(a => (at: -At(a, 17f, 55f, 3f), yaw: 270f - a)).ToArray();
            FlagKit.Marks(root, new Vector3(Base.x, FieldAt(Base.x, Base.y), Base.y), new Vector3(-Base.x, FieldAt(-Base.x, -Base.y), -Base.y),
                reds.Select(s => (new Vector3(s.at.x, FieldAt(s.at.x, s.at.y), s.at.y), s.yaw)), reds.Select(s => (new Vector3(-s.at.x, FieldAt(-s.at.x, -s.at.y), -s.at.y), s.yaw + 180f)));
            // morning, the sun over the open end, on the great wall and the falls
            root.gameObject.AddComponent<DriftAtmosphere>().Within(1500f).ClearToSky().Sky(SkyStyle.Day).Configure(new Vector3(36f, 28f, 0f), new Color(1f, 0.92f, 0.78f), 1.36f,
                new Color(0.72f, 0.82f, 0.88f), 0.0011f, new Color(0.26f, 0.5f, 0.82f), new Color(0.5f, 0.6f, 0.76f), new Color(0.62f, 0.66f, 0.62f), new Color(0.34f, 0.37f, 0.28f), 1f);
        });

        static Vector2 At(float bearing, float far, float x, float z) => new(x + far * Mathf.Cos(bearing * Mathf.Deg2Rad), z + far * Mathf.Sin(bearing * Mathf.Deg2Rad));

        // ---------- the lie of the land ----------

        static float Edge(float t)
        {
            float r = Mathf.Pow(Mathf.Pow(Mathf.Abs(Mathf.Cos(t)) / 71f, 4f) + Mathf.Pow(Mathf.Abs(Mathf.Sin(t)) / 39f, 4f), -0.25f);
            return r * (1f + 0.02f * Mathf.Cos(2f * t - 0.7f) + 0.016f * Mathf.Cos(4f * t + 1.9f) + 0.01f * Mathf.Cos(6f * t + 0.4f));
        }

        static float Off(float x, float z) => new Vector2(x, z).magnitude - Edge(Mathf.Atan2(z, x));

        static Vector2[] Ring(float beyond, int n) => Enumerable.Range(0, n).Select(i =>
        {
            float t = i * Mathf.PI * 2f / n;
            return new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * (Edge(t) + beyond);
        }).ToArray();

        static float Bend(float z) => 4.5f * Mathf.Sin(Mathf.PI * z / 52f);
        static readonly Line Stream = new(Enumerable.Range(0, 51).Select(i => new Vector2(Bend(-50f + 2f * i), -50f + 2f * i)));

        /// <summary>The river's own axes at a place on it: across, and the way it runs from -Z to +Z.</summary>
        static (Vector3 at, Quaternion turn) Over(float z)
        {
            float slope = 4.5f * Mathf.PI / 52f * Mathf.Cos(Mathf.PI * z / 52f);
            return (new Vector3(Bend(z), 0f, z), Quaternion.LookRotation(new Vector3(slope, 0f, 1f)));
        }

        // across the gully: the channel, a shelf on either hand, the wall's foot and its lip
        const float Channel = 1.8f, ShelfAt = 3f, Foot = 4.7f, Lip = 5.6f, Bed = -3.35f, Shelf = -3f, WaterAt = -3.1f, SlipHalf = 3.6f, SlipBlend = 3f, SlipEnd = 16.5f, Face = 29.6f;
        static readonly float[] Slips = { 14.5f, -14.5f };

        static float SlipEdge(float x, float z)
        {
            float best = 99f;
            foreach (float at in Slips)
            {
                var (o, turn) = Over(at);
                var p = Quaternion.Inverse(turn) * (new Vector3(x, 0f, z) - o);
                float u = (Mathf.Abs(p.x) - (Foot + SlipEnd) * 0.5f) / 6.4f, v = p.z / 5f;
                best = Mathf.Min(best, (Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 4f) + Mathf.Pow(Mathf.Abs(v), 4f), 0.25f) - 1f) * 5f);
            }
            return best;
        }

        /// <summary>The valley floor and what stands round it, before the gully.</summary>
        static float Valley(float x, float z)
        {
            float off = Off(x, z), y = 0f;
            if (off > 0f)
            {
                float wave = Mathf.PerlinNoise(x / 26f + 5f, z / 26f + 9f);
                y = Smooth(4f, 40f, off) * (wave * 2.6f - 0.6f);
                y = Mathf.Max(y, Wall(x, z));
            }
            foreach (int k in new[] { -1, 1 }) y = Mathf.Lerp(1f, y, Smooth(9.5f, 21f, new Vector2(x - Base.x * k, z - Base.y * k).magnitude));
            return y;
        }

        // where the great walls' feet are, along the valley (x): buttresses and gullies
        static float Buttress(float x, float seed) => 17f * (Mathf.PerlinNoise(x / 58f + seed, 3.1f) - 0.5f) * 2f + 7f * Mathf.Abs(2f * Mathf.PerlinNoise(x / 17f + seed, 8.4f) - 1f) + 0.00055f * x * x;

        static float Wall(float x, float z)
        {
            float y = -20f, rough = Mathf.PerlinNoise(x / 90f + 2f, z / 90f + 7f);
            foreach (int k in new[] { 1, -1 })
            {
                float d = z * k - (k > 0 ? 92f : 170f) - Buttress(x, k > 0 ? 11f : 23f);
                if (d < -46f) continue;
                float high = (k > 0 ? 118f : 104f) + 46f * (Mathf.PerlinNoise(x / 130f + 6f * k, 1.7f) - 0.4f);
                // broken stone at its foot, the sheer face in three lifts, then the woods over it
                float at = 9f * Smooth(-34f, 0f, d) + high * (0.46f * Smooth(0f, 7f, d) + 0.3f * Smooth(10f, 17f, d) + 0.24f * Smooth(22f, 40f, d)) + Mathf.Max(0f, d - 40f) * (0.24f + 0.25f * rough);
                y = Mathf.Max(y, at);
            }
            // a dome split down its face, far up the valley, and a rounded one the other way
            float far = new Vector2(x - 640f, (z - 30f) * 1.15f).magnitude / 190f;
            if (far < 1f && z < 74f + x * 0.02f) y = Mathf.Max(y, 250f * Mathf.Pow(1f - far * far, 0.42f));
            float round = new Vector2(x + 600f, z + 10f).magnitude / 250f;
            if (round < 1f) y = Mathf.Max(y, 150f * Mathf.Sqrt(1f - round * round));
            return y;
        }

        static float LandAt(float x, float z)
        {
            float y = Valley(x, z), g = 1f - Smooth(38f, 43f, Mathf.Abs(z));
            if (g <= 0f || Mathf.Abs(x) > 40f) return y;
            float s = Stream.Off(x, z);
            if (s >= SlipEnd + 0.5f) return y;
            if (s < Lip)
            {
                float cut = s > Foot ? Mathf.Lerp(Shelf, y, (s - Foot) / (Lip - Foot)) : s > ShelfAt ? Shelf : Mathf.Lerp(Bed, Shelf, Smooth(Channel, ShelfAt, s));
                y = Mathf.Lerp(y, cut, g);
            }
            if (s > Foot - 0.05f)
                foreach (float at in Slips)
                {
                    float k = 1f - Smooth(SlipHalf, SlipHalf + SlipBlend, Mathf.Abs(z - at));
                    if (k <= 0f) continue;
                    float slope = Shelf * (1f - Mathf.Clamp01((s - Foot) / (SlipEnd - Foot)));
                    if (slope < y) y = Mathf.Lerp(y, slope, k);
                }
            return y;
        }

        static float FieldAt(float x, float z) => LandAt(x, z);

        // the tracks from the camp to the three bridges; blue's are these turned half round
        static readonly Line[] Tracks = new[]
        {
            Spline(6, new(-47.5f, -3f), new(-38f, -4f), new(-30f, -8f), new(-21f, -6.5f), new(-13f, -0.5f), new(-7.1f, 1.9f)),
            Spline(6, new(-40f, -6f), new(-32f, -15f), new(-22f, -23f), new(-11.9f, -26f)),
            Spline(6, new(-40f, -0.5f), new(-31f, 10f), new(-18f, 21f), new(-2.9f, 26f)),
        }.SelectMany(p => new[] { new Line(p), new Line(p.Select(q => -q)) }).ToArray();

        static float TrackEdge(float x, float z) => Tracks.Min(t => t.Off(x, z)) - 1.75f - 0.25f * (Mathf.PerlinNoise(x / 3f + 7f, z / 3f + 4f) - 0.5f);

        const float FarX = 88f, FarZ = 62f;
        static Material Granite => FlagKit.Matt(Folder + "/M_Forest_Granite.mat", "B4AEA2", 6, 0.85f, 0.7f, rim: 0.3f);

        static void Ground(Transform root)
        {
            var land = Copy(Folder + "/M_Forest_Land.mat", "Assets/_Game/ParkGen/Canakkale/M_Park_Canakkale_Land.mat",
                new[] { ("_GrassLush", "55762F"), ("_GrassDry", "8C8648"), ("_GrassDark", "35502A"), ("_RockColor", "C4C0B8"), ("_RockDark", "8C8881") }, ("_Flowers", 0.1f), ("_Strata", 0.12f), ("_DryAmount", 0.35f), ("_Lichen", 0.03f), ("_SlopeRock", 1f));
            FlagKit.Bare(land);
            // slabs of a hundred-metre wall, not a boulder's cracks
            land.SetVector("_RockSet", new Vector4(23f, 0.2565f, 0.2347f, 0f));
            Material M(string name, string hex, int kind, float amount = 0.85f, float drift = 0.6f) => FlagKit.Matt($"{Folder}/M_Forest_{name}.mat", hex, kind, amount, drift);
            FlagGround.Kind wild = new() { material = land, surface = "Grass", hollow = true },
                grass = new() { material = M("Grass", "557A34", 2, 0.85f, 0.9f), surface = "Grass" },
                needles = new() { material = M("Needles", "7E5C3E", 3, 0.9f, 0.9f), surface = "Dirt" },
                camp = new() { material = M("Camp", "A08A68", 3, 0.85f, 0.7f), surface = "Dirt" },
                track = new() { material = M("Track", "BDA47C", 3, 0.8f, 0.5f), surface = "Dirt" },
                red = new() { material = M("TeamRed", ColorUtility.ToHtmlStringRGB(FlagKit.TeamRed), 3, 0.5f, 0f), surface = "Dirt" },
                blue = new() { material = M("TeamBlue", ColorUtility.ToHtmlStringRGB(FlagKit.TeamBlue), 3, 0.5f, 0f), surface = "Dirt" },
                rock = new() { material = Granite, surface = "Stone" },
                gravel = new() { material = M("Gravel", "A79D8A", 5, 0.9f, 0.6f), surface = "Gravel" },
                bed = new() { material = M("Bed", "6E6A58", 5, 0.9f, 0.6f), surface = "Gravel" };
            var ground = new FlagGround(LandAt, Rect.MinMaxRect(-FarX, -FarZ, FarX, FarZ), 1.9f, wild);
            ground.Lay(grass, (x, z) => Off(x, z) - 0.5f);
            foreach (int k in new[] { 1, -1 })
                ground.Lay(camp, (x, z) =>
                {
                    float dx = x * k - Base.x + 1.5f, dz = z * k - Base.y, t = Mathf.Atan2(dz, dx);
                    return new Vector2(dx / 0.92f, dz / 1.08f).magnitude - 17.2f - 1.1f * Mathf.Sin(3f * t + 0.8f) - 0.7f * Mathf.Sin(7f * t);
                }, grass);
            ground.Lay(needles, (x, z) => FieldPines.Min(p => new Vector2(x - p.x, z - p.y).magnitude) - 2.7f - 0.7f * (Mathf.PerlinNoise(x / 1.6f, z / 1.6f + 8f) - 0.5f) * 2f, grass);
            ground.Lay(track, TrackEdge, grass, needles, camp);
            ground.Lay(camp, SlipEdge, grass, needles, track);
            float Gully(float x, float z) => Mathf.Max(Stream.Off(x, z), (Mathf.Abs(z) - 41.5f) * 4f + Lip);
            ground.Lay(rock, (x, z) => Gully(x, z) - Lip - 0.7f + 0.3f * Mathf.PerlinNoise(x, z), grass, needles, track);
            ground.Lay(gravel, (x, z) => Gully(x, z) - Foot);
            ground.Lay(bed, (x, z) => Gully(x, z) - ShelfAt);
            float FromBase(float x, float z, int k) => new Vector2(x - Base.x * k, z - Base.y * k).magnitude;
            ground.Lay(red, (x, z) => FromBase(x, z, 1) - 7.2f);
            ground.Lay(blue, (x, z) => FromBase(x, z, -1) - 7.2f);
            ground.Lay(track, (x, z) => Mathf.Min(FromBase(x, z, 1), FromBase(x, z, -1)) - 6.3f);
            Debug.Log($"[FlagForest] ground {ground.Show(root, "Ground", Lands)} triangles");

            float Lower(float x, float z)
            {
                float inside = Mathf.Min(FarX - Mathf.Abs(x), FarZ - Mathf.Abs(z));
                return LandAt(x, z) - (inside > 0f ? 0.8f * Smooth(0f, 5f, inside) + 0.03f : 0f);
            }
            Land(root, "Land", Lands, land, Lower, 60f, 900f, 230, 66, -15f);
        }

        // ---------- the river ----------

        static void River(Transform root)
        {
            const int n = 60;
            float[] across = { -3.4f, -1.4f, 1.4f, 3.4f };
            var mesh = new Mesh { name = "River" };
            var at = new List<Vector3>();
            var flow = new List<Vector2>();
            var tint = new List<Color>();
            var tris = new List<int>();
            float from = Face + 2.2f, along = 0f;
            for (int i = 0; i <= n; i++)
            {
                // from the falls down
                float z = Mathf.Lerp(from, -from, i / (float)n);
                var (o, turn) = Over(z);
                if (i > 0) along += Vector3.Distance(o, Over(Mathf.Lerp(from, -from, (i - 1) / (float)n)).at);
                foreach (float u in across)
                {
                    var p = o + turn * new Vector3(u, 0f, 0f);
                    at.Add(new Vector3(p.x, WaterAt, p.z));
                    flow.Add(new Vector2(-u, along));
                    tint.Add(new Color(1f - Smooth(3f, 10f, Face - z), 1f, 0f, 1f));
                }
                if (i == 0) continue;
                for (int q = 0; q < across.Length - 1; q++)
                {
                    int a = (i - 1) * across.Length + q, c = a + across.Length;
                    tris.AddRange(new[] { a, a + 1, c, a + 1, c + 1, c });
                }
            }
            (mesh.vertices, mesh.uv, mesh.uv2, mesh.colors, mesh.triangles) = (at.ToArray(), at.Select(p => new Vector2(p.x, p.z)).ToArray(), flow.ToArray(), tint.ToArray(), tris.ToArray());
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (mesh.normals[0].y < 0f) { mesh.triangles = mesh.triangles.Reverse().ToArray(); mesh.RecalculateNormals(); mesh.RecalculateTangents(); }
            var m = PrototypeBuilder.FlagWater("FlagForest_River", true);
            foreach (var (name, hex) in new[] { ("_ShallowColor", "4F9A8E"), ("_DeepColor", "1C5E68"), ("_SkyZenith", "7DB2E6"), ("_FoamColor", "F2F8F8") }) m.SetColor(name, Hex(hex));
            foreach (var (name, value) in new[] { ("_DepthFade", 0.32f), ("_Clarity", 0.5f), ("_BedTint", 0.5f), ("_Reflection", 0.45f), ("_FoamWidth", 0.08f), ("_FoamStrength", 1f), ("_VertexFoam", 1.15f), ("_RippleSize", 4.5f), ("_RippleStrength", 0.34f),
                ("_RippleSpeed", 0.3f), ("_Refraction", 0.03f), ("_Caustics", 0.7f), ("_Gloss", 420f), ("_Glint", 1.3f), ("_WaveHeight", 0f), ("_FlowSpeed", 1.7f), ("_FlowFoam", 0.8f) }) m.SetFloat(name, value);
            EditorUtility.SetDirty(m);
            Show(root, "River", Keep(mesh, Lands), false, m);
            // driftwood comes down with it
            var s = new Shape();
            FlagKit.Log(s, new Vector3(0f, 0f, -1.5f), new Vector3(0f, 0f, 1.5f), 0.2f, BarkDark, 7);
            s.Bar(new Vector3(0f, 0f, 0.5f), new Vector3(0.45f, 0.3f, 0.8f), 0.07f, 0.04f, BarkDark, 5);
            var log = Keep(s.Loose("Driftwood"), Assets);
            var drift = new GameObject("Driftwood").transform;
            drift.SetParent(root, false);
            // back again under the ground
            var way = Enumerable.Range(0, 16).Select(i => Over(Mathf.Lerp(Face + 3f, -Face - 3f, i / 15f)).at + Vector3.up * (WaterAt + 0.02f))
                .Concat(new[] { new Vector3(-Bend(Face), -9f, -Face - 5f), new Vector3(0f, -9f, 0f), new Vector3(Bend(Face), -9f, Face + 5f) }).ToArray();
            for (int i = 0; i < 5; i++)
            {
                var go = Show(drift, "Log", log, true, CoatBaker.Coat());
                GameObjectUtility.SetStaticEditorFlags(go, 0);
                go.transform.localPosition = way[i * 3];
            }
            drift.gameObject.AddComponent<DriftCableway>().Configure(way, 1.7f);
        }

        // ---------- the rocks at the river's two ends ----------

        static void Massifs(Transform root)
        {
            var solid = new GameObject("Rock solids").transform;
            solid.SetParent(root, false);
            var rocks = new FlagRock();
            var trees = new List<(string, Vector3, float, float)>();
            var random = new System.Random(12);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            float middle = Bend(Face);
            foreach (int e in new[] { 1, -1 })
            {
                // its own axes: along the wall, and out of the field
                Vector3 P(float along, float y, float outward) => new(e * (middle + along), y, e * (Face + outward));
                float yaw = e > 0 ? 0f : 180f;
                foreach (var (x, o, w, h, d, seed) in new[] { (-6.6f, 3.6f, 3.6f, 14.8f, 4f, 1), (6.7f, 3.6f, 3.7f, 16f, 4f, 2), (-11.6f, 5.6f, 3.9f, 10.6f, 4.4f, 3), (11.8f, 5.6f, 4f, 12.4f, 4.3f, 4), (-14.6f, 10.6f, 3.8f, 7.6f, 4.8f, 5), (14.4f, 10.6f, 3.8f, 8.8f, 4.8f, 6),
                    (-7f, 11.6f, 5.6f, 17.4f, 4.6f, 7), (7.2f, 12f, 5.6f, 19.4f, 4.8f, 8), (0f, 17f, 7f, 15.6f, 4.6f, 9) })
                    rocks.Add(P(x, 0f, o), new Vector3(w, h, d), yaw, seed + (e > 0 ? 0 : 20), 0.9f, 0.045f, 19, 11, 4f);
                // fallen blocks at its foot, clear of the way to the narrow bridges
                foreach (var (x, o, r) in new[] { (-10.4f, 0.9f, 1.1f), (-13.6f, 2f, 1.4f), (10.8f, 0.8f, 1.2f), (14.2f, 2.4f, 1.5f), (-16.4f, 6f, 1.2f), (16.6f, 6.4f, 1.1f) })
                    rocks.Add(P(x, 0f, o), new Vector3(r, r * Next(0.8f, 1.2f), r * 0.9f), Next(0f, 360f), random.Next(99) + 40, 0.5f, 0.07f, 11, 6);
                var line = new[] { (-5.9f, 0f), (5.9f, 0f), (10f, 0.9f), (15f, 3.6f), (16.5f, 9f), (15f, 16f), (-15f, 16f), (-16.5f, 9f), (-15f, 3.6f), (-10f, 0.9f) }.Select(p => P(p.Item1, 0f, p.Item2)).Select(p => new Vector2(p.x, p.z)).ToArray();
                FlagKit.Prism(solid, Assets, "Massif", line, -4.2f, FlagKit.Lid, "Stone");
                foreach (var (x, y, o, h) in new[] { (-11.6f, 9.9f, 6f, 8f), (12f, 11.6f, 6.4f, 7f), (-14.6f, 6.8f, 11f, 9f), (14.6f, 8f, 11f, 10f), (-8f, 16.6f, 12f, 8f), (8.6f, 18.6f, 12.4f, 7f), (2f, 14.6f, 18f, 9f), (-3.4f, 14.4f, 17.6f, 7f) })
                    trees.Add((Pine(random.Next(3)), P(x, y, o), Next(0f, 360f), h));
                // where it runs in under the rock: a low dark mouth; where it comes out: the ledge it falls from
                if (e < 0)
                {
                    rocks.Add(P(0f, 0.6f, 4.4f), new Vector3(5.4f, 10.4f, 3.9f), yaw, 31, 0.9f, 0.045f, 19, 10, 1.4f);
                    rocks.Add(P(-3.9f, -3.2f, 0.7f), new Vector3(1.5f, 4.4f, 1.5f), yaw, 32, 0.8f, 0.06f, 11, 7);
                    rocks.Add(P(3.9f, -3.2f, 0.7f), new Vector3(1.5f, 4.2f, 1.5f), yaw, 33, 0.8f, 0.06f, 11, 7);
                }
                else rocks.Add(P(0f, -3.4f, 5.2f), new Vector3(4.6f, 12.3f, 4.4f), yaw, 34, 0.95f, 0.045f, 19, 11, 0.6f);
            }
            var dark = new Shape();
            dark.Box(new Vector3(-middle, -1.6f, -Face - 1.7f), new Vector3(7f, 3.6f, 0.3f), new Color32(18, 22, 24, 255), null, 0.02f);
            Show(root, "Cave", Keep(dark.Loose("Cave"), Assets), false, CoatBaker.Coat());
            Show(root, "Massifs", Keep(rocks.Loose("Massifs"), Assets), true, Granite);
            Merged(root, "Crown pines", Assets, true, trees);

            // the lower fall, off its ledge, bowed out
            FlagKit.Fall(root, Lands, "FlagForest_LowerFall", "Lower fall", new[] { new Vector3(middle, 9.05f, Face + 4.4f), new Vector3(middle, 9f, Face + 1.6f), new Vector3(middle, 8.7f, Face + 0.75f) }
                .Concat(Enumerable.Range(1, 9).Select(i => new Vector3(middle, Mathf.Lerp(8.7f, WaterAt, Mathf.Pow(i / 9f, 1.5f)), Face + 0.75f - 1.5f * Mathf.Pow(i / 9f, 0.7f)))).ToArray(), Vector3.right, 4.4f, 1.12f, Vector3.back);
            // the great one behind it, down the wall in the wall's own three lifts
            var high = new List<Vector3>();
            const float x0 = 34f;
            float z0 = Enumerable.Range(0, 400).Select(i => 80f + i * 0.4f).First(z => Wall(x0, z) > 96f);
            for (float z = z0 + 2f; z > 60f && LandAt(x0, z) > 10f; z -= 0.8f) high.Add(new Vector3(x0, Mathf.Max(LandAt(x0, z), Mathf.Max(LandAt(x0 - 3f, z), LandAt(x0 + 3f, z))) + 0.6f, z - 1.6f));
            for (int pass = 0; pass < 3; pass++) for (int i = 1; i < high.Count - 1; i++) high[i] = new Vector3(high[i].x, Mathf.Max(high[i].y, (high[i - 1].y + high[i + 1].y) * 0.5f), Mathf.Min(high[i].z, (high[i - 1].z + high[i + 1].z) * 0.5f));
            FlagKit.Fall(root, Lands, "FlagForest_GreatFall", "Great fall", high.ToArray(), Vector3.right, 7f, 1.9f, Vector3.back);

            var air = new GameObject("Air").transform;
            air.SetParent(root, false);
            var c = root.position;
            Color mist = new(0.93f, 0.96f, 0.97f, 0.3f);
            PrototypeBuilder.FlagPuffs(air, "Falls mist", c + new Vector3(middle, WaterAt + 0.4f, Face - 1.4f), "FlagForestMist", mist, false, 80, 15f, new(2.6f, 4f), new(0.6f, 1.5f), new(1.8f, 3.4f), 38f, 2.2f, 1.8f);
            PrototypeBuilder.FlagPuffs(air, "Great mist", c + high[^1] + Vector3.back * 3f, "FlagForestMist", mist, false, 60, 6f, new(6f, 9f), new(1.5f, 3f), new(9f, 15f), 34f, 7f, 2f);
            PrototypeBuilder.FlagPuffs(air, "Cave mist", c + new Vector3(-middle, WaterAt + 0.5f, -Face + 0.4f), "FlagForestMist", mist, false, 24, 3.5f, new(4f, 6f), new(0.15f, 0.4f), new(2f, 3.2f), 20f, 2f, 1.6f, 0.3f, 0.6f);
        }
    }
}

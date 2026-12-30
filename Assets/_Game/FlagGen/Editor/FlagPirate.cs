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
    /// CAPTURE THE FLAG's Map_Flag_Pirate: a cove in the Caribbean with the sun going down over the sea (+Z). A galleon is beached at either end, the flag on its
    /// deck, two gangways up to it; between them a knee-deep lagoon, an island with a way through its rock, a sandbar on either hand and plank bridges out to them.
    /// The field is the same left and right.
    /// </summary>
    public static partial class FlagPirate
    {
        public const string Scene = "Map_Flag_Pirate";
        const string Folder = "Assets/_Game/FlagGen/Pirate", Assets = Folder + "/Pirate_Meshes.asset", Lands = Folder + "/Pirate_Land.asset";
        const float ShipX = 61.5f, Deck = 4.5f, ForeDeck = Deck + 1.8f, AftDeck = Deck + 2.6f, CastleAt = 12.5f, WaterAt = -0.08f, Under = -0.5f;

        [MenuItem("Car Party/Maps/Ctf/Build Map_Flag_Pirate")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build() => FlagKit.Scene(Scene, Folder, root =>
        {
            Ground(root);
            Sea(root);
            Cliffs(root);
            Island(root);
            foreach (int k in new[] { 1, -1 }) Ship(root, k);
            Ways(root);
            Shore(root);
            Knocked(root);
            Around(root);
            var starts = new[] { new Vector2(-47.5f, -16f), new Vector2(-47.5f, 16f), new Vector2(-47.5f, -23.5f), new Vector2(-47.5f, 23.5f), new Vector2(-41f, -19.5f), new Vector2(-41f, 19.5f) };
            FlagKit.Marks(root, new Vector3(-ShipX, Deck, 0f), new Vector3(ShipX, Deck, 0f), starts.Select(p => (new Vector3(p.x, LandAt(p.x, p.y), p.y), 90f)), starts.Select(p => (new Vector3(-p.x, LandAt(-p.x, p.y), p.y), 270f)));
            // the last hour of the sun, out over the sea
            root.gameObject.AddComponent<DriftAtmosphere>().Within(1500f).ClearToSky().Sky(SkyStyle.GoldenHour).Configure(new Vector3(23f, 163f, 0f), new Color(1f, 0.84f, 0.64f), 1.38f,
                new Color(0.93f, 0.8f, 0.68f), 0.0008f, new Color(0.34f, 0.5f, 0.78f), new Color(0.52f, 0.58f, 0.72f), new Color(0.8f, 0.7f, 0.58f), new Color(0.36f, 0.32f, 0.29f), 1.05f);
        });

        /// <summary>A place on the red (1) or blue (-1) half as the plan has it: x out from the middle, z along.</summary>
        static Vector3 On(int k, float x, float z, float y = 0f) => new(-k * x, y, z);

        // ---------- the lie of the land ----------

        static float Edge(float t)
        {
            float r = Mathf.Pow(Mathf.Pow(Mathf.Abs(Mathf.Cos(t)) / 70f, 4.2f) + Mathf.Pow(Mathf.Abs(Mathf.Sin(t)) / 38f, 4.2f), -1f / 4.2f);
            // the same left and right
            float a = Mathf.Atan2(Mathf.Sin(t), Mathf.Abs(Mathf.Cos(t)));
            return r * (1f - 0.008f * (1f + Mathf.Cos(6f * a - 1.9f)) - 0.006f * (1f + Mathf.Cos(13f * a - 0.4f)));
        }

        static float Off(float x, float z) => new Vector2(x, z).magnitude - Edge(Mathf.Atan2(z, x));

        static Vector2[] Ring(float beyond, int n) => Enumerable.Range(0, n).Select(i =>
        {
            float t = i * Mathf.PI * 2f / n;
            return new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * (Edge(t) + beyond);
        }).ToArray();

        static float Beach(float z) => 32f + 5.5f * (z / 38f) * (z / 38f) + 1.3f * Mathf.Sin(-z * 0.21f + 0.6f) + 0.8f * Mathf.Sin(-z * 0.47f + 2f);

        /// <summary>Metres out into the water from the nearest sand, under 0 on it.</summary>
        static float Wet(float x, float z)
        {
            x = Mathf.Abs(x);
            float island = (new Vector2(x / 21f, z / 14.5f).magnitude - 1f) * 14.5f, bar = (new Vector2(x / 16f, (Mathf.Abs(z) - 29f) / 6.5f).magnitude - 1f) * 6.5f;
            return Mathf.Min(island, bar, Beach(z) - x) + 1.1f * (Mathf.PerlinNoise(x / 6f + 5f, z / 6f + 50f) - 0.5f);
        }

        /// <summary>1 where rock walls the cove in, 0 along the reef that parts it from the sea.</summary>
        static float Walled(float x, float z) => Smooth(-37f, -23f, -z + 1.3f * Mathf.Max(0f, Mathf.Abs(x) - 30f));

        static readonly Vector2 Fort = new(-104f, 34f);
        static readonly (float x, float z, float wide, float high)[] Hills = { (60f, -240f, 120f, 92f), (-170f, -170f, 90f, 70f), (240f, -90f, 95f, 62f), (-270f, 30f, 70f, 40f), (270f, 70f, 70f, 34f), (-40f, -420f, 150f, 64f) },
            Islets = { (150f, 330f, 34f, 30f), (-210f, 420f, 46f, 40f), (-60f, 600f, 60f, 34f), (330f, 520f, 50f, 46f) };

        static float LandAt(float x, float z)
        {
            float off = Off(x, z), y;
            if (off <= 0.3f)
            {
                float d = Wet(x, z);
                y = Under * Smooth(0f, 3.6f, d);
                float isle = (1f - new Vector2(x / 21f, z / 14.5f).magnitude) * 14.5f, up = Mathf.Abs(x) - Beach(z);
                if (isle > 0f) y = Mathf.Max(y, 1.1f * Smooth(0.5f, 8.5f, isle));
                if (up > 0f) y = Mathf.Max(y, 0.3f * Smooth(2f, 16f, up));
                if (off <= 0f) return y;
            }
            float k = Walled(x, z), rough = Mathf.PerlinNoise(x / 9f + 3f, z / 9f + 5f), wide = Mathf.PerlinNoise(x / 34f + 7f, z / 34f + 2f);
            float foot = Mathf.Lerp(Under - 0.1f, 0.2f, k), top = 9f + 5f * wide + 2f * Smooth(50f, 66f, Mathf.Abs(x));
            // two lifts with a ledge between, then the hills
            float wall = foot + (top - foot) * (0.52f * Smooth(0.3f, 2.4f + 2.2f * rough, off) + 0.48f * Smooth(4.4f + 2f * rough, 8f + 3f * rough, off));
            wall += 3f * (Mathf.PerlinNoise(x / 26f + 1f, z / 26f + 6f) - 0.4f) * Smooth(10f, 40f, off);
            foreach (var (hx, hz, w, h) in Hills) wall += h * Mathf.Exp(-(new Vector2(x - hx, z - hz)).sqrMagnitude / (2f * w * w)) * Smooth(30f, 170f, off);
            float sea = Mathf.Lerp(foot, -6f, Smooth(4f, 14f, off));
            y = Mathf.Lerp(sea, wall, k);
            // the headland the fort stands on
            float fort = (new Vector2(x, z) - Fort).magnitude;
            y = Mathf.Lerp(y, 12.5f, 1f - Smooth(15f, 26f, fort));
            foreach (var (hx, hz, w, h) in Islets) y += (h + 6f) * Mathf.Exp(-(new Vector2(x - hx, z - hz)).sqrMagnitude / (2f * w * w)) * (1f - k);
            return y;
        }

        static Material Limestone => FlagKit.Matt(Folder + "/M_Pirate_Rock.mat", "BFA47C", 6, 0.9f, 0.7f, smooth: 0f, rim: 0.12f);
        static Material Dry => FlagKit.Matt(Folder + "/M_Pirate_Sand.mat", "E8CE9C", 4, 0.85f, 0.6f);

        // the hull's half width at the deck, by how far along (the bow at 24.5): 0 amidships
        static readonly Vector2[] Side = { new(-19.5f, 4.5f), new(-16f, 6.1f), new(-12.5f, 6.9f), new(-11f, 7f), new(11f, 7f), new(12.5f, 6.9f), new(17f, 5.3f), new(21f, 3f), new(24.5f, 0.35f) };

        static float HullAt(float along)
        {
            if (along <= Side[0].x) return Side[0].y;
            for (int i = 1; i < Side.Length; i++)
                if (along <= Side[i].x) return Mathf.Lerp(Side[i - 1].y, Side[i].y, (along - Side[i - 1].x) / (Side[i].x - Side[i - 1].x));
            return Side[^1].y;
        }

        const float WayFrom = 37f, WayTo = ShipX - 7f, WayAt = 7.5f, WayHalf = 3.5f, WayLow = -0.12f, BridgeAt = 27.5f, BridgeHalf = 2.9f;
        static readonly Vector2[] BridgeTop = { new(12.5f, -0.1f), new(17f, 1f), new(24.5f, 0.84f), new(32f, 1f), new(36.5f, -0.1f) };

        static void Ground(Transform root)
        {
            var land = FlagKit.Bare(Copy(Folder + "/M_Pirate_Land.mat", "Assets/_Game/ParkGen/Canakkale/M_Park_Canakkale_Land.mat",
                new[] { ("_GrassLush", "4F8038"), ("_GrassDry", "8C9048"), ("_GrassDark", "2F5A2C"), ("_RockColor", "C9B08A"), ("_RockDark", "907A5A") }, ("_Flowers", 0.05f), ("_Strata", 0.45f), ("_DryAmount", 0.3f), ("_Lichen", 0.05f), ("_SlopeRock", 1f)));
            land.SetVector("_RockSet", new Vector4(13f, 0.2565f, 0.2347f, 0f));
            FlagGround.Kind wild = new() { material = land, surface = "Stone", hollow = true },
                dry = new() { material = Dry, surface = "Sand" },
                wet = new() { material = FlagKit.Matt(Folder + "/M_Pirate_WetSand.mat", "CBAE7E", 4, 0.6f, 0.5f, smooth: 0.3f), surface = "Sand" },
                bed = new() { material = FlagKit.Matt(Folder + "/M_Pirate_Bed.mat", "D8C598", 7, 0.9f, 0.5f), surface = "Sand" };
            var ground = new FlagGround(LandAt, Rect.MinMaxRect(-96f, -60f, 96f, 56f), 2f, wild);
            ground.Lay(dry, (x, z) => Off(x, z) - 0.4f);
            ground.Lay(wet, (x, z) => -0.75f - Wet(x, z) + 0.5f * Mathf.PerlinNoise(x / 2.5f, z / 2.5f), dry);
            ground.Lay(bed, (x, z) => 0.9f - Wet(x, z), wet);
            // no sand under the ships, the gangways and the bridges: what is built there is the floor
            ground.Lay(null, (x, z) => Mathf.Max(Mathf.Abs(Mathf.Abs(x) - ShipX) - HullAt(-z), -z - 24.5f, z - 19.5f));
            ground.Lay(null, (x, z) => Mathf.Max(Mathf.Abs(Mathf.Abs(x) - (WayFrom + 3f + WayTo + 1f) * 0.5f) - (WayTo - 2f - WayFrom) * 0.5f, Mathf.Abs(Mathf.Abs(z) - WayAt) - WayHalf + 0.25f));
            ground.Lay(null, (x, z) => Mathf.Max(Mathf.Abs(Mathf.Abs(x) - 24.5f) - 10.7f, Mathf.Abs(Mathf.Abs(z) - BridgeAt) - BridgeHalf + 0.25f));
            Debug.Log($"[FlagPirate] ground {ground.Show(root, "Ground", Lands)} triangles");
            Land(root, "Land", Lands, land, (x, z) =>
            {
                float inside = Mathf.Min(96f - Mathf.Abs(x), z > 0f ? 56f - z : 60f + z);
                return LandAt(x, z) - (inside > 0f ? 0.8f * Smooth(0f, 5f, inside) + 0.03f : 0f);
            }, 56f, 1000f, 240, 60, -4f);
        }

        static void Sea(Transform root)
        {
            // close-meshed in the lagoon, ever wider out to the skyline
            float[] Lines(float inner, int n, float outer, int m) => Enumerable.Range(-n - m, 2 * (n + m) + 1).Select(i =>
            {
                int a = Mathf.Abs(i);
                return Mathf.Sign(i) * (a <= n ? inner * a / n : Mathf.Lerp(inner, outer, Mathf.Pow((a - n) / (float)m, 3.2f)));
            }).ToArray();
            float[] xs = Lines(76f, 38, 1500f, 15), zs = Lines(44f, 22, 1500f, 16);
            var at = new List<Vector3>();
            var tint = new List<Color>();
            var tris = new List<int>();
            foreach (float z in zs)
                foreach (float x in xs)
                {
                    float off = Off(x, z), near = off < 0f ? 1f - Smooth(0f, 1.6f, Wet(x, z)) : (1f - Smooth(0f, 3f, off)) * 0.8f;
                    at.Add(new Vector3(x, WaterAt, z));
                    tint.Add(new Color(near, 0f, off < 0f ? 0.1f : Smooth(0f, 30f, off), 1f));
                }
            for (int j = 0; j < zs.Length - 1; j++)
                for (int i = 0; i < xs.Length - 1; i++)
                {
                    int a = j * xs.Length + i, b = a + 1, c = a + xs.Length, d = c + 1;
                    if (new[] { a, b, c, d }.All(q => LandAt(at[q].x, at[q].z) > 0.25f)) continue;
                    tris.AddRange(new[] { a, c, d, a, d, b });
                }
            var mesh = new Mesh { name = "Sea", vertices = at.ToArray(), uv = at.Select(p => new Vector2(p.x, p.z)).ToArray(), colors = tint.ToArray(), triangles = tris.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var m = PrototypeBuilder.FlagWater("FlagPirate_Water", false);
            foreach (var (name, hex) in new[] { ("_ShallowColor", "3FC2B4"), ("_DeepColor", "0B6E82"), ("_SkyZenith", "8A9CC4"), ("_FoamColor", "FFF6EA") }) m.SetColor(name, Hex(hex));
            foreach (var (name, value) in new[] { ("_DepthFade", 1.5f), ("_Clarity", 0.9f), ("_BedTint", 0.5f), ("_Reflection", 0.45f), ("_FoamWidth", 0.13f), ("_FoamStrength", 1f), ("_VertexFoam", 0.5f), ("_CrestFoam", 0.14f), ("_RippleSize", 7f),
                ("_RippleStrength", 0.3f), ("_RippleSpeed", 0.3f), ("_Refraction", 0.035f), ("_Caustics", 0.7f), ("_Gloss", 320f), ("_Glint", 2f), ("_WaveHeight", 0.3f), ("_WaveLength", 30f), ("_WaveSpeed", 0.8f), ("_WindAngle", 200f) }) m.SetFloat(name, value);
            EditorUtility.SetDirty(m);
            Show(root, "Sea", Keep(mesh, Lands), false, m);
        }

        // ---------- rock ----------

        static void Cliffs(Transform root)
        {
            var rocks = new FlagRock();
            var random = new System.Random(5);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            for (int i = 0; i < 96; i++)
            {
                float t = (i + Next(-0.3f, 0.3f)) * Mathf.PI * 2f / 96f, r = Edge(t);
                Vector2 way = new(Mathf.Cos(t), Mathf.Sin(t)), p = way * r;
                float k = Walled(p.x, p.y), yaw = -t * Mathf.Rad2Deg + 90f;
                if (k > 0.5f)
                {
                    // buttresses against the wall; none over the water that falls down it
                    if (Mathf.Abs(p.x) < 5.5f && p.y < 0f) continue;
                    float w = Next(2.2f, 4.2f), d = Next(1.8f, 2.8f), h = Next(3.5f, 9.5f);
                    p = way * (r + d * 0.72f + 0.35f);
                    rocks.Add(new Vector3(p.x, -0.3f, p.y), new Vector3(w, h, d), yaw + Next(-12f, 12f), i, 0.85f, 0.06f, 13, 8, 1.2f);
                }
                else
                {
                    // the reef: teeth of it over the water, gaps between
                    float s = Next(1.1f, 2.6f);
                    p = way * (r + s * 0.8f + 0.2f);
                    rocks.Add(new Vector3(p.x, Under, p.y), new Vector3(s * 1.25f, Next(0.9f, 2.3f), s), yaw + Next(-25f, 25f), i, 0.3f, 0.08f, 11, 6, 1.4f);
                    if (i % 3 != 0) continue;
                    p = way * (r + Next(6f, 22f));
                    rocks.Add(new Vector3(p.x, -1.2f, p.y), new Vector3(s * 1.4f, Next(1.6f, 4.6f), s * 1.2f), Next(0f, 360f), i + 200, 0.4f, 0.08f, 11, 6, 2f);
                }
            }
            // stacks out at sea
            foreach (var (x, z, w, h) in new[] { (52f, 92f, 7f, 19f), (60f, 101f, 5f, 11f), (-38f, 128f, 6f, 15f), (14f, 168f, 9f, 24f) }) rocks.Add(new Vector3(x, -3f, z), new Vector3(w, h + 3f, w * 0.85f), x * 3f, (int)z, 0.8f, 0.07f, 16, 11, 2f);
            Show(root, "Cliff rocks", Keep(rocks.Loose("CliffRocks"), Assets), true, Limestone);
            FlagKit.Cage(root, Assets, Ring(0f, 120));

            // the stream comes over the wall into the lagoon
            const float at = 0f;
            float lip = -Edge(-Mathf.PI / 2f);
            var line = new List<Vector3>();
            for (float d = 16f; d > 0.4f; d -= 0.8f) line.Add(new Vector3(at, Mathf.Max(LandAt(at, lip - d), Mathf.Max(LandAt(at - 1.8f, lip - d), LandAt(at + 1.8f, lip - d))) + 0.28f, lip - d + 0.35f));
            line.Add(new Vector3(at, WaterAt, lip + 0.5f));
            FlagKit.Fall(root, Lands, "FlagPirate_Falls", "Falls", line.ToArray(), Vector3.right, 4f, 1.35f, Vector3.forward);
        }

        static Vector2 IslandAt(float x)
        {
            x = Mathf.Abs(x);
            float t = Smooth(5f, 12f, x);
            return new Vector2(Mathf.Lerp(10.3f, 8f, t), Mathf.Lerp(13f, 10.4f, t));
        }

        static void Island(Transform root)
        {
            var solid = new GameObject("Island solids").transform;
            solid.SetParent(root, false);
            var stone = Surface("Stone");
            const float half = 12f, way = 4.2f, high = 5.9f;
            var rocks = new FlagRock();
            rocks.Arch(Vector3.zero, half + 0.3f, new Vector2(way, high), IslandAt, 2.1f, 4);
            foreach (int e in new[] { 1, -1 })
            {
                var line = new[] { (-half - 0.3f, way), (half + 0.3f, way), (half + 0.3f, 8f), (9.5f, 9.6f), (0f, 10.5f), (-9.5f, 9.6f), (-half - 0.3f, 8f) }.Select(p => new Vector2(p.Item1, e * p.Item2)).ToArray();
                FlagKit.Prism(solid, Assets, "Island rock", line, -1f, 14f, "Stone");
                // blocks that broke away at its corners
                foreach (int k in new[] { 1, -1 })
                {
                    var foot = new Vector3(k * 9.6f, LandAt(9.6f, e * 9.3f) - 0.3f, e * 9.3f);
                    FlagKit.Prism(solid, Assets, "Fallen block", rocks.Add(foot, new Vector3(2.2f, 4.6f + e * 0.8f, 1.7f), k * e * 20f, 30 + e, 0.6f, 0.07f, 16, 9), foot.y - 0.5f, foot.y + 4.2f, "Stone");
                    rocks.Add(new Vector3(k * 6.4f, LandAt(6.4f, e * 11.4f), e * 11.4f), new Vector3(0.9f, 0.8f, 0.7f), 40f * k, 41 + e, 0.3f, 0.1f, 9, 5);
                }
            }
            Solid(solid, "Island roof", new Vector3(0f, (high + 0.25f + 14f) * 0.5f, 0f), new Vector3(half * 2f + 0.6f, 14f - high - 0.25f, way * 2f), stone);
            Show(root, "Island", Keep(rocks.Loose("Island"), Assets), true, Limestone);

            // the hoard along both sides of the way through
            var s = new Shape();
            float floor = LandAt(0f, 0f);
            Color32 gold = new(244, 190, 52, 255), rich = new(255, 214, 92, 255);
            foreach (int e in new[] { 1, -1 })
            {
                foreach (var (x, r) in new[] { (-2.9f, 1.35f), (0.4f, 1.7f), (3.1f, 1.25f) })
                {
                    s.Turned(new Vector3(x, floor - 0.1f, e * 4.05f), Quaternion.Euler(0f, x * 60f, 0f), 11, 0.55f, (r, 0f, gold), (r * 0.8f, r * 0.3f, rich), (r * 0.45f, r * 0.56f, gold), (0f, r * 0.68f, rich));
                    for (int i = 0; i < 9; i++)
                    {
                        float a = FlagStone.Hash(i, (int)(x * 9f)) * 360f, d = r * (0.35f + 0.75f * FlagStone.Hash(i, 77));
                        var at = new Vector3(x, floor + Mathf.Max(0.03f, 0.62f * r * (1f - d / r)), e * 4.05f) + Quaternion.Euler(0f, a, 0f) * Vector3.forward * d;
                        s.Turned(at, Quaternion.Euler(FlagStone.Hash(i, 5) * 60f, a, 0f), 7, 0.6f, (0.09f, 0f, rich), (0.09f, 0.025f, rich), (0f, 0.026f, gold));
                    }
                }
                foreach (var (x, turn) in new[] { (-1.3f, 18f), (2f, -25f), (-4.2f, 8f) }) Chest(s, new Vector3(x, floor, e * 3.45f), Quaternion.Euler(0f, (e > 0 ? 180f : 0f) + turn, 0f), true);
                Solid(solid, "Hoard", new Vector3(0f, floor + 0.8f, e * 3.65f), new Vector3(9.4f, 3.6f, 1.5f), stone);
            }
            // lamps down the middle of its roof, and one real light
            foreach (float x in new[] { -6f, 0f, 6f }) { s.Bar(new Vector3(x, high + 0.3f, 0f), new Vector3(x, high - 0.35f, 0f), 0.03f, 0.03f, Iron, 4); FlagForest.Lantern(s, new Vector3(x, high - 0.35f, 0f), 1.5f); }
            var lamp = new GameObject("Tunnel lamp").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = new Vector3(0f, high - 1.4f, 0f);
            (lamp.type, lamp.range, lamp.intensity, lamp.color, lamp.shadows) = (LightType.Point, 14f, 1.8f, new Color(1f, 0.74f, 0.42f), LightShadows.None);
            Show(root, "Hoard", Keep(s.Loose("Hoard"), Assets), true, CoatBaker.Coat());
        }
    }
}

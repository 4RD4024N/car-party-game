using System;
using System.Collections.Generic;
using System.Linq;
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
    /// CAPTURE THE FLAG's Map_Flag_Golf: links on the Scottish coast on a clear afternoon. A burn under an old stone bridge between the two greens, a dry stone
    /// dyke round the field, gorse in flower; the sea and its beach on one side (+Z), the clubhouse and a grey old town on the other. The field is the same
    /// seen from either base: half a turn brings it onto itself.
    /// </summary>
    public static partial class FlagGolf
    {
        public const string Scene = "Map_Flag_Golf";
        const string Folder = "Assets/_Game/FlagGen/Golf", Assets = Folder + "/Golf_Meshes.asset", Lands = Folder + "/Golf_Land.asset";
        const float SeaLevel = -1.2f, BridgeHalf = 9.6f, BridgeWide = 3.3f;
        static readonly Vector2 Base = new(-54f, 5f), Pond = new(36f, -70f);

        [MenuItem("Car Party/Maps/Ctf/Build Map_Flag_Golf")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build() => FlagKit.Scene(Scene, Folder, root =>
        {
            Ground(root);
            Dyke(root);
            Bridge(root);
            Cover(root);
            Knocked(root);
            Around(root);
            Town(root);
            var reds = new[] { (-27.59f, -0.61f, 102f), (-27.59f, 10.61f, 78f), (-32.16f, -10.87f, 126f), (-32.16f, 20.87f, 54f), (-40.5f, -18.38f, 150f), (-40.5f, 28.38f, 30f) };
            FlagKit.Marks(root, new Vector3(Base.x, FieldAt(Base.x, Base.y), Base.y), new Vector3(-Base.x, FieldAt(-Base.x, -Base.y), -Base.y),
                reds.Select(s => (new Vector3(s.Item1, FieldAt(s.Item1, s.Item2), s.Item2), s.Item3)), reds.Select(s => (new Vector3(-s.Item1, FieldAt(-s.Item1, -s.Item2), -s.Item2), s.Item3 + 180f)));
            // the sun over the sea, halfway down
            root.gameObject.AddComponent<DriftAtmosphere>().Within(1500f).ClearToSky().Sky(SkyStyle.Day).Configure(new Vector3(36f, 206f, 0f), new Color(1f, 0.94f, 0.82f), 1.32f,
                new Color(0.74f, 0.84f, 0.92f), 0.0006f, new Color(0.22f, 0.47f, 0.82f), new Color(0.47f, 0.6f, 0.8f), new Color(0.66f, 0.68f, 0.64f), new Color(0.42f, 0.43f, 0.32f), 1f);
        });

        // ---------- the lie of the land ----------

        static float Edge(float t)
        {
            float r = Mathf.Pow(Mathf.Pow(Mathf.Abs(Mathf.Cos(t)) / 71f, 4f) + Mathf.Pow(Mathf.Abs(Mathf.Sin(t)) / 39f, 4f), -0.25f);
            return r * (1f + 0.022f * Mathf.Cos(2f * t + 1.1f) + 0.018f * Mathf.Cos(4f * t + 0.5f) + 0.01f * Mathf.Cos(6f * t + 2f));
        }

        /// <summary>Metres outside the field's edge, along the ray from its middle.</summary>
        static float Off(float x, float z) => new Vector2(x, z).magnitude - Edge(Mathf.Atan2(z, x));

        static Vector2[] Ring(float beyond, int n) => Enumerable.Range(0, n).Select(i =>
        {
            float t = i * Mathf.PI * 2f / n;
            return new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * (Edge(t) + beyond);
        }).ToArray();

        // from the mill pond through the field to the beach; inside the field the same from both ends
        static readonly Line Burn = new(Spline(8, new(-37f, 108f), new(-40f, 88f), new(-36f, 69f), new(-29f, 50f), new(-24f, 38f), new(-17f, 26f), new(-7f, 15f), new(-1.5f, 7f), new(0f, 0f),
            new(1.5f, -7f), new(7f, -15f), new(17f, -26f), new(24f, -38f), new(29f, -50f), new(36f, -69f)));
        static readonly Line Path = new(Spline(6, new(-44.2f, 4.4f), new(-34f, 2.6f), new(-22f, 0.6f), new(-12f, 0f), new(0f, 0f), new(12f, 0f), new(22f, -0.6f), new(34f, -2.6f), new(44.2f, -4.4f)));

        struct Bunker { public Vector2 at; public float r, sx, sz, turn; }

        static readonly Bunker[] Bunkers = Twice(AtGreen(130f, 16.6f, 3.1f, 1.55f, 0.85f, 220f), AtGreen(232f, 16.6f, 3.1f, 1.5f, 0.85f, 322f), AtGreen(62f, 15.6f, 2.7f, 1.4f, 0.9f, 152f),
            new Bunker { at = new Vector2(8f, 25f), r = 3.3f, sx = 1.6f, sz = 0.9f, turn = 12f }).ToArray();

        static Bunker AtGreen(float bearing, float far, float r, float sx, float sz, float turn) => new()
        {
            at = -Base + new Vector2(Mathf.Cos(bearing * Mathf.Deg2Rad), Mathf.Sin(bearing * Mathf.Deg2Rad)) * far, r = r, sx = sx, sz = sz, turn = turn,
        };

        static IEnumerable<Bunker> Twice(params Bunker[] some)
        {
            foreach (var b in some)
            {
                yield return b;
                var other = b;
                other.at = -b.at;
                other.turn = b.turn + 180f;
                yield return other;
            }
        }

        /// <summary>A bunker's own measure: 0 in its middle, 1 at its lip.</summary>
        static float In(in Bunker b, float x, float z)
        {
            float c = Mathf.Cos(b.turn * Mathf.Deg2Rad), s = Mathf.Sin(b.turn * Mathf.Deg2Rad), dx = x - b.at.x, dz = z - b.at.y, u = (dx * c + dz * s) / (b.r * b.sx), v = (dz * c - dx * s) / (b.r * b.sz);
            return Mathf.Sqrt(u * u + v * v) * (1f + 0.07f * Mathf.Sin(3f * Mathf.Atan2(v, u) + 0.6f));
        }

        static float SandEdge(float x, float z) => Bunkers.Min(b => (In(b, x, z) - 1f) * b.r * Mathf.Min(b.sx, b.sz));

        static readonly Vector2[] Mounds = { new(8f, -29f), new(28f, -27f), new(-8f, 29f), new(-28f, 27f) };

        /// <summary>The field's ground, before the burn has cut into it.</summary>
        static float Lawn(float x, float z)
        {
            float y = 0f;
            foreach (int k in new[] { -1, 1 }) y = Mathf.Max(y, 1.5f * (1f - Smooth(11.6f, 23.5f, new Vector2(x - Base.x * k, z - Base.y * k).magnitude)));
            foreach (var m in Mounds) y += 0.9f * (1f - Smooth(0f, 7.5f, new Vector2(x - m.x, z - m.y).magnitude));
            foreach (var b in Bunkers)
            {
                float q = In(b, x, z);
                if (q < 1.35f) y += q < 1f ? -0.36f * (1f - Smooth(0.35f, 1f, q)) + 0.06f * Smooth(0.75f, 1f, q) : 0.06f * (1f - Smooth(1f, 1.35f, q));
            }
            return y;
        }

        static float Carved(float ground, float x, float z)
        {
            float d = Burn.Off(x, z), pond = new Vector2(x - Pond.x, z - Pond.y).magnitude;
            float bed = Mathf.Min(-0.62f, Water(z) - 0.34f);
            float cut = 1f - Smooth(1.5f, 4.6f, d);
            float y = Mathf.Lerp(ground, bed, cut);
            return Mathf.Lerp(y, -1.1f, 1f - Smooth(9.5f, 14f, pond));
        }

        /// <summary>The burn's surface: level through the field, down the beach to the sea.</summary>
        static float Water(float z) => Mathf.Lerp(-0.3f, SeaLevel - 0.05f, Smooth(66f, 100f, z));

        static float Coast(float x) => 88f + 7f * Mathf.Sin(x / 70f + 0.6f) + 3f * Mathf.Sin(x / 27f) - 0.0009f * x * x;

        static readonly (float x, float z, float w, float d, float y, float blend)[] Flats = { (-27f, -73f, 58f, 24f, 0.35f, 16f), (-92f, -8f, 24f, 46f, 0.1f, 9f), (92f, 8f, 24f, 46f, 0.1f, 9f) };

        static float SandAt(float x, float z)
        {
            float t = z - Coast(x);
            float y = t < 6f ? Mathf.Lerp(1.15f, 0.1f, Smooth(-20f, 6f, t)) : 0.1f - (t - 6f) * 0.085f;
            y = Mathf.Max(y + 0.1f * (Mathf.PerlinNoise(x / 7f + 9f, z / 4f + 2f) - 0.5f), -7f);
            return Mathf.Min(y, Mathf.Lerp(Water(z) - 0.3f, y, Smooth(2f, 5f, Burn.Off(x, z))));
        }

        // hills far off: where, how wide, how high
        static readonly Vector4[] Hills =
        {
            new(-520f, 760f, 300f, 96f), new(-190f, 900f, 330f, 150f), new(190f, 930f, 300f, 118f), new(560f, 780f, 280f, 82f), new(-560f, -330f, 320f, 96f), new(-260f, -560f, 330f, 128f), new(130f, -620f, 340f, 104f), new(520f, -420f, 320f, 116f),
        };

        static float LandAt(float x, float z)
        {
            float off = Off(x, z), y = Lawn(x, z);
            if (off < 0f) return Carved(y, x, z);
            // dunes: long ridges side on to the sea, higher towards it
            float ridge = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x / 34f + 13f, z / 17f + 7f) - 1f), lump = Mathf.PerlinNoise(x / 9f + 3f, z / 8f + 5f);
            float wild = Smooth(13f, 27f, off) * (ridge * ridge * (z > 0f ? 3.1f : 1.5f) + lump * 0.55f - 0.15f);
            y += wild;
            // the town's side climbs gently away
            y += Mathf.Max(0f, -58f - z) * 0.05f + 26f * Smooth(-230f, -520f, z);
            foreach (var f in Flats)
            {
                float d = new Vector2(Mathf.Max(0f, Mathf.Abs(x - f.x) - f.w * 0.5f), Mathf.Max(0f, Mathf.Abs(z - f.z) - f.d * 0.5f)).magnitude;
                y = Mathf.Lerp(f.y, y, Smooth(0f, f.blend, d));
            }
            // a low cliff with a castle on it where the bay ends
            float crag = new Vector2((x - Castle.x) / 46f, (z - Castle.z) / 34f).magnitude + 0.1f * Mathf.PerlinNoise(x / 11f, z / 11f);
            y = Mathf.Max(y, Mathf.Lerp(8.5f, -6f, Smooth(0.72f, 1.02f, crag)));
            // down behind the dune's foot, under the sand
            float t = z - Coast(x);
            if (t > -26f && crag > 0.8f) y = Mathf.Lerp(y, -8f, Smooth(-24f + 5f * lump, -5f, t));
            float rough = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x / 130f + 31f, z / 130f + 3f) - 1f);
            foreach (var h in Hills)
            {
                float r = new Vector2(x - h.x, z - h.y).magnitude / h.z;
                if (r < 1f) y = Mathf.Max(y, -8f + (h.w + 8f) * Mathf.Pow(1f - r * r, 1.4f) * (0.72f + 0.38f * rough));
            }
            return Carved(y, x, z);
        }

        static float FieldAt(float x, float z) => LandAt(x, z);

        const float FarX = 90f, NearZ = -87f, FarZ = 66f;

        static void Ground(Transform root)
        {
            var land = Copy(Folder + "/M_Golf_Land.mat", "Assets/_Game/ParkGen/Canakkale/M_Park_Canakkale_Land.mat",
                new[] { ("_GrassLush", "587A36"), ("_GrassDry", "95904E"), ("_GrassDark", "3C5A2C"), ("_RockColor", "8E877C"), ("_RockDark", "5C5751") }, ("_Flowers", 0.15f), ("_Strata", 0.25f), ("_DryAmount", 0.42f), ("_Lichen", 0.4f), ("_SlopeRock", 1f));
            Material Turf(string name, string hex, float drift = 0.6f) => FlagKit.Matt($"{Folder}/M_Golf_{name}.mat", hex, 2, 0.85f, drift);
            // mown both ways, as fairways are
            var stripes = Or(Folder + "/T_Golf_Fairway.png", p => PitchKit.Picture(p, 512, 512, true, (u, v) =>
            {
                float at = Mathf.Repeat(u + 2f * v, 1f), soft = 0.02f;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(at / soft)) - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((at - 0.5f) / soft));
                return Color.Lerp(new Color(0.8f, 0.86f, 0.74f), Color.white, k);
            }));
            var paving = Or(Folder + "/T_Golf_Setts.png", p => FlagStone.Rubble(p, 1024, 6, 9, Hex("A79D8C"), Hex("C2B8A4"), Hex("6D6756"), 0.13f, 0.5f));
            FlagGround.Kind wild = new() { material = land, surface = "Grass", hollow = true },
                rough = new() { material = Turf("Rough", "4C6B30", 0.9f), surface = "Grass" },
                fairway = new() { material = FlagKit.Matt(Folder + "/M_Golf_Fairway.mat", "648C3C", 2, 0.85f, 0.35f, stripes, 22.36f), surface = "Grass" },
                collar = new() { material = Turf("Collar", "56803A", 0.4f), surface = "Grass" },
                green = new() { material = Turf("Green", "7DAA4C", 0.15f), surface = "Grass" },
                red = new() { material = Turf("TeamRed", ColorUtility.ToHtmlStringRGB(FlagKit.TeamRed), 0f), surface = "Grass" },
                blue = new() { material = Turf("TeamBlue", ColorUtility.ToHtmlStringRGB(FlagKit.TeamBlue), 0f), surface = "Grass" },
                sand = new() { material = FlagKit.Matt(Folder + "/M_Golf_Sand.mat", "E4CF9E", 4, 0.75f, 0.4f), surface = "Sand" },
                gravel = new() { material = FlagKit.Matt(Folder + "/M_Golf_Bed.mat", "9C8E74", 5, 0.9f, 0.6f), surface = "Gravel" },
                path = new() { material = FlagKit.Matt(Folder + "/M_Golf_Path.mat", "F0EADC", 8, 0.45f, 0.4f, paving, 3f), surface = "Stone" };
            var ground = new FlagGround(LandAt, Rect.MinMaxRect(-FarX, NearZ, FarX, FarZ), 1.5f, wild);
            // a little past the dyke's face, so no gap shows at its foot
            ground.Lay(rough, (x, z) => Off(x, z) - 0.5f);
            ground.Lay(fairway, (x, z) =>
            {
                float t = Mathf.Atan2(z, x);
                return Mathf.Max(Off(x, z) + 6f + 1.6f * Mathf.Cos(4f * t + 0.7f) + 1.1f * Mathf.Cos(6f * t + 2.1f), 5.4f - Burn.Off(x, z));
            });
            ground.Lay(gravel, (x, z) => Mathf.Min(Burn.Off(x, z) - 3.2f, new Vector2(x - Pond.x, z - Pond.y).magnitude - 11.8f), rough, fairway);
            float FromBase(float x, float z, int k) => new Vector2(x - Base.x * k, z - Base.y * k).magnitude;
            ground.Lay(collar, (x, z) => Mathf.Min(FromBase(x, z, 1), FromBase(x, z, -1)) - 11.6f);
            ground.Lay(red, (x, z) => FromBase(x, z, 1) - 10.9f);
            ground.Lay(blue, (x, z) => FromBase(x, z, -1) - 10.9f);
            ground.Lay(collar, (x, z) => Mathf.Min(FromBase(x, z, 1), FromBase(x, z, -1)) - 10.1f);
            ground.Lay(green, (x, z) => Mathf.Min(FromBase(x, z, 1), FromBase(x, z, -1)) - 9f);
            ground.Lay(path, (x, z) => Mathf.Max(Path.Off(x, z) - 1.9f, BridgeHalf - 0.3f - Mathf.Abs(x)), rough, fairway);
            ground.Lay(sand, SandEdge);
            // the bridge's feet stand here
            ground.Lay(null, (x, z) => Mathf.Max(Mathf.Max(Mathf.Abs(x) - BridgeHalf + 0.4f, Mathf.Abs(z) - BridgeWide + 0.4f), 3.9f - Mathf.Abs(x)));
            Debug.Log($"[FlagGolf] ground {ground.Show(root, "Ground", Lands)} triangles");

            // the country round it, under the field's own ground where they overlap
            float Lower(float x, float z)
            {
                float inside = Mathf.Min(FarX - Mathf.Abs(x), Mathf.Min(z - NearZ, FarZ - z));
                return LandAt(x, z) - (inside > 0f ? 0.7f * Smooth(0f, 5f, inside) + 0.03f : 0f);
            }
            Land(root, "Land", Lands, land, Lower, 62f, 1150f, 264, 60, -7f);
            var beach = FlagKit.Matt(Folder + "/M_Golf_Beach.mat", "DCC697", 4, 0.8f, 0.6f);
            Field(root, "Beach", Lands, beach, Rect.MinMaxRect(-330f, 54f, 330f, 150f), 4f, SandAt, 8f, -6f);

            var burn = Copy(Folder + "/M_Golf_Burn.mat", "Assets/_Game/ParkGen/Canakkale/M_Park_Canakkale_Water.mat", new[] { ("_ShallowColor", "3E8E92"), ("_DeepColor", "1E5A70"), ("_SkyZenith", "6FA4DC"), ("_FoamColor", "EEF4F2") },
                ("_DepthFade", 0.4f), ("_Clarity", 0.45f), ("_FoamWidth", 0.05f), ("_FoamStrength", 0.35f), ("_Reflection", 0.45f), ("_RippleSize", 3.2f), ("_RippleSpeed", 0.7f), ("_RippleStrength", 0.3f));
            var stream = new FlagGround((x, z) => Water(z), Rect.MinMaxRect(-50f, -86f, 52f, 106f), 3f, new FlagGround.Kind { material = burn, hollow = true });
            stream.Lay(null, (x, z) => -Mathf.Min(Burn.Off(x, z) - 4.2f, new Vector2(x - Pond.x, z - Pond.y).magnitude - 13.6f));
            stream.Show(root, "Burn", Lands, false);
            var sea = Copy(Folder + "/M_Golf_Sea.mat", "Assets/_Game/ParkGen/Canakkale/M_Park_Canakkale_Water.mat", new[] { ("_ShallowColor", "5FB4B0"), ("_DeepColor", "1D5C86"), ("_SkyZenith", "5E98D8"), ("_FoamColor", "F4F8F6") },
                ("_DepthFade", 2.6f), ("_Clarity", 1.8f), ("_FoamWidth", 0.6f), ("_FoamStrength", 1.1f), ("_Reflection", 0.45f));
            ParkThings.Sea(root, Lands, sea, SeaLevel, Rect.MinMaxRect(-1500f, 70f, 1500f, 1500f));
        }

        // ---------- stone ----------

        static Material Masonry => FlagKit.Matt(Folder + "/M_Golf_Dyke.mat", "FFFFFF", 0, 0f, 0f, Or(Folder + "/T_Golf_Dyke.png", p => FlagStone.Rubble(p, 1024, 7, 12, Hex("9A9384"), Hex("C4BBA6"), Hex("55513F"), 0.2f)), 1f, 0.1f);
        static Material Ashlar => FlagKit.Matt(Folder + "/M_Golf_Ashlar.mat", "FFFFFF", 0, 0f, 0f, Or(Folder + "/T_Golf_Ashlar.png", p => FlagStone.Rubble(p, 1024, 5, 9, Hex("A3967E"), Hex("C4B699"), Hex("655C4B"), 0.1f, 0.35f)), 1f, 0.1f);
        static readonly Color32 Cope = new(150, 146, 134, 255), CopeDark = new(122, 119, 110, 255), Moss = new(112, 122, 76, 255);

        static void Dyke(Transform root)
        {
            const int n = 240;
            var line = Ring(0.42f, n);
            var wall = new FlagStone(2.4f);
            wall.Wall(line, true, 0.66f, p => LandAt(p.x, p.y), -0.7f, 1.16f);
            Show(root, "Dyke", Keep(wall.Loose("Dyke"), Assets), true, Masonry);
            // copes on edge, each a little out of line
            var s = new Shape();
            float length = Enumerable.Range(0, n).Sum(i => Vector2.Distance(line[i], line[(i + 1) % n])), at = 0f, step = 0.44f, next = 0f;
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = line[i], b = line[(i + 1) % n];
                float d = Vector2.Distance(a, b);
                for (; next < at + d; next += step, k++)
                {
                    var p = Vector2.Lerp(a, b, (next - at) / d);
                    float h = FlagStone.Hash(k, 3), yaw = Mathf.Atan2(b.x - a.x, b.y - a.y) * Mathf.Rad2Deg;
                    var c = h < 0.16f ? Moss : Color32.Lerp(Cope, CopeDark, FlagStone.Hash(k, 9));
                    s.Box(new Vector3(p.x, LandAt(p.x, p.y) + 1.27f + 0.05f * h, p.y), new Vector3(0.72f, 0.3f + 0.08f * h, 0.36f), c, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(9f + 8f * h, 0f, 0f), 0.08f, 0f, 0.12f);
                }
                at += d;
            }
            // where the burn goes under it: an arch of dark behind a lintel
            foreach (int e in new[] { -1, 1 })
            {
                float best = 9f;
                Vector2 gate = default;
                int g = 0;
                for (int i = 0; i < n; i++)
                    if (Mathf.Sign(line[i].y) == e && Burn.Off(line[i].x, line[i].y) is var o && o < best) (best, gate, g) = (o, line[i], i);
                var along = (line[(g + 1) % n] - line[g]).normalized;
                var turn = Quaternion.LookRotation(new Vector3(along.y, 0f, -along.x));
                var mid = new Vector3(gate.x, 0f, gate.y);
                foreach (float x in new[] { -1.25f, 1.25f }) s.Box(mid + turn * new Vector3(x, -0.18f, 0f), new Vector3(1.9f, 0.62f, 0.78f), new Color32(24, 28, 28, 255), turn, 0.05f);
                foreach (float x in new[] { -2.35f, 0f, 2.35f }) s.Box(mid + turn * new Vector3(x, -0.1f, 0f), new Vector3(0.5f, 1f, 0.9f), Cope, turn, 0.08f);
                s.Box(mid + turn * new Vector3(0f, 0.3f, 0f), new Vector3(5.4f, 0.36f, 0.92f), Cope, turn, 0.08f);
            }
            Show(root, "Copes", Keep(s.Loose("Copes"), Assets), true, CoatBaker.Coat());
            FlagKit.Cage(root, Assets, Ring(0f, 120));
        }

        static float Deck(float x) => Mathf.Abs(x) < BridgeHalf ? 1.5f * Mathf.Pow(Mathf.Cos(Mathf.PI * x / (2f * BridgeHalf)), 2f) + 0.012f : 0.012f;

        static void Bridge(Transform root)
        {
            const float inner = BridgeWide - 0.5f, parapet = 0.6f, arch = 3.1f, foot = -0.85f, spring = -0.15f;
            float Crown(float x) => spring + 1.24f * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / (arch * arch)));
            FlagStone look = new(2.6f), top = new(1f), solid = new(1f);
            const int n = 24;
            float X(int i) => Mathf.Lerp(-BridgeHalf, BridgeHalf, i / (float)n);
            for (int i = 0; i < n; i++)
            {
                float a = X(i), b = X(i + 1), ya = Deck(a), yb = Deck(b);
                foreach (var m in new[] { top, solid }) m.Face(Vector3.up, new(a, ya, -inner), new(a, ya, inner), new(b, yb, inner), new(b, yb, -inner));
                foreach (int k in new[] { -1, 1 })
                {
                    float o = k * BridgeWide, q = k * inner;
                    foreach (var m in new[] { look, solid })
                    {
                        m.Face(Vector3.forward * -k, new(a, ya - 0.05f, q), new(a, ya + parapet, q), new(b, yb + parapet, q), new(b, yb - 0.05f, q));
                        m.Face(Vector3.up, new(a, ya + parapet, q), new(a, ya + parapet, o), new(b, yb + parapet, o), new(b, yb + parapet, q));
                    }
                    solid.Face(Vector3.forward * k, new(a, foot, o), new(a, ya + parapet, o), new(b, yb + parapet, o), new(b, foot, o));
                    // the outer face goes round the arch
                    float la = Mathf.Abs(a) < arch - 0.01f ? Crown(a) : foot, lb = Mathf.Abs(b) < arch - 0.01f ? Crown(b) : foot;
                    if (la != foot || lb != foot) continue;
                    look.Face(Vector3.forward * k, new(a, foot, o), new(a, ya + parapet, o), new(b, yb + parapet, o), new(b, foot, o));
                }
            }
            const int ribs = 16;
            float A(int i) => -arch * Mathf.Cos(Mathf.PI * i / ribs);
            foreach (int k in new[] { -1, 1 })
            {
                float o = k * BridgeWide;
                // between the last whole panel and the arch's foot
                float edge = Enumerable.Range(0, n + 1).Select(X).Where(x => x >= arch - 0.01f).Min();
                foreach (int e in new[] { -1, 1 }) look.Face(Vector3.forward * k, new(e * arch, foot, o), new(e * arch, Deck(arch) + parapet, o), new(e * edge, Deck(edge) + parapet, o), new(e * edge, foot, o));
                for (int i = 0; i < ribs; i++)
                    look.Face(Vector3.forward * k, new(A(i), Crown(A(i)), o), new(A(i), Deck(A(i)) + parapet, o), new(A(i + 1), Deck(A(i + 1)) + parapet, o), new(A(i + 1), Crown(A(i + 1)), o));
            }
            for (int i = 0; i < ribs; i++)
            {
                float a = A(i), b = A(i + 1);
                look.Face(new Vector3(-(a + b), -1f, 0f), new(a, Crown(a), -BridgeWide), new(a, Crown(a), BridgeWide), new(b, Crown(b), BridgeWide), new(b, Crown(b), -BridgeWide));
            }
            foreach (int e in new[] { -1, 1 }) look.Face(Vector3.right * -e, new(e * arch, foot, -BridgeWide), new(e * arch, spring, -BridgeWide), new(e * arch, spring, BridgeWide), new(e * arch, foot, BridgeWide));
            var s = new Shape();
            // the arch's own stones, standing a little proud
            foreach (int k in new[] { -1, 1 })
                for (int i = 0; i < 17; i++)
                {
                    float t = Mathf.PI * (i + 0.5f) / 17f;
                    var p = new Vector3(-Mathf.Cos(t) * (arch + 0.2f), spring + Mathf.Sin(t) * 1.44f, k * (BridgeWide + 0.02f));
                    var outward = new Vector3(-Mathf.Cos(t) / arch, Mathf.Sin(t) / 1.24f, 0f).normalized;
                    s.Box(p, new Vector3(0.5f, 0.42f, 0.16f), Color32.Lerp(new Color32(176, 164, 140, 255), new Color32(150, 140, 120, 255), FlagStone.Hash(i, k + 5)), Quaternion.LookRotation(Vector3.forward, outward), 0.08f);
                }
            // copes along both parapets, a pier at each corner
            foreach (int k in new[] { -1, 1 })
            {
                for (int i = 0; i < 30; i++)
                {
                    float a = Mathf.Lerp(-BridgeHalf, BridgeHalf, (i + 0.5f) / 30f), slope = (Deck(a + 0.1f) - Deck(a - 0.1f)) / 0.2f;
                    s.Box(new Vector3(a, Deck(a) + parapet + 0.04f, k * (BridgeWide - 0.25f)), new Vector3(0.63f, 0.16f, 0.62f), Color32.Lerp(Cope, new Color32(172, 162, 140, 255), FlagStone.Hash(i, k + 2)), Quaternion.Euler(0f, 0f, Mathf.Atan(slope) * Mathf.Rad2Deg), 0.08f);
                }
                foreach (int e in new[] { -1, 1 })
                {
                    var p = new Vector3(e * (BridgeHalf + 0.1f), 0f, k * (BridgeWide - 0.05f));
                    foreach (var m in new[] { look, solid }) m.Box(p + Vector3.up * 0.7f, new Vector3(0.9f, 2.2f, 0.9f));
                    s.Box(p + Vector3.up * 1.87f, new Vector3(1.1f, 0.16f, 1.1f), Cope, null, 0.08f);
                    s.Box(p + Vector3.up * 2.08f, new Vector3(0.9f, 0.28f, 0.9f), Cope, null, 0.08f, 0f, 0.7f);
                }
            }
            var go = Show(root, "Bridge", Keep(look.Loose("Bridge"), Assets), true, Ashlar);
            Show(go.transform, "Deck", Keep(top.Loose("BridgeDeck"), Assets), false, AssetDatabase.LoadAssetAtPath<Material>(Folder + "/M_Golf_Path.mat"));
            Show(go.transform, "Trim", Keep(s.Loose("BridgeTrim"), Assets), true, CoatBaker.Coat());
            var hard = new GameObject("Bridge solid");
            hard.transform.SetParent(root, false);
            hard.AddComponent<MeshCollider>().sharedMesh = Keep(solid.Loose("BridgeSolid"), Assets);
            FlagKit.Tag(hard, "Stone");
        }
    }
}

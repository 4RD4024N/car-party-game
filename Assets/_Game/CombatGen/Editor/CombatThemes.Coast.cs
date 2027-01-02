using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;

namespace CarParty.CombatGen.EditorTools
{
    // Turkuaz Sahil: the lap's longest side runs along a clear shallow sea; pale sand, palms, white limestone, an asphalt road with sand blown on it
    public static partial class CombatThemes
    {
        const string GulfModels = "Assets/_Game/TrackGen/Biomes/GulfNight/Models/";

        [MenuItem("Car Party/Combat Generator/Theme Maps/Coast (Turkuaz Sahil)")]
        public static void Coast()
        {
            const string key = "Coast";
            string kit = Folder(key);
            const string lighthouse = Arenas + "HillLighthouse.fbx", lighthouseScene = "Assets/_Game/Scenes/Maps/Map_Hill_04.unity";
            var tower = ThemeKit.Extract(lighthouse, lighthouseScene, new[] { "SOLID_HillLighthouseTower", "DECO_HillLighthouseGlass" }, kit, "Lighthouse", keepOne: false);
            var stones = new[] { Limestone("Rock0", kit), Limestone("Rock1", kit), Limestone("Rock2", kit) };

            var biome = CoastLand(stones);
            var skin = Skin(key,
                (CombatRoles.Cover, false, stones),
                (CombatRoles.ChokeGate, false, new[] { stones[0], stones[1] }),
                (CombatRoles.Landmark, true, new[] { Model(GulfModels + "GV_Villa.fbx"), tower }));
            var road = Tinted(CombatGenMenu.DirtRoad(), key, "SandRoad", new Color(1.12f, 1.02f, 0.84f));
            var style = Style(key, RoadSurfaceMode.Mixed, CombatGenMenu.WornAsphalt("Medium"), road,
                Tinted(CombatGenMenu.Shoulder(), key, "SandShoulder", new Color(1.14f, 1.04f, 0.88f)), 0.7f, 1.5f, 0.08f, 2.6f, "Sand");
            var recipe = Recipe(key, new[]
            {
                ("combat-zone", 120f, 160f, true), ("crest-jump", 0f, 0f, true), ("bridge", 90f, 105f, true), ("combat-zone", 110f, 150f, true),
                ("ramp", 0f, 0f, false), ("chokepoint", 40f, 70f, true), ("canyon", 160f, 220f, false), ("combat-zone", 100f, 140f, true),
                ("crest-jump", 0f, 0f, false), ("downhill", 200f, 280f, false),
            });
            Map(key, "Turkuaz Sahil", biome, skin, style, recipe, BridgeLook.Lake,
                Water(key, new Color(0.34f, 0.84f, 0.78f), new Color(0.03f, 0.42f, 0.52f)), 5,
                terrain: (11f, 460f, 34f, 3f), hills: (5f, 2.5f),
                light: (new Vector3(48f, -38f, 0f), new Color(1f, 0.95f, 0.85f), 1.5f, new Color(0.76f, 0.88f, 0.93f), 0.0009f,
                    new Color(0.36f, 0.66f, 0.92f), new Color(0.56f, 0.72f, 0.9f), new Color(0.86f, 0.84f, 0.74f), new Color(0.5f, 0.45f, 0.36f), 1f),
                place: Shore);
            // the road and the land in the drawn look: the style above still has the plain materials
            CombatLook.Apply(key);
        }

        /// <summary>The race tracks' rock, its stone pale as the sand.</summary>
        static GameObject Limestone(string rock, string kit) =>
            Recoloured(Asset($"Assets/_Game/TrackGen/Biomes/Rocks/{rock}_Base.prefab"), kit, "Lime" + rock, new Color(1.5f, 1.38f, 1.16f));

        static TrackBiome CoastLand(GameObject[] stones)
        {
            var biome = Biome("Coast", new[]
                {
                    Layer("Art/Drift/CanyonGenerated/Sand"), Layer("Art/Drift/CanyonGenerated/Dirt"), Layer("Art/Drift/CanyonGenerated/RedRock"),
                },
                new Color(0.66f, 0.72f, 0.38f), new Color(0.84f, 0.78f, 0.5f), 3, 0.55f,
                Rule(FloraKit.Plant("ShorePalmTall"), 10f, 14f, 13f, 0.5f, 7f, 24f, patch: 0.5f),
                Rule(FloraKit.Plant("ShorePalm"), 7.5f, 11f, 10f, 0.55f, 6f, 24f, patch: 0.45f),
                Rule(FloraKit.Plant("ShorePalmShort"), 5f, 8f, 9f, 0.5f, 6f, 24f, patch: 0.5f),
                Rule(FloraKit.Plant("ShoreShrub"), 0.9f, 1.8f, 6f, 0.42f, 4f, 28f, patch: 0.5f),
                Rule(FloraKit.Plant("StrawTuft"), 0.5f, 1.1f, 6f, 0.35f, 4f, 28f, patch: 0.45f),
                Rule(stones[1], 1f, 2.4f, 18f, 0.35f, 7f, 40f, bury: 0.35f, slopeAffinity: 0.4f, patch: 0.4f, maxRock: 1f),
                Rule(stones[2], 0.5f, 1.2f, 9f, 0.35f, 5f, 40f, bury: 0.35f, patch: 0.45f, maxRock: 1f));
            biome.grassTexture = GreyGrass();
            EditorUtility.SetDirty(biome);
            return biome;
        }

        /// <summary>The loop and the way to the sea: of the seeds that place every piece, the one with the most road along one side.</summary>
        static void Shore(CombatTrackDefinition definition)
        {
            const float Beside = 110f; // road this near the loop's outermost line runs by the sea (m)
            const float Inside = 60f;  // the land starts to fall this far inside that line (m)
            var t = definition.terrain;
            (float most, int seed, float heading) best = (-1f, 1, 0f);
            for (int seed = 80; seed < 104; seed++)
            {
                definition.seed = seed;
                var plan = CombatPlan.Make(definition);
                if (!plan.Ready || plan.issues.Exists(i => i.message.StartsWith("Recipe:"))) continue;
                for (int heading = 0; heading < 360; heading += 10)
                {
                    var (_, share) = Side(plan, heading, Beside);
                    if (share > best.most) best = (share, seed, heading);
                }
            }
            definition.seed = best.seed;
            t.coastHeading = best.heading;
            t.coastDrop = 46f;
            t.coastWidth = 0.12f;
            t.blend = 88f;
            var chosen = CombatPlan.Make(definition);
            var land = new TrackTerrainBuilder(chosen.line, chosen.sections, CombatTrackGenerator.LandSettings(chosen));
            var (line, _) = Side(chosen, best.heading, Beside);
            float a = best.heading * Mathf.Deg2Rad;
            var toward = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            float half = 0.5f * Mathf.Max(land.Size.x, land.Size.y);
            t.coastStart = (line - Inside - Vector2.Dot(land.Origin + land.Size * 0.5f, toward)) / half;
            definition.sea = Sea();
            definition.seaBelowRoad = 3.5f;
            definition.seaBoat = Asset(GulfModels + "GV_Yacht.fbx");
            definition.seaBoats = 5;
            definition.railingsGone = 450f;
            Debug.Log($"[CombatGen] Coast: seed {best.seed}, sea to {best.heading:0} degrees, {best.most * 100f:0} % of the lap beside it.");
        }

        // how far out the lap goes that way, and the share of it that runs near that line
        static (float line, float share) Side(CombatPlan plan, float heading, float beside)
        {
            float a = heading * Mathf.Deg2Rad, line = float.MinValue;
            var toward = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            foreach (var s in plan.samples) line = Mathf.Max(line, Vector2.Dot(new Vector2(s.position.x, s.position.z), toward));
            int near = 0;
            foreach (var s in plan.samples)
                if (line - Vector2.Dot(new Vector2(s.position.x, s.position.z), toward) < beside) near++;
            return (line, near / (float)plan.samples.Length);
        }

        static Material Sea()
        {
            const string path = Themes + "/Coast/Materials/M_Coast_Sea.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(CombatGenMenu.LakeWater()) { name = "M_Coast_Sea" };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_ShallowColor", new Color(0.36f, 0.9f, 0.82f));
            material.SetColor("_DeepColor", new Color(0.02f, 0.5f, 0.6f));
            material.SetColor("_BaseColor", new Color(0.1f, 0.62f, 0.68f));
            material.SetFloat("_DepthFade", 6f);
            material.SetFloat("_Reflection", 0.22f);
            material.SetFloat("_Clarity", 2.6f);
            material.SetFloat("_FoamWidth", 1.1f);
            material.SetFloat("_FoamStrength", 0.9f);
            material.SetFloat("_WaveHeight", 0.1f);
            material.SetFloat("_WaveLength", 30f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}

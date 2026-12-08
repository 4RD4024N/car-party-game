using System.IO;
using CarParty.CombatGen.Game;
using CarParty.TrackGen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.CombatGen.EditorTools
{
    /// <summary>Makes the test map: a definition on the Meadow biome and a scene with the generator, built as it opens.</summary>
    public static class CombatGenMenu
    {
        const string Root = "Assets/_Game/CombatGen";
        const string DefinitionPath = Root + "/Definitions/Combat_Test.asset";
        const string ScenePath = Root + "/Scenes/CombatGen_Test.unity";
        const string DirtRoadPath = Root + "/Materials/M_CombatGen_DirtRoad.mat";
        const string SeamPath = Root + "/Materials/M_CombatGen_DirtSeam.mat";
        const string TrackGenMaterials = "Assets/_Game/TrackGen/Materials";
        const string MeadowPath = "Assets/_Game/TrackGen/Biomes/Biome_Meadow.asset";

        const string RecipePath = Root + "/Definitions/Recipe_Default.asset";
        const string SkinPath = Root + "/Definitions/CombatSkin_Neutral.asset";
        const string RocksFolder = "Assets/_Game/TrackGen/Biomes/Rocks";

        const string MapsFolder = "Assets/_Game/Scenes/Maps";
        const string PlaygroundPath = "Assets/_Game/Scenes/Playground.unity";
        const string PadMaterialPath = Root + "/Materials/M_CombatGen_BoostPad.mat";
        const string BannerMaterialPath = "Assets/_Game/Materials/GateBanner.mat";
        /// <summary>Away from the Playground's ground and the other maps (race tracks at -5000/-5000, Dino at 4200/4200).</summary>
        static readonly Vector3 MapPosition = new(-4500f, 100f, 4500f);

        /// <summary>A generated combat map the combat race plays: its definition, scene (only the generator; the map is built as
        /// it loads, on every machine alike), in the build and in the mode's map list.</summary>
        [MenuItem("Car Party/Combat Generator/Combat Map: Meadow")]
        public static void MeadowMap() => CreateMap("Meadow", "Çayır Geçidi", 1);

        const string PineHillsPath = "Assets/_Game/TrackGen/Biomes/Biome_PineHills.asset";

        /// <summary>High pine hills like the race's Zirve Yolu: tall land, steeper climbs, a bridge over a valley, a paved road.</summary>
        [MenuItem("Car Party/Combat Generator/Combat Map: Summit")]
        public static void SummitMap() => CreateMap("Summit", "Zirve Geçidi", SummitSeed, d =>
        {
            d.biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(PineHillsPath);
            d.recipe = MountainRecipe();
            d.roadStyle = RoadStyle("Paved");
            d.bridgeLook = BridgeLook.Valley;
            d.terrain.amplitude = 40f;
            d.terrain.scale = 380f;
            d.terrain.rockSlope = 30f;
            d.terrain.heightOffset = 8f;
            d.skeleton.hillHeight = 24f;
            d.skeleton.bumpHeight = 4f;
            d.skeleton.maxGrade = 0.1f;
        });

        public const int SummitSeed = 3;

        public static void CreateMap(string key, string shownName, int seed) => CreateMap(key, shownName, seed, null);

        public static void CreateMap(string key, string shownName, int seed, System.Action<CombatTrackDefinition> setup)
        {
            string scene = $"Map_Combat_Gen_{key}";
            string scenePath = $"{MapsFolder}/{scene}.unity";
            string defPath = $"{Root}/Definitions/Combat_{key}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<CombatTrackDefinition>(defPath);
            if (!definition)
            {
                definition = Object.Instantiate(Definition());
                definition.seed = seed;
                definition.pieces.Clear();
                setup?.Invoke(definition);
                AssetDatabase.CreateAsset(definition, defPath);
            }
            FillContent(definition);

            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath))
            {
                var made = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                var go = new GameObject($"Combat Track Generator ({shownName})");
                SceneManager.MoveGameObjectToScene(go, made);
                go.transform.position = MapPosition;
                AddGenerator(go, definition, shownName);
                EditorSceneManager.SaveScene(made, scenePath);
                EditorSceneManager.CloseScene(made, true);
            }
            Register(scene, scenePath);
            Debug.Log($"[CombatGen] {scenePath}: seed {definition.seed}, in the build and the combat race's maps.");
        }

        static void AddGenerator(GameObject go, CombatTrackDefinition definition, string shownName)
        {
            var generator = go.AddComponent<CombatTrackGenerator>();
            generator.Definition = definition;
            generator.BuildOnLoad = true;
            generator.SetMaterials(Load("M_TrackGen_Asphalt"), DirtRoad(), Load("M_TrackGen_Gravel"), Load("M_TrackGen_Concrete"),
                Load("M_TrackGen_Terrain"), SeamMaterial());
            generator.MarkMaterial = PadMaterial();
            generator.WaterMaterial = LakeWater();
            generator.RailingMaterial = Load("M_TrackGen_Armco");
            go.AddComponent<CombatDriveSurfaces>();
            go.AddComponent<CarParty.CombatGen.Game.CombatAtmosphereSetup>();
            go.AddComponent<CombatRaceSetup>().SetLook(shownName, Load("M_TrackGen_Concrete"),
                AssetDatabase.LoadAssetAtPath<Material>(BannerMaterialPath), PadMaterial());
        }

        static void Register(string scene, string scenePath)
        {
            var builds = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            var entry = builds.Find(b => b.path == scenePath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(scenePath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();

            if (File.ReadAllText(PlaygroundPath).Contains("- " + scene)) return;
            var playground = SceneManager.GetSceneByPath(PlaygroundPath);
            bool opened = !playground.isLoaded;
            if (opened) playground = EditorSceneManager.OpenScene(PlaygroundPath, OpenSceneMode.Additive);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<CarParty.Modes.CombatRaceMode>(true))
                {
                    var so = new SerializedObject(mode);
                    so.FindProperty("mapScene").stringValue = string.Empty;
                    var list = so.FindProperty("mapScenes");
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = scene;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            if (opened) EditorSceneManager.CloseScene(playground, true);
        }

        /// <summary>Daylight lake water on the project's CarParty/Map Water shader: clear green-blue shallows, deep teal, soft shore foam.</summary>
        public static Material LakeWater()
        {
            string path = Root + "/Materials/M_CombatGen_LakeWater.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            var shader = Shader.Find("CarParty/Map Water");
            material = shader ? new Material(shader) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = "M_CombatGen_LakeWater";
            var ripple = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Art/Arenas/FootballTex/Water_N.jpg");
            var foam = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Art/Arenas/FootballTex/Water_Foam.jpg");
            void Set(string name, float value) { if (material.HasProperty(name)) material.SetFloat(name, value); }
            void Colour(string name, Color value) { if (material.HasProperty(name)) material.SetColor(name, value); }
            if (ripple && material.HasProperty("_RippleNormal")) material.SetTexture("_RippleNormal", ripple);
            if (foam && material.HasProperty("_FoamNoise")) material.SetTexture("_FoamNoise", foam);
            Colour("_ShallowColor", new Color(0.32f, 0.62f, 0.55f, 1f));
            Colour("_DeepColor", new Color(0.05f, 0.24f, 0.3f, 1f));
            Colour("_SkyZenith", new Color(0.45f, 0.62f, 0.85f, 1f));
            Colour("_FoamColor", new Color(0.95f, 0.97f, 0.96f, 1f));
            Colour("_BaseColor", new Color(0.12f, 0.38f, 0.42f, 1f));
            Set("_DepthFade", 2.6f);
            Set("_Clarity", 1.2f);
            Set("_BedTint", 0.5f);
            Set("_Reflection", 0.45f);
            Set("_FoamWidth", 0.5f);
            Set("_FoamStrength", 0.7f);
            Set("_VertexFoam", 0f);
            Set("_CrestFoam", 0.02f);
            Set("_RippleSize", 6f);
            Set("_RippleStrength", 0.25f);
            Set("_RippleSpeed", 0.2f);
            Set("_Refraction", 0.03f);
            Set("_Caustics", 0.4f);
            Set("_Gloss", 300f);
            Set("_Glint", 1.6f);
            Set("_WaveHeight", 0.04f);
            Set("_WaveLength", 18f);
            Set("_WaveSpeed", 0.5f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        public static Material PadMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(PadMaterialPath);
            if (material) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "M_CombatGen_BoostPad" };
            material.SetColor("_BaseColor", new Color(0.2f, 0.9f, 1f));
            AssetDatabase.CreateAsset(material, PadMaterialPath);
            return material;
        }

        [MenuItem("Car Party/Combat Generator/Test Map (Meadow)")]
        public static void TestMap()
        {
            var definition = Definition();
            FillContent(definition);
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) CreateScene(definition);
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        public static CombatTrackDefinition Definition()
        {
            var definition = AssetDatabase.LoadAssetAtPath<CombatTrackDefinition>(DefinitionPath);
            if (definition) return definition;
            Directory.CreateDirectory(Path.GetDirectoryName(DefinitionPath)!);
            definition = ScriptableObject.CreateInstance<CombatTrackDefinition>();
            definition.biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(MeadowPath);
            definition.terrain.layers = new[]
            {
                AssetDatabase.LoadAssetAtPath<TerrainLayer>(TrackGenMaterials + "/TL_TrackGen_Grass.terrainlayer"),
                AssetDatabase.LoadAssetAtPath<TerrainLayer>(TrackGenMaterials + "/TL_TrackGen_Dirt.terrainlayer"),
                AssetDatabase.LoadAssetAtPath<TerrainLayer>(TrackGenMaterials + "/TL_TrackGen_Rock.terrainlayer"),
            };
            AssetDatabase.CreateAsset(definition, DefinitionPath);
            AssetDatabase.SaveAssets();
            return definition;
        }

        const string StylesFolder = Root + "/Definitions/RoadStyles";
        const string ShoulderPath = Root + "/Materials/M_CombatGen_Shoulder.mat";

        /// <summary>The road styles: country (mixed, earth shoulder), paved (asphalt, painted edges, tidy) and dirt track.</summary>
        public static CombatRoadStyle RoadStyle(string key)
        {
            string path = $"{StylesFolder}/RoadStyle_{key}.asset";
            var style = AssetDatabase.LoadAssetAtPath<CombatRoadStyle>(path);
            if (style) return style;
            Directory.CreateDirectory(StylesFolder);
            style = ScriptableObject.CreateInstance<CombatRoadStyle>();
            style.asphalt = WornAsphalt(key == "Paved" ? "Light" : "Medium");
            style.dirt = DirtRoad();
            style.seam = SeamMaterial();
            style.shoulder = Shoulder();
            style.edgeLineMaterial = Load("M_TrackGen_EdgeLine");
            switch (key)
            {
                case "Paved":
                    style.surface = RoadSurfaceMode.Asphalt;
                    style.shoulderMin = style.shoulderMax = 0f;
                    // the worn-road shader paints the lines
                    style.vergeBumps = 0.02f;
                    style.earthFringe = 0.8f;
                    break;
                case "Dirt":
                    style.surface = RoadSurfaceMode.Dirt;
                    style.shoulderMin = 0.4f;
                    style.shoulderMax = 1f;
                    style.vergeBumps = 0.12f;
                    style.earthFringe = 3.5f;
                    break;
                default: // Country
                    style.surface = RoadSurfaceMode.Mixed;
                    style.shoulderMin = 0.6f;
                    style.shoulderMax = 1.4f;
                    style.vergeBumps = 0.08f;
                    style.earthFringe = 2.5f;
                    break;
            }
            AssetDatabase.CreateAsset(style, path);
            return style;
        }

        /// <summary>Packed earth for the shoulder: the dirt road's texture, a shade lighter, so it reads as the road's worn edge
        /// running into the earth painted on the land beside it.</summary>
        public static Material Shoulder()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(ShoulderPath);
            if (material) return material;
            material = new Material(DirtRoad()) { name = "M_CombatGen_Shoulder" };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(1.08f, 1.04f, 0.98f));
            AssetDatabase.CreateAsset(material, ShoulderPath);
            return material;
        }

        /// <summary>The worn asphalt at one of three ages: Light (kept up), Medium (a country road), Heavy (left to rot).</summary>
        public static Material WornAsphalt(string level)
        {
            string path = $"{Root}/Materials/M_CombatGen_WornAsphalt_{level}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/WornRoad.shader");
            material = new Material(shader) { name = $"M_CombatGen_WornAsphalt_{level}" };
            var asphalt = Load("M_TrackGen_Asphalt");
            if (asphalt) material.SetTexture("_BaseMap", asphalt.GetTexture("_BaseMap"));
            material.SetTexture("_DirtMap", DirtRoad().GetTexture("_BaseMap"));
            // fade, patches, cracks, edge cracks, dust, paint worn, earth reach, raggedness
            float[] v = level switch
            {
                "Light" => new[] { 0.2f, 0.12f, 0.15f, 0.25f, 0.1f, 0.25f, 0.5f, 0.5f },
                "Heavy" => new[] { 0.65f, 0.4f, 0.6f, 0.8f, 0.45f, 0.65f, 1.3f, 0.9f },
                _ => new[] { 0.4f, 0.25f, 0.35f, 0.5f, 0.25f, 0.45f, 0.8f, 0.7f },
            };
            string[] names = { "_Fade", "_Patches", "_Cracks", "_EdgeCracks", "_Dust", "_LineWear", "_EdgeEarth", "_EdgeRagged" };
            for (int i = 0; i < names.Length; i++) material.SetFloat(names[i], v[i]);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        [MenuItem("Car Party/Combat Generator/Make Road Styles")]
        public static void MakeRoadStyles()
        {
            foreach (var key in new[] { "Country", "Paved", "Dirt" }) RoadStyle(key);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The default recipe, the neutral skin and the country road style, made if missing and set on the definition if it has none.</summary>
        public static void FillContent(CombatTrackDefinition definition)
        {
            bool changed = false;
            if (!definition.roadStyle)
            {
                definition.roadStyle = RoadStyle("Country");
                changed = true;
            }
            if (!definition.recipe)
            {
                definition.recipe = DefaultRecipe();
                changed = true;
            }
            if (!definition.skin)
            {
                definition.skin = NeutralSkin();
                changed = true;
            }
            if (changed)
            {
                EditorUtility.SetDirty(definition);
                AssetDatabase.SaveAssets();
            }
        }

        public static CombatRecipe DefaultRecipe()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<CombatRecipe>(RecipePath);
            if (recipe) return recipe;
            recipe = ScriptableObject.CreateInstance<CombatRecipe>();
            void Add(string piece, float min, float max, bool required = true) =>
                recipe.entries.Add(new CombatRecipe.Entry { piece = piece, length = new Vector2(min, max), required = required });
            Add("combat-zone", 120f, 160f);
            Add("canyon", 180f, 260f);
            Add("crest-jump", 0f, 0f);
            Add("downhill", 200f, 300f, false);
            Add("chokepoint", 40f, 70f);
            Add("combat-zone", 100f, 140f);
            Add("ramp", 0f, 0f, false);
            Add("crest-jump", 0f, 0f, false);
            Add("canyon", 160f, 220f, false);
            Add("chokepoint", 40f, 70f, false);
            AssetDatabase.CreateAsset(recipe, RecipePath);
            return recipe;
        }

        const string MountainRecipePath = Root + "/Definitions/Recipe_Mountain.asset";

        /// <summary>For high ground: a bridge over a valley early on, more canyons and long descents, fewer open zones.</summary>
        public static CombatRecipe MountainRecipe()
        {
            var recipe = AssetDatabase.LoadAssetAtPath<CombatRecipe>(MountainRecipePath);
            if (recipe) return recipe;
            recipe = ScriptableObject.CreateInstance<CombatRecipe>();
            void Add(string piece, float min, float max, bool required = true) =>
                recipe.entries.Add(new CombatRecipe.Entry { piece = piece, length = new Vector2(min, max), required = required });
            Add("combat-zone", 110f, 150f);
            Add("bridge", 110f, 150f);
            Add("canyon", 200f, 280f);
            Add("downhill", 220f, 320f, false);
            Add("crest-jump", 0f, 0f, false);
            Add("chokepoint", 40f, 70f);
            Add("canyon", 180f, 240f, false);
            Add("combat-zone", 100f, 140f);
            Add("ramp", 0f, 0f, false);
            Add("downhill", 200f, 280f, false);
            Add("chokepoint", 40f, 70f, false);
            AssetDatabase.CreateAsset(recipe, MountainRecipePath);
            return recipe;
        }

        public static CombatSkin NeutralSkin()
        {
            var skin = AssetDatabase.LoadAssetAtPath<CombatSkin>(SkinPath);
            if (skin) return skin;
            skin = ScriptableObject.CreateInstance<CombatSkin>();
            GameObject Rock(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{RocksFolder}/{name}.prefab");
            skin.roles.Add(new CombatSkin.Role
            {
                role = CombatRoles.Cover,
                prefabs = new() { Rock("Rock0_Base"), Rock("Rock1_Base"), Rock("Rock2_Base"), Rock("Rock0_Moss"), Rock("Rock2_Moss") },
            });
            skin.roles.Add(new CombatSkin.Role
            {
                role = CombatRoles.ChokeGate,
                prefabs = new() { Rock("Rock0_Dark"), Rock("Rock1_Dark"), Rock("Rock2_Dark") },
            });
            skin.roles.ForEach(r => r.prefabs.RemoveAll(p => !p));
            AssetDatabase.CreateAsset(skin, SkinPath);
            return skin;
        }

        static void CreateScene(CombatTrackDefinition definition)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath)!);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Additive);
            var go = new GameObject("Combat Track Generator");
            SceneManager.MoveGameObjectToScene(go, scene);
            AddGenerator(go, definition, "Test");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorSceneManager.CloseScene(scene, true);
        }

        static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{TrackGenMaterials}/{name}.mat");

        /// <summary>The dirt road's texture and tiling on URP's Particles/Simple Lit, alpha-blended by vertex colour.</summary>
        public static Material SeamMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(SeamPath);
            if (material) return material;
            var dirt = DirtRoad();
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Simple Lit")) { name = "M_CombatGen_DirtSeam" };
            material.SetTexture("_BaseMap", dirt.GetTexture("_BaseMap"));
            material.SetTextureScale("_BaseMap", dirt.GetTextureScale("_BaseMap"));
            material.SetColor("_BaseColor", dirt.HasProperty("_BaseColor") ? dirt.GetColor("_BaseColor") : Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.08f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 10;
            AssetDatabase.CreateAsset(material, SeamPath);
            return material;
        }

        /// <summary>The asphalt material with the dirt texture: same tiling and shader, packed earth instead of tarmac.</summary>
        public static Material DirtRoad()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(DirtRoadPath);
            if (material) return material;
            var asphalt = Load("M_TrackGen_Asphalt");
            var dirt = AssetDatabase.LoadAssetAtPath<Texture2D>(TrackGenMaterials + "/T_TrackGen_Dirt.png");
            material = asphalt ? new Material(asphalt) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = "M_CombatGen_DirtRoad";
            foreach (var property in new[] { "_BaseMap", "_MainTex" })
                if (material.HasProperty(property)) material.SetTexture(property, dirt);
            if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", null);
            material.DisableKeyword("_NORMALMAP");
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.08f);
            Directory.CreateDirectory(Path.GetDirectoryName(DirtRoadPath)!);
            AssetDatabase.CreateAsset(material, DirtRoadPath);
            return material;
        }
    }
}

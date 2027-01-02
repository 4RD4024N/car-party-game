using System.Collections.Generic;
using System.IO;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;

namespace CarParty.CombatGen.EditorTools
{
    /// <summary>The themed combat maps as assets only; running again refreshes them and keeps the scenes.</summary>
    public static partial class CombatThemes
    {
        const string Root = "Assets/_Game/CombatGen";
        const string Themes = Root + "/Themes";
        const string Party = "Assets/_Game/Art/Resources/Party/";
        const string Arenas = "Assets/_Game/Art/Arenas/";
        const string TrackGenMaterials = "Assets/_Game/TrackGen/Materials/";
        const string Vegetation = "Assets/_Game/Art/Drift/CanyonGenerated/Vegetation/";

        [MenuItem("Car Party/Combat Generator/Theme Maps/Build All")]
        public static void BuildAll()
        {
            Military();
            Jungle();
            Coast();
            Airport();
            AssetDatabase.SaveAssets();
        }

        /// <summary>The built themes' plants as terrain trees with their levels, without building the themes again.</summary>
        [MenuItem("Car Party/Combat Generator/Theme Maps/Lighten Vegetation")]
        public static void LightenVegetation()
        {
            foreach (string key in new[] { "Military", "Jungle", "Coast", "Airport" })
            {
                var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>($"{Themes}/{key}/Biome_{key}.asset");
                int made = TreeLook.Apply(biome, $"{Themes}/{key}/Trees");
                Debug.Log($"[CombatGen] {key}: {made} plants given their near, picture and gone levels.");
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Car Party/Combat Generator/Theme Maps/Military (Tatbikat Alanı)")]
        public static void Military()
        {
            const string key = "Military";
            string kit = Folder(key);
            string poligon = Arenas + "CombatPoligon.fbx";
            var tank1 = ThemeKit.Extract(poligon, Scene("Poligon"), new[] { "DECO_CombatPoligonTank_1" }, kit, "Tank1");
            var tank2 = ThemeKit.Extract(poligon, Scene("Poligon"), new[] { "DECO_CombatPoligonTank_2" }, kit, "Tank2");
            var tank3 = ThemeKit.Extract(poligon, Scene("Poligon"), new[] { "DECO_CombatPoligonTank_3" }, kit, "Tank3");
            var bunker = ThemeKit.Extract(poligon, Scene("Poligon"), new[] { "DECO_CombatPoligonBunker" }, kit, "Bunker");
            var hangar = ThemeKit.Extract(poligon, Scene("Poligon"), new[] { "DECO_CombatPoligonHangar" }, kit, "Hangar");
            var heli = ThemeKit.Extract(poligon, Scene("Poligon"), new[] { "DECO_CombatPoligonHeli", "DECO_CombatPoligonHeliRotor" }, kit, "Helicopter");
            var radar = ThemeKit.Extract(poligon, Scene("Poligon"), new[] { "DECO_CombatPoligon_radarmast", "DECO_CombatPoligonRadar" }, kit, "Radar");
            var target = ThemeKit.Extract(poligon, Scene("Poligon"), new[] { "DECO_CombatPoligonTargetBoard_1", "DECO_CombatPoligonTarget_1" }, kit, "Target");
            var weed = ThemeKit.Extract(poligon, Scene("Poligon"), new[] { "DECO_CombatPoligonWeed" }, kit, "Weed");
            var flag = ThemeKit.Extract(poligon, Scene("Poligon"), new[] { "DECO_CombatPoligon_flagpole", "DECO_CombatPoligonFlag" }, kit, "Flag");

            var biome = MilitaryLand();
            var skin = Skin(key,
                (CombatRoles.Cover, true, new[] { tank1, tank2, tank3, Model(Party + "BombJersey.fbx"), Model("Assets/_Game/Art/Drift/Prefabs/Individual/ConcreteBarrier.prefab") }),
                (CombatRoles.ChokeGate, true, new[] { bunker, Model(Party + "BombContainerGrey.fbx"), Model(Party + "BombContainerGreen.fbx") }),
                (CombatRoles.Landmark, true, new[] { hangar, radar, heli, target, flag, Model(Party + "CityGenWaterTower.fbx"), Model(Party + "CityGenWarehouse.fbx") }));
            var road = Tinted(CombatGenMenu.DirtRoad(), key, "SandRoad", new Color(1.08f, 0.95f, 0.76f));
            var style = Style(key, RoadSurfaceMode.Dirt, CombatGenMenu.WornAsphalt("Medium"), road,
                Tinted(CombatGenMenu.Shoulder(), key, "SandShoulder", new Color(1.12f, 1f, 0.8f)), 0.6f, 1.2f, 0.1f, 3f, "Sand");
            var recipe = Recipe(key, new[]
            {
                ("combat-zone", 130f, 170f, true), ("crest-jump", 0f, 0f, true), ("canyon", 180f, 240f, false), ("combat-zone", 110f, 150f, true),
                ("ramp", 0f, 0f, false), ("chokepoint", 40f, 70f, true), ("downhill", 200f, 280f, false), ("combat-zone", 100f, 140f, true),
                ("crest-jump", 0f, 0f, false), ("chokepoint", 40f, 70f, false),
            });
            Map(key, "Tatbikat Alanı", biome, skin, style, recipe, BridgeLook.Valley, null, 12,
                terrain: (10f, 600f, 30f, 2f), hills: (8f, 3f),
                light: (new Vector3(74f, -35f, 0f), new Color(1f, 0.96f, 0.86f), 1.6f, new Color(0.82f, 0.76f, 0.62f), 0.0011f,
                    new Color(0.74f, 0.78f, 0.78f), new Color(0.62f, 0.7f, 0.82f), new Color(0.86f, 0.78f, 0.64f), new Color(0.56f, 0.47f, 0.34f), 0.95f));
        }

        [MenuItem("Car Party/Combat Generator/Theme Maps/Jungle (Dinozor Ormanı)")]
        public static void Jungle()
        {
            const string key = "Jungle";
            string kit = Folder(key);
            string dino = Arenas + "CombatDino.fbx";
            var log = ThemeKit.Extract(dino, Scene("Dino"), new[] { "DECO_CombatDinoDriftLog" }, kit, "DriftLog");
            var raptor = ThemeKit.Extract(dino, Scene("Dino"), new[] { "BLD_CombatDinoRaptorStatue" }, kit, "RaptorStatue");
            var fossil = ThemeKit.Extract(dino, Scene("Dino"), new[] { "BLD_CombatDinoFossil" }, kit, "Fossil", keepOne: false);
            var brachio = ThemeKit.Extract(dino, Scene("Dino"), new[]
            {
                "DECO_CombatDinoBrachioBody", "DECO_CombatDinoBrachioNeck", "DECO_CombatDinoBrachioTail", "DECO_CombatDinoBrachioLegFL",
                "DECO_CombatDinoBrachioLegFR", "DECO_CombatDinoBrachioLegBL", "DECO_CombatDinoBrachioLegBR",
            }, kit, "Brachiosaurus", keepOne: false); // one beast in seven parts: keeping one piece kept its body alone

            var biome = JungleLand();
            var skin = Skin(key,
                (CombatRoles.Cover, true, new[] { Model(Party + "NumberBayouLog.fbx"), log, Model(Party + "HazardBoulder.fbx") }),
                (CombatRoles.ChokeGate, false, new[] { Model("Assets/_Game/TrackGen/Biomes/Rocks/Rock0_Moss.prefab"), Model("Assets/_Game/TrackGen/Biomes/Rocks/Rock2_Moss.prefab") }),
                (CombatRoles.Landmark, true, new[] { brachio, raptor, fossil, Model(Party + "HauntShroomLog.fbx") }));
            var road = Tinted(CombatGenMenu.DirtRoad(), key, "MudRoad", new Color(0.82f, 0.7f, 0.56f));
            var style = Style(key, RoadSurfaceMode.Dirt, CombatGenMenu.WornAsphalt("Heavy"), road,
                Tinted(CombatGenMenu.Shoulder(), key, "MudShoulder", new Color(0.86f, 0.76f, 0.6f)), 0.5f, 1.1f, 0.14f, 3f, "Dirt");
            var water = Water(key, new Color(0.24f, 0.5f, 0.34f), new Color(0.04f, 0.2f, 0.16f));
            Map(key, "Dinozor Ormanı", biome, skin, style, CombatGenMenu.MountainRecipe(), BridgeLook.Lake, water, 10,
                terrain: (22f, 420f, 32f, 6f), hills: (14f, 4f),
                light: (new Vector3(24f, -62f, 0f), new Color(1f, 0.86f, 0.66f), 1.45f, new Color(0.71f, 0.81f, 0.72f), 0.0016f,
                    new Color(0.7f, 0.82f, 0.76f), new Color(0.58f, 0.74f, 0.66f), new Color(0.74f, 0.8f, 0.6f), new Color(0.24f, 0.3f, 0.2f), 1f));
        }


        /// <summary>The two themes' plants alone, on maps that stand already (their scenes and seeds stay).</summary>
        [MenuItem("Car Party/Combat Generator/Theme Maps/Replant Military and Jungle")]
        public static void Replant()
        {
            MilitaryLand();
            JungleLand();
            AssetDatabase.SaveAssets();
        }

        const string TeaPlants = "Assets/_Game/Art/Drift/TeaGenerated/Vegetation/", CanyonPlants = "Assets/_Game/Art/Drift/CanyonGenerated/Vegetation/";

        static GameObject Asset(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!go) Debug.LogWarning($"[CombatGen] Themes: no {path}.");
            return go;
        }

        static TrackBiome MilitaryLand()
        {
            const string key = "Military";
            string kit = Folder(key);
            var biome = Biome(key, new[]
                {
                    Layer("Art/Drift/CanyonGenerated/Sand"), Layer("Art/Drift/CanyonGenerated/Dirt"), Layer("Art/Drift/CanyonGenerated/RedRock"),
                },
                // straw, not green: a dry range in high summer
                new Color(0.86f, 0.72f, 0.38f), new Color(0.74f, 0.6f, 0.34f), 3, 0.45f,
                Rule(Recoloured(Model(Vegetation + "Cactus0.prefab"), kit, "Saguaro", new Color(0.36f, 0.5f, 0.28f)), 2.5f, 5f, 20f, 0.4f, 7f, 25f, patch: 0.35f),
                Rule(Recoloured(Model(Vegetation + "Cactus1.prefab"), kit, "SaguaroSmall", new Color(0.4f, 0.52f, 0.3f)), 1.5f, 3f, 12f, 0.4f, 6f, 25f, patch: 0.3f),
                Rule(Asset(CanyonPlants + "Boulder0.prefab"), 1.8f, 4f, 24f, 0.4f, 9f, 40f, bury: 0.3f, slopeAffinity: 0.4f, patch: 0.3f, maxRock: 1f),
                Rule(Asset(CanyonPlants + "Boulder1.prefab"), 1f, 2.2f, 13f, 0.4f, 7f, 40f, bury: 0.3f, slopeAffinity: 0.4f, patch: 0.35f, maxRock: 1f),
                Rule(Asset(CanyonPlants + "Boulder2.prefab"), 0.5f, 1.1f, 7f, 0.4f, 5f, 40f, bury: 0.3f, patch: 0.4f, maxRock: 1f),
                Rule(FloraKit.Plant("DryScrub"), 1f, 2f, 5.5f, 0.6f, 4f, 30f, patch: 0.3f),
                Rule(FloraKit.Plant("DeadScrub"), 0.8f, 1.5f, 5f, 0.55f, 4f, 30f, patch: 0.35f),
                Rule(FloraKit.Plant("DryBush"), 0.8f, 1.4f, 9f, 0.4f, 6f, 25f, patch: 0.4f),
                Rule(FloraKit.Plant("StrawTuft"), 0.5f, 1.2f, 7f, 0.35f, 4f, 30f, patch: 0.4f));
            biome.grassTexture = GreyGrass();
            EditorUtility.SetDirty(biome);
            return biome;
        }

        static TrackBiome JungleLand()
        {
            const string key = "Jungle";
            return Biome(key, new[]
                {
                    Layer("Art/Drift/TeaGenerated/Grass"), Layer("Art/Drift/TeaGenerated/Soil"), Layer("Art/Drift/TeaGenerated/MossyStone"),
                },
                new Color(0.28f, 0.55f, 0.18f), new Color(0.42f, 0.6f, 0.22f), 8, 0.25f,
                // the canopy: broad crowns over the palms, no pines in a jungle
                Rule(FloraKit.Plant("JungleKapok"), 13f, 19f, 13f, 0.6f, 8f, 30f, patch: 0.25f),
                Rule(Asset(TeaPlants + "KitChestnut.prefab"), 12f, 17f, 16f, 0.5f, 8f, 30f, patch: 0.3f),
                Rule(FloraKit.Plant("JunglePalmTall"), 11f, 16f, 10f, 0.55f, 7f, 30f, patch: 0.25f),
                Rule(FloraKit.Plant("JunglePalm"), 7f, 12f, 8f, 0.65f, 6f, 32f, patch: 0.2f),
                Rule(Asset(TeaPlants + "KitAlderA.prefab"), 8f, 13f, 10f, 0.4f, 7f, 32f, patch: 0.45f),
                // the undergrowth
                Rule(Asset(TeaPlants + "KitHazel.prefab"), 2f, 3.6f, 6.5f, 0.45f, 5f, 32f, patch: 0.4f),
                // few: 24 thousand ferns were once most of the map's triangles
                Rule(FloraKit.Plant("JungleFern"), 0.9f, 1.6f, 3.6f, 0.24f, 4f, 35f, patch: 0.1f),
                Rule(FloraKit.Plant("JungleReeds"), 1.5f, 2.5f, 7f, 0.3f, 4f, 20f, patch: 0.5f),
                Rule(FloraKit.Plant("JungleGrass"), 0.9f, 1.5f, 6f, 0.35f, 4f, 30f, patch: 0.35f),
                Rule(Model("Assets/_Game/TrackGen/Biomes/Rocks/Rock1_Moss.prefab"), 1.5f, 3f, 12f, 0.35f, 7f, 45f, bury: 0.35f, slopeAffinity: 0.5f, maxRock: 1f));
        }

        static void Map(string key, string shownName, TrackBiome biome, CombatSkin skin, CombatRoadStyle style, CombatRecipe recipe,
            BridgeLook bridge, Material water, int landmarks, (float amplitude, float scale, float rockSlope, float offset) terrain,
            (float hills, float bumps) hills,
            (Vector3 sun, Color sunColour, float sunIntensity, Color fog, float fogDensity, Color sky, Color ambientSky, Color ambientEquator,
                Color ambientGround, float ambient) light, System.Action<CombatTrackDefinition> place = null)
        {
            string defPath = $"{Root}/Definitions/Combat_{key}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<CombatTrackDefinition>(defPath);
            if (!definition)
            {
                definition = Object.Instantiate(CombatGenMenu.Definition());
                definition.pieces.Clear();
                AssetDatabase.CreateAsset(definition, defPath);
            }
            definition.biome = biome;
            definition.skin = skin;
            definition.roadStyle = style;
            definition.recipe = recipe;
            definition.bridgeLook = bridge;
            definition.water = water;
            definition.landmarks = landmarks;
            definition.terrain.amplitude = terrain.amplitude;
            definition.terrain.scale = terrain.scale;
            definition.terrain.rockSlope = terrain.rockSlope;
            definition.terrain.heightOffset = terrain.offset;
            definition.terrain.layers = biome.terrainLayers;
            definition.skeleton.hillHeight = hills.hills;
            definition.skeleton.bumpHeight = hills.bumps;
            var a = definition.atmosphere ??= new CombatAtmosphere();
            a.enabled = true;
            a.reach = 2600f;
            a.sunAngles = light.sun;
            a.sunColour = light.sunColour;
            a.sunIntensity = light.sunIntensity;
            a.fogColour = light.fog;
            a.fogDensity = light.fogDensity;
            a.skyColour = light.sky;
            a.ambientSky = light.ambientSky;
            a.ambientEquator = light.ambientEquator;
            a.ambientGround = light.ambientGround;
            a.ambientIntensity = light.ambient;
            // a map tied to its ground (a shore, an airfield) picks its own loop
            if (place != null) place(definition);
            else definition.seed = Seed(definition, Start(key));
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
            CombatGenMenu.CreateMap(key, shownName, definition.seed);
        }

        // first seed whose plan has no errors and places every recipe piece, else the first without errors
        static int Start(string key) => key switch { "Military" => 20, "Jungle" => 40, _ => 60 };

        static int Seed(CombatTrackDefinition definition, int start)
        {
            int fallback = -1;
            for (int seed = start; seed < start + 16; seed++)
            {
                definition.seed = seed;
                var plan = CombatPlan.Make(definition);
                if (!plan.Ready) continue;
                if (fallback < 0) fallback = seed;
                if (!plan.issues.Exists(i => i.message.StartsWith("Recipe:"))) return seed;
            }
            return fallback > 0 ? fallback : 1;
        }


        static string Scene(string map) => $"Assets/_Game/Scenes/Maps/Map_Combat_{map}.unity";

        static string Folder(string key)
        {
            string folder = $"{Themes}/{key}/Kit";
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory($"{Themes}/{key}/Materials");
            return folder;
        }

        static GameObject Model(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!go) Debug.LogWarning($"[CombatGen] Themes: no {path}.");
            return ThemeKit.Paletted(go);
        }

        static TerrainLayer Layer(string path) => AssetDatabase.LoadAssetAtPath<TerrainLayer>($"Assets/_Game/{path}.terrainlayer");

        // a layer of another's texture, its colour lifted or tinted (white travertine from grey rock)
        static TerrainLayer MakeLayer(string key, string name, string fromPath, Vector4 tint)
        {
            string path = $"{Themes}/{key}/Materials/TL_{name}.terrainlayer";
            var from = AssetDatabase.LoadAssetAtPath<TerrainLayer>(fromPath);
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            bool fresh = !layer;
            if (fresh) layer = new TerrainLayer();
            layer.diffuseTexture = from ? from.diffuseTexture : null;
            layer.normalMapTexture = from ? from.normalMapTexture : null;
            layer.tileSize = from ? from.tileSize : new Vector2(15f, 15f);
            layer.diffuseRemapMin = Vector4.zero;
            layer.diffuseRemapMax = tint;
            layer.smoothness = 0.15f;
            if (fresh) AssetDatabase.CreateAsset(layer, path);
            else EditorUtility.SetDirty(layer);
            return layer;
        }

        // the grass blades without their green (kept bright), so a biome's grass colours can make them straw
        static Texture2D GreyGrass()
        {
            string path = $"{Themes}/Shared/T_GrassBlades_Grey.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing) return existing;
            var source = new Texture2D(2, 2);
            source.LoadImage(File.ReadAllBytes(TrackGenMaterials + "T_TrackGen_GrassBlades.png"));
            var pixels = source.GetPixels();
            for (int i = 0; i < pixels.Length; i++)
            {
                var c = pixels[i];
                float grey = Mathf.Clamp01((0.3f * c.r + 0.59f * c.g + 0.11f * c.b) * 1.6f);
                pixels[i] = new Color(grey, grey, grey, c.a);
            }
            source.SetPixels(pixels);
            Directory.CreateDirectory($"{Themes}/Shared");
            File.WriteAllBytes(path, source.EncodeToPNG());
            Object.DestroyImmediate(source);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var from = (TextureImporter)AssetImporter.GetAtPath(TrackGenMaterials + "T_TrackGen_GrassBlades.png");
            if (importer && from)
            {
                importer.isReadable = true; // the land is built as the map loads: without it a build shows no grass
                importer.alphaIsTransparency = true;
                importer.wrapMode = from.wrapMode;
                importer.mipmapEnabled = from.mipmapEnabled;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static ScatterRule Rule(GameObject prefab, float minHeight, float maxHeight, float spacing, float density, float minBeyond, float maxSlope,
            float bury = 0f, float slopeAffinity = 0f, float patch = 0f, float maxRock = 0.2f, float maxBeyond = 0f)
        {
            float height = prefab ? ThemeKit.Height(prefab) : 1f;
            return new ScatterRule
            {
                name = prefab ? prefab.name : "missing",
                prefab = prefab,
                scale = new Vector2(minHeight / height, maxHeight / height),
                spacing = spacing,
                density = density,
                minBeyondBarrier = minBeyond,
                maxBeyondBarrier = maxBeyond,
                maxSlope = maxSlope,
                maxRock = maxRock,
                patchiness = patch,
                patchScale = 160f,
                keepOutOfSightlines = false,
                bury = bury,
                slopeAffinity = slopeAffinity,
                heightVariation = bury > 0f ? 1.6f : 1f,
            };
        }

        static TrackBiome Biome(string key, TerrainLayer[] layers, Color grassHealthy, Color grassDry, int grassDensity, float grassPatchiness,
            params ScatterRule[] rules)
        {
            string path = $"{Themes}/{key}/Biome_{key}.asset";
            var biome = Asset<TrackBiome>(path);
            biome.terrainLayers = layers;
            biome.scatter = new List<ScatterRule>(rules);
            biome.scatter.RemoveAll(r => !r.prefab);
            biome.grassTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(TrackGenMaterials + "T_TrackGen_GrassBlades.png");
            biome.grassHealthy = grassHealthy;
            biome.grassDry = grassDry;
            biome.grassDensity = grassDensity;
            biome.grassPatchiness = grassPatchiness;
            if (biome.venue != null) biome.venue.enabled = false;
            // the terrain draws each plant as the model near, its picture far, then nothing
            TreeLook.Apply(biome, $"{Themes}/{key}/Trees");
            EditorUtility.SetDirty(biome);
            return biome;
        }

        static CombatSkin Skin(string key, params (string role, bool asIs, GameObject[] prefabs)[] roles)
        {
            var skin = Asset<CombatSkin>($"{Themes}/{key}/Skin_{key}.asset");
            skin.roles.Clear();
            foreach (var (role, asIs, prefabs) in roles)
            {
                var list = new List<GameObject>(prefabs);
                list.RemoveAll(p => !p);
                // what a car drives into gets colliders of its own shape (landmarks stand out of reach)
                if (role != CombatRoles.Landmark)
                    foreach (var prefab in list) ThemeKit.FitColliders(prefab);
                skin.roles.Add(new CombatSkin.Role { role = role, asIs = asIs, prefabs = list });
            }
            EditorUtility.SetDirty(skin);
            return skin;
        }

        static CombatRoadStyle Style(string key, RoadSurfaceMode surface, Material asphalt, Material dirt, Material shoulder, float shoulderMin,
            float shoulderMax, float bumps, float fringe, string shoulderGround = "")
        {
            var style = Asset<CombatRoadStyle>($"{Themes}/{key}/RoadStyle_{key}.asset");
            style.surface = surface;
            style.asphalt = asphalt;
            style.dirt = dirt;
            style.seam = CombatGenMenu.SeamMaterial();
            style.shoulder = shoulder;
            style.shoulderMin = shoulderMin;
            style.shoulderMax = shoulderMax;
            style.edgeLine = 0f;
            style.edgeLineMaterial = null;
            style.vergeBumps = bumps;
            style.earthFringe = fringe;
            style.shoulderGround = shoulderGround;
            EditorUtility.SetDirty(style);
            return style;
        }

        static CombatRecipe Recipe(string key, (string piece, float min, float max, bool required)[] entries)
        {
            var recipe = Asset<CombatRecipe>($"{Themes}/{key}/Recipe_{key}.asset");
            recipe.entries.Clear();
            foreach (var (piece, min, max, required) in entries)
                recipe.entries.Add(new CombatRecipe.Entry { piece = piece, length = new Vector2(min, max), required = required });
            EditorUtility.SetDirty(recipe);
            return recipe;
        }

        // a copy of a prefab in another colour (a cactus greener, a bush dried to straw): its materials tinted, saved to the kit
        static GameObject Recoloured(GameObject prefab, string folder, string name, Color tint)
        {
            if (!prefab) return null;
            string path = $"{folder}/{name}.prefab";
            var copy = Object.Instantiate(prefab);
            copy.name = name;
            foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!materials[i]) continue;
                    string matPath = $"{folder}/M_{name}_{i}.mat";
                    var material = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    bool fresh = !material;
                    var from = ThemeKit.TrackPaletteFor(materials[i]);
                    if (fresh) material = new Material(from) { name = $"M_{name}_{i}" };
                    else
                    {
                        material.shader = from.shader;
                        material.CopyPropertiesFromMaterial(from);
                    }
                    if (material.HasProperty("_BaseColor"))
                        material.SetColor("_BaseColor", tint);
                    if (fresh) AssetDatabase.CreateAsset(material, matPath);
                    else EditorUtility.SetDirty(material);
                    materials[i] = material;
                }
                renderer.sharedMaterials = materials;
            }
            var saved = PrefabUtility.SaveAsPrefabAsset(copy, path);
            Object.DestroyImmediate(copy);
            return saved;
        }

        static Material Tinted(Material from, string key, string name, Color tint)
        {
            string path = $"{Themes}/{key}/Materials/M_{key}_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool fresh = !material;
            if (fresh) material = new Material(from) { name = $"M_{key}_{name}" };
            else material.CopyPropertiesFromMaterial(from);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
            if (fresh) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }

        static Material Water(string key, Color shallow, Color deep)
        {
            string path = $"{Themes}/{key}/Materials/M_{key}_Water.mat";
            var from = CombatGenMenu.LakeWater();
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool fresh = !material;
            if (fresh) material = new Material(from) { name = $"M_{key}_Water" };
            else material.CopyPropertiesFromMaterial(from);
            if (material.HasProperty("_ShallowColor")) material.SetColor("_ShallowColor", shallow);
            if (material.HasProperty("_DeepColor")) material.SetColor("_DeepColor", deep);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.Lerp(shallow, deep, 0.5f));
            if (fresh) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }

        static T Asset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}

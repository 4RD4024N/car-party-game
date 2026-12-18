using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CarParty.TrackGen.EditorTools
{
    /// <summary>Menu entries and setup: new generator, placeholder materials, game surface physics hook</summary>
    public static class TrackGenMenu
    {
        const string TracksFolder = "Assets/_Game/TrackGen/Tracks";
        const string MaterialsFolder = "Assets/_Game/TrackGen/Materials";
        const string GridTexturePath = MaterialsFolder + "/T_TrackGen_Grid.png";
        const string BiomesFolder = "Assets/_Game/TrackGen/Biomes";
        public const string PineBiomePath = BiomesFolder + "/Biome_PineHills.asset";
        public const string MeadowBiomePath = BiomesFolder + "/Biome_Meadow.asset";
        static readonly string[] PropSlots = { "Seat", "Board", "Stripe", "Marshal", "Decal", "Cone" };

        /// <summary>Bridges to the game, found by name so this assembly does not depend on it</summary>
        const string GameSurfacesType = "CarParty.TrackGen.Game.TrackDriveSurfaces, CarParty.TrackGen.Game";
        const string RaceSetupType = "CarParty.TrackGen.Game.TrackRaceSetup, CarParty.TrackGen.Game";

        [MenuItem("GameObject/Car Party/Track Generator", false, 10)]
        static void CreateGenerator(MenuCommand command)
        {
            var go = new GameObject("Track Generator");
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            var generator = go.AddComponent<TrackGenerator>();
            Undo.RegisterCreatedObjectUndo(go, "Create Track Generator");
            AddGameSurfaces(generator);
            CreateDefinitionFor(generator);
            Selection.activeObject = go;
        }

        [MenuItem("GameObject/Car Party/Track Generator (Gulf Night)", false, 11)]
        static void CreateGulfGenerator(MenuCommand command)
        {
            var biome = GulfNightKit.Ensure();
            if (!biome)
            {
                EditorUtility.DisplayDialog("Gulf Night", $"The biome's models are not built yet. Run Blender once:\n\nBlender -b -P {GulfNightKit.BlenderScript}", "OK");
                return;
            }
            var go = new GameObject("Track Generator (Gulf Night)");
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            var generator = go.AddComponent<TrackGenerator>();
            Undo.RegisterCreatedObjectUndo(go, "Create Track Generator");
            AddGameSurfaces(generator);
            CreateDefinitionFor(generator, definition =>
            {
                definition.biome = biome;
                GulfNightKit.ApplyTrackSettings(definition);
            });
            Selection.activeObject = go;
        }

        /// <summary>A fresh definition saved next to the other tracks, set on the generator, then built</summary>
        public static void CreateDefinitionFor(TrackGenerator generator, Action<TrackDefinition> setUp = null)
        {
            EnsureFolder(TracksFolder);
            var definition = ScriptableObject.CreateInstance<TrackDefinition>();
            definition.ResetToDefaultLayout();
            setUp?.Invoke(definition);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{TracksFolder}/Track.asset");
            AssetDatabase.CreateAsset(definition, path);
            AssetDatabase.SaveAssets();

            Undo.RecordObject(generator, "Assign Track Definition");
            generator.Definition = definition;
            FillMissingMaterials(generator);
            EditorUtility.SetDirty(generator);
            generator.Generate();
        }

        static Type[] GameBridges => new[] { Type.GetType(GameSurfacesType), Type.GetType(RaceSetupType) };

        public static bool HasGameSurfaces(TrackGenerator generator)
        {
            foreach (var type in GameBridges)
                if (type != null && !generator.GetComponent(type)) return false;
            return true;
        }

        public static void AddGameSurfaces(TrackGenerator generator)
        {
            foreach (var type in GameBridges)
                if (type != null && !generator.GetComponent(type)) Undo.AddComponent(generator.gameObject, type);
        }

        public static bool MissingMaterials(TrackGenerator generator)
        {
            foreach (BandType band in BandTypes)
                if (!generator.HasOwnBandMaterial(band)) return true;
            foreach (BarrierType type in BarrierTypes)
                if (!generator.GetBarrierMaterial(type)) return true;
            foreach (var slot in PropSlots)
                if (!generator.GetPropMaterial(slot)) return true;
            if (!generator.TerrainMaterial) return true;
            if (generator.Definition && !generator.Definition.biome) return true;
            var terrain = generator.Definition ? generator.Definition.terrain : null;
            if (terrain != null && terrain.enabled && (terrain.layers == null || terrain.layers.Length < 3 || System.Array.Exists(terrain.layers, l => !l)))
                return true;
            return false;
        }

        static readonly BarrierType[] BarrierTypes = { BarrierType.TyreWall, BarrierType.Armco, BarrierType.Concrete };

        static readonly BandType[] BandTypes =
            { BandType.Asphalt, BandType.EdgeLine, BandType.Kerb, BandType.Grass, BandType.Gravel, BandType.Runoff };

        /// <summary>Placeholder materials, made once and shared, for bands that have none</summary>
        public static void FillMissingMaterials(TrackGenerator generator)
        {
            Undo.RecordObject(generator, "Fill Track Materials");
            foreach (var band in BandTypes)
                if (!generator.HasOwnBandMaterial(band))
                    generator.SetBandMaterial(band, PlaceholderMaterial(band));
            foreach (var type in BarrierTypes)
                if (!generator.GetBarrierMaterial(type))
                    generator.SetBarrierMaterial(type, PlaceholderMaterial(type));
            foreach (var slot in PropSlots)
                if (!generator.GetPropMaterial(slot))
                    generator.SetPropMaterial(slot, PlaceholderPropMaterial(slot));
            if (!generator.TerrainMaterial)
                generator.TerrainMaterial = TerrainMaterial();
            EditorUtility.SetDirty(generator);
            if (generator.Definition && !generator.Definition.biome)
            {
                Undo.RecordObject(generator.Definition, "Assign Biome");
                generator.Definition.biome = DefaultBiome();
                EditorUtility.SetDirty(generator.Definition);
            }

            var definition = generator.Definition;
            if (definition)
            {
                definition.terrain ??= new TrackTerrainSettings();
                var layers = definition.terrain.layers ?? Array.Empty<TerrainLayer>();
                if (layers.Length < 3 || Array.Exists(layers, l => !l))
                {
                    Undo.RecordObject(definition, "Fill Terrain Layers");
                    var filled = new TerrainLayer[3];
                    for (int i = 0; i < 3; i++) filled[i] = i < layers.Length && layers[i] ? layers[i] : PlaceholderLayer(i);
                    definition.terrain.layers = filled;
                    EditorUtility.SetDirty(definition);
                }
            }
        }

        static Material PlaceholderMaterial(BandType band)
        {
            switch (band)
            {
                case BandType.Asphalt:
                    // UVs are metres; the grid texture is 4 m, so square squares mean the UVs are right
                    return Lit("M_TrackGen_Grid", Color.white, GridTexture(), new Vector2(0.25f, 0.25f), 0.2f);
                case BandType.EdgeLine:
                    return Lit("M_TrackGen_EdgeLine", new Color(0.92f, 0.92f, 0.9f), null, Vector2.one, 0.3f);
                case BandType.Kerb:
                    // blocks 1.5 m long: the texture is two blocks, repeating every 3 m
                    return Lit("M_TrackGen_Kerb", Color.white, KerbTexture(), new Vector2(1f, 1f / 3f), 0.35f);
                case BandType.Grass:
                    return Lit("M_TrackGen_Grass", Color.white,
                        NoiseTexture("T_TrackGen_Grass", new Color(0.24f, 0.42f, 0.16f), new Color(0.33f, 0.52f, 0.2f), 7),
                        new Vector2(0.25f, 0.25f), 0.05f);
                case BandType.Gravel:
                    return Lit("M_TrackGen_Gravel", Color.white,
                        NoiseTexture("T_TrackGen_Gravel", new Color(0.62f, 0.56f, 0.45f), new Color(0.78f, 0.73f, 0.62f), 19),
                        new Vector2(0.5f, 0.5f), 0.05f);
                case BandType.Runoff:
                    return Lit("M_TrackGen_Runoff", new Color(0.28f, 0.33f, 0.42f), null, Vector2.one, 0.25f);
                default:
                    return null;
            }
        }

        /// <summary>The tyre walls' material: CarParty/Race Tyre, which draws the tread, the paint and the stacks from afar.</summary>
        public static Material TyreMaterial(string path)
        {
            var shader = Shader.Find("CarParty/Race Tyre");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader) m.shader = shader;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material PlaceholderMaterial(BarrierType type)
        {
            switch (type)
            {
                case BarrierType.TyreWall:
                    return TyreMaterial($"{MaterialsFolder}/M_TrackGen_TyreWall.mat");
                case BarrierType.Armco:
                    return Lit("M_TrackGen_Armco", new Color(0.72f, 0.74f, 0.76f), null, Vector2.one, 0.65f, metallic: 0.8f);
                default:
                    return Lit("M_TrackGen_Concrete", new Color(0.78f, 0.77f, 0.74f), null, Vector2.one, 0.1f);
            }
        }

        static Material PlaceholderPropMaterial(string slot) => slot switch
        {
            "Seat" => Lit("M_TrackGen_Seats", new Color(0.15f, 0.35f, 0.75f), null, Vector2.one, 0.35f),
            "Board" => Lit("M_TrackGen_Board", new Color(0.95f, 0.95f, 0.93f), null, Vector2.one, 0.3f),
            "Stripe" => Lit("M_TrackGen_BoardStripe", new Color(0.08f, 0.08f, 0.1f), null, Vector2.one, 0.3f),
            "Cone" => Lit("M_TrackGen_Cone", new Color(1f, 0.42f, 0.08f), null, Vector2.one, 0.4f),
            "Decal" => DecalMaterial(),
            _ => Lit("M_TrackGen_Marshal", new Color(0.95f, 0.5f, 0.1f), null, Vector2.one, 0.3f),
        };

        /// <summary>URP Terrain/Lit material so runtime-created terrains render in player builds.</summary>
        public static Material TerrainMaterial()
        {
            const string path = MaterialsFolder + "/M_TrackGen_Terrain.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            EnsureFolder(MaterialsFolder);
            var shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (!shader) return null;
            material = new Material(shader) { name = "M_TrackGen_Terrain" };
            AssetDatabase.CreateAsset(material, path);
            AssetDatabase.SaveAssets();
            return material;
        }

        /// <summary>URP Particles/Unlit (multiplies by vertex colour so ribbons fade at their ends) over a four-band marks atlas</summary>
        static Material DecalMaterial()
        {
            const string path = MaterialsFolder + "/M_TrackGen_Marks.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader) return null;
            material = new Material(shader) { name = "M_TrackGen_Marks" };
            material.SetTexture("_BaseMap", MarksAtlas());
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.SetOverrideTag("RenderType", "Transparent");
            AssetDatabase.CreateAsset(material, path);
            AssetDatabase.SaveAssets();
            return material;
        }

        [MenuItem("Car Party/Track Generator/Redraw Marks Atlas")]
        public static void RedrawMarksAtlas() => MarksAtlas(rewrite: true);

        /// <summary>Four bands bottom to top (v): skid streaks, marbles, gravel, dirt tracks; u repeats along the road</summary>
        static Texture2D MarksAtlas(bool rewrite = false)
        {
            string path = $"{MaterialsFolder}/T_TrackGen_Marks.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing && !rewrite) return existing;
            EnsureFolder(MaterialsFolder);
            const int size = 256, band = size / 4;
            var random = new System.Random(11);
            var values = new float[size * size];
            for (int i = 0; i < values.Length; i++) values[i] = (float)random.NextDouble();
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int kind = y / band;
                float across = (y % band + 0.5f) / band;
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(across, 1f - across) * 4f);
                float n = values[y * size + x];
                float along = Mathf.PerlinNoise(x * 0.05f + kind * 31f, kind * 7f);
                // clumps a few cm across (tile ~3 m) so crumbs and stones read from car height
                float clump = Mathf.PerlinNoise(x * 0.22f + kind * 13f, y * 0.22f);
                Color c;
                switch (kind)
                {
                    case 0: c = new Color(0.04f, 0.04f, 0.045f, edge * Mathf.Lerp(0.35f, 0.95f, along) * Mathf.Lerp(0.8f, 1f, n)); break;
                    case 1: c = new Color(0.05f, 0.05f, 0.05f, edge * Mathf.SmoothStep(0f, 1f, (clump - 0.55f) * 6f) * Mathf.Lerp(0.6f, 1f, n)); break;
                    case 2: c = new Color(0.74f, 0.68f, 0.56f, edge * Mathf.SmoothStep(0f, 1f, (clump - 0.6f) * 7f) * Mathf.Lerp(0.7f, 1f, n)); break;
                    default: c = new Color(0.33f, 0.24f, 0.15f, edge * Mathf.Lerp(0.5f, 1f, along) * Mathf.Lerp(0.7f, 1f, n)); break;
                }
                pixels[y * size + x] = c;
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG()); // overwriting keeps the file id and the material link
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.alphaIsTransparency = true;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Open grassland: the pine hills' trees, thinned out and in clumps; made once and shared</summary>
        public static TrackBiome MeadowBiome()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TrackBiome>(MeadowBiomePath);
            if (existing) return existing;
            DefaultBiome();
            if (!AssetDatabase.CopyAsset(PineBiomePath, MeadowBiomePath)) return null;
            var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(MeadowBiomePath);
            foreach (var rule in biome.scatter)
            {
                rule.density *= 0.3f;
                rule.patchiness = Mathf.Max(rule.patchiness, 0.75f);
            }
            biome.grassHealthy = new Color(0.45f, 0.66f, 0.27f);
            EditorUtility.SetDirty(biome);
            AssetDatabase.SaveAssets();
            return biome;
        }

        /// <summary>Pine-hills biome from the drift maps' own vegetation, whichever exists; made once and shared</summary>
        public static TrackBiome DefaultBiome()
        {
            string path = PineBiomePath;
            var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(path);
            if (biome) return biome;
            EnsureFolder(BiomesFolder);
            biome = ScriptableObject.CreateInstance<TrackBiome>();

            void Rule(string name, string[] prefabs, Vector2 scale, float spacing, float density, float minBeyond, float maxSlope,
                float patchiness, bool sightlines, float bury = 0f, float slopeAffinity = 0f, float patchScale = 140f)
            {
                foreach (var prefabPath in prefabs)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    if (!prefab || !UsableAsTree(prefab)) continue;
                    biome.scatter.Add(new ScatterRule
                    {
                        name = $"{name} ({prefab.name})", prefab = prefab, scale = scale, spacing = spacing, density = density,
                        minBeyondBarrier = minBeyond, maxSlope = maxSlope, patchiness = patchiness, keepOutOfSightlines = sightlines,
                        bury = bury, slopeAffinity = slopeAffinity, patchScale = patchScale,
                        maxRock = bury > 0f ? 1f : 0.2f, // boulders belong on the rock; trees never
                    });
                }
            }
            const string pass = "Assets/_Game/Art/Drift/PassGenerated/Vegetation/";
            const string tea = "Assets/_Game/Art/Drift/TeaGenerated/Vegetation/";
            const string canyon = "Assets/_Game/Art/Drift/CanyonGenerated/Vegetation/";
            // forest in patches with clearings, spruces in smaller patches; trees up to a few m from the barrier, rocks further out in clusters, a third buried
            Rule("Pine", new[] { pass + "Pine0.prefab", pass + "Pine1.prefab", pass + "Pine2.prefab" },
                new Vector2(9f, 15f), 8f, 0.9f, 5f, 32f, 0.5f, true);
            Rule("Spruce", new[] { tea + "Spruce0.prefab", tea + "Spruce1.prefab" }, new Vector2(7f, 12f), 7f, 0.8f, 6f, 32f, 0.58f, true);
            Rule("Boulder", new[] { pass + "Boulder0.prefab", pass + "Boulder1.prefab", canyon + "Boulder2.prefab" },
                new Vector2(0.7f, 2f), 5f, 0.45f, 10f, 60f, 0.58f, false, bury: 0.3f, slopeAffinity: 0.75f, patchScale: 55f);

            biome.grassTexture = GrassTexture();
            AssetDatabase.CreateAsset(biome, path);
            AssetDatabase.SaveAssets();
            return biome;
        }

        // terrain tree system needs a renderer on the prefab root, or a LOD group
        static bool UsableAsTree(GameObject prefab) => prefab.GetComponent<LODGroup>() || prefab.GetComponent<MeshRenderer>();

        static Texture2D GrassTexture()
        {
            string path = $"{MaterialsFolder}/T_TrackGen_GrassBlades.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing) return existing;
            EnsureFolder(MaterialsFolder);
            const int size = 64;
            var pixels = new Color32[size * size];
            var random = new System.Random(5);
            for (int blade = 0; blade < 14; blade++)
            {
                float x0 = 4 + (float)random.NextDouble() * (size - 8);
                float lean = ((float)random.NextDouble() - 0.5f) * 14f;
                float height = size * (0.55f + 0.45f * (float)random.NextDouble());
                byte g = (byte)(170 + random.Next(70));
                for (int y = 0; y < height; y++)
                {
                    float t = y / height;
                    float half = 2.2f * (1f - t) + 0.3f;
                    float cx = x0 + lean * t * t;
                    for (int x = Mathf.FloorToInt(cx - half); x <= Mathf.CeilToInt(cx + half); x++)
                        if (x >= 0 && x < size) pixels[y * size + x] = new Color32((byte)(g * 0.75f), g, (byte)(g * 0.45f), 255);
                }
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.isReadable = true; // the land is built as the map loads: without it a build shows no grass
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static TerrainLayer PlaceholderLayer(int index)
        {
            string[] names = { "Grass", "Dirt", "Rock" };
            string path = $"{MaterialsFolder}/TL_TrackGen_{names[index]}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer) return layer;
            var texture = index switch
            {
                0 => NoiseTexture("T_TrackGen_Grass", new Color(0.24f, 0.42f, 0.16f), new Color(0.33f, 0.52f, 0.2f), 7),
                1 => NoiseTexture("T_TrackGen_Dirt", new Color(0.42f, 0.33f, 0.24f), new Color(0.55f, 0.45f, 0.33f), 23),
                _ => NoiseTexture("T_TrackGen_Rock", new Color(0.42f, 0.42f, 0.44f), new Color(0.6f, 0.6f, 0.6f), 41),
            };
            layer = new TerrainLayer { diffuseTexture = texture, tileSize = new Vector2(6f, 6f) };
            EnsureFolder(MaterialsFolder);
            AssetDatabase.CreateAsset(layer, path);
            AssetDatabase.SaveAssets();
            return layer;
        }

        static Material Lit(string name, Color color, Texture2D texture, Vector2 tiling, float smoothness, float metallic = 0f)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            EnsureFolder(MaterialsFolder);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            if (texture)
            {
                material.SetTexture("_BaseMap", texture);
                material.SetTexture("_MainTex", texture);
                material.SetTextureScale("_BaseMap", tiling);
                material.SetTextureScale("_MainTex", tiling);
            }
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            AssetDatabase.CreateAsset(material, path);
            AssetDatabase.SaveAssets();
            return material;
        }

        static Texture2D GridTexture() => SaveTexture(GridTexturePath, 256, (x, y, size) =>
        {
            bool major = x < 3 || y < 3;
            bool minor = x % (size / 4) < 2 || y % (size / 4) < 2;
            return major ? new Color32(220, 220, 220, 255) : minor ? new Color32(95, 98, 104, 255) : new Color32(70, 72, 76, 255);
        });

        static Texture2D KerbTexture() => SaveTexture($"{MaterialsFolder}/T_TrackGen_Kerb.png", 32, (x, y, size) =>
            y < size / 2 ? new Color32(200, 30, 30, 255) : new Color32(240, 240, 240, 255), FilterMode.Point);

        static Texture2D NoiseTexture(string name, Color a, Color b, int seed)
        {
            var random = new System.Random(seed);
            const int size = 128;
            var values = new float[size * size];
            for (int i = 0; i < values.Length; i++) values[i] = (float)random.NextDouble();
            return SaveTexture($"{MaterialsFolder}/{name}.png", size, (x, y, s) =>
            {
                float coarse = Mathf.PerlinNoise(x * 0.06f + seed, y * 0.06f);
                float t = Mathf.Clamp01(coarse * 0.7f + values[y * s + x] * 0.3f);
                return (Color32)Color.Lerp(a, b, t);
            });
        }

        static Texture2D SaveTexture(string path, int size, Func<int, int, int, Color32> pixel, FilterMode filter = FilterMode.Bilinear)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing) return existing;
            EnsureFolder(MaterialsFolder);
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = pixel(x, y, size);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            if (filter != FilterMode.Bilinear && AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.filterMode = filter;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}

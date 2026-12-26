using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen.EditorTools
{
    /// <summary>
    /// The generated maps' plants: leaf cards from one sheet (ArtSource/Flora draws the sheet and builds the models), one
    /// CarParty/Flora material per look. The prefabs the maps share (the race pines, Rize's trees, the city's) keep their place
    /// and their size, so nothing that plants them changes; themes take <see cref="Plant"/> and picture it with TreeLook.
    /// Colours are changed in <see cref="Looks"/>, then the menu run again.
    /// </summary>
    public static class FloraKit
    {
        const string Folder = "Assets/_Game/Art/Flora", Models = Folder + "/Models/", Materials = Folder + "/Materials/", Plants = Folder + "/Plants/";
        const string Mask = Folder + "/Textures/T_Flora_Mask.png", Normal = Folder + "/Textures/T_Flora_Normal.png";
        const string Pass = "Assets/_Game/Art/Drift/PassGenerated/Vegetation/", Tea = "Assets/_Game/Art/Drift/TeaGenerated/Vegetation/";

        // leaf in the light, leaf in the shade, bark, sway, flower
        static readonly Dictionary<string, (string light, string deep, string wood, float sway, string bloom)> Looks = new()
        {
            ["Fir"] = ("5F9840", "164730", "8E6446", 1f, "F08DB0"),
            ["FirDeep"] = ("558F48", "123F32", "80593F", 1f, "F08DB0"),
            ["Spruce"] = ("6A9E5A", "17483C", "886047", 1f, "F08DB0"),
            ["Broad"] = ("84BB3E", "245F2C", "94694A", 1f, "F08DB0"),
            ["BroadDeep"] = ("6CA83A", "1C552B", "86604A", 1f, "F08DB0"),
            ["City"] = ("7CB840", "22602E", "94694A", 1f, "F487B4"),
            ["Hedge"] = ("7DB840", "28682F", "7E5A3E", 0f, "F487B4"),
            ["Lawn"] = ("86C24A", "3E8433", "7E5A3E", 0f, "FFFFFF"),
            ["Tea"] = ("8CC63A", "2B7030", "6E4D35", 0f, "FFFFFF"),
            ["Jungle"] = ("76B834", "17552A", "8F6A48", 1f, "F0A040"),
            ["PalmJungle"] = ("6FB036", "1B5C2A", "94704C", 1f, "F0A040"),
            ["PalmShore"] = ("74A040", "235632", "8F6E4E", 1f, "F0A040"),
            ["ShrubShore"] = ("86A84C", "355F36", "7A5A3C", 0.5f, "F0A040"),
            ["Reed"] = ("A8BE4E", "4C7430", "6E4526", 0.6f, "F0A040"),
            ["Dry"] = ("C9B25A", "7E6A34", "7D6044", 0.5f, "F0A040"),
            ["Dead"] = ("B99A5C", "74583A", "86684C", 0.5f, "F0A040"),
            ["Straw"] = ("DCC068", "97783A", "7D6044", 0.5f, "F0A040"),
        };

        // prefabs the maps already share: the same asset, LODGroup and size, a new model inside
        static readonly (string prefab, string model, string look)[] Shared =
        {
            (Pass + "Pine0", "Fir_A", "Fir"), (Pass + "Pine1", "Fir_B", "FirDeep"), (Pass + "Pine2", "Fir_C", "Fir"),
            (Tea + "Spruce0", "Spruce_A", "Spruce"), (Tea + "Spruce1", "Spruce_B", "Spruce"),
            (Tea + "KitSpruceTall", "SpruceTall", "Spruce"), (Tea + "KitSpruceMid", "SpruceMid", "Fir"), (Tea + "KitSpruceYoung", "SpruceYoung", "Fir"),
            (Tea + "KitAlderA", "Alder_A", "Broad"), (Tea + "KitAlderB", "Alder_B", "BroadDeep"), (Tea + "KitChestnut", "Chestnut", "BroadDeep"),
            (Tea + "KitHazel", "Hazel", "Broad"), (Tea + "TeaRow", "TeaRow", "Tea"),
            (Folder + "/StreetTree_Round", "Street_Round", "City"), (Folder + "/StreetTree_Tall", "Street_Tall", "City"), (Folder + "/StreetTree_Umbrella", "Street_Umbrella", "City"),
            (Folder + "/Bush_Round", "Bush_Round", "City"), (Folder + "/Bush_Wide", "Bush_Wide", "City"), (Folder + "/Bush_Flowering", "Bush_Flowering", "City"),
        };

        // plants a theme pictures for itself (TreeLook)
        static readonly Dictionary<string, (string model, string look)> Own = new()
        {
            ["JunglePalm"] = ("Palm_C", "PalmJungle"), ["JunglePalmTall"] = ("Palm_B", "PalmJungle"), ["JungleKapok"] = ("Kapok", "Jungle"),
            ["JungleFern"] = ("Fern", "Jungle"), ["JungleReeds"] = ("Reeds", "Reed"), ["JungleGrass"] = ("TallGrass", "Jungle"),
            ["ShorePalm"] = ("Palm_A", "PalmShore"), ["ShorePalmTall"] = ("Palm_B", "PalmShore"), ["ShorePalmShort"] = ("Palm_C", "PalmShore"),
            ["ShoreShrub"] = ("Bush_Round", "ShrubShore"),
            ["DryScrub"] = ("DryScrub", "Dry"), ["DeadScrub"] = ("DeadScrub", "Dead"), ["DryBush"] = ("Bush_Wide", "Dry"), ["StrawTuft"] = ("StrawTuft", "Straw"),
        };

        // a theme's rules: the rule's old name -> its plant and how tall it is planted (m)
        static readonly (string biome, string pictures, bool turning, (string rule, string plant, float min, float max)[] rules)[] Themes =
        {
            ("Assets/_Game/CombatGen/Themes/Jungle/Biome_Jungle.asset", "Assets/_Game/CombatGen/Themes/Jungle/Trees", false, new[]
            {
                ("SpleefGreenhousePalm", "JunglePalm", 8f, 13f), ("CtfForestTree", "JungleKapok", 11f, 17f), ("StuntAquaPalm", "JunglePalmTall", 11f, 16f),
                ("SpleefGreenhouseFern", "JungleFern", 0.9f, 1.6f), ("NumberPondReeds", "JungleReeds", 1.5f, 2.5f), ("HauntTallGrass", "JungleGrass", 0.9f, 1.5f),
            }),
            ("Assets/_Game/CombatGen/Themes/Military/Biome_Military.asset", "Assets/_Game/CombatGen/Themes/Military/Trees", false, new[]
            {
                ("DryScrub", "DryScrub", 1f, 2f), ("DeadScrub", "DeadScrub", 0.8f, 1.5f), ("DryBush", "DryBush", 0.8f, 1.4f),
                ("StrawWeed", "StrawTuft", 0.7f, 1.2f), ("StrawTuft", "StrawTuft", 0.5f, 0.9f),
            }),
            ("Assets/_Game/TrackGen/Biomes/Biome_GulfNight.asset", "Assets/_Game/TrackGen/Biomes/GulfNight/Trees", true, new[]
            {
                ("Palm (tall)", "ShorePalmTall", 9.4f, 13.8f), ("Palm", "ShorePalm", 7.7f, 11.4f), ("Palm (short)", "ShorePalmShort", 6.6f, 9.8f), ("Shrub", "ShoreShrub", 0.9f, 1.7f),
            }),
            // the minefield's desert grows what the range does
            ("Assets/_Game/FrontGen/Themes/Biome_Front_Desert.asset", "Assets/_Game/CombatGen/Themes/Military/Trees", false, new[]
            {
                ("DryScrub", "DryScrub", 1f, 2f), ("DeadScrub", "DeadScrub", 0.8f, 1.5f),
            }),
        };

        // broad leaves among the meadow's pines, and bushes at the wood's edge
        static readonly (string prefab, Vector2 scale, float spacing, float density, float beyond, float patchiness)[] MeadowWoods =
        {
            ("KitChestnut", new(0.65f, 1f), 14f, 0.2f, 9f, 0.6f), ("KitAlderA", new(0.7f, 1f), 10f, 0.16f, 7f, 0.62f),
            ("KitAlderB", new(0.7f, 1.05f), 10f, 0.16f, 6f, 0.62f), ("KitHazel", new(0.4f, 0.75f), 8f, 0.12f, 4f, 0.6f),
        };

        [MenuItem("Car Party/Maps/Apply Flora")]
        public static void Apply()
        {
            Import();
            int looks = 0;
            foreach (string look in Looks.Keys) if (Look(look)) looks++;
            int swapped = Shared.Count(s => Swap(s.prefab + ".prefab", s.model, Look(s.look)));
            int own = Own.Keys.Count(k => Plant(k, true));
            int rules = Themes.Sum(t => Replant(t.biome, t.pictures, t.turning, t.rules));
            Meadow();
            AssetDatabase.SaveAssets();
            ScatterLods.Run();
            Debug.Log($"[Flora] {rules} theme rules. {looks} looks, {swapped} of {Shared.Length} shared plants, {own} of {Own.Count} theme plants.");
        }

        static int Replant(string biomePath, string pictures, bool turning, (string rule, string plant, float min, float max)[] rules)
        {
            var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(biomePath);
            if (!biome) return 0;
            int done = 0;
            var taken = new HashSet<ScatterRule>();
            foreach (var r in rules)
            {
                var rule = biome.scatter.FirstOrDefault(s => !taken.Contains(s) && s.name == r.rule) ?? biome.scatter.FirstOrDefault(s => !taken.Contains(s) && s.name == r.plant);
                if (rule == null) { Debug.LogWarning($"[Flora] {biome.name} has no rule {r.rule}."); continue; }
                taken.Add(rule);
                rule.prefab = Plant(r.plant);
                if (!r.rule.Contains("Palm (") && r.rule is not ("Palm" or "Shrub")) rule.name = r.plant;
                float height = ScatterPlanner.Footprint.Of(rule.prefab).height;
                rule.scale = new Vector2(r.min / height, r.max / height);
                done++;
            }
            TreeLook.Apply(biome, pictures, turning);
            EditorUtility.SetDirty(biome);
            return done;
        }

        static void Meadow()
        {
            var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(TrackGenMenu.MeadowBiomePath);
            var pine = biome ? biome.scatter.FirstOrDefault(r => r.name.StartsWith("Pine")) : null;
            if (pine == null) return;
            biome.scatter.RemoveAll(r => r.name.StartsWith("Leafy"));
            int at = 0;
            foreach (var wood in MeadowWoods)
            {
                var rule = JsonUtility.FromJson<ScatterRule>(JsonUtility.ToJson(pine));
                rule.name = $"Leafy ({wood.prefab})";
                rule.prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Tea}{wood.prefab}.prefab");
                (rule.scale, rule.spacing, rule.density, rule.minBeyondBarrier, rule.patchiness) = (wood.scale, wood.spacing, wood.density, wood.beyond, wood.patchiness);
                rule.patchScale = 140f;
                biome.scatter.Insert(at++, rule);
            }
            EditorUtility.SetDirty(biome);
        }

        /// <summary>A theme's plant, foot at the origin: one model, one material, no levels of its own.</summary>
        public static GameObject Plant(string name) => Plant(name, false);

        static GameObject Plant(string name, bool again)
        {
            string path = $"{Plants}{name}.prefab";
            var had = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (had && !again) return had;
            var (model, look) = Own[name];
            var mesh = Part(model, "Near");
            if (!mesh) return null;
            Directory.CreateDirectory(Plants);
            var go = new GameObject(name);
            try
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = Look(look);
                return PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>A model's mesh (Near, or its light copy Far).</summary>
        public static Mesh Part(string model, string part)
        {
            var mesh = AssetDatabase.LoadAllAssetsAtPath($"{Models}{model}.fbx").OfType<Mesh>().FirstOrDefault(m => m.name == part);
            if (!mesh) Debug.LogError($"[Flora] {model}.fbx has no {part}.");
            return mesh;
        }

        static bool Swap(string path, string model, Material material)
        {
            Mesh near = Part(model, "Near"), far = Part(model, "Far");
            if (!near || !far || !AssetDatabase.LoadAssetAtPath<GameObject>(path)) return false;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var group = root.GetComponent<LODGroup>();
                var lods = group ? group.GetLODs() : null;
                if (lods == null || lods.Length != 2) return false;
                for (int i = 0; i < 2; i++)
                {
                    var r = lods[i].renderers[0];
                    r.GetComponent<MeshFilter>().sharedMesh = i == 0 ? near : far;
                    r.sharedMaterials = new[] { material };
                    r.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    r.transform.localScale = Vector3.one;
                }
                group.RecalculateBounds();
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        public static Material Look(string name)
        {
            string path = $"{Materials}Flora_{name}.mat";
            var shader = Shader.Find("CarParty/Flora");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                Directory.CreateDirectory(Materials);
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            var look = Looks[name];
            m.shader = shader;
            m.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Mask));
            m.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Normal));
            m.SetColor("_BaseColor", Hex(look.light));
            m.SetColor("_DeepColor", Hex(look.deep));
            m.SetColor("_WoodColor", Hex(look.wood));
            m.SetColor("_BloomColor", Hex(look.bloom));
            m.SetFloat("_Sway", look.sway);
            m.SetFloat("_Backlight", 0.3f);
            m.renderQueue = -1;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;

        static void Import()
        {
            foreach (string path in new[] { Mask, Normal })
            {
                if (AssetImporter.GetAtPath(path) is not TextureImporter t) continue;
                t.textureType = path == Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                t.sRGBTexture = false;
                t.mipmapEnabled = true;
                t.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
                t.alphaIsTransparency = false;
                // far leaves keep their share of the crown instead of thinning to twigs
                t.mipMapsPreserveCoverage = path == Mask;
                t.alphaTestReferenceValue = 0.4f;
                t.wrapMode = TextureWrapMode.Clamp;
                t.anisoLevel = 4;
                t.maxTextureSize = 2048;
                t.textureCompression = TextureImporterCompression.CompressedHQ;
                if (EditorUtility.IsDirty(t) || t.importSettingsMissing) t.SaveAndReimport();
                else AssetDatabase.WriteImportSettingsIfDirty(path);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Models.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not ModelImporter m) continue;
                if (m.isReadable && m.materialImportMode == ModelImporterMaterialImportMode.None) continue;
                m.materialImportMode = ModelImporterMaterialImportMode.None;
                m.importAnimation = false;
                m.animationType = ModelImporterAnimationType.None;
                m.importNormals = ModelImporterNormals.Import;
                m.importTangents = ModelImporterTangents.None;
                m.importCameras = m.importLights = false;
                m.addCollider = false;
                // the city stretches hedges and scatters its grass from the vertices
                m.isReadable = true;
                m.SaveAndReimport();
            }
        }
    }
}

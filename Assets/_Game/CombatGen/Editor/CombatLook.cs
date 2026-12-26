using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.CombatGen.EditorTools
{
    /// <summary>The combat maps' ground in the race tracks' look (docs/ART_DIRECTION.md): drawn dirt, worn asphalt, land per theme.</summary>
    public static class CombatLook
    {
        const string Folder = "Assets/_Game/CombatGen/Materials/Ground";
        const string Styles = "Assets/_Game/CombatGen/Definitions/RoadStyles/RoadStyle_";
        const string Themes = "Assets/_Game/CombatGen/Themes/";

        sealed class Ground
        {
            public string key, style;
            public string earth, dark, packed, land, stone;             // the road, and the earth the land shares with its edge
            public string lush, dry, shade, rock, rockDark, flower;     // the land
            public Color straw = new(0.8f, 0.68f, 0.36f, 0f);          // the blades' own colour, alpha: how much of the ground's it replaces
            public float dryAmount, flowers, stones = 0.5f, cracks = 0.2f;
        }

        static readonly Ground[] Grounds =
        {
            new() { key = "Meadow", style = Styles + "Country.asset", earth = "86684A", dark = "664A32", packed = "9C7D5A", land = "735A3F", stone = "958877",
                lush = "4F8430", dry = "A39C58", shade = "32601F", rock = "A39C8F", rockDark = "5E5952", flower = "FFDB40", dryAmount = 0.35f, flowers = 0.6f },
            new() { key = "Summit", style = Styles + "Paved.asset", earth = "86694C", dark = "5E4832", packed = "A98D69", land = "6B5C47", stone = "9E9E9E",
                lush = "4C7E2E", dry = "948F5C", shade = "294C1F", rock = "9E9E9E", rockDark = "4F4F54", flower = "B88FEB", dryAmount = 0.5f, flowers = 0.15f },
            new() { key = "Jungle", style = Themes + "Jungle/RoadStyle_Jungle.asset", earth = "74503A", dark = "523725", packed = "8A654A", land = "5F4431", stone = "857B6C",
                lush = "3C7A30", dry = "7F9244", shade = "1F5024", rock = "7E8674", rockDark = "3E4A3A", flower = "F2703D", dryAmount = 0.3f, flowers = 0.12f, stones = 0.35f },
            new() { key = "Military", style = Themes + "Military/RoadStyle_Military.asset", earth = "AD8658", dark = "8C693F", packed = "C2A071", land = "B8935F", stone = "A58C6E",
                lush = "CDAC74", dry = "D9BF8C", shade = "B8935C", rock = "A87850", rockDark = "744C35", flower = "CDAC74", dryAmount = 0.6f, flowers = 0f, stones = 0.6f,
                straw = new Color(0.8f, 0.67f, 0.33f, 0.9f) },
        };

        [MenuItem("Car Party/Combat Track Generator/Apply Ground Look")]
        public static void Apply()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/CombatGen/Materials", "Ground");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (var g in Grounds) Lay(g);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        static void Lay(Ground g)
        {
            var style = AssetDatabase.LoadAssetAtPath<CombatRoadStyle>(g.style);
            string scenePath = $"Assets/_Game/Scenes/Maps/Map_Combat_Gen_{g.key}.unity";
            if (!style) return;
            style.dirt = Dirt(g, "Dirt", 0);
            style.shoulder = Dirt(g, "Shoulder", 1);
            style.seam = Dirt(g, "Seam", 2);
            style.asphalt = Asphalt(g, style.asphalt);
            EditorUtility.SetDirty(style);

            var land = Land(g);
            var grass = GrassKit.For($"Combat_{g.key}", land, g.straw);
            var dressing = TracksideKit.For($"Combat_{g.key}");
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var generator in root.GetComponentsInChildren<CombatTrackGenerator>(true))
                {
                    var so = new SerializedObject(generator);
                    var slot = so.FindProperty("terrainMaterial");
                    if (slot.objectReferenceValue == land && System.Linq.Enumerable.SequenceEqual(generator.GrassTufts, grass) && generator.Dressing == dressing) continue;
                    generator.GrassTufts = grass;
                    generator.Dressing = dressing;
                    so.Update();
                    slot.objectReferenceValue = land;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scene);
                }
            if (scene.isDirty) EditorSceneManager.SaveScene(scene);
        }

        static Material Dirt(Ground g, string part, int kind) => Make($"M_{g.key}_{part}", "CarParty/Combat Dirt", null, m =>
        {
            m.SetColor("_Earth", C(g.earth));
            m.SetColor("_EarthDark", C(g.dark));
            m.SetColor("_Packed", C(g.packed));
            m.SetColor("_DirtColor", C(g.land));
            m.SetColor("_RockColor", C(g.stone));
            m.SetFloat("_Stones", g.stones);
            m.SetFloat("_Shoulder", kind == 1 ? 1f : 0f);
            m.SetFloat("_Seam", kind == 2 ? 1f : 0f);
            m.SetFloat("_SrcBlend", kind == 2 ? (float)UnityEngine.Rendering.BlendMode.SrcAlpha : 1f);
            m.SetFloat("_DstBlend", kind == 2 ? (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : 0f);
            m.SetFloat("_ZWrite", kind == 2 ? 0f : 1f);
            m.SetOverrideTag("RenderType", kind == 2 ? "Transparent" : "Opaque");
            m.renderQueue = kind == 2 ? (int)UnityEngine.Rendering.RenderQueue.Transparent - 50 : -1;
            m.SetShaderPassEnabled("DepthOnly", kind != 2);
            m.SetShaderPassEnabled("DepthNormals", kind != 2);
        });

        // from the style's own worn asphalt, so its lines, patches and wear stay as they were set
        static Material Asphalt(Ground g, Material from) => Make($"M_{g.key}_Asphalt", "CarParty/Worn Road", from, m =>
        {
            m.SetFloat("_Drawn", 1f);
            m.SetColor("_DirtColor", C(g.land));
            m.SetFloat("_Cracks", g.cracks);
            m.SetFloat("_CrackWidth", 0.035f);
            m.SetFloat("_Fade", 0.15f);
        });

        static Material Land(Ground g) => Make($"M_{g.key}_Land", "CarParty/Race Terrain", null, m =>
        {
            m.SetColor("_GrassLush", C(g.lush));
            m.SetColor("_GrassDry", C(g.dry));
            m.SetColor("_GrassDark", C(g.shade));
            m.SetColor("_DirtColor", C(g.land));
            m.SetColor("_RockColor", C(g.rock));
            m.SetColor("_RockDark", C(g.rockDark));
            m.SetColor("_FlowerColor", C(g.flower));
            m.SetFloat("_DryAmount", g.dryAmount);
            m.SetFloat("_Flowers", g.flowers);
            m.SetFloat("_Snow", 0f);
        });

        static Material Make(string name, string shaderName, Material from, System.Action<Material> set)
        {
            string path = $"{Folder}/{name}.mat";
            var shader = Shader.Find(shaderName);
            if (!shader)
            {
                Debug.LogError($"[CarParty] shader {shaderName} is missing, {name} not made");
                return from;
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = from && from.shader == shader ? new Material(from) : new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            set(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Color C(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var colour) ? colour : Color.magenta;
    }
}

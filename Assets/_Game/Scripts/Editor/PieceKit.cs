using System.Collections.Generic;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>What the kits of Blender-made maps share: paints, the model's import, the look in Resources.</summary>
    static class PieceKit
    {
        public static Material Paint(string path, Color colour, float smoothness, float metallic = 0f, int ground = 0, float groundAmount = 1f, bool laid = true)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("CarParty/Map Painted")), path);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Ground", ground);
            m.SetFloat("_GroundDrift", 0f);
            m.SetFloat("_GroundAmount", groundAmount);
            Surface(m, laid);
            EditorUtility.SetDirty(m);
            return m;
        }

        // what a paint's name says it is made of; not here (glass, lamps, skin, leaves, ice, dark gaps): a plain colour
        static readonly (MapPaint.Kind kind, float strength, string[] names)[] Made =
        {
            (MapPaint.Kind.Grain, 0.85f, new[] { "Timber", "Wood", "Sawn", "Deck", "Pale", "Walnut" }),
            (MapPaint.Kind.Brushed, 0.6f, new[] { "Steel", "Iron", "Brass", "Truss", "Bare", "Copper", "Silver", "Bronze", "Chrome" }),
            (MapPaint.Kind.Rust, 0.9f, new[] { "Rust" }),
            (MapPaint.Kind.Weave, 0.7f, new[] { "Cloth", "ClothWhite", "ClothBlue", "Rope" }),
            (MapPaint.Kind.Granite, 0.7f, new[] { "Granite", "GraniteDark", "GranitePale" }),
            (MapPaint.Kind.Straw, 0.95f, new[] { "Straw" }),
            (MapPaint.Kind.Bark, 0.95f, new[] { "Bark" }),
            (MapPaint.Kind.Plaster, 0.7f, new[] { "Slate", "Cream", "Slab", "Clay", "Sand", "Roof", "Soil", "Earth", "Floor", "Inlay" }),
            (MapPaint.Kind.Worn, 0.85f, new[] { "White", "Red", "Yellow", "Blue", "Green", "Orange", "Purple", "Pink", "Navy", "Black", "Paint", "Brand", "Hull", "Rail" }),
            (MapPaint.Kind.Paint, 0.7f, new[] { "Rubber", "Tyre", "Pad", "Band", "Frame", "Panel" }),
        };

        /// <summary>Every kit again: after the models are made anew, or what a paint is made of changes. (Command line too: -executeMethod)</summary>
        [MenuItem("Car Party/Maps/Build All Kits")]
        public static void BuildAll()
        {
            DerbyKit.Build();
            HuntKit.Build();
            ValetKit.Build();
            PropKit.Build();
            CurlingKit.Build();
            LavaKit.Build();
            BowlingKit.Build();
            PodiumKit.Build();
            PrizeWheelKit.Build();
            // built by TrackGen, which doesn't know this class
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game/Art/PitSections" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m.shader.name != MapPaint.ShaderName) continue;
                Surface(m, false);
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
        }

        static readonly string[] Kept = { "/Valet/", "/Curling/", "/Bowling/", "/Podium/", "/PrizeWheel/" };

        static readonly string[] Walls = { "Concrete", "Stone", "Trim", "Plaster", "Brick", "Cream" };
        static readonly string[] Outdoors = { "/Derby/", "/NightHunt/", "/PartyProps/", "/PitSections/", "/Valet/" };

        const string Own = "OwnDetail";

        /// <summary>Its detail was chosen here, not by the whole name (MapPaintUpkeep leaves it be).</summary>
        public static bool Styled(Material m) => m.GetTag(Own, false) == "1";

        /// <summary>The detail map its paint's name says. <paramref name="laid"/>: the model has UV0 along its pieces (shape_kit's export).</summary>
        public static void Surface(Material m, bool laid)
        {
            string name = m.name.Substring(m.name.LastIndexOf('_') + 1).TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            var found = System.Array.Find(Made, made => System.Array.IndexOf(made.names, name) >= 0);
            float ground = m.GetFloat("_Ground");
            // walls out in the rain
            string at = AssetDatabase.GetAssetPath(m);
            if (System.Array.IndexOf(Walls, name) >= 0 && System.Array.Exists(Outdoors, folder => at.Contains(folder))) m.SetFloat("_Runs", 0.4f);
            if (found.names == null || ground > 0f)
            {
                m.SetTexture("_DetailMap", null);
                m.SetTexture("_DetailNormal", null);
                m.SetFloat("_DetailStrength", 0f);
                m.SetFloat("_DetailUV", 0f);
                return;
            }
            // new and indoors: its paint hasn't chipped
            if (found.kind == MapPaint.Kind.Worn && System.Array.Exists(Kept, folder => at.Contains(folder))) found = (MapPaint.Kind.Paint, 0.7f, null);
            MapPaint.Style(m, found.kind);
            m.SetFloat("_DetailStrength", found.strength);
            m.SetFloat("_DetailUV", laid && (found.kind is MapPaint.Kind.Grain or MapPaint.Kind.Brushed or MapPaint.Kind.Straw or MapPaint.Kind.Bark) ? 1f : 0f);
            m.SetOverrideTag(Own, "1");
        }

        public static void Import(string model, Dictionary<string, Material> paints)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(model);
            importer.bakeAxisConversion = false; // the export has already turned the meshes
            importer.isReadable = true;          // joined into one mesh a paint as the map is built
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = importer.importLights = false;
            importer.generateSecondaryUV = false;
            foreach (var (name, material) in paints) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
            importer.SaveAndReimport();
        }

        public static T Look<T>(string model) where T : PieceLook
        {
            string path = $"Assets/_Game/Resources/{typeof(T).Name}.asset";
            var look = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!look) AssetDatabase.CreateAsset(look = ScriptableObject.CreateInstance<T>(), path);
            look.model = AssetDatabase.LoadAssetAtPath<GameObject>(model);
            EditorUtility.SetDirty(look);
            return look;
        }
    }
}

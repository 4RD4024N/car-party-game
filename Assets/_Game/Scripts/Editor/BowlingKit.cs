using System.Collections.Generic;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Car bowling's paints, its model's import and Resources/BowlingLook. Run again after the model is made anew.</summary>
    public static class BowlingKit
    {
        const string Folder = "Assets/_Game/Art/Bowling/";
        const string Model = Folder + "Bowling.fbx";
        const string Look = "Assets/_Game/Resources/BowlingLook.asset";

        [MenuItem("Car Party/Maps/Build Bowling Kit")]
        public static void Build()
        {
            var paints = new Dictionary<string, Material>
            {
                ["BW_Wood1"] = Paint("Wood1", new Color(0.86f, 0.62f, 0.36f), 0f, 0.62f),
                ["BW_Wood2"] = Paint("Wood2", new Color(0.8f, 0.55f, 0.3f), 0f, 0.62f),
                ["BW_Wood3"] = Paint("Wood3", new Color(0.9f, 0.68f, 0.42f), 0f, 0.62f),
                ["BW_Pale1"] = Paint("Pale1", new Color(0.93f, 0.76f, 0.52f), 0f, 0.5f),
                ["BW_Pale2"] = Paint("Pale2", new Color(0.88f, 0.69f, 0.44f), 0f, 0.5f),
                ["BW_Walnut"] = Paint("Walnut", new Color(0.36f, 0.2f, 0.11f), 0f, 0.5f),
                ["BW_Steel"] = Paint("Steel", new Color(0.55f, 0.58f, 0.63f), 0.35f, 0.5f),
                ["BW_Dark"] = Paint("Dark", new Color(0.13f, 0.135f, 0.16f), 0f, 0.2f),
                ["BW_Navy"] = Paint("Navy", new Color(0.13f, 0.21f, 0.42f), 0f, 0.4f),
                ["BW_Red"] = Paint("Red", new Color(0.79f, 0.16f, 0.16f), 0f, 0.42f),
                ["BW_Cream"] = Paint("Cream", new Color(0.94f, 0.9f, 0.79f), 0f, 0.35f),
                ["BW_White"] = Paint("White", new Color(0.95f, 0.94f, 0.9f), 0f, 0.7f),
                ["BW_Yellow"] = Paint("Yellow", new Color(1f, 0.78f, 0.12f), 0f, 0.4f),
                ["BW_Bulb"] = Paint("Bulb", new Color(1f, 0.9f, 0.68f), 0f, 0.5f, glow: 1.6f),
                ["BW_Ball1"] = Paint("Ball1", new Color(0.12f, 0.3f, 0.78f), 0f, 0.85f),
                ["BW_Ball2"] = Paint("Ball2", new Color(0.78f, 0.15f, 0.24f), 0f, 0.85f),
                ["BW_Ball3"] = Paint("Ball3", new Color(0.12f, 0.55f, 0.36f), 0f, 0.85f),
            };

            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            importer.bakeAxisConversion = false; // the export has already turned the meshes
            importer.isReadable = true; // the lanes are joined into one mesh a paint as the alley is built
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = importer.importLights = false;
            importer.generateSecondaryUV = false;
            foreach (var (name, material) in paints) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
            importer.SaveAndReimport();

            var look = AssetDatabase.LoadAssetAtPath<BowlingLook>(Look);
            if (!look) AssetDatabase.CreateAsset(look = ScriptableObject.CreateInstance<BowlingLook>(), Look);
            look.model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            EditorUtility.SetDirty(look);
            AssetDatabase.SaveAssets();
        }

        static Material Paint(string name, Color colour, float metallic, float smoothness, float glow = 0f)
        {
            string path = $"{Folder}Bowling_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("CarParty/Map Painted")), path);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_DetailStrength", 0f);
            m.SetColor("_EmissionColor", colour * glow);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

using System.Collections.Generic;
using CarParty.UI;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>The podium's paints, its model's import and Resources/PodiumLook. Run again after the model is made anew.</summary>
    public static class PodiumKit
    {
        const string Folder = "Assets/_Game/Art/Podium/";
        const string Model = Folder + "Podium.fbx";
        const string Look = "Assets/_Game/Resources/PodiumLook.asset";

        [MenuItem("Car Party/Maps/Build Podium Kit")]
        public static void Build()
        {
            var paints = new Dictionary<string, Material>
            {
                ["PD_Asphalt"] = Paint("Asphalt", new Color(0.27f, 0.3f, 0.34f), 0f, 0.2f, ground: 1),
                ["PD_Floor"] = Paint("Floor", new Color(0.8f, 0.77f, 0.69f), 0f, 0.35f),
                ["PD_White"] = Paint("White", new Color(0.92f, 0.91f, 0.87f), 0f, 0.4f),
                ["PD_Red"] = Paint("Red", new Color(0.8f, 0.15f, 0.13f), 0f, 0.45f),
                ["PD_Navy"] = Paint("Navy", new Color(0.1f, 0.14f, 0.23f), 0f, 0.5f),
                ["PD_Dark"] = Paint("Dark", new Color(0.14f, 0.145f, 0.155f), 0f, 0.3f),
                ["PD_Steel"] = Paint("Steel", new Color(0.62f, 0.64f, 0.67f), 0.75f, 0.6f),
                ["PD_Gold"] = Paint("Gold", new Color(1f, 0.74f, 0.26f), 0.85f, 0.78f),
                ["PD_GoldDeep"] = Paint("GoldDeep", new Color(0.66f, 0.45f, 0.14f), 0.85f, 0.6f),
                ["PD_Silver"] = Paint("Silver", new Color(0.82f, 0.85f, 0.9f), 0.8f, 0.7f),
                ["PD_Bronze"] = Paint("Bronze", new Color(0.82f, 0.48f, 0.26f), 0.8f, 0.66f),
                ["PD_Leaf"] = Paint("Leaf", new Color(1f, 0.72f, 0.25f), 0.6f, 0.6f),
                // PodiumStage puts the winner's own colour and the lights in place of these
                ["PD_Winner"] = Paint("Winner", new Color(0.2f, 0.5f, 0.95f), 0f, 0.35f),
                ["PD_Glow"] = Paint("Glow", Color.white, 0f, 0.4f),
                ["PD_WinnerGlow"] = Paint("WinnerGlow", new Color(0.2f, 0.5f, 0.95f), 0f, 0.4f),
            };

            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            importer.bakeAxisConversion = false; // the export has already turned the meshes
            importer.isReadable = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = importer.importLights = false;
            importer.generateSecondaryUV = false;
            foreach (var (name, material) in paints) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
            importer.SaveAndReimport();

            var look = AssetDatabase.LoadAssetAtPath<PodiumLook>(Look);
            if (!look) AssetDatabase.CreateAsset(look = ScriptableObject.CreateInstance<PodiumLook>(), Look);
            look.model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            EditorUtility.SetDirty(look);
            AssetDatabase.SaveAssets();
        }

        static Material Paint(string name, Color colour, float metallic, float smoothness, float ground = 0f)
        {
            string path = $"{Folder}Podium_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("CarParty/Map Painted")), path);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Ground", ground);
            m.SetFloat("_DetailStrength", ground > 0f ? 0.5f : 0f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

using System.Collections.Generic;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>The prize wheel's paints, its model's import and Resources/PrizeWheelLook. Run again after the model is made anew.</summary>
    public static class PrizeWheelKit
    {
        const string Folder = "Assets/_Game/Art/PrizeWheel/";
        const string Model = Folder + "PrizeWheel.fbx";
        const string WordFont = "Assets/_Game/UI/Fonts/SairaStencilOne-Regular.ttf";
        const string Look = "Assets/_Game/Resources/PrizeWheelLook.asset";
        const string Library = "Assets/_Game/Art/CarKit/CarModelLibrary.asset";

        [MenuItem("Car Party/Maps/Build Prize Wheel Kit")]
        public static void Build()
        {
            var paints = new Dictionary<string, Material>
            {
                ["PW_Rubber"] = Paint("Rubber", new Color(0.115f, 0.115f, 0.12f), 0f, 0.36f),
                ["PW_Band"] = Paint("Band", new Color(0.93f, 0.72f, 0.12f), 0f, 0.45f),
                ["PW_Steel"] = Paint("Steel", new Color(0.62f, 0.64f, 0.66f), 0.75f, 0.6f),
                ["PW_Chrome"] = Paint("Chrome", new Color(0.86f, 0.87f, 0.88f), 0.9f, 0.86f),
                ["PW_Frame"] = Paint("Frame", new Color(0.74f, 0.13f, 0.1f), 0f, 0.62f),
                ["PW_Dark"] = Paint("Dark", new Color(0.16f, 0.17f, 0.19f), 0f, 0.45f),
                ["PW_White"] = Paint("White", new Color(0.92f, 0.9f, 0.85f), 0f, 0.55f),
                ["PW_Pad"] = Paint("Pad", Color.white, 0f, 0.42f),
                ["PW_Lamp"] = Paint("Lamp", new Color(1f, 0.55f, 0.08f), 0f, 0.8f),
                ["PW_Panel"] = Paint("Panel", new Color(0.07f, 0.075f, 0.085f), 0f, 0.35f),
            };

            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            importer.bakeAxisConversion = false; // the export has already turned the meshes
            importer.isReadable = true; // the spokes are joined into one mesh
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = importer.importLights = false;
            importer.generateSecondaryUV = false;
            foreach (var (name, material) in paints) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
            importer.SaveAndReimport();

            string path = Folder + "PrizeWheel_Enamel.mat";
            var enamel = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!enamel) AssetDatabase.CreateAsset(enamel = new Material(Shader.Find("CarParty/Race Gate")), path);
            enamel.SetFloat("_Smoothness", 0.78f);
            enamel.SetFloat("_Glow", 0.7f);
            EditorUtility.SetDirty(enamel);

            var look = AssetDatabase.LoadAssetAtPath<PrizeWheelLook>(Look);
            if (!look) AssetDatabase.CreateAsset(look = ScriptableObject.CreateInstance<PrizeWheelLook>(), Look);
            look.model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            look.enamel = enamel;
            look.cars = AssetDatabase.LoadAssetAtPath<Cars.CarModelLibrary>(Library);
            look.wordFont = AssetDatabase.LoadAssetAtPath<Font>(WordFont);
            path = Folder + "PrizeWheel_Word.mat";
            look.word = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!look.word) AssetDatabase.CreateAsset(look.word = new Material(RaceGateLook.Instance.text), path);
            look.word.mainTexture = look.wordFont.material.mainTexture;
            EditorUtility.SetDirty(look.word);
            EditorUtility.SetDirty(look);
            AssetDatabase.SaveAssets();
        }

        static Material Paint(string name, Color colour, float metallic, float smoothness)
        {
            string path = $"{Folder}PrizeWheel_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("CarParty/Map Painted")), path);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_DetailStrength", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

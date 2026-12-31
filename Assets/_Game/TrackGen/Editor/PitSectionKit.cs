using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CarParty.TrackGen.EditorTools
{
    /// <summary>The pit sections' paints, their model's import and Resources/PitSections. Run again after the model is made anew.</summary>
    public static class PitSectionKit
    {
        const string Folder = "Assets/_Game/Art/PitSections/";
        const string Model = Folder + "PitSections.fbx";
        const string Look = "Assets/_Game/Resources/PitSections.asset";

        [MenuItem("Car Party/Maps/Build Pit Sections")]
        public static void Build()
        {
            var paints = new Dictionary<string, Material>
            {
                ["PS_Concrete"] = Paint("Concrete", new Color(0.74f, 0.73f, 0.69f), 0f, 0.2f, ground: 8),
                ["PS_Red"] = Paint("Red", new Color(0.8f, 0.17f, 0.15f), 0f, 0.4f),
                ["PS_White"] = Paint("White", new Color(0.9f, 0.89f, 0.85f), 0f, 0.4f),
                ["PS_Dark"] = Paint("Dark", new Color(0.16f, 0.165f, 0.175f), 0f, 0.25f),
                ["PS_Steel"] = Paint("Steel", new Color(0.5f, 0.51f, 0.53f), 0.25f, 0.4f),
                ["PS_Yellow"] = Paint("Yellow", new Color(0.96f, 0.76f, 0.14f), 0f, 0.4f),
                ["PS_Navy"] = Paint("Navy", new Color(0.12f, 0.17f, 0.27f), 0f, 0.45f),
                // LobbyTireBay puts its own in place of this one, in the colour of the tyres that are on
                ["PS_State"] = Paint("State", new Color(1f, 0.78f, 0.12f), 0f, 0.4f),
            };

            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            importer.bakeAxisConversion = false; // the export has already turned the meshes
            importer.isReadable = true;          // bent along each pit while the track is built
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = importer.importLights = false;
            importer.generateSecondaryUV = false;
            foreach (var (name, material) in paints) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
            importer.SaveAndReimport();

            var look = AssetDatabase.LoadAssetAtPath<PitSections>(Look);
            if (!look) AssetDatabase.CreateAsset(look = ScriptableObject.CreateInstance<PitSections>(), Look);
            look.model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            EditorUtility.SetDirty(look);
            AssetDatabase.SaveAssets();
        }

        static Material Paint(string name, Color colour, float metallic, float smoothness, float ground = 0f)
        {
            string path = $"{Folder}PitSections_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                AssetDatabase.CreateAsset(m = new Material(Shader.Find("CarParty/Map Painted")), path);
                m.SetFloat("_DetailStrength", 0f); // Car Party/Maps/Build All Kits gives them their detail
            }
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Ground", ground);
            m.SetFloat("_GroundDrift", 0f); // the drifts are drawn for a yard: on a wall they are blotches
            m.SetFloat("_GroundAmount", 0.4f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

using System.Collections.Generic;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>What the kits of Blender-made maps share: paints, the model's import, the look in Resources.</summary>
    static class PieceKit
    {
        public static Material Paint(string path, Color colour, float smoothness, float metallic = 0f, int ground = 0, float groundAmount = 1f)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("CarParty/Map Painted")), path);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_DetailStrength", 0f);
            m.SetFloat("_Ground", ground);
            m.SetFloat("_GroundDrift", 0f);
            m.SetFloat("_GroundAmount", groundAmount);
            EditorUtility.SetDirty(m);
            return m;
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

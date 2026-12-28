using System;
using System.IO;
using CarParty.Fx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Packs LandLook's and RoadLook's texture sets into the array every map shader reads (GroundSets, MapSets.hlsl). Run it again after a set changes.</summary>
    public static class GroundSetsBuilder
    {
        // with SurfaceSetup's arrays: .gitattributes keeps this folder's binary assets in LFS
        const string Built = "Assets/_Game/Art/Surfaces/_Built", Library = "Assets/_Game/Art/Surfaces/Resources/" + GroundSets.ResourceName + ".asset";
        const int Size = 1024;

        // the editor draws maps outside play mode too, and loses globals when scripts reload
        [InitializeOnLoadMethod]
        static void Watch()
        {
            EditorApplication.delayCall += GroundSets.Bind;
            EditorSceneManager.sceneOpened += (scene, _) =>
            {
                GroundSets.Bind();
                GroundTones.Use(scene.name);
            };
        }

        [MenuItem("Car Party/Roads/Pack Ground Sets")]
        public static void Build()
        {
            var kinds = (GroundSets.Kind[])Enum.GetValues(typeof(GroundSets.Kind));
            int count = kinds.Length - 1;
            Texture2DArray albedo = null, normal = null;
            var table = new Vector4[count];
            for (int i = 0; i < count; i++)
            {
                var (file, set) = LandLook.SetOf(((GroundSets.Kind)i).ToString());
                table[i] = set;
                Lay(ref albedo, file + "_Albedo.png", i, count, TextureFormat.BC7, false);
                Lay(ref normal, file + "_Normal.png", i, count, TextureFormat.BC5, true);
            }
            albedo = Save(albedo, Built + "/GroundSetAlbedo.asset");
            normal = Save(normal, Built + "/GroundSetNormal.asset");
            var library = AssetDatabase.LoadAssetAtPath<GroundSets>(Library);
            if (!library)
            {
                library = ScriptableObject.CreateInstance<GroundSets>();
                AssetDatabase.CreateAsset(library, Library);
            }
            library.Set(albedo, normal, table);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            GroundSets.Bind();
            Debug.Log($"[GroundSets] {count} sets packed at {Size}");
        }

        static void Lay(ref Texture2DArray array, string path, int slice, int count, TextureFormat format, bool linear)
        {
            var full = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear);
            full.LoadImage(File.ReadAllBytes(path));
            int mip = 0;
            while (full.width >> mip > Size) mip++;
            var small = new Texture2D(Size, Size, TextureFormat.RGBA32, true, linear);
            small.SetPixels(full.GetPixels(mip), 0);
            small.Apply(true);
            EditorUtility.CompressTexture(small, format, TextureCompressionQuality.Best);
            if (!array) array = new Texture2DArray(Size, Size, count, format, small.mipmapCount, linear) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 12 };
            for (int m = 0; m < small.mipmapCount; m++) array.SetPixelData(small.GetPixelData<byte>(m), m, slice);
            UnityEngine.Object.DestroyImmediate(full);
            UnityEngine.Object.DestroyImmediate(small);
        }

        static Texture2DArray Save(Texture2DArray made, string path)
        {
            made.name = Path.GetFileNameWithoutExtension(path);
            made.Apply(false, true);
            var there = AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
            if (!there)
            {
                AssetDatabase.CreateAsset(made, path);
                return made;
            }
            EditorUtility.CopySerialized(made, there);
            EditorUtility.SetDirty(there);
            return there;
        }
    }
}

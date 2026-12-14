using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    // Mesh LOD copies of the car models for the parked cars (CarLodTable); remade whenever the library's meshes change
    public static partial class PrototypeBuilder
    {
        const string CarLodPath = Root + "/Resources/" + CarLodTable.ResourceName + ".asset";
        // levels below the model; each about half the triangles of the one before
        const int CarLodLevels = 4;
        const int CarLodsVersion = 1;

        static List<Mesh> CarLodSources(CarModelLibrary library)
        {
            var meshes = new List<Mesh>();
            for (int i = 0; i < library.Count; i++)
            {
                var model = library[i].model;
                if (!model) continue;
                foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh && !meshes.Contains(filter.sharedMesh)) meshes.Add(filter.sharedMesh);
            }
            return meshes;
        }

        static string CarLodStamp(List<Mesh> meshes) =>
            "v" + CarLodsVersion + "|" + Hash128.Compute(string.Join(";", meshes.Select(m =>
                AssetDatabase.GetAssetPath(m) + ":" + m.name + ":" + m.vertexCount + ":" + m.GetIndexCount(0)))).ToString();

        [MenuItem("Car Party/Cars/Rebuild Parked Car LODs")]
        public static void BuildCarLods() => BuildCarLods(force: true);

        public static void BuildCarLodsIfOutOfDate() => BuildCarLods(force: false);

        static void BuildCarLods(bool force)
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>(CarLibraryPath);
            if (!library) return;
            var sources = CarLodSources(library);
            string stamp = CarLodStamp(sources);
            var table = AssetDatabase.LoadAssetAtPath<CarLodTable>(CarLodPath);
            if (!force && table && table.stamp == stamp) return;
            if (!table)
            {
                table = ScriptableObject.CreateInstance<CarLodTable>();
                AssetDatabase.CreateAsset(table, CarLodPath);
            }
            foreach (var old in AssetDatabase.LoadAllAssetsAtPath(CarLodPath))
                if (old is Mesh) Object.DestroyImmediate(old, true);
            var kept = new List<Mesh>();
            var lods = new List<Mesh>();
            foreach (var source in sources)
            {
                var copy = Object.Instantiate(source);
                copy.name = source.name;
                MeshLodUtility.GenerateMeshLods(copy, CarLodLevels);
                AssetDatabase.AddObjectToAsset(copy, table);
                kept.Add(source);
                lods.Add(copy);
            }
            table.sources = kept.ToArray();
            table.lods = lods.ToArray();
            table.stamp = stamp;
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CarParty] Parked car LODs: {lods.Count} meshes, {CarLodLevels} levels each.");
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Copies of the car models' meshes with Mesh LOD levels (made by the editor upkeep, PrototypeBuilder.CarLods.cs),
    /// for cars that only stand about: the parking lots' parked cars. Driven cars keep their own meshes (damage and
    /// breakaway rewrite their triangles).</summary>
    public sealed class CarLodTable : ScriptableObject
    {
        public const string ResourceName = "CarLods";

        public string stamp;
        public Mesh[] sources = System.Array.Empty<Mesh>();
        public Mesh[] lods = System.Array.Empty<Mesh>();

        static CarLodTable loaded;
        static bool tried;
        static readonly Dictionary<Mesh, Mesh> ByMesh = new();
        static readonly Dictionary<(string, int), Mesh> ByName = new();

        static bool Ready()
        {
            if (tried) return loaded;
            tried = true;
            loaded = Resources.Load<CarLodTable>(ResourceName);
            if (!loaded) return false;
            for (int i = 0; i < loaded.sources.Length && i < loaded.lods.Length; i++)
            {
                var source = loaded.sources[i];
                var lod = loaded.lods[i];
                if (!source || !lod) continue;
                ByMesh[source] = lod;
                ByName[(source.name, source.vertexCount)] = lod;
            }
            return true;
        }

        /// <summary>Puts the LOD copies on every mesh under the root that has one; returns how many it swapped.</summary>
        public static int Apply(Transform root)
        {
            if (!root || !Ready()) return 0;
            int swapped = 0;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                if (!ByMesh.TryGetValue(mesh, out var lod) && !ByName.TryGetValue((mesh.name, mesh.vertexCount), out lod)) continue;
                filter.sharedMesh = lod;
                swapped++;
            }
            return swapped;
        }
    }
}

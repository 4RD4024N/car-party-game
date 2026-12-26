using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>The solid heart of each big model (a house, a tower): a box nothing can be seen through, for <see cref="MapCulling"/>.
    /// Made by MapOccluderBaker from the models' own triangles; a model not in it simply hides nothing.</summary>
    public sealed class MapOccluders : ScriptableObject
    {
        public const string ResourceName = "MapOccluders";

        public string stamp;
        public string[] keys = Array.Empty<string>();
        public Bounds[] boxes = Array.Empty<Bounds>();

        Dictionary<string, Bounds> byKey;

        /// <summary>By what it is, not by reference: the table must not hold every map's models in memory.</summary>
        public static string KeyOf(Mesh mesh)
        {
            var size = mesh.bounds.size;
            return $"{mesh.name}|{mesh.vertexCount}|{Mathf.RoundToInt(size.x * 50f)},{Mathf.RoundToInt(size.y * 50f)},{Mathf.RoundToInt(size.z * 50f)}";
        }

        public bool TryGet(Mesh mesh, out Bounds box)
        {
            if (byKey == null)
            {
                byKey = new Dictionary<string, Bounds>();
                for (int i = 0; i < keys.Length && i < boxes.Length; i++) byKey[keys[i]] = boxes[i];
            }
            return byKey.TryGetValue(KeyOf(mesh), out box);
        }
    }
}

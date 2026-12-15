using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Surfaces
{
    /// <summary>The ground of every triangle of the modelled maps whose whole floor is one mesh (grass, path and sand in one collider).
    /// Written by Car Party > Surfaces > Bake Map Grounds from the models' palette colours; a collider is known by its mesh.</summary>
    public class MapGrounds : ScriptableObject
    {
        public const string ResourcePath = "DriveSurfaces/MapGrounds";
        public const byte Unknown = 255;

        [Serializable]
        public class Entry
        {
            public string mesh;
            [Tooltip("The mesh's triangles when it was baked: another count is another mesh, and is left alone.")]
            public int triangles;
            [Tooltip("Off: only sound, dust and marks; the tyres keep asphalt's grip.")]
            public bool handling;
            public DriveSurface[] grounds;
            [Tooltip("An index into the grounds per triangle (255: not said). Empty: the first ground everywhere.")]
            [HideInInspector] public byte[] perTriangle;

            public DriveSurface At(int triangle)
            {
                if (perTriangle == null || perTriangle.Length == 0) return grounds.Length > 0 ? grounds[0] : null;
                if (triangle < 0 || triangle >= perTriangle.Length) return null;
                int ground = perTriangle[triangle];
                return ground < grounds.Length ? grounds[ground] : null;
            }
        }

        public List<Entry> entries = new();

        static MapGrounds instance;
        static bool looked;

        public static MapGrounds Instance
        {
            get
            {
                if (!instance && !looked)
                {
                    looked = true;
                    instance = Resources.Load<MapGrounds>(ResourcePath);
                }
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetCache()
        {
            instance = null;
            looked = false;
        }

        /// <summary>Null for a mesh that was not baked. Asked once per collider (<see cref="DriveSurfaces"/> remembers).</summary>
        public Entry Find(Mesh mesh)
        {
            if (!mesh) return null;
            string name = mesh.name;
            foreach (var entry in entries)
                if (entry.mesh == name && entry.triangles == Triangles(mesh)) return entry;
            return null;
        }

        public static int Triangles(Mesh mesh)
        {
            long indices = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) indices += mesh.GetIndexCount(i);
            return (int)(indices / 3);
        }
    }
}

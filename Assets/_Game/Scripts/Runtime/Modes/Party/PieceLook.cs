using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>A map's models, made in Blender and put in Resources by its kit (menu Car Party/Maps): its pieces are laid by name and drawn as one mesh a material.</summary>
    public abstract class PieceLook : ScriptableObject
    {
        public GameObject model;

        readonly List<(MeshFilter piece, Matrix4x4 at)> laid = new();

        // the export leaves a piece's far side (+y as modelled) on -z
        static readonly Quaternion Turn = Quaternion.Euler(0f, 180f, 0f);

        public MeshFilter Piece(string piece)
        {
            var found = model ? model.transform.Find(piece) : null;
            if (!found) Debug.LogError($"[{name}] The model has no {piece}.");
            return found ? found.GetComponent<MeshFilter>() : null;
        }

        /// <summary>One piece by itself under the parent, at its pivot.</summary>
        public Renderer Stand(string piece, Transform parent, ShadowCastingMode shadows = ShadowCastingMode.On)
        {
            var source = Piece(piece);
            if (!source) return null;
            var go = new GameObject(piece);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Turn;
            go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
            renderer.shadowCastingMode = shadows;
            return renderer;
        }

        /// <summary>A piece to be drawn with the others by <see cref="Draw"/>.</summary>
        public void Lay(string piece, Vector3 at, float yaw = 0f, float scale = 1f) => Lay(piece, at, yaw, Vector3.one * scale);

        public void Lay(string piece, Vector3 at, float yaw, Vector3 scale) => Lay(piece, at, Quaternion.Euler(0f, yaw, 0f), scale);

        public void Lay(string piece, Vector3 at, Quaternion turned, Vector3 scale)
        {
            var source = Piece(piece);
            if (source) laid.Add((source, Matrix4x4.TRS(at, turned * Turn, scale)));
        }

        /// <summary>A piece <paramref name="length"/> metres long over and over from one point to another, stretched a little to fit.</summary>
        public void LayRun(string piece, Vector3 from, Vector3 to, float length)
        {
            Vector3 way = to - from;
            int n = Mathf.Max(1, Mathf.RoundToInt(way.magnitude / length));
            float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            for (int i = 0; i < n; i++) Lay(piece, from + way * i / n, yaw, new Vector3(1f, 1f, way.magnitude / (n * length)));
        }

        /// <summary>Everything laid since the last time, one mesh a material; the meshes go into <paramref name="made"/>.
        /// A backdrop is scenery far off: no shadows, and out of MapLook's bounds. A wide map is cut into squares <paramref name="cell"/> metres across, so what is out of view isn't drawn.</summary>
        public void Draw(Transform root, List<Mesh> made, bool backdrop = false, float cell = 0f)
        {
            var byMaterial = new Dictionary<(Material material, int x, int z), List<CombineInstance>>();
            foreach (var (piece, at) in laid)
            {
                var materials = piece.GetComponent<MeshRenderer>().sharedMaterials;
                Vector3 place = at.GetColumn(3);
                int x = cell > 0f ? Mathf.FloorToInt(place.x / cell) : 0, z = cell > 0f ? Mathf.FloorToInt(place.z / cell) : 0;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!materials[i]) continue;
                    var key = (materials[i], x, z);
                    if (!byMaterial.TryGetValue(key, out var list)) byMaterial[key] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = piece.sharedMesh, subMeshIndex = i, transform = root.worldToLocalMatrix * at });
                }
            }
            laid.Clear();
            foreach (var ((material, _, _), list) in byMaterial)
            {
                var mesh = new Mesh { name = name + "_" + material.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(list.ToArray(), true, true);
                made.Add(mesh);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                if (!backdrop) continue;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                go.AddComponent<Fx.MapBackdrop>();
            }
        }
    }
}

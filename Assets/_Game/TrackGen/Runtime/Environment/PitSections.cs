using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// The pit lane's modelled sections (Resources/PitSections, made by PitSectionKit from ArtSource/PitSections): a length of
    /// wall, coping, kerb, drain and garage lip each, repeated along a line and bent with it, and the board before the way in and the lobby's tyre bay whole.
    /// </summary>
    public class PitSections : ScriptableObject
    {
        public const string Wall = "Wall", Cap = "Cap", Kerb = "Kerb", Drain = "Drain", Lip = "Lip", Board = "Board",
            TyreBay = "TyreBay", TyreBayState = "TyreBayState", TyreBayWheel = "TyreBayWheel";
        /// <summary>The wall as modelled, without its coping (m).</summary>
        public const float WallHeight = 1.15f, WallThick = 0.55f;

        [Tooltip("PitSections.fbx: one child per section.")]
        public GameObject model;

        static PitSections loaded;

        public static PitSections Instance
        {
            get
            {
                if (loaded) return loaded;
                loaded = Resources.Load<PitSections>("PitSections");
                if (!loaded) Debug.LogError("[PitSections] Resources/PitSections is missing: the pits have no walls to see.");
                return loaded;
            }
        }

        MeshFilter Find(string section)
        {
            if (model)
                foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
                    if (f.name == section) return f;
            Debug.LogError($"[PitSections] The model has no {section}.");
            return null;
        }

        /// <summary>The section's length along x (m).</summary>
        static float LengthOf(string section) => section == Wall ? 6f : 3f;

        /// <summary>
        /// The section repeated along <paramref name="path"/> as one mesh, stretched a little so a whole number fits. Its front
        /// looks away from <paramref name="outward"/> (one per point, level). <paramref name="scale"/>: across and up.
        /// </summary>
        public GameObject Lay(string section, Transform parent, string name, IReadOnlyList<Vector3> path, IReadOnlyList<Vector3> outward, Vector2 scale)
        {
            var source = Find(section);
            if (!source || path.Count < 2) return null;
            var mesh = Bend(source.sharedMesh, LengthOf(section), path, outward, scale, name);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
            // what lies on the ground throws no shadow worth drawing
            if (section is Kerb or Drain or Lip) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>One piece on its own, its front towards the parent's -z before <paramref name="turn"/>.</summary>
        public GameObject Place(string section, Transform parent, string name, Vector3 at, Quaternion turn)
        {
            var source = Find(section);
            if (!source) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            // the export leaves the front on +z
            go.transform.SetLocalPositionAndRotation(at, turn * Quaternion.Euler(0f, 180f, 0f));
            go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
            go.AddComponent<TrackPlacedModel>(); // the mesh is the model's own: not the track's to destroy
            return go;
        }

        public static Mesh Bend(Mesh section, float sectionLength, IReadOnlyList<Vector3> path, IReadOnlyList<Vector3> outward, Vector2 scale, string name)
        {
            var vertices = section.vertices;
            var normals = section.normals;
            var along = new float[path.Count];
            for (int k = 1; k < path.Count; k++) along[k] = along[k - 1] + Vector3.Distance(path[k - 1], path[k]);
            float total = along[^1];
            int count = Mathf.Max(1, Mathf.RoundToInt(total / sectionLength));
            float each = total / count;

            // modelled with its outward side on -z, +x running against it: turned half round, along x and outward z. On a
            // line whose outward side lies on the other hand the section is mirrored, so its faces are turned over
            Vector3 way = path[1] - path[0];
            bool mirrored = Vector3.Dot(Vector3.Cross(way, Vector3.up), outward[0]) < 0f;

            var outVertices = new Vector3[vertices.Length * count];
            var outNormals = new Vector3[outVertices.Length];
            for (int c = 0; c < count; c++)
            {
                for (int v = 0; v < vertices.Length; v++)
                {
                    var p = vertices[v];
                    float d = Mathf.Clamp((c + 0.5f - p.x / sectionLength) * each, 0f, total);
                    int k = Segment(along, d);
                    float t = Mathf.InverseLerp(along[k], along[k + 1], d);
                    var side = Vector3.Lerp(outward[k], outward[k + 1], t).normalized;
                    var ahead = (path[k + 1] - path[k]).normalized;
                    int i = c * vertices.Length + v;
                    outVertices[i] = Vector3.Lerp(path[k], path[k + 1], t) + side * (-p.z * scale.x) + Vector3.up * (p.y * scale.y);
                    var n = normals[v];
                    outNormals[i] = (ahead * -n.x + side * (-n.z / scale.x) + Vector3.up * (n.y / scale.y)).normalized;
                }
            }

            var mesh = new Mesh { name = name };
            if (outVertices.Length > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(outVertices);
            mesh.SetNormals(outNormals);
            mesh.subMeshCount = section.subMeshCount;
            for (int s = 0; s < section.subMeshCount; s++)
            {
                var one = section.GetTriangles(s);
                var all = new int[one.Length * count];
                for (int c = 0; c < count; c++)
                    for (int i = 0; i < one.Length; i += 3)
                    {
                        int to = c * one.Length + i, first = c * vertices.Length;
                        all[to] = first + one[i];
                        all[to + 1] = first + one[mirrored ? i + 2 : i + 1];
                        all[to + 2] = first + one[mirrored ? i + 1 : i + 2];
                    }
                mesh.SetTriangles(all, s, false);
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        static int Segment(float[] along, float d)
        {
            int low = 0, high = along.Length - 2;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (along[middle] <= d) low = middle;
                else high = middle - 1;
            }
            return low;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>A code-built arena's plain shapes drawn as one mesh per material: their colliders and surface tags stay where they are</summary>
    public static class ArenaMerge
    {
        /// <summary>Merges every single-material renderer under root that <paramref name="keep"/> does not hold back; the meshes made go into <paramref name="made"/> (destroy them with the arena)</summary>
        public static void Shapes(Transform root, List<Mesh> made, System.Func<Renderer, bool> keep = null, string name = "ArenaMerged")
        {
            var groups = new Dictionary<(Material, ShadowCastingMode), List<CombineInstance>>();
            var toRoot = root.worldToLocalMatrix;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || (keep != null && keep(r))) continue;
                var filter = r.GetComponent<MeshFilter>();
                var material = r.sharedMaterial;
                if (!filter || !filter.sharedMesh || !material || r.sharedMaterials.Length != 1) continue;
                var key = (material, r.shadowCastingMode);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<CombineInstance>();
                for (int s = 0; s < filter.sharedMesh.subMeshCount; s++)
                    list.Add(new CombineInstance { mesh = filter.sharedMesh, subMeshIndex = s, transform = toRoot * r.localToWorldMatrix });
                r.enabled = false;
            }
            foreach (var ((material, shadows), list) in groups)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(list.ToArray(), true, true);
                made.Add(mesh);
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = shadows;
            }
        }

        /// <summary>A turned shape (a pin, a vase): profile points (radius, height) from the foot up, <paramref name="sides"/> round;
        /// the bands whose middle height is inside one of <paramref name="stripes"/> (from, to) go into the second submesh</summary>
        public static Mesh Lathe(IReadOnlyList<Vector2> profile, int sides, IReadOnlyList<Vector2> stripes = null, string name = "Lathe")
        {
            var vertices = new List<Vector3>();
            var plain = new List<int>();
            var striped = new List<int>();
            int rings = profile.Count;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Cos(a) * profile[r].x, profile[r].y, Mathf.Sin(a) * profile[r].x));
                }
            for (int r = 0; r < rings - 1; r++)
            {
                float middle = (profile[r].y + profile[r + 1].y) * 0.5f;
                bool inStripe = false;
                if (stripes != null)
                    foreach (var band in stripes)
                        if (middle >= band.x && middle <= band.y) inStripe = true;
                var into = inStripe ? striped : plain;
                for (int s = 0; s < sides; s++)
                {
                    int a = r * (sides + 1) + s, b = a + 1, c = a + sides + 1, d = c + 1;
                    into.Add(a); into.Add(c); into.Add(b);
                    into.Add(b); into.Add(c); into.Add(d);
                }
            }
            // a flat foot
            int footCentre = vertices.Count;
            vertices.Add(new Vector3(0f, profile[0].y, 0f));
            for (int s = 0; s < sides; s++)
            {
                plain.Add(footCentre);
                plain.Add(s);
                plain.Add(s + 1);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(plain, 0);
            mesh.SetTriangles(striped, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

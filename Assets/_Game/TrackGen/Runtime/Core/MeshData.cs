using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Vertex and triangle lists that become a mesh. Triangles are wound to face along their vertices' normals, so callers
    /// give geometry and normals and never think about winding.
    /// </summary>
    internal class MeshData
    {
        public readonly List<Vector3> vertices = new();
        readonly List<Vector3> normals = new();
        readonly List<Vector2> uvs = new();
        readonly List<List<int>> submeshes = new() { new List<int>() };
        List<int> triangles;
        public MeshData() => triangles = submeshes[0];

        /// <summary>Triangles added from now on go to submesh <paramref name="index"/> (made if new).</summary>
        public MeshData Submesh(int index)
        {
            while (submeshes.Count <= index) submeshes.Add(new List<int>());
            triangles = submeshes[index];
            return this;
        }

        public void Add(Vector3 v, Vector3 n, Vector2 uv)
        {
            vertices.Add(v);
            normals.Add(n);
            uvs.Add(uv);
        }

        public void Tri(int a, int b, int c)
        {
            // Unity's front face: Cross(b - a, c - a) points along the normal.
            Vector3 face = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            if (Vector3.Dot(face, normals[a] + normals[b] + normals[c]) < 0f) (b, c) = (c, b);
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        public void Quad(int a, int b, int c, int d)
        {
            Tri(a, b, c);
            Tri(a, c, d);
        }

        public bool Empty => submeshes.TrueForAll(t => t.Count == 0);

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = submeshes.Count;
            for (int i = 0; i < submeshes.Count; i++) mesh.SetTriangles(submeshes[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A box standing on <paramref name="foot"/>, its sides along <paramref name="right"/> and <paramref name="forward"/>.</summary>
        public void Box(Vector3 foot, Vector3 right, Vector3 forward, Vector3 size, bool bottom = false)
        {
            Vector3 up = Vector3.up;
            Vector3 c = foot + up * size.y * 0.5f;
            Vector3 hx = right * size.x * 0.5f, hy = up * size.y * 0.5f, hz = forward * size.z * 0.5f;
            Face(c, hx, hz, hy);
            Face(c, -hx, hz, hy);
            Face(c, hz, hx, hy);
            Face(c, -hz, hx, hy);
            Face(c, hy, hx, hz);
            if (bottom) Face(c, -hy, hx, hz);
        }

        void Face(Vector3 c, Vector3 n, Vector3 u, Vector3 v)
        {
            Vector3 centre = c + n;
            int i = vertices.Count;
            Vector3 normal = n.normalized;
            Add(centre - u - v, normal, new Vector2(0, 0));
            Add(centre - u + v, normal, new Vector2(0, 1));
            Add(centre + u + v, normal, new Vector2(1, 1));
            Add(centre + u - v, normal, new Vector2(1, 0));
            Quad(i, i + 1, i + 2, i + 3);
        }
    }
}

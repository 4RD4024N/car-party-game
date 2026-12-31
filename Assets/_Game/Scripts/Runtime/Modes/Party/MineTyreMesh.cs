using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    public struct TyreSegment { public Vector3 a, b, c, d, center; public float v0, v1, intensity; }

    /// <summary>The minefield's tyre tracks as one mesh. New pieces are written over the oldest, so a frame uploads only what was driven in it.</summary>
    public sealed class MineTyreMesh
    {
        const int Max = 4000;
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        [StructLayout(LayoutKind.Sequential)]
        struct Vertex { public Vector3 position; public Color32 color; public Vector2 uv; }

        readonly List<TyreSegment> segments = new();
        readonly Vertex[] vertices = new Vertex[Max * 4];
        int oldest, pending, drawn;
        Bounds bounds;

        public Mesh Mesh { get; }
        public int Count => segments.Count;
        /// <summary>Oldest first</summary>
        public TyreSegment this[int index] => segments[(oldest + index) % segments.Count];

        public MineTyreMesh()
        {
            Mesh = new Mesh { name = "SandTyreTrails" };
            Mesh.MarkDynamic();
            Mesh.SetVertexBufferParams(Max * 4,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            var indices = new ushort[Max * 6];
            for (int s = 0; s < Max; s++)
            {
                int v = s * 4, i = s * 6;
                (indices[i], indices[i + 1], indices[i + 2]) = ((ushort)v, (ushort)(v + 2), (ushort)(v + 1));
                (indices[i + 3], indices[i + 4], indices[i + 5]) = ((ushort)(v + 1), (ushort)(v + 2), (ushort)(v + 3));
            }
            Mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            Mesh.SetIndexBufferData(indices, 0, 0, indices.Length, Quiet);
            Mesh.subMeshCount = 1;
            Show(0);
        }

        public void Clear()
        {
            segments.Clear();
            oldest = pending = 0;
            if (drawn > 0) Show(0);
        }

        /// <summary>Seen once <see cref="Upload"/> has run</summary>
        public void Add(in TyreSegment segment)
        {
            int slot = segments.Count;
            if (slot < Max) segments.Add(segment);
            else
            {
                slot = oldest;
                segments[slot] = segment;
                oldest = (oldest + 1) % Max;
            }
            if (slot == 0 && segments.Count == 1) bounds = new Bounds(segment.center, Vector3.zero);
            bounds.Encapsulate(segment.a);
            bounds.Encapsulate(segment.b);
            bounds.Encapsulate(segment.c);
            bounds.Encapsulate(segment.d);
            var color = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(segment.intensity) * 255f));
            int v = slot * 4;
            vertices[v] = new Vertex { position = segment.a, color = color, uv = new Vector2(0f, segment.v0) };
            vertices[v + 1] = new Vertex { position = segment.b, color = color, uv = new Vector2(1f, segment.v0) };
            vertices[v + 2] = new Vertex { position = segment.c, color = color, uv = new Vector2(0f, segment.v1) };
            vertices[v + 3] = new Vertex { position = segment.d, color = color, uv = new Vector2(1f, segment.v1) };
            pending = Mathf.Min(pending + 1, Max);
        }

        public void Replace(List<TyreSegment> all)
        {
            Clear();
            foreach (var segment in all) Add(segment);
            Upload();
        }

        public void Upload()
        {
            if (pending == 0) return;
            // the new ones end just before the oldest, and may run over the end of the buffer
            int count = segments.Count, end = count < Max ? count : oldest == 0 ? Max : oldest;
            int before = Mathf.Min(pending, end), wrapped = pending - before;
            Write(end - before, before);
            if (wrapped > 0) Write(Max - wrapped, wrapped);
            pending = 0;
            Show(count);
        }

        void Write(int from, int count) => Mesh.SetVertexBufferData(vertices, from * 4, from * 4, count * 4, 0, Quiet);

        void Show(int count)
        {
            drawn = count;
            Mesh.SetSubMesh(0, new SubMeshDescriptor(0, count * 6) { bounds = bounds, firstVertex = 0, vertexCount = count * 4 }, Quiet);
            Mesh.bounds = bounds;
        }
    }
}

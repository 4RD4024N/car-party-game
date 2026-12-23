using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.FrontGen
{
    /// <summary>Which of the theme's materials a face wears.</summary>
    public enum FrontPaint { Sandbag, SandbagAlt, Timber, TimberDark, Steel, Wire }

    /// <summary>One mesh of the line's pieces in the making, a sub-mesh per material. Every piece is drawn by plain shapes: bags, logs, planks, beams, wire.</summary>
    public sealed class FrontSketch
    {
        const int Paints = 6;
        readonly List<Vector3> vertices = new(), normals = new();
        readonly List<int>[] triangles = new List<int>[Paints];

        public bool Empty => vertices.Count == 0;

        List<int> Of(FrontPaint paint) => triangles[(int)paint] ??= new List<int>();

        void Quad(List<int> list, int a, int b, int c, int d)
        {
            list.Add(a); list.Add(b); list.Add(c);
            list.Add(a); list.Add(c); list.Add(d);
        }

        /// <summary>A box lying along <paramref name="turn"/>'s axes, each face flat.</summary>
        public void Box(FrontPaint paint, Vector3 middle, Vector3 size, Quaternion turn)
        {
            var list = Of(paint);
            for (int axis = 0; axis < 3; axis++)
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 n = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                n[axis] = side;
                u[(axis + 1) % 3] = 1f;
                v[(axis + 2) % 3] = side;
                Vector3 h = size * 0.5f, o = Vector3.Scale(n, h);
                u = Vector3.Scale(u, h);
                v = Vector3.Scale(v, h);
                int first = vertices.Count;
                Add(middle + turn * (o - u - v), turn * n);
                Add(middle + turn * (o - u + v), turn * n);
                Add(middle + turn * (o + u + v), turn * n);
                Add(middle + turn * (o + u - v), turn * n);
                Quad(list, first, first + 3, first + 2, first + 1);
            }
        }

        /// <summary>A filled sack: fat in the middle, flat where it lies, tied off at the ends.</summary>
        public void Bag(FrontPaint paint, Vector3 middle, Vector3 size, Quaternion turn)
        {
            var list = Of(paint);
            const int Around = 7, Rings = 4;
            int first = vertices.Count;
            for (int r = 0; r < Rings; r++)
            {
                float along = r / (Rings - 1f) * 2f - 1f;
                float fat = r is 0 or Rings - 1 ? 0.8f : 1.06f;
                for (int a = 0; a < Around; a++)
                {
                    float angle = (a + 0.5f) * Mathf.PI * 2f / Around;
                    var n = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    // squarish: a sack in a wall is pressed flat
                    var p = new Vector3(Mathf.Sign(n.x) * Mathf.Pow(Mathf.Abs(n.x), 0.7f), Mathf.Sign(n.y) * Mathf.Pow(Mathf.Abs(n.y), 0.75f), along);
                    p = Vector3.Scale(p, new Vector3(size.x * 0.5f * fat, size.y * 0.5f * Mathf.Lerp(fat, 1f, 0.35f), size.z * 0.5f));
                    n.z = along * (r is 0 or Rings - 1 ? 0.9f : 0.25f);
                    Add(middle + turn * p, (turn * n).normalized);
                }
            }
            for (int r = 0; r < Rings - 1; r++)
                for (int a = 0; a < Around; a++)
                    Quad(list, first + r * Around + a, first + r * Around + (a + 1) % Around, first + (r + 1) * Around + (a + 1) % Around, first + (r + 1) * Around + a);
            Cap(list, first, Around, turn * Vector3.back, true);
            Cap(list, first + (Rings - 1) * Around, Around, turn * Vector3.forward, false);
        }

        /// <summary>A round pole or beam from one point to another.</summary>
        public void Pole(FrontPaint paint, Vector3 from, Vector3 to, float radius, int sides, float end = -1f)
        {
            var list = Of(paint);
            Vector3 way = (to - from).normalized;
            var turn = Quaternion.LookRotation(way, Mathf.Abs(way.y) > 0.9f ? Vector3.forward : Vector3.up);
            if (end < 0f) end = radius;
            int first = vertices.Count;
            for (int r = 0; r < 2; r++)
                for (int a = 0; a < sides; a++)
                {
                    float angle = (a + 0.5f) * Mathf.PI * 2f / sides;
                    Vector3 n = turn * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    Add((r == 0 ? from : to) + n * (r == 0 ? radius : end), n);
                }
            for (int a = 0; a < sides; a++) Quad(list, first + a, first + (a + 1) % sides, first + sides + (a + 1) % sides, first + sides + a);
            if (radius < 0.03f) return; // wire
            Cap(list, first, sides, -way, true);
            Cap(list, first + sides, sides, way, false);
        }

        /// <summary>A thread through the points, three-sided: wire.</summary>
        public void Thread(FrontPaint paint, List<Vector3> points, float radius)
        {
            var list = Of(paint);
            int first = vertices.Count;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 way = (points[Mathf.Min(i + 1, points.Count - 1)] - points[Mathf.Max(i - 1, 0)]).normalized;
                var turn = Quaternion.LookRotation(way, Mathf.Abs(way.y) > 0.95f ? Vector3.forward : Vector3.up);
                for (int a = 0; a < 3; a++)
                {
                    float angle = a * Mathf.PI * 2f / 3f;
                    Vector3 n = turn * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    Add(points[i] + n * radius, n);
                }
                if (i == 0) continue;
                int v = first + (i - 1) * 3;
                for (int a = 0; a < 3; a++) Quad(list, v + a, v + (a + 1) % 3, v + 3 + (a + 1) % 3, v + 3 + a);
            }
        }

        // flat ends with corners of their own
        void Cap(List<int> list, int ring, int count, Vector3 normal, bool back)
        {
            int first = vertices.Count;
            for (int a = 0; a < count; a++) Add(vertices[ring + a], normal);
            for (int a = 1; a < count - 1; a++)
            {
                list.Add(first);
                list.Add(first + (back ? a + 1 : a));
                list.Add(first + (back ? a : a + 1));
            }
        }

        void Add(Vector3 p, Vector3 n)
        {
            vertices.Add(p);
            normals.Add(n);
        }

        /// <summary>The mesh and which paint each of its sub-meshes wears.</summary>
        public Mesh Make(string name, List<FrontPaint> paints)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            for (int i = 0; i < Paints; i++) if (triangles[i] is { Count: > 0 }) paints.Add((FrontPaint)i);
            mesh.subMeshCount = paints.Count;
            for (int s = 0; s < paints.Count; s++) mesh.SetTriangles(triangles[(int)paints[s]], s);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

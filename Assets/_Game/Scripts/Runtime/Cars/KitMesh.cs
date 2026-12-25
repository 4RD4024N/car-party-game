using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Small mesh builder for the garage add-ons (CarVisuals.Kit): boxes, beams, lathes, extrusions, spheres; one submesh per slot.</summary>
    public class KitMesh
    {
        public readonly List<Vector3> Vertices = new();
        public readonly List<Vector3> Normals = new();
        public readonly List<Vector2> Uvs = new();
        readonly List<List<int>> slots = new();

        public KitMesh(int slotCount)
        {
            for (int i = 0; i < slotCount; i++) slots.Add(new List<int>());
        }

        public int SlotCount => slots.Count;
        public bool Has(int slot) => slots[slot].Count > 0;

        // a triangle turned so its face points the way its vertex normals do (Unity: clockwise seen from the front)
        void Face(List<int> t, int i, int j, int k)
        {
            Vector3 n = Vector3.Cross(Vertices[j] - Vertices[i], Vertices[k] - Vertices[i]);
            if (Vector3.Dot(n, Normals[i] + Normals[j] + Normals[k]) < 0f) (j, k) = (k, j);
            t.Add(i); t.Add(j); t.Add(k);
        }

        int Vert(Vector3 p, Vector3 n, Vector2 uv)
        {
            Vertices.Add(p);
            Normals.Add(n);
            Uvs.Add(uv);
            return Vertices.Count - 1;
        }

        /// <summary>A flat quad a-b-c-d (counter-clockwise seen from the front, as Unity winds: clockwise on screen).</summary>
        public void Quad(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-14f) n = Vector3.Cross(c - a, d - a);
            n = n.sqrMagnitude > 1e-14f ? n.normalized : Vector3.up;
            int i = Vert(a, n, new Vector2(0, 0)), j = Vert(b, n, new Vector2(1, 0)), k = Vert(c, n, new Vector2(1, 1)), l = Vert(d, n, new Vector2(0, 1));
            var t = slots[slot];
            t.Add(i); t.Add(j); t.Add(k);
            t.Add(i); t.Add(k); t.Add(l);
        }

        /// <summary>A modelled mesh's vertices and triangles as they are (normals made unit length).</summary>
        public void Add(int slot, IReadOnlyList<Vector3> points, IReadOnlyList<Vector3> normals, IReadOnlyList<int> triangles)
        {
            int start = Vertices.Count;
            for (int i = 0; i < points.Count; i++) Vert(points[i], normals[i].normalized, Vector2.zero);
            foreach (int i in triangles) slots[slot].Add(start + i);
        }

        /// <summary>A flat triangle facing <paramref name="toward"/>.</summary>
        public void Facing(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 toward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), toward) < 0f) (b, c) = (c, b);
            Tri(slot, a, b, c);
        }

        public void Tri(int slot, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            n = n.sqrMagnitude > 1e-14f ? n.normalized : Vector3.up;
            var t = slots[slot];
            t.Add(Vert(a, n, Vector2.zero));
            t.Add(Vert(b, n, Vector2.right));
            t.Add(Vert(c, n, Vector2.up));
        }

        /// <summary>A box from eight corners: bottom face 0-3 then top 4-7, each going round the same way.</summary>
        public void Hexa(int slot, Vector3[] c)
        {
            // which way round the corners go decides the winding; make every face point away from the middle
            Vector3 mid = Vector3.zero;
            foreach (var p in c) mid += p;
            mid /= 8f;
            void Face(int a, int b, int cc, int d)
            {
                Vector3 n = Vector3.Cross(c[b] - c[a], c[cc] - c[a]);
                Vector3 centre = (c[a] + c[b] + c[cc] + c[d]) * 0.25f;
                if (Vector3.Dot(n, centre - mid) < 0f) Quad(slot, c[d], c[cc], c[b], c[a]);
                else Quad(slot, c[a], c[b], c[cc], c[d]);
            }
            Face(0, 1, 2, 3);
            Face(4, 5, 6, 7);
            for (int i = 0; i < 4; i++)
            {
                int n = (i + 1) % 4;
                Face(i, n, n + 4, i + 4);
            }
        }

        public void Box(int slot, Vector3 centre, Vector3 half, Quaternion rotation)
        {
            var c = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                float x = (i & 1) == 0 ? -1f : 1f, z = (i & 2) == 0 ? -1f : 1f;
                if ((i & 2) != 0) x = -x; // go round: (-,-) (+,-) (+,+) (-,+)
                float y = i < 4 ? -1f : 1f;
                c[i] = centre + rotation * Vector3.Scale(half, new Vector3(x, y, z));
            }
            Hexa(slot, c);
        }

        public void Box(int slot, Vector3 min, Vector3 max) => Box(slot, (min + max) * 0.5f, (max - min) * 0.5f, Quaternion.identity);

        /// <summary>A square-section beam from a to b, width across, depth along up.</summary>
        public void Beam(int slot, Vector3 a, Vector3 b, Vector3 up, float width, float depth)
        {
            Vector3 along = b - a;
            if (along.sqrMagnitude < 1e-10f) return;
            Vector3 side = Vector3.Cross(up, along).normalized;
            if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(Vector3.right, along).normalized;
            Vector3 u = Vector3.Cross(along, side).normalized;
            Vector3 s = side * (width * 0.5f), h = u * (depth * 0.5f);
            Hexa(slot, new[] { a - s - h, a + s - h, a + s + h, a - s + h, b - s - h, b + s - h, b + s + h, b - s + h });
        }

        /// <summary>A round tube from a to b (radius r0 at a, r1 at b), capped.</summary>
        public void Tube(int slot, Vector3 a, Vector3 b, float r0, float r1, int sides = 10, bool caps = true)
        {
            Vector3 axis = b - a;
            if (axis.sqrMagnitude < 1e-10f) return;
            Vector3 dir = axis.normalized;
            Vector3 u = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 w = Vector3.Cross(dir, u);
            var t = slots[slot];
            int start = Vertices.Count;
            float slope = (r0 - r1) / axis.magnitude;
            for (int i = 0; i <= sides; i++)
            {
                float ang = i * Mathf.PI * 2f / sides;
                Vector3 radial = u * Mathf.Cos(ang) + w * Mathf.Sin(ang);
                Vector3 n = (radial + dir * slope).normalized;
                Vert(a + radial * r0, n, new Vector2(i / (float)sides, 0f));
                Vert(b + radial * r1, n, new Vector2(i / (float)sides, 1f));
            }
            for (int i = 0; i < sides; i++)
            {
                int p = start + i * 2;
                Face(t, p, p + 3, p + 1);
                Face(t, p, p + 2, p + 3);
            }
            if (!caps) return;
            for (int end = 0; end < 2; end++)
            {
                Vector3 c = end == 0 ? a : b;
                float r = end == 0 ? r0 : r1;
                if (r <= 0f) continue;
                Vector3 n = end == 0 ? -dir : dir;
                int centre = Vert(c, n, new Vector2(0.5f, 0.5f));
                int first = Vertices.Count;
                for (int i = 0; i < sides; i++)
                {
                    float ang = i * Mathf.PI * 2f / sides;
                    Vert(c + (u * Mathf.Cos(ang) + w * Mathf.Sin(ang)) * r, n, Vector2.zero);
                }
                for (int i = 0; i < sides; i++)
                {
                    int p = first + i, q = first + (i + 1) % sides;
                    Face(t, centre, p, q);
                }
            }
        }

        /// <summary>
        /// Profile [(a, r)] turned round the X axis through origin: a along X, r the radius; the side on the profile's left
        /// is the outside (a closed section walked clockwise, a to the right, r up). Normals come from the profile
        /// (smooth round, hard at the profile's corners when <paramref name="hard"/>). radial, when given, changes r per
        /// (point, step) for tread blocks.
        /// </summary>
        public void Lathe(int slot, IReadOnlyList<Vector2> profile, int steps, Vector3 origin, bool hard = true,
            Func<int, int, float, float> radial = null, float arcFrom = 0f, float arcTo = Mathf.PI * 2f)
        {
            if (profile.Count < 2) return;
            var t = slots[slot];
            bool full = Mathf.Approximately(arcTo - arcFrom, Mathf.PI * 2f);
            int rings = full ? steps : steps + 1;
            for (int seg = 0; seg < profile.Count - 1; seg++)
            {
                Vector2 p0 = profile[seg], p1 = profile[seg + 1];
                Vector2 d = p1 - p0;
                if (d.sqrMagnitude < 1e-12f) continue;
                // the outside is on the profile's left: walk a closed section clockwise with a to the right and r up
                Vector2 n2 = new Vector2(-d.y, d.x).normalized;
                Vector2 n0 = n2, n1 = n2;
                if (!hard)
                {
                    if (seg > 0) n0 = (n2 + SegNormal(profile, seg - 1)).normalized;
                    if (seg < profile.Count - 2) n1 = (n2 + SegNormal(profile, seg + 1)).normalized;
                }
                int start = Vertices.Count;
                for (int k = 0; k < rings; k++)
                {
                    float ang = Mathf.Lerp(arcFrom, arcTo, k / (float)steps);
                    float cos = Mathf.Cos(ang), sin = Mathf.Sin(ang);
                    float r0 = radial != null ? radial(seg, k, p0.y) : p0.y;
                    float r1 = radial != null ? radial(seg + 1, k, p1.y) : p1.y;
                    Vert(origin + new Vector3(p0.x, r0 * cos, r0 * sin), new Vector3(n0.x, n0.y * cos, n0.y * sin), new Vector2(k / (float)steps, 0f));
                    Vert(origin + new Vector3(p1.x, r1 * cos, r1 * sin), new Vector3(n1.x, n1.y * cos, n1.y * sin), new Vector2(k / (float)steps, 1f));
                }
                for (int k = 0; k < steps; k++)
                {
                    int a = start + k * 2, b = start + ((k + 1) % rings) * 2;
                    Face(t, a, b, a + 1);
                    Face(t, a + 1, b, b + 1);
                }
            }
        }

        /// <summary>Triangles over shared points; an edge sharper than the angle whose cosine is given stays hard.</summary>
        public void Shell(int slot, List<Vector3> points, List<int> triangles, float hardCos)
        {
            int faces = triangles.Count / 3;
            var normals = new Vector3[faces];
            var round = new List<int>[points.Count];
            for (int f = 0; f < faces; f++)
            {
                Vector3 a = points[triangles[f * 3]], b = points[triangles[f * 3 + 1]], c = points[triangles[f * 3 + 2]];
                // twice the area long: a big face counts for more
                normals[f] = Vector3.Cross(b - a, c - a);
                for (int i = 0; i < 3; i++) (round[triangles[f * 3 + i]] ??= new List<int>(6)).Add(f);
            }
            var made = new Dictionary<(int, Vector3Int), int>();
            for (int i = 0; i < faces * 3; i++)
            {
                int point = triangles[i];
                Vector3 own = normals[i / 3].normalized, sum = Vector3.zero;
                foreach (int f in round[point])
                    if (Vector3.Dot(own, normals[f].normalized) > hardCos) sum += normals[f];
                Vector3 n = sum.normalized;
                var key = (point, Vector3Int.RoundToInt(n * 200f));
                if (!made.TryGetValue(key, out int at)) made[key] = at = Vert(points[point], n, Vector2.zero);
                slots[slot].Add(at);
            }
        }

        static Vector2 SegNormal(IReadOnlyList<Vector2> profile, int seg)
        {
            Vector2 d = profile[seg + 1] - profile[seg];
            return d.sqrMagnitude < 1e-12f ? Vector2.zero : new Vector2(-d.y, d.x).normalized;
        }

        /// <summary>A flat outline (star-shaped round its first point's centre) in the u-v plane, pushed depth along n; fan from the centre.</summary>
        public void Extrude(int slot, Vector3 centre, IReadOnlyList<Vector2> outline, Vector3 u, Vector3 v, Vector3 n, float depth)
        {
            int count = outline.Count;
            if (count < 3) return;
            Vector3 front = n * (depth * 0.5f), back = -front;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % count];
                Vector3 pa = centre + u * a.x + v * a.y, pb = centre + u * b.x + v * b.y;
                Facing(slot, centre + front, pa + front, pb + front, n);
                Facing(slot, centre + back, pa + back, pb + back, -n);
                Vector3 out2 = (pa + pb) * 0.5f - centre;
                Facing(slot, pa + back, pa + front, pb + front, out2);
                Facing(slot, pa + back, pb + front, pb + back, out2);
            }
        }

        public void Sphere(int slot, Vector3 centre, Vector3 radii, int around = 12, int down = 8)
        {
            var t = slots[slot];
            int start = Vertices.Count;
            for (int j = 0; j <= down; j++)
            {
                float lat = Mathf.PI * j / down;
                for (int i = 0; i <= around; i++)
                {
                    float lon = Mathf.PI * 2f * i / around;
                    var unit = new Vector3(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon));
                    var n = new Vector3(unit.x / radii.x, unit.y / radii.y, unit.z / radii.z).normalized;
                    Vert(centre + Vector3.Scale(unit, radii), n, new Vector2(i / (float)around, j / (float)down));
                }
            }
            for (int j = 0; j < down; j++)
            for (int i = 0; i < around; i++)
            {
                int a = start + j * (around + 1) + i, b = a + around + 1;
                Face(t, a, a + 1, b);
                Face(t, a + 1, b + 1, b);
            }
        }

        /// <summary>Appends another builder's geometry, moved by m (its slot i into this slot map[i]).</summary>
        public void Stamp(KitMesh other, Matrix4x4 m, int[] map = null)
        {
            int offset = Vertices.Count;
            bool flip = m.determinant < 0f;
            var normalMatrix = m.inverse.transpose;
            for (int i = 0; i < other.Vertices.Count; i++)
            {
                Vertices.Add(m.MultiplyPoint3x4(other.Vertices[i]));
                Normals.Add(normalMatrix.MultiplyVector(other.Normals[i]).normalized);
                Uvs.Add(other.Uvs[i]);
            }
            for (int s = 0; s < other.slots.Count; s++)
            {
                var into = slots[map != null ? map[s] : s];
                var from = other.slots[s];
                for (int i = 0; i < from.Count; i += 3)
                {
                    into.Add(from[i] + offset);
                    if (flip) { into.Add(from[i + 2] + offset); into.Add(from[i + 1] + offset); }
                    else { into.Add(from[i + 1] + offset); into.Add(from[i + 2] + offset); }
                }
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (Vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Uvs);
            mesh.subMeshCount = slots.Count;
            for (int s = 0; s < slots.Count; s++) mesh.SetTriangles(slots[s], s, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        public List<int> Triangles(int slot) => slots[slot];
    }
}

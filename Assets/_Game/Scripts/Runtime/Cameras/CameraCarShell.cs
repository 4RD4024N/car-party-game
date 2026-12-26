using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Cameras
{
    /// <summary>Car-space top and underside height maps of the body, with a margin, sloping away past its edge</summary>
    public sealed class CameraCarShell
    {
        const float Cell = 0.12f, Slope = 2.5f, Reach = 0.8f, Empty = 1e4f;

        readonly float x0, z0;
        readonly int nx, nz;
        readonly float[] top, bottom;

        CameraCarShell(float x0, float z0, int nx, int nz, float[] top, float[] bottom)
        {
            this.x0 = x0; this.z0 = z0; this.nx = nx; this.nz = nz; this.top = top; this.bottom = bottom;
        }

        // what the worker needs of one mesh: its span in the lists (none: only its box is known)
        struct Piece
        {
            public Matrix4x4 toCar;
            public Bounds box;
            public int firstVertex, vertexCount, firstIndex, indexCount;
            public bool readable;
        }

        // a car's meshes copied out, reused from car to car
        sealed class Source
        {
            public readonly List<Piece> pieces = new();
            public readonly List<Vector3> vertices = new();
            public readonly List<int> triangles = new();
        }

        static readonly ConcurrentBag<Source> Spare = new();
        static readonly List<Vector3> MeshVertices = new();
        static readonly List<int> MeshTriangles = new();

        /// <summary>From every mesh under the car's body visual, worked out off the main thread (30 ms and more); null while it has none.</summary>
        public static Task<CameraCarShell> Build(CarController car, float margin)
        {
            var body = car ? car.BodyVisual : null;
            if (!body) return null;
            var toCar = car.transform.worldToLocalMatrix;
            var filters = body.GetComponentsInChildren<MeshFilter>(true);

            if (!Spare.TryTake(out var source)) source = new Source();
            source.pieces.Clear();
            source.vertices.Clear();
            source.triangles.Clear();
            foreach (var filter in filters)
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                var piece = new Piece
                {
                    toCar = toCar * filter.transform.localToWorldMatrix, box = mesh.bounds, readable = mesh.isReadable,
                    firstVertex = source.vertices.Count, firstIndex = source.triangles.Count,
                };
                if (piece.readable)
                {
                    mesh.GetVertices(MeshVertices);
                    source.vertices.AddRange(MeshVertices);
                    for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    {
                        if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                        mesh.GetTriangles(MeshTriangles, sub);
                        source.triangles.AddRange(MeshTriangles);
                    }
                    piece.vertexCount = source.vertices.Count - piece.firstVertex;
                    piece.indexCount = source.triangles.Count - piece.firstIndex;
                }
                source.pieces.Add(piece);
            }
            return Task.Run(() =>
            {
                try { return From(source, margin); }
                finally { Spare.Add(source); }
            });
        }

        static CameraCarShell From(Source source, float margin)
        {
            bool any = false;
            Vector3 min = Vector3.zero, max = Vector3.zero;
            foreach (var piece in source.pieces)
            {
                var m = piece.toCar;
                var b = piece.box;
                for (int k = 0; k < 8; k++)
                {
                    var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                    if (!any) { min = max = p; any = true; }
                    else { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
                }
            }
            if (!any) return null;

            float pad = Reach + Cell;
            float gx = min.x - pad, gz = min.z - pad;
            int cx = Mathf.CeilToInt((max.x - min.x + 2f * pad) / Cell) + 1;
            int cz = Mathf.CeilToInt((max.z - min.z + 2f * pad) / Cell) + 1;
            var hi = new float[cx * cz];
            var lo = new float[cx * cz];
            for (int i = 0; i < hi.Length; i++) { hi[i] = -Empty; lo[i] = Empty; }

            void Splat(Vector3 p)
            {
                int ix = Mathf.FloorToInt((p.x - gx) / Cell), iz = Mathf.FloorToInt((p.z - gz) / Cell);
                if (ix < 0 || iz < 0 || ix >= cx || iz >= cz) return;
                int c = iz * cx + ix;
                if (p.y > hi[c]) hi[c] = p.y;
                if (p.y < lo[c]) lo[c] = p.y;
            }

            var vertices = source.vertices;
            var triangles = source.triangles;
            foreach (var piece in source.pieces)
            {
                var m = piece.toCar;
                if (!piece.readable)
                {
                    // only its box: fill the footprint between the box's lowest and highest corner
                    var b = piece.box;
                    Vector3 bmin = Vector3.positiveInfinity, bmax = Vector3.negativeInfinity;
                    for (int k = 0; k < 8; k++)
                    {
                        var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                        bmin = Vector3.Min(bmin, p);
                        bmax = Vector3.Max(bmax, p);
                    }
                    for (float x = bmin.x; x <= bmax.x + Cell * 0.5f; x += Cell * 0.5f)
                    for (float z = bmin.z; z <= bmax.z + Cell * 0.5f; z += Cell * 0.5f)
                    {
                        Splat(new Vector3(Mathf.Min(x, bmax.x), bmin.y, Mathf.Min(z, bmax.z)));
                        Splat(new Vector3(Mathf.Min(x, bmax.x), bmax.y, Mathf.Min(z, bmax.z)));
                    }
                    continue;
                }
                int first = piece.firstVertex, end = piece.firstIndex + piece.indexCount;
                for (int i = first; i < first + piece.vertexCount; i++) vertices[i] = m.MultiplyPoint3x4(vertices[i]);
                for (int t = piece.firstIndex; t + 2 < end; t += 3)
                {
                    Vector3 a = vertices[first + triangles[t]], b = vertices[first + triangles[t + 1]], c = vertices[first + triangles[t + 2]];
                    // big faces (low-poly kit cars) are sampled finer than a cell, or the roof would have holes
                    float edge = Mathf.Max((b - a).magnitude, Mathf.Max((c - a).magnitude, (c - b).magnitude));
                    int n = Mathf.Clamp(Mathf.CeilToInt(edge / (Cell * 0.5f)), 1, 64);
                    for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= n - i; j++)
                        Splat(a + (b - a) * ((float)i / n) + (c - a) * ((float)j / n));
                }
            }

            // the margin, sloping away round the body
            int r = Mathf.CeilToInt(Reach / Cell);
            var top = new float[cx * cz];
            var bottom = new float[cx * cz];
            for (int iz = 0; iz < cz; iz++)
            for (int ix = 0; ix < cx; ix++)
            {
                float t = -Empty, u = Empty;
                for (int dz = -r; dz <= r; dz++)
                {
                    int jz = iz + dz;
                    if (jz < 0 || jz >= cz) continue;
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int jx = ix + dx;
                        if (jx < 0 || jx >= cx) continue;
                        int c = jz * cx + jx;
                        if (hi[c] <= -Empty) continue;
                        float fall = Slope * Cell * Mathf.Sqrt(dx * dx + dz * dz);
                        t = Mathf.Max(t, hi[c] + margin - fall);
                        u = Mathf.Min(u, lo[c] - margin + fall);
                    }
                }
                top[iz * cx + ix] = t;
                bottom[iz * cx + ix] = u;
            }
            return new CameraCarShell(gx, gz, cx, cz, top, bottom);
        }

        /// <summary>Whether the car-space point lies in the body (with its margin); exit: the height to leave it by,
        /// over the top (up) or under it.</summary>
        public bool Inside(Vector3 p, bool up, out float exit)
        {
            float t = Sample(top, p.x, p.z, -Empty), b = Sample(bottom, p.x, p.z, Empty);
            exit = up ? t : b;
            return b < p.y && p.y < t;
        }

        float Sample(float[] field, float x, float z, float outside)
        {
            float u = (x - x0) / Cell - 0.5f, v = (z - z0) / Cell - 0.5f;
            int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v);
            if (i < 0 || j < 0 || i + 1 >= nx || j + 1 >= nz) return outside;
            float fu = u - i, fv = v - j;
            float a = Mathf.Lerp(field[j * nx + i], field[j * nx + i + 1], fu);
            float b = Mathf.Lerp(field[(j + 1) * nx + i], field[(j + 1) * nx + i + 1], fu);
            return Mathf.Lerp(a, b, fv);
        }
    }
}

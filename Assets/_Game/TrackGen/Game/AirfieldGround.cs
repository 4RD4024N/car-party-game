using System;
using System.Collections.Generic;
using CarParty.Impact;
using CarParty.Modes;
using CarParty.Surfaces;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen.Game
{
    /// <summary>
    /// An airfield's made ground round the track: level slabs (runways, taxiways, aprons) cut off at the course's barriers,
    /// the paint on them and their lights. The slabs lie on the definition's flat zones (<see cref="Zone"/>), which level the
    /// land and keep trees off. What is painted or lit too near the track is left out. Sits beside the Track Generator.
    /// </summary>
    [DisallowMultipleComponent]
    public class AirfieldGround : MonoBehaviour, ITerrainShaper, ITrackBuildStep
    {
        [Serializable]
        public struct Slab
        {
            public Vector2 centre, size;
            [Tooltip("Degrees, as a flat zone's: size.y runs along this heading.")]
            public float yaw;
            public float height;
            public bool asphalt;
        }

        [Serializable]
        public struct Stroke
        {
            public Vector2 from, to;
            public float width, height;
            public Color colour;
        }

        public enum LampKind { White, Green, Blue, Amber }

        [Serializable]
        public struct Lamp
        {
            public Vector3 at;
            public LampKind kind;
        }

        const string RootName = "Airfield";
        const float Sink = 0.06f, Coarse = 8f, Fine = 2f, Skirt = 0.16f;
        const float PaintClear = 0.6f, LampClear = 1.5f, PaintPiece = 4f;

        [SerializeField] List<Slab> slabs = new();
        [SerializeField] List<Stroke> strokes = new();
        [SerializeField] List<Lamp> lamps = new();
        [SerializeField] Material concrete, asphalt;
        [Tooltip("In LampKind's order.")]
        [SerializeField] Material[] lights = Array.Empty<Material>();
        [SerializeField] Material housing;

        TrackDistanceField field;
        readonly List<Mesh> made = new();

        public void Set(List<Slab> slabs, List<Stroke> strokes, List<Lamp> lamps, Material concrete, Material asphalt, Material[] lights, Material housing)
        {
            (this.slabs, this.strokes, this.lamps) = (slabs, strokes, lamps);
            (this.concrete, this.asphalt, this.lights, this.housing) = (concrete, asphalt, lights, housing);
        }

        /// <summary>The flat zone a slab lies on.</summary>
        public static TerrainFlatZone Zone(Slab s, float blend) => new() { center = s.centre, size = s.size, yaw = s.yaw, height = s.height, blend = blend, sink = Sink };

        /// <summary>Height of the slab under a spot (from the generator), null off them.</summary>
        public float? DeckAt(Vector2 p)
        {
            foreach (var s in slabs)
                if (Zone(s, 1f).DistanceTo(p) <= 0f) return s.height;
            return null;
        }

        // under a bridge the land stays down this far past the lower road's barriers, behind the walls that stand there (m)
        const float Underpass = 3.4f;

        // the land itself is the flat zones' work; this only keeps it out from under bridges, and the track's measure for later
        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hills)
        {
            this.field = field;
            for (int z = 0; z < field.resolution; z++)
                for (int x = 0; x < field.resolution; x++)
                {
                    ref var cell = ref field.At(x, z);
                    if (cell.segment >= 0 && cell.segment2 >= 0 && cell.beyond <= 0.5f && cell.beyond2 < Underpass && cell.surfaceY2 < cell.surfaceY - 3f)
                        heights[z, x] = cell.surfaceY2 - 0.08f;
                }
        }

        /// <summary>Metres past the barriers; negative between them.</summary>
        float Beyond(Vector2 p)
        {
            float x = (p.x - field.origin.x) / field.size.x * (field.resolution - 1), z = (p.y - field.origin.y) / field.size.y * (field.resolution - 1);
            int x0 = Mathf.Clamp((int)x, 0, field.resolution - 2), z0 = Mathf.Clamp((int)z, 0, field.resolution - 2);
            float At(int i, int k)
            {
                ref var cell = ref field.At(i, k);
                return cell.segment < 0 ? 60f : cell.beyond;
            }
            float u = Mathf.Clamp01(x - x0), v = Mathf.Clamp01(z - z0);
            return Mathf.Lerp(Mathf.Lerp(At(x0, z0), At(x0 + 1, z0), u), Mathf.Lerp(At(x0, z0 + 1), At(x0 + 1, z0 + 1), u), v);
        }

        static (Vector2 across, Vector2 along) Axes(float yaw)
        {
            float a = yaw * Mathf.Deg2Rad;
            var along = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            return (new Vector2(along.y, -along.x), along);
        }

        public void OnTrackBuilt(TrackGenerator generator, TrackBuildResult result, IReadOnlyList<GameObject> roadChunks) =>
            Build(generator.transform.Find(TrackGenerator.GeneratedRootName), field, result.terrain);

        /// <summary>The same for a map of another generator: under <paramref name="generated"/>, cut off at the road measured in <paramref name="measured"/>.</summary>
        public void Build(Transform generated, TrackDistanceField measured, Terrain terrain)
        {
            Discard();
            field = measured;
            var old = generated ? generated.Find(RootName) : null;
            if (old)
            {
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }
            if (!generated || field == null) return;
            var root = new GameObject(RootName).transform;
            root.SetParent(generated, false);
            for (int i = 0; i < slabs.Count; i++) Lay(root, slabs[i], i);
            Physics.SyncTransforms(); // the paint is laid on them
            Paint(root);
            Light(root);
            if (terrain) ClearTheField(terrain.terrainData, terrain.transform.position - generated.parent.position);
            DriveSurfaces.Forget();
        }

        /// <summary>No tree by a runway or a taxiway, where wings pass.</summary>
        void ClearTheField(TerrainData data, Vector3 origin)
        {
            bool Near(Vector3 at)
            {
                var p = new Vector2(origin.x + at.x * data.size.x, origin.z + at.z * data.size.z);
                foreach (var s in slabs)
                    if (Zone(s, 1f).DistanceTo(p) < (s.asphalt ? 42f : 8f)) return true;
                return false;
            }
            data.SetTreeInstances(Array.FindAll(data.treeInstances, t => !Near(t.position)), false);
        }

        void Lay(Transform root, Slab s, int index)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var (across, along) = Axes(s.yaw);
            Vector2 World(float u, float v) => s.centre + across * u + along * v;

            void Fan(List<(Vector2 p, float f)> poly)
            {
                int first = vertices.Count;
                foreach (var (p, _) in poly)
                {
                    vertices.Add(new Vector3(p.x, s.height, p.y));
                    normals.Add(Vector3.up);
                    uvs.Add(p / 6f);
                }
                for (int i = 1; i < poly.Count - 1; i++) triangles.AddRange(new[] { first, first + i, first + i + 1 });
            }
            // u0,v0 - u0,v1 - u1,v1 - u1,v0: clockwise from above
            List<(Vector2, float)> Tile(float u0, float u1, float v0, float v1)
            {
                var poly = new List<(Vector2, float)>(4);
                foreach (var (u, v) in new[] { (u0, v0), (u0, v1), (u1, v1), (u1, v0) })
                {
                    var p = World(u, v);
                    poly.Add((p, Beyond(p) + 0.3f));
                }
                return poly;
            }

            Vector2 half = s.size * 0.5f;
            for (float u = -half.x; u < half.x - 0.01f; u += Coarse)
                for (float v = -half.y; v < half.y - 0.01f; v += Coarse)
                {
                    float u1 = Mathf.Min(u + Coarse, half.x), v1 = Mathf.Min(v + Coarse, half.y);
                    var whole = Tile(u, u1, v, v1);
                    float least = float.MaxValue, most = float.MinValue;
                    foreach (var (_, f) in whole) (least, most) = (Mathf.Min(least, f), Mathf.Max(most, f));
                    if (least > Coarse * 1.5f)
                    {
                        Fan(whole);
                        continue;
                    }
                    if (most < -Coarse) continue;
                    for (float a = u; a < u1 - 0.01f; a += Fine)
                        for (float b = v; b < v1 - 0.01f; b += Fine)
                        {
                            var part = Clip(Tile(a, Mathf.Min(a + Fine, u1), b, Mathf.Min(b + Fine, v1)));
                            if (part.Count >= 3) Fan(part);
                        }
                }
            // a lip down into the land round the outside
            void Edge(Vector2 a, Vector2 b, Vector2 outward)
            {
                int pieces = Mathf.CeilToInt((b - a).magnitude / Coarse);
                for (int i = 0; i < pieces; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, i / (float)pieces), q = Vector2.Lerp(a, b, (i + 1f) / pieces);
                    if (Beyond(p) < 0.5f || Beyond(q) < 0.5f) continue;
                    int first = vertices.Count;
                    foreach (var (c, y) in new[] { (p, s.height), (q, s.height), (q, s.height - Skirt), (p, s.height - Skirt) })
                    {
                        vertices.Add(new Vector3(c.x, y, c.y));
                        normals.Add(new Vector3(outward.x, 0f, outward.y));
                        uvs.Add(c / 6f);
                    }
                    triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                }
            }
            Edge(World(-half.x, -half.y), World(half.x, -half.y), -along);
            Edge(World(half.x, -half.y), World(half.x, half.y), across);
            Edge(World(half.x, half.y), World(-half.x, half.y), along);
            Edge(World(-half.x, half.y), World(-half.x, -half.y), -across);
            if (vertices.Count == 0) return;

            var mesh = Made($"Slab_{index:00}", vertices, normals, triangles);
            mesh.SetUVs(0, uvs);
            var go = Show(root, mesh, s.asphalt ? asphalt : concrete, ShadowCastingMode.Off);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            ImpactSurfaceTag.Set(go, ImpactSurface.Concrete);
            var ground = DriveSurfaceRegistry.Instance ? DriveSurfaceRegistry.Instance.Find(s.asphalt ? "Asphalt" : "Concrete") : null;
            if (ground) DriveSurfaceTag.Set(go, ground);
            else Debug.LogError("[AirfieldGround] no drive surface for the slabs.");
        }

        /// <summary>What of a tile lies past the barriers.</summary>
        static List<(Vector2 p, float f)> Clip(List<(Vector2 p, float f)> poly)
        {
            var kept = new List<(Vector2, float)>(6);
            for (int i = 0; i < poly.Count; i++)
            {
                var (p, f) = poly[i];
                var (q, g) = poly[(i + 1) % poly.Count];
                if (f >= 0f) kept.Add((p, f));
                if (f >= 0f != g >= 0f) kept.Add((Vector2.Lerp(p, q, f / (f - g)), 0f));
            }
            return kept;
        }

        void Paint(Transform root)
        {
            var pieces = new List<(Vector3, Vector3, Vector3, Vector3, Color)>();
            foreach (var s in strokes)
            {
                Vector2 run = s.to - s.from;
                float length = run.magnitude;
                if (length < 0.01f) continue;
                Vector2 along = run / length, side = new Vector2(along.y, -along.x) * (s.width * 0.5f);
                int n = Mathf.Max(1, Mathf.CeilToInt(length / PaintPiece));
                for (int i = 0; i < n; i++)
                {
                    Vector2 a = s.from + run * (i / (float)n), b = s.from + run * ((i + 1f) / n);
                    Vector2 c0 = a - side, c1 = b - side, c2 = b + side, c3 = a + side;
                    if (Mathf.Min(Mathf.Min(Beyond(c0), Beyond(c1)), Mathf.Min(Beyond(c2), Beyond(c3))) < PaintClear) continue;
                    Vector3 Up(Vector2 p) => new(p.x, s.height, p.y);
                    pieces.Add((Up(c0), Up(c1), Up(c2), Up(c3), s.colour));
                }
            }
            RaceGateKit.RoadPaint(root, "Paint", pieces);
            foreach (var filter in root.Find("Paint").GetComponentsInChildren<MeshFilter>()) made.Add(filter.sharedMesh);
        }

        // low lamps: a dark foot and a lit cap, one mesh to a colour
        void Light(Transform root)
        {
            var feet = (vertices: new List<Vector3>(), normals: new List<Vector3>(), triangles: new List<int>());
            for (int kind = 0; kind < lights.Length; kind++)
            {
                var caps = (vertices: new List<Vector3>(), normals: new List<Vector3>(), triangles: new List<int>());
                foreach (var lamp in lamps)
                {
                    if ((int)lamp.kind != kind || Beyond(new Vector2(lamp.at.x, lamp.at.z)) < LampClear) continue;
                    Box(feet, lamp.at + Vector3.up * 0.1f, new Vector3(0.18f, 0.1f, 0.18f));
                    Box(caps, lamp.at + Vector3.up * 0.32f, new Vector3(0.15f, 0.13f, 0.15f));
                }
                if (caps.vertices.Count > 0)
                    Show(root, Made($"Lamps_{(LampKind)kind}", caps.vertices, caps.normals, caps.triangles), lights[kind], ShadowCastingMode.Off);
            }
            if (feet.vertices.Count > 0) Show(root, Made("Lamp feet", feet.vertices, feet.normals, feet.triangles), housing, ShadowCastingMode.Off);
        }

        static void Box((List<Vector3> vertices, List<Vector3> normals, List<int> triangles) into, Vector3 at, Vector3 half)
        {
            foreach (var n in new[] { Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.Cross(Vector3.up, n), v = Vector3.Cross(n, u);
                Vector3 o = at + Vector3.Scale(n, half), su = Vector3.Scale(u, half), sv = Vector3.Scale(v, half);
                int first = into.vertices.Count;
                into.vertices.AddRange(new[] { o - su - sv, o + su - sv, o + su + sv, o - su + sv });
                for (int i = 0; i < 4; i++) into.normals.Add(n);
                // facing out, whichever way the pair of axes turned
                bool outward = Vector3.Dot(Vector3.Cross(su, sv), n) > 0f;
                into.triangles.AddRange(outward ? new[] { first, first + 1, first + 2, first, first + 2, first + 3 } : new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
            }
        }

        Mesh Made(string name, List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            made.Add(mesh);
            return mesh;
        }

        static GameObject Show(Transform root, Mesh mesh, Material material, ShadowCastingMode shadows)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows;
            return go;
        }

        void Discard()
        {
            foreach (var mesh in made)
                if (mesh)
                {
                    if (Application.isPlaying) Destroy(mesh);
                    else DestroyImmediate(mesh);
                }
            made.Clear();
        }

        void OnDestroy() => Discard();
    }
}

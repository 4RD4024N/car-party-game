using System;
using System.Collections.Generic;
using CarParty.Impact;
using CarParty.Surfaces;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen.Game
{
    /// <summary>
    /// Makes the land round the track a harbour: the yard inside the course stays level, open sea lies outside it, a quay
    /// runs behind the outer barrier (broad at the corners and the start, for stands and people), and a hilly mainland
    /// rises on one side. Sits beside the Track Generator: land during its build, the quay's deck and walls after it.
    /// </summary>
    [DisallowMultipleComponent]
    public class HarbourQuay : MonoBehaviour, ITerrainShaper, ITrackBuildStep
    {
        const string RootName = "Quay";

        [Tooltip("The yard's outline (x, z from the generator), and its sides that face the sea: start and end (xy, zw).")]
        [SerializeField] List<Vector2> yard = new();
        [SerializeField] List<Vector4> openSides = new();
        [SerializeField] Material deck, wall, coping;
        [Header("Quay (m)")]
        [SerializeField] float width = 8f;
        [SerializeField] float broad = 16f;
        [SerializeField] float wallBottom = -5f;
        [SerializeField] float seabed = -14f;
        [Header("Peninsula: a neck of land west to the mainland (-x)")]
        [Tooltip("The neck reaches east to here, this far either side of z 0, and widens by the last number at the mainland (m).")]
        [SerializeField] float neckEnd = -150f;
        [SerializeField] float neckHalf = 122f, neckFlare = 70f;
        [SerializeField] float coast = -352f;
        [SerializeField] float coastWander = 14f;
        [Tooltip("The hills start this far inland and rise over the second number (m).")]
        [SerializeField] Vector2 inland = new(125f, 130f);
        [SerializeField] float hills = 60f;
        [SerializeField] int seed = 5;

        public const float DeckY = -0.02f, YardY = -0.07f;
        const float UnderDeck = -0.12f;

        readonly List<Mesh> made = new();
        // quay width behind the barrier per sample: left, right
        float[][] widths;
        TrackSample[] samples;
        CrossSection[] sections;

        public void Set(List<Vector2> yard, List<Vector4> openSides, Material deck, Material wall, Material coping)
        {
            this.yard = yard;
            this.openSides = openSides;
            this.deck = deck;
            this.wall = wall;
            this.coping = coping;
        }

        // ---- land

        float Wander(float along, float shift) => (Mathf.PerlinNoise(along / 48f + seed * 3.7f + shift, 0.5f) - 0.5f) * 2f;

        float CoastAt(float z) => coast + Wander(z, 0f) * coastWander;

        /// <summary>Metres in from the shore of the mainland or its neck; negative at sea.</summary>
        float Inshore(Vector2 p)
        {
            float main = CoastAt(p.y) - p.x;
            float flare = Mathf.SmoothStep(0f, 1f, (coast + 85f - p.x) / 85f) * neckFlare;
            float half = neckHalf + flare + Wander(p.x, p.y > 0f ? 20f : 40f) * 7f;
            return Mathf.Max(main, Mathf.Min(half - Mathf.Abs(p.y), neckEnd - p.x));
        }

        /// <summary>0 in the sea, 1 on the mainland and its neck.</summary>
        public float Mainland(Vector2 p) => Mathf.SmoothStep(0f, 1f, Inshore(p) / 9f);

        public bool InYard(Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = yard.Count - 1; i < yard.Count; j = i++)
                if (yard[i].y > p.y != yard[j].y > p.y && p.x < (yard[j].x - yard[i].x) * (p.y - yard[i].y) / (yard[j].y - yard[i].y) + yard[i].x)
                    inside = !inside;
            return inside;
        }

        void PlanWidths(TrackDistanceField field)
        {
            var result = GetComponent<TrackGenerator>().LastResult;
            samples = result.samples;
            sections = result.sections;
            int n = samples.Length;
            var line = new TrackLine(samples, true, result.length);
            widths = new[] { new float[n], new float[n] };
            for (int side = 0; side < 2; side++)
            {
                bool right = side == 1;
                var w = new float[n];
                for (int i = 0; i < n; i++) w[i] = width;
                void Broaden(int from, int to)
                {
                    for (int i = from, guard = 0; guard < n; guard++, i = line.Wrap(i + 1))
                    {
                        w[i] = broad;
                        if (i == to) break;
                    }
                }
                Broaden(DebrisPlanner.Advance(line, 0, -38f), DebrisPlanner.Advance(line, 0, 38f));
                foreach (var corner in result.analysis.corners)
                    if (corner.turnDegrees >= 40f && right != corner.direction > 0)
                        Broaden(DebrisPlanner.Advance(line, corner.entry, -14f), DebrisPlanner.Advance(line, corner.exit, 16f));
                w = line.Smooth(w, 14f);
                for (int i = 0; i < n; i++)
                {
                    var s = samples[i];
                    float outer = TrackDistanceField.Outer(s, sections[i], right);
                    Vector3 near = s.PointAt(right ? outer + 2.5f : -outer - 2.5f);
                    var at = new Vector2(near.x, near.z);
                    // no deck where the yard lies behind the barrier all the way out; where its edge runs across, they overlap
                    Vector3 end = s.PointAt(right ? outer + w[i] : -outer - w[i]);
                    bool yardNear = InYard(at), yardFar = InYard(new Vector2(end.x, end.z));
                    if ((yardNear && yardFar) || Mainland(at) > 0.97f)
                    {
                        w[i] = 0f;
                        continue;
                    }
                    if (yardFar)
                        for (float d = 3f; d < w[i]; d += 1f)
                        {
                            Vector3 p = s.PointAt(right ? outer + d : -outer - d);
                            if (InYard(new Vector2(p.x, p.z))) w[i] = d + 1f;
                        }
                    // on the inside of a bend the deck may not fold over itself
                    bool inside = (right && s.curvature > 0f) || (!right && s.curvature < 0f);
                    if (inside) w[i] = Mathf.Min(w[i], Mathf.Max(0f, 0.85f / Mathf.Max(1e-4f, Mathf.Abs(s.curvature)) - outer));
                    // nor lie over another stretch's
                    for (float d = 3f; d <= w[i]; d += 1f)
                    {
                        Vector3 p = s.PointAt(right ? outer + d : -outer - d);
                        int x = Mathf.RoundToInt((p.x - field.origin.x) / field.size.x * (field.resolution - 1));
                        int z = Mathf.RoundToInt((p.z - field.origin.y) / field.size.y * (field.resolution - 1));
                        if (x < 0 || z < 0 || x >= field.resolution || z >= field.resolution) break;
                        ref var cell = ref field.At(x, z);
                        if (cell.segment < 0 || cell.beyond >= d - 2.5f) continue;
                        w[i] = d;
                        break;
                    }
                }
                widths[side] = w;
            }
        }

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hillsAt)
        {
            PlanWidths(field);
            int res = field.resolution;
            float level = 0f;
            foreach (var s in samples) level += s.position.y / samples.Length;
            var crossings = new List<float>();
            float ox = seed * 13.1f, oz = seed * 7.7f;
            for (int z = 0; z < res; z++)
            {
                // the yard's span on this row, so no cell has to look at the whole outline
                crossings.Clear();
                float rowZ = field.PointOf(0, z).y;
                for (int i = 0, j = yard.Count - 1; i < yard.Count; j = i++)
                    if (yard[i].y > rowZ != yard[j].y > rowZ)
                        crossings.Add((yard[j].x - yard[i].x) * (rowZ - yard[i].y) / (yard[j].y - yard[i].y) + yard[i].x);
                crossings.Sort();
                int crossed = 0;
                for (int x = 0; x < res; x++)
                {
                    var p = field.PointOf(x, z);
                    while (crossed < crossings.Count && crossings[crossed] < p.x) crossed++;
                    ref var cell = ref field.At(x, z);
                    if (cell.segment >= 0 && cell.beyond <= -0.5f) continue; // the track's own bed
                    if (crossed % 2 == 1 && !ByOpenSide(p, 1.6f))
                    {
                        heights[z, x] = level + YardY - 0.07f;
                        continue;
                    }
                    if (cell.segment >= 0 && cell.beyond < widths[cell.lateral > 0f ? 1 : 0][cell.segment] - 2f)
                    {
                        heights[z, x] = level + UnderDeck;
                        continue;
                    }
                    float land = Mainland(p);
                    float floor = level + seabed + Mathf.PerlinNoise(p.x / 40f + ox, p.y / 40f + oz) * 4f;
                    if (land <= 0f)
                    {
                        heights[z, x] = floor;
                        continue;
                    }
                    float back = Mathf.SmoothStep(0f, 1f, (CoastAt(p.y) - inland.x - p.x) / inland.y);
                    float ridge = 1f - Mathf.Abs(Mathf.PerlinNoise(p.x / 190f + oz, p.y / 190f + ox) * 2f - 1f);
                    float rise = back * hills * (0.25f + 0.75f * ridge * ridge);
                    // levelled for the works; only the hills behind the town roll
                    heights[z, x] = Mathf.Lerp(floor, level + UnderDeck + rise, land);
                }
            }
        }

        bool ByOpenSide(Vector2 p, float reach)
        {
            foreach (var side in openSides)
                if (Distance(p, new Vector2(side.x, side.y), new Vector2(side.z, side.w)) < reach) return true;
            return false;
        }

        static float Distance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            return (a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f)) - p).magnitude;
        }

        // ---- deck

        /// <summary>Deck height under a spot (from the generator), or null off the deck. Valid once the track is built.</summary>
        public float? DeckAt(Vector2 p)
        {
            if (samples == null) return null;
            float best = float.MaxValue;
            int at = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float d = (new Vector2(samples[i].position.x, samples[i].position.z) - p).sqrMagnitude;
                if (d < best) (best, at) = (d, i);
            }
            var s = samples[at];
            bool right = Vector3.Dot(new Vector3(p.x, s.position.y, p.y) - s.position, s.right) > 0f;
            float beyond = Mathf.Sqrt(best) - TrackDistanceField.Outer(s, sections[at], right);
            return beyond <= widths[right ? 1 : 0][at] + 0.3f && widths[right ? 1 : 0][at] > 0.5f ? s.position.y + DeckY : null;
        }

        /// <summary>How far out to sea a spot is (m), 0 or less on the quay, the yard or the mainland. Valid once the track is built.</summary>
        public float SeaDistance(Vector2 p)
        {
            if (InYard(p) || samples == null) return -1f;
            float best = 5f - Inshore(p);
            for (int i = 0; i < samples.Length; i++)
            {
                var s = samples[i];
                Vector2 d = p - new Vector2(s.position.x, s.position.z);
                bool right = d.x * s.right.x + d.y * s.right.z > 0f;
                best = Mathf.Min(best, d.magnitude - TrackDistanceField.Outer(s, sections[i], right) - widths[right ? 1 : 0][i]);
            }
            foreach (var side in openSides)
                best = Mathf.Min(best, Distance(p, new Vector2(side.x, side.y), new Vector2(side.z, side.w)));
            return best;
        }

        public void OnTrackBuilt(TrackGenerator generator, TrackBuildResult result, IReadOnlyList<GameObject> roadChunks)
        {
            Discard();
            var generated = generator.transform.Find(TrackGenerator.GeneratedRootName);
            var old = generated ? generated.Find(RootName) : null;
            if (old) Destroy(old.gameObject, now: !Application.isPlaying);
            if (!generated || widths == null) return;
            var root = new GameObject(RootName).transform;
            root.SetParent(generated, false);
            var ground = DriveSurfaceRegistry.Instance ? DriveSurfaceRegistry.Instance.Find("Concrete") : null;
            if (!ground) Debug.LogError("[HarbourQuay] no Concrete drive surface.");

            int n = samples.Length;
            for (int side = 0; side < 2; side++)
            {
                var w = widths[side];
                int first = Array.FindIndex(w, v => v <= 0.5f);
                bool all = first < 0;
                if (all) first = 0;
                for (int k = 0; k < n; k++)
                {
                    int from = (first + k) % n;
                    if (w[from] <= 0.5f) continue;
                    int count = 1;
                    while (count <= (all ? n : n - 1) && k + count <= n && w[(from + count) % n] > 0.5f && count < 60) count++;
                    // pieces share their end station; a run that really ends is closed with a wall
                    bool opens = !all && w[(from - 1 + n) % n] <= 0.5f, closes = w[(from + count) % n] <= 0.5f;
                    int last = closes ? count - 1 : count;
                    if (last >= 1) Piece(root, side == 1, from, last, opens, closes, ground);
                    k += count - 1;
                }
            }
            if (result.terrain) ClearMadeGround(result.terrain.terrainData, result.terrain.transform.position - generator.transform.position);
            DriveSurfaces.Forget();
        }

        /// <summary>Nothing grows on the yard or the quay: only the mainland keeps its trees and grass.</summary>
        void ClearMadeGround(TerrainData data, Vector3 origin)
        {
            bool Bare(float x, float z)
            {
                var p = new Vector2(origin.x + x * data.size.x, origin.z + z * data.size.z);
                return Mainland(p) < 0.9f || InYard(p);
            }
            data.SetTreeInstances(Array.FindAll(data.treeInstances, t => !Bare(t.position.x, t.position.z)), false);
            int res = data.detailResolution, layers = data.detailPrototypes.Length;
            if (res == 0 || layers == 0) return;
            // the yard lies east of the coast except along the track: coast first, it is the cheap test
            var bare = new bool[res, res];
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++) bare[z, x] = Bare((x + 0.5f) / res, (z + 0.5f) / res);
            for (int l = 0; l < layers; l++)
            {
                var map = data.GetDetailLayer(0, 0, res, res, l);
                for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                    if (bare[z, x]) map[z, x] = 0;
                data.SetDetailLayer(0, 0, l, map);
            }
        }

        static void Destroy(GameObject go, bool now)
        {
            if (now) DestroyImmediate(go);
            else UnityEngine.Object.Destroy(go);
        }

        void Piece(Transform root, bool right, int from, int count, bool opens, bool closes, DriveSurface ground)
        {
            const float Kerb = 0.6f, KerbHeight = 0.22f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var parts = new[] { new List<int>(), new List<int>(), new List<int>() };
            int n = samples.Length;
            float side = right ? 1f : -1f;

            void Quad(int part, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < 1e-8f) normal = Vector3.Cross(c - a, d - a);
                if (normal.sqrMagnitude < 1e-8f) return;
                if (Vector3.Dot(normal, facing) < 0f)
                {
                    (b, d) = (d, b);
                    normal = -normal;
                }
                normal.Normalize();
                int i = vertices.Count;
                foreach (var v in new[] { a, b, c, d })
                {
                    vertices.Add(v);
                    normals.Add(normal);
                    uvs.Add(Mathf.Abs(normal.y) > 0.5f ? new Vector2(v.x, v.z) / 6f : new Vector2((v.x + v.z) / 6f, v.y / 6f));
                }
                parts[part].AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            (Vector3 inner, Vector3 outer, Vector3 out1) At(int k)
            {
                int i = (from + k) % n;
                var s = samples[i];
                float edge = TrackDistanceField.Outer(s, sections[i], right);
                Vector3 lift = Vector3.up * DeckY;
                return (s.PointAt(side * (edge - 0.3f)) + lift, s.PointAt(side * (edge + widths[right ? 1 : 0][i])) + lift,
                    Vector3.ProjectOnPlane(s.right * side, Vector3.up).normalized);
            }
            Vector3 up = Vector3.up * KerbHeight, down = Vector3.up * wallBottom;
            void End(int k, Vector3 facing)
            {
                var (inner, outer, _) = At(k);
                Quad(1, inner, outer, outer + down, inner + down, facing);
            }
            for (int k = 0; k < count; k++)
            {
                var (a0, a1, outA) = At(k);
                var (b0, b1, outB) = At(k + 1);
                Vector3 outward = outA + outB;
                Vector3 ka = a1 - outA * Kerb, kb = b1 - outB * Kerb;
                Quad(0, a0, b0, kb, ka, Vector3.up);
                Quad(2, ka, kb, kb + up, ka + up, -outward);
                Quad(2, ka + up, kb + up, b1 + up, a1 + up, Vector3.up);
                Quad(2, a1 + up, b1 + up, b1 - up, a1 - up, outward);
                Quad(1, a1 - up, b1 - up, b1 + down, a1 + down, outward);
            }
            var (startInner, startOuter, _) = At(0);
            Vector3 along = samples[(from + 1) % n].position - samples[from].position;
            if (opens) End(0, -along);
            if (closes) End(count, samples[(from + count) % n].position - samples[(from + count - 1) % n].position);

            var mesh = new Mesh { name = "Quay" };
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 3;
            for (int i = 0; i < 3; i++) mesh.SetTriangles(parts[i], i);
            mesh.RecalculateBounds();
            made.Add(mesh);

            var go = new GameObject($"Quay_{(right ? "R" : "L")}_{from:000}");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { deck, wall, coping };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            ImpactSurfaceTag.Set(go, ImpactSurface.Concrete);
            if (ground) DriveSurfaceTag.Set(go, ground);
        }

        void Discard()
        {
            foreach (var mesh in made)
                if (mesh)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(mesh);
                    else DestroyImmediate(mesh);
                }
            made.Clear();
        }

        void OnDestroy() => Discard();
    }
}

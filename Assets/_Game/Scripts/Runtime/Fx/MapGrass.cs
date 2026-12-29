using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Fx
{
    /// <summary>Short grass tufts round the camera wherever the ground is grass (by its drive surface), drawn instanced and
    /// shrinking away by 34 m. The terrain of the race tracks has its own grass. Both are thinned or off by the Grass setting.</summary>
    public sealed class MapGrass : MonoBehaviour
    {
        const float Cell = 1.6f;
        const float Radius = 34f;
        const int TuftsPerCell = 3;
        const int RaysPerFrame = 160;
        const float Rebuild = 1.5f;     // m the camera moves before the drawn set is gathered again

        static readonly int GrassLushId = Shader.PropertyToID("_GrassLush"), GrassDryId = Shader.PropertyToID("_GrassDry"),
            GrassDarkId = Shader.PropertyToID("_GrassDark"), DryAmountId = Shader.PropertyToID("_DryAmount");

        // per cell: its tufts, or none (looked at and not grass)
        readonly Dictionary<Vector2Int, Matrix4x4[]> cells = new();
        readonly Queue<Vector2Int> pending = new();
        readonly HashSet<Vector2Int> queued = new();
        readonly List<Matrix4x4> drawn = new();
        readonly Matrix4x4[] batch = new Matrix4x4[1023];
        readonly RaycastHit[] hits = new RaycastHit[8];
        Mesh tuft;
        Material material;
        Vector3 gatheredAt = new(float.MaxValue, 0f, 0f);
        bool mapWasReady;
        float gatheredShare = -1f;
        float top;
        // the share the terrains' own tufts were last thinned to
        float terrainShare = 1f;

        void LateUpdate()
        {
            if (!MapLook.Ready)
            {
                if (mapWasReady) Forget();
                mapWasReady = false;
                return;
            }
            if (!mapWasReady) Begin();
            mapWasReady = true;
            float share = GraphicsOptions.Grass.Value;
            if (share != terrainShare)
            {
                terrainShare = share;
                foreach (var land in Terrain.activeTerrains) land.detailObjectDensity = share;
            }
            if (share <= 0f || !material) return;
            var cam = Camera.main;
            if (!cam) return;
            Vector3 eye = cam.transform.position;
            Look(eye);
            if ((eye - gatheredAt).sqrMagnitude > Rebuild * Rebuild || pending.Count > 0 || share != gatheredShare) Gather(eye, share);
            Draw(cam);
        }

        static readonly Vector2Int Nowhere = new(int.MinValue, int.MinValue);
        Vector2Int lookedFrom = Nowhere;

        void Forget()
        {
            lookedFrom = Nowhere;
            cells.Clear();
            pending.Clear();
            queued.Clear();
            drawn.Clear();
            gatheredAt = new Vector3(float.MaxValue, 0f, 0f);
        }

        void Begin()
        {
            Forget();
            terrainShare = -1f;
            var b = MapLook.MapBounds;
            top = b.max.y + 5f;
            if (!tuft) tuft = TuftMesh();
            if (!material)
            {
                var shader = Shader.Find("Hidden/CarParty/Map Grass");
                if (!shader) return;
                material = new Material(shader) { name = "MapGrass", hideFlags = HideFlags.DontSave, enableInstancing = true };
            }
            // the tufts take the grass colours the map's own ground is drawn in
            foreach (var r in FindObjectsByType<MeshRenderer>())
            {
                var m = r.sharedMaterial;
                if (!m || !m.shader || m.shader.name != "CarParty/Map Track Palette" || !m.HasProperty(GrassLushId)) continue;
                material.SetColor(GrassLushId, m.GetColor(GrassLushId));
                material.SetColor(GrassDryId, m.GetColor(GrassDryId));
                material.SetColor(GrassDarkId, m.GetColor(GrassDarkId));
                material.SetFloat(DryAmountId, m.GetFloat(DryAmountId));
                break;
            }
        }

        // cells within reach not yet looked at go in the queue, nearest first by ring
        void Look(Vector3 eye)
        {
            var centre = Key(eye);
            int span = Mathf.CeilToInt(Radius / Cell);
            // in the same cell everything within reach is known or queued already
            bool moved = centre != lookedFrom;
            lookedFrom = centre;
            for (int ring = 0; moved && ring <= span; ring++)
            for (int dz = -ring; dz <= ring; dz++)
            for (int dx = -ring; dx <= ring; dx++)
            {
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != ring) continue;
                var k = new Vector2Int(centre.x + dx, centre.y + dz);
                if (!cells.ContainsKey(k) && queued.Add(k)) pending.Enqueue(k);
            }
            for (int i = 0; i < RaysPerFrame && pending.Count > 0; i++)
            {
                var k = pending.Dequeue();
                queued.Remove(k);
                cells[k] = Plant(k);
            }
        }

        static Vector2Int Key(Vector3 p) => new(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));

        // one ray per cell: on level grass (not the race terrain) its tufts stand at hashed spots on that plane
        Matrix4x4[] Plant(Vector2Int k)
        {
            var from = new Vector3((k.x + 0.5f) * Cell, top, (k.y + 0.5f) * Cell);
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, top - MapLook.MapBounds.min.y + 10f, ~0, QueryTriggerInteraction.Ignore);
            int best = -1;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].rigidbody && !hits[i].rigidbody.isKinematic) continue;
                if (best < 0 || hits[i].distance < hits[best].distance) best = i;
            }
            if (best < 0) return null;
            var hit = hits[best];
            if (hit.normal.y < 0.82f || hit.collider is TerrainCollider) return null;
            var surface = Surfaces.DriveSurfaces.Of(hit);
            if (!surface || surface.name != "Grass") return null;

            var tufts = new Matrix4x4[TuftsPerCell];
            var normal = hit.normal;
            for (int i = 0; i < TuftsPerCell; i++)
            {
                float h1 = Hash(k.x * 7.1f + i * 3.3f, k.y * 5.3f), h2 = Hash(k.y * 4.7f + i * 1.9f, k.x * 6.1f), h3 = Hash(k.x + k.y * 13f, i * 9f);
                var p = new Vector3((k.x + h1) * Cell, 0f, (k.y + h2) * Cell);
                // on the hit's plane
                p.y = hit.point.y - ((p.x - hit.point.x) * normal.x + (p.z - hit.point.z) * normal.z) / normal.y - 0.02f;
                var rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, h3 * 360f, 0f);
                float size = Mathf.Lerp(0.75f, 1.25f, Hash(h1 * 31f, h2 * 17f));
                tufts[i] = Matrix4x4.TRS(p, rotation, Vector3.one * size);
            }
            return tufts;
        }

        static float Hash(float x, float y)
        {
            float h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.547f;
            return h - Mathf.Floor(h);
        }

        void Gather(Vector3 eye, float share)
        {
            gatheredAt = eye;
            gatheredShare = share;
            drawn.Clear();
            var centre = Key(eye);
            int span = Mathf.CeilToInt(Radius / Cell);
            float reach = Radius * Radius;
            for (int dz = -span; dz <= span; dz++)
            for (int dx = -span; dx <= span; dx++)
            {
                if (!cells.TryGetValue(new Vector2Int(centre.x + dx, centre.y + dz), out var tufts) || tufts == null) continue;
                var c = tufts[0].GetColumn(3);
                if ((c.x - eye.x) * (c.x - eye.x) + (c.z - eye.z) * (c.z - eye.z) > reach) continue;
                // fewer tufts in every cell rather than a shorter reach: the edge stays the shader's soft fade
                int take = share >= 1f ? tufts.Length : Mathf.Max(1, Mathf.CeilToInt(tufts.Length * share));
                for (int i = 0; i < take; i++) drawn.Add(tufts[i]);
            }
        }

        void Draw(Camera cam)
        {
            if (drawn.Count == 0) return;
            var rp = new RenderParams(material)
            {
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true,
                worldBounds = new Bounds(cam.transform.position, Vector3.one * (Radius * 2f + 10f)),
                layer = 0,
            };
            for (int start = 0; start < drawn.Count; start += batch.Length)
            {
                int count = Mathf.Min(batch.Length, drawn.Count - start);
                drawn.CopyTo(start, batch, 0, count);
                Graphics.RenderMeshInstanced(rp, tuft, 0, batch, count);
            }
        }

        // a tuft: seven blades fanned round its root, each a narrow tapering pair of triangles; colour r is the share up the blade
        static Mesh TuftMesh()
        {
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            const int blades = 7;
            for (int i = 0; i < blades; i++)
            {
                float a = i * Mathf.PI * 2f / blades + Hash(i, 3f) * 0.6f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var side = new Vector3(-dir.z, 0f, dir.x);
                float h = Mathf.Lerp(0.22f, 0.38f, Hash(i * 2.1f, 7f));
                float lean = Mathf.Lerp(0.05f, 0.14f, Hash(i, 9.3f));
                var root = dir * 0.06f;
                var tip = root + dir * lean + Vector3.up * h;
                var mid = root + dir * (lean * 0.4f) + Vector3.up * (h * 0.55f);
                float w = 0.035f;
                int v = verts.Count;
                verts.Add(root - side * w); verts.Add(root + side * w);
                verts.Add(mid - side * w * 0.6f); verts.Add(mid + side * w * 0.6f);
                verts.Add(tip);
                cols.Add(new Color(0f, 0f, 0f)); cols.Add(new Color(0f, 0f, 0f));
                cols.Add(new Color(0.55f, 0f, 0f)); cols.Add(new Color(0.55f, 0f, 0f));
                cols.Add(new Color(1f, 0f, 0f));
                tris.Add(v); tris.Add(v + 2); tris.Add(v + 1);
                tris.Add(v + 1); tris.Add(v + 2); tris.Add(v + 3);
                tris.Add(v + 2); tris.Add(v + 4); tris.Add(v + 3);
            }
            var mesh = new Mesh { name = "MapGrassTuft", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(new Vector3(0f, 0.2f, 0f), new Vector3(0.6f, 0.5f, 0.6f));
            return mesh;
        }
    }
}

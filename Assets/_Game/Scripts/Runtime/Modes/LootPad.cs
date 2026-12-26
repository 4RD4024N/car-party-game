using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The ring round a loot bag a robber has to stand in, with a dial that fills as the bag is loaded (<see cref="CopsRules.Load"/>). Follows the ground: kerbs and hills run through some.</summary>
    public sealed class LootPad
    {
        const int Cells = 12;
        const float Lift = 0.06f, MostStep = 0.8f;
        // the shader's outer line lies at this share of the square
        const float LineAt = 0.95f;
        static readonly Color Gold = new(1f, 0.72f, 0.16f, 1f);
        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        static readonly RaycastHit[] Hits = new RaycastHit[8];

        readonly GameObject ring;
        readonly Material material;
        readonly Mesh mesh;
        float target, shown;

        public LootPad(Transform bag, float radius)
        {
            var shader = Shader.Find("CarParty/Night Task Pad");
            material = shader && shader.isSupported ? new Material(shader) { name = "LootPad" } : ArenaKit.Glow(new Color(Gold.r, Gold.g, Gold.b, 0.4f), 0.9f);
            if (material.HasProperty("_Strength"))
            {
                material.SetColor("_Color", Gold);
                material.SetFloat("_Strength", 2.2f);
                material.SetFloat(ProgressId, 0f);
            }
            mesh = Ground(bag.position, radius / LineAt);
            ring = new GameObject("Pad");
            // LootState bobs the first child: this one stays last
            ring.transform.SetParent(bag, false);
            ring.transform.SetPositionAndRotation(bag.position, Quaternion.identity);
            ring.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = ring.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Its bag went with the map it lay on.</summary>
        public bool Gone => !ring;

        public void SetLoad(float share) => target = share;

        /// <summary>The host tells in steps: run between them.</summary>
        public void Tick(float delta)
        {
            if (shown == target) return;
            shown = Mathf.MoveTowards(shown, target, delta);
            if (material) material.SetFloat(ProgressId, shown);
        }

        public void Empty()
        {
            target = shown = 0f;
            if (material) material.SetFloat(ProgressId, 0f);
        }

        public void Destroy()
        {
            if (ring) Object.Destroy(ring);
            if (material) Object.Destroy(material);
            if (mesh) Object.Destroy(mesh);
        }

        static Mesh Ground(Vector3 middle, float half)
        {
            const int side = Cells + 1;
            var points = new Vector3[side * side];
            var uvs = new Vector2[points.Length];
            for (int z = 0, i = 0; z < side; z++)
                for (int x = 0; x < side; x++, i++)
                {
                    uvs[i] = new Vector2((float)x / Cells, (float)z / Cells);
                    var at = new Vector3((uvs[i].x * 2f - 1f) * half, 0f, (uvs[i].y * 2f - 1f) * half);
                    at.y = Height(middle + at, middle.y) - middle.y + Lift;
                    points[i] = at;
                }
            var triangles = new int[Cells * Cells * 6];
            for (int z = 0, t = 0; z < Cells; z++)
                for (int x = 0; x < Cells; x++)
                {
                    int a = z * side + x, b = a + 1, c = a + side, d = c + 1;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }
            var mesh = new Mesh { name = "LootPad", vertices = points, uv = uvs, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        // the ground cars drive on near the bag's height: not a bench or a planter on it
        static float Height(Vector3 at, float level)
        {
            int count = Physics.RaycastNonAlloc(new Vector3(at.x, level + MostStep * 2f, at.z), Vector3.down, Hits, MostStep * 3f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            for (int i = 0; i < count; i++)
                if (Mathf.Abs(Hits[i].point.y - level) < MostStep && Hits[i].collider.GetComponentInParent<DriveSurfaceTag>()) best = Mathf.Max(best, Hits[i].point.y);
            return best > float.MinValue ? best : level;
        }
    }
}

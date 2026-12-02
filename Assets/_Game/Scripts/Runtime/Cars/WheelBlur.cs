using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Spinning rims blur: over each wheel's outer face a disc (CarParty/Wheel Blur) of the rim's own tone, in rings -
    /// a darker hub, the smeared spokes, the bright lip - that fades in as the wheel spins up. At speed the spokes stop
    /// strobing backwards and read as a turning wheel. Only the look: from the wheel's tread speed and the car's own
    /// movement, on every machine.
    /// </summary>
    [DisallowMultipleComponent]
    public class WheelBlur : MonoBehaviour
    {
        // Wheel spin (rad/s) where the blur starts showing and where it is full (a 0.33 m wheel: about 17 and 55 km/h).
        const float StartSpin = 14f, FullSpin = 46f;
        const float MaxAlpha = 0.82f;
        // The disc's radius over the tyre's: about the rim's.
        const float RimShare = 0.66f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), BaseMapId = Shader.PropertyToID("_BaseMap");
        static Mesh discMesh;
        static Texture2D ringTexture;
        static Shader shader;

        class Disc
        {
            public CarController.Wheel wheel;
            public Transform visual;
            public GameObject gameObject;
            public Material material;
            public Color tint;
            public float radius;
        }

        readonly List<Disc> discs = new();
        CarController car;
        Vector3 lastPosition;
        float speed;

        void Awake() => car = GetComponent<CarController>();

        void OnEnable() => lastPosition = transform.position;

        void OnDestroy() => Clear();

        void Clear()
        {
            foreach (var d in discs)
            {
                if (d.gameObject) Destroy(d.gameObject);
                if (d.material) Destroy(d.material);
            }
            discs.Clear();
        }

        void LateUpdate()
        {
            if (!car) return;
            float dt = Time.deltaTime;
            Vector3 position = transform.position;
            if (dt > 0f)
            {
                float raw = Vector3.Distance(position, lastPosition) / dt;
                speed = raw > 120f ? speed : Mathf.Lerp(speed, raw, 1f - Mathf.Exp(-dt / 0.08f));
            }
            lastPosition = position;
            if (!Bound()) Bind();

            foreach (var d in discs)
            {
                if (!d.gameObject) continue;
                float tread = Mathf.Max(Mathf.Abs(d.wheel.rollingSpeed), d.wheel.grounded ? speed : 0f);
                float spin = car.IsInWorld ? tread / d.radius : 0f;
                float alpha = MaxAlpha * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(StartSpin, FullSpin, spin));
                bool show = alpha > 0.01f;
                if (d.gameObject.activeSelf != show) d.gameObject.SetActive(show);
                if (show) d.material.SetColor(BaseColorId, new Color(d.tint.r, d.tint.g, d.tint.b, alpha));
            }
        }

        // Still on the wheels the car has now (a new body brings new ones).
        bool Bound()
        {
            var wheels = car.Wheels;
            if (discs.Count == 0) return wheels.Count == 0 || !wheels[0].visual;
            if (discs.Count != wheels.Count) return false;
            for (int i = 0; i < discs.Count; i++)
                if (discs[i].visual != wheels[i].visual) return false;
            return true;
        }

        void Bind()
        {
            Clear();
            if (!shader) shader = Shader.Find("CarParty/Wheel Blur");
            foreach (var wheel in car.Wheels)
            {
                var d = new Disc { wheel = wheel, visual = wheel.visual };
                discs.Add(d);
                if (!wheel.visual || !shader) continue;
                var filter = wheel.visual.GetComponentInChildren<MeshFilter>();
                if (!filter || !filter.sharedMesh) continue;
                Bounds b = filter.sharedMesh.bounds;
                // The axle is along the mesh's X (ARABA_MODELI_TEKNIK.md section 4): the outer face is on the side away
                // from the car's middle.
                float outward = Mathf.Sign(filter.transform.InverseTransformDirection(transform.right).x
                                           * transform.InverseTransformPoint(filter.transform.TransformPoint(b.center)).x);
                if (outward == 0f) outward = 1f;
                float tyre = Mathf.Max(b.extents.y, b.extents.z);
                var go = new GameObject("WheelBlur", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(filter.transform, false);
                go.transform.localPosition = b.center + new Vector3(outward * (b.extents.x + 0.003f / Mathf.Max(1e-4f, filter.transform.lossyScale.x)), 0f, 0f);
                go.transform.localScale = new Vector3(outward, tyre * RimShare, tyre * RimShare);
                go.GetComponent<MeshFilter>().sharedMesh = DiscMesh();
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                d.material = new Material(shader) { name = "WheelBlur (instance)" };
                d.material.SetTexture(BaseMapId, RingTexture());
                d.tint = RimTone(filter.GetComponent<Renderer>());
                renderer.sharedMaterial = d.material;
                d.gameObject = go;
                d.radius = Mathf.Max(0.15f, tyre * filter.transform.lossyScale.y);
                go.SetActive(false);
            }
        }

        // The rim's tone: the lightest of the wheel's materials that is not the tyre's rubber.
        static Color RimTone(Renderer renderer)
        {
            Color best = new(0.62f, 0.63f, 0.65f);
            float bestLuma = -1f;
            if (!renderer) return best;
            foreach (var m in renderer.sharedMaterials)
            {
                if (!m || !m.HasProperty(BaseColorId)) continue;
                string n = m.name.ToLowerInvariant();
                if (n.Contains("tyre") || n.Contains("tire") || n.Contains("rubber")) continue;
                Color c = m.GetColor(BaseColorId);
                float luma = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                if (luma > bestLuma) { bestLuma = luma; best = c; }
            }
            return bestLuma < 0.04f ? new Color(0.25f, 0.25f, 0.27f) : best;
        }

        // A unit disc in the YZ plane facing +X, its UVs over the ring texture.
        static Mesh DiscMesh()
        {
            if (discMesh) return discMesh;
            const int n = 32;
            var vertices = new Vector3[n + 1];
            var uv = new Vector2[n + 1];
            var normals = new Vector3[n + 1];
            var triangles = new int[n * 3];
            vertices[0] = Vector3.zero;
            uv[0] = new Vector2(0.5f, 0.5f);
            normals[0] = Vector3.right;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                vertices[i + 1] = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                uv[i + 1] = new Vector2(0.5f + 0.5f * Mathf.Cos(a), 0.5f + 0.5f * Mathf.Sin(a));
                normals[i + 1] = Vector3.right;
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = (i + 1) % n + 1;
            }
            discMesh = new Mesh { name = "WheelBlurDisc", vertices = vertices, uv = uv, normals = normals, triangles = triangles };
            discMesh.RecalculateBounds();
            return discMesh;
        }

        // The rings, white (tinted by the rim's tone): hub, smeared spokes with faint grooves, the bright lip, a soft edge.
        static Texture2D RingTexture()
        {
            if (ringTexture) return ringTexture;
            const int size = 128;
            ringTexture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "WheelBlurRings", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float tone, alpha;
                if (r < 0.10f) { tone = 0.80f; alpha = 1f; }                                   // the centre cap
                else if (r < 0.22f) { tone = 0.45f; alpha = 1f; }                              // the hub and its nuts, smeared
                else if (r < 0.84f)
                {
                    tone = 0.78f + 0.06f * Mathf.Sin(r * 70f);                                 // the spokes, smeared to grooves
                    alpha = 0.78f + 0.12f * Mathf.InverseLerp(0.22f, 0.84f, r);
                }
                else if (r < 0.95f) { tone = 0.95f; alpha = 1f; }                              // the rim's lip
                else { tone = 0.35f; alpha = Mathf.InverseLerp(1f, 0.95f, r); }                // into the tyre
                pixels[y * size + x] = new Color(tone, tone, tone, alpha);
            }
            ringTexture.SetPixels32(pixels);
            ringTexture.Apply(true, true);
            return ringTexture;
        }
    }
}

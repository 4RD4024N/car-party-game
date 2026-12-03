using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Spinning rims blur: over each wheel's outer face a disc (CarParty/Wheel Blur) of the rim's own colour - as it
    /// looks, painted or stock, a little faded, never a grey veil over it - that fades in as the wheel spins up. At speed the spokes stop
    /// strobing backwards and read as a turning wheel. Only the look: from the wheel's tread speed and the car's own
    /// movement, on every machine.
    /// </summary>
    [DisallowMultipleComponent]
    public class WheelBlur : MonoBehaviour
    {
        // Wheel spin (rad/s) where the blur starts showing and where it is full (a 0.33 m wheel: about 20 and 95 km/h).
        const float StartSpin = 17f, FullSpin = 80f;
        const float MaxAlpha = 0.42f;
        // The blur's colour: the rim's, this much toward its own grey and toward white (a smeared wheel reads paler).
        const float Fade = 0.18f, Lift = 0.06f;
        // When the rim cannot be measured from the mesh: the disc's radius over the tyre's.
        const float RimShare = 0.66f;
        // How far in front of the spokes' face the disc sits (metres): just enough not to fight with them.
        const float FaceGap = 0.002f;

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
            public Renderer rim;
        }

        readonly List<Disc> discs = new();
        CarController car;
        CarVisuals visuals;
        int rimVersion = -1;
        Vector3 lastPosition;
        float speed;

        void Awake()
        {
            car = GetComponent<CarController>();
            visuals = GetComponent<CarVisuals>();
        }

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
            if (visuals && visuals.RimVersion != rimVersion)
            {
                rimVersion = visuals.RimVersion;
                foreach (var d in discs) if (d.rim) d.tint = RimTone(d.rim);
            }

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
                var renderer0 = filter.GetComponent<Renderer>();
                float scaleX = Mathf.Max(1e-4f, Mathf.Abs(filter.transform.lossyScale.x));
                if (!MeasureRim(filter.sharedMesh, renderer0, b.center, outward, out float rimRadius, out float face))
                {
                    rimRadius = tyre * RimShare;
                    face = b.extents.x;
                }
                var go = new GameObject("WheelBlur", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(filter.transform, false);
                go.transform.localPosition = b.center + new Vector3(outward * (face + FaceGap / scaleX), 0f, 0f);
                go.transform.localScale = new Vector3(outward, rimRadius, rimRadius);
                go.GetComponent<MeshFilter>().sharedMesh = DiscMesh();
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                d.material = new Material(shader) { name = "WheelBlur (instance)" };
                d.material.SetTexture(BaseMapId, RingTexture());
                d.rim = renderer0;
                d.tint = RimTone(renderer0);
                renderer.sharedMaterial = d.material;
                d.gameObject = go;
                d.radius = Mathf.Max(0.15f, tyre * filter.transform.lossyScale.y);
                go.SetActive(false);
            }
        }

        // The rim from the mesh itself: its radius (the furthest rim vertex from the axle) and the depth of its spokes'
        // face (how far out of the wheel's centre, along the axle, the spokes and hub stand). The disc goes on that face,
        // inside the lip and the tyre's sidewall, so no gap shows between the blur and the wheel.
        static readonly List<Vector3> Vertices = new();
        static readonly List<int> Indices = new();
        static readonly List<float> Depths = new();

        static bool MeasureRim(Mesh mesh, Renderer renderer, Vector3 centre, float outward, out float radius, out float face)
        {
            radius = face = 0f;
            if (!mesh || !mesh.isReadable) return false;
            mesh.GetVertices(Vertices);
            var materials = renderer ? renderer.sharedMaterials : null;
            float tyreRadius = 0f;
            foreach (var v in Vertices) tyreRadius = Mathf.Max(tyreRadius, Radial(v, centre));
            if (tyreRadius <= 0f) return false;

            // The rim's vertices: those of the submeshes that are not the tyre's rubber; with one material, those well
            // inside the tread.
            var rim = new List<Vector3>();
            bool split = materials != null && materials.Length == mesh.subMeshCount && mesh.subMeshCount > 1;
            if (split)
            {
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var m = materials[s];
                    string n = m ? m.name.ToLowerInvariant() : "";
                    if (n.Contains("tyre") || n.Contains("tire") || n.Contains("rubber")) continue;
                    mesh.GetIndices(Indices, s);
                    foreach (int i in Indices) rim.Add(Vertices[i]);
                }
            }
            if (rim.Count < 8)
            {
                rim.Clear();
                foreach (var v in Vertices) if (Radial(v, centre) < tyreRadius * 0.72f) rim.Add(v);
            }
            if (rim.Count < 8) return false;

            foreach (var v in rim) radius = Mathf.Max(radius, Radial(v, centre));
            radius = Mathf.Min(radius, tyreRadius * 0.9f);
            // The spokes' face: the outer side of what lies between the hub and the lip (most of it, not the odd cap
            // or nut standing proud).
            Depths.Clear();
            foreach (var v in rim)
            {
                float r = Radial(v, centre);
                if (r > radius * 0.2f && r < radius * 0.85f) Depths.Add((v.x - centre.x) * outward);
            }
            if (Depths.Count < 4) return false;
            Depths.Sort();
            face = Depths[Mathf.Clamp(Mathf.RoundToInt((Depths.Count - 1) * 0.9f), 0, Depths.Count - 1)];
            return face > 0f;
        }

        static float Radial(Vector3 v, Vector3 centre)
        {
            float y = v.y - centre.y, z = v.z - centre.z;
            return Mathf.Sqrt(y * y + z * z);
        }

        // The blur's tone: the rim face's colour as it looks (CarVisuals.RimSlot, ApparentColor: painted or stock), a
        // touch faded - a little of its saturation gone and lifted slightly toward white.
        static Color RimTone(Renderer renderer)
        {
            var materials = renderer ? renderer.sharedMaterials : null;
            int slot = CarVisuals.RimSlot(materials);
            Color c = slot >= 0 ? CarVisuals.ApparentColor(materials[slot]) : new Color(0.25f, 0.25f, 0.27f);
            float luma = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
            c = Color.Lerp(c, new Color(luma, luma, luma), Fade);
            c = Color.Lerp(c, Color.white, Lift);
            c.a = 1f;
            return c;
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

        // The blur, white (tinted by the rim's tone): what a camera sees of a turning rim - the spokes smeared into a
        // thin, even veil that lets the wheel show through, a little denser over the hub where the nuts sweep, clear at
        // the round cap (it looks the same turning), fading softly out at the lip. No hard rings.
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
                float cap = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.06f, 0.14f, r));          // the cap stays clear
                float nuts = Mathf.Exp(-Mathf.Pow((r - 0.2f) / 0.06f, 2f)) * 0.2f;                  // the nuts' smear
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.82f, r));            // soft into the lip
                float alpha = Mathf.Clamp01((0.78f + nuts) * cap * edge);
                // Near white: the tint carries the rim's colour; a grey here greyed every rim.
                float tone = Mathf.Lerp(0.94f, 1f, Mathf.InverseLerp(0.15f, 0.9f, r)) - nuts * 0.3f;
                pixels[y * size + x] = new Color(tone, tone, tone, alpha);
            }
            ringTexture.SetPixels32(pixels);
            ringTexture.Apply(true, true);
            return ringTexture;
        }
    }
}

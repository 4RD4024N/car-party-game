using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Blur disc (CarParty/Wheel Blur) in the rim's faded colour over each wheel's outer face, fading in with spin</summary>
    [DisallowMultipleComponent]
    public class WheelBlur : MonoBehaviour
    {
        // spin (rad/s) where the blur starts and is full (0.33 m wheel: ~20 and 95 km/h)
        const float StartSpin = 17f, FullSpin = 80f;
        const float MaxAlpha = 0.42f;
        // rim colour moved this much toward its grey and toward white (a smeared wheel reads paler)
        const float Fade = 0.18f, Lift = 0.06f;
        // disc radius over tyre radius when the rim can't be measured
        const float RimShare = 0.66f;
        // metres in front of the spokes, just enough to avoid z-fighting
        const float FaceGap = 0.002f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), BaseMapId = Shader.PropertyToID("_BaseMap"),
            SmearId = Shader.PropertyToID("_Smear");
        // seconds
        const float TyreExposure = 1f / 90f;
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
            public readonly List<Material> tyres = new();
        }

        readonly List<Disc> discs = new();
        CarController car;
        CarVisuals visuals;
        int rimVersion = -1;

        void Awake()
        {
            car = GetComponent<CarController>();
            visuals = GetComponent<CarVisuals>();
        }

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
            if (!Bound()) Bind();
            if (visuals && visuals.RimVersion != rimVersion)
            {
                rimVersion = visuals.RimVersion;
                foreach (var d in discs)
                {
                    if (d.rim) d.tint = RimTone(d.rim);
                    FindTyres(d);
                }
            }

            foreach (var d in discs)
            {
                // the wheel's own turn, as it is drawn: a handbraked or locked wheel loses its blur though the car flies on
                float spin = car.IsInWorld ? Mathf.Abs(d.wheel.spinRate) : 0f;
                // the tread's pattern smears over what it turns while a frame is open; standing still it would strobe
                foreach (var tyre in d.tyres)
                    if (tyre) tyre.SetFloat(SmearId, spin * TyreExposure / (2f * Mathf.PI));
                if (!d.gameObject) continue;
                float alpha = MaxAlpha * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(StartSpin, FullSpin, spin));
                bool show = alpha > 0.01f;
                if (d.gameObject.activeSelf != show) d.gameObject.SetActive(show);
                if (show) d.material.SetColor(BaseColorId, new Color(d.tint.r, d.tint.g, d.tint.b, alpha));
            }
        }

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
                FindTyres(d);
                if (!wheel.visual || !shader) continue;
                var filter = wheel.visual.GetComponentInChildren<MeshFilter>();
                if (!filter || !filter.sharedMesh) continue;
                Bounds b = filter.sharedMesh.bounds;
                // axle is along mesh X (ARABA_MODELI_TEKNIK.md section 4); the outer face points away from the car's middle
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

        static void FindTyres(Disc d)
        {
            d.tyres.Clear();
            if (!d.visual) return;
            foreach (var r in d.visual.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m && m.HasProperty(SmearId)) d.tyres.Add(m);
        }

        // rim radius (furthest rim vertex from the axle) and spoke-face depth along the axle; the disc sits on
        // that face inside the lip so no gap shows
        // by wheel mesh, side and which of its submeshes are rubber; ids, so that the meshes themselves are not kept in memory
        static readonly Dictionary<(EntityId mesh, Vector3 centre, bool right, int rubber), (bool found, float radius, float face)> Rims = new();

        // the same, being worked out on another core (MeasureAhead)
        static readonly Dictionary<(EntityId mesh, Vector3 centre, bool right, int rubber), System.Threading.Tasks.Task<(bool found, float radius, float face)>> Ahead = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRims()
        {
            Rims.Clear();
            Ahead.Clear();
        }

        /// <summary>Starts measuring a wheel mesh off the main thread, before a car wears it. The lists must not change any more; names: its
        /// materials, one to each submesh.</summary>
        internal static void MeasureAhead(Mesh mesh, List<Vector3> vertices, IReadOnlyList<List<int>> submeshes, IReadOnlyList<string> names, bool right)
        {
            bool split = submeshes.Count > 1 && names.Count == submeshes.Count;
            int rubber = split ? 0 : -1;
            for (int s = 0; split && s < names.Count && s < 31; s++)
                if (IsRubber(names[s])) rubber |= 1 << s;
            Vector3 centre = mesh.bounds.center;
            var key = (mesh.GetEntityId(), centre, right, rubber);
            if (Rims.ContainsKey(key) || Ahead.ContainsKey(key)) return;
            Ahead[key] = System.Threading.Tasks.Task.Run(() =>
            {
                float radius = 0f, face = 0f;
                bool found = MeasureRim(vertices, split ? submeshes : null, rubber, centre, right ? 1f : -1f, ref radius, ref face);
                return (found, radius, face);
            });
        }

        internal static bool MeasureRim(Mesh mesh, Renderer renderer, Vector3 centre, float outward, out float radius, out float face)
        {
            radius = face = 0f;
            if (!mesh || !mesh.isReadable) return false;
            var materials = renderer ? renderer.sharedMaterials : null;
            bool split = materials != null && materials.Length == mesh.subMeshCount && mesh.subMeshCount > 1;
            int rubber = split ? 0 : -1;
            for (int s = 0; split && s < materials.Length && s < 31; s++)
                if (IsRubber(materials[s] ? materials[s].name : "")) rubber |= 1 << s;
            var key = (mesh.GetEntityId(), centre, outward > 0f, rubber);
            if (Rims.TryGetValue(key, out var known))
            {
                (radius, face) = (known.radius, known.face);
                return known.found;
            }
            if (Ahead.Remove(key, out var begun))
            {
                known = Rims[key] = begun.Result;
                (radius, face) = (known.radius, known.face);
                return known.found;
            }
            var vertices = new List<Vector3>();
            mesh.GetVertices(vertices);
            var submeshes = split ? new List<int>[mesh.subMeshCount] : null;
            for (int s = 0; split && s < submeshes.Length; s++) mesh.GetIndices(submeshes[s] = new List<int>(), s);
            bool found = MeasureRim(vertices, submeshes, rubber, centre, outward, ref radius, ref face);
            Rims[key] = (found, radius, face);
            return found;
        }

        static bool IsRubber(string material)
        {
            string n = material.ToLowerInvariant();
            return n.Contains("tyre") || n.Contains("tire") || n.Contains("rubber");
        }

        // any thread; submeshes null: one material, told apart by radius
        static bool MeasureRim(List<Vector3> vertices, IReadOnlyList<List<int>> submeshes, int rubber, Vector3 centre, float outward, ref float radius, ref float face)
        {
            float tyreRadius = 0f;
            foreach (var v in vertices) tyreRadius = Mathf.Max(tyreRadius, Radial(v, centre));
            if (tyreRadius <= 0f) return false;

            // rim vertices: non-rubber submeshes, or with one material those well inside the tread
            var rim = new List<Vector3>();
            for (int s = 0; submeshes != null && s < submeshes.Count; s++)
            {
                if (s < 31 && (rubber & 1 << s) != 0) continue;
                foreach (int i in submeshes[s]) rim.Add(vertices[i]);
            }
            if (rim.Count < 8)
            {
                rim.Clear();
                foreach (var v in vertices) if (Radial(v, centre) < tyreRadius * 0.72f) rim.Add(v);
            }
            if (rim.Count < 8) return false;

            foreach (var v in rim) radius = Mathf.Max(radius, Radial(v, centre));
            radius = Mathf.Min(radius, tyreRadius * 0.9f);
            // spoke face: outer side of most of what lies between hub and lip, ignoring caps and nuts
            var depths = new List<float>();
            foreach (var v in rim)
            {
                float r = Radial(v, centre);
                if (r > radius * 0.2f && r < radius * 0.85f) depths.Add((v.x - centre.x) * outward);
            }
            if (depths.Count < 4) return false;
            face = OrderStat.At(depths.ToArray(), Mathf.Clamp(Mathf.RoundToInt((depths.Count - 1) * 0.9f), 0, depths.Count - 1));
            return face > 0f;
        }

        static float Radial(Vector3 v, Vector3 centre)
        {
            float y = v.y - centre.y, z = v.z - centre.z;
            return Mathf.Sqrt(y * y + z * z);
        }

        // rim face colour (CarVisuals.RimSlot, ApparentColor), slightly desaturated and lifted toward white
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

        internal static Mesh DiscMesh()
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

        // white veil tinted by the rim tone: thin and even, denser where the nuts sweep, clear at the cap, soft at the lip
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
                float cap = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.06f, 0.14f, r));
                float nuts = Mathf.Exp(-Mathf.Pow((r - 0.2f) / 0.06f, 2f)) * 0.2f;
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.82f, r));
                float alpha = Mathf.Clamp01((0.78f + nuts) * cap * edge);
                // near white: the tint carries the colour, grey here greyed every rim
                float tone = Mathf.Lerp(0.94f, 1f, Mathf.InverseLerp(0.15f, 0.9f, r)) - nuts * 0.3f;
                pixels[y * size + x] = new Color(tone, tone, tone, alpha);
            }
            ringTexture.SetPixels32(pixels);
            ringTexture.Apply(true, true);
            return ringTexture;
        }
    }
}

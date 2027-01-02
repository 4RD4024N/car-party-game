using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    public enum PaintFinish : byte { Gloss, Metallic, Matte, Pearl }

    /// <summary>Car body model from CarModelLibrary in the player's colour; also runs in edit mode (builder bakes the default body)</summary>
    [RequireComponent(typeof(CarController))]
    public partial class CarVisuals : MonoBehaviour
    {
        public const int FinishCount = 4;

        public const string BodyName = "Body";
        public const string LampRigName = "LampRig";
        public const string HoodCameraName = "HoodCamera";
        public const string DefaultPaintMaterial = "CarPaint";

        [SerializeField] CarModelLibrary library;
        [SerializeField] int model;
        [SerializeField] Color color = Color.white;
        [SerializeField] PaintFinish finish = PaintFinish.Gloss;
        [SerializeField] int rimColor = -1;
        [SerializeField] int hat = -1;
        // the pearl finish's second colour; alpha 0 for the plain hue shift
        [SerializeField] Color pearlTint = Color.clear;

        static readonly Dictionary<(int model, Color32 color), Texture2D> PaintedTextures = new();
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // the number plates' text; null (nobody has written one) leaves them blank in play and off in the editor
        string plate;
        readonly List<MeshFilter> plates = new();
        Material plateMaterial;

        Transform body;
        Material material;
        Material materialSource;

        public int Model => model;
        public Color Color => color;
        public PaintFinish Finish => finish;
        public int RimColor => rimColor;
        public int Hat => hat;
        public Color PearlTint => pearlTint;
        // bumps on every rim repaint so WheelBlur re-tones
        public int RimVersion { get; private set; }
        public Material PaintMaterial => material;
        public CarModelLibrary Library => library;

        /// <summary>Paint, rims, hat, kit and trim in edit mode too (the UI gallery's garage); in play they always are.</summary>
        [System.NonSerialized] public bool DressInEditor;

        bool Dressed => Application.isPlaying || DressInEditor;

        void Awake()
        {
            if (Application.isPlaying && !TryGetComponent<CarDamage>(out _)) gameObject.AddComponent<CarDamage>();
            body = transform.Find(BodyName);
            // in play always rebuild: a baked body keeps the transforms of the model it was baked with
            // a player's car just come into the room gets its owner's look in this same frame (SetLook), and with it its one body
            if (Application.isPlaying && TryGetComponent<Players.NetworkPlayer>(out _)
                && Unity.Netcode.NetworkManager.Singleton && Unity.Netcode.NetworkManager.Singleton.IsListening) body = null;
            else DressWhole();
            if (Application.isPlaying && !TryGetComponent<CarLights>(out _))
                gameObject.AddComponent<CarLights>();
            if (Application.isPlaying && !TryGetComponent<CarDirt>(out _)) gameObject.AddComponent<CarDirt>();
            if (Application.isPlaying && !TryGetComponent<WheelBlur>(out _)) gameObject.AddComponent<WheelBlur>();
            if (Application.isPlaying && TryGetComponent<CarController>(out _) && !TryGetComponent<BrakeGlow>(out _))
                gameObject.AddComponent<BrakeGlow>();
            if (Application.isPlaying && !TryGetComponent<CarBreakaway>(out _)) gameObject.AddComponent<CarBreakaway>();
            if (Application.isPlaying && TryGetComponent<CarController>(out _) && !TryGetComponent<CarContactShadow>(out _))
                gameObject.AddComponent<CarContactShadow>();
            if (Application.isPlaying && TryGetComponent<CarController>(out _) && !TryGetComponent<CarFar>(out _)) gameObject.AddComponent<CarFar>();
        }

        void DressWhole()
        {
            if (Application.isPlaying || !body) Build();
            else BindWheels();
            Paint();
            PaintRims();
            Dress();
            SeatDriver();
            DressKit();
        }

        void Start()
        {
            if (!body && Application.isPlaying && library && library.Count > 0) DressWhole();
        }

        void OnDestroy()
        {
            if (material) DestroySafe(material);
            ClearTrim();
            ClearRimCopies();
            ClearKitMaterials();
            if (hatPaint) DestroySafe(hatPaint);
        }

        /// <summary>Everything a player chooses about the car's looks.</summary>
        public struct Look
        {
            public int model, rimColor, hat;
            public Color color, pearlTint;
            public PaintFinish finish;
            public CarKit kit;
            public CarParts parts;
            /// <summary>The number plates' text (CarPlate.Shown); null leaves them as they are.</summary>
            public string plate;
        }

        /// <summary>Whether <see cref="SetLook"/> would build a new body for it (another model, parts, rims or tyres), not just repaint.</summary>
        public bool Rebuilds(int newModel, CarKit newKit, CarParts newParts) =>
            library && library.Count > 0 && (!body || library.Clamp(newModel) != model || newParts != Parts
                || Kit.RimStyle != newKit.RimStyle || Kit.Tyre != newKit.Tyre);

        /// <summary>All of it at once: the body is built at most one time, where the separate setters build it for the model and
        /// again for the kit's wheels.</summary>
        public void SetLook(in Look look)
        {
            if (!library || library.Count == 0)
            {
                SetColor(look.color);
                SetFinish(look.finish);
                SetRimColor(look.rimColor);
                SetHat(look.hat);
                SetPearlTint(look.pearlTint);
                SetKit(look.kit);
                SetParts(look.parts);
                SetPlate(look.plate);
                return;
            }
            int newModel = library.Clamp(look.model);
            int newRim = look.rimColor < -1 || look.rimColor >= RimColors.Length ? -1 : look.rimColor;
            int newHat = look.hat < -1 || look.hat >= HatIds.Length ? -1 : look.hat;
            var newPearl = look.pearlTint.a < 0.5f ? Color.clear : look.pearlTint;
            var oldKit = Kit;
            bool kitChanged = look.kit.Packed != kit;
            bool wheels = kitChanged && (oldKit.RimStyle != look.kit.RimStyle || oldKit.Tyre != look.kit.Tyre);
            bool partsChanged = look.parts != Parts;
            bool build = newModel != model || !body || partsChanged || wheels && Dressed;
            // in the editor a car has plates only once a text is asked for
            build |= !Application.isPlaying && plate == null && look.plate != null;
            bool colorChanged = look.color != color, finishChanged = look.finish != finish;
            bool paint = build || colorChanged || finishChanged || newPearl != pearlTint || !material;
            bool rims = build || newRim != rimColor, hats = build || newHat != hat;
            bool hatPicked = !build && newHat != hat, topperPicked = !build && oldKit.Topper != look.kit.Topper;
            bool refitted = Application.isPlaying && body && newModel == model && (partsChanged || wheels);
            var oldParts = Parts;

            model = newModel;
            rimColor = newRim;
            hat = newHat;
            pearlTint = newPearl;
            color = look.color;
            finish = look.finish;
            kit = look.kit.Packed;
            parts = look.parts.Text;
            if (build) plate = look.plate ?? plate;
            else SetPlate(look.plate);

            if (build) Build();
            if (paint) Paint();
            if (rims) PaintRims();
            if (hats) Dress();
            else if (colorChanged) TintHat();
            if (build || colorChanged) SeatDriver();
            if (hatPicked) PopHat();
            if (build || kitChanged) DressKit();
            else if (colorChanged || finishChanged) TintKit();
            if (topperPicked) FlickAerial();
            if (refitted) PartFit.Play(this, library[model], oldParts, look.parts, wheels);
        }

        /// <summary>Writes on both number plates; the car is not rebuilt for it.</summary>
        public void SetPlate(string text)
        {
            if (text == null || text == plate) return;
            plate = text;
            foreach (var filter in plates)
                if (filter) WritePlate(filter);
        }

        void WritePlate(MeshFilter filter)
        {
            // a car that takes dents has its own copy of the mesh by now (CarDamage)
            if (CarPlate.IsShared(filter.sharedMesh)) filter.sharedMesh = CarPlate.MeshOf(plate);
            else CarPlate.Write(filter.sharedMesh, plate ?? "");
        }

        void FitPlates(CarModelLibrary.Entry entry)
        {
            plates.Clear();
            var shared = Application.isPlaying || plate != null ? CarPlate.Material : null;
            if (!shared) return;
            if (Application.isPlaying)
            {
                shared = plateMaterial = new Material(shared) { name = shared.name + " (car)" };
                GrimedMaterials.Add(plateMaterial);
            }
            CarPlate.Fit(body, entry, parts, plate, shared, plates);
        }

        public void SetRimColor(int index)
        {
            if (index < -1 || index >= RimColors.Length) index = -1;
            if (index == rimColor) return;
            rimColor = index;
            PaintRims();
        }

        public void SetHat(int index)
        {
            if (index < -1 || index >= HatIds.Length) index = -1;
            if (index == hat) return;
            hat = index;
            Dress();
            PopHat();
        }

        public void SetModel(int index)
        {
            if (!library || library.Count == 0) return;
            index = library.Clamp(index);
            if (index == model && body) return;
            model = index;
            Build();
            Paint();
            PaintRims();
            Dress();
            SeatDriver();
            DressKit();
        }

        public void SetColor(Color value)
        {
            if (value == color && material) return;
            color = value;
            Paint();
            TintHat();
            SeatDriver();
            TintKit();
        }

        public void SetFinish(PaintFinish value)
        {
            if (value == finish && material) return;
            finish = value;
            Paint();
            TintKit();
        }

        public void SetPearlTint(Color value)
        {
            if (value.a < 0.5f) value = Color.clear;
            if (value == pearlTint && material) return;
            pearlTint = value;
            Paint();
        }

        static readonly Unity.Profiling.ProfilerMarker BuildMarker = new("Car build"), KitMarker = new("Car build: kit"),
            OutlineMarker = new("Car build: outline"), ShapeMarker = new("Car build: shape"), WheelPlanMarker = new("Car build: wheel mesh"),
            ModelMarker = new("Car build: model"), PartsMarker = new("Car build: parts"), TrimMarker = new("Car build: trim"), BindMarker = new("Car build: bind"),
            PlatesMarker = new("Car build: plates"), TyresMarker = new("Car build: tyres");

        public void Build()
        {
            using var _ = BuildMarker.Auto();
            // every old body: in the editor (no Awake) this may not know any
            var old = new List<GameObject>();
            foreach (Transform child in transform)
                if (child.name == BodyName || child.name == LampRigName) old.Add(child.gameObject);
            foreach (var o in old)
            {
                o.name = BodyName + " (old)"; // Destroy is deferred; keep Find from picking it up
                DestroySafe(o);
            }
            body = null;
            ClearTrim();
            // painted copies of the old body's rims: its materials are gone, so nothing would find them again
            rimStock.Clear();
            ClearRimCopies();
            BodyVersion++;
            if (!library || library.Count == 0) return;

            var entry = library[model];
            ModelMarker.Begin();
            var instance = Instantiate(entry.model, transform);
            instance.name = BodyName;
            body = instance.transform;
            body.localPosition = entry.localPosition;
            body.localRotation = entry.localRotation;
            body.localScale = Vector3.one * entry.scale;
            if (entry.lampRig)
            {
                // inside the body so it leans with it
                var lampRig = Instantiate(entry.lampRig, body);
                lampRig.name = LampRigName;
                lampRig.transform.localPosition = Vector3.zero;
                lampRig.transform.localRotation = Quaternion.identity;
                lampRig.transform.localScale = Vector3.one;
            }
            ModelMarker.End();
            using (PartsMarker.Auto()) FitParts(entry);
            foreach (var c in instance.GetComponentsInChildren<Collider>()) DestroySafe(c);
            if (!entry.ownMaterials)
                foreach (var r in instance.GetComponentsInChildren<Renderer>()) r.sharedMaterial = library.Material;
            // own hull and wheel spots; play only, prefab keeps the shared chassis
            if (Application.isPlaying) GetComponent<CarController>().SetChassis(ChassisOf(entry));
            // before BindWheels: CarDamage takes the glass it finds there as the whole pane
            using (TrimMarker.Auto())
            {
                DressTrim(entry);
                using (PlatesMarker.Auto()) FitPlates(entry);
            }
            // the kit's rims and tyres, and every caliper fitted inside its rim; before BindWheels measures the wheels
            DressWheels(entry);
            using (BindMarker.Auto()) BindWheels();
            if (Application.isPlaying) GetComponent<CarController>().SetHullShape(OutlineOf(entry));
            if (Application.isPlaying) CreatureMotion.Bind(gameObject, entry, body);
        }

        // per-model outline, shared by every car of that model
        static readonly Dictionary<(Object model, float scale, Vector3 position), Vector3[]> Outlines = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOutlines() => Outlines.Clear();

        // collider outline in car space: outermost mesh points (no wheels or lamp shells) in ~120 directions,
        // mirrors and aerials trimmed back, pulled in a few cm
        Vector3[] OutlineOf(CarModelLibrary.Entry entry)
        {
            if (!body || !entry.model) return null;
            if (entry.hullOutline != null && entry.hullOutline.Length >= 4) return entry.hullOutline;
            var key = ((Object)entry.model, entry.scale, entry.localPosition);
            if (Outlines.TryGetValue(key, out var cached)) return cached;

            using var _ = OutlineMarker.Auto();
            var points = StockPoints(entry, StockWheels(entry));
            var outline = OutlineFrom(points);
            Outlines[key] = outline;
            return outline;
        }

        /// <summary>The outline a car of this model gets, for PrototypeBuilder to keep in the library; none for skinned models.</summary>
        public static Vector3[] StockOutline(CarModelLibrary.Entry entry)
        {
            if (!entry.model || entry.model.GetComponentInChildren<SkinnedMeshRenderer>(true)) return System.Array.Empty<Vector3>();
            return OutlineFrom(StockPoints(entry, StockWheels(entry))) ?? System.Array.Empty<Vector3>();
        }

        const float OutlineInset = 0.04f;

        /// <summary>The outline OutlineOf keeps, from a body's points in car space (the editor bakes skinned models' with it).</summary>
        public static Vector3[] OutlineFrom(List<Vector3> points)
        {
            if (points.Count < 8) return null;
            Vector3 min = points[0], max = points[0];
            foreach (var p in points)
            {
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            Vector3 middle = (min + max) * 0.5f;
            // reach by percentile, so thin protrusions (holding few points) drop out
            float Reach(System.Func<Vector3, float> along, float share)
            {
                var values = new float[points.Count];
                for (int i = 0; i < values.Length; i++) values[i] = along(points[i]);
                return OrderStat.At(values, Mathf.Clamp(Mathf.RoundToInt(share * (values.Length - 1)), 0, values.Length - 1));
            }
            float halfWidth = Reach(p => Mathf.Abs(p.x - middle.x), 0.985f) - OutlineInset;
            float front = Reach(p => p.z, 0.998f) - OutlineInset, back = Reach(p => p.z, 0.002f) + OutlineInset;
            float top = Reach(p => p.y, 0.995f) - OutlineInset;
            var trimmed = new Vector3[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                trimmed[i] = new Vector3(middle.x + Mathf.Clamp(p.x - middle.x, -halfWidth, halfWidth), Mathf.Min(p.y, top),
                    Mathf.Clamp(p.z, back, front));
            }

            // outermost point along each of a golden-spiral set of directions
            const int Directions = 120;
            var picked = new HashSet<int>();
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            var furthest = new int[Directions];
            System.Threading.Tasks.Parallel.For(0, Directions, d =>
            {
                float y = 1f - 2f * (d + 0.5f) / Directions, r = Mathf.Sqrt(1f - y * y), a = golden * d;
                var direction = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                int best = 0;
                float bestDot = float.MinValue;
                for (int i = 0; i < trimmed.Length; i++)
                {
                    ref readonly var p = ref trimmed[i];
                    float dot = p.x * direction.x + p.y * direction.y + p.z * direction.z;
                    if (dot > bestDot)
                    {
                        bestDot = dot;
                        best = i;
                    }
                }
                furthest[d] = best;
            });
            foreach (int i in furthest) picked.Add(i);
            var outline = new Vector3[picked.Count];
            int n = 0;
            foreach (int i in picked) outline[n++] = trimmed[i];
            return outline.Length >= 4 ? outline : null;
        }

        static CarController.Chassis? ChassisOf(CarModelLibrary.Entry entry)
        {
            if (!entry.ownChassis || entry.wheelAnchors == null || entry.wheelAnchors.Length != 4 || entry.wheelRadius <= 0f) return null;
            return new CarController.Chassis
            {
                hullCenter = entry.hullCenter,
                hullSize = entry.hullSize,
                anchors = (Vector3[])entry.wheelAnchors.Clone(),
                wheelRadius = entry.wheelRadius,
            };
        }

        void BindWheels()
        {
            if (!library || library.Count == 0 || !body) return;
            var entry = library[model];
            EnsureHoodCamera(entry);
            var visuals = new List<Transform>();
            foreach (string node in entry.wheelNodes) visuals.Add(FindDeep(body, node));
            var car = GetComponent<CarController>();
            car.BindBody(body);
            if (Application.isPlaying && TryGetComponent(out CarDamage damage)) damage.Bind(body, entry.wheelNodes);
            if (visuals.TrueForAll(v => v)) car.BindWheelVisuals(visuals, ((Object)entry.model, parts, Kit.RimStyle, Kit.Tyre));
            if (Application.isPlaying) car.ApplyTuning(entry.tuning);
        }

        void EnsureHoodCamera(CarModelLibrary.Entry entry)
        {
            var hood = FindDeep(body, HoodCameraName);
            if (!hood)
            {
                hood = new GameObject(HoodCameraName).transform;
                hood.SetParent(body, false);
                Vector3 localPos = entry.hoodCamera.sqrMagnitude > 0.01f ? entry.hoodCamera : DefaultHoodCamera();
                hood.position = transform.TransformPoint(localPos);
                hood.rotation = transform.rotation;
            }
        }

        Vector3 DefaultHoodCamera()
        {
            Bounds b = new Bounds(transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.Contains("Lamp") || r.name.Contains("Beam")) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (!any) return new Vector3(0f, 1.05f, 1.15f);
            Vector3 localMax = transform.InverseTransformPoint(b.max);
            return new Vector3(0f, Mathf.Clamp(localMax.y * 0.78f, 0.52f, 2.2f), Mathf.Clamp(localMax.z * 0.58f, 0.85f, 2.85f));
        }

        void Paint()
        {
            if (!Dressed || !library || !body) return;
            var entry = library[model];
            var source = entry.ownMaterials ? PaintSource(entry) : library.Material;
            if (!source) return;
            if (!material || materialSource != source)
            {
                if (material) DestroySafe(material);
                material = DamagePaint(source);
                materialSource = source;
            }
            // the kit's colormap material also covers tyres, glass and trim, so only a light coat
            material.SetFloat(ClearCoatId, entry.ownMaterials ? 1f : 0.4f);
            if (entry.ownMaterials)
            {
                ApplyFinish(material, source, finish);
                material.SetColor(PearlColorId, pearlTint);
                material.SetColor(BaseColorId, color);
                ReplacePaint(body, material, PaintName(entry));
                return;
            }
            material.SetTexture(BaseMapId, PaintedTexture(library, model, color));
            // the colormap's slots only: turned wheels and add-ons keep their own
            foreach (var r in body.GetComponentsInChildren<Renderer>())
            {
                var materials = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var m = materials[i];
                    if (m && m != library.Material && m != material && !NameOf(m).StartsWith("CarBody")) continue;
                    if (m == material) continue;
                    materials[i] = material;
                    changed = true;
                }
                if (changed) r.sharedMaterials = materials;
            }
        }

        static readonly int FlakeId = Shader.PropertyToID("_Flake"), PearlId = Shader.PropertyToID("_Pearl"),
            PearlColorId = Shader.PropertyToID("_PearlColor");

        public static void ApplyFinish(Material paint, Material source, PaintFinish finish)
        {
            float metal = source && source.HasProperty(MetallicId) ? source.GetFloat(MetallicId) : 0.3f;
            float smooth = Mathf.Max(source && source.HasProperty(SmoothnessId) ? source.GetFloat(SmoothnessId) : 0.5f, 0.55f);
            float coat = 1f, flake = 0f, pearl = 0f;
            switch (finish)
            {
                case PaintFinish.Metallic: metal = Mathf.Max(metal, 0.82f); smooth = 0.6f; flake = 1f; break;
                case PaintFinish.Matte: metal = Mathf.Min(metal, 0.08f); smooth = 0.2f; coat = 0f; break;
                case PaintFinish.Pearl: metal = 0.35f; smooth = 0.66f; flake = 0.35f; pearl = 1f; break;
            }
            paint.SetFloat(MetallicId, metal);
            paint.SetFloat(SmoothnessId, smooth);
            paint.SetFloat(ClearCoatId, coat);
            paint.SetFloat(FlakeId, flake);
            paint.SetFloat(PearlId, pearl);
        }

        static Shader damageShader;
        static readonly int MetallicId = Shader.PropertyToID("_Metallic"), SmoothnessId = Shader.PropertyToID("_Smoothness"),
            EmissionColorId = Shader.PropertyToID("_EmissionColor"), EmissionMapId = Shader.PropertyToID("_EmissionMap"),
            CullId = Shader.PropertyToID("_Cull"), ClearCoatId = Shader.PropertyToID("_ClearCoat");

        // copy of source on the damage paint shader; sources not on URP Lit stay as they are
        static Material DamagePaint(Material source)
        {
            if (!damageShader) damageShader = Shader.Find("CarParty/Car Paint Damage");
            bool lit = source.shader && source.shader.name == "Universal Render Pipeline/Lit";
            if (!damageShader || !lit) return new Material(source) { name = "CarBody (instance)" };
            var paint = new Material(damageShader) { name = "CarBody (instance)" };
            if (source.HasProperty(BaseMapId))
            {
                paint.SetTexture(BaseMapId, source.GetTexture(BaseMapId));
                paint.SetTextureScale(BaseMapId, source.GetTextureScale(BaseMapId));
                paint.SetTextureOffset(BaseMapId, source.GetTextureOffset(BaseMapId));
            }
            if (source.HasProperty(BaseColorId)) paint.SetColor(BaseColorId, source.GetColor(BaseColorId));
            if (source.HasProperty(MetallicId)) paint.SetFloat(MetallicId, source.GetFloat(MetallicId));
            if (source.HasProperty(SmoothnessId)) paint.SetFloat(SmoothnessId, source.GetFloat(SmoothnessId));
            if (source.HasProperty(CullId)) paint.SetFloat(CullId, source.GetFloat(CullId));
            bool glows = source.IsKeywordEnabled("_EMISSION") && source.HasProperty(EmissionColorId);
            paint.SetColor(EmissionColorId, glows ? source.GetColor(EmissionColorId) : Color.black);
            if (glows && source.HasProperty(EmissionMapId) && source.GetTexture(EmissionMapId))
                paint.SetTexture(EmissionMapId, source.GetTexture(EmissionMapId));
            return paint;
        }

        static string PaintName(CarModelLibrary.Entry entry) =>
            string.IsNullOrEmpty(entry.paintMaterial) ? DefaultPaintMaterial : entry.paintMaterial;

        static Material PaintSource(CarModelLibrary.Entry entry)
        {
            if (!entry.model) return null;
            string paint = PaintName(entry);
            foreach (var r in entry.model.GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.sharedMaterials)
                if (m && m.name.StartsWith(paint)) return m;
            return null;
        }

        static void ReplacePaint(Transform root, Material paint, string paintName)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!materials[i] || !materials[i].name.StartsWith(paintName)) continue;
                    materials[i] = paint;
                    changed = true;
                }
                if (changed) r.sharedMaterials = materials;
            }
        }

        /// <summary>A physics-free body for show (the intro). Returns its wheels (FL, FR, BL, BR); the caller destroys the material.</summary>
        public static Transform SpawnShowBody(CarModelLibrary library, int modelIndex, Color paint, Transform parent,
            out Transform[] wheels, out Material material, PaintFinish finish = PaintFinish.Gloss, string plate = null)
        {
            var entry = library[modelIndex];
            var instance = Instantiate(entry.model, parent);
            instance.name = BodyName;
            var body = instance.transform;
            body.localPosition = entry.localPosition;
            body.localRotation = entry.localRotation;
            body.localScale = Vector3.one * entry.scale;
            foreach (var c in instance.GetComponentsInChildren<Collider>()) Destroy(c);
            // its steering wheel set straight (spokes level), the same as on a driven car
            SteeringWheelVisual.Find(body, parent);
            if (entry.ownMaterials)
            {
                // no CarLights to drive them
                var lampRig = body.Find(LampRigName);
                if (lampRig) lampRig.gameObject.SetActive(false);
                var source = PaintSource(entry);
                material = new Material(source ? source : library.Material) { name = "ShowCar (instance)" };
                if (finish != PaintFinish.Gloss) ApplyFinish(material, source, finish);
                material.SetColor(BaseColorId, paint);
                ReplacePaint(body, material, PaintName(entry));
            }
            else
            {
                material = new Material(library.Material) { name = "ShowCar (instance)" };
                material.SetTexture(BaseMapId, PaintedTexture(library, library.Clamp(modelIndex), paint));
                foreach (var r in instance.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;
            }
            if (plate != null) CarPlate.Fit(body, entry, null, plate, CarPlate.Material);
            wheels = new Transform[entry.wheelNodes.Length];
            for (int i = 0; i < wheels.Length; i++) wheels[i] = FindDeep(body, entry.wheelNodes[i]);
            return body;
        }

        static Texture2D PaintedTexture(CarModelLibrary library, int modelIndex, Color paint)
        {
            var key = (modelIndex, (Color32)paint);
            if (PaintedTextures.TryGetValue(key, out var cached) && cached) return cached;

            var source = library.Colormap;
            var pixels = source.GetPixels32();
            int stripWidth = source.width / CarModelLibrary.StripColumns;
            int stripHeight = source.height / CarModelLibrary.StripRows;
            Color.RGBToHSV(paint, out float hue, out float saturation, out float value);

            foreach (int strip in library[modelIndex].bodyStrips)
            {
                int x0 = strip % CarModelLibrary.StripColumns * stripWidth;
                int y0 = strip / CarModelLibrary.StripColumns * stripHeight;
                float brightest = 0.01f;
                for (int y = y0; y < y0 + stripHeight; y++)
                for (int x = x0; x < x0 + stripWidth; x++)
                {
                    Color.RGBToHSV(pixels[y * source.width + x], out _, out _, out float v);
                    brightest = Mathf.Max(brightest, v);
                }
                for (int y = y0; y < y0 + stripHeight; y++)
                for (int x = x0; x < x0 + stripWidth; x++)
                {
                    int i = y * source.width + x;
                    Color.RGBToHSV(pixels[i], out _, out _, out float v);
                    pixels[i] = Color.HSVToRGB(hue, saturation, Mathf.Clamp01(value * v / brightest));
                }
            }

            var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false)
            {
                name = $"CarPaint_{modelIndex}_{ColorUtility.ToHtmlStringRGB(paint)}",
                filterMode = source.filterMode,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            PaintedTextures[key] = texture;
            return texture;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindDeep(child, name);
                if (found) return found;
            }
            return null;
        }

        static void DestroySafe(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}

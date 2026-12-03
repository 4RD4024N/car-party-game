using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// The car's body: one model from the <see cref="CarModelLibrary"/>, painted in the player's colour.
    /// Only the colormap strips that form the body are recoloured (keeping their shading), so windows, lights
    /// and tyres stay as designed. Each model also brings its own handling and engine sound
    /// (<see cref="CarTuning"/>), handed to the CarController when the body is chosen.
    /// Works in edit mode too, which is how the builder bakes the default body into prefabs and scenes.
    /// </summary>
    /// <summary>The paint's finish, picked in the garage with the colour (<see cref="CarVisuals.SetFinish"/>).</summary>
    public enum PaintFinish : byte { Gloss, Metallic, Matte, Pearl }

    [RequireComponent(typeof(CarController))]
    public partial class CarVisuals : MonoBehaviour
    {
        /// <summary>How many finishes there are (named finish.0 ... in the tables).</summary>
        public const int FinishCount = 4;

        const string BodyName = "Body";
        const string LampRigName = "LampRig";
        public const string HoodCameraName = "HoodCamera";
        /// <summary>A realistic model's paint material, unless its library entry names another (CarModelLibrary.Entry.paintMaterial).</summary>
        public const string DefaultPaintMaterial = "CarPaint";

        [SerializeField] CarModelLibrary library;
        [SerializeField] int model;
        [SerializeField] Color color = Color.white;
        [SerializeField] PaintFinish finish = PaintFinish.Gloss;
        [SerializeField] int rimColor = -1;
        [SerializeField] int hat = -1;

        static readonly Dictionary<(int model, Color32 color), Texture2D> PaintedTextures = new();
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        Transform body;
        Material material;
        Material materialSource; // what material is a copy of: the library's, or a model's own CarPaint

        public int Model => model;
        public Color Color => color;
        public PaintFinish Finish => finish;
        /// <summary>The rims' paint (index into <see cref="RimColors"/>), or -1 for the model's own.</summary>
        public int RimColor => rimColor;
        /// <summary>The hat on the roof (index into <see cref="HatIds"/>), or -1 for none.</summary>
        public int Hat => hat;
        /// <summary>Goes up every time the rims are repainted (WheelBlur takes their new tone).</summary>
        public int RimVersion { get; private set; }
        /// <summary>This car's own paint material (the damage-taking paint, see CarDamage), null before it is built.</summary>
        public Material PaintMaterial => material;
        public CarModelLibrary Library => library;

        void Awake()
        {
            // Before the body is built, so it takes the first one (see BindWheels).
            if (Application.isPlaying && !TryGetComponent<CarDamage>(out _)) gameObject.AddComponent<CarDamage>();
            body = transform.Find(BodyName);
            // In play the body is always made fresh from the library: a copy baked into a prefab or scene keeps the
            // transforms of whatever model was there when it was baked, and a replaced model's parts land wrong in it.
            if (Application.isPlaying || !body) Build();
            else BindWheels();
            Paint();
            PaintRims();
            Dress();
            if (Application.isPlaying && !TryGetComponent<CarLights>(out _))
                gameObject.AddComponent<CarLights>();
            if (Application.isPlaying && !TryGetComponent<CarDirt>(out _)) gameObject.AddComponent<CarDirt>();
            if (Application.isPlaying && !TryGetComponent<WheelBlur>(out _)) gameObject.AddComponent<WheelBlur>();
            if (Application.isPlaying && !TryGetComponent<CarBreakaway>(out _)) gameObject.AddComponent<CarBreakaway>();
        }

        void OnDestroy()
        {
            if (material) Destroy(material);
            ClearRimCopies();
            if (hatPaint) Destroy(hatPaint);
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
        }

        public void SetModel(int index)
        {
            if (!library || library.Count == 0) return;
            index = Mathf.Clamp(index, 0, library.Count - 1);
            if (index == model && body) return;
            model = index;
            Build();
            Paint();
            PaintRims();
            Dress();
        }

        public void SetColor(Color value)
        {
            if (value == color && material) return;
            color = value;
            Paint();
            TintHat();
        }

        public void SetFinish(PaintFinish value)
        {
            if (value == finish && material) return;
            finish = value;
            Paint();
        }

        /// <summary>Replaces the body with a fresh instance of the current model and hooks up its wheels.</summary>
        public void Build()
        {
            // Every old body, not just the one this knows of: called in the editor (no Awake), it may not know any.
            var old = new List<GameObject>();
            foreach (Transform child in transform)
                if (child.name == BodyName || child.name == LampRigName) old.Add(child.gameObject);
            foreach (var o in old)
            {
                o.name = BodyName + " (old)"; // Destroy waits for the frame's end; don't let Find pick it up meanwhile
                DestroySafe(o);
            }
            body = null;
            if (!library || library.Count == 0) return;

            var entry = library[model];
            var instance = Instantiate(entry.model, transform);
            instance.name = BodyName;
            body = instance.transform;
            body.localPosition = entry.localPosition;
            body.localRotation = entry.localRotation;
            body.localScale = Vector3.one * entry.scale;
            if (entry.lampRig)
            {
                // Inside the body (authored in the same space as the model): it leans with the body in bends and
                // under braking instead of staying put while the body rolls away from it.
                var lampRig = Instantiate(entry.lampRig, body);
                lampRig.name = LampRigName;
                lampRig.transform.localPosition = Vector3.zero;
                lampRig.transform.localRotation = Quaternion.identity;
                lampRig.transform.localScale = Vector3.one;
            }
            foreach (var c in instance.GetComponentsInChildren<Collider>()) DestroySafe(c);
            if (!entry.ownMaterials)
                foreach (var r in instance.GetComponentsInChildren<Renderer>()) r.sharedMaterial = library.Material;
            // A realistic model drives at its own size: its hull and wheel spots (in play only: the prefab keeps the
            // shared chassis it was built with).
            if (Application.isPlaying) GetComponent<CarController>().SetChassis(ChassisOf(entry));
            BindWheels();
            // Its shape to collide with: the roof and the lines of this very model, whatever model it is.
            if (Application.isPlaying) GetComponent<CarController>().SetHullShape(OutlineOf(entry));
        }

        // Each model's outline, worked out once (every car with that model shares it).
        static readonly Dictionary<(Object model, float scale, Vector3 position), Vector3[]> Outlines = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOutlines() => Outlines.Clear();

        /// <summary>
        /// The body's rough outline in car space, for its collider (<see cref="CarController.SetHullShape"/>): the
        /// outermost points of its meshes - wheels and lamp shells left out - in a hundred-odd directions all round, after
        /// a thin protrusion (a mirror, an aerial) is trimmed back to the body and the whole pulled in a few centimetres.
        /// Measured on the model itself, so a new model fits by itself.
        /// </summary>
        Vector3[] OutlineOf(CarModelLibrary.Entry entry)
        {
            if (!body || !entry.model) return null;
            // These vehicles use a skinned mesh; their MeshFilters contain lamp overlays only.
            // Use the fitted chassis box rather than building a collider around the lamps.
            if (body.GetComponent<ImportedLampTest>()) return null;
            var key = ((Object)entry.model, entry.scale, entry.localPosition);
            if (Outlines.TryGetValue(key, out var cached)) return cached;

            var wheelRoots = new List<Transform>();
            foreach (string node in entry.wheelNodes)
            {
                var wheel = FindDeep(body, node);
                if (wheel) wheelRoots.Add(wheel);
            }
            var lampRig = body.Find(LampRigName);
            var points = new List<Vector3>();
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                if (lampRig && filter.transform.IsChildOf(lampRig)) continue;
                if (wheelRoots.Exists(w => filter.transform.IsChildOf(w))) continue;
                Matrix4x4 toCar = transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) points.Add(toCar.MultiplyPoint3x4(v));
            }
            var outline = Outline(points);
            Outlines[key] = outline;
            return outline;
        }

        const float OutlineInset = 0.04f;

        static Vector3[] Outline(List<Vector3> points)
        {
            if (points.Count < 8) return null;
            Vector3 min = points[0], max = points[0];
            foreach (var p in points)
            {
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            Vector3 middle = (min + max) * 0.5f;
            // How far the body reaches each way, a thin sticking-out part left out (it holds few of the points).
            float Reach(System.Func<Vector3, float> along, float share)
            {
                var values = new List<float>(points.Count);
                foreach (var p in points) values.Add(along(p));
                values.Sort();
                return values[Mathf.Clamp(Mathf.RoundToInt(share * (values.Count - 1)), 0, values.Count - 1)];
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

            // The outermost point toward each of a set of directions spread over a sphere: the corners of the shape.
            const int Directions = 120;
            var picked = new HashSet<int>();
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int d = 0; d < Directions; d++)
            {
                float y = 1f - 2f * (d + 0.5f) / Directions, r = Mathf.Sqrt(1f - y * y), a = golden * d;
                var direction = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                int best = 0;
                float bestDot = float.MinValue;
                for (int i = 0; i < trimmed.Length; i++)
                {
                    float dot = Vector3.Dot(trimmed[i], direction);
                    if (dot > bestDot)
                    {
                        bestDot = dot;
                        best = i;
                    }
                }
                picked.Add(best);
            }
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
            // A new body starts undented (and the old body's dented copies go with it).
            if (Application.isPlaying && TryGetComponent(out CarDamage damage)) damage.Bind(body, entry.wheelNodes);
            if (visuals.TrueForAll(v => v)) car.BindWheelVisuals(visuals);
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

        /// <summary>Runtime only: a per-car material with the painted colormap (edit mode shows the stock colours).</summary>
        void Paint()
        {
            if (!Application.isPlaying || !library || !body) return;
            var entry = library[model];
            var source = entry.ownMaterials ? PaintSource(entry) : library.Material;
            if (!source) return;
            if (!material || materialSource != source)
            {
                if (material) Destroy(material);
                material = DamagePaint(source);
                materialSource = source;
            }
            // Car paint: the lacquer's shine (the shader's clear coat). The kit's one colormap material also covers the
            // tyres, glass and trim, so it gets only a light coat.
            material.SetFloat(ClearCoatId, entry.ownMaterials ? 1f : 0.4f);
            if (entry.ownMaterials)
            {
                ApplyFinish(material, source, finish);
                material.SetColor(BaseColorId, color);
                ReplacePaint(body, material, PaintName(entry));
                return;
            }
            material.SetTexture(BaseMapId, PaintedTexture(library, model, color));
            foreach (var r in body.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;
        }

        static readonly int FlakeId = Shader.PropertyToID("_Flake"), PearlId = Shader.PropertyToID("_Pearl");

        /// <summary>
        /// The finish on a realistic model's paint (<paramref name="paint"/>, a copy of <paramref name="source"/>):
        /// gloss is the model's own paint under its lacquer; metallic adds metal and glinting flakes; matte takes the
        /// lacquer and the shine away; pearl shifts the colour toward the edges under a deep coat, with a few flakes.
        /// </summary>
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

        /// <summary>
        /// This car's paint: a copy of <paramref name="source"/> on the damage-taking paint shader (CarParty/Car Paint
        /// Damage), looking the same while undamaged - its colour or map, metallic, smoothness, emission (only if the
        /// source glows), culling. A source on another shader than URP Lit, or no damage shader, stays as it is.
        /// </summary>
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

        /// <summary>The stock paint material of a model with its own materials (the first one named as its paint).</summary>
        static Material PaintSource(CarModelLibrary.Entry entry)
        {
            if (!entry.model) return null;
            string paint = PaintName(entry);
            foreach (var r in entry.model.GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.sharedMaterials)
                if (m && m.name.StartsWith(paint)) return m;
            return null;
        }

        /// <summary>Swaps every stock paint slot (named <paramref name="paintName"/>) under <paramref name="root"/> for <paramref name="paint"/>.</summary>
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

        /// <summary>
        /// A bare body of <paramref name="modelIndex"/> in <paramref name="paint"/> under <paramref name="parent"/>, placed
        /// as on a car but with no physics or colliders, for show (the intro). Returns its wheels (front-left,
        /// front-right, back-left, back-right) and its material, which the caller destroys with it.
        /// </summary>
        public static Transform SpawnShowBody(CarModelLibrary library, int modelIndex, Color paint, Transform parent,
            out Transform[] wheels, out Material material, PaintFinish finish = PaintFinish.Gloss)
        {
            var entry = library[modelIndex];
            var instance = Instantiate(entry.model, parent);
            // Show-only bodies must not react to the showroom's keyboard lamp controls.
            var previewLamps = instance.GetComponent<ImportedLampTest>();
            if (previewLamps) previewLamps.enabled = false;
            instance.name = BodyName;
            var body = instance.transform;
            body.localPosition = entry.localPosition;
            body.localRotation = entry.localRotation;
            body.localScale = Vector3.one * entry.scale;
            foreach (var c in instance.GetComponentsInChildren<Collider>()) Destroy(c);
            if (entry.ownMaterials)
            {
                // No CarLights here to drive the lamps: their glow shells stay hidden.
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
                material.SetTexture(BaseMapId, PaintedTexture(library, Mathf.Clamp(modelIndex, 0, library.Count - 1), paint));
                foreach (var r in instance.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;
            }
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
                // Keep the strip's light-to-dark gradient, swap its hue and saturation for the paint.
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

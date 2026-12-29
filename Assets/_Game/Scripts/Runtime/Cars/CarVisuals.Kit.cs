using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    // garage add-ons for any car (CarKit): an aerial topper built in code on the body's own shape; rims and tyres turned into
    // the wheel meshes (KitWheels); underglow (NeonUnderglow). A car's own modelled parts are CarVisuals.Parts.
    // Every wheel also gets its brake caliper fitted between the rim's face and its back (some models had the spokes
    // running through it).
    public partial class CarVisuals
    {
        [SerializeField] int kit;

        const string KitName = "Kit", AerialName = "KitAerial";

        // per-car materials of the add-ons, made again with them (the turned wheels' go with the body, in wheelCopies)
        readonly List<Material> kitMaterials = new();
        // kitTopper: the topper's coat when it wears the car's colour (ball, flag)
        Material kitTopper;

        public CarKit Kit => new(kit);

        public void SetKit(CarKit value)
        {
            if (value.Packed == kit) return;
            var old = Kit;
            kit = value.Packed;
            if (!Dressed) return;
            // rims and tyres live in the wheel meshes: a fresh body; the rest sit on top of it
            if (old.RimStyle != value.RimStyle || old.Tyre != value.Tyre)
            {
                Build();
                Paint();
                PaintRims();
                Dress();
                SeatDriver();
            }
            DressKit();
            if (old.Topper != value.Topper) FlickAerial();
        }

        void FlickAerial()
        {
            if (body && body.Find(AerialName) is { } aerial && aerial.TryGetComponent(out AerialSway sway)) sway.Flick();
        }

        void ClearKitMaterials()
        {
            foreach (var m in kitMaterials)
                if (m) DestroySafe(m);
            kitMaterials.Clear();
            kitTopper = null;
        }

        static Material NewMaterial(Shader shader, string name, Color color, float metallic, float smoothness)
        {
            if (!shader) shader = Shader.Find(LitShaderName);
            var m = new Material(shader) { name = name };
            m.SetColor(BaseColorId, color);
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, metallic);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, smoothness);
            return m;
        }

        Material KitMaterial(string name, Color color, float metallic, float smoothness)
        {
            var m = NewMaterial(null, name, color, metallic, smoothness);
            kitMaterials.Add(m);
            return m;
        }

        // ---------------------------------------------------------------- body parts

        // the stock body's points in car space (no wheels or lamps), per model
        class BodyShape
        {
            public Vector3[] points;
            public float midX, halfWidth, front, back, top, bottom;
            // wheel centres (car space) and tyre radius
            public float frontAxle, rearAxle, tyre;
            // where the aerial stands, and where the doors end below (MeasureKit)
            public Vector3 aerial;
            public float sill;
        }

        static readonly Dictionary<Object, BodyShape> Shapes = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetKitCaches()
        {
            Shapes.Clear();
            WheelMeshes.Clear();
            Warming.Clear();
            Asked.Clear();
        }

        // read off the body once per model; a car dressed again only looks it up
        BodyShape MeasureKit(CarModelLibrary.Entry entry)
        {
            if (!entry.model || !body) return null;
            var otherBody = OtherBody(entry);
            var key = otherBody ? otherBody : entry.model;
            if (Shapes.TryGetValue(key, out var cached)) return cached;
            var shape = ShapeOf(entry, otherBody);
            if (shape != null)
            {
                System.Threading.Tasks.Parallel.Invoke(() => shape.aerial = AerialPlace(shape), () => shape.sill = SillHeight(shape));
                // only the places are needed from here on
                shape.points = null;
            }
            return Shapes[key] = shape;
        }

        static BodyShape ShapeOf(CarModelLibrary.Entry entry, GameObject otherBody)
        {
            using var _ = ShapeMarker.Auto();
            var wheelRoots = StockWheels(entry);
            var points = StockPoints(entry, wheelRoots, otherBody);
            if (points.Count < 32) return null;

            var shape = new BodyShape { points = points.ToArray() };
            float Pct(System.Func<Vector3, float> f, float share)
            {
                var values = new float[points.Count];
                for (int i = 0; i < values.Length; i++) values[i] = f(points[i]);
                return OrderStat.At(values, Mathf.Clamp(Mathf.RoundToInt(share * (values.Length - 1)), 0, values.Length - 1));
            }
            float minX = 0f, maxX = 0f;
            System.Threading.Tasks.Parallel.Invoke(
                () => minX = Pct(p => p.x, 0.01f), () => maxX = Pct(p => p.x, 0.99f),
                () => shape.front = Pct(p => p.z, 0.998f), () => shape.back = Pct(p => p.z, 0.002f),
                () => shape.top = Pct(p => p.y, 0.997f), () => shape.bottom = Pct(p => p.y, 0.003f));
            shape.midX = (minX + maxX) * 0.5f;
            shape.halfWidth = (maxX - minX) * 0.5f;

            float fz = float.MinValue, rz = float.MaxValue, tyre = 0f;
            var toCar = StockToCar(entry);
            foreach (var w in wheelRoots)
            {
                float z = toCar.MultiplyPoint3x4(w.position).z;
                fz = Mathf.Max(fz, z);
                rz = Mathf.Min(rz, z);
                var filter = w.GetComponentInChildren<MeshFilter>();
                if (filter && filter.sharedMesh)
                {
                    Vector3 e = Vector3.Scale(filter.sharedMesh.bounds.extents, filter.transform.lossyScale) * entry.scale;
                    tyre = Mathf.Max(tyre, Mathf.Max(Mathf.Abs(e.y), Mathf.Abs(e.z)));
                }
            }
            if (wheelRoots.Count == 0)
            {
                fz = Mathf.Lerp(shape.back, shape.front, 0.8f);
                rz = Mathf.Lerp(shape.back, shape.front, 0.2f);
            }
            shape.frontAxle = fz;
            shape.rearAxle = rz;
            shape.tyre = tyre > 0.05f ? tyre : 0.33f;
            return shape;
        }

        // the Body part this car wears (its roof is elsewhere than the stock one's); null for the stock body
        GameObject OtherBody(CarModelLibrary.Entry entry)
        {
            string worn = Parts[CarPartSlot.Body];
            if (worn.Length == 0 || entry.parts == null) return null;
            foreach (var part in entry.parts)
                if (part.id == worn) return part.model;
            return null;
        }

        // a kit part, the hat or the underglow (or something under one), up to root
        static bool IsAddOn(Transform t, Transform root)
        {
            for (var p = t; p && p != root; p = p.parent)
                if (p.name.StartsWith(KitName) || p.name == HatName || p.name.StartsWith(HatName + " ")) return true;
            return false;
        }

        // highest body point near (x, z) in a square of half size r; NaN when none
        static float TopAt(BodyShape s, float x, float z, float r)
        {
            float best = float.NaN;
            foreach (var p in s.points)
                if (Mathf.Abs(p.x - x) < r && Mathf.Abs(p.z - z) < r && !(p.y <= best)) best = p.y;
            return best;
        }

        // the far reach of points inside a box, at a percentile (mirrors and aerials drop out)
        static float Reach(BodyShape s, System.Func<Vector3, bool> inside, System.Func<Vector3, float> along, float share, float fallback)
        {
            var values = new List<float>();
            foreach (var p in s.points)
                if (inside(p)) values.Add(along(p));
            if (values.Count < 4) return fallback;
            return OrderStat.At(values.ToArray(), Mathf.Clamp(Mathf.RoundToInt(share * (values.Count - 1)), 0, values.Count - 1));
        }

        // body part slots
        const int PartDark = 0, PartTopper = 1, PartAccent = 2, PartSlots = 3;

        void DressKit()
        {
            if (!Dressed || !body) return;
            using var _ = KitMarker.Auto();
            foreach (Transform child in body)
                if (child.name == AerialName)
                {
                    child.name += " (old)";
                    DestroySafe(child.gameObject);
                }
            ClearKitMaterials();
            var neon = GetComponent<NeonUnderglow>();
            var choice = Kit;
            if (!library || library.Count == 0 || library.Selectable(model) != model)
            {
                if (neon) neon.Set(-1, null, default);
                return;
            }
            if (choice.Topper < 0 && choice.Neon < 0)
            {
                // nothing to place: the body need not be measured
                if (neon) neon.Set(-1, null, default);
                return;
            }
            var entry = library[model];
            var shape = MeasureKit(entry);
            if (shape == null)
            {
                if (neon) neon.Set(-1, null, default);
                return;
            }

            if (choice.Topper >= 0) Aerial(shape, entry, choice, PartMaterials(choice));

            if (choice.Neon >= 0)
            {
                if (!neon) neon = gameObject.AddComponent<NeonUnderglow>();
                neon.Set(choice.Neon, body, new NeonUnderglow.Layout
                {
                    midX = shape.midX, halfWidth = shape.halfWidth, back = shape.back, front = shape.front, sill = shape.sill,
                    rearAxle = shape.rearAxle, frontAxle = shape.frontAxle, tyre = shape.tyre,
                });
            }
            else if (neon) neon.Set(-1, null, default);
        }

        Material[] PartMaterials(CarKit choice)
        {
            var dark = KitMaterial("KitDark", new Color(0.06f, 0.06f, 0.065f), 0.1f, 0.35f);
            var (topperColor, accentColor) = TopperColors(choice.Topper);
            var topper = KitMaterial("KitTopper", topperColor, 0f, 0.45f);
            if (choice.Topper is 0 or 4) kitTopper = topper;
            var accent = KitMaterial("KitAccent", accentColor, 0f, 0.4f);
            return new[] { dark, topper, accent };
        }

        void TintKit()
        {
            if (kitTopper) kitTopper.SetColor(BaseColorId, color);
        }

        (Color topper, Color accent) TopperColors(int topper) => topper switch
        {
            0 => (color, new Color(0.95f, 0.95f, 0.92f)),             // ball: the car's colour
            1 => (new Color(1f, 0.82f, 0.1f), Color.white),           // star
            2 => (new Color(0.92f, 0.12f, 0.22f), Color.white),       // heart
            3 => (new Color(1f, 0.86f, 0.12f), new Color(1f, 0.45f, 0.05f)), // duck, orange beak
            4 => (color, new Color(0.95f, 0.95f, 0.92f)),             // flag: the car's colour
            _ => (new Color(0.96f, 0.96f, 0.94f), Color.white),       // dice
        };

        // the rear edge of the deck and its height, on the car's middle line
        static void Deck(BodyShape s, out float edge, out float height)
        {
            float strip = s.halfWidth * 0.35f;
            float upper = Mathf.Lerp(s.bottom, s.top, 0.45f);
            edge = Reach(s, p => Mathf.Abs(p.x - s.midX) < strip && p.y > upper, p => p.z, 0.01f, s.back);
            float y = TopAt(s, s.midX, edge + 0.12f, 0.08f);
            height = float.IsNaN(y) ? Mathf.Lerp(s.bottom, s.top, 0.7f) : y;
            // the very edge, at that height
            float h = height;
            edge = Reach(s, p => Mathf.Abs(p.x - s.midX) < strip && p.y > h - 0.12f, p => p.z, 0.01f, edge);
        }

        static float DeckHalfWidth(BodyShape s, float edge, float height) =>
            Reach(s, p => p.z > edge - 0.05f && p.z < edge + 0.45f && p.y > height - 0.3f && p.y < height + 0.05f,
                p => Mathf.Abs(p.x - s.midX), 0.97f, s.halfWidth * 0.85f);

        // where the doors end below, between the wheels
        static float SillHeight(BodyShape s)
        {
            float from = s.rearAxle + s.tyre * 1.15f, to = s.frontAxle - s.tyre * 1.15f;
            if (to - from < 0.2f)
            {
                from = Mathf.Lerp(s.back, s.front, 0.4f);
                to = Mathf.Lerp(s.back, s.front, 0.6f);
            }
            return Reach(s, p => p.z > from && p.z < to && Mathf.Abs(p.x - s.midX) > s.halfWidth * 0.55f, p => p.y, 0.01f, s.bottom + 0.1f);
        }

        // ---------------------------------------------------------------- aerial

        const float AerialLength = 0.62f;
        const int FlagTopper = 4;

        // rear left, on the deck (or the roof's back on a hatch)
        static Vector3 AerialPlace(BodyShape s)
        {
            Deck(s, out float edge, out float deckY);
            float half = DeckHalfWidth(s, edge, deckY);
            float x = s.midX - half * 0.62f, z = edge + 0.24f;
            float y = TopAt(s, x, z, 0.06f);
            return new Vector3(x, (float.IsNaN(y) ? deckY : y) - 0.005f, z);
        }

        void Aerial(BodyShape s, CarModelLibrary.Entry entry, CarKit choice, Material[] materials)
        {
            var root = new GameObject(AerialName).transform;
            root.SetParent(body, false);
            root.localPosition = body.InverseTransformPoint(transform.TransformPoint(s.aerial));
            root.localRotation = Quaternion.Inverse(body.localRotation);
            float bodyScale = Mathf.Max(1e-4f, entry.scale);
            root.localScale = Vector3.one / bodyScale;

            var foot = new KitMesh(PartSlots);
            foot.Tube(PartDark, Vector3.zero, new Vector3(0f, 0.035f, 0f), 0.022f, 0.016f, 10);
            Attach(root, "Foot", foot, materials);

            const float From = 0.03f, Thick = 0.0075f, Thin = 0.0045f;
            var rod = Attach(root, "Rod", AerialSway.RodMesh(AerialLength, From, Thick, Thin), materials[PartDark]);
            var topper = new KitMesh(PartSlots);
            Topper(topper, choice.Topper, Vector3.zero);
            var tip = Attach(root, "Topper", topper, materials);
            var flag = choice.Topper == FlagTopper ? Attach(root, "Flag", AerialSway.FlagMesh(), materials[PartTopper]) : null;
            root.gameObject.AddComponent<AerialSway>().Setup(choice.Topper, rod.sharedMesh, rod.GetComponent<MeshRenderer>(), tip.transform,
                AerialLength, From, Thick, Thin, flag);
        }

        static MeshFilter Attach(Transform parent, string name, KitMesh g, Material[] materials) => Attach(parent, name, g.ToMesh("Kit (" + name + ")"), materials);

        static MeshFilter Attach(Transform parent, string name, Mesh mesh, params Material[] materials)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            var filter = go.GetComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            go.AddComponent<OwnedMesh>().mesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return filter;
        }

        static void Topper(KitMesh g, int topper, Vector3 tip)
        {
            switch (topper)
            {
                case 0: // foam ball
                    g.Sphere(PartTopper, tip + Vector3.up * 0.055f, Vector3.one * 0.065f, 14, 10);
                    break;
                case 1: // star, facing back and front
                {
                    var star = new List<Vector2>();
                    for (int i = 0; i < 10; i++)
                    {
                        float ang = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                        float r = i % 2 == 0 ? 0.085f : 0.036f;
                        star.Add(new Vector2(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r));
                    }
                    g.Extrude(PartTopper, tip + Vector3.up * 0.075f, star, Vector3.right, Vector3.up, Vector3.forward, 0.03f);
                    break;
                }
                case 2: // heart
                {
                    var heart = new List<Vector2>();
                    for (int i = 0; i < 28; i++)
                    {
                        float t = i * Mathf.PI * 2f / 28f;
                        float hx = 16f * Mathf.Pow(Mathf.Sin(t), 3f);
                        float hy = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
                        heart.Add(new Vector2(hx, hy + 2f) * 0.0048f);
                    }
                    g.Extrude(PartTopper, tip + Vector3.up * 0.08f, heart, Vector3.right, Vector3.up, Vector3.forward, 0.034f);
                    break;
                }
                case 3: // rubber duck, looking ahead
                {
                    Vector3 b = tip + Vector3.up * 0.045f;
                    g.Sphere(PartTopper, b, new Vector3(0.062f, 0.045f, 0.08f), 14, 10);
                    g.Sphere(PartTopper, b + new Vector3(0f, 0.065f, 0.045f), Vector3.one * 0.04f, 12, 8);
                    g.Sphere(PartTopper, b + new Vector3(0f, 0.025f, -0.07f), new Vector3(0.03f, 0.03f, 0.025f), 8, 6);
                    g.Box(PartAccent, b + new Vector3(0f, 0.06f, 0.095f), new Vector3(0.022f, 0.008f, 0.024f), Quaternion.identity);
                    foreach (float side in new[] { -1f, 1f })
                        g.Sphere(PartDark, b + new Vector3(side * 0.024f, 0.078f, 0.072f), Vector3.one * 0.0075f, 6, 4);
                    break;
                }
                case FlagTopper: // the rod's knob; the flag itself is cloth (FlagCloth)
                    g.Sphere(PartAccent, tip + Vector3.up * 0.012f, Vector3.one * 0.014f, 8, 6);
                    break;
                default: // dice
                {
                    Vector3 c = tip + Vector3.up * 0.05f;
                    float h = 0.045f;
                    g.Box(PartTopper, c, Vector3.one * h, Quaternion.identity);
                    void Pip(Vector3 n, Vector2 at)
                    {
                        Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                        Vector3 v = Vector3.Cross(n, u);
                        Vector3 p = c + n * (h + 0.001f) + u * at.x + v * at.y;
                        g.Box(PartDark, p, new Vector3(0.008f, 0.008f, 0.008f), Quaternion.LookRotation(n, u));
                    }
                    float o = 0.022f;
                    Pip(Vector3.back, Vector2.zero);                                           // 1, seen from behind
                    Pip(Vector3.forward, new(-o, -o)); Pip(Vector3.forward, new(o, o));        // 2
                    Pip(Vector3.up, new(-o, -o)); Pip(Vector3.up, Vector2.zero); Pip(Vector3.up, new(o, o)); // 3
                    foreach (var side in new[] { Vector3.left, Vector3.right })                // 4 and 4
                    {
                        Pip(side, new(-o, -o)); Pip(side, new(o, -o)); Pip(side, new(-o, o)); Pip(side, new(o, o));
                    }
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- wheels

        // a wheel mesh with the kit's rim and/or tyre (and the disc moved to the fitted caliper), per stock mesh and choice
        struct WheelKey : System.IEquatable<WheelKey>
        {
            public Mesh mesh;
            public int rim, tyre, side;
            public bool Equals(WheelKey o) => mesh == o.mesh && rim == o.rim && tyre == o.tyre && side == o.side;
            public override bool Equals(object obj) => obj is WheelKey o && Equals(o);
            public override int GetHashCode() => (mesh ? mesh.GetHashCode() : 0) * 397 ^ rim * 31 ^ tyre * 7 ^ side;
        }

        class WheelPlan
        {
            public Mesh mesh;
            // per submesh of the new mesh: the stock slot it keeps (its material), or -1 - KitWheels slot
            public int[] sources;
            // caliper fit along the axle (wheel mesh space, outboard +): scaled about pivotU by scale, then moved by shift
            public float pivotU, scale = 1f, shift;
        }

        static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        static readonly Dictionary<WheelKey, WheelPlan> WheelMeshes = new();
        // tried on in the garage and taken off again: this many more made wheels, and the ones nobody wears go
        const int LooseWheels = 48;
        static int wheelsMade;

        /// <summary>Destroys the made wheels no car wears any more: over half a megabyte each, and the garage makes four for every rim
        /// looked at. With the old map, and in between once many have gathered.</summary>
        public static void ForgetWheels() => ForgetWheels(null);

        static void ForgetWheels(List<WheelJob> wanted)
        {
            wheelsMade = 0;
            var worn = new HashSet<Mesh>();
            foreach (var filter in FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (filter.sharedMesh) worn.Add(filter.sharedMesh);
            var loose = new HashSet<Mesh>();
            var keys = new List<WheelKey>();
            foreach (var pair in WheelMeshes)
            {
                if (wanted != null && wanted.Exists(j => j.key.Equals(pair.Key))) continue;
                var mesh = pair.Value?.mesh;
                if (!mesh || mesh == pair.Key.mesh || worn.Contains(mesh)) continue;
                loose.Add(mesh);
                keys.Add(pair.Key);
            }
            if (loose.Count == 0) return;
            foreach (var key in keys) WheelMeshes.Remove(key);
            // asked again, they are made again
            Asked.Clear();
            BrakeGlow.Forget(loose);
            var shapes = new List<(Mesh, int, TyreKind, bool)>();
            foreach (var key in TyreShapes.Keys) if (loose.Contains(key.mesh)) shapes.Add(key);
            foreach (var key in shapes) TyreShapes.Remove(key);
            foreach (var mesh in loose) DestroySafe(mesh);
        }

        void DressWheels(CarModelLibrary.Entry entry)
        {
            if (Dressed && body) FitWheels(entry, Kit.RimStyle, Kit.Tyre);
        }

        struct WheelJob
        {
            public WheelKey key;
            public MeshFilter main;
            public MeshRenderer renderer;
            public List<MeshFilter> calipers;
            public Transform wheel;
            public Vector3 centre;
            public float side;
        }

        // the wheels under root, a car's body or the stock model; toCar takes root's world to car space
        static List<WheelJob> FindWheels(CarModelLibrary.Entry entry, Transform root, Matrix4x4 toCar, int rimStyle, int tyre)
        {
            var jobs = new List<WheelJob>();
            Vector3 right = toCar.inverse.MultiplyVector(Vector3.right).normalized;
            foreach (string node in entry.wheelNodes)
            {
                var wheel = FindDeep(root, node);
                if (!wheel) continue;
                MeshFilter main = null;
                var filters = wheel.GetComponentsInChildren<MeshFilter>(true);
                foreach (var f in filters)
                    if (!f.name.StartsWith("caliper") && f.sharedMesh && f.sharedMesh.isReadable) { main = f; break; }
                if (!main) continue;
                var renderer = main.GetComponent<MeshRenderer>();
                if (!renderer) continue;
                var mesh = main.sharedMesh;
                Vector3 centre = mesh.bounds.center;
                float side = Mathf.Sign(main.transform.InverseTransformDirection(right).x
                                        * toCar.MultiplyPoint3x4(main.transform.TransformPoint(centre)).x);
                if (side == 0f) side = 1f;

                var calipers = new List<MeshFilter>();
                foreach (var f in filters)
                    if (f.name.StartsWith("caliper") && f.sharedMesh && f.sharedMesh.isReadable) calipers.Add(f);
                jobs.Add(new WheelJob
                {
                    key = new WheelKey { mesh = mesh, rim = rimStyle, tyre = tyre, side = (int)side },
                    main = main, renderer = renderer, calipers = calipers, wheel = wheel, centre = centre, side = side,
                });
            }
            return jobs;
        }

        void FitWheels(CarModelLibrary.Entry entry, int rimStyle, int tyre)
        {
            var jobs = FindWheels(entry, body, transform.worldToLocalMatrix, rimStyle, tyre);
            if (wheelsMade > LooseWheels) ForgetWheels(jobs);
            PlanWheels(jobs);
            foreach (var job in jobs)
            {
                var plan = WheelMeshes[job.key];
                if (plan == null) continue;
                var main = job.main;
                if (plan.mesh && plan.mesh != job.key.mesh)
                {
                    var stock = job.renderer.sharedMaterials;
                    var materials = new Material[plan.sources.Length];
                    for (int i = 0; i < materials.Length; i++)
                    {
                        int src = plan.sources[i];
                        materials[i] = src >= 0 ? (src < stock.Length ? stock[src] : stock[stock.Length - 1]) : WheelMaterial(-1 - src, tyre, i, plan.mesh, main.transform);
                    }
                    main.sharedMesh = plan.mesh;
                    job.renderer.sharedMaterials = materials;
                    // the wheel's other meshes (a split tyre on some models) go when both halves are ours
                    if (rimStyle >= 0 && tyre >= 0)
                        foreach (var f in job.wheel.GetComponentsInChildren<MeshFilter>(true))
                            if (f != main && !f.name.StartsWith("caliper") && f.TryGetComponent(out MeshRenderer other)) other.enabled = false;
                }
                if (!Mathf.Approximately(plan.scale, 1f) || Mathf.Abs(plan.shift) > 1e-5f)
                    foreach (var c in job.calipers) FitCaliper(c, main, job.centre, job.side, plan);
            }
        }

        // the wheels not met yet: read and made into meshes here, worked out side by side on the other cores
        static void PlanWheels(List<WheelJob> jobs)
        {
            List<WheelWork> fresh = null;
            foreach (var job in jobs)
            {
                if (WheelMeshes.ContainsKey(job.key)) continue;
                if (Warming.TryGetValue(job.key, out var begun))
                {
                    FinishWheel(begun.work, begun.task);
                    continue;
                }
                WheelMeshes[job.key] = null;
                fresh ??= new List<WheelWork>();
                fresh.Add(new WheelWork(job.key, job.renderer.sharedMaterials, job.centre, job.side, MeasureCaliper(job.main, job.calipers, job.centre, job.side)));
            }
            if (fresh == null) return;
            using var _ = WheelPlanMarker.Auto();
            System.Threading.Tasks.Parallel.ForEach(fresh, work => work.Run());
            foreach (var work in fresh) WheelMeshes[work.key] = work.Make();
        }

        // wheels asked for ahead of the car that wears them (WheelsReady), by wheel and by car
        static readonly Dictionary<WheelKey, (WheelWork work, System.Threading.Tasks.Task task)> Warming = new();
        static readonly Dictionary<(Object model, int rim, int tyre), List<WheelKey>> Asked = new();

        static void FinishWheel(WheelWork work, System.Threading.Tasks.Task task)
        {
            Warming.Remove(work.key);
            WheelMeshes[work.key] = null;
            using var _ = WheelPlanMarker.Auto();
            task.Wait();
            WheelMeshes[work.key] = work.Make();
        }

        /// <summary>True once the wheels this model wears with this kit are made. The first asking starts them on another core, the
        /// later ones make one mesh each: a car whose look changes waits for it a few frames as it was, instead of holding up the game.</summary>
        public bool WheelsReady(int wantedModel, CarKit wantedKit)
        {
            if (!library || library.Count == 0) return true;
            var entry = library[Mathf.Clamp(wantedModel, 0, library.Count - 1)];
            if (!entry.model) return true;
            var ask = ((Object)entry.model, wantedKit.RimStyle, wantedKit.Tyre);
            if (!Asked.TryGetValue(ask, out var keys))
            {
                Asked[ask] = keys = new List<WheelKey>();
                foreach (var job in FindWheels(entry, entry.model.transform, StockToCar(entry), ask.Item2, ask.Item3))
                {
                    if (keys.Contains(job.key)) continue;
                    keys.Add(job.key);
                    if (WheelMeshes.ContainsKey(job.key) || Warming.ContainsKey(job.key)) continue;
                    var work = new WheelWork(job.key, job.renderer.sharedMaterials, job.centre, job.side, MeasureCaliper(job.main, job.calipers, job.centre, job.side));
                    Warming[job.key] = (work, System.Threading.Tasks.Task.Run(work.Run));
                }
            }
            foreach (var key in keys)
            {
                if (!Warming.TryGetValue(key, out var begun)) continue;
                if (begun.task.IsCompleted) FinishWheel(begun.work, begun.task);
                return false;
            }
            return true;
        }

        static KitWheels.Caliper MeasureCaliper(MeshFilter main, List<MeshFilter> calipers, Vector3 centre, float side)
        {
            var cal = new KitWheels.Caliper { uMin = float.MaxValue, uMax = float.MinValue, rMin = float.MaxValue, rMax = 0f };
            foreach (var f in calipers)
            {
                Matrix4x4 m = main.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                foreach (var v in f.sharedMesh.vertices)
                {
                    Vector3 p = m.MultiplyPoint3x4(v) - centre;
                    float u = p.x * side, r = Mathf.Sqrt(p.y * p.y + p.z * p.z);
                    cal.uMin = Mathf.Min(cal.uMin, u);
                    cal.uMax = Mathf.Max(cal.uMax, u);
                    cal.rMin = Mathf.Min(cal.rMin, r);
                    cal.rMax = Mathf.Max(cal.rMax, r);
                    cal.has = true;
                }
            }
            return cal;
        }

        static bool IsDiscName(string n) => n.Contains("brakedisc") || n.Contains("brake_disc") || n.Contains("rotor");

        class WheelWork
        {
            public readonly WheelKey key;
            readonly Vector3 centre;
            readonly float side, stockWidth;
            readonly KitWheels.Caliper cal;
            readonly string name;
            readonly int subs;
            // what each submesh is: 0 tyre, 1 rim, 2 brake disc; -1 by radius on one-material wheels
            readonly int[] kinds;
            readonly bool byMaterial, bumped;
            readonly List<Vector3> vertices = new(), normals = new();
            readonly List<Vector2> uvs = new();
            readonly List<int>[] tris;
            readonly string[] worn; // the stock materials' names

            WheelPlan plan;
            List<Vector3> outVerts;
            List<List<int>> subsOut;

            /// <summary>Reads the mesh and the materials (main thread).</summary>
            public WheelWork(WheelKey key, Material[] materials, Vector3 centre, float side, KitWheels.Caliper cal)
            {
                this.key = key;
                this.centre = centre;
                this.side = side;
                this.cal = cal;
                KitRims.Prepare(key.rim);
                var mesh = key.mesh;
                name = mesh.name;
                stockWidth = mesh.bounds.size.x;
                subs = mesh.subMeshCount;
                mesh.GetVertices(vertices);
                mesh.GetNormals(normals);
                mesh.GetUVs(0, uvs);
                byMaterial = materials != null && materials.Length >= subs && subs > 1;
                kinds = new int[subs];
                tris = new List<int>[subs];
                for (int s = 0; s < subs; s++)
                {
                    tris[s] = new List<int>();
                    mesh.GetTriangles(tris[s], s);
                    string n = byMaterial && materials[s] ? NameOf(materials[s]).ToLowerInvariant() : "";
                    kinds[s] = byMaterial ? (IsTyre(n) ? 0 : IsDiscName(n) ? 2 : 1) : -1;
                }
                worn = System.Array.ConvertAll(materials ?? System.Array.Empty<Material>(), m => m ? m.name : "");
                foreach (var m in materials)
                    bumped |= m && m.HasProperty(BumpMapId) && m.GetTexture(BumpMapId);
            }

            /// <summary>The new mesh from the worked out points (main thread).</summary>
            public WheelPlan Make()
            {
                if (plan != null && plan.mesh) WheelBlur.MeasureAhead(plan.mesh, vertices, tris, worn, key.side > 0);
                if (plan == null || plan.mesh || subsOut == null) return plan;
                var result = new Mesh { name = name + " (kit)" };
                if (outVerts.Count > 65000) result.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                result.SetVertices(outVerts);
                result.SetNormals(normals);
                result.SetUVs(0, uvs);
                result.subMeshCount = subsOut.Count;
                for (int s = 0; s < subsOut.Count; s++) result.SetTriangles(subsOut[s], s, false);
                result.RecalculateBounds();
                // only a normal map asks for them
                if (bumped) result.RecalculateTangents();
                plan.mesh = result;
                WheelBlur.MeasureAhead(result, outVerts, subsOut, System.Array.ConvertAll(plan.sources,
                    src => src < 0 ? KitWheelName(-1 - src) : worn.Length > 0 ? worn[Mathf.Min(src, worn.Length - 1)] : ""), key.side > 0);
                wheelsMade++;
                return plan;
            }

            /// <summary>The sums: any thread, no Unity objects.</summary>
            public void Run()
            {
                int rimStyle = key.rim, tyre = key.tyre;
                if (vertices.Count < 8) return;
                float Radial(Vector3 v) => Mathf.Sqrt((v.y - centre.y) * (v.y - centre.y) + (v.z - centre.z) * (v.z - centre.z));
                float U(Vector3 v) => (v.x - centre.x) * side;

                float R = 0f;
                foreach (var v in vertices) R = Mathf.Max(R, Radial(v));
                if (R <= 0f) return;

                // each triangle by its submesh's material, or by radius on one-material wheels
                const float SplitShare = 0.72f;
                int Kind(int s, int t)
                {
                    if (kinds[s] >= 0) return kinds[s];
                    var c = (vertices[tris[s][t]] + vertices[tris[s][t + 1]] + vertices[tris[s][t + 2]]) / 3f;
                    return Radial(c) > R * SplitShare ? 0 : 1;
                }

                // sizes: width and the bead (tyre's inner edge) from the tyre's own vertices
                float tyreInner = float.MaxValue, width = 0f;
                for (int s = 0; s < subs; s++)
                    for (int t = 0; t < tris[s].Count; t += 3)
                    {
                        if (Kind(s, t) != 0) continue;
                        for (int k = 0; k < 3; k++)
                        {
                            var v = vertices[tris[s][t + k]];
                            tyreInner = Mathf.Min(tyreInner, Radial(v));
                            width = Mathf.Max(width, Mathf.Abs(U(v)) * 2f);
                        }
                    }
                if (tyreInner == float.MaxValue || !byMaterial) tyreInner = R * 0.70f;
                if (width <= 0f) width = stockWidth * 0.95f;

                bool keepTyre = tyre < 0, keepRim = rimStyle < 0;
                plan = new WheelPlan();

                // the caliper between the stock face and the wall behind it; the disc moves along to stay in its jaws
                float discShift = 0f;
                if (keepRim && cal.has)
                {
                    float mid = (cal.uMin + cal.uMax) * 0.5f, band0 = cal.rMin + R * 0.03f, band1 = cal.rMax + R * 0.01f;
                    var ahead = new List<float>();
                    var behind = new List<float>();
                    // every rim triangle reaching into the caliper's band: spokes in front of it, the back wall behind
                    for (int s = 0; s < subs; s++)
                        for (int t = 0; t < tris[s].Count; t += 3)
                        {
                            if (Kind(s, t) != 1) continue;
                            float r0 = float.MaxValue, r1 = 0f;
                            for (int k = 0; k < 3; k++)
                            {
                                float r = Radial(vertices[tris[s][t + k]]);
                                r0 = Mathf.Min(r0, r);
                                r1 = Mathf.Max(r1, r);
                            }
                            if (r1 < band0 || r0 > band1) continue;
                            for (int k = 0; k < 3; k++)
                            {
                                float u = U(vertices[tris[s][t + k]]);
                                (u > mid ? ahead : behind).Add(u);
                            }
                        }
                    float margin = R * 0.012f;
                    float upper = ahead.Count > 0 ? Percentile(ahead, 0.01f) - margin : float.MaxValue;
                    float lower = behind.Count > 0 ? Percentile(behind, 0.99f) + margin : float.MinValue;
                    float w = cal.uMax - cal.uMin;
                    if (cal.uMax > upper || cal.uMin < lower)
                    {
                        float room = upper - lower;
                        float scale = room < w && room > w * 0.35f ? room / w : 1f;
                        float lo = cal.uMin, hi = cal.uMin + w * scale;
                        float target = hi > upper ? upper - w * scale : lo < lower ? lower : lo;
                        plan.pivotU = cal.uMin;
                        plan.scale = scale;
                        plan.shift = target - cal.uMin;
                        // the disc keeps its place in the jaws
                        float disc = DiscMiddle(vertices, tris, kinds, side, centre, (cal.uMin + cal.uMax) * 0.5f);
                        discShift = target + (disc - cal.uMin) * scale - disc;
                        Debug.Log($"[CarParty] {name}: caliper fitted inside the rim (moved {plan.shift * 100f:0.0} cm, width x{scale:0.00})");
                    }
                }

                if (keepTyre && keepRim && Mathf.Abs(discShift) < 1e-6f)
                {
                    plan.mesh = key.mesh;
                    return;
                }

                float rimR = keepTyre ? tyreInner : keepRim ? Mathf.Min(tyreInner, R * 0.9f) : KitWheels.RimRadiusFor(tyre, R);
                var made = KitWheels.Build(rimStyle, tyre, R, width, rimR, cal);
                var moved = new KitMesh(KitWheels.SlotCount);
                moved.Stamp(made, Matrix4x4.TRS(centre, Quaternion.identity, new Vector3(side, 1f, 1f)));

                // the new mesh: the stock vertices (the kept triangles use them), then ours
                outVerts = new List<Vector3>(vertices);
                if (Mathf.Abs(discShift) > 1e-6f)
                {
                    var moveIt = new HashSet<int>();
                    for (int s = 0; s < subs; s++)
                        if (kinds[s] == 2) moveIt.UnionWith(tris[s]);
                    foreach (int i in moveIt) outVerts[i] += new Vector3(discShift * side, 0f, 0f);
                }
                int baseIndex = outVerts.Count;
                outVerts.AddRange(moved.Vertices);
                if (normals.Count != vertices.Count) { normals.Clear(); for (int i = 0; i < vertices.Count; i++) normals.Add(Vector3.up); }
                normals.AddRange(moved.Normals);
                if (uvs.Count != vertices.Count) { uvs.Clear(); for (int i = 0; i < vertices.Count; i++) uvs.Add(Vector2.zero); }
                uvs.AddRange(moved.Uvs);

                subsOut = new List<List<int>>();
                var sources = new List<int>();
                for (int s = 0; s < subs; s++)
                {
                    var keep = new List<int>();
                    for (int t = 0; t < tris[s].Count; t += 3)
                    {
                        int kind = Kind(s, t);
                        if (kind == 0 ? !keepTyre : !keepRim) continue;
                        keep.Add(tris[s][t]); keep.Add(tris[s][t + 1]); keep.Add(tris[s][t + 2]);
                    }
                    if (keep.Count == 0) continue;
                    subsOut.Add(keep);
                    sources.Add(s);
                }
                for (int slot = 0; slot < KitWheels.SlotCount; slot++)
                {
                    if (!moved.Has(slot)) continue;
                    var list = new List<int>();
                    foreach (int i in moved.Triangles(slot)) list.Add(i + baseIndex);
                    subsOut.Add(list);
                    sources.Add(-1 - slot);
                }

                plan.sources = sources.ToArray();
            }
        }

        static float DiscMiddle(List<Vector3> vertices, List<int>[] tris, int[] kinds, float side, Vector3 centre, float fallback)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            for (int s = 0; s < kinds.Length; s++)
                if (kinds[s] == 2)
                    foreach (int i in tris[s])
                    {
                        float u = (vertices[i].x - centre.x) * side;
                        lo = Mathf.Min(lo, u);
                        hi = Mathf.Max(hi, u);
                    }
            return lo <= hi ? (lo + hi) * 0.5f : fallback;
        }

        static float Percentile(List<float> values, float share)
        {
            values.Sort();
            return values[Mathf.Clamp(Mathf.RoundToInt(share * (values.Count - 1)), 0, values.Count - 1)];
        }

        // the caliper scaled along the axle about its inner edge and moved along it (wheel mesh space)
        static void FitCaliper(MeshFilter caliper, MeshFilter main, Vector3 centre, float side, WheelPlan plan)
        {
            var t = caliper.transform;
            Vector3 axleWorld = main.transform.TransformDirection(Vector3.right * side).normalized;
            float unit = main.transform.lossyScale.x;
            if (!Mathf.Approximately(plan.scale, 1f))
            {
                // the caliper's own axis along the axle
                Vector3 local = t.InverseTransformDirection(axleWorld);
                int axis = Mathf.Abs(local.x) >= Mathf.Abs(local.y) && Mathf.Abs(local.x) >= Mathf.Abs(local.z) ? 0 : Mathf.Abs(local.y) >= Mathf.Abs(local.z) ? 1 : 2;
                Vector3 s = t.localScale;
                s[axis] *= plan.scale;
                t.localScale = s;
                // scaling about its pivot moved the inner edge: put it back on pivotU
                float pivotU = Vector3.Dot(main.transform.InverseTransformPoint(t.position) - centre, Vector3.right * side);
                float edgeMoved = (plan.pivotU - pivotU) * (plan.scale - 1f);
                t.position += axleWorld * (-edgeMoved * Mathf.Abs(unit));
            }
            t.position += axleWorld * (plan.shift * Mathf.Abs(unit));
        }

        static string KitWheelName(int slot) => slot switch
        {
            KitWheels.TyreSlot => "Tyre (kit)",
            KitWheels.RimSlot => "Rim (kit)",
            KitWheels.DarkSlot => "RimDark (kit)",
            KitWheels.DiscSlot => "BrakeDisc (kit)",
            KitWheels.StripeSlot => "TyreWall (kit)",
            _ => "Chrome (kit)",
        };

        Material WheelMaterial(int slot, int tyre, int index, Mesh mesh, Transform wheel)
        {
            if (!tyreShader) tyreShader = Shader.Find(TyreShaderName);
            if (!wheelShader) wheelShader = Shader.Find(WheelShaderName);
            Material m = slot switch
            {
                KitWheels.TyreSlot => NewMaterial(tyreShader, KitWheelName(slot), new Color(0.075f, 0.075f, 0.08f), 0f, 0.22f),
                KitWheels.RimSlot => NewMaterial(wheelShader, KitWheelName(slot), new Color(0.74f, 0.75f, 0.77f), 0.2f, 0.45f),
                KitWheels.DarkSlot => NewMaterial(wheelShader, KitWheelName(slot), new Color(0.045f, 0.045f, 0.05f), 0.1f, 0.3f),
                KitWheels.DiscSlot => NewMaterial(wheelShader, KitWheelName(slot), new Color(0.38f, 0.38f, 0.39f), 0.3f, 0.4f),
                KitWheels.StripeSlot => NewMaterial(null, KitWheelName(slot), tyre == 4 ? new Color(0.78f, 0.06f, 0.05f) : new Color(0.93f, 0.93f, 0.9f), 0f, 0.25f),
                _ => NewMaterial(null, KitWheelName(slot), new Color(0.8f, 0.81f, 0.83f), 0.8f, 0.55f),
            };
            if (m.HasProperty(DiscId)) m.SetFloat(DiscId, slot == KitWheels.DiscSlot ? 1f : 0f);
            if (m.HasProperty(AxleId))
            {
                // the dirt shaders' hub (ShapeTyre), from the new mesh
                Bounds box = index < mesh.subMeshCount ? mesh.GetSubMesh(index).bounds : mesh.bounds;
                Vector3 size = box.size;
                int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
                Vector3 axle = Vector3.zero;
                axle[thin] = 1f;
                float radius = Mathf.Max(size[(thin + 1) % 3], size[(thin + 2) % 3]) * 0.5f;
                if (radius > 0f)
                {
                    m.SetVector(AxleId, axle);
                    m.SetVector(HubId, new Vector4(box.center.x, box.center.y, box.center.z, radius));
                    if (slot == KitWheels.TyreSlot) WearTyre(m, mesh, index, KitTyres[Mathf.Clamp(tyre, 0, KitTyres.Length - 1)], wheel, transform.right);
                }
            }
            // goes with the body (ClearTrim)
            wheelCopies.Add(m);
            return m;
        }
    }
}

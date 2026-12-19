using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    // garage add-ons (CarKit): spoiler, front piece, skirts and an aerial topper as one "Kit" node on the body, built in
    // code from the body's own shape; rims and tyres turned into the wheel meshes (KitWheels); underglow (NeonUnderglow).
    // Every wheel also gets its brake caliper fitted between the rim's face and its back (some models had the spokes
    // running through it).
    public partial class CarVisuals
    {
        [SerializeField] int kit;

        const string KitName = "Kit", AerialName = "KitAerial";

        // per-car materials of the add-ons, made again with them (the turned wheels' go with the body, in wheelCopies)
        readonly List<Material> kitMaterials = new();
        // kitTopper: the topper's coat when it wears the car's colour (ball, flag)
        Material kitPaint, kitTopper;

        public CarKit Kit => new(kit);

        public void SetKit(CarKit value)
        {
            if (value.Packed == kit) return;
            var old = Kit;
            kit = value.Packed;
            if (!Application.isPlaying) return;
            // rims and tyres live in the wheel meshes: a fresh body; the rest sit on top of it
            if (old.RimStyle != value.RimStyle || old.Tyre != value.Tyre)
            {
                Build();
                Paint();
                PaintRims();
                Dress();
            }
            DressKit();
        }

        void ClearKitMaterials()
        {
            foreach (var m in kitMaterials)
                if (m) Destroy(m);
            kitMaterials.Clear();
            kitPaint = kitTopper = null;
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

        // the body's points in car space (no wheels, lamps, hat or kit), per model
        class BodyShape
        {
            public Vector3[] points;
            public float midX, halfWidth, front, back, top, bottom;
            // wheel centres (car space) and tyre radius
            public float frontAxle, rearAxle, tyre;
        }

        static readonly Dictionary<Object, BodyShape> Shapes = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetKitCaches()
        {
            Shapes.Clear();
            WheelMeshes.Clear();
        }

        BodyShape ShapeOf(CarModelLibrary.Entry entry)
        {
            if (!entry.model || !body) return null;
            if (Shapes.TryGetValue(entry.model, out var cached)) return cached;
            using var _ = ShapeMarker.Auto();
            var wheelRoots = new List<Transform>();
            foreach (string node in entry.wheelNodes)
            {
                var w = FindDeep(body, node);
                if (w) wheelRoots.Add(w);
            }
            var lampRig = body.Find(LampRigName);
            var points = new List<Vector3>();
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable || IsAddOn(filter.transform, transform)) continue;
                if (lampRig && filter.transform.IsChildOf(lampRig)) continue;
                if (wheelRoots.Exists(w => filter.transform.IsChildOf(w))) continue;
                Matrix4x4 toCar = transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) points.Add(toCar.MultiplyPoint3x4(v));
            }
            if (points.Count < 32) return Shapes[entry.model] = null;

            var shape = new BodyShape { points = points.ToArray() };
            float Pct(System.Func<Vector3, float> f, float share)
            {
                var values = new float[points.Count];
                for (int i = 0; i < values.Length; i++) values[i] = f(points[i]);
                return OrderStat.At(values, Mathf.Clamp(Mathf.RoundToInt(share * (values.Length - 1)), 0, values.Length - 1));
            }
            float minX = Pct(p => p.x, 0.01f), maxX = Pct(p => p.x, 0.99f);
            shape.midX = (minX + maxX) * 0.5f;
            shape.halfWidth = (maxX - minX) * 0.5f;
            shape.front = Pct(p => p.z, 0.998f);
            shape.back = Pct(p => p.z, 0.002f);
            shape.top = Pct(p => p.y, 0.997f);
            shape.bottom = Pct(p => p.y, 0.003f);

            float fz = float.MinValue, rz = float.MaxValue, tyre = 0f;
            foreach (var w in wheelRoots)
            {
                float z = transform.InverseTransformPoint(w.position).z;
                fz = Mathf.Max(fz, z);
                rz = Mathf.Min(rz, z);
                var filter = w.GetComponentInChildren<MeshFilter>();
                if (filter && filter.sharedMesh)
                {
                    Vector3 e = Vector3.Scale(filter.sharedMesh.bounds.extents, filter.transform.lossyScale);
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
            Shapes[entry.model] = shape;
            return shape;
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
            values.Sort();
            return values[Mathf.Clamp(Mathf.RoundToInt(share * (values.Count - 1)), 0, values.Count - 1)];
        }

        // body part slots
        const int PartPaint = 0, PartDark = 1, PartMetal = 2, PartTopper = 3, PartAccent = 4, PartSlots = 5;

        void DressKit()
        {
            if (!Application.isPlaying || !body) return;
            using var _ = KitMarker.Auto();
            foreach (Transform child in body)
                if (child.name == KitName || child.name == AerialName)
                {
                    child.name += " (old)";
                    Destroy(child.gameObject);
                }
            ClearKitMaterials();
            var neon = GetComponent<NeonUnderglow>();
            var choice = Kit;
            if (!library || library.Count == 0 || library.Selectable(model) != model)
            {
                if (neon) neon.Set(-1, null, default);
                return;
            }
            var entry = library[model];
            var shape = ShapeOf(entry);
            if (shape == null)
            {
                if (neon) neon.Set(-1, null, default);
                return;
            }

            var parts = new KitMesh(PartSlots);
            // a model with its own wing keeps it: a kit spoiler would sit on top of it
            if (choice.Spoiler >= 0 && !entry.ownWing) Spoiler(parts, shape, choice.Spoiler);
            if (choice.Front >= 0) FrontPiece(parts, shape, choice.Front);
            if (choice.Skirts >= 0) Skirts(parts, shape, choice.Skirts);

            Matrix4x4 carToBody = body.worldToLocalMatrix * transform.localToWorldMatrix;
            bool any = false;
            for (int s = 0; s < PartSlots; s++) any |= parts.Has(s);
            if (any)
            {
                var partMaterials = PartMaterials(entry, choice);
                var moved = new KitMesh(PartSlots);
                moved.Stamp(parts, carToBody);
                var go = new GameObject(KitName, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(body, false);
                var mesh = moved.ToMesh("Kit (body)");
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<OwnedMesh>().mesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterials = partMaterials;
                // fitted after the body was bound: dents and scratches with it
                if (TryGetComponent(out CarDamage damage)) damage.AddPart(go.GetComponent<MeshFilter>());
            }
            if (choice.Topper >= 0) Aerial(shape, entry, choice, PartMaterials(entry, choice));

            if (choice.Neon >= 0)
            {
                if (!neon) neon = gameObject.AddComponent<NeonUnderglow>();
                neon.Set(choice.Neon, body, new NeonUnderglow.Layout
                {
                    midX = shape.midX, halfWidth = shape.halfWidth, back = shape.back, front = shape.front, sill = SillHeight(shape),
                    rearAxle = shape.rearAxle, frontAxle = shape.frontAxle, tyre = shape.tyre,
                });
            }
            else if (neon) neon.Set(-1, null, default);
        }

        Material[] PartMaterials(CarModelLibrary.Entry entry, CarKit choice)
        {
            var paint = entry.ownMaterials && material ? material : KitPaintMaterial();
            var dark = KitMaterial("KitDark", new Color(0.06f, 0.06f, 0.065f), 0.1f, 0.35f);
            var metal = KitMaterial("KitMetal", new Color(0.62f, 0.63f, 0.66f), 0.75f, 0.5f);
            var (topperColor, accentColor) = TopperColors(choice.Topper);
            var topper = KitMaterial("KitTopper", topperColor, 0f, 0.45f);
            if (choice.Topper is 0 or 4) kitTopper = topper;
            var accent = KitMaterial("KitAccent", accentColor, 0f, 0.4f);
            return new[] { paint, dark, metal, topper, accent };
        }

        // the kit cars' paint is a colormap: their add-ons take a plain coat in the car's colour
        Material KitPaintMaterial()
        {
            if (!kitPaint) kitPaint = KitMaterial("KitPaint", color, 0.3f, 0.6f);
            TintKit();
            return kitPaint;
        }

        void TintKit()
        {
            if (kitTopper) kitTopper.SetColor(BaseColorId, color);
            if (!kitPaint) return;
            kitPaint.SetColor(BaseColorId, color);
            float metal = finish == PaintFinish.Metallic ? 0.75f : finish == PaintFinish.Matte ? 0.05f : 0.3f;
            float smooth = finish == PaintFinish.Matte ? 0.2f : 0.62f;
            if (kitPaint.HasProperty(MetallicId)) kitPaint.SetFloat(MetallicId, metal);
            if (kitPaint.HasProperty(SmoothnessId)) kitPaint.SetFloat(SmoothnessId, smooth);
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

        // a section in the car's side plane (z, y) run across from x0 to x1
        static void Prism(KitMesh g, int slot, IReadOnlyList<Vector2> section, float x0, float x1)
        {
            Vector2 c = Vector2.zero;
            foreach (var p in section) c += p;
            c /= section.Count;
            var outline = new List<Vector2>();
            foreach (var p in section) outline.Add(p - c);
            g.Extrude(slot, new Vector3((x0 + x1) * 0.5f, c.y, c.x), outline, Vector3.forward, Vector3.up, Vector3.right, x1 - x0);
        }

        static void Spoiler(KitMesh g, BodyShape s, int style)
        {
            Deck(s, out float edge, out float y);
            float half = DeckHalfWidth(s, edge, y);
            float x = s.midX;
            switch (style)
            {
                case 0: // lip on the deck's edge
                    Prism(g, PartPaint, new[] { new Vector2(edge + 0.13f, y - 0.01f), new Vector2(edge + 0.005f, y - 0.01f), new Vector2(edge - 0.012f, y + 0.045f), new Vector2(edge + 0.05f, y + 0.02f) },
                        x - half * 0.94f, x + half * 0.94f);
                    break;
                case 1: // ducktail: the deck sweeps up
                    Prism(g, PartPaint, new[]
                    {
                        new Vector2(edge + 0.32f, y - 0.012f), new Vector2(edge + 0.005f, y - 0.012f), new Vector2(edge - 0.03f, y + 0.10f),
                        new Vector2(edge + 0.06f, y + 0.07f), new Vector2(edge + 0.18f, y + 0.025f),
                    }, x - half * 0.96f, x + half * 0.96f);
                    break;
                default: // wings on uprights: GT, then the tall rally one
                {
                    bool rally = style == 3;
                    float rise = rally ? 0.36f : 0.24f, chord = rally ? 0.32f : 0.27f;
                    float span = half * (rally ? 0.98f : 0.92f);
                    float cz = edge + chord * 0.5f + 0.02f, cy = y + rise;
                    float pitch = 9f * Mathf.Deg2Rad;
                    var foil = new List<Vector2>();
                    // airfoil (z forward, y up), round nose at the front, thin tail lifted at the back
                    Vector2[] raw =
                    {
                        new(0.5f, 0f), new(0.44f, 0.05f), new(0.25f, 0.085f), new(0f, 0.075f), new(-0.3f, 0.045f), new(-0.5f, 0.012f),
                        new(-0.5f, -0.004f), new(-0.2f, -0.02f), new(0.2f, -0.03f), new(0.44f, -0.025f),
                    };
                    foreach (var p in raw)
                    {
                        float pz = p.x * chord, py = p.y * chord;
                        float rz = pz * Mathf.Cos(pitch) + py * Mathf.Sin(pitch);
                        float ry = -pz * Mathf.Sin(pitch) + py * Mathf.Cos(pitch);
                        foil.Add(new Vector2(cz + rz, cy + ry));
                    }
                    Prism(g, PartPaint, foil, x - span, x + span);
                    // end plates
                    float plateH = rally ? 0.16f : 0.12f;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float px = x + side * (span + 0.006f);
                        g.Box(PartDark, new Vector3(px - 0.008f, cy - plateH * 0.55f, cz - chord * 0.62f), new Vector3(px + 0.008f, cy + plateH * 0.45f, cz + chord * 0.55f));
                        // uprights down to the deck
                        float ux = x + side * span * (rally ? 0.42f : 0.3f);
                        // stand near the edge, where the deck is (an open bed or a gap leaves no floor under the wing)
                        float uz = edge + 0.07f;
                        float foot = TopAt(s, ux, uz, 0.06f);
                        if (float.IsNaN(foot)) foot = y;
                        foot = Mathf.Clamp(foot, y - 0.12f, cy - 0.06f);
                        g.Box(PartDark, new Vector3(ux - 0.014f, foot - 0.02f, uz - 0.045f), new Vector3(ux + 0.014f, cy, uz + 0.045f));
                    }
                    break;
                }
            }
        }

        static void FrontPiece(KitMesh g, BodyShape s, int style)
        {
            float strip = s.halfWidth * 0.7f;
            // the lowest body under the front, and how far forward it reaches there
            float low = Reach(s, p => p.z > s.front - 0.4f && Mathf.Abs(p.x - s.midX) < strip, p => p.y, 0.01f, s.bottom);
            float lowFront = Reach(s, p => p.y < low + 0.15f && Mathf.Abs(p.x - s.midX) < strip, p => p.z, 0.995f, s.front);
            float half = Reach(s, p => p.z > lowFront - 0.45f && p.y < low + 0.25f, p => Mathf.Abs(p.x - s.midX), 0.97f, s.halfWidth * 0.9f);
            float x = s.midX;
            if (style == 0)
            {
                // splitter: a dark blade under the bumper, a little proud of it
                g.Box(PartDark, new Vector3(x - half * 0.92f, low - 0.02f, lowFront - 0.2f), new Vector3(x + half * 0.92f, low + 0.002f, lowFront + 0.04f));
                foreach (float side in new[] { -1f, 1f })
                    g.Box(PartDark, new Vector3(x + side * half * 0.92f - 0.01f, low - 0.02f, lowFront - 0.12f), new Vector3(x + side * half * 0.92f + 0.01f, low + 0.07f, lowFront + 0.04f));
                return;
            }
            // bull bar in front of the grille
            float hood = TopAt(s, x, s.front - 0.25f, 0.12f);
            if (float.IsNaN(hood)) hood = Mathf.Lerp(s.bottom, s.top, 0.55f);
            float mid = Reach(s, p => p.y > low + 0.12f && p.y < hood - 0.06f && Mathf.Abs(p.x - s.midX) < strip, p => p.z, 0.995f, s.front);
            float z = mid + 0.07f, r = 0.024f;
            float bottomY = low + 0.04f, topY = Mathf.Max(bottomY + 0.25f, hood - 0.04f);
            float px = Mathf.Min(half * 0.42f, 0.42f);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 foot = new(x + side * px, bottomY, z), head = new(x + side * px, topY - 0.06f, z);
                g.Tube(PartMetal, foot, head, r, r, 10);
                // the bend over into the top bar
                g.Tube(PartMetal, head, new Vector3(x + side * px * 0.6f, topY, z - 0.01f), r, r, 10);
                // the mount back to the bumper
                g.Tube(PartMetal, new Vector3(x + side * px, bottomY + 0.08f, z), new Vector3(x + side * px, bottomY + 0.08f, z - 0.12f), r * 0.8f, r * 0.8f, 8);
            }
            g.Tube(PartMetal, new Vector3(x - px * 0.6f, topY, z - 0.01f), new Vector3(x + px * 0.6f, topY, z - 0.01f), r, r, 10);
            g.Tube(PartMetal, new Vector3(x - px, bottomY + 0.12f, z), new Vector3(x + px, bottomY + 0.12f, z), r, r, 10);
            // a guard plate low down
            g.Box(PartDark, new Vector3(x - px * 0.9f, bottomY - 0.02f, z - 0.02f), new Vector3(x + px * 0.9f, bottomY + 0.05f, z + 0.015f));
        }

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

        static void Skirts(KitMesh g, BodyShape s, int style)
        {
            float from = s.rearAxle + s.tyre * 1.12f, to = s.frontAxle - s.tyre * 1.12f;
            if (to - from < 0.3f) return;
            float sill = SillHeight(s);
            float side = Reach(s, p => p.z > from && p.z < to && p.y > sill && p.y < sill + 0.25f, p => Mathf.Abs(p.x - s.midX), 0.97f, s.halfWidth);
            foreach (float sign in new[] { -1f, 1f })
            {
                float x = s.midX + sign * side;
                if (style == 0)
                {
                    // a skirt along the sill, the ends turned in, a dark blade under it
                    float inner = x - sign * 0.06f, outer = x + sign * 0.014f;
                    float lo = sill - 0.05f, hi = sill + 0.06f;
                    g.Hexa(PartPaint, new[]
                    {
                        new Vector3(inner, lo, from), new Vector3(outer, lo, from + 0.05f), new Vector3(outer, lo, to - 0.05f), new Vector3(inner, lo, to),
                        new Vector3(inner, hi, from), new Vector3(outer, hi, from + 0.03f), new Vector3(outer, hi, to - 0.03f), new Vector3(inner, hi, to),
                    });
                    g.Box(PartDark, new Vector3(Mathf.Min(inner, outer - sign * 0.002f), lo - 0.016f, from + 0.06f), new Vector3(Mathf.Max(inner, outer - sign * 0.002f), lo, to - 0.06f));
                }
                else
                {
                    // side step: a tube with a dark tread on it, on two brackets
                    float tx = x + sign * 0.05f, ty = sill - 0.04f, r = 0.026f;
                    float z0 = from + 0.08f, z1 = to - 0.08f;
                    g.Tube(PartMetal, new Vector3(tx, ty, z0), new Vector3(tx, ty, z1), r, r, 10);
                    g.Tube(PartMetal, new Vector3(tx, ty, z0), new Vector3(x - sign * 0.06f, ty + 0.02f, z0 - 0.06f), r, r, 10);
                    g.Tube(PartMetal, new Vector3(tx, ty, z1), new Vector3(x - sign * 0.06f, ty + 0.02f, z1 + 0.06f), r, r, 10);
                    float lo = Mathf.Min(tx - sign * 0.06f, tx + sign * 0.035f), hi = Mathf.Max(tx - sign * 0.06f, tx + sign * 0.035f);
                    for (int i = 0; i < 3; i++)
                    {
                        float zc = Mathf.Lerp(z0, z1, (i + 0.5f) / 3f), len = (z1 - z0) / 3f * 0.42f;
                        g.Box(PartDark, new Vector3(lo, ty + r * 0.6f, zc - len), new Vector3(hi, ty + r * 0.6f + 0.016f, zc + len));
                    }
                    foreach (float t in new[] { 0.3f, 0.7f })
                    {
                        float zc = Mathf.Lerp(z0, z1, t);
                        g.Box(PartDark, new Vector3(Mathf.Min(x - sign * 0.07f, tx), ty - 0.012f, zc - 0.03f), new Vector3(Mathf.Max(x - sign * 0.07f, tx), ty + 0.012f, zc + 0.03f));
                    }
                }
            }
        }

        // ---------------------------------------------------------------- aerial

        const float AerialLength = 0.62f;

        void Aerial(BodyShape s, CarModelLibrary.Entry entry, CarKit choice, Material[] materials)
        {
            Deck(s, out float edge, out float deckY);
            float half = DeckHalfWidth(s, edge, deckY);
            // rear left, on the deck (or the roof's back on a hatch)
            float x = s.midX - half * 0.62f, z = edge + 0.24f;
            float y = TopAt(s, x, z, 0.06f);
            if (float.IsNaN(y)) y = deckY;

            var root = new GameObject(AerialName).transform;
            root.SetParent(body, false);
            root.localPosition = body.InverseTransformPoint(transform.TransformPoint(new Vector3(x, y - 0.005f, z)));
            root.localRotation = Quaternion.Inverse(body.localRotation);
            float bodyScale = Mathf.Max(1e-4f, entry.scale);
            root.localScale = Vector3.one / bodyScale;

            var foot = new KitMesh(PartSlots);
            foot.Tube(PartDark, Vector3.zero, new Vector3(0f, 0.035f, 0f), 0.022f, 0.016f, 10);
            Attach(root, "Foot", foot, materials);

            var whip = new GameObject("Whip").transform;
            whip.SetParent(root, false);
            whip.localPosition = new Vector3(0f, 0.03f, 0f);
            var rod = new KitMesh(PartSlots);
            rod.Tube(PartDark, Vector3.zero, new Vector3(0f, AerialLength, 0f), 0.0075f, 0.0045f, 6);
            Topper(rod, choice.Topper, new Vector3(0f, AerialLength, 0f));
            Attach(whip, "Rod", rod, materials);
            whip.gameObject.AddComponent<AerialSway>();
        }

        static void Attach(Transform parent, string name, KitMesh g, Material[] materials)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            var mesh = g.ToMesh("Kit (" + name + ")");
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<OwnedMesh>().mesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
                case 4: // flag, trailing back
                    g.Box(PartTopper, new Vector3(-0.003f, tip.y - 0.13f, -0.2f), new Vector3(0.003f, tip.y, 0f));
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

        static readonly Dictionary<WheelKey, WheelPlan> WheelMeshes = new();

        void DressWheels(CarModelLibrary.Entry entry)
        {
            if (!Application.isPlaying || !body) return;
            var choice = Kit;
            int rimStyle = choice.RimStyle, tyre = choice.Tyre;
            foreach (string node in entry.wheelNodes)
            {
                var wheel = FindDeep(body, node);
                if (!wheel) continue;
                MeshFilter main = null;
                foreach (var f in wheel.GetComponentsInChildren<MeshFilter>(true))
                    if (!f.name.StartsWith("caliper") && f.sharedMesh && f.sharedMesh.isReadable) { main = f; break; }
                if (!main) continue;
                var renderer = main.GetComponent<MeshRenderer>();
                if (!renderer) continue;
                var mesh = main.sharedMesh;
                Vector3 centre = mesh.bounds.center;
                float side = Mathf.Sign(main.transform.InverseTransformDirection(transform.right).x
                                        * transform.InverseTransformPoint(main.transform.TransformPoint(centre)).x);
                if (side == 0f) side = 1f;

                var calipers = new List<MeshFilter>();
                foreach (var f in wheel.GetComponentsInChildren<MeshFilter>(true))
                    if (f.name.StartsWith("caliper") && f.sharedMesh && f.sharedMesh.isReadable) calipers.Add(f);
                var cal = MeasureCaliper(main, calipers, centre, side);

                var key = new WheelKey { mesh = mesh, rim = rimStyle, tyre = tyre, side = (int)side };
                if (!WheelMeshes.TryGetValue(key, out var plan))
                {
                    plan = PlanWheel(mesh, renderer.sharedMaterials, centre, side, rimStyle, tyre, cal);
                    WheelMeshes[key] = plan;
                }
                if (plan == null) continue;
                if (plan.mesh && plan.mesh != mesh)
                {
                    var stock = renderer.sharedMaterials;
                    var materials = new Material[plan.sources.Length];
                    for (int i = 0; i < materials.Length; i++)
                    {
                        int src = plan.sources[i];
                        materials[i] = src >= 0 ? (src < stock.Length ? stock[src] : stock[stock.Length - 1]) : WheelMaterial(-1 - src, tyre, i, plan.mesh);
                    }
                    main.sharedMesh = plan.mesh;
                    renderer.sharedMaterials = materials;
                    // the wheel's other meshes (a split tyre on some models) go when both halves are ours
                    if (rimStyle >= 0 && tyre >= 0)
                        foreach (var f in wheel.GetComponentsInChildren<MeshFilter>(true))
                            if (f != main && !f.name.StartsWith("caliper") && f.TryGetComponent(out MeshRenderer other)) other.enabled = false;
                }
                if (!Mathf.Approximately(plan.scale, 1f) || Mathf.Abs(plan.shift) > 1e-5f)
                    foreach (var c in calipers) FitCaliper(c, main, centre, side, plan);
            }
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

        static WheelPlan PlanWheel(Mesh mesh, Material[] materials, Vector3 centre, float side, int rimStyle, int tyre, KitWheels.Caliper cal)
        {
            using var _ = WheelPlanMarker.Auto();
            var vertices = new List<Vector3>();
            mesh.GetVertices(vertices);
            if (vertices.Count < 8) return null;
            int subs = mesh.subMeshCount;
            float Radial(Vector3 v) => Mathf.Sqrt((v.y - centre.y) * (v.y - centre.y) + (v.z - centre.z) * (v.z - centre.z));
            float U(Vector3 v) => (v.x - centre.x) * side;

            float R = 0f;
            foreach (var v in vertices) R = Mathf.Max(R, Radial(v));
            if (R <= 0f) return null;

            // what each triangle is: 0 tyre, 1 rim, 2 brake disc; by material, or by radius on one-material wheels
            bool byMaterial = materials != null && materials.Length >= subs && subs > 1;
            var kinds = new int[subs];
            var tris = new List<int>[subs];
            for (int s = 0; s < subs; s++)
            {
                tris[s] = new List<int>();
                mesh.GetTriangles(tris[s], s);
                string n = byMaterial && materials[s] ? NameOf(materials[s]).ToLowerInvariant() : "";
                kinds[s] = byMaterial ? (IsTyre(n) ? 0 : IsDiscName(n) ? 2 : 1) : -1;
            }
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
            if (width <= 0f) width = mesh.bounds.size.x * 0.95f;

            bool keepTyre = tyre < 0, keepRim = rimStyle < 0;
            var plan = new WheelPlan();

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
                    Debug.Log($"[CarParty] {mesh.name}: caliper fitted inside the rim (moved {plan.shift * 100f:0.0} cm, width x{scale:0.00})");
                }
            }

            if (keepTyre && keepRim && Mathf.Abs(discShift) < 1e-6f)
            {
                plan.mesh = mesh;
                return plan;
            }

            float rimR = keepTyre ? tyreInner : keepRim ? Mathf.Min(tyreInner, R * 0.9f) : KitWheels.RimRadiusFor(tyre, R);
            var made = KitWheels.Build(rimStyle, tyre, R, width, rimR, cal);
            var moved = new KitMesh(KitWheels.SlotCount);
            moved.Stamp(made, Matrix4x4.TRS(centre, Quaternion.identity, new Vector3(side, 1f, 1f)));

            // the new mesh: the stock vertices (the kept triangles use them), then ours
            var outVerts = new List<Vector3>(vertices);
            if (Mathf.Abs(discShift) > 1e-6f)
            {
                var moveIt = new HashSet<int>();
                for (int s = 0; s < subs; s++)
                    if (kinds[s] == 2) moveIt.UnionWith(tris[s]);
                foreach (int i in moveIt) outVerts[i] += new Vector3(discShift * side, 0f, 0f);
            }
            int baseIndex = outVerts.Count;
            outVerts.AddRange(moved.Vertices);
            var normals = new List<Vector3>();
            mesh.GetNormals(normals);
            if (normals.Count != vertices.Count) { normals.Clear(); for (int i = 0; i < vertices.Count; i++) normals.Add(Vector3.up); }
            normals.AddRange(moved.Normals);
            var uvs = new List<Vector2>();
            mesh.GetUVs(0, uvs);
            if (uvs.Count != vertices.Count) { uvs.Clear(); for (int i = 0; i < vertices.Count; i++) uvs.Add(Vector2.zero); }
            uvs.AddRange(moved.Uvs);

            var subsOut = new List<List<int>>();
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

            var result = new Mesh { name = mesh.name + " (kit)" };
            if (outVerts.Count > 65000) result.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            result.SetVertices(outVerts);
            result.SetNormals(normals);
            result.SetUVs(0, uvs);
            result.subMeshCount = subsOut.Count;
            for (int s = 0; s < subsOut.Count; s++) result.SetTriangles(subsOut[s], s, false);
            result.RecalculateBounds();
            result.RecalculateTangents();
            plan.mesh = result;
            plan.sources = sources.ToArray();
            return plan;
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

        Material WheelMaterial(int slot, int tyre, int index, Mesh mesh)
        {
            if (!tyreShader) tyreShader = Shader.Find(TyreShaderName);
            if (!wheelShader) wheelShader = Shader.Find(WheelShaderName);
            Material m = slot switch
            {
                KitWheels.TyreSlot => NewMaterial(tyreShader, "Tyre (kit)", new Color(0.075f, 0.075f, 0.08f), 0f, 0.22f),
                KitWheels.RimSlot => NewMaterial(wheelShader, "Rim (kit)", new Color(0.74f, 0.75f, 0.77f), 0.2f, 0.45f),
                KitWheels.DarkSlot => NewMaterial(wheelShader, "RimDark (kit)", new Color(0.045f, 0.045f, 0.05f), 0.1f, 0.3f),
                KitWheels.DiscSlot => NewMaterial(wheelShader, "BrakeDisc (kit)", new Color(0.38f, 0.38f, 0.39f), 0.3f, 0.4f),
                KitWheels.StripeSlot => NewMaterial(null, "TyreWall (kit)", tyre == 4 ? new Color(0.78f, 0.06f, 0.05f) : new Color(0.93f, 0.93f, 0.9f), 0f, 0.25f),
                _ => NewMaterial(null, "Chrome (kit)", new Color(0.8f, 0.81f, 0.83f), 0.8f, 0.55f),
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
                }
            }
            // goes with the body (ClearTrim)
            wheelCopies.Add(m);
            return m;
        }
    }
}

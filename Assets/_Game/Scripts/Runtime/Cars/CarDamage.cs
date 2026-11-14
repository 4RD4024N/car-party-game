using System;
using System.Collections.Generic;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Impact;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Light, visual crash damage: a hit dents the body around where it landed - the bumper, a door, a wing, the roof -
    /// pushing the panels in towards the middle of the car with a little crumple, so each corner of the car shows its
    /// own knocks. The lamps sit in the same space and dent with the panels under them; the wheels never do.
    /// Every machine dents its copy from the same replayed hit (CarFx.PlayHit: point and impact), and the crumple is
    /// worked out from the vertex positions alone, so all players see the same car. Purely visual: no effect on the
    /// handling. A battered car smokes from under the bonnet (grey, then black), and a lamp in a dent flickers and
    /// goes out (<see cref="DentAt"/>, read by CarLights). Repaired when a new round starts (or when the body is swapped).
    /// <para>A hit is sized by its energy (docs/IMPACT_PLAN.md section 6): the dent by the equivalent speed, round with
    /// its crumple; a cone or hay leaves none. Every hit also scratches lightly (drawn out along the car when it slides): a mask per vertex (UV3: x scratches,
    /// y soot) that the paint shader (CarParty/Car Paint Damage) turns into fine scratches, a smear of what was hit,
    /// primer and bare metal; a touch scratches without denting.</para>
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class CarDamage : MonoBehaviour
    {
        [Tooltip("Impact (closing speed, m/s) below which a hit leaves no mark.")]
        [SerializeField] float minImpact = 4f;
        [Tooltip("Impact at which a dent is as deep and wide as it gets.")]
        [SerializeField] float fullImpact = 24f;
        [Tooltip("Dent depth (m) of the lightest and the hardest hit.")]
        [SerializeField] Vector2 depth = new(0.05f, 0.3f);
        [Tooltip("Dent radius (m) of the lightest and the hardest hit.")]
        [SerializeField] Vector2 radius = new(0.55f, 1.3f);
        [Tooltip("The furthest any point of the body is pushed in, however often it is hit (m).")]
        [SerializeField] float maxDent = 0.42f;
        [Tooltip("Share of a dent that is uneven crumple rather than a smooth push.")]
        [SerializeField, Range(0f, 1f)] float crumple = 0.35f;
        [Tooltip("Damage (Amount) from which the engine smokes; it turns black near 1.")]
        [SerializeField, Range(0f, 1f)] float smokeFrom = 0.35f;

        /// <summary>One deformable mesh of the body: its own copy, the stock shape and how far each vertex has moved.</summary>
        class Part
        {
            public Transform space;
            public float[] bodyWeight;
            public Mesh mesh;
            public Vector3[] stock, moved, offsets;
            public List<Vector2> mask; // per vertex: x scratches, y soot (UV3)
            public float scale; // world metres per local unit
        }

        /// <summary>The size of a hit on the body (see <see cref="ShapeOf"/>).</summary>
        public struct DentShape
        {
            /// <summary>Dent depth and radius (m); depth 0: no dent.</summary>
            public float depth, radius;
            /// <summary>How far the dent is drawn out along the car (1: round - dents keep their natural crumple).</summary>
            public float stretch;
            /// <summary>How far the scratch is drawn out along the car (a scrape marks a long band).</summary>
            public float scratchStretch;
            /// <summary>Scratch strength (0..1, 1 takes the paint to bare metal at the middle) and its radius (m).</summary>
            public float scratch, scratchRadius;
        }

        /// <summary>The numbers a dent is made from (the component's own, for <see cref="ShapeOf"/>).</summary>
        public struct DentSettings
        {
            public float minImpact, fullImpact;
            public Vector2 depth, radius;
            public static DentSettings Default => new() { minImpact = 4f, fullImpact = 24f, depth = new(0.05f, 0.3f), radius = new(0.55f, 1.3f) };
        }

        DentSettings Settings => new() { minImpact = minImpact, fullImpact = fullImpact, depth = depth, radius = radius };

        static readonly int ScratchColorId = Shader.PropertyToID("_ScratchColor");
        float scratchColorStrength;

        /// <summary>Raised when the car is repaired (a new round, back in the room, a repair kit).</summary>
        public event Action Repaired;

        /// <summary>Raised on every machine for every hit this body takes (after its dent): the lamps check it.</summary>
        public event ImpactHandler HitTaken;

        /// <summary>One glass slot of the body: where it is (the car's space), its own material, and whether it cracked.</summary>
        class Glass
        {
            public Renderer renderer;
            public int slot;
            public Material stock, cracked;
            public Vector3 localCentre, localExtents;
            public bool isCracked;
        }

        readonly List<Glass> glass = new();
        /// <summary>Dent (m, summed round a pane) from which it cracks.</summary>
        const float CrackFrom = 0.14f;
        /// <summary>How near a pane (m, from its box) a wreck-hard hit cracks it and throws glass.</summary>
        const float WreckGlassReach = 2f;
        static readonly string[] GlassWords = { "glass", "window", "windshield", "windscreen" };

        /// <summary>The panes this body has (0: a model without separate glass, see docs/IMPACT_TASKS.md CH-04).</summary>
        public int GlassCount => glass.Count;
        /// <summary>How many panes are cracked now.</summary>
        public int CrackedCount
        {
            get
            {
                int n = 0;
                foreach (var g in glass) if (g.isCracked) n++;
                return n;
            }
        }

        readonly List<Part> parts = new();
        // Every dent (in the car's space) and its depth, for DentAt.
        readonly List<(Vector3 point, float depth, float radius)> dents = new();
        const int MaxDents = 64; // dents remembered for DentAt (the body keeps denting past it)
        Transform body;
        Vector3 localCentre; // the body's middle, in the car's space
        Vector3 localExtents;
        ParticleSystem smoke;
        CarController car;
        GameState lastState = (GameState)(-1);

        /// <summary>How battered the car is: 0 untouched .. 1 every hit at full depth (for the UI or effects).</summary>
        public float Amount { get; private set; }

        /// <summary>Takes the freshly built body (CarVisuals): drops the old copies and prepares the new parts.</summary>
        public void Bind(Transform bodyRoot, IEnumerable<string> wheelNodes)
        {
            Release();
            body = bodyRoot;
            if (!body) return;
            var wheels = new List<Transform>();
            foreach (string node in wheelNodes)
            {
                var wheel = FindDeep(body, node);
                if (wheel) wheels.Add(wheel);
            }

            var bounds = new Bounds();
            bool any = false;
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh || !filter.sharedMesh.isReadable) continue;
                if (wheels.Exists(w => filter.transform == w || filter.transform.IsChildOf(w))) continue;
                var renderer = filter.GetComponent<Renderer>();
                if (renderer)
                {
                    if (!any) bounds = renderer.bounds;
                    else bounds.Encapsulate(renderer.bounds);
                    any = true;
                }
                var mesh = Instantiate(filter.sharedMesh);
                mesh.name = filter.sharedMesh.name + " (dented)";
                mesh.MarkDynamic();
                filter.sharedMesh = mesh;
                var stock = mesh.vertices;
                parts.Add(NewPart(filter.transform, mesh, stock, null));
            }
            // Imported vehicles use a single skinned mesh for body and wheels. Copy the mesh per car,
            // and attenuate deformation by wheel-bone weight so rotating wheels keep their shape.
            foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var source = skin.sharedMesh;
                if (!source || !source.isReadable) continue;
                if (!any) bounds = skin.bounds; else bounds.Encapsulate(skin.bounds);
                any = true;
                var mesh = Instantiate(source);
                mesh.name = source.name + " (dented)";
                mesh.MarkDynamic();
                skin.sharedMesh = mesh;
                var stock = mesh.vertices;
                var weights = mesh.boneWeights;
                var wheelBone = new bool[skin.bones.Length];
                for (int i = 0; i < wheelBone.Length; i++)
                    wheelBone[i] = skin.bones[i] && wheels.Exists(w => skin.bones[i] == w || skin.bones[i].IsChildOf(w));
                float WheelWeight(int index) => index >= 0 && index < wheelBone.Length && wheelBone[index] ? 1f : 0f;
                var bodyWeight = new float[stock.Length];
                for (int i = 0; i < stock.Length; i++)
                {
                    if (i >= weights.Length) { bodyWeight[i] = 1f; continue; }
                    var w = weights[i];
                    bodyWeight[i] = 1f - Mathf.Clamp01(w.weight0 * WheelWeight(w.boneIndex0) + w.weight1 * WheelWeight(w.boneIndex1)
                        + w.weight2 * WheelWeight(w.boneIndex2) + w.weight3 * WheelWeight(w.boneIndex3));
                }
                parts.Add(NewPart(skin.transform, mesh, stock, bodyWeight));
            }
            localCentre = transform.InverseTransformPoint(any ? bounds.center : body.position);
            localExtents = any ? bounds.extents : Vector3.one;
            Amount = 0f;
            dents.Clear();
            scratchColorStrength = 0f;
            // A new body starts with whole paint too (the old one's marks would land on the new shape).
            marks.Clear();
            marksDirty = true;
            FindGlass();
        }

        // The body's glass: every material slot named as glass, with where that part of the mesh sits.
        void FindGlass()
        {
            foreach (var g in glass) if (g.cracked) Destroy(g.cracked);
            glass.Clear();
            if (!body) return;
            foreach (var renderer in body.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                Mesh mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh
                    : renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                for (int i = 0; i < materials.Length; i++)
                {
                    var m = materials[i];
                    if (!m || !IsGlass(m.name)) continue;
                    // Where this pane is: its submesh's bounds if the mesh says, else the whole renderer.
                    Bounds b = renderer.bounds;
                    if (mesh && i < mesh.subMeshCount)
                    {
                        var local = mesh.GetSubMesh(i).bounds;
                        var t = renderer.transform;
                        b = new Bounds(t.TransformPoint(local.center), Vector3.Scale(local.size, t.lossyScale));
                    }
                    glass.Add(new Glass
                    {
                        renderer = renderer, slot = i, stock = m,
                        localCentre = transform.InverseTransformPoint(b.center), localExtents = b.extents,
                    });
                }
            }
        }

        static bool IsGlass(string name)
        {
            string lower = name.ToLowerInvariant();
            foreach (var word in GlassWords)
                if (lower.Contains(word)) return true;
            return false;
        }

        /// <summary>
        /// After a dent: a pane with enough dent round it cracks (for good, until repaired); a wreck-hard hit right on a
        /// pane (the roof, landing upside down) also throws glass and its sound from it.
        /// </summary>
        void CheckGlass(in ImpactEvent e, Vector3 localHit)
        {
            foreach (var g in glass)
            {
                if (!g.renderer) continue;
                Vector3 worldCentre = transform.TransformPoint(g.localCentre);
                float near = Mathf.Max(g.localExtents.x, Mathf.Max(g.localExtents.y, g.localExtents.z)) + 0.3f;
                // How far the hit is from the pane itself (its box), not from its middle: one glass material often
                // holds every window of the car.
                Vector3 offset = localHit - g.localCentre;
                Vector3 outside = new(Mathf.Max(0f, Mathf.Abs(offset.x) - g.localExtents.x), Mathf.Max(0f, Mathf.Abs(offset.y) - g.localExtents.y),
                    Mathf.Max(0f, Mathf.Abs(offset.z) - g.localExtents.z));
                float hitDistance = outside.magnitude;
                if (e.Tier == ImpactTier.Wreck && hitDistance < WreckGlassReach)
                {
                    // A wreck right on a pane cracks it whatever the dents (a flat wall dents the bumper, not the glass).
                    if (!g.isCracked) Crack(g, localHit);
                    Vector3 outward = (worldCentre - transform.TransformPoint(localCentre)).normalized;
                    var shards = new ImpactEvent
                    {
                        point = worldCentre, normal = outward, speed = 14f, equivalent = 8f, surface = ImpactSurface.Glass,
                        other = ImpactOther.World,
                    };
                    FxBursts.Impact(shards, Color.white, Vector3.zero);
                    Audio.OneShotPool.Play(Audio.SoundBank.ImpactClip(Audio.ImpactSound.Glass, UnityEngine.Random.Range(0, Audio.SoundBank.ImpactVariants)),
                        worldCentre, 0.8f, UnityEngine.Random.Range(0.9f, 1.1f), true, 0, 70f);
                }
                if (g.isCracked) continue;
                // The dents round the pane, by how near they reach it.
                float total = 0f;
                foreach (var (point, depthAt, r) in dents)
                {
                    float d = Mathf.Max(0f, (point - g.localCentre).magnitude - near * 0.6f);
                    if (d < r) total += depthAt * (1f - d / r);
                }
                if (total >= CrackFrom) Crack(g, localHit);
            }
        }

        // Cracks a pane, the cracks spreading from the point of it nearest the hit (<paramref name="localHit"/>, car space).
        void Crack(Glass g, Vector3 localHit)
        {
            if (!g.cracked) g.cracked = CrackedGlass(g);
            if (g.cracked && g.cracked.HasProperty(CrackCenterId) && g.renderer)
            {
                Vector3 nearest = g.localCentre + Vector3.Max(-g.localExtents, Vector3.Min(g.localExtents, localHit - g.localCentre));
                Vector3 objectSpace = g.renderer.transform.InverseTransformPoint(transform.TransformPoint(nearest));
                float scale = Mathf.Max(1e-4f, g.renderer.transform.lossyScale.x);
                g.cracked.SetVector(CrackCenterId, new Vector4(objectSpace.x, objectSpace.y, objectSpace.z, 0.9f / scale));
            }
            if (!g.cracked)
            {
                g.isCracked = true; // nothing to draw it with on this model: it counts as cracked all the same
                return;
            }
            var materials = g.renderer.sharedMaterials;
            if (g.slot < materials.Length)
            {
                materials[g.slot] = g.cracked;
                g.renderer.sharedMaterials = materials;
            }
            g.isCracked = true;
        }

        void Uncrack()
        {
            foreach (var g in glass)
            {
                if (!g.isCracked || !g.renderer) continue;
                var materials = g.renderer.sharedMaterials;
                if (g.slot < materials.Length)
                {
                    materials[g.slot] = g.stock;
                    g.renderer.sharedMaterials = materials;
                }
                g.isCracked = false;
            }
        }

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap"), BaseColorId = Shader.PropertyToID("_BaseColor"),
            SmoothnessId = Shader.PropertyToID("_Smoothness"), CrackId = Shader.PropertyToID("_Crack"),
            CrackCenterId = Shader.PropertyToID("_CrackCenter");
        static Shader damageShader;

        /// <summary>
        /// The cracked look of a pane: opaque glass on the damage shader with its cracks drawn in object space (no UVs
        /// needed - most car glass has none); clear glass with UVs gets the crack texture over it; clear glass without
        /// UVs is left as it is (null).
        /// </summary>
        Material CrackedGlass(Glass g)
        {
            Color tint = g.stock.HasProperty(BaseColorId) ? g.stock.GetColor(BaseColorId) : Color.white;
            bool opaque = !g.stock.HasProperty("_Surface") || g.stock.GetFloat("_Surface") < 0.5f;
            if (opaque)
            {
                if (!damageShader) damageShader = Shader.Find("CarParty/Car Paint Damage");
                if (!damageShader) return null;
                var m = new Material(damageShader) { name = g.stock.name + " (cracked)" };
                m.SetColor(BaseColorId, new Color(tint.r, tint.g, tint.b, 1f));
                if (g.stock.HasProperty(BaseMapId) && g.stock.GetTexture(BaseMapId)) m.SetTexture(BaseMapId, g.stock.GetTexture(BaseMapId));
                if (g.stock.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, g.stock.GetFloat(SmoothnessId));
                m.SetFloat(CrackId, 1f);
                return m;
            }
            Mesh mesh = g.renderer is SkinnedMeshRenderer skin ? skin.sharedMesh
                : g.renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (!mesh || !mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)) return null;
            var clear = new Material(g.stock) { name = g.stock.name + " (cracked)" };
            // The crack lines show solid on clear glass: opaque where the texture says, as clear as before elsewhere.
            if (clear.HasProperty(BaseMapId)) clear.SetTexture(BaseMapId, CrackTexture(tint.a));
            if (clear.HasProperty(BaseColorId)) clear.SetColor(BaseColorId, new Color(tint.r, tint.g, tint.b, 1f));
            return clear;
        }
        static readonly Dictionary<int, Texture2D> CrackTextures = new();

        /// <summary>
        /// A spider-web crack (made once per pane clearness): a few impact stars of jagged lines with rings round them,
        /// light grey and nearly opaque, on a background as clear as the pane was (<paramref name="paneAlpha"/>).
        /// </summary>
        static Texture2D CrackTexture(float paneAlpha)
        {
            int key = Mathf.RoundToInt(paneAlpha * 100f);
            if (CrackTextures.TryGetValue(key, out var cached) && cached) return cached;
            const int Size = 256;
            var pixels = new Color32[Size * Size];
            byte clear = (byte)Mathf.Clamp(Mathf.RoundToInt(paneAlpha * 255f), 0, 255);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, clear);
            var random = new System.Random(4242);
            var line = new Color32(225, 230, 235, 235);
            void Plot(int x, int y)
            {
                x = ((x % Size) + Size) % Size;
                y = ((y % Size) + Size) % Size;
                pixels[y * Size + x] = line;
            }
            void Line(float x0, float y0, float x1, float y1)
            {
                int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)));
                for (int s = 0; s <= steps; s++)
                {
                    float t = steps == 0 ? 0f : s / (float)steps;
                    Plot(Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)));
                }
            }
            for (int star = 0; star < 3; star++)
            {
                float cx = (float)random.NextDouble() * Size, cy = (float)random.NextDouble() * Size;
                int rays = 7 + random.Next(5);
                var ends = new Vector2[rays];
                for (int r = 0; r < rays; r++)
                {
                    float angle = (r + (float)random.NextDouble() * 0.6f) / rays * Mathf.PI * 2f;
                    float length = 40f + (float)random.NextDouble() * 90f;
                    float x = cx, y = cy;
                    // A jagged ray: short segments, each turned a little.
                    for (float walked = 0f; walked < length; walked += 8f)
                    {
                        angle += ((float)random.NextDouble() - 0.5f) * 0.5f;
                        float nx = x + Mathf.Cos(angle) * 8f, ny = y + Mathf.Sin(angle) * 8f;
                        Line(x, y, nx, ny);
                        x = nx;
                        y = ny;
                    }
                    ends[r] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                }
                // Rings across the rays.
                for (int ring = 1; ring <= 3; ring++)
                {
                    float radius = ring * (12f + (float)random.NextDouble() * 10f);
                    for (int r = 0; r < rays; r++)
                    {
                        float a0 = (r + 0.1f) / rays * Mathf.PI * 2f, a1 = (r + 0.9f) / rays * Mathf.PI * 2f;
                        Line(cx + Mathf.Cos(a0) * radius, cy + Mathf.Sin(a0) * radius, cx + Mathf.Cos(a1) * radius * 0.95f, cy + Mathf.Sin(a1) * radius * 0.95f);
                    }
                }
            }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = "GlassCracks", wrapMode = TextureWrapMode.Repeat };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            CrackTextures[key] = texture;
            return texture;
        }

        static Part NewPart(Transform space, Mesh mesh, Vector3[] stock, float[] bodyWeight)
        {
            var mask = new List<Vector2>(stock.Length);
            for (int i = 0; i < stock.Length; i++) mask.Add(Vector2.zero);
            mesh.SetUVs(3, mask); // a clean mask: whatever the model had in UV3 is not damage
            return new Part
            {
                space = space, mesh = mesh, stock = stock, moved = (Vector3[])stock.Clone(), offsets = new Vector3[stock.Length],
                mask = mask, bodyWeight = bodyWeight, scale = Mathf.Max(1e-5f, space.lossyScale.x),
            };
        }

        /// <summary>How deep the body is pushed in around <paramref name="worldPoint"/> (m): 0 untouched.</summary>
        public float DentAt(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            float total = 0f;
            foreach (var (point, depth, r) in dents)
            {
                float d2 = (local - point).sqrMagnitude;
                if (d2 >= r * r) continue;
                float falloff = 1f - d2 / (r * r);
                total += depth * falloff * falloff;
            }
            return Mathf.Min(total, maxDent);
        }

        /// <summary>A hit at <paramref name="point"/> (world) at <paramref name="impact"/> m/s closing speed.</summary>
        public void Hit(Vector3 point, float impact) => Hit(ImpactEvent.Legacy(point, impact));

        /// <summary>
        /// A hit (see <see cref="ImpactEvent"/>): a dent sized by its energy and what it hit, drawn out along the car
        /// when it slides, and a scratch round it (a touch: the scratch alone).
        /// </summary>
        public void Hit(in ImpactEvent e)
        {
            Vector3 point = e.point;
            if (!float.IsFinite(e.equivalent) || !float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(point.z)) return;
            if (parts.Count == 0) return;
            // A hit far outside the car is not a hit on it (and keeps a flood of bogus ones from piling up dents).
            if ((transform.InverseTransformPoint(point) - localCentre).sqrMagnitude > 100f) return;
            try { Dent(e); }
            finally { HitTaken?.Invoke(e); }
        }

        void Dent(in ImpactEvent e)
        {
            Vector3 point = e.point;
            var shape = ShapeOf(e, Settings);
            // Past the dent list's end the body still dents (only DentAt stops counting new ones).
            bool dentIt = shape.depth > 0f;
            if (!dentIt && shape.scratch <= 0f) return;

            // In towards the middle of the car, mostly level: a side hit pushes the door in, not down. A hit from
            // above (landing on the roof) pushes down.
            Vector3 centre = transform.TransformPoint(localCentre);
            Vector3 inward = centre - point;
            float above = Vector3.Dot(point - centre, transform.up);
            if (above < 0.35f) inward = Vector3.ProjectOnPlane(inward, transform.up) + transform.up * (Vector3.Dot(inward, transform.up) * 0.3f);
            if (inward.sqrMagnitude < 1e-6f) return;
            inward.Normalize();
            // Along the car (a scrape runs along its length), flat on the face that was hit.
            Vector3 along = Vector3.ProjectOnPlane(transform.forward, inward);
            if (along.sqrMagnitude < 0.01f) along = Vector3.ProjectOnPlane(transform.right, inward);
            along.Normalize();

            bool dented = false;
            foreach (var part in parts)
            {
                if (!part.space) continue;
                var space = part.space;
                Vector3 local = space.InverseTransformPoint(point);
                Vector3 push = space.InverseTransformDirection(inward) * ((dentIt ? shape.depth : 0f) / part.scale);
                Vector3 localAlong = space.InverseTransformDirection(along).normalized;
                bool changed = Deform(part.stock, part.offsets, part.moved, part.bodyWeight, local, push, localAlong,
                    shape.radius / part.scale, shape.stretch, maxDent / part.scale, crumple, part.scale, dentIt);
                if (changed)
                {
                    part.mesh.vertices = part.moved;
                    part.mesh.RecalculateNormals();
                    part.mesh.RecalculateBounds();
                    dented = true;
                }
            }
            if (shape.scratch > 0f)
            {
                // The paint is marked where it was hit, per pixel (PaintMarks), not per vertex: a scrape as a line along the car.
                var toBody = BodySpace.inverse;
                marks.Add(toBody.MultiplyPoint3x4(point), toBody.MultiplyVector(inward).normalized,
                    toBody.MultiplyVector(along) * (shape.scratchRadius * (shape.scratchStretch - 1f)), shape.scratchRadius, shape.scratch);
                marksDirty = true;
                TakeScratchColour(e, shape.scratch);
            }
            if (!dented) return;
            Amount = Mathf.Min(1f, Amount + shape.depth / maxDent * 0.25f);
            Vector3 localHit = transform.InverseTransformPoint(point);
            if (dents.Count < MaxDents) dents.Add((localHit, shape.depth, shape.radius));
            if (glass.Count > 0) CheckGlass(e, localHit);
        }

        /// <summary>
        /// The dent and scratch of <paramref name="e"/>: depth and radius from its equivalent speed (no dent below
        /// <see cref="DentSettings.minImpact"/>), times the material's dent factor (ImpactSurfaceTable; under 0.2 - a
        /// cone, hay - no dent at all); the more it slides, the longer along the car and the shallower. Every
        /// hit scratches, harder hits more, a smash to bare metal at its middle. From the event alone: alike everywhere.
        /// </summary>
        public static DentShape ShapeOf(in ImpactEvent e, DentSettings s)
        {
            var shape = new DentShape { stretch = 1f, scratchStretch = 1f };
            float v = float.IsFinite(e.equivalent) ? Mathf.Max(0f, e.equivalent) : 0f;
            float speed = float.IsFinite(e.speed) ? Mathf.Max(0f, e.speed) : 0f;
            float slide = float.IsFinite(e.slide) ? Mathf.Max(0f, e.slide) : 0f;
            float sliding = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.9f, slide / (slide + speed + 1e-3f)));
            shape.scratchStretch = 1f + 2.5f * sliding;
            // The dent as it always was: by the equivalent speed, round, with its crumple. Plastic and soft things
            // (dent factor under 0.2: a cone, hay) never bend the body (docs/IMPACT_PLAN.md 6.1).
            if (v >= s.minImpact && ImpactSurfaceTable.Current[e.surface].dentScale >= 0.2f)
            {
                float t = Mathf.InverseLerp(s.minImpact, s.fullImpact, v);
                shape.depth = Mathf.Lerp(s.depth.x, s.depth.y, t);
                shape.radius = Mathf.Lerp(s.radius.x, s.radius.y, t);
            }
            // The scratch: light - a touch marks the paint, only a hard hit (or many) takes it off. Soft things and
            // glass barely mark it.
            if (v >= 1f || slide >= 2f)
            {
                float soft = e.surface is ImpactSurface.Soft or ImpactSurface.Glass ? 0.3f : 1f;
                shape.scratch = Mathf.Clamp01(0.08f + 0.018f * v + 0.2f * sliding) * soft;
                // Local: a hand's width for a touch, under half a metre for the hardest crash.
                shape.scratchRadius = 0.14f + 0.011f * v;
            }
            return shape;
        }

        /// <summary>
        /// Pushes the vertices round <paramref name="local"/> by <paramref name="push"/> (a dent: falling off within
        /// <paramref name="radius"/>, drawn out <paramref name="stretch"/> times along <paramref name="along"/>, with a
        /// fixed crumple from each vertex's own position). Same arrays and same numbers: same result, on any machine.
        /// False when no vertex moved.
        /// </summary>
        public static bool Deform(Vector3[] stock, Vector3[] offsets, Vector3[] moved, float[] bodyWeight, Vector3 local, Vector3 push,
            Vector3 along, float radius, float stretch, float limit, float crumple, float scale, bool dent = true)
        {
            if (!dent || push.sqrMagnitude <= 0f || radius <= 0f) return false;
            float r2 = radius * radius;
            float squash = 1f / Mathf.Max(1f, stretch);
            bool changed = false;
            for (int i = 0; i < stock.Length; i++)
            {
                Vector3 v = stock[i];
                float d2 = Ellipse(v - local, along, squash);
                if (d2 >= r2) continue;
                float falloff = 1f - d2 / r2;
                falloff *= falloff;
                if (bodyWeight != null) falloff *= bodyWeight[i];
                if (falloff <= 0f) continue;
                // Crumple: a fixed ripple over the panel, from the vertex's own position, so copies of a vertex on
                // neighbouring faces (and every machine) move alike and no seams open.
                float ripple = 1f + crumple * (Hash(v * (8f * scale)) * 2f - 1f);
                Vector3 offset = offsets[i] + push * (falloff * ripple);
                offsets[i] = Saturate(offset, limit * VertexLimit(v, crumple, scale));
                moved[i] = v + offsets[i];
                changed = true;
            }
            return changed;
        }

        /// <summary>
        /// Adds <paramref name="scratch"/> (x) and <paramref name="soot"/> (y) to the mask round <paramref name="local"/>,
        /// with the dent's falloff and stretch. False when nothing changed.
        /// </summary>
        public static bool Scratch(Vector3[] stock, List<Vector2> mask, float[] bodyWeight, Vector3 local, Vector3 along, float radius,
            float stretch, float scratch, float soot)
        {
            if (mask == null || radius <= 0f || (scratch <= 0f && soot <= 0f)) return false;
            float r2 = radius * radius;
            float squash = 1f / Mathf.Max(1f, stretch);
            bool changed = false;
            for (int i = 0; i < stock.Length; i++)
            {
                float d2 = Ellipse(stock[i] - local, along, squash);
                if (d2 >= r2) continue;
                float falloff = 1f - d2 / r2;
                if (bodyWeight != null) falloff *= bodyWeight[i];
                if (falloff <= 0f) continue;
                var m = mask[i];
                m.x = Mathf.Min(1f, m.x + scratch * falloff);
                m.y = Mathf.Min(1f, m.y + soot * falloff);
                mask[i] = m;
                changed = true;
            }
            return changed;
        }

        /// <summary>
        /// How far (times the limit) this vertex can be pushed in at most: different for every vertex (from its own
        /// position), so a panel battered to its limit stays crumpled instead of all its vertices stopping at one
        /// depth - which would leave a straight, merely shifted bumper that looks undamaged.
        /// </summary>
        static float VertexLimit(Vector3 v, float crumple, float scale) =>
            1f - crumple * 0.8f + crumple * 1.6f * Hash(v * (13f * scale) + new Vector3(3.1f, 1.7f, 5.3f));

        /// <summary>
        /// The offset, its length eased towards <paramref name="limit"/> rather than cut at it: free to 60 %, then each
        /// push counts for less and less, never past the limit.
        /// </summary>
        static Vector3 Saturate(Vector3 offset, float limit)
        {
            float length = offset.magnitude;
            float knee = limit * 0.6f;
            if (length <= knee || length < 1e-6f) return offset;
            float room = limit - knee;
            float eased = knee + room * (1f - Mathf.Exp(-(length - knee) / room));
            return offset * (eased / length);
        }

        // Squared distance with the part along the stretch axis shrunk: a stretched circle (an ellipse) round the hit.
        static float Ellipse(Vector3 d, Vector3 along, float squash)
        {
            if (squash >= 0.999f) return d.sqrMagnitude;
            float a = Vector3.Dot(d, along);
            Vector3 across = d - along * a;
            a *= squash;
            return across.sqrMagnitude + a * a;
        }

        /// <summary>
        /// Soot round <paramref name="worldPoint"/> (a smashed lamp's black, a smoking bonnet), <paramref name="amount"/>
        /// at the middle, gone at <paramref name="radius"/> m.
        /// </summary>
        public void Soot(Vector3 worldPoint, float radius, float amount)
        {
            if (!float.IsFinite(worldPoint.x + worldPoint.y + worldPoint.z) || !(radius > 0f) || !(amount > 0f)) return;
            foreach (var part in parts)
            {
                if (!part.space) continue;
                Vector3 local = part.space.InverseTransformPoint(worldPoint);
                if (Scratch(part.stock, part.mask, part.bodyWeight, local, Vector3.forward, radius / part.scale, 1f, 0f, amount))
                    part.mesh.SetUVs(3, part.mask);
            }
        }

        // The smear a scratch leaves: what was hit (a cone's orange, a tyre's black), when it scratched hard enough.
        // Another car leaves none of its paint.
        void TakeScratchColour(in ImpactEvent e, float strength)
        {
            if (e.surface == ImpactSurface.MetalCar) return;
            Color colour = ImpactSurfaceTable.Current[e.surface].scratchColor;
            if (colour.a <= 0f || strength < scratchColorStrength * 0.6f) return;
            var visuals = GetComponent<CarVisuals>();
            var paint = visuals ? visuals.PaintMaterial : null;
            if (!paint || !paint.HasProperty(ScratchColorId)) return;
            colour.a = 1f;
            paint.SetColor(ScratchColorId, colour);
            scratchColorStrength = strength;
        }

        /// <summary>Back to the stock body: no dents, no scratches, no soot.</summary>
        public void Repair()
        {
            foreach (var part in parts)
            {
                if (!part.mesh) continue;
                Array.Clear(part.offsets, 0, part.offsets.Length);
                Array.Copy(part.stock, part.moved, part.stock.Length);
                part.mesh.vertices = part.stock;
                part.mesh.RecalculateNormals();
                part.mesh.RecalculateBounds();
            }
            Amount = 0f;
            dents.Clear();
            ClearPaint();
            Uncrack();
            Repaired?.Invoke();
        }

        /// <summary>The paint made good (scratches and soot gone); the dents stay (a repair kit's polish).</summary>
        public void RepairPaint()
        {
            ClearPaint();
            Repaired?.Invoke();
        }

        // ---- The paint's marks, handed to its material ----
        readonly PaintMarks marks = new();
        Material markedPaint;
        bool marksDirty;
        CarVisuals paintVisuals;
        static readonly int HitSpotId = Shader.PropertyToID("_HitSpot"), HitAxisId = Shader.PropertyToID("_HitAxis"),
            HitInId = Shader.PropertyToID("_HitIn"), HitCountId = Shader.PropertyToID("_HitCount"),
            BodyWorldToLocalId = Shader.PropertyToID("_BodyWorldToLocal");

        /// <summary>The paint's marks (for checks).</summary>
        public PaintMarks Marks => marks;

        // The body's own space without its scale (metres): the marks live in it and move, lean and dent with the body.
        Matrix4x4 BodySpace => body ? Matrix4x4.TRS(body.position, body.rotation, Vector3.one) : transform.localToWorldMatrix;

        void LateUpdate()
        {
            if (!paintVisuals && !TryGetComponent(out paintVisuals)) return;
            var paint = paintVisuals.PaintMaterial;
            if (!paint) return;
            if (paint != markedPaint)
            {
                markedPaint = paint;
                marksDirty = true;
            }
            paint.SetMatrix(BodyWorldToLocalId, BodySpace.inverse);
            if (!marksDirty) return;
            marksDirty = false;
            paint.SetVectorArray(HitSpotId, marks.Spots);
            paint.SetVectorArray(HitAxisId, marks.Axes);
            paint.SetVectorArray(HitInId, marks.Inward);
            paint.SetFloat(HitCountId, marks.Count);
        }

        void ClearPaint()
        {
            marks.Clear();
            marksDirty = true;
            foreach (var part in parts)
            {
                if (!part.mesh || part.mask == null) continue;
                for (int i = 0; i < part.mask.Count; i++) part.mask[i] = Vector2.zero;
                part.mesh.SetUVs(3, part.mask);
            }
            scratchColorStrength = 0f;
        }

        void Update()
        {
            WatchRepairKit();
            UpdateSmoke();
            // A fresh round (or back to the lobby) starts with a whole car: seen alike on every machine.
            var gm = GameManager.Instance;
            if (!gm || !gm.IsSpawned) return;
            var state = gm.State;
            if (state == lastState) return;
            if (state is GameState.Countdown or GameState.Lobby) Repair();
            lastState = state;
        }

        /// <summary>
        /// A battered engine smokes from the front of the bonnet: more and darker the worse it is. In the derby (the car
        /// has zone wear, <see cref="CarController.Wear"/>) the game's own damage says it - the front zone's wear makes
        /// the bonnet smoke (black near the end, now and then a lick of flame), the rear's a smoke at the back - so a car
        /// whose engine is done smokes even with few dents, and a dented but sound one does not. Elsewhere, the dents.
        /// </summary>
        void UpdateSmoke()
        {
            if (!car) car = GetComponent<CarController>();
            bool alive = car && car.IsInWorld;
            var wear = car ? car.Wear : Vector4.zero;
            bool derby = wear != Vector4.zero;
            float front = derby ? Mathf.InverseLerp(0.35f, 1f, wear.x) : Mathf.InverseLerp(smokeFrom, 1f, Amount);
            bool frontOn = alive && (derby ? wear.x >= 0.35f : Amount >= smokeFrom);
            DriveSmoke(ref smoke, frontOn, front, localCentre + new Vector3(0f, localExtents.y * 0.6f, localExtents.z * 0.65f));
            float rear = derby ? Mathf.InverseLerp(0.5f, 1f, wear.y) : 0f;
            bool rearOn = alive && derby && wear.y >= 0.5f;
            DriveSmoke(ref rearSmoke, rearOn, rear * 0.7f, localCentre + new Vector3(0f, -localExtents.y * 0.3f, -localExtents.z * 0.95f));
            // The engine finished: now and then a lick of flame from under the bonnet.
            if (alive && derby && wear.x >= 0.85f && Time.time >= nextFlame)
            {
                nextFlame = Time.time + UnityEngine.Random.Range(0.35f, 1.2f);
                FxBursts.Flame(transform.TransformPoint(localCentre + new Vector3(0f, localExtents.y * 0.7f, localExtents.z * 0.6f)), 0.5f);
            }
        }

        ParticleSystem rearSmoke;
        float nextFlame;

        void DriveSmoke(ref ParticleSystem system, bool on, float level, Vector3 localPosition)
        {
            if (!on)
            {
                if (system)
                {
                    var off = system.emission;
                    off.enabled = false;
                }
                return;
            }
            if (!system) system = CreateSmoke();
            if (!system) return;
            system.transform.localPosition = localPosition;
            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = Mathf.Lerp(4f, 26f, level);
            var main = system.main;
            float grey = Mathf.Lerp(0.55f, 0.08f, level);
            main.startColor = new Color(grey, grey, grey, Mathf.Lerp(0.35f, 0.7f, level));
        }

        // The derby's repair kit mends every zone at once: seen on every machine as the wear falling on three zones or
        // more together. The paint is made good with it, with a short shine.
        Vector4 lastWear;
        void WatchRepairKit()
        {
            if (!car) car = GetComponent<CarController>();
            if (!car) return;
            var wear = car.Wear;
            int mended = 0;
            for (int i = 0; i < 4; i++)
                if (lastWear[i] - wear[i] > 0.05f) mended++;
            lastWear = wear;
            // Only mid-round: the wear cleared at a round's end is not a kit.
            var gm = GameManager.Instance;
            if (mended < 3 || !gm || gm.State != GameState.Playing) return;
            RepairPaint();
            var at = transform.TransformPoint(localCentre);
            FxBursts.Burst(at, Mathf.Max(2f, localExtents.magnitude), new Color(0.45f, 1f, 0.6f), 40);
        }

        ParticleSystem CreateSmoke()
        {
            var fx = GetComponent<CarFx>();
            var material = fx ? fx.SmokeMaterial : null;
            if (!material) return null;
            var go = new GameObject("EngineSmoke");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.gravityModifier = -0.15f;
            main.maxParticles = 120;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            if (FxLibrary.Dress(ps, FxKind.Smoke, 0.2f))
            {
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var spin = ps.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            }
            else go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            ps.Play();
            return ps;
        }

        void OnDestroy() => Release();

        void Release()
        {
            foreach (var part in parts)
                if (part.mesh) Destroy(part.mesh);
            parts.Clear();
            Uncrack();
            foreach (var g in glass) if (g.cracked) Destroy(g.cracked);
            glass.Clear();
        }

        static float Hash(Vector3 p)
        {
            float h = Mathf.Sin(Vector3.Dot(p, new Vector3(12.9898f, 78.233f, 37.719f))) * 43758.5453f;
            return h - Mathf.Floor(h);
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
    }
}

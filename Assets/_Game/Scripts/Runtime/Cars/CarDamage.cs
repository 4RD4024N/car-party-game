using System.Collections.Generic;
using CarParty.Core;
using CarParty.Fx;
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
            public float scale; // world metres per local unit
        }

        readonly List<Part> parts = new();
        // Every dent (in the car's space) and its depth, for DentAt.
        readonly List<(Vector3 point, float depth, float radius)> dents = new();
        const int MaxDents = 64;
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
                parts.Add(new Part
                {
                    space = filter.transform, mesh = mesh, stock = stock,
                    moved = (Vector3[])stock.Clone(), offsets = new Vector3[stock.Length],
                    scale = Mathf.Max(1e-5f, filter.transform.lossyScale.x),
                });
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
                parts.Add(new Part { space = skin.transform, mesh = mesh, stock = stock, moved = (Vector3[])stock.Clone(),
                    offsets = new Vector3[stock.Length], bodyWeight = bodyWeight,
                    scale = Mathf.Max(1e-5f, skin.transform.lossyScale.x) });
            }
            localCentre = transform.InverseTransformPoint(any ? bounds.center : body.position);
            localExtents = any ? bounds.extents : Vector3.one;
            Amount = 0f;
            dents.Clear();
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
        public void Hit(Vector3 point, float impact) => Hit(Impact.ImpactEvent.Legacy(point, impact));

        /// <summary>A hit (see <see cref="Impact.ImpactEvent"/>): dents by its equivalent speed, at its point.</summary>
        public void Hit(in Impact.ImpactEvent e)
        {
            Vector3 point = e.point;
            float impact = e.equivalent;
            if (!float.IsFinite(impact) || !float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(point.z)) return;
            if (impact < minImpact || parts.Count == 0) return;
            // A hit far outside the car is not a hit on it (and keeps a flood of bogus ones from piling up dents).
            if ((transform.InverseTransformPoint(point) - localCentre).sqrMagnitude > 100f) return;
            if (dents.Count >= MaxDents) return;
            float t = Mathf.InverseLerp(minImpact, fullImpact, impact);
            float dentDepth = Mathf.Lerp(depth.x, depth.y, t);
            float dentRadius = Mathf.Lerp(radius.x, radius.y, t);

            // In towards the middle of the car, mostly level: a side hit pushes the door in, not down. A hit from
            // above (landing on the roof) pushes down.
            Vector3 centre = transform.TransformPoint(localCentre);
            Vector3 inward = centre - point;
            float above = Vector3.Dot(point - centre, transform.up);
            if (above < 0.35f) inward = Vector3.ProjectOnPlane(inward, transform.up) + transform.up * (Vector3.Dot(inward, transform.up) * 0.3f);
            if (inward.sqrMagnitude < 1e-6f) return;
            inward.Normalize();

            bool dented = false;
            foreach (var part in parts)
            {
                if (!part.space) continue;
                var space = part.space;
                Vector3 local = space.InverseTransformPoint(point);
                Vector3 push = space.InverseTransformDirection(inward) * (dentDepth / part.scale);
                float r = dentRadius / part.scale;
                float r2 = r * r;
                float limit = maxDent / part.scale;
                bool changed = false;
                for (int i = 0; i < part.stock.Length; i++)
                {
                    Vector3 v = part.stock[i];
                    float d2 = (v - local).sqrMagnitude;
                    if (d2 >= r2) continue;
                    float falloff = 1f - d2 / r2;
                    falloff *= falloff;
                    if (part.bodyWeight != null) falloff *= part.bodyWeight[i];
                    if (falloff <= 0f) continue;
                    // Crumple: a fixed ripple over the panel, from the vertex's own position, so copies of a vertex on
                    // neighbouring faces (and every machine) move alike and no seams open.
                    float ripple = 1f + crumple * (Hash(v * (8f * part.scale)) * 2f - 1f);
                    Vector3 offset = part.offsets[i] + push * (falloff * ripple);
                    part.offsets[i] = Vector3.ClampMagnitude(offset, limit);
                    part.moved[i] = v + part.offsets[i];
                    changed = true;
                }
                if (!changed) continue;
                part.mesh.vertices = part.moved;
                part.mesh.RecalculateNormals();
                part.mesh.RecalculateBounds();
                dented = true;
            }
            if (!dented) return;
            Amount = Mathf.Min(1f, Amount + dentDepth / maxDent * 0.25f);
            dents.Add((transform.InverseTransformPoint(point), dentDepth, dentRadius));
        }

        /// <summary>Back to the stock body.</summary>
        public void Repair()
        {
            foreach (var part in parts)
            {
                if (!part.mesh) continue;
                System.Array.Clear(part.offsets, 0, part.offsets.Length);
                System.Array.Copy(part.stock, part.moved, part.stock.Length);
                part.mesh.vertices = part.stock;
                part.mesh.RecalculateNormals();
                part.mesh.RecalculateBounds();
            }
            Amount = 0f;
            dents.Clear();
        }

        void Update()
        {
            UpdateSmoke();
            // A fresh round (or back to the lobby) starts with a whole car: seen alike on every machine.
            var gm = GameManager.Instance;
            if (!gm || !gm.IsSpawned) return;
            var state = gm.State;
            if (state == lastState) return;
            if (state is GameState.Countdown or GameState.Lobby) Repair();
            lastState = state;
        }

        /// <summary>A battered engine smokes from the front of the bonnet: more and darker the worse the car is.</summary>
        void UpdateSmoke()
        {
            if (!car) car = GetComponent<CarController>();
            float level = Mathf.InverseLerp(smokeFrom, 1f, Amount);
            bool smoking = Amount >= smokeFrom && car && car.IsInWorld;
            if (!smoking)
            {
                if (smoke)
                {
                    var off = smoke.emission;
                    off.enabled = false;
                }
                return;
            }
            if (!smoke) smoke = CreateSmoke();
            if (!smoke) return;
            smoke.transform.localPosition = localCentre + new Vector3(0f, localExtents.y * 0.6f, localExtents.z * 0.65f);
            var emission = smoke.emission;
            emission.enabled = true;
            emission.rateOverTime = Mathf.Lerp(4f, 26f, level);
            var main = smoke.main;
            float grey = Mathf.Lerp(0.55f, 0.08f, level);
            main.startColor = new Color(grey, grey, grey, Mathf.Lerp(0.35f, 0.7f, level));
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

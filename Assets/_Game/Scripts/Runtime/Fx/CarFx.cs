using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// Visual feedback for a car: boost flame, skid marks and tyre smoke while sliding, sparks and a thud on
    /// hits, and an explosion. Reads only visible state, so proxies look the same as simulated cars.
    /// Particle systems are built in code; the builder only assigns the materials.
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class CarFx : MonoBehaviour
    {
        [SerializeField] Material glowMaterial;
        [SerializeField] Material smokeMaterial;
        [SerializeField] Material skidMaterial;
        [Tooltip("Offline player car: shake the camera on hits. Networked cars decide this per machine.")]
        [SerializeField] bool shakeCameraOnHit;

        const float SkidMarkLifetime = 6f;
        const float SlideThreshold = 4f;

        CarController car;
        CarDamage damage;
        ParticleSystem flame, smoke, sparks;

        /// <summary>The additive glow (boost flame, sparks): also lights the police light bar.</summary>
        public Material GlowMaterial => glowMaterial;
        /// <summary>The soft smoke puff (tyre smoke; also a battered engine's, see CarDamage).</summary>
        public Material SmokeMaterial => smokeMaterial;
        readonly Dictionary<CarController.Wheel, TrailRenderer> skidMarks = new();
        float smokeAccumulator;

        /// <summary>
        /// When true (offline cars) this component reacts to the car's own Bumped event. Networked cars turn it
        /// off and let NetworkPlayer replay hits on every machine.
        /// </summary>
        public bool HandlesOwnBumps { get; set; } = true;

        void Awake()
        {
            car = GetComponent<CarController>();
            glowMaterial = Brighter(glowMaterial, 2.4f);
            flame = CreateSystem("BoostFlame", glowMaterial, transform, new Vector3(0f, 0.6f, -1.85f));
            ConfigureFlame(flame);
            smoke = CreateSystem("TyreSmoke", smokeMaterial, null, Vector3.zero);
            ConfigureSmoke(smoke);
            sparks = CreateSystem("Sparks", glowMaterial, null, Vector3.zero);
            ConfigureSparks(sparks);
            car.Bumped += OnBumped;
        }

        void OnDestroy()
        {
            if (smoke) Destroy(smoke.gameObject);
            if (sparks) Destroy(sparks.gameObject, 1f);
            if (glowMaterial) Destroy(glowMaterial, 1f); // this car's own copy (Brighter), with the sparks still using it
            foreach (var trail in skidMarks.Values)
                if (trail) Destroy(trail.gameObject, SkidMarkLifetime);
        }

        void OnBumped(CarController other, float impact)
        {
            if (!HandlesOwnBumps) return;
            PlayHit(car.LastHitPoint, impact);
            if (shakeCameraOnHit) CameraShake.Add(Mathf.Clamp01(impact / 25f));
        }

        // ================= Public effects =================

        /// <summary>A hit's sparks and sound, and its dent in the body: played on every machine with the same values.</summary>
        public void PlayHit(Vector3 point, float impact)
        {
            if (damage || TryGetComponent(out damage)) damage.Hit(point, impact);
            float strength = Mathf.Clamp01(impact / 20f);
            var emit = new ParticleSystem.EmitParams { position = point, applyShapeToPosition = true };
            sparks.Emit(emit, Mathf.RoundToInt(Mathf.Lerp(8f, 40f, strength)));
            SoundBank.PlayImpact(point, impact);
        }

        public void PlayExplosion()
        {
            var position = transform.position + Vector3.up;
            var fire = new ParticleSystem.EmitParams
            {
                position = position, applyShapeToPosition = true, startSize = 2.2f, startLifetime = 0.7f,
                startColor = new Color(1f, 0.6f, 0.15f),
            };
            for (int i = 0; i < 40; i++)
            {
                fire.velocity = Random.insideUnitSphere * 12f + Vector3.up * 4f;
                sparks.Emit(fire, 1);
            }
            var cloud = new ParticleSystem.EmitParams
            {
                position = position, startSize = 3.5f, startLifetime = 2f, startColor = new Color(0.25f, 0.25f, 0.25f, 0.8f),
            };
            for (int i = 0; i < 25; i++)
            {
                cloud.velocity = Random.insideUnitSphere * 4f + Vector3.up * 2f;
                smoke.Emit(cloud, 1);
            }
            // The bomb's own blast, heard across the arena: full out to 15 m, still a boom on the far side.
            SoundBank.PlayBig(SoundBank.BombBlast, position, 1f, 15f, 220f);
        }

        // ================= Continuous effects =================

        void Update()
        {
            var emission = flame.emission;
            emission.enabled = car.IsBoosting && car.IsInWorld;

            float slide = Mathf.Abs(Vector3.Dot(transform.right, car.Velocity));
            bool braking = car.Handbrake && Mathf.Abs(car.ForwardSpeed) > 6f;
            bool sliding = car.IsInWorld && (slide > SlideThreshold || braking);

            int smokingWheels = 0;
            foreach (var wheel in car.Wheels)
            {
                if (wheel.steers) continue;
                bool marking = sliding && wheel.grounded;
                UpdateSkidMark(wheel, marking);
                if (marking)
                {
                    smokingWheels++;
                    EmitSmoke(WheelContact(wheel), slide);
                }
            }
            if (smokingWheels == 0) smokeAccumulator = 0f;
        }

        void EmitSmoke(Vector3 position, float slide)
        {
            smokeAccumulator += Time.deltaTime * Mathf.Lerp(10f, 35f, Mathf.Clamp01(slide / 15f));
            int count = Mathf.FloorToInt(smokeAccumulator);
            if (count <= 0) return;
            smokeAccumulator -= count;
            var emit = new ParticleSystem.EmitParams { position = position + Vector3.up * 0.6f, applyShapeToPosition = true };
            smoke.Emit(emit, count);
        }

        Vector3 WheelContact(CarController.Wheel wheel) =>
            wheel.anchor.position - transform.up * (wheel.suspensionLength + car.WheelRadius) + Vector3.up * 0.03f;

        void UpdateSkidMark(CarController.Wheel wheel, bool marking)
        {
            skidMarks.TryGetValue(wheel, out var trail);
            if (!marking)
            {
                if (trail)
                {
                    // Detach the finished mark: it fades out on its own and a new one starts next slide,
                    // so separate slides are never joined by a straight line.
                    trail.emitting = false;
                    Destroy(trail.gameObject, SkidMarkLifetime);
                    skidMarks.Remove(wheel);
                }
                return;
            }

            if (!trail)
            {
                trail = CreateSkidMark();
                trail.transform.position = WheelContact(wheel);
                trail.Clear();
                skidMarks[wheel] = trail;
            }
            trail.transform.SetPositionAndRotation(WheelContact(wheel), Quaternion.LookRotation(Vector3.up, transform.forward));
        }

        TrailRenderer CreateSkidMark()
        {
            var go = new GameObject("SkidMark");
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = skidMaterial;
            trail.alignment = LineAlignment.TransformZ;
            trail.time = SkidMarkLifetime;
            trail.minVertexDistance = 0.25f;
            trail.widthMultiplier = 0.28f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.08f, 0.08f, 0.08f), 0f), new GradientColorKey(new Color(0.08f, 0.08f, 0.08f), 1f) },
                new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0.4f, 0.7f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            return trail;
        }

        // The flames, sparks and lamps glow past full brightness (HDR), so the bloom catches them: a copy of the shared
        // material made brighter (the asset itself is left as it is).
        static readonly int GlowBaseColorId = Shader.PropertyToID("_BaseColor"), GlowColorId = Shader.PropertyToID("_Color");

        static Material Brighter(Material source, float brightness)
        {
            if (!source) return source;
            var copy = new Material(source) { name = source.name + " (glow)" };
            foreach (int id in new[] { GlowBaseColorId, GlowColorId })
            {
                if (!copy.HasProperty(id)) continue;
                var c = copy.GetColor(id);
                copy.SetColor(id, new Color(c.r * brightness, c.g * brightness, c.b * brightness, c.a));
            }
            return copy;
        }

        // ================= Particle setup =================

        static ParticleSystem CreateSystem(string name, Material material, Transform parent, Vector3 localPosition)
        {
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            return system;
        }

        static void ConfigureFlame(ParticleSystem system)
        {
            system.transform.localRotation = Quaternion.LookRotation(Vector3.back);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.35f, 0.1f));
            main.maxParticles = 200;
            var emission = system.emission;
            emission.rateOverTime = 160f;
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.15f;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));
            system.Play();
        }

        static void ConfigureSmoke(ParticleSystem system)
        {
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startColor = new Color(0.85f, 0.85f, 0.85f, 0.45f);
            main.gravityModifier = -0.05f;
            main.maxParticles = 400;
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            var color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            system.Play();
        }

        static void ConfigureSparks(ParticleSystem system)
        {
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 14f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.6f), new Color(1f, 0.55f, 0.15f));
            main.gravityModifier = 1.5f;
            main.maxParticles = 300;
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.3f;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            system.Play();
        }
    }
}

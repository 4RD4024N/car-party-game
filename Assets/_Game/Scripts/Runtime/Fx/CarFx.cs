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
        ParticleSystem flame, flameCore, smoke, sparks;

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
            // The library's flipbooks (Blender-rendered fire and smoke) when there is one; else the plain soft sprite.
            var nozzle = new Vector3(0f, 0.6f, -1.85f);
            flame = CreateSystem("BoostFlame", glowMaterial, transform, nozzle);
            ConfigureFlame(flame);
            if (FxLibrary.Dress(flame, FxKind.Fire, 0.25f))
            {
                RichFlame(flame);
                flameCore = CreateSystem("BoostCore", glowMaterial, transform, nozzle);
                if (FxLibrary.Dress(flameCore, FxKind.Flare)) ConfigureFlameCore(flameCore);
            }
            smoke = CreateSystem("TyreSmoke", smokeMaterial, null, Vector3.zero);
            ConfigureSmoke(smoke);
            if (FxLibrary.Dress(smoke, FxKind.Smoke, 0.2f)) RichSmoke(smoke);
            sparks = CreateSystem("Sparks", glowMaterial, null, Vector3.zero);
            ConfigureSparks(sparks);
            car.Bumped += OnBumped;
        }

        void OnDestroy()
        {
            if (smoke) Destroy(smoke.gameObject);
            if (sparks) Destroy(sparks.gameObject, 1f);
            if (glowMaterial) Destroy(glowMaterial, 1f); // this car's own copy (Brighter), with the sparks still using it
            if (tyreSmokeMaterial) Destroy(tyreSmokeMaterial);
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
            if (FxBursts.Impact(point, strength))
            {
                SoundBank.PlayImpact(point, impact);
                return;
            }
            var emit = new ParticleSystem.EmitParams { position = point, applyShapeToPosition = true };
            sparks.Emit(emit, Mathf.RoundToInt(Mathf.Lerp(8f, 40f, strength)));
            SoundBank.PlayImpact(point, impact);
        }

        public void PlayExplosion()
        {
            var position = transform.position + Vector3.up;
            if (FxBursts.Explosion(position, 5.5f))
            {
                SoundBank.PlayBig(SoundBank.BombBlast, position, 1f, 15f, 220f);
                return;
            }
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
            if (flameCore)
            {
                var core = flameCore.emission;
                core.enabled = emission.enabled;
            }

            float slide = Mathf.Abs(Vector3.Dot(transform.right, car.Velocity));
            bool braking = car.Handbrake && Mathf.Abs(car.ForwardSpeed) > 6f;
            bool sliding = car.IsInWorld && (slide > SlideThreshold || braking);

            // What the tyres are on (looked at now and then): earth and grass throw dust and bits, a road smokes.
            if (smokeIsRich && car.IsInWorld && Time.time >= groundCheckAt)
            {
                groundCheckAt = Time.time + 0.2f;
                ground = GroundSurface.At(transform.position);
            }
            bool soft = smokeIsRich && ground != Ground.Road;
            float speed = car.Velocity.magnitude;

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
                    if (soft) Kick(WheelContact(wheel), 9f + slide);
                }
                else if (soft && wheel.grounded && speed > 7f && car.IsInWorld)
                {
                    // Just driving over soft ground: a thin dust trail and the odd clod.
                    EmitDust(WheelContact(wheel), speed);
                    Kick(WheelContact(wheel), speed * 0.25f);
                }
            }
            if (smokingWheels == 0) smokeAccumulator = 0f;
            UpdateLanding();
        }

        Ground ground;
        float groundCheckAt, kickAccumulator, dustAccumulator, airTime, fallSpeed;

        void Kick(Vector3 position, float rate)
        {
            kickAccumulator += Time.deltaTime * rate;
            int count = Mathf.FloorToInt(kickAccumulator);
            if (count <= 0) return;
            kickAccumulator -= count;
            FxBursts.Clods(position + Vector3.up * 0.1f, -transform.forward * 3f + car.Velocity * 0.3f, count, ground);
        }

        void EmitDust(Vector3 position, float speed)
        {
            dustAccumulator += Time.deltaTime * Mathf.Lerp(2f, 7f, Mathf.InverseLerp(7f, 30f, speed));
            int count = Mathf.FloorToInt(dustAccumulator);
            if (count <= 0) return;
            dustAccumulator -= count;
            var tint = GroundSurface.DustColor(ground);
            tint.a *= 0.6f;
            var emit = new ParticleSystem.EmitParams
            {
                position = position + Vector3.up * 0.4f,
                applyShapeToPosition = true,
                velocity = car.Velocity * 0.15f + Random.insideUnitSphere * 0.6f + Vector3.up * 0.4f,
                startColor = tint,
                startLifetime = Random.Range(1.4f, 2.4f), // a passing trail of dust, not a drift's cloud
            };
            smoke.Emit(emit, count);
        }

        // A hard landing after a jump: dust blown out round the car (sparks too, if it came down very hard).
        void UpdateLanding()
        {
            if (!smokeIsRich || !car.IsInWorld)
            {
                airTime = 0f;
                return;
            }
            if (car.GroundedWheelCount == 0)
            {
                airTime += Time.deltaTime;
                fallSpeed = Mathf.Max(fallSpeed, -car.Velocity.y);
                return;
            }
            if (airTime > 0.35f && fallSpeed > 4f)
            {
                float hard = Mathf.InverseLerp(4f, 16f, fallSpeed);
                var landed = GroundSurface.At(transform.position);
                var tint = GroundSurface.DustColor(landed);
                tint.a = Mathf.Lerp(0.35f, 0.7f, hard);
                FxBursts.Dust(transform.position + Vector3.up * 0.2f, Mathf.Lerp(3f, 6f, hard), tint);
                if (landed != Ground.Road) FxBursts.Clods(transform.position, Vector3.zero, Mathf.RoundToInt(Mathf.Lerp(4f, 14f, hard)), landed);
                else if (hard > 0.5f) FxBursts.Impact(transform.position + Vector3.up * 0.15f, hard * 0.6f);
            }
            airTime = 0f;
            fallSpeed = 0f;
        }

        void EmitSmoke(Vector3 position, float slide)
        {
            smokeAccumulator += Time.deltaTime * Mathf.Lerp(10f, 35f, Mathf.Clamp01(slide / 15f));
            int count = Mathf.FloorToInt(smokeAccumulator);
            if (count <= 0) return;
            smokeAccumulator -= count;
            var emit = new ParticleSystem.EmitParams { position = position + Vector3.up * 0.6f, applyShapeToPosition = true };
            if (!smokeIsRich)
            {
                smoke.Emit(emit, count);
                return;
            }
            // Low by the tyre, flung out flat - backwards off the spinning tread and out to the side the car slides
            // from - keeping only a little of the car's own speed.
            count = Mathf.Max(1, count / 2);
            Vector3 side = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            float sliding = Vector3.Dot(car.Velocity, side);
            for (int i = 0; i < count; i++)
            {
                Vector2 spread = Random.insideUnitCircle * 3.2f;
                emit.position = position + Vector3.up * 0.3f;
                emit.velocity = car.Velocity * 0.12f - transform.forward * Random.Range(0.5f, 2f) - side * (sliding * 0.15f)
                                + new Vector3(spread.x, 0f, spread.y) + Vector3.up * Random.Range(0.05f, 0.35f);
                if (ground != Ground.Road) emit.startColor = GroundSurface.DustColor(ground);
                smoke.Emit(emit, 1);
            }
        }

        bool smokeIsRich;
        Material tyreSmokeMaterial;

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
            var library = FxLibrary.Instance;
            if (library && library.Tread)
            {
                // The tyre's tread, repeating every ~0.6 m along the mark.
                trail.sharedMaterial = library.Tread;
                trail.textureMode = LineTextureMode.Tile;
                trail.textureScale = new Vector2(1.6f, 1f);
            }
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

        static void RichFlame(ParticleSystem system)
        {
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.78f, 0.4f), new Color(1f, 0.5f, 0.18f));
            var emission = system.emission;
            emission.rateOverTime = 110f;
            var size = system.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.6f)));
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.45f, 0.15f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
        }

        // A white-blue glow sitting in the nozzle under the flame.
        static void ConfigureFlameCore(ParticleSystem system)
        {
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 0.07f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.65f, 0.8f, 1f, 0.9f);
            main.maxParticles = 20;
            var emission = system.emission;
            emission.enabled = false;
            emission.rateOverTime = 45f;
            system.Play();
        }

        // Tyre smoke that hangs about like the real thing: thick low clouds rolling out sideways along the ground,
        // barely rising, growing wider than tall and thinning slowly over several seconds.
        void RichSmoke(ParticleSystem system)
        {
            smokeIsRich = true;
            // The flipbook's own shading is a cloud lit from above; burnt rubber smoke reads whiter: a brighter copy.
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            tyreSmokeMaterial = Brighter(renderer.sharedMaterial, 1.35f);
            renderer.sharedMaterial = tyreSmokeMaterial;
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(1.3f, 1.9f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(1f, 1.4f);
            main.startSizeZ = 1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.9f, 0.9f, 0.92f, 0.42f), new Color(0.8f, 0.8f, 0.82f, 0.5f));
            main.gravityModifier = -0.006f;
            main.maxParticles = 1200;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = true;
            // Swelling fast as it leaves the tyre, then spreading on slowly: much wider than it gets tall.
            size.x = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 3f), new Keyframe(0.3f, 1.5f), new Keyframe(1f, 3.4f)));
            size.y = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 2.5f), new Keyframe(0.3f, 1.2f), new Keyframe(1f, 2f)));
            size.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            // Thrown out hard by the tyre, then slowed by the air and left hanging where it was laid.
            var limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 1000f;
            limit.drag = 1.05f;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = true;
            // Drifting and curling a little, sideways more than up.
            var noise = system.noise;
            noise.enabled = true;
            noise.separateAxes = true;
            noise.strengthX = 0.45f;
            noise.strengthY = 0.08f;
            noise.strengthZ = 0.45f;
            noise.frequency = 0.12f;
            noise.scrollSpeed = 0.1f;
            noise.octaveCount = 2;
            var colour = system.colorOverLifetime;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(0.75f, 0.35f),
                    new GradientAlphaKey(0.4f, 0.75f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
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

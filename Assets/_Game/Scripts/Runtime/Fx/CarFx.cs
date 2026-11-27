using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Impact;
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
        ParticleSystem smoke, sparks;
        class ExhaustFx
        {
            public ParticleSystem flame, core, idle, diesel;
        }
        readonly List<ExhaustFx> exhausts = new();
        Transform exhaustBody;
        bool electricExhaust;

        /// <summary>The additive glow (boost flame, sparks): also lights the police light bar.</summary>
        public Material GlowMaterial => glowMaterial;
        /// <summary>The soft smoke puff (tyre smoke; also a battered engine's, see CarDamage).</summary>
        public Material SmokeMaterial => smokeMaterial;
        /// <summary>The skid marks' material (also the scuffs a scrape leaves on a wall, Impact.CarScrape).</summary>
        public Material SkidMaterial => skidMaterial;
        readonly Dictionary<CarController.Wheel, TrailRenderer> skidMarks = new();
        float smokeAccumulator;

        /// <summary>
        /// When true (offline cars) this component reacts to the car's own hits (Impacted). Networked cars turn it
        /// off and let NetworkPlayer replay hits on every machine.
        /// </summary>
        public bool HandlesOwnBumps { get; set; } = true;
        CarVisuals visuals;

        void Awake()
        {
            car = GetComponent<CarController>();
            glowMaterial = Brighter(glowMaterial, 2.4f);
            smoke = CreateSystem("TyreSmoke", smokeMaterial, null, Vector3.zero);
            ConfigureSmoke(smoke);
            if (FxLibrary.Dress(smoke, FxKind.Smoke, 0.2f)) RichSmoke(smoke);
            sparks = CreateSystem("Sparks", glowMaterial, null, Vector3.zero);
            ConfigureSparks(sparks);
            car.Impacted += OnImpacted;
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

        void OnImpacted(in ImpactEvent e)
        {
            if (!HandlesOwnBumps) return;
            PlayHit(e);
            if (shakeCameraOnHit) ImpactFeel.Play(e, ImpactFeel.Viewer.Driver);
        }

        // ================= Public effects =================

        /// <summary>
        /// Below this (m/s, the hit's equivalent speed) a hit is a touch: its sound only - no sparks, no camera shake
        /// (and no dent: <see cref="CarDamage"/> starts at the same speed).
        /// </summary>
        public const float TouchImpact = 4f;

        /// <summary>A hit known only by its point and speed (weapons, modes): as a car's metal, the speed in full.</summary>
        public void PlayHit(Vector3 point, float impact) => PlayHit(ImpactEvent.Legacy(point, impact));

        /// <summary>
        /// A hit's sound, effects and dent: played on every machine with the same values. Its sound and particles say
        /// what was hit (<see cref="ImpactAudio"/>, <see cref="FxBursts.Impact(in ImpactEvent, Color, Vector3)"/>); its
        /// size is the equivalent speed, so a light prop hit fast is only a light knock.
        /// </summary>
        public void PlayHit(in ImpactEvent e)
        {
            if (damage || TryGetComponent(out damage)) damage.Hit(e);
            ImpactAudio.Play(e);
            // A weapon or a mode's light knock: its sound alone, as before.
            bool legacy = e.other == ImpactOther.Weapon && e.surface == ImpactSurface.MetalCar;
            if (legacy && e.equivalent < TouchImpact) return;
            if (!visuals) visuals = GetComponent<CarVisuals>();
            var paint = visuals ? visuals.Color : Color.grey;
            // The slide's way: this car's motion along the face it hit.
            Vector3 along = e.normal.sqrMagnitude > 0.01f && e.slide > 0.5f
                ? Vector3.ProjectOnPlane(car.Velocity, e.normal).normalized * e.slide
                : Vector3.zero;
            if (FxBursts.Impact(e, paint, along)) return;
            // No effects library: the car's own sparks, off metal only.
            if (e.equivalent < TouchImpact || (e.surface != ImpactSurface.MetalCar && e.surface != ImpactSurface.MetalBarrier)) return;
            float strength = Mathf.Clamp01(e.equivalent / 20f);
            var emit = new ParticleSystem.EmitParams { position = e.point, applyShapeToPosition = true };
            sparks.Emit(emit, Mathf.RoundToInt(Mathf.Lerp(8f, 40f, strength)));
        }

        public void PlayExplosion()
        {
            var position = transform.position + Vector3.up;
            if (!visuals) visuals = GetComponent<CarVisuals>();
            if (FxBursts.Explosion(position, 5.5f, visuals ? visuals.Color : (Color?)null))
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
            UpdateExhausts();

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
                bool physical = car.HasTireFeedback && !car.UsesDriftHandling;
                bool marking = car.IsInWorld && wheel.grounded && (physical
                    ? wheel.slide > .12f && wheel.slipSpeed > .5f : !wheel.steers && sliding);
                UpdateSkidMark(wheel, marking);
                if (marking)
                {
                    smokingWheels++;
                    float rub = physical ? wheel.slipSpeed : slide;
                    float intensity = physical ? Mathf.InverseLerp(.12f, 1f, wheel.slide) : 1f;
                    EmitSmoke(WheelContact(wheel), rub, intensity);
                    if (soft) Kick(WheelContact(wheel), (9f + rub) * intensity);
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

        void EmitSmoke(Vector3 position, float slide, float intensity = 1f)
        {
            smokeAccumulator += Time.deltaTime * Mathf.Lerp(10f, 35f, Mathf.Clamp01(slide / 15f)) * intensity;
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
            count = Mathf.Max(1, count / 3);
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
            trail.minVertexDistance = 0.35f; // a point every 35 cm: still a smooth arc, a third fewer vertices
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

        // Resolve named exhaust markers when a model has them; otherwise use the rear lower
        // corner of its fitted body. Rebuild when the garage swaps the model.
        void UpdateExhausts()
        {
            var body = transform.Find("Body");
            if (body != exhaustBody)
            {
                foreach (var fx in exhausts) { if (fx.flame) Destroy(fx.flame.gameObject); if (fx.core) Destroy(fx.core.gameObject); if (fx.idle) Destroy(fx.idle.gameObject); if (fx.diesel) Destroy(fx.diesel.gameObject); }
                exhausts.Clear();
                exhaustBody = body;
                if (body) BuildExhausts(body);
            }
            bool boosting = car.IsInWorld && car.IsBoosting;
            bool idling = car.IsInWorld && !electricExhaust && !boosting && !car.IsBurningOut && Mathf.Abs(car.Throttle) < .05f && car.Velocity.sqrMagnitude < 0.36f;
            float throttle = Mathf.Abs(car.Throttle);
            foreach (var fx in exhausts)
            {
                var flameEmission = fx.flame.emission;
                flameEmission.enabled = boosting;
                if (fx.core) { var coreEmission = fx.core.emission; coreEmission.enabled = boosting; }
                var idleEmission = fx.idle.emission;
                idleEmission.enabled = idling;
                if (fx.diesel)
                {
                    var dieselEmission = fx.diesel.emission;
                    dieselEmission.enabled = car.IsInWorld && throttle > .05f && !CarController.IsServiceBraking(car.Throttle, car.ForwardSpeed);
                    dieselEmission.rateOverTime = Mathf.Lerp(0f, 22f, throttle);
                }
            }
        }

        // Normalized locations in each fitted model's bounds (left/right, bottom/top, rear/front).
        // Defined separately so two-pipe cars and vertical truck stacks emit from both outlets.
        static readonly Dictionary<string, Vector3[]> ExhaustLocations = new()
        {
            ["sedan"] = new[] { new Vector3(.28f,.17f,0f) },
            ["sedan-sports"] = new[] { new Vector3(.72f,.17f,0f) },
            ["hatchback-sports"] = new[] { new Vector3(.30f,.16f,0f) },
            ["race"] = new[] { new Vector3(.50f,.47f,0f) }, // the tail pipe over the gearbox, under the rear wing
            ["race-future"] = new[] { new Vector3(.32f,.35f,0f), new Vector3(.68f,.35f,0f) }, // the two thruster nozzles in the diffuser
            ["suv"] = new[] { new Vector3(.28f,.15f,0f) },
            ["truck"] = new[] { new Vector3(.25f,.16f,0f) },
            ["van"] = new[] { new Vector3(.28f,.14f,0f) },
            ["fiat-126p-mavi"] = new[] { new Vector3(.29f,.20f,0f) },
            ["dodge-charger-1969"] = new[] { new Vector3(.26f,.18f,0f), new Vector3(.74f,.18f,0f) },
            ["mercedes-w124"] = new[] { new Vector3(.25f,.17f,0f) },
            ["lada-niva"] = new[] { new Vector3(.28f,.16f,0f) },
            ["lamborghini-countach"] = new[] { new Vector3(.32f,.19f,0f), new Vector3(.68f,.19f,0f) },
            ["lancia-delta-integrale"] = new[] { new Vector3(.83f,.17f,0f) },
            ["mitsubishi-l300"] = new[] { new Vector3(.27f,.14f,0f) },
            ["SK_veh_CargoTruckOld"] = new[] { new Vector3(.24f,.19f,0f), new Vector3(.76f,.19f,0f) },
            ["SK_veh_Hearse"] = new[] { new Vector3(.25f,.18f,0f), new Vector3(.75f,.18f,0f) },
            ["SK_veh_Muscle_01"] = new[] { new Vector3(.27f,.25f,0f), new Vector3(.73f,.25f,0f) },
            ["SK_veh_Offroad_01"] = new[] { new Vector3(.24f,.22f,0f) },
            ["SK_veh_PickupOld_01"] = new[] { new Vector3(.24f,.20f,0f), new Vector3(.76f,.20f,0f) },
            ["SK_veh_Pickup_01"] = new[] { new Vector3(.75f,.24f,0f) },
            ["SK_veh_PoliceCarSUV_01"] = new[] { new Vector3(.25f,.20f,0f) },
            ["SK_veh_PoliceCarSedan_01"] = new[] { new Vector3(.26f,.18f,0f), new Vector3(.74f,.18f,0f) },
            ["SK_veh_SUV_01"] = new[] { new Vector3(.25f,.21f,0f) },
            ["SK_veh_Sedan_01"] = new[] { new Vector3(.25f,.18f,0f), new Vector3(.75f,.18f,0f) },
            ["SK_veh_SportClassic_01"] = new[] { new Vector3(.24f,.23f,0f), new Vector3(.76f,.23f,0f) },
            ["SK_veh_SportClassic_01a"] = new[] { new Vector3(.24f,.23f,0f), new Vector3(.76f,.23f,0f) },
            ["SK_veh_SportClassic_02"] = new[] { new Vector3(.25f,.23f,0f), new Vector3(.75f,.23f,0f) },
            ["SK_veh_TruckTow"] = new[] { new Vector3(.25f,.20f,0f) },
            ["SK_veh_Truck_01"] = new[] { new Vector3(.20f,.96f,.55f), new Vector3(.80f,.96f,.55f) },
            ["SK_veh_Van_01"] = new[] { new Vector3(.25f,.14f,0f) },
            ["SK_veh_VegetableTruck"] = new[] { new Vector3(.25f,.19f,0f) },
        };

        void BuildExhausts(Transform body)
        {
            var visuals = GetComponent<CarVisuals>();
            string modelName = visuals && visuals.Library && visuals.Library.Count > 0 && visuals.Library[visuals.Model].model
                ? visuals.Library[visuals.Model].model.name : "";
            electricExhaust = visuals && visuals.Library && visuals.Library.Count > 0 && visuals.Library[visuals.Model].tuning != null
                && visuals.Library[visuals.Model].tuning.engineSound == EngineSound.Electric;
            // Measure the source model in its fitted pose. Live skinned-renderer bounds can be
            // empty or stale on the first frame before Unity evaluates its bones.
            var entry = visuals && visuals.Library && visuals.Library.Count > 0 ? visuals.Library[visuals.Model] : null;
            Transform source = entry != null && entry.model ? entry.model.transform : body;
            Matrix4x4 fit = entry != null && entry.model
                ? Matrix4x4.TRS(entry.localPosition, entry.localRotation, Vector3.one * entry.scale) * source.worldToLocalMatrix
                : transform.worldToLocalMatrix;
            bool found = false;
            var min = Vector3.zero; var max = Vector3.zero;
            foreach (var r in source.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || r is ParticleSystemRenderer || r.name.ToLowerInvariant().Contains("lamp")) continue;
                var bounds = r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = (fit * r.transform.localToWorldMatrix).MultiplyPoint3x4(corner);
                    if (!found) { min = max = p; found = true; }
                    else { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
                }
            }
            if (!ExhaustLocations.TryGetValue(modelName, out var locations))
                locations = new[] { new Vector3(.3f, .18f, 0f) };
            foreach (var location in locations)
            {
                var p = found ? new Vector3(Mathf.Lerp(min.x, max.x, location.x), Mathf.Lerp(min.y, max.y, location.y),
                    Mathf.Lerp(min.z, max.z, location.z) - (location.z == 0f ? .03f : 0f)) : new Vector3(0f, .6f, -1.85f);
                var fx = new ExhaustFx();
                fx.flame = CreateSystem("BoostFlame", glowMaterial, transform, p);
                ConfigureFlame(fx.flame);
                if (FxLibrary.Dress(fx.flame, FxKind.Fire, .25f))
                {
                    RichFlame(fx.flame);
                    fx.core = CreateSystem("BoostJet", glowMaterial, transform, p);
                    fx.core.transform.localRotation = fx.flame.transform.localRotation;
                    if (FxLibrary.Dress(fx.core, FxKind.Fire, .5f)) FlameJet(fx.core);
                    else
                    {
                        Destroy(fx.core.gameObject);
                        fx.core = null;
                    }
                }
                fx.idle = CreateSystem("IdleExhaust", smokeMaterial, transform, p);
                ConfigureIdleExhaust(fx.idle);
                if (modelName == "SK_veh_Truck_01")
                {
                    fx.flame.transform.localRotation = Quaternion.LookRotation(Vector3.up);
                    if (fx.core) fx.core.transform.localRotation = fx.flame.transform.localRotation;
                    fx.idle.transform.localRotation = Quaternion.LookRotation(Vector3.up);
                    fx.diesel = CreateSystem("DieselExhaust", smokeMaterial, transform, p);
                    ConfigureDieselExhaust(fx.diesel);
                }
                exhausts.Add(fx);
            }
        }

        static void ConfigureDieselExhaust(ParticleSystem system)
        {
            system.transform.localRotation = Quaternion.LookRotation(Vector3.up);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(.18f, .32f);
            main.startColor = new Color(.12f, .12f, .12f, .65f);
            main.maxParticles = 70;
            var emission = system.emission; emission.rateOverTime = 0f;
            var shape = system.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 10f; shape.radius = .04f;
            var size = system.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .8f, 1f, 2.5f));
            var colour = system.colorOverLifetime; colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(.7f, .7f, .7f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .15f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;
            system.Play();
        }

        static void ConfigureIdleExhaust(ParticleSystem system)
        {
            system.transform.localRotation = Quaternion.LookRotation(Vector3.back);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.7f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.3f, .65f);
            main.startSize = new ParticleSystem.MinMaxCurve(.1f, .2f);
            main.startColor = new Color(.72f, .72f, .72f, .28f);
            main.maxParticles = 24;
            var emission = system.emission; emission.rateOverTime = 3f;
            var shape = system.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 12f; shape.radius = .025f;
            var size = system.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .7f, 1f, 2f));
            var color = system.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.7f, .2f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            system.Play();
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

        // The boost flame's outer tongue: orange, flickering, narrow at the pipe and only a little longer than the car's
        // bumper is deep - an anti-lag flame, not a jet engine's. Moves with the car.
        static void RichFlame(ParticleSystem system)
        {
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.26f, 0.42f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.2f), new Color(1f, 0.38f, 0.12f));
            var emission = system.emission;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(80f, 110f);
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = 0.05f;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.3f, 1.25f), new Keyframe(1f, 0.7f)));
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.8f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.15f), 0.45f), new GradientColorKey(new Color(0.6f, 0.15f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            // Turbulence: the tongue licks and wavers instead of streaming out straight.
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 4f;
            noise.scrollSpeed = 2f;
        }

        // The flame's hot inner jet: thin, short and white-yellow, right out of the pipe.
        static void FlameJet(ParticleSystem system)
        {
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(9f, 12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.8f), new Color(1f, 0.85f, 0.55f));
            main.maxParticles = 60;
            var emission = system.emission;
            emission.enabled = false;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(120f, 150f);
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 2f;
            shape.radius = 0.03f;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.4f, 1f), new Keyframe(1f, 0.4f)));
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.97f, 0.88f), 0f), new GradientColorKey(new Color(1f, 0.75f, 0.35f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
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
            // Fewer clouds that live less long than they did (5.5 s, up to 1200 a car): a drifting field of eight cars
            // stacked thousands of screen-wide see-through quads. Each one starts a little bigger to keep it as thick.
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 3.8f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(1.5f, 2.1f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(1.1f, 1.5f);
            main.startSizeZ = 1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.91f, 0.9f, 0.48f), new Color(0.8f, 0.79f, 0.78f, 0.56f));
            main.gravityModifier = -0.006f;
            main.maxParticles = 420;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = true;
            // Swelling fast as it leaves the tyre, then spreading on slowly: much wider than it gets tall.
            size.x = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 3f), new Keyframe(0.3f, 1.5f), new Keyframe(1f, 2.8f)));
            size.y = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 2.5f), new Keyframe(0.3f, 1.2f), new Keyframe(1f, 1.8f)));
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
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Medium; // 2D noise: the slow curl reads the same, at a third of the cost
            var colour = system.colorOverLifetime;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(0.7f, 0.4f),
                    new GradientAlphaKey(0.3f, 0.8f), new GradientAlphaKey(0f, 1f) });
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

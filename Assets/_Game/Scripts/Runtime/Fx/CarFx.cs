using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Controls;
using CarParty.Impact;
using CarParty.Players;
using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Visual feedback for a car: boost flame, skid marks, tyre smoke, hit sparks, explosion. Reads visible state only.</summary>
    [RequireComponent(typeof(CarController))]
    public partial class CarFx : MonoBehaviour
    {
        [SerializeField] Material glowMaterial;
        [SerializeField] Material smokeMaterial;
        [SerializeField] Material skidMaterial;
        [Tooltip("Offline player car: shake the camera on hits. Networked cars decide this per machine.")]
        [SerializeField] bool shakeCameraOnHit;

        const float SkidMarkLifetime = 6f;

        CarController car;
        CarDamage damage;
        ParticleSystem smoke, sparks, spray, plume;
        readonly HashSet<CarController.Wheel> wetWheels = new();
        float sprayAccumulator, plumeAccumulator;
        float wetLevel, nextStirAt;
        bool wasInWater;
        class ExhaustFx
        {
            public ParticleSystem flame, core, idle, sparks, glow;
            public float seed;
            public bool nitro; // the drawn flame (CarParty/Fx Nitro)
            public Vector3 at; // in the body's space
            public Quaternion facing;
            public float size; // against an ordinary pipe's flame
            public readonly PopFlame[] pops = new PopFlame[4]; // the bangs burning in it now (CarFx.Pops)
        }

        /// <summary>Radius of the pipe the flame and the smoke are drawn for (m).</summary>
        const float OrdinaryPipe = .036f;

        /// <summary>How many exhaust mouths this car has now, fitted parts counted; 0 before its body stands.</summary>
        public int ExhaustCount => exhausts.Count;

        /// <summary>The i-th exhaust mouth in the world: where, the way its gas leaves, its size against an ordinary pipe.</summary>
        public void ExhaustAt(int i, out Vector3 mouth, out Vector3 way, out float size)
        {
            var fx = exhausts[i];
            mouth = exhaustBody ? exhaustBody.TransformPoint(fx.at) : transform.position;
            way = exhaustBody ? exhaustBody.rotation * fx.facing * Vector3.forward : -transform.forward;
            size = fx.size;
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
        readonly Dictionary<CarController.Wheel, SkidMark> skidMarks = new();
        // each tyre counts its own puffs: one shared count handed them out unevenly, so one tyre's trail came out in beads
        readonly Dictionary<CarController.Wheel, float> smokeAccumulators = new();

        /// <summary>True for offline cars: reacts to its own hits (Impacted). Networked cars turn it off; NetworkPlayer replays hits.</summary>
        public bool HandlesOwnBumps { get; set; } = true;
        CarVisuals visuals;

        void Awake()
        {
            car = GetComponent<CarController>();
            glowMaterial = Brighter(glowMaterial, 2.4f);
            smoke = CreateSystem("TyreSmoke", smokeMaterial, null, Vector3.zero);
            ConfigureSmoke(smoke);
            if (FxLibrary.Dress(smoke, FxKind.TyreSmoke, 0.2f)) DriftSmoke(smoke);
            sparks = CreateSystem("Sparks", glowMaterial, null, Vector3.zero);
            ConfigureSparks(sparks);
            var sprayMaterial = SprayMaterial();
            spray = CreateSystem("Spray", sprayMaterial ? sprayMaterial : smokeMaterial, null, Vector3.zero);
            ConfigureSpray(spray);
            var plumeMaterial = PlumeMaterial();
            if (plumeMaterial)
            {
                plume = CreateSystem("SprayPlume", plumeMaterial, null, Vector3.zero);
                ConfigurePlume(plume);
            }
            FxLibrary.Dress(sparks, FxKind.Spark);
            car.Impacted += OnImpacted;
            car.CleanLanded += OnCleanLanding;
        }

        void OnDestroy()
        {
            if (car) car.CleanLanded -= OnCleanLanding;
            if (smoke) Destroy(smoke.gameObject);
            if (sparks) Destroy(sparks.gameObject, 1f);
            if (spray) Destroy(spray.gameObject, 1f);
            if (plume) Destroy(plume.gameObject, 1f);
            if (glowMaterial) Destroy(glowMaterial, 1f); // this car's own copy (Brighter), with the sparks still using it
            boostTrails.Dispose();
            foreach (var tyre in wetTyres.Values) DryTyre(tyre);
            foreach (var mark in skidMarks.Values)
                if (mark.strip) mark.strip.Finish();
        }

        void LateUpdate()
        {
            SmokeFlow.Gather();
            SmokeFlow.Part(smoke, car);
        }

        void OnImpacted(in ImpactEvent e)
        {
            if (!HandlesOwnBumps) return;
            PlayHit(e);
            if (shakeCameraOnHit) ImpactFeel.Play(e, ImpactFeel.Viewer.Driver);
        }

        /// <summary>Below this hit speed (m/s) a hit is only a touch: sound, no sparks or shake (CarDamage starts at the same speed).</summary>
        public const float TouchImpact = 4f;

        /// <summary>A hit known only by its point and speed (weapons, modes): as a car's metal, the speed in full.</summary>
        public void PlayHit(Vector3 point, float impact) => PlayHit(ImpactEvent.Legacy(point, impact));

        /// <summary>A hit's sound, effects and dent, played on every machine; its size is the equivalent speed, so a fast light prop is a light knock.</summary>
        public void PlayHit(in ImpactEvent e)
        {
            if (damage || TryGetComponent(out damage)) damage.Hit(e);
            car.KickFromImpact(e);
            ImpactAudio.Play(e);
            bool legacy = e.other == ImpactOther.Weapon && e.surface == ImpactSurface.MetalCar;
            if (legacy && e.equivalent < TouchImpact) return;
            if (!visuals) visuals = GetComponent<CarVisuals>();
            var paint = visuals ? visuals.Color : Color.grey;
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

        /// <summary>A panel or wheel tearing off: a puff of grit and a spit of sparks where it was</summary>
        public void PartBurst(Vector3 at, Vector3 outward)
        {
            outward = Vector3.ProjectOnPlane(outward, Vector3.up).normalized;
            if (!visuals) visuals = GetComponent<CarVisuals>();
            if (FxBursts.Tear(at, outward, car.Velocity, visuals ? visuals.Color : Color.grey)) return;
            var grit = new ParticleSystem.EmitParams
            {
                position = at, applyShapeToPosition = true, startColor = new Color(0.55f, 0.52f, 0.48f, 0.55f),
            };
            for (int i = 0; i < 10; i++)
            {
                grit.velocity = car.Velocity * 0.5f + outward * Random.Range(1f, 3f) + Random.insideUnitSphere * 1.5f + Vector3.up;
                grit.startSize = Random.Range(0.35f, 0.75f);
                grit.startLifetime = Random.Range(0.6f, 1.1f);
                smoke.Emit(grit, 1);
            }
            var spit = new ParticleSystem.EmitParams { position = at, applyShapeToPosition = true };
            for (int i = 0; i < 14; i++)
            {
                spit.velocity = car.Velocity * 0.6f + (outward + Random.insideUnitSphere * 0.8f + Vector3.up * 0.4f) * Random.Range(4f, 9f);
                sparks.Emit(spit, 1);
            }
        }

        /// <summary>A hit's dent, scratches and body kick without sound or particles: the other car's report of a crash already seen here.</summary>
        public void PlayDent(in ImpactEvent e)
        {
            if (damage || TryGetComponent(out damage)) damage.Hit(e);
            car.KickFromImpact(e);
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

        void Update()
        {
            UpdateExhausts();

            float slide = Mathf.Abs(Vector3.Dot(transform.right, car.Velocity));
            bool braking = car.Handbrake && Mathf.Abs(car.ForwardSpeed) > 6f;
            float speed = car.Velocity.magnitude;
            var road = DriveSurfaces.Default;

            // each tyre on its own ground: one wheel on grass throws grass while the others smoke on asphalt
            int smokingWheels = 0, wheelCount = 0;
            DriveSurface mudUnder = null;
            float vibration = 0f;
            foreach (var wheel in car.Wheels)
            {
                wheelCount++;
                var ground = wheel.surface ? wheel.surface : road;
                bool onGround = car.IsInWorld && wheel.grounded;
                var trace = onGround ? TyreTrace.Of(wheel, car.HasTireFeedback, car.UsesDriftHandling, ground.debrisAmount <= 0f, slide, braking) : default;
                bool marking = trace.marking, rubbing = trace.rubbing;
                bool tracking = !marking && onGround && ground.rollingMarks > 0f && speed > 3f;
                UpdateSkidMark(wheel, marking || tracking, ground, marking ? 1f : 0f, trace.strength);
                UpdateSpray(wheel, onGround, speed);
                UpdatePuddle(wheel, onGround && ground.debrisAmount <= 0f, speed);
                if (onGround && ground.debrisShapeA == DebrisShape.Clod && ground.debrisAmount > 0f) mudUnder = ground;
                if (onGround) vibration += ground.vibration * Mathf.InverseLerp(3f, 22f, speed);
                if (!rubbing) smokeAccumulators[wheel] = 0f;
                if (rubbing)
                {
                    float rub = trace.rub, intensity = trace.intensity;
                    if (intensity > 0.02f) smokingWheels++;
                    if (intensity > 0.02f) EmitSmoke(wheel, WheelContact(wheel), rub, intensity * ground.smokeAmount, ground);
                    else smokeAccumulators[wheel] = 0f;
                    if (smokeIsRich && ground.debrisAmount > 0f)
                        Kick(wheel, WheelContact(wheel), (25f + rub * 2.5f) * intensity * ground.debrisAmount, rub, ground);
                }
                else if (smokeIsRich && onGround && speed > 4f)
                {
                    if (ground.drivingDust > 0f) EmitDust(WheelContact(wheel), speed, ground);
                    if (ground.debrisAmount > 0f)
                        Kick(wheel, WheelContact(wheel), Mathf.Lerp(6f, 22f, Mathf.InverseLerp(4f, 25f, speed)) * ground.debrisAmount, 0f, ground);
                }
            }
            // tyres take a moment to get hot: a twitch only wisps, a held slide pours
            tyreHeat = Mathf.MoveTowards(tyreHeat, smokingWheels > 0 ? 1f : 0f, Time.deltaTime * (smokingWheels > 0 ? 1.8f : 0.7f));
            UpdateVibration(wheelCount > 0 ? vibration / wheelCount : 0f);
            WatchCamera();
            UpdateWake(speed);
            UpdateGlass(mudUnder, speed);
            UpdateDriveRumble();
            UpdateLanding();
            UpdateRoadside(speed);
        }

        float dustAccumulator, airTime, fallSpeed, vibrationPulseAt;

        // ground bits flung back off the tread (a rooster tail off a spinning wheel) and out to the slide side, keeping some car speed
        void Kick(CarController.Wheel wheel, Vector3 position, float rate, float rub, DriveSurface ground)
        {
            if (!kickAccumulators.TryGetValue(wheel, out float due)) due = 0f;
            due += Time.deltaTime * rate;
            int count = Mathf.FloorToInt(due);
            kickAccumulators[wheel] = due - count;
            if (count <= 0) return;
            Vector3 side = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            float sliding = Vector3.Dot(car.Velocity, side);
            Vector3 fling = car.Velocity * 0.35f - transform.forward * (2.5f + Mathf.Min(rub, 25f) * 0.35f) - side * (sliding * 0.3f);
            FxBursts.Clods(position + Vector3.up * 0.12f, fling, count, ground);
        }

        readonly Dictionary<CarController.Wheel, float> kickAccumulators = new();

        void EmitDust(Vector3 position, float speed, DriveSurface ground)
        {
            dustAccumulator += Time.deltaTime * Mathf.Lerp(2f, 7f, Mathf.InverseLerp(7f, 30f, speed)) * ground.drivingDust;
            int count = Mathf.FloorToInt(dustAccumulator);
            if (count <= 0) return;
            dustAccumulator -= count;
            var tint = ground.smokeColor;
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

        // share of the car's speed its spray flies on with
        const float SprayCarried = 0.8f;

        // a wheel through water: a sheet thrown up and out beside it with speed, and a slap on the way in
        void UpdateSpray(CarController.Wheel wheel, bool onGround, float speed)
        {
            float level = 0f;
            var contact = onGround ? WheelContact(wheel) : Vector3.zero;
            bool wet = onGround && MapLook.WaterAt(contact, out level) && contact.y < level - 0.02f;
            if (!wet)
            {
                wetWheels.Remove(wheel);
                return;
            }
            wetLevel = level;
            if (!spray)
            {
                wetWheels.Add(wheel);
                return;
            }
            var at = new Vector3(contact.x, level + 0.05f, contact.z);
            Vector3 side = transform.right * Mathf.Sign(Vector3.Dot(wheel.anchor.position - transform.position, transform.right));
            Vector3 flat = Vector3.ProjectOnPlane(car.Velocity, Vector3.up);
            // off the front of the tyre, and most of the car's own speed kept: with less it is metres behind the car before it is seen
            at += flat.normalized * car.WheelRadius * 0.8f;
            var emit = new ParticleSystem.EmitParams { position = at, applyShapeToPosition = true };
            if (wetWheels.Add(wheel) && speed > 4f)
            {
                for (int i = 0; i < 12; i++)
                {
                    emit.velocity = flat * SprayCarried + Random.insideUnitSphere * 2f + Vector3.up * Random.Range(2.5f, 4.5f) * Mathf.Min(speed / 12f, 1.6f);
                    emit.startSize = Random.Range(0.3f, 0.7f);
                    spray.Emit(emit, 1);
                }
                for (int i = 0; i < 3; i++) Puff(at, flat, side, speed, 1.35f);
            }
            if (speed < 2f) return;
            Plume(at, flat, side, speed);
            sprayAccumulator += Time.deltaTime * Mathf.Lerp(10f, 45f, Mathf.InverseLerp(2f, 25f, speed));
            int count = Mathf.FloorToInt(sprayAccumulator);
            if (count <= 0) return;
            sprayAccumulator -= count;
            float lift = Mathf.Lerp(1.2f, 4f, Mathf.InverseLerp(2f, 25f, speed));
            for (int i = 0; i < count; i++)
            {
                emit.velocity = flat * SprayCarried + side * Random.Range(0.6f, 1.6f) * lift + Vector3.up * lift * Random.Range(0.7f, 1.2f)
                                + Random.insideUnitSphere * 0.5f;
                emit.startSize = Random.Range(0.2f, 0.5f);
                spray.Emit(emit, 1);
            }
        }

        // a tyre through rain water standing on the road (RoadPuddles): a low sheet out beside it, and its wet tread printed on the dry for a way after
        sealed class WetTyre
        {
            public SkidStrip strip;
            public Vector3 last;
            public float left;      // m of wet still on the tread
            public bool inside;
        }

        const float WetRoll = 16f, WetPrintLifetime = 3.5f, PuddleSeen = 60f;
        static readonly Color WetPrint = new(0.015f, 0.018f, 0.025f, 0.5f);
        readonly Dictionary<CarController.Wheel, WetTyre> wetTyres = new();
        float puddleSpray, puddleLookAt;
        bool puddlesSeen;

        void UpdatePuddle(CarController.Wheel wheel, bool onRoad, float speed)
        {
            wetTyres.TryGetValue(wheel, out var tyre);
            if (RoadPuddles.Wet <= 0f && tyre == null) return;
            if (Time.unscaledTime >= puddleLookAt)
            {
                puddleLookAt = Time.unscaledTime + 0.5f;
                var view = Camera.main;
                puddlesSeen = view && (view.transform.position - transform.position).sqrMagnitude < PuddleSeen * PuddleSeen;
            }
            if (!onRoad || !puddlesSeen || RoadPuddles.Wet <= 0f)
            {
                DryTyre(tyre);
                return;
            }
            // standing still, nothing changes
            if (speed < 1f) return;
            Vector3 contact = WheelContact(wheel);
            bool inside = RoadPuddles.At(contact);
            if (tyre == null)
            {
                if (!inside) return;
                wetTyres[wheel] = tyre = new WetTyre { last = contact };
            }
            if (inside)
            {
                if (!tyre.inside) DryTyre(tyre);
                SplashPuddle(wheel, contact, speed, !tyre.inside);
                tyre.left = WetRoll;
            }
            else if (tyre.left > 0f)
            {
                tyre.left -= Vector3.Distance(contact, tyre.last);
                if (tyre.left <= 0f) DryTyre(tyre);
                else
                {
                    if (tyre.strip && tyre.strip.Full) DryStrip(tyre);
                    if (!tyre.strip) tyre.strip = SkidStrip.Create(MarkMaterial(), WetPrint, WetPrintLifetime);
                    tyre.strip.Add(contact, transform.up, 0.11f, TreadPerMetre, WetPrint.a * tyre.left / WetRoll);
                }
            }
            tyre.inside = inside;
            tyre.last = contact;
        }

        static void DryTyre(WetTyre tyre)
        {
            if (tyre == null) return;
            DryStrip(tyre);
            tyre.left = 0f;
            tyre.inside = false;
        }

        static void DryStrip(WetTyre tyre)
        {
            if (tyre.strip) tyre.strip.Finish();
            tyre.strip = null;
        }

        void SplashPuddle(CarController.Wheel wheel, Vector3 contact, float speed, bool entering)
        {
            if (!spray || speed < 3f) return;
            float pace = Mathf.InverseLerp(3f, 28f, speed);
            Vector3 side = transform.right * Mathf.Sign(Vector3.Dot(wheel.anchor.position - transform.position, transform.right));
            Vector3 flat = Vector3.ProjectOnPlane(car.Velocity, Vector3.up);
            puddleSpray += Time.deltaTime * Mathf.Lerp(6f, 26f, pace) + (entering ? 5f : 0f);
            int count = Mathf.FloorToInt(puddleSpray);
            puddleSpray -= count;
            var emit = new ParticleSystem.EmitParams { position = contact + flat.normalized * (car.WheelRadius * 0.7f) + Vector3.up * 0.04f, applyShapeToPosition = true };
            // a film of water, not a ford: it goes out sideways and stays low
            float lift = Mathf.Lerp(0.7f, 2.4f, pace);
            for (int i = 0; i < count; i++)
            {
                emit.velocity = flat * 0.7f + side * (Random.Range(0.7f, 1.8f) * lift) + Vector3.up * (Random.Range(0.4f, 0.9f) * lift) + Random.insideUnitSphere * 0.4f;
                emit.startSize = Random.Range(0.12f, 0.32f);
                emit.startLifetime = Random.Range(0.25f, 0.5f);
                spray.Emit(emit, 1);
            }
        }

        // the whitewater a wheel beats up: from a fair speed on, thicker the faster
        void Plume(Vector3 at, Vector3 flat, Vector3 side, float speed)
        {
            float pace = Mathf.InverseLerp(5f, 24f, speed);
            if (!plume || pace <= 0f) return;
            plumeAccumulator += Time.deltaTime * Mathf.Lerp(5f, 16f, pace);
            for (; plumeAccumulator >= 1f; plumeAccumulator -= 1f) Puff(at, flat, side, speed, 1f);
        }

        void Puff(Vector3 at, Vector3 flat, Vector3 side, float speed, float scale)
        {
            if (!plume) return;
            float pace = Mathf.InverseLerp(2f, 24f, speed);
            var emit = new ParticleSystem.EmitParams
            {
                position = at + side * 0.1f,
                velocity = flat * 0.68f + side * (Random.Range(0.5f, 1.5f) * Mathf.Lerp(0.8f, 2.2f, pace)) + Vector3.up * (Random.Range(0.8f, 1.5f) * Mathf.Lerp(0.9f, 2.6f, pace)),
                startSize = Random.Range(0.45f, 0.8f) * Mathf.Lerp(0.7f, 1.25f, pace) * scale,
                rotation = Random.Range(0f, 360f),
            };
            plume.Emit(emit, 1);
        }

        // the car in water: rings and foam on the surface behind it (WaterWakes, drawn by the water shaders)
        void UpdateWake(float speed)
        {
            WaterWakes.Push();
            bool wet = false;
            float level = wetLevel;
            if (car.IsInWorld)
            {
                // a wheel in it, or the body down in it (deep water, or flying in)
                wet = wetWheels.Count > 0;
                Vector3 low = transform.position - Vector3.up * 0.3f;
                if (!wet && MapLook.WaterAt(low, out float bodyLevel) && low.y < bodyLevel)
                {
                    wet = true;
                    level = bodyLevel;
                }
            }
            if (!wet)
            {
                wasInWater = false;
                return;
            }
            Vector3 velocity = car.Velocity;
            var at = new Vector3(transform.position.x, level, transform.position.z);
            if (!wasInWater)
            {
                // going in: a big ring, bigger the harder it hits
                float hit = speed + Mathf.Max(0f, -velocity.y) * 2f;
                WaterWakes.Stir(at, Mathf.Lerp(0.6f, 2f, Mathf.InverseLerp(2f, 16f, hit)));
                if (hit > 5f) FxBursts.Water(at, Mathf.Lerp(1.8f, 4.6f, Mathf.InverseLerp(5f, 26f, hit)), velocity);
                nextStirAt = Time.time + 0.15f;
            }
            wasInWater = true;
            WaterWakes.InWater(this, at, velocity);
            if (Time.time < nextStirAt) return;
            // going on: rings and churned foam left behind, closer together the faster; a slow ripple when it sits
            float pace = Mathf.InverseLerp(0.5f, 20f, speed);
            Vector3 flat = Vector3.ProjectOnPlane(velocity, Vector3.up);
            Vector3 behind = flat.sqrMagnitude > 0.25f ? -flat.normalized * 1.4f : Vector3.zero;
            WaterWakes.Stir(at + behind, speed > 0.5f ? Mathf.Lerp(0.35f, 1.1f, pace) : 0.2f);
            nextStirAt = Time.time + (speed > 0.5f ? Mathf.Lerp(0.6f, 0.13f, pace) : 1.3f);
        }

        // going into water or soft earth fast throws some of it on the watched car's glass; once on the way in, then only
        // now and then, so a flooded street does not keep the picture wet
        const float SplashFrom = 11f, SplashFull = 32f, SplashAgain = 6f, DryFor = 0.7f;
        // water is thrown up by far less: a beach is driven into slowly
        const float WaterFrom = 4f, WaterFull = 20f, WaterAgain = 3.5f;
        float nextSplashAt, soakedAt = -10f;

        void UpdateGlass(DriveSurface mud, float speed)
        {
            // a wheel on the bed, or afloat in deep water
            bool water = wasInWater;
            if (!car.IsInWorld || (!water && !mud)) return;
            bool goingIn = Time.time - soakedAt > DryFor;
            soakedAt = Time.time;
            if (speed < (water ? WaterFrom : SplashFrom) || (!goingIn && Time.time < nextSplashAt) || !Watched(out _)) return;
            // earth has to be entered faster, and a track that weaves over it does not throw some every time
            if (!water && (!goingIn || Time.time < nextSplashAt || speed < SplashFrom * 1.4f)) return;
            nextSplashAt = Time.time + (water ? WaterAgain : SplashAgain) * Random.Range(0.8f, 1.4f);
            ScreenFeel.Splash((water ? Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(WaterFrom, WaterFull, speed)) : Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(SplashFrom, SplashFull, speed)))
                * (goingIn ? 1f : 0.6f),
                !water, water ? Color.white : mud.debrisColorB);
        }

        // camera and pad on rough ground (only the car being watched)

        static ChaseCamera chase;
        static float chaseLookedAt = -10f;

        /// <summary>This car is the one the camera follows; <paramref name="driver"/>: it is also this machine's own.</summary>
        bool Watched(out bool driver)
        {
            driver = false;
            if (!chase && Time.unscaledTime - chaseLookedAt > 1f)
            {
                chaseLookedAt = Time.unscaledTime;
                chase = FindAnyObjectByType<ChaseCamera>();
            }
            if (!chase || chase.Target != transform) return false;
            var local = NetworkPlayer.Local;
            driver = !local || local.transform == transform;
            return true;
        }

        void UpdateVibration(float vibration)
        {
            if (vibration < 0.02f || !car.IsInWorld || !Watched(out bool driver)) return;
            CameraShake.Rumble(vibration * (driver ? 0.3f : 0.15f), 0.12f);
            if (driver && Time.unscaledTime >= vibrationPulseAt)
            {
                vibrationPulseAt = Time.unscaledTime + 0.08f;
                Rumble.Add(vibration * 0.35f, vibration * 0.6f, 0.1f);
            }
        }

        /// <summary>How strongly the pad tells of sliding tyres, the limiter and gear changes (1: as tuned).</summary>
        public static float DriveRumble = 1f;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTrials() => DriveRumble = 1f;
        int feltGear;

        // the driver's hands: the tyres let go before the tail is seen to move
        void UpdateDriveRumble()
        {
            int gear = car.Gearbox.Gear;
            bool changed = gear != feltGear && feltGear > 0 && gear > 0;
            feltGear = gear;
            if (DriveRumble <= 0f || !car.IsInWorld || !car.HasTireFeedback || !Watched(out bool driver) || !driver) return;
            float worst = 0f;
            foreach (var wheel in car.Wheels) worst = Mathf.Max(worst, wheel.rub);
            float high = 0.42f * Mathf.InverseLerp(0.3f, 5f, worst), low = 0.2f * Mathf.InverseLerp(2f, 9f, worst);
            if (car.EngineLimiting) high = Mathf.Max(high, 0.18f);
            if (high > 0.01f) Rumble.Hold(high * DriveRumble, low * DriveRumble);
            if (changed && car.Throttle > 0.3f) Rumble.Add(0.2f * DriveRumble, 0.08f * DriveRumble, 0.07f);
        }

        // landing after a jump: spring thump, ground sound, dust, and for the watched car the camera drop and pad thud

        void UpdateLanding()
        {
            if (!car.IsInWorld)
            {
                airTime = 0f;
                fallSpeed = 0f;
                return;
            }
            if (car.GroundedWheelCount == 0)
            {
                airTime += Time.deltaTime;
                fallSpeed = Mathf.Max(fallSpeed, -car.Velocity.y);
                return;
            }
            if (airTime > LandingAirTime && fallSpeed > LandingFallSpeed)
                Landed(Mathf.InverseLerp(LandingFallSpeed, 16f, fallSpeed));
            airTime = 0f;
            fallSpeed = 0f;
        }

        /// <summary>In the air at least this long (s) for touching down to count as landing (not a kerb's hop).</summary>
        const float LandingAirTime = 0.25f;
        /// <summary>Falling at least this fast (m/s) when it touches down.</summary>
        const float LandingFallSpeed = 2.5f;

        // hard: 0 (a hop) .. 1 (a big drop)
        void Landed(float hard)
        {
            var position = transform.position;
            var ground = DriveSurfaces.At(position);

            SoundBank.PlayAt(SoundBank.JumpLand, position, Mathf.Lerp(0.35f, 1f, hard));
            SoundBank.PlayAt(SoundBank.ImpactClip(ground.landingSound, Random.Range(0, SoundBank.ImpactVariants)), position,
                Mathf.Lerp(0.15f, 0.75f, hard));
            if (hard > 0.7f) SoundBank.PlayAt(SoundBank.Thud, position, Mathf.Lerp(0.3f, 0.7f, (hard - 0.7f) / 0.3f));

            if (smokeIsRich && hard > 0.12f)
            {
                var tint = ground.smokeColor;
                tint.a = Mathf.Lerp(0.35f, 0.7f, hard) * Mathf.Clamp(ground.smokeAmount, 0.6f, 1.4f);
                FxBursts.Dust(position + Vector3.up * 0.2f, Mathf.Lerp(3f, 6f, hard), tint);
                if (ground.debrisAmount > 0f)
                    FxBursts.Clods(position, Vector3.zero, Mathf.RoundToInt(Mathf.Lerp(10f, 35f, hard) * ground.debrisAmount), ground);
                else if (hard > 0.5f) FxBursts.Impact(position + Vector3.up * 0.15f, hard * 0.6f);
            }
            // a big drop onto hard ground puts the floor pan on the road: sparks dragged out behind it
            bool inWater = MapLook.WaterAt(position, out float water) && position.y < water + 0.1f;
            if (hard > BottomFrom && ground.debrisAmount <= 0f && !inWater)
                FxBursts.Bottom(position + Vector3.up * 0.08f, car.Velocity, Mathf.InverseLerp(BottomFrom, 1f, hard));

            if (!Watched(out bool driver)) return;
            float scale = driver ? 1f : 0.5f;
            DrivingCameraMotion.Land(hard * scale);
            if (hard > 0.25f) CameraShake.Hit(Mathf.Lerp(0.04f, 0.3f, hard) * scale);
            if (driver) Rumble.Add(0.2f + 0.6f * hard, 0.1f + 0.3f * hard, 0.1f + 0.15f * hard);
        }

        /// <summary>How hard (0..1, as Landed) a landing must be before the underbody strikes the road.</summary>
        const float BottomFrom = 0.45f;

        // fast past the verge: grass, dry leaves, scraps of paper and dust beside the car pulled up into its wake.
        // Only near the camera; one ray per bit, a handful a second.
        const float RoadsideFrom = 14f, RoadsideFull = 42f, RoadsideRange = 45f;
        float roadsideDue, roadsideLookAt;
        bool roadsideNear;

        static readonly Color[] LitterColors =
        {
            new(0.56f, 0.42f, 0.17f), new(0.72f, 0.52f, 0.2f), new(0.44f, 0.5f, 0.2f), new(0.62f, 0.3f, 0.12f),
            new(0.92f, 0.9f, 0.84f), new(0.86f, 0.84f, 0.78f),
        };

        void UpdateRoadside(float speed)
        {
            if (!smokeIsRich || !car.IsInWorld || car.GroundedWheelCount == 0 || speed < RoadsideFrom)
            {
                roadsideDue = 0f;
                return;
            }
            if (Time.unscaledTime >= roadsideLookAt)
            {
                roadsideLookAt = Time.unscaledTime + 0.5f;
                var view = Camera.main;
                roadsideNear = view && (view.transform.position - transform.position).sqrMagnitude < RoadsideRange * RoadsideRange;
            }
            if (!roadsideNear) return;
            float k = Mathf.InverseLerp(RoadsideFrom, RoadsideFull, speed);
            roadsideDue += Time.deltaTime * Mathf.Lerp(5f, 20f, k);
            int count = Mathf.FloorToInt(roadsideDue);
            roadsideDue -= count;
            count = Mathf.Min(count, 3);
            var side = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            var flat = Vector3.ProjectOnPlane(car.Velocity, Vector3.up);
            var back = -flat.normalized;
            for (int i = 0; i < count; i++)
            {
                float s = Random.value < 0.5f ? -1f : 1f;
                var at = transform.position + side * (s * Random.Range(1.8f, 3.4f)) + back * Random.Range(0.5f, 3.5f);
                if (!Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out var hit, 3.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.collider.attachedRigidbody) continue;
                if (MapLook.WaterAt(hit.point, out float level) && hit.point.y < level) continue;
                var ground = DriveSurfaces.Of(hit);
                // the wake drags it after the car, in toward its track and up
                var pull = flat * Random.Range(0.3f, 0.55f) - side * (s * Random.Range(0.8f, 2.5f)) + Vector3.up * Random.Range(1.2f, 2.8f + 1.5f * k);
                if (ground.debrisAmount > 0f)
                {
                    if (Random.value < 0.6f * Mathf.Min(1f, ground.debrisAmount)) FxBursts.Clods(hit.point + Vector3.up * 0.1f, pull * 0.6f, 1, ground);
                }
                else if (Random.value < 0.35f)
                {
                    var color = LitterColors[Random.Range(0, LitterColors.Length)];
                    FxBursts.Litter(hit.point + Vector3.up * 0.1f, pull, color, false);
                }
                else if (ground.drivingDust > 0f || Random.value < 0.25f)
                {
                    var tint = ground.smokeColor;
                    tint.a = 0.14f;
                    FxBursts.Litter(hit.point, pull * 0.5f, tint, true);
                }
            }
        }

        public int CleanLandingRings { get; private set; }

        // a clean landing (on every machine): a ring of the ground's dust bursts out flat, wider the harder it came down
        void OnCleanLanding(CarController landed, float strength)
        {
            DriveSurface ground = null;
            foreach (var wheel in car.Wheels)
                if (wheel.grounded && wheel.surface)
                {
                    ground = wheel.surface;
                    break;
                }
            Vector3 position = transform.position;
            if (!ground) ground = DriveSurfaces.At(position);
            var tint = ground.smokeColor;
            if (ground.debrisAmount > 0f) tint = Color.Lerp(tint, ground.debrisColorA, 0.35f);
            tint.a = Mathf.Lerp(0.4f, 0.75f, strength) * Mathf.Clamp(ground.smokeAmount, 0.7f, 1.3f);
            if (FxBursts.DustRing(position + Vector3.up * 0.05f, Mathf.Lerp(1.6f, 3.6f, strength), tint)) CleanLandingRings++;
        }

        void EmitSmoke(CarController.Wheel wheel, Vector3 position, float slide, float intensity, DriveSurface ground)
        {
            float rub = Mathf.Clamp01(slide / 15f);
            // rich: a puff every metre of road, bigger ones, so they still lie in each other and the trail is one cloud:
            // fewer layers of see-through cards over the screen (dense drift smoke at the night port fell to ~41 fps)
            float rate = smokeIsRich
                ? Mathf.Min(Mathf.Max(Mathf.Lerp(10f, 21f, rub), car.Velocity.magnitude), 30f) * Mathf.Lerp(0.5f, 1f, tyreHeat)
                : Mathf.Lerp(10f, 35f, rub);
            smokeAccumulators.TryGetValue(wheel, out float due);
            due += Time.deltaTime * rate * intensity;
            int count = Mathf.FloorToInt(due);
            smokeAccumulators[wheel] = due - Mathf.Max(count, 0);
            if (count <= 0) return;
            var emit = new ParticleSystem.EmitParams { position = position + Vector3.up * 0.6f, applyShapeToPosition = true };
            bool tinted = ground.smokeColor != DriveSurfaces.Default.smokeColor;
            if (tinted) emit.startColor = ground.smokeColor;
            if (!smokeIsRich)
            {
                smoke.Emit(emit, count);
                return;
            }
            count = Mathf.Min(count, 4); // a hitch must not pour a second's smoke into one frame
            // loose ground (sand, gravel, dirt) throws dust, not tyre smoke: low, wide and soon down again
            bool loose = ground.drivingDust > 0.2f;
            for (int i = 0; i < count; i++)
            {
                // most puffs are gone in a second and a few hang for three: thick at the tyres, thinning down the trail
                float hang = Random.value;
                emit.startLifetime = Mathf.Lerp(1.2f, 3f, hang * hang) * (loose ? 0.7f : 1f);
                emit.startSize = Random.Range(1.45f, 1.75f) * Mathf.Lerp(0.85f, 1.1f, rub) * (loose ? 1.2f : 1f);
                var tint = tinted ? ground.smokeColor : Color.Lerp(SmokeWhite, SmokeGrey, Random.value);
                tint.a *= Mathf.Lerp(0.6f, 1f, tyreHeat);
                emit.startColor = tint;
                // born along the stretch the wheel covered this frame: a fast car lays a ribbon, not beads
                emit.position = position + Vector3.up * 0.22f - car.Velocity * (Time.deltaTime * Random.value);
                // boils up off the tread and is thrown back, keeping a little of the car's speed until the air takes it
                // all much the same way: puffs thrown apart would show as puffs
                Vector2 spread = Random.insideUnitCircle * 0.5f;
                emit.velocity = car.Velocity * Random.Range(0.14f, 0.22f) - transform.forward * Random.Range(0.8f, 1.8f)
                                + new Vector3(spread.x, 0f, spread.y) * (loose ? 1.8f : 1f)
                                + Vector3.up * (Random.Range(0.7f, 1.3f) * (loose ? 0.35f : 1f));
                smoke.Emit(emit, 1);
            }
        }

        bool smokeIsRich;
        /// <summary>0 (cold) .. 1 (a held slide): how hard the tyres smoke.</summary>
        float tyreHeat;
        // thinner than a solid wall: the car must still show through its own cloud
        static readonly Color SmokeWhite = new(0.97f, 0.97f, 0.98f, 0.42f), SmokeGrey = new(0.9f, 0.9f, 0.92f, 0.48f);

        Vector3 WheelContact(CarController.Wheel wheel) =>
            wheel.anchor.position - transform.up * (wheel.suspensionLength + car.WheelRadius) + Vector3.up * 0.03f;

        // a mark per wheel; its ground or slide/roll type changing finishes it and starts the next, joined at the same point
        class SkidMark
        {
            public SkidStrip strip;
            public DriveSurface ground;
            public float slide;
            public Vector3 lastContact;
            public float lastTime;
        }

        /// <summary>The tread's repeat along a mark: once every ~0.6 m (tiles per metre).</summary>
        const float TreadPerMetre = 1.6f;

        // slide: 1 a sliding mark, 0 a rolling track; strength 0..1 darkens it
        void UpdateSkidMark(CarController.Wheel wheel, bool marking, DriveSurface ground, float slide, float strength)
        {
            skidMarks.TryGetValue(wheel, out var mark);
            if (mark != null && !mark.strip)
            {
                skidMarks.Remove(wheel);
                mark = null;
            }
            Vector3 contact = WheelContact(wheel);
            if (mark != null && (!marking || mark.ground != ground || !Mathf.Approximately(mark.slide, slide)))
            {
                // finish the mark: it fades on its own, and separate slides are never joined by a straight line
                bool joined = marking && mark.strip && mark.strip.TryGetLast(out _);
                SkidStrip.Point last = default;
                if (joined) mark.strip.TryGetLast(out last);
                if (mark.strip) mark.strip.Finish();
                skidMarks.Remove(wheel);
                mark = null;
                if (!joined) return;
                mark = StartSkidMark(wheel, ground, slide, contact);
                mark.strip.Seed(last);
            }
            if (!marking) return;
            mark ??= StartSkidMark(wheel, ground, slide, contact);
            if (mark.strip.Full)
            {
                mark.strip.TryGetLast(out var last);
                mark.strip.Finish();
                mark.strip = SkidStrip.Create(MarkMaterial(), ground.skidColor, SkidMarkLifetime, Looseness(ground));
                mark.strip.Seed(last);
            }

            // slip angle between where the tyre points and where its patch goes, and whether it rolls at ground speed
            Vector3 up = transform.up;
            float dt = Time.time - mark.lastTime;
            Vector3 travel = dt > 1e-4f ? Vector3.ProjectOnPlane(contact - mark.lastContact, up) / dt : Vector3.zero;
            mark.lastContact = contact;
            mark.lastTime = Time.time;
            if (travel.sqrMagnitude < 0.25f) travel = Vector3.ProjectOnPlane(car.Velocity, up);
            Vector3 heading = Quaternion.AngleAxis(wheel.steers ? car.SteerAngle : 0f, up) * transform.forward;
            float speed = travel.magnitude;
            float along = speed > 0.5f ? Mathf.Abs(Vector3.Dot(travel / speed, heading)) : 1f;
            float across = Mathf.Sqrt(Mathf.Max(0f, 1f - along * along));
            float slipAngle = Mathf.Acos(Mathf.Clamp01(along)) * Mathf.Rad2Deg;
            float printing = Mathf.InverseLerp(20f, 4f, slipAngle);
            if (car.HasTireFeedback && speed > 0.5f)
            {
                float groundSpeed = Vector3.Dot(travel, heading);
                float mismatch = Mathf.Abs(wheel.rollingSpeed - groundSpeed) / Mathf.Max(Mathf.Abs(groundSpeed), 3f);
                printing *= Mathf.InverseLerp(0.35f, 0.08f, mismatch);
            }
            float smear = 1f - printing;

            // width: the patch sweeps its width across the way it goes plus its length along it, rubber smearing a bit wider
            float width = 0.28f * ground.skidWidth * (slide > 0f ? 1f : 0.85f);
            float half = 0.5f * width * (along + 0.8f * across) * (1f + 0.1f * smear);
            // The tread: printed sharp rolling straight; sliding, it runs on fast so the mipmaps smear it into a streak.
            float tread = TreadPerMetre * (1f + 14f * smear);
            // rubber on hard ground comes in from nearly nothing; loose ground is torn open at once
            float faint = ground.debrisAmount > 0f ? 0.55f : car.HasTireFeedback && !car.UsesDriftHandling ? 0.08f : 0.3f;
            float alpha = slide > 0f
                ? Mathf.Clamp01(ground.skidColor.a * Mathf.Lerp(faint, 1f, strength) * Mathf.Lerp(1f, 1.25f, smear))
                : ground.rollingMarks;
            mark.strip.Add(contact, up, half, tread, alpha, smear);
        }

        SkidMark StartSkidMark(CarController.Wheel wheel, DriveSurface ground, float slide, Vector3 contact)
        {
            var mark = new SkidMark
            {
                strip = SkidStrip.Create(MarkMaterial(), ground.skidColor, SkidMarkLifetime, Looseness(ground)),
                ground = ground, slide = slide, lastContact = contact, lastTime = Time.time,
            };
            skidMarks[wheel] = mark;
            return mark;
        }

        static Material markMaterial;

        // the Skid Mark shader draws the tread itself; without it, the old textured strip
        Material MarkMaterial()
        {
            if (!markMaterial)
            {
                var shader = Shader.Find("CarParty/Skid Mark");
                if (shader) markMaterial = new Material(shader) { name = "SkidMark (shared)" };
            }
            if (markMaterial) return markMaterial;
            var library = FxLibrary.Instance;
            return library && library.Tread ? library.Tread : skidMaterial;
        }

        // how far the ground gives under a tyre: a rut in sand or mud, laid rubber on tarmac (the same measure CarDirt muddies by)
        static float Looseness(DriveSurface ground) =>
            ground ? Mathf.Clamp01(ground.drivingDust * 0.5f + ground.debrisAmount * 0.4f) : 0f;

        // HDR glow so bloom catches flames, sparks and lamps: a brighter copy of the shared material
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

        // named exhaust markers if a model has them, else the rear lower corner of its fitted body; rebuilt on model swap
        void UpdateExhausts()
        {
            var body = transform.Find("Body");
            if (body != exhaustBody)
            {
                foreach (var fx in exhausts)
                foreach (var system in new[] { fx.flame, fx.core, fx.idle, fx.sparks, fx.glow })
                    if (system) Destroy(system.gameObject);
                exhausts.Clear();
                exhaustBody = body;
                if (body) BuildExhausts(body);
            }
            bool boosting = car.IsInWorld && car.IsBoosting;
            bool idling = car.IsInWorld && !Audio.CarAudio.EnginesOff && !electricExhaust && !boosting && !car.IsBurningOut && Mathf.Abs(car.Throttle) < .05f && car.Velocity.sqrMagnitude < 0.36f;
            // the nitro lights with a jump and a spit of sparks, and dies down a little slower than it came
            bool lit = boosting && !wasBoosting;
            wasBoosting = boosting;
            if (lit) nitroKick = 1f;
            nitroKick = Mathf.MoveTowards(nitroKick, 0f, Time.deltaTime * 3.5f);
            nitroBurn = Mathf.MoveTowards(nitroBurn, boosting ? 1f : 0f, Time.deltaTime * (boosting ? 12f : 5f));
            StepPops(boosting);
            Vector3 mouths = Vector3.zero, ways = Vector3.zero;
            int mouthCount = 0;
            foreach (var fx in exhausts)
            {
                var flameEmission = fx.flame.emission;
                flameEmission.enabled = boosting;
                Emitting(fx.core, boosting);
                Emitting(fx.sparks, boosting);
                Emitting(fx.glow, boosting);
                var idleEmission = fx.idle.emission;
                idleEmission.enabled = idling;
                if (!exhaustBody) continue;
                Vector3 mouth = exhaustBody.TransformPoint(fx.at);
                Quaternion aim = exhaustBody.rotation * fx.facing;
                fx.flame.transform.SetPositionAndRotation(mouth, aim);
                if (fx.core) fx.core.transform.SetPositionAndRotation(mouth, aim);
                if (fx.sparks) fx.sparks.transform.SetPositionAndRotation(mouth, aim);
                if (fx.glow) fx.glow.transform.SetPositionAndRotation(mouth, aim);
                fx.idle.transform.SetPositionAndRotation(mouth, aim);
                if (lit && fx.sparks) fx.sparks.Emit(Mathf.CeilToInt(14 * Share(exhausts.Count)));
                if (nitroBurn > 0.01f && fx.nitro) DrawNitro(fx, mouth, aim);
                DrawPops(fx, mouth, aim);
                mouths += mouth;
                ways += aim * Vector3.forward;
                mouthCount++;
            }
            NitroLight(mouthCount > 0 ? mouths / mouthCount : Vector3.zero, ways, mouthCount > 0);
            if (!lamps) TryGetComponent(out lamps);
            boostTrails.Step(car, lamps, boosting, Time.deltaTime);
        }

        readonly BoostTrails boostTrails = new();
        CarLights lamps;

        // from the third pipe on they share what two would give off: four tips cost no more than two
        static float Share(int pipes) => pipes > 2 ? 2f / pipes : 1f;

        static readonly Color NitroGas = new(0.55f, 0.72f, 1f), NitroLighting = new(1f, 0.62f, 0.32f);
        Light nitroLight;
        float nitroLightSeed;

        // the flame, nitro or a bang's, lights the ground and whatever is behind: a short, flickering, shadowless light, stronger the darker the map
        void NitroLight(Vector3 mouth, Vector3 way, bool any)
        {
            bool on = any && (nitroBurn > 0.01f || popGlow > 0.01f);
            if (!on)
            {
                if (nitroLight && nitroLight.enabled) nitroLight.enabled = false;
                return;
            }
            if (!nitroLight)
            {
                var go = new GameObject("NitroLight");
                go.transform.SetParent(transform, false);
                nitroLight = go.AddComponent<Light>();
                nitroLight.type = LightType.Point;
                nitroLight.shadows = LightShadows.None;
                nitroLightSeed = Random.value * 100f;
                go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            }
            float dark = MapMood.Now.flame;
            float flicker = 0.82f + 0.18f * Mathf.PerlinNoise(Time.time * 17f, nitroLightSeed);
            nitroLight.enabled = true;
            nitroLight.transform.position = mouth + Vector3.ClampMagnitude(way, 1f) * 0.7f + transform.up * 0.25f;
            float nitro = nitroBurn * (1.6f + nitroKick * 2.4f) * flicker, bang = popGlow * 3.4f;
            nitroLight.color = Color.Lerp(NitroGas, NitroLighting, bang > nitro ? 1f : nitroKick * 0.7f);
            nitroLight.intensity = Mathf.Max(nitro, bang) * dark;
            nitroLight.range = 5.5f + nitroKick * 2f;
        }

        static void Emitting(ParticleSystem system, bool on)
        {
            if (!system) return;
            var emission = system.emission;
            emission.enabled = on;
        }

        bool wasBoosting;
        /// <summary>0 (out) .. 1 (full): how hard the nitro burns; nitroKick 1 as it lights, gone in a third of a second.</summary>
        float nitroBurn, nitroKick;
        MaterialPropertyBlock nitroBlock;
        static Material nitroMaterial;
        static Mesh nitroMesh;
        static bool nitroMissing;
        static readonly int NitroStrengthId = Shader.PropertyToID("_Strength"), NitroKickId = Shader.PropertyToID("_Kick"),
            NitroBendId = Shader.PropertyToID("_Bend"), NitroSeedId = Shader.PropertyToID("_Seed"),
            NitroLengthId = Shader.PropertyToID("_Length"), NitroWidthId = Shader.PropertyToID("_Width"),
            NitroBrightnessId = Shader.PropertyToID("_Brightness");
        // the shader's own are 1.5 m, 0.115 m and 0.34; jets elsewhere (FxEmitters.Jet) keep those
        const float NitroLength = 2.6f, NitroWidth = 0.15f, NitroBrightness = 0.5f;
        /// <summary>The gas leaves the pipe about this fast (m/s): how far a slide's side wind whips the flame.</summary>
        const float NitroGasSpeed = 16f;

        /// <summary>The drawn nitro flame's mesh and material (CarParty/Fx Nitro), for other jets (FxEmitters.Jet); false without the shader.</summary>
        public static bool NitroFlame(out Mesh mesh, out Material material)
        {
            bool ready = NitroReady();
            mesh = nitroMesh;
            material = nitroMaterial;
            return ready;
        }

        // the drawn nitro flame (CarParty/Fx Nitro); false without the shader, and the particle flame is used alone
        static bool NitroReady()
        {
            if (nitroMaterial) return true;
            if (nitroMissing) return false;
            var shader = Shader.Find("CarParty/Fx Nitro");
            if (!shader || !shader.isSupported)
            {
                nitroMissing = true;
                return false;
            }
            nitroMaterial = new Material(shader) { name = "FxNitro" };
            if (!nitroMesh) nitroMesh = NitroMesh();
            return true;
        }

        // four tubes one inside the other along +Z, a metre long and a metre across: the shader shapes them.
        // UV: x round the tube, y along it, z which tube (0.25 the innermost .. 1)
        static Mesh NitroMesh()
        {
            const int Shells = 4, Around = 14, Along = 10;
            int ring = Around + 1, perShell = ring * (Along + 1);
            var vertices = new Vector3[Shells * perShell];
            var uvs = new List<Vector3>(vertices.Length);
            var triangles = new int[Shells * Around * Along * 6];
            int t = 0;
            for (int s = 0; s < Shells; s++)
            {
                float shell = (s + 1) / (float)Shells;
                for (int j = 0; j <= Along; j++)
                for (int k = 0; k <= Around; k++)
                {
                    float a = k / (float)Around * Mathf.PI * 2f;
                    vertices[s * perShell + j * ring + k] = new Vector3(Mathf.Cos(a) * 0.5f * shell, Mathf.Sin(a) * 0.5f * shell, j / (float)Along);
                    uvs.Add(new Vector3(k / (float)Around, j / (float)Along, shell));
                }
                for (int j = 0; j < Along; j++)
                for (int k = 0; k < Around; k++)
                {
                    int a = s * perShell + j * ring + k, b = a + ring;
                    triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + 1;
                    triangles[t++] = a + 1; triangles[t++] = b; triangles[t++] = b + 1;
                }
            }
            var mesh = new Mesh { name = "FxNitro", vertices = vertices, triangles = triangles };
            mesh.SetUVs(0, uvs);
            // the shader moves every vertex: room for the longest flame, whipped right over
            mesh.bounds = new Bounds(new Vector3(0f, 0f, 2.2f), new Vector3(3f, 3f, 5f));
            return mesh;
        }

        void DrawNitro(ExhaustFx fx, Vector3 mouth, Quaternion aim)
        {
            // the air going past the car carries the flame: straight back when driving straight, to the side in a slide
            Vector3 wind = Quaternion.Inverse(aim) * -car.Velocity;
            var bend = Vector2.ClampMagnitude(new Vector2(wind.x, wind.y) / NitroGasSpeed, 0.55f);
            nitroBlock ??= new MaterialPropertyBlock();
            nitroBlock.SetFloat(NitroStrengthId, nitroBurn);
            nitroBlock.SetFloat(NitroKickId, nitroKick * nitroKick);
            nitroBlock.SetVector(NitroBendId, bend);
            nitroBlock.SetFloat(NitroSeedId, fx.seed);
            // a long blue jet out of the pipe, not the anti-lag lick it was: the boost has to be seen from the chase camera
            nitroBlock.SetFloat(NitroLengthId, NitroLength);
            nitroBlock.SetFloat(NitroWidthId, NitroWidth);
            nitroBlock.SetFloat(NitroBrightnessId, NitroBrightness);
            Graphics.DrawMesh(nitroMesh, Matrix4x4.TRS(mouth, aim, Vector3.one * fx.size), nitroMaterial, gameObject.layer, null, 0, nitroBlock,
                UnityEngine.Rendering.ShadowCastingMode.Off, false);
        }

        // the tail pipe mouths of the models that do not mark their own (CarVisuals.ExhaustMouths; new cars do), as normalised
        // positions in each fitted model's bounds (left/right, bottom/top, rear/front); several for twin pipes
        static readonly Dictionary<string, Vector3[]> ExhaustLocations = new()
        {
            ["sedan"] = new[] { new Vector3(.28f,.17f,0f) },
            ["sedan-sports"] = new[] { new Vector3(.32f,.185f,0f), new Vector3(.265f,.185f,0f) }, // twin pipes, both on the left
            ["hatchback-sports"] = new[] { new Vector3(.30f,.17f,0f), new Vector3(.70f,.17f,0f) },
            ["race"] = new[] { new Vector3(.50f,.47f,0f) }, // the tail pipe over the gearbox, under the rear wing
            ["race-future"] = new[] { new Vector3(.32f,.35f,0f), new Vector3(.68f,.35f,0f) }, // the two thruster nozzles in the diffuser
            ["suv"] = new[] { new Vector3(.28f,.15f,0f) },
            ["truck"] = new[] { new Vector3(.25f,.16f,0f) },
            ["van"] = new[] { new Vector3(.28f,.14f,0f) },
            ["fiat-126p-mavi"] = new[] { new Vector3(.715f,.17f,0f) },
            ["dodge-charger-1969"] = new[] { new Vector3(.23f,.25f,0f), new Vector3(.77f,.25f,0f) }, // high in the rear valance
            ["mercedes-w124"] = new[] { new Vector3(.235f,.18f,0f) }, // between the twin pipes
            ["lada-niva"] = new[] { new Vector3(.75f,.22f,0f) },
            ["lamborghini-countach"] = new[] { new Vector3(.32f,.20f,0f), new Vector3(.68f,.20f,0f) },
            ["lancia-delta-integrale"] = new[] { new Vector3(.83f,.17f,0f) },
            ["mitsubishi-l300"] = new[] { new Vector3(.765f,.16f,0f) },
            ["porsche-911"] = new[] { new Vector3(.75f,.21f,0f) },
        };

        void BuildExhausts(Transform body)
        {
            var visuals = GetComponent<CarVisuals>();
            string modelName = visuals && visuals.Library && visuals.Library.Count > 0 && visuals.Library[visuals.Model].model
                ? visuals.Library[visuals.Model].model.name : "";
            electricExhaust = visuals && visuals.Library && visuals.Library.Count > 0 && visuals.Library[visuals.Model].tuning != null
                && visuals.Library[visuals.Model].tuning.engineSound == EngineSound.Electric;
            // measure the source model in its fitted pose: skinned-renderer bounds can be empty or stale before Unity evaluates the bones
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
            // the pipes ride the body: it squats under boost and rolls in bends (CarController's lean), and the flame follows it
            // (UpdateExhausts) without becoming one of the body's renderers
            Matrix4x4 rest = entry != null && entry.model
                ? Matrix4x4.TRS(entry.localPosition, entry.localRotation, Vector3.one * entry.scale)
                : Matrix4x4.TRS(body.localPosition, body.localRotation, body.localScale);
            Matrix4x4 toBody = rest.inverse;
            Quaternion turn = Quaternion.Inverse(rest.rotation);
            var spots = new List<(Vector3 at, Vector3 way, float size)>();
            // the model, or the exhaust part on it, says where its pipes end
            foreach (var mouth in CarVisuals.ExhaustMouths(body))
            {
                Vector3 way = mouth.radius > 0f ? (rest.rotation * mouth.way).normalized : Vector3.back;
                spots.Add((rest.MultiplyPoint3x4(mouth.at) + way * .03f, way, mouth.radius > 0f ? Mathf.Clamp(mouth.radius / OrdinaryPipe, .7f, 1.6f) : 1f));
            }
            if (spots.Count == 0)
                foreach (var location in locations)
                    spots.Add((found ? new Vector3(Mathf.Lerp(min.x, max.x, location.x), Mathf.Lerp(min.y, max.y, location.y),
                        Mathf.Lerp(min.z, max.z, location.z) - (location.z == 0f ? .03f : 0f)) : new Vector3(0f, .6f, -1.85f), Vector3.back, 1f));
            foreach (var (p, way, pipeSize) in spots)
            {
                var fx = new ExhaustFx { size = pipeSize };
                fx.flame = CreateSystem("BoostFlame", glowMaterial, transform, p);
                ConfigureFlame(fx.flame);
                if (FxLibrary.Dress(fx.flame, FxKind.Fire, .25f) && NitroReady())
                {
                    // the drawn flame is the nitro; the particles are the orange licks torn off its tip, sparks and the glare in the pipe
                    RichFlame(fx.flame);
                    NitroLicks(fx.flame);
                    fx.nitro = true;
                    fx.seed = exhausts.Count * 3.7f + Random.value * 10f;
                    fx.sparks = CreateSystem("BoostSparks", glowMaterial, transform, p);
                    fx.sparks.transform.localRotation = fx.flame.transform.localRotation;
                    if (FxLibrary.Dress(fx.sparks, FxKind.Spark)) NitroSparks(fx.sparks);
                    else
                    {
                        Destroy(fx.sparks.gameObject);
                        fx.sparks = null;
                    }
                    fx.glow = CreateSystem("BoostGlow", glowMaterial, transform, p);
                    if (FxLibrary.Dress(fx.glow, FxKind.Flare)) NitroGlow(fx.glow);
                    else
                    {
                        Destroy(fx.glow.gameObject);
                        fx.glow = null;
                    }
                }
                else if (FxLibrary.Instance && FxLibrary.Instance.Get(FxKind.Fire))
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
                fx.at = toBody.MultiplyPoint3x4(p);
                fx.facing = turn * Quaternion.LookRotation(way, Mathf.Abs(way.y) > .9f ? Vector3.forward : Vector3.up);
                foreach (var system in new[] { fx.flame, fx.core, fx.idle, fx.sparks, fx.glow })
                {
                    if (!system) continue;
                    var main = system.main;
                    main.scalingMode = ParticleSystemScalingMode.Local;
                    system.transform.localScale = Vector3.one * pipeSize;
                    var emission = system.emission;
                    emission.rateOverTimeMultiplier *= Share(spots.Count);
                }
                exhausts.Add(fx);
            }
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

        // outer flame tongue: orange, flickering, narrow at the pipe, only a little longer than the bumper is deep (anti-lag, not a jet)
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
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 4f;
            noise.scrollSpeed = 2f;
        }

        // with the drawn nitro flame: fewer and further out, where the flame tears into tongues
        static void NitroLicks(ParticleSystem system)
        {
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.07f, 0.13f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
            var emission = system.emission;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(45f, 60f);
            var shape = system.shape;
            shape.position = new Vector3(0f, 0f, 0.55f);
            var colour = system.colorOverLifetime;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.7f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.4f, 0.12f), 0.5f), new GradientColorKey(new Color(0.55f, 0.12f, 0.04f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f, 0.25f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
        }

        // bits of burning carbon spat out of the pipe and left behind on the road
        static void NitroSparks(ParticleSystem system)
        {
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.5f), new Color(1f, 0.5f, 0.15f));
            main.gravityModifier = 0.7f;
            main.maxParticles = 60;
            var emission = system.emission;
            emission.enabled = false;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(22f, 34f);
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 11f;
            shape.radius = 0.03f;
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.5f, 0.2f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            system.Play();
        }

        // the glare in the pipe's mouth: what a flame pointing at the camera looks like from behind
        static void NitroGlow(ParticleSystem system)
        {
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 0.05f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.48f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.75f, 1f, 0.55f), new Color(0.8f, 0.9f, 1f, 0.7f));
            main.maxParticles = 12;
            var emission = system.emission;
            emission.enabled = false;
            emission.rateOverTime = 45f;
            system.Play();
        }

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

        // a drift's smoke: low enough for the chase camera to see over; EmitSmoke sets each puff, a slide's dust reuses it
        void DriftSmoke(ParticleSystem system)
        {
            smokeIsRich = true;
            // far ones first: lit smoke drawn out of order shows its cards
            system.GetComponent<ParticleSystemRenderer>().sortMode = ParticleSystemSortMode.Distance;
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 3.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.05f, 1.45f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(SmokeWhite, SmokeGrey);
            main.gravityModifier = -0.03f;
            // about 55 alive off two tyres in a full drift; four tyres on sand twice that
            main.maxParticles = 380;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = false;
            // bursts out to full size in the first tenth of its life, then keeps spreading; born big enough to touch the
            // puff before it, so the trail leaves the tyre whole rather than in beads
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.72f, 0f, 3.5f), new Keyframe(0.12f, 1f, 2.6f, 2.6f),
                new Keyframe(0.45f, 1.7f, 1.6f, 1.6f), new Keyframe(1f, 2.5f, 1.3f, 0f)));
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            // the air takes its speed: half gone in a quarter of a second, so it hangs where it was made
            var limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 1000f;
            limit.dampen = 0f;
            limit.drag = 2.6f;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;
            var noise = system.noise;
            noise.enabled = true;
            noise.separateAxes = true;
            noise.strengthX = 0.35f;
            noise.strengthY = 0.15f;
            noise.strengthZ = 0.35f;
            noise.frequency = 0.3f;
            noise.scrollSpeed = 0.2f;
            noise.octaveCount = 1;
            noise.quality = ParticleSystemNoiseQuality.Medium; // 2D noise: the slow curl reads the same, at a third of the cost
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.25f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(0.8f, 0.5f),
                    new GradientAlphaKey(0.4f, 0.85f), new GradientAlphaKey(0f, 1f) });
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

        static Material sprayShared;

        // water's own look (CarParty/Fx Water Spray: a torn sheet and droplets, lit), one for every car
        static Material SprayMaterial()
        {
            if (sprayShared) return sprayShared;
            var shader = Shader.Find("CarParty/Fx Water Spray");
            if (!shader || !shader.isSupported) return null;
            sprayShared = new Material(shader) { name = "WaterSpray", hideFlags = HideFlags.DontSave };
            return sprayShared;
        }

        static readonly int CameraVelocityId = Shader.PropertyToID("_FxCameraVelocity");
        static Vector3 eyeWas, eyeVelocity;
        static int eyeFrame = -1;

        // how the picture moves, for the spray's shader: once a frame, whichever car comes first. A cut to another view is no movement
        static void WatchCamera()
        {
            if (eyeFrame == Time.frameCount) return;
            bool next = eyeFrame == Time.frameCount - 1;
            eyeFrame = Time.frameCount;
            var eye = Camera.main;
            if (!eye || Time.deltaTime <= 0f) return;
            Vector3 at = eye.transform.position, step = (at - eyeWas) / Time.deltaTime;
            eyeWas = at;
            if (!next || step.sqrMagnitude > 120f * 120f) return;
            eyeVelocity = Vector3.Lerp(eyeVelocity, step, 1f - Mathf.Exp(-Time.deltaTime * 14f));
            Shader.SetGlobalVector(CameraVelocityId, eyeVelocity);
        }

        static Material plumeShared;

        static Material PlumeMaterial()
        {
            if (plumeShared) return plumeShared;
            var strands = SprayMaterial();
            if (!strands) return null;
            plumeShared = new Material(strands) { name = "WaterPlume", hideFlags = HideFlags.DontSave };
            plumeShared.EnableKeyword("_PLUME");
            return plumeShared;
        }

        static void ConfigurePlume(ParticleSystem system)
        {
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            // under the strands and drops
            renderer.sortingFudge = 1f;
            renderer.SetActiveVertexStreams(SprayStreams);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.gravityModifier = 0.75f;
            main.maxParticles = 90;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f, 0f, 4f), new Keyframe(1f, 2.1f, 0.6f, 0f)));
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.7f, 0.7f);
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.75f, 0.55f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            system.Play();
        }

        static readonly List<ParticleSystemVertexStream> SprayStreams = new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX, ParticleSystemVertexStream.Center,
            ParticleSystemVertexStream.Velocity, ParticleSystemVertexStream.SizeX,
        };

        /// <summary>Has a system's particles drawn as strands of water, each lying along the way it is seen to go</summary>
        public static bool WearWater(ParticleSystem system)
        {
            var look = SprayMaterial();
            if (!look) return false;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = look;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.SetActiveVertexStreams(SprayStreams);
            var sheet = system.textureSheetAnimation;
            sheet.enabled = false;
            var turn = system.rotationOverLifetime;
            turn.enabled = false;
            return true;
        }

        static void ConfigureSpray(ParticleSystem system)
        {
            WearWater(system);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startColor = new Color(1f, 1f, 1f, 0.85f);
            main.gravityModifier = 1.3f;
            main.maxParticles = 300;
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.6f));
            var color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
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

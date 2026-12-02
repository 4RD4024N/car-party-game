using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Controls;
using CarParty.Core;
using CarParty.Fx;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CarParty.Impact
{
    /// <summary>
    /// A car scraping along something (docs/IMPACT_PLAN.md sections 5 and 7): a lasting contact sliding at 3 m/s or more.
    /// A state, not an event: where the car is simulated it is worked out from its contacts (<see cref="Report"/>) and
    /// sent as one byte (<see cref="Packed"/>); every machine then draws it itself, all of it scaled by the scrape's
    /// <see cref="Heat"/> (how fast it slides and how hard it presses):
    /// <list type="bullet">
    /// <item>the spray (<see cref="FxBursts.Scrape"/>): sparks dragged along and left behind, a glowing core, embers,
    /// paint flakes, dust and grit by the material;</item>
    /// <item>a flickering light at the contact, and a scuff projected onto the wall (in the car's paint, a decal: see
    /// <see cref="ScuffDecals"/>) that fades;</item>
    /// <item>the sound: two loops (a slow, chattering band and a fast, dense one) crossfaded by the speed, with a
    /// random flutter and little ticks of burrs catching; the four nearest scrapes heard at most;</item>
    /// <item>a fine rumble in the driver's hands.</item>
    /// </list>
    /// </summary>
    [DisallowMultipleComponent]
    public class CarScrape : MonoBehaviour
    {
        /// <summary>Speed along the contact (m/s) at which a contact becomes a scrape, and below which it stops being one.</summary>
        public const float StartSpeed = 3f, KeepSpeed = 2f;
        /// <summary>Slide speed (m/s) at which a scrape is as hot as it gets (pressed normally).</summary>
        public const float FullSpeed = 26f;
        /// <summary>Seconds without a scraping contact before the scrape is over.</summary>
        public const float Linger = 0.1f;
        /// <summary>Scrapes heard at once, across all cars.</summary>
        public const int MaxVoices = 4;
        /// <summary>The most scratch hits a second a scrape gives the body (CarDamage; drawn once scratches are, CH-02).</summary>
        public const float ScratchesPerSecond = 4f;
        /// <summary>Metres between the scuff's stamps along the wall (<see cref="ScuffDecals"/>).</summary>
        public const float ScuffSpacing = 0.3f;

        CarController car;
        CarDamage damage;
        CarVisuals visuals;
        bool remote;

        // The state: level 0 (none) .. 3, what is scraped, on which side.
        public int Level { get; private set; }
        public ImpactSurface Surface { get; private set; }
        public ImpactZone Zone { get; private set; }
        public bool Active => Level > 0;
        /// <summary>0..1: how hot the scrape is (speed along the contact, and how hard it presses where that is known).</summary>
        public float Heat { get; private set; }

        // Where simulated: the contact (in the car's space), its speed along, how hard it presses (in g).
        Vector3 localPoint, localNormal;
        float slide, press;
        float lastContact = -10f;
        // This step's strongest scraping contact (OnCollisionStay may report several).
        bool candidate;
        Vector3 candidatePoint, candidateNormal;
        float candidateSlide, candidatePress;
        ImpactSurface candidateSurface;

        FxBursts.ScrapeDebt debt;
        float nextScratch, nextTick, heatSmooth;
        // The sound, the light and the scuff live on their own object (never on the car's transform).
        GameObject rig;
        AudioSource slowLoop, fastLoop;
        Light glow;
        // The scuff being laid: the last stamp's place on the wall (a chain of stamps; broken by a gap or a corner).
        bool scuffChain;
        Vector3 scuffPoint, scuffNormal;
        Collider scuffCollider;
        ScuffDecals.Chain scuffStroke;
        static readonly RaycastHit[] WallHits = new RaycastHit[8];
        float loopVolume;
        bool audible;
        float flutterSeed; // each car's own flutter

        static readonly List<CarScrape> all = new();
        static int rankedFrame = -1;

        /// <summary>Raised on every machine up to <see cref="ScratchesPerSecond"/> times a second while scraping.</summary>
        public event ImpactHandler Scratched;

        /// <summary><paramref name="car"/>'s scrape (added the first time).</summary>
        public static CarScrape On(CarController car)
        {
            if (!car) return null;
            return car.TryGetComponent(out CarScrape scrape) ? scrape : car.gameObject.AddComponent<CarScrape>();
        }

        void Awake()
        {
            car = GetComponent<CarController>();
            flutterSeed = Random.Range(0f, 100f);
        }
        void OnEnable() => all.Add(this);

        void OnDisable()
        {
            all.Remove(this);
            Level = 0;
            Heat = 0f;
            if (slowLoop) slowLoop.Stop();
            if (fastLoop) fastLoop.Stop();
            if (glow) glow.enabled = false;
            scuffChain = false;
        }

        void OnDestroy()
        {
            if (rig) Destroy(rig);
        }

        // ================= Where simulated =================

        /// <summary>A lasting contact of the simulated car (its OnCollisionStay).</summary>
        public void Report(Collision collision)
        {
            remote = false;
            int count = collision.contactCount;
            if (count == 0) return;
            // The deepest contact: a real point on the surface (an average of several, on two faces of a corner, would
            // lie in the air between them).
            Vector3 point = Vector3.zero, normal = Vector3.zero;
            float deepest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var contact = collision.GetContact(i);
                if (contact.separation >= deepest) continue;
                deepest = contact.separation;
                point = contact.point;
                normal = contact.normal;
            }
            if (normal.sqrMagnitude < 1e-6f) return;
            normal.Normalize();
            // The road under an upright car is the ground, not a scrape (the wheels hold it).
            if (Vector3.Dot(normal, Vector3.up) > 0.7f && Vector3.Dot(transform.up, Vector3.up) > 0.3f) return;
            // The face really touched (a deep contact reports the car's own face; see ImpactEvent.SurfaceNormal).
            normal = ImpactEvent.SurfaceNormal(collision.collider, point, normal);
            float along = ImpactEvent.SlideOf(collision.relativeVelocity, normal);
            if (!float.IsFinite(along) || along < KeepSpeed || along <= candidateSlide) return;
            candidate = true;
            candidatePoint = point;
            candidateNormal = normal;
            candidateSlide = along;
            // How hard it presses: the contact's push this step, in g of the car's weight.
            float mass = car && car.Body ? Mathf.Max(1f, car.Body.mass) : 1000f;
            float g = collision.impulse.magnitude / (Mathf.Max(1e-4f, Time.fixedDeltaTime) * mass * 9.81f);
            candidatePress = float.IsFinite(g) ? g : 0f;
            candidateSurface = ImpactSurfaces.Of(collision);
        }

        void FixedUpdate()
        {
            if (remote || !car || !car.Simulate) return;
            float now = Time.time;
            // A still car never scrapes (pressed against a wall it is only leaning).
            bool moving = car.Velocity.sqrMagnitude > KeepSpeed * KeepSpeed;
            if (candidate && moving && candidateSlide >= (Active ? KeepSpeed : StartSpeed))
            {
                lastContact = now;
                localPoint = transform.InverseTransformPoint(candidatePoint);
                localNormal = transform.InverseTransformDirection(candidateNormal);
                slide = candidateSlide;
                press = Mathf.Lerp(press, candidatePress, 0.3f);
                Surface = candidateSurface;
                Zone = ImpactEvent.ZoneOf(car, candidatePoint, candidateNormal);
                Heat = HeatOf(slide, press);
                Level = LevelOf(Heat);
            }
            else if (now - lastContact > Linger)
            {
                Level = 0;
                Heat = 0f;
                press = 0f;
            }
            candidate = false;
            candidateSlide = 0f;
        }

        /// <summary>
        /// 0..1: a scrape at <paramref name="speed"/> m/s along, pressed with <paramref name="pressG"/> g (0 for not
        /// known: as if leaning normally). Mostly the speed; a hard press makes it hotter, a light brush cooler.
        /// </summary>
        public static float HeatOf(float speed, float pressG = 0f)
        {
            float s = Mathf.InverseLerp(StartSpeed * 0.7f, FullSpeed, speed);
            float p = pressG > 0f ? Mathf.Lerp(0.7f, 1.25f, Mathf.InverseLerp(0.05f, 1.5f, pressG)) : 1f;
            return Mathf.Clamp01(s * p);
        }

        /// <summary>The level (1..3) a scrape of <paramref name="heat"/> is sent as.</summary>
        public static int LevelOf(float heat) => heat < 0.33f ? 1 : heat < 0.66f ? 2 : 3;

        // ================= Over the network =================

        /// <summary>The state in one byte: level (2 bits), material (3 bits), side (3 bits). 0: not scraping.</summary>
        public byte Packed => Level <= 0 ? (byte)0 : Pack(Level, Surface, Zone);

        public static byte Pack(int level, ImpactSurface surface, ImpactZone zone) =>
            (byte)(Mathf.Clamp(level, 0, 3) | ((int)surface & 7) << 2 | ((int)zone & 7) << 5);

        /// <summary>Unpacks a state byte; false (not scraping) for 0 or a side this build does not know.</summary>
        public static bool Unpack(byte packed, out int level, out ImpactSurface surface, out ImpactZone zone)
        {
            level = packed & 3;
            surface = (ImpactSurface)((packed >> 2) & 7);
            int z = packed >> 5;
            zone = z <= (int)ImpactZone.Under ? (ImpactZone)z : ImpactZone.Front;
            return level > 0 && z <= (int)ImpactZone.Under;
        }

        /// <summary>A proxy: the state its owner sent.</summary>
        public void SetRemote(byte packed)
        {
            remote = true;
            if (Unpack(packed, out int level, out var surface, out var zone))
            {
                Level = level;
                Surface = surface;
                Zone = zone;
            }
            else Level = 0;
        }

        // ================= Every machine: what it looks, sounds and feels like =================

        void Update()
        {
            RankVoices();
            float dt = Time.deltaTime;
            bool on = Active && car && car.IsInWorld;
            Vector3 point = default, normal = Vector3.up;
            float speed = 0f;
            if (on)
            {
                GetContact(out point, out normal, out speed);
                // A proxy knows its level and its speed, not how hard it presses: the hotter of the two.
                if (remote) Heat = Mathf.Max(HeatOf(speed), (Level - 1) / 3f + 0.1f);
            }
            heatSmooth = Mathf.MoveTowards(heatSmooth, on ? Heat : 0f, dt * 6f);

            if (on)
            {
                if (!visuals) visuals = GetComponent<CarVisuals>();
                var paint = visuals ? visuals.Color : Color.grey;
                FxBursts.Scrape(point, normal, car.Velocity, Surface, Zone == ImpactZone.Roof, heatSmooth, dt, paint, ref debt);

                if (Time.time >= nextScratch)
                {
                    nextScratch = Time.time + 1f / ScratchesPerSecond;
                    var e = new ImpactEvent
                    {
                        point = point, normal = normal, speed = 1.5f, slide = speed, equivalent = 1.5f,
                        surface = Surface, other = ImpactOther.World, zone = Zone,
                    };
                    if (damage || TryGetComponent(out damage)) damage.Hit(e);
                    Scratched?.Invoke(e);
                }
                if (IsLocalCar()) Rumble.Hold(0.1f + 0.4f * heatSmooth, 0.05f + 0.25f * heatSmooth * heatSmooth);
            }
            else debt = default;
            UpdateRig(on, point, normal, speed, dt);
        }

        /// <summary>Spark-like particles a second at <paramref name="heat"/> (0: none for this material): for checks and tuning.</summary>
        public static float EmitRate(ImpactSurface surface, ImpactZone zone, float heat)
        {
            if (heat <= 0f) return 0f;
            float h = Mathf.Clamp01(heat);
            if (zone == ImpactZone.Roof) return (40f + 260f * h) * 1.3f;
            return surface switch
            {
                ImpactSurface.MetalCar or ImpactSurface.MetalBarrier => 40f + 260f * h,
                ImpactSurface.Concrete => 15f + 90f * h,
                _ => 0f,
            };
        }

        /// <summary>The scrape's loops (metal, stone or the roof); none for the soft things.</summary>
        public static bool SoundOf(ImpactSurface surface, ImpactZone zone, out ScrapeSound sound)
        {
            sound = ScrapeSound.Concrete;
            if (zone == ImpactZone.Roof) { sound = ScrapeSound.Roof; return true; }
            switch (surface)
            {
                case ImpactSurface.MetalCar:
                case ImpactSurface.MetalBarrier: sound = ScrapeSound.Metal; return true;
                case ImpactSurface.Concrete:
                case ImpactSurface.Wood: sound = ScrapeSound.Concrete; return true;
                default: return false;
            }
        }

        /// <summary>The scrape's slow-band clip (null: silent material).</summary>
        public static AudioClip ClipOf(ImpactSurface surface, ImpactZone zone) =>
            SoundOf(surface, zone, out var sound) ? SoundBank.ScrapeClip(sound, false) : null;

        void GetContact(out Vector3 point, out Vector3 normal, out float speed)
        {
            if (!remote)
            {
                point = transform.TransformPoint(localPoint);
                normal = transform.TransformDirection(localNormal);
                speed = slide;
                return;
            }
            // A proxy knows only the side: the middle of that face of the body, low on the sides; the speed from the car's.
            var (center, half, rotation) = car.BodyBox();
            Vector3 local = Zone switch
            {
                ImpactZone.Front => new Vector3(0f, -0.3f * half.y, half.z),
                ImpactZone.Rear => new Vector3(0f, -0.3f * half.y, -half.z),
                ImpactZone.Left => new Vector3(-half.x, -0.3f * half.y, 0f),
                ImpactZone.Right => new Vector3(half.x, -0.3f * half.y, 0f),
                ImpactZone.Roof => new Vector3(0f, half.y, 0f),
                _ => new Vector3(0f, -half.y, 0f),
            };
            Vector3 inward = Zone switch
            {
                ImpactZone.Front => Vector3.back,
                ImpactZone.Rear => Vector3.forward,
                ImpactZone.Left => Vector3.right,
                ImpactZone.Right => Vector3.left,
                ImpactZone.Roof => Vector3.down,
                _ => Vector3.up,
            };
            point = center + rotation * local;
            normal = rotation * inward;
            speed = Mathf.Max(StartSpeed, Vector3.ProjectOnPlane(car.Velocity, normal).magnitude);
        }

        bool IsLocalCar()
        {
            var local = Players.NetworkPlayer.Local;
            return local ? local.Car == car : car.Simulate;
        }

        // ---- The sound, the light and the scuff ----

        void UpdateRig(bool on, Vector3 point, Vector3 normal, float speed, float dt)
        {
            bool sounding = on && SoundOf(Surface, Zone, out var sound) && audible;
            float target = 0f;
            float t = Mathf.InverseLerp(StartSpeed, FullSpeed, speed);
            if (sounding) target = Mathf.Lerp(0.3f, 0.95f, heatSmooth) * (Surface == ImpactSurface.Wood && Zone != ImpactZone.Roof ? 0.6f : 1f);
            // In fast (80 ms), out a little slower (150 ms): no clicks.
            loopVolume = Mathf.MoveTowards(loopVolume, target, (target > loopVolume ? 1f / 0.08f : 1f / 0.15f) * dt);
            bool scuffing = on && Zone != ImpactZone.Roof && Surface != ImpactSurface.MetalCar && Surface != ImpactSurface.Soft
                            && Surface != ImpactSurface.Glass;
            bool glowing = on && audible && heatSmooth > 0.15f
                           && (Zone == ImpactZone.Roof || Surface == ImpactSurface.MetalCar || Surface == ImpactSurface.MetalBarrier
                               || (Surface == ImpactSurface.Concrete && heatSmooth > 0.4f));
            if (loopVolume <= 0.001f && !scuffing && !glowing && !rig) return;
            EnsureRig();
            if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
            if (on) rig.transform.SetPositionAndRotation(point + normal * 0.03f, Quaternion.LookRotation(normal, Vector3.up));

            // Two bands: the slow, chattering one under the fast, dense one that comes in with speed.
            if (loopVolume > 0.001f && SoundOf(Surface, Zone, out sound))
            {
                float fast = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 18f, speed));
                float flutter = 0.8f + 0.2f * Mathf.PerlinNoise(Time.time * 11f, flutterSeed);
                // Kept low (a heavy body grinding, not a rasp): rising only a little with speed.
                float pitch = Mathf.Lerp(0.75f, 0.95f, t) * (1f + 0.04f * (Mathf.PerlinNoise(Time.time * 3f, 0.5f) - 0.5f));
                float master = loopVolume * flutter * GameSettings.EffectsVolume;
                Drive(slowLoop, SoundBank.ScrapeClip(sound, false), master * (1f - 0.85f * fast), pitch);
                Drive(fastLoop, SoundBank.ScrapeClip(sound, true), master * fast, pitch);
                // Burrs catching: little ticks, more of them the faster (metal and stone).
                if (sounding && sound != ScrapeSound.Roof && Time.time >= nextTick)
                {
                    nextTick = Time.time + 1f / (2f + 12f * heatSmooth) * Random.Range(0.5f, 1.5f);
                    OneShotPool.Play(SoundBank.ScrapeTick(Random.Range(0, SoundBank.ImpactVariants)), point,
                        Random.Range(0.12f, 0.3f) * (0.4f + 0.6f * heatSmooth), Random.Range(0.8f, 1.05f), far: 40f);
                }
            }
            else
            {
                if (slowLoop.isPlaying) slowLoop.Stop();
                if (fastLoop.isPlaying) fastLoop.Stop();
            }

            // The light at the contact: the sparks' glow on the car and the wall, flickering.
            glow.enabled = glowing;
            if (glowing)
            {
                glow.intensity = (0.8f + 2.4f * heatSmooth) * Random.Range(0.6f, 1.2f);
                glow.range = 2.5f + 3f * heatSmooth;
            }

            // The scuff: a mark along the wall in the car's paint, wider the harder, projected onto the wall itself.
            if (scuffing) LayScuff(point, normal);
            else scuffChain = false;
        }

        /// <summary>
        /// Finds the wall at the contact (a ray from the car's side into it: never the car itself, nor another car) and,
        /// every <see cref="ScuffSpacing"/> along it, stamps a streak from the last stamp to here. A gap, a corner or
        /// another object starts a new chain; a wall no longer touching (the car pulling away) ends it.
        /// </summary>
        void LayScuff(Vector3 point, Vector3 normal)
        {
            if (!FindWall(point, normal, out var hit))
            {
                scuffChain = false;
                return;
            }
            bool continues = scuffChain && hit.collider == scuffCollider
                             && (hit.point - scuffPoint).sqrMagnitude < 1.2f * 1.2f
                             && Vector3.Dot(hit.normal, scuffNormal) > 0.8f;
            if (!continues)
            {
                scuffChain = true;
                scuffStroke = ScuffDecals.NewChain();
                scuffPoint = hit.point;
                scuffNormal = hit.normal;
                scuffCollider = hit.collider;
                return;
            }
            if ((hit.point - scuffPoint).sqrMagnitude < ScuffSpacing * ScuffSpacing) return;
            if (!visuals) visuals = GetComponent<CarVisuals>();
            var paint = visuals ? visuals.Color : Color.grey;
            // The decal's breadth: the stroke inside it swells and thins on its own.
            float width = 0.14f + 0.3f * heatSmooth;
            ScuffDecals.Stamp(ref scuffStroke, scuffPoint, hit.point, (scuffNormal + hit.normal).normalized, width, paint,
                AttachOf(hit.collider));
            scuffPoint = hit.point;
            scuffNormal = hit.normal;
        }

        /// <summary>The wall behind <paramref name="point"/> (on the car's side, <paramref name="normal"/> out of the
        /// wall), if it is really there: within reach of the contact and facing the car.</summary>
        bool FindWall(Vector3 point, Vector3 normal, out RaycastHit wall)
        {
            const float back = 0.6f;
            // A proxy's contact is a guess at its body's side: the wall may be a little further off.
            float reach = remote ? 0.4f : 0.2f;
            wall = default;
            int count = Physics.RaycastNonAlloc(point + normal * back, -normal, WallHits, back + reach,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var hit = WallHits[i];
                var body = hit.collider.attachedRigidbody;
                if (hit.collider.transform.IsChildOf(transform) || (car && body == car.Body)) continue;
                if (body && (body.GetComponent<CarController>() || body.GetComponent<Modes.TrafficCar>())) continue;
                if (Vector3.Dot(hit.normal, normal) < 0.3f || hit.distance >= best) continue;
                best = hit.distance;
                wall = hit;
            }
            return best < float.MaxValue;
        }

        // What a mark sticks to: a moving body or an animated part carries it along; the still world keeps it.
        static Transform AttachOf(Collider collider)
        {
            if (collider.attachedRigidbody) return collider.attachedRigidbody.transform;
            return collider.gameObject.isStatic ? null : collider.transform;
        }

        static void Drive(AudioSource source, AudioClip clip, float volume, float pitch)
        {
            if (volume <= 0.001f)
            {
                if (source.isPlaying) source.Stop();
                return;
            }
            if (source.clip != clip)
            {
                source.clip = clip;
                source.time = Random.Range(0f, clip.length * 0.9f); // two cars never in step
            }
            if (!source.isPlaying) source.Play();
            source.volume = volume;
            source.pitch = pitch;
        }

        void EnsureRig()
        {
            if (rig) return;
            rig = new GameObject("Scrape_" + name);
            slowLoop = MakeLoop();
            fastLoop = MakeLoop();
            var lightObject = new GameObject("Glow");
            lightObject.transform.SetParent(rig.transform, false);
            lightObject.transform.localPosition = Vector3.forward * 0.3f; // a little off the wall, towards the car
            glow = lightObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.shadows = LightShadows.None;
            glow.color = new Color(1f, 0.68f, 0.35f);
            glow.enabled = false;

            AudioSource MakeLoop()
            {
                var source = rig.AddComponent<AudioSource>();
                SoundBank.Configure3D(source);
                source.loop = true;
                source.maxDistance = 60f;
                return source;
            }
        }

        /// <summary>
        /// Once a frame for all cars: the <see cref="MaxVoices"/> nearest scrapes are heard (and glow). Two cars scraping
        /// each other make one sound (the nearer).
        /// </summary>
        static void RankVoices()
        {
            if (rankedFrame == Time.frameCount) return;
            rankedFrame = Time.frameCount;
            var listener = Camera.main ? Camera.main.transform.position : Vector3.zero;
            Ranked.Clear();
            foreach (var s in all)
            {
                s.audible = false;
                if (!s.Active || !s.car) continue;
                Ranked.Add(s);
            }
            Ranked.Sort((a, b) => (a.transform.position - listener).sqrMagnitude.CompareTo((b.transform.position - listener).sqrMagnitude));
            int voices = 0;
            for (int i = 0; i < Ranked.Count && voices < MaxVoices; i++)
            {
                var s = Ranked[i];
                if (s.Surface == ImpactSurface.MetalCar && PairedWithNearer(s, i)) continue;
                s.audible = true;
                voices++;
            }
        }

        static readonly List<CarScrape> Ranked = new();

        // A car scraping another car that is already heard (nearer, so ranked before it): one sound for the two.
        static bool PairedWithNearer(CarScrape s, int index)
        {
            for (int j = 0; j < index; j++)
            {
                var o = Ranked[j];
                if (o.audible && o.Surface == ImpactSurface.MetalCar && (o.transform.position - s.transform.position).sqrMagnitude < 25f) return true;
            }
            return false;
        }

        /// <summary>Cars whose scrape is sounding now (for checks: at most <see cref="MaxVoices"/>).</summary>
        public static int VoicesPlaying()
        {
            int n = 0;
            foreach (var s in all)
                if ((s.slowLoop && s.slowLoop.isPlaying) || (s.fastLoop && s.fastLoop.isPlaying)) n++;
            return n;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            all.Clear();
            rankedFrame = -1;
        }
    }
}

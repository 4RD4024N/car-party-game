using System;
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
    /// sent as one byte (<see cref="Packed"/>); every machine then draws it itself - a stream of sparks off metal (and
    /// the roof on the road), dust off concrete, nothing off plastic or hay - with one looping grind per car, the four
    /// nearest heard at most, and a fine rumble in the driver's hands.
    /// </summary>
    [DisallowMultipleComponent]
    public class CarScrape : MonoBehaviour
    {
        /// <summary>Speed along the contact (m/s) at which a contact becomes a scrape, and below which it stops being one.</summary>
        public const float StartSpeed = 3f, KeepSpeed = 2f;
        /// <summary>Seconds without a scraping contact before the scrape is over.</summary>
        public const float Linger = 0.1f;
        /// <summary>Scrape sounds heard at once, across all cars.</summary>
        public const int MaxVoices = 4;
        /// <summary>The most scratch hits a second a scrape gives the body (CarDamage; drawn once scratches are, CH-02).</summary>
        public const float ScratchesPerSecond = 4f;

        CarController car;
        CarDamage damage;
        bool remote;

        // The state: level 0 (none) .. 3, what is scraped, on which side.
        public int Level { get; private set; }
        public ImpactSurface Surface { get; private set; }
        public ImpactZone Zone { get; private set; }
        public bool Active => Level > 0;

        // Where simulated: the contact (in the car's space) and its speed along.
        Vector3 localPoint, localNormal;
        float slide;
        float lastContact = -10f;
        // This step's strongest scraping contact (OnCollisionStay may report several).
        bool candidate;
        Vector3 candidatePoint, candidateNormal;
        float candidateSlide;
        ImpactSurface candidateSurface;

        float emitDebt, nextScratch;
        AudioSource loop;
        float loopVolume;
        bool audible;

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

        void Awake() => car = GetComponent<CarController>();
        void OnEnable() => all.Add(this);

        void OnDisable()
        {
            all.Remove(this);
            Level = 0;
            if (loop) loop.Stop();
        }

        // ================= Where simulated =================

        /// <summary>A lasting contact of the simulated car (its OnCollisionStay).</summary>
        public void Report(Collision collision)
        {
            remote = false;
            int count = collision.contactCount;
            if (count == 0) return;
            Vector3 point = Vector3.zero, normal = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                var contact = collision.GetContact(i);
                point += contact.point;
                normal += contact.normal;
            }
            point /= count;
            if (normal.sqrMagnitude < 1e-6f) return;
            normal.Normalize();
            // The road under an upright car is the ground, not a scrape (the wheels hold it).
            if (Vector3.Dot(normal, Vector3.up) > 0.7f && Vector3.Dot(transform.up, Vector3.up) > 0.3f) return;
            float along = ImpactEvent.SlideOf(collision.relativeVelocity, normal);
            if (!float.IsFinite(along) || along < KeepSpeed || along <= candidateSlide) return;
            candidate = true;
            candidatePoint = point;
            candidateNormal = normal;
            candidateSlide = along;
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
                Surface = candidateSurface;
                Zone = ImpactEvent.ZoneOf(car, candidatePoint, candidateNormal);
                Level = LevelOf(slide);
            }
            else if (now - lastContact > Linger) Level = 0;
            candidate = false;
            candidateSlide = 0f;
        }

        /// <summary>The level (1..3) of a scrape sliding at <paramref name="speed"/> m/s.</summary>
        public static int LevelOf(float speed) => speed < 8f ? 1 : speed < 16f ? 2 : 3;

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
            if (Active && car && car.IsInWorld)
            {
                GetContact(out Vector3 point, out Vector3 normal, out float speed);
                Vector3 along = Vector3.ProjectOnPlane(car.Velocity, normal);
                emitDebt += EmitRate(Surface, Zone, Level) * (GraphicsOptions.Effects.Value > 0f ? 1f : 0.5f) * dt;
                int amount = Mathf.FloorToInt(emitDebt);
                emitDebt -= amount;
                if (amount > 0) FxBursts.Scrape(point, normal, along, Zone == ImpactZone.Roof ? ImpactSurface.MetalBarrier : Surface, amount);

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
                if (IsLocalCar()) Rumble.Hold(0.12f + 0.12f * Level, 0.05f * Level);
            }
            else emitDebt = 0f;
            UpdateSound(dt);
        }

        /// <summary>Particles a second (at level 1..3): metal throws a stream, concrete less, the rest nothing.</summary>
        public static float EmitRate(ImpactSurface surface, ImpactZone zone, int level)
        {
            if (level <= 0) return 0f;
            if (zone == ImpactZone.Roof) return 40f + 25f * level; // the roof on the road: sparks all along
            return surface switch
            {
                ImpactSurface.MetalCar or ImpactSurface.MetalBarrier => 20f + 30f * level,
                ImpactSurface.Concrete => 10f + 15f * level,
                _ => 0f,
            };
        }

        /// <summary>The scrape's clip: metal on metal, a grind on concrete and wood, the roof's own; none for the soft things.</summary>
        public static AudioClip ClipOf(ImpactSurface surface, ImpactZone zone)
        {
            if (zone == ImpactZone.Roof) return SoundBank.ScrapeRoof;
            return surface switch
            {
                ImpactSurface.MetalCar or ImpactSurface.MetalBarrier => SoundBank.ScrapeMetal,
                ImpactSurface.Concrete or ImpactSurface.Wood => SoundBank.ScrapeGrind,
                _ => null,
            };
        }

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

        // ---- The sound: one loop per car, in 80 ms, out in 150 ms ----

        void UpdateSound(float dt)
        {
            var clip = Active ? ClipOf(Surface, Zone) : null;
            float target = 0f, pitch = 1f;
            if (clip && audible && car && car.IsInWorld)
            {
                GetContact(out _, out _, out float speed);
                float t = Mathf.InverseLerp(StartSpeed, 22f, speed);
                target = Mathf.Lerp(0.25f, 0.8f, t) * (Surface == ImpactSurface.Wood ? 0.6f : 1f);
                pitch = Mathf.Lerp(0.8f, 1.3f, t);
            }
            float rate = target > loopVolume ? 1f / 0.08f : 1f / 0.15f;
            loopVolume = Mathf.MoveTowards(loopVolume, target, rate * dt);
            if (loopVolume <= 0.001f)
            {
                if (loop && loop.isPlaying) loop.Stop();
                return;
            }
            if (!loop)
            {
                loop = gameObject.AddComponent<AudioSource>();
                SoundBank.Configure3D(loop);
                loop.loop = true;
                loop.maxDistance = 60f;
            }
            if (clip && loop.clip != clip)
            {
                loop.clip = clip;
                loop.Play();
            }
            if (!loop.isPlaying && loop.clip) loop.Play();
            // The source sits on the car itself (its transform IS the car's: never move it from here).
            loop.volume = loopVolume * GameSettings.EffectsVolume;
            loop.pitch = pitch;
        }

        /// <summary>
        /// Once a frame for all cars: the <see cref="MaxVoices"/> nearest scrapes are heard. Two cars scraping each other
        /// make one sound (the nearer).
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
                if (!s.Active || !s.car || ClipOf(s.Surface, s.Zone) == null) continue;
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

        /// <summary>Scrape sounds playing now (for checks: at most <see cref="MaxVoices"/>).</summary>
        public static int VoicesPlaying()
        {
            int n = 0;
            foreach (var s in all)
                if (s.loop && s.loop.isPlaying) n++;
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

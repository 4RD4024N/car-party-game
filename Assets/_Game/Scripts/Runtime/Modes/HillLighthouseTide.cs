using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Lighthouse hill map: a periodic wave and buoys push cars on the shelves, run from the server clock</summary>
    public class HillLighthouseTide : MonoBehaviour
    {
        public const float Period = 18f;
        public const float Warn = 2f;
        const float SweepSpeed = 10f;
        const float SinkTime = 1.2f;
        const float Push = 15f;
        const float WashBehind = 6.5f;
        const float WashAhead = 0.8f;
        const float BuoyRadius = 1.25f;
        const float BuoyLead = 1.8f;
        const float BuoyRest = 3f;

        [Header("The islet (world space)")]
        [SerializeField] Vector3 centre;
        [SerializeField] Vector3 along = Vector3.right;
        [SerializeField] Vector3 across = Vector3.forward;
        [Tooltip("Half the islet's length along its long axis (m): cars beyond are not pushed.")]
        [SerializeField] float halfLength = 37f;
        [Tooltip("How far out to each side the wave starts and ends (m from the long axis).")]
        [SerializeField] float sweep = 24f;
        [Tooltip("Cars more than this above the shelves (the plateau, the causeways' upper halves) are not pushed.")]
        [SerializeField] float pushTop = 1.1f;
        [Tooltip("The sea's surface, below the shelves (m).")]
        [SerializeField] float seaLevel = -1f;

        [Header("The causeways (HillLighthouse.py's RX0, RX1, RHW)")]
        [Tooltip("From / to how far along the islet the causeways run (m from the centre, each end alike), and their half width.")]
        [SerializeField] float rampTop = 10f, rampFoot = 19f, rampHalfWidth = 3.6f;

        [Header("Moving parts")]
        [SerializeField] Transform wave;
        [Tooltip("Where along the islet the wave strip's middle runs (m from the centre).")]
        [SerializeField] float waveAlong;
        [SerializeField] Transform[] buoys = new Transform[0];
        [Tooltip("Each buoy's lane: its distance along the islet (m from the centre).")]
        [SerializeField] float[] buoyLanes = new float[0];
        [Tooltip("Each lane's shelf: from (x, south lip) to (y, north lip), m across from the long axis.")]
        [SerializeField] Vector2[] laneShelves = new Vector2[0];
        [SerializeField] Transform lamp;
        [SerializeField] Transform[] gulls = new Transform[0];
        [SerializeField] Transform boat;

        static HillLighthouseTide live;

        public static bool OwnsArenaHazards => live && live.isActiveAndEnabled;

        /// <summary>Bots: where to drive to reach the plateau goal from the shelves; false: drive at the goal as is</summary>
        public static bool Route(Vector3 from, Vector3 goal, out Vector3 target, out float speed)
        {
            target = goal;
            speed = 14f;
            var t = live;
            if (!t || !t.isActiveAndEnabled || goal.y - t.centre.y < 1.2f) return false;
            Vector3 d = from - t.centre;
            float l = Vector3.Dot(d, t.along), x = Vector3.Dot(d, t.across);
            float far = Mathf.Abs(l), wide = Mathf.Abs(x), sign = x >= 0f ? 1f : -1f;
            Vector3 At(float along, float across, float up) => t.centre + t.along * along + t.across * across + Vector3.up * up;

            // wants its speed for the slope
            if (far >= t.rampTop - 1f && far <= t.rampFoot + 0.5f && wide < t.rampHalfWidth)
            {
                if (d.y > 1.6f && far < t.rampTop + 1f) return false;
                target = At((l >= 0f ? 1f : -1f) * (t.rampTop - 3f), 0f, 2f);
                speed = 13f;
                return true;
            }
            if (d.y > 1.6f) return false;

            if (l > t.rampFoot && wide <= (l - t.rampFoot) * 1.6f + 1f)
            {
                speed = 8f;
                target = wide > 1.2f && l > t.rampFoot + 1.2f
                    ? At(t.rampFoot + 0.2f, 0f, 0f)
                    : At(t.rampFoot - 2.5f, 0f, 0.5f);
                return true;
            }
            // out along the shelf to the funnel's wide part, slowing for the turn back
            if (l > t.rampTop + 1f)
            {
                speed = l > t.rampFoot - 2f ? 8f : 14f;
                target = At(t.rampFoot + 5.5f, sign * Mathf.Clamp(wide * 0.75f, t.rampHalfWidth + 2f, 7f), 0f);
                return true;
            }
            // points lie well ahead, none inside the car's turning circle (it would dither)
            target = l < -(t.rampTop + 1f)
                ? At(-8.5f, sign * 11.5f, 0f)
                : At(15f, sign * 9.5f, 0f);
            return true;
        }

        Quaternion waveRest, lampRest, boatRest;
        Vector3 waveScale, boatHome;
        Quaternion[] gullRest = new Quaternion[0];
        Vector3[] gullHome = new Vector3[0];
        Rigidbody[] buoyBodies = new Rigidbody[0];
        Quaternion[] buoyRest = new Quaternion[0];
        double playingSince = double.MaxValue;
        long soundedCycle = long.MinValue;

        public void Configure(Vector3 centre, Vector3 along, Vector3 across, float halfLength, float sweep, float seaLevel,
            Transform wave, Transform[] buoys, float[] buoyLanes, Vector2[] laneShelves, Transform lamp, Transform[] gulls, Transform boat)
        {
            this.centre = centre;
            this.along = along.normalized;
            this.across = across.normalized;
            this.halfLength = halfLength;
            this.sweep = sweep;
            this.seaLevel = seaLevel;
            this.wave = wave;
            waveAlong = wave ? Vector3.Dot(wave.position - centre, this.along) : 0f;
            this.buoys = buoys;
            this.buoyLanes = buoyLanes;
            this.laneShelves = laneShelves;
            this.lamp = lamp;
            this.gulls = gulls;
            this.boat = boat;
        }

        void Awake()
        {
            if (wave)
            {
                waveRest = wave.rotation;
                waveScale = wave.localScale;
                wave.gameObject.SetActive(false);
            }
            if (lamp) lampRest = lamp.rotation;
            if (boat)
            {
                boatRest = boat.rotation;
                boatHome = boat.position;
            }
            gullRest = new Quaternion[gulls.Length];
            gullHome = new Vector3[gulls.Length];
            for (int i = 0; i < gulls.Length; i++)
                if (gulls[i])
                {
                    gullRest[i] = gulls[i].rotation;
                    gullHome[i] = gulls[i].position;
                }
            buoyBodies = new Rigidbody[buoys.Length];
            buoyRest = new Quaternion[buoys.Length];
            for (int i = 0; i < buoys.Length; i++)
            {
                if (!buoys[i]) continue;
                buoyRest[i] = buoys[i].rotation;
                buoyBodies[i] = buoys[i].GetComponent<Rigidbody>();
                if (buoyBodies[i])
                {
                    buoyBodies[i].isKinematic = true;
                    buoyBodies[i].interpolation = RigidbodyInterpolation.Interpolate;
                }
            }
            foreach (var t in new[] { lamp, boat })
                if (t) Fx.SurfaceLibrary.AttachToObject(t.gameObject);
            foreach (var t in buoys)
                if (t) Fx.SurfaceLibrary.AttachToObject(t.gameObject);
            foreach (var t in gulls)
                if (t) Fx.SurfaceLibrary.AttachToObject(t.gameObject);
        }

        void OnEnable() => live = this;

        void OnDisable()
        {
            if (live == this) live = null;
        }

        static double Now(bool fixedStep)
        {
            var network = NetworkManager.Singleton;
            if (network && network.IsListening) return fixedStep ? network.ServerTime.FixedTime : network.ServerTime.Time;
            return fixedStep ? Time.fixedTimeAsDouble : Time.timeAsDouble;
        }

        static bool Playing
        {
            get
            {
                var gm = GameManager.Instance;
                return gm && gm.IsSpawned && gm.State == GameState.Playing;
            }
        }

        struct Phase
        {
            public long cycle;
            public float sign, front, rise, t;
            public bool on, washing;
        }

        Phase PhaseAt(double now)
        {
            var p = new Phase { cycle = (long)System.Math.Floor(now / Period) };
            p.t = (float)(now - p.cycle * (double)Period);
            p.sign = (p.cycle & 1) == 0 ? 1f : -1f;
            p.on = p.cycle * (double)Period >= playingSince - 0.25 && Playing;
            float crossing = 2f * sweep / SweepSpeed;
            if (p.t < Warn)
            {
                p.front = -sweep;
                p.rise = Mathf.SmoothStep(0.15f, 1f, p.t / Warn);
            }
            else if (p.t < Warn + crossing)
            {
                p.front = -sweep + (p.t - Warn) * SweepSpeed;
                p.rise = 1f;
                p.washing = true;
            }
            else
            {
                float s = (p.t - Warn - crossing) / SinkTime;
                p.front = sweep + s * 2f;
                p.rise = 1f - Mathf.Clamp01(s);
            }
            if (p.rise <= 0f) p.on = false;
            return p;
        }

        void TrackPlaying(double now)
        {
            if (!Playing) playingSince = double.MaxValue;
            else if (playingSince == double.MaxValue) playingSince = now;
        }

        void Update()
        {
            double now = Now(false);
            TrackPlaying(now);
            var phase = PhaseAt(now);

            if (wave)
            {
                bool show = phase.on;
                if (wave.gameObject.activeSelf != show) wave.gameObject.SetActive(show);
                if (show)
                {
                    float over = OverShelf(Mathf.Abs(phase.front));
                    float y = Mathf.Lerp(seaLevel - 0.05f, -0.25f, over) - (1f - phase.rise) * 0.8f;
                    wave.position = centre + along * waveAlong + across * (phase.front * phase.sign) + Vector3.up * y;
                    wave.rotation = phase.sign > 0f ? waveRest : Quaternion.AngleAxis(180f, Vector3.up) * waveRest;
                    var scale = waveScale;
                    scale.y *= Mathf.Max(0.05f, phase.rise);
                    wave.localScale = scale;
                }
                if (show && phase.cycle != soundedCycle)
                {
                    soundedCycle = phase.cycle;
                    SoundBank.PlayAt(SoundBank.Gust, centre - across * (sweep * phase.sign), 0.9f);
                }
            }

            float clock = (float)(now % 3600.0);
            if (lamp) lamp.rotation = Quaternion.AngleAxis(clock * 40f % 360f, Vector3.up) * lampRest;
            for (int i = 0; i < gulls.Length; i++)
            {
                if (!gulls[i]) continue;
                float dir = i % 2 == 0 ? 1f : -1.3f;
                gulls[i].rotation = Quaternion.AngleAxis(clock * 9f * dir % 360f, Vector3.up) * gullRest[i];
                gulls[i].position = gullHome[i] + Vector3.up * (0.6f * Mathf.Sin(clock * 0.5f + i * 1.7f));
            }
            if (boat)
            {
                boat.position = boatHome + Vector3.up * (0.22f * Mathf.Sin(clock * 0.8f));
                boat.rotation = Quaternion.AngleAxis(3f * Mathf.Sin(clock * 0.7f), along)
                                * Quaternion.AngleAxis(1.6f * Mathf.Sin(clock * 0.9f + 1f), across) * boatRest;
            }
        }

        // 1 well over the shelves, 0 out at sea
        float OverShelf(float acrossAbs) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(sweep - 9f, sweep - 4f, acrossAbs));

        void FixedUpdate()
        {
            double now = Now(true);
            var phase = PhaseAt(now);
            MoveBuoys(phase, (float)(now % 3600.0));
            if (!phase.on || !phase.washing) return;

            Vector3 push = across * (phase.sign * Push);
            foreach (var car in CarController.All)
            {
                if (!car || !car.Simulate || !car.IsInWorld || !car.Body) continue;
                Vector3 d = car.Body.position - centre;
                if (Mathf.Abs(Vector3.Dot(d, along)) > halfLength) continue;
                if (d.y > pushTop) continue;
                float behind = phase.front - Vector3.Dot(d, across) * phase.sign;
                if (behind < -WashAhead || behind > WashBehind) continue;
                float strength = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(behind / WashBehind));
                car.Body.AddForce(push * strength, ForceMode.Acceleration);
            }
        }

        void MoveBuoys(Phase phase, float clock)
        {
            for (int i = 0; i < buoys.Length; i++)
            {
                var buoy = buoys[i];
                if (!buoy) continue;
                float lane = i < buoyLanes.Length ? buoyLanes[i] : 0f;
                var shelf = i < laneShelves.Length ? laneShelves[i] : new Vector2(-sweep + 9f, sweep - 9f);

                // offshore on the far side when off, so it never jumps across the islet
                float a;
                float sign = phase.sign;
                if (!phase.on)
                {
                    sign = -phase.sign;
                    a = -(sweep + BuoyRest);
                }
                else if (phase.t < Warn) a = Mathf.Lerp(-(sweep + BuoyRest), -sweep + BuoyLead, Mathf.SmoothStep(0f, 1f, phase.t / Warn));
                else if (phase.washing) a = phase.front + BuoyLead;
                else a = Mathf.Lerp(sweep + BuoyLead, sweep + BuoyRest, 1f - phase.rise);

                float x = a * sign;
                float onShelf = Mathf.Min(Mathf.InverseLerp(shelf.x - 1.5f, shelf.x + 0.5f, x), Mathf.InverseLerp(shelf.y + 1.5f, shelf.y - 0.5f, x));
                onShelf = Mathf.SmoothStep(0f, 1f, onShelf);
                float bob = 0.12f * Mathf.Sin(clock * 1.3f + i * 2.1f) * (1f - onShelf);
                float y = Mathf.Lerp(seaLevel + 0.55f + bob, BuoyRadius + 0.02f, onShelf);
                Vector3 target = centre + along * lane + across * x + Vector3.up * y;
                Vector3 axis = Vector3.Cross(Vector3.up, across);
                var turn = Quaternion.AngleAxis(x / BuoyRadius * Mathf.Rad2Deg, axis)
                           * Quaternion.AngleAxis(6f * Mathf.Sin(clock * 0.9f + i) * (1f - onShelf), along)
                           * (i < buoyRest.Length ? buoyRest[i] : Quaternion.identity);

                var body = i < buoyBodies.Length ? buoyBodies[i] : null;
                if (body)
                {
                    // far off (round starting or ending mid-wave): put there, not swept through
                    if ((body.position - target).sqrMagnitude > 9f)
                    {
                        body.position = target;
                        body.rotation = turn;
                        buoy.SetPositionAndRotation(target, turn);
                    }
                    else
                    {
                        body.MovePosition(target);
                        body.MoveRotation(turn);
                    }
                }
                else buoy.SetPositionAndRotation(target, turn);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>PARK USTASI's ferry terminal (Map_Park_Ferry): clock-driven terminal tractors between the quay's shed and the ferry's hold over the one ramp, signal lamps, bay beams, looks-only props</summary>
    public class ParkFerryRig : MonoBehaviour
    {
        /// <summary>Seconds between tractors (in, then out, in turn), and their speed (m/s)</summary>
        public const float Period = 30f, Speed = 10f;
        // the tractor and its trailer are one body: half its length, the axle spread it pitches on
        const float TugHalf = 6.25f, AxleSpread = 4.3f, WheelRadius = 0.52f, WarnLead = 2.5f;
        // touch = car and tractor half widths; inside is closer; SideSpot is where a car is put beside the lane
        const float TouchLateral = 2.7f, InsideLateral = 2f, AheadReach = 6f, SideSpot = 5.4f, RampClear = 6f, EndClear = 6f;

        [Serializable]
        public class Tug
        {
            public Rigidbody body;
            public Transform[] wheels = Array.Empty<Transform>();
            public Renderer beacon;
        }

        [SerializeField] ParkingHallView hall;
        [SerializeField] Tug[] tugs = Array.Empty<Tug>();
        [Tooltip("World: the tractor's middle at the ends of its run, inside the shed and inside the ferry's hold.")]
        [SerializeField] Vector3 laneIn, laneOut;
        [Tooltip("World: the ramp's foot on the quay and its head on the deck, on the lane's middle.")]
        [SerializeField] Vector3 rampLow, rampHigh;
        [Tooltip("World: the lane's doors, the shed's and the hold's.")]
        [SerializeField] Vector3 gateShed, gateHold;
        [SerializeField] Renderer warnLamps, goLamps;
        [SerializeField] Light[] warnLights = Array.Empty<Light>(), goLights = Array.Empty<Light>();
        [SerializeField] float warnIntensity = 24f;
        [SerializeField] Transform radar, beam;
        [SerializeField] Light lighthouse;
        [Tooltip("Buoys and boats: they ride the water.")]
        [SerializeField] Transform[] floaters = Array.Empty<Transform>();

#if UNITY_EDITOR
        public void Configure(ParkingHallView hall, Tug[] tugs, Vector3 laneIn, Vector3 laneOut, Vector3 rampLow, Vector3 rampHigh,
            Vector3 gateShed, Vector3 gateHold, Renderer warnLamps, Renderer goLamps, Light[] warnLights, Light[] goLights,
            Transform radar, Transform beam, Light lighthouse, Transform[] floaters)
        {
            this.hall = hall;
            this.tugs = tugs;
            this.laneIn = laneIn;
            this.laneOut = laneOut;
            this.rampLow = rampLow;
            this.rampHigh = rampHigh;
            this.gateShed = gateShed;
            this.gateHold = gateHold;
            this.warnLamps = warnLamps;
            this.goLamps = goLamps;
            this.warnLights = warnLights;
            this.goLights = goLights;
            this.radar = radar;
            this.beam = beam;
            this.lighthouse = lighthouse;
            this.floaters = floaters;
        }
#endif

        sealed class TugRun
        {
            public Rigidbody body;
            public Collider[] colliders;
            public Renderer[] looks;
            public Renderer beacon;
            public Transform[] wheels;
            public Quaternion[] wheelRest;
            public Vector3[] wheelAxis;
            public AudioSource rumble;
            public bool shown = true;
        }

        TugRun[] runs = Array.Empty<TugRun>();
        // the lane in plan: from laneIn along dir, side to its left; heights from the ramp's two ends
        Vector3 dir, side;
        float length, travel, rampFrom, rampTo, spotFrom, spotTo;
        Vector3[] floatRest = Array.Empty<Vector3>();
        Quaternion[] floatTurn = Array.Empty<Quaternion>();
        Quaternion lighthouseRest;
        long hornTrip = long.MinValue, thrownTrip = long.MinValue;
        float nextBeep;
        readonly HashSet<NetworkPlayer> thrown = new();
        readonly Dictionary<int, (GameObject beam, Material material)> beams = new();

        void Awake()
        {
            Vector3 run = laneOut - laneIn;
            run.y = 0f;
            length = run.magnitude;
            dir = length > 0.01f ? run / length : Vector3.forward;
            side = Vector3.Cross(Vector3.up, dir);
            travel = length / Speed;
            rampFrom = Vector3.Dot(rampLow - laneIn, dir);
            rampTo = Mathf.Max(rampFrom + 0.1f, Vector3.Dot(rampHigh - laneIn, dir));
            spotFrom = Vector3.Dot(gateShed - laneIn, dir) + EndClear;
            spotTo = Vector3.Dot(gateHold - laneIn, dir) - EndClear;

            runs = new TugRun[tugs.Length];
            for (int i = 0; i < tugs.Length; i++)
            {
                var tug = tugs[i];
                var r = new TugRun { body = tug.body, wheels = tug.wheels, beacon = tug.beacon };
                if (tug.body)
                {
                    tug.body.isKinematic = true;
                    tug.body.interpolation = RigidbodyInterpolation.Interpolate;
                    r.colliders = tug.body.GetComponentsInChildren<Collider>(true);
                    r.looks = tug.body.GetComponentsInChildren<Renderer>(true);
                    r.rumble = tug.body.gameObject.AddComponent<AudioSource>();
                    r.rumble.clip = SoundBank.Gust;
                    r.rumble.loop = true;
                    r.rumble.spatialBlend = 1f;
                    r.rumble.minDistance = 5f;
                    r.rumble.maxDistance = 60f;
                    r.rumble.rolloffMode = AudioRolloffMode.Linear;
                    r.rumble.pitch = 0.55f;
                    r.rumble.volume = 0.5f;
                    r.rumble.dopplerLevel = 0f;
                    r.rumble.playOnAwake = false;
                }
                else
                {
                    r.colliders = Array.Empty<Collider>();
                    r.looks = Array.Empty<Renderer>();
                }
                r.wheelRest = new Quaternion[r.wheels.Length];
                r.wheelAxis = new Vector3[r.wheels.Length];
                for (int w = 0; w < r.wheels.Length; w++)
                {
                    if (!r.wheels[w]) continue;
                    r.wheelRest[w] = r.wheels[w].localRotation;
                    var parent = r.wheels[w].parent;
                    r.wheelAxis[w] = parent ? parent.InverseTransformDirection(tug.body.transform.right) : Vector3.right;
                }
                runs[i] = r;
                Show(r, false);
            }

            floatRest = new Vector3[floaters.Length];
            floatTurn = new Quaternion[floaters.Length];
            for (int i = 0; i < floaters.Length; i++)
                if (floaters[i])
                {
                    floatRest[i] = floaters[i].position;
                    floatTurn[i] = floaters[i].rotation;
                }
            if (lighthouse) lighthouseRest = lighthouse.transform.rotation;
            foreach (var light in warnLights)
                if (light) light.enabled = false;
            if (warnLamps) warnLamps.enabled = false;
            Place(Now(), true);
        }

        void OnDestroy()
        {
            foreach (var b in beams.Values) if (b.material) Destroy(b.material);
            beams.Clear();
        }

        // every machine reads the same clock, so the tractors need no messages of their own
        static double Now()
        {
            var network = NetworkManager.Singleton;
            return network && network.IsListening ? network.ServerTime.FixedTime : Time.fixedTimeAsDouble;
        }

        static void Split(double now, out long trip, out float into)
        {
            trip = (long)Math.Floor(now / Period);
            into = (float)(now - trip * (double)Period);
        }

        // even trips load the ferry (shed to hold), odd ones bring one back
        static bool Loading(long trip) => (trip & 1L) == 0L;

        int RunOf(long trip) => (int)(((trip % runs.Length) + runs.Length) % runs.Length);

        float Along(float into, bool loading) => loading ? into * Speed : length - into * Speed;

        float HeightAt(float s)
        {
            float t = Mathf.Clamp01((s - rampFrom) / (rampTo - rampFrom));
            return Mathf.Lerp(rampLow.y, rampHigh.y, t);
        }

        Vector3 PointAt(float s)
        {
            Vector3 p = laneIn + dir * s;
            p.y = HeightAt(s);
            return p;
        }

        // one stiff body over the ramp's two kinks: it lies on the chord between its axles
        void Pose(float s, bool loading, out Vector3 at, out Quaternion turn)
        {
            Vector3 front = PointAt(s + (loading ? AxleSpread : -AxleSpread)), rear = PointAt(s + (loading ? -AxleSpread : AxleSpread));
            at = (front + rear) * 0.5f;
            turn = Quaternion.LookRotation(front - rear, Vector3.up);
        }

        void Show(TugRun run, bool on)
        {
            if (run.shown == on) return;
            run.shown = on;
            foreach (var c in run.colliders) if (c) c.enabled = on;
            foreach (var r in run.looks) if (r) r.enabled = on;
            if (run.rumble)
            {
                if (on) run.rumble.Play();
                else run.rumble.Stop();
            }
        }

        void FixedUpdate()
        {
            double now = Now();
            Place(now, false);
            var network = NetworkManager.Singleton;
            if (!network || !network.IsListening || !network.IsServer) return;
            Split(now, out long trip, out float into);
            if (into < travel) Shove(trip, Along(into, Loading(trip)), Loading(trip));
        }

        void Place(double now, bool teleport)
        {
            if (runs.Length == 0) return;
            Split(now, out long trip, out float into);
            int active = RunOf(trip);
            bool loading = Loading(trip);
            for (int i = 0; i < runs.Length; i++)
            {
                var run = runs[i];
                if (!run.body) continue;
                bool moving = i == active && into < travel;
                if (!moving)
                {
                    if (run.shown || teleport)
                    {
                        Show(run, false);
                        run.body.transform.position = laneIn;
                        run.body.position = laneIn;
                    }
                    continue;
                }
                Pose(Along(into, loading), loading, out var at, out var turn);
                if (!run.shown || teleport)
                {
                    run.body.transform.SetPositionAndRotation(at, turn);
                    run.body.position = at;
                    run.body.rotation = turn;
                    Show(run, true);
                }
                else
                {
                    run.body.MovePosition(at);
                    run.body.MoveRotation(turn);
                }
            }
        }

        // host: throw anyone ahead of a tractor aside, put anyone under or on it beside the lane (never on the ramp: no room there)
        void Shove(long trip, float s, bool loading)
        {
            if (thrownTrip != trip)
            {
                thrownTrip = trip;
                thrown.Clear();
            }
            float way = loading ? 1f : -1f;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.IsInWorld || p.TeleportPending) continue;
                Vector3 position = p.transform.position;
                Vector3 rel = position - laneIn;
                float carAt = Vector3.Dot(rel, dir), lateral = Vector3.Dot(rel, side);
                float along = (carAt - s) * way, high = position.y - HeightAt(carAt);
                float sign = lateral >= 0f ? 1f : -1f;
                float ahead = along - TugHalf;
                if (high < 2.6f && ahead > 0f && ahead < AheadReach && Mathf.Abs(lateral) < TouchLateral && thrown.Add(p))
                {
                    Vector3 blast = position - side * (sign * 3f) - dir * (way * 1.5f);
                    blast.y = position.y - 0.5f;
                    Blasts.Strike(p, blast, 9f, 4.5f, 0.2f);
                    p.PlayHitEverywhere(position + Vector3.up, 5f);
                    continue;
                }
                bool inside = Mathf.Abs(along) < TugHalf + 0.8f && Mathf.Abs(lateral) < InsideLateral && high < 3.4f;
                bool riding = Mathf.Abs(along) < TugHalf + 1f && Mathf.Abs(lateral) < InsideLateral && high >= 3.4f && high < 7f;
                if (!inside && !riding) continue;
                float place = Mathf.Clamp(carAt, spotFrom, spotTo);
                if (place > rampFrom - RampClear && place < rampTo + RampClear)
                    place = place - rampFrom < rampTo - place ? rampFrom - RampClear : rampTo + RampClear;
                Vector3 spot = PointAt(place) + side * (sign * SideSpot) + Vector3.up * 0.8f;
                p.Teleport(spot, Quaternion.LookRotation(dir * way, Vector3.up));
                p.PlayHitEverywhere(spot + Vector3.up, 6f);
            }
        }

        void Update()
        {
            double now = Now();
            Split(now, out long trip, out float into);
            bool running = into < travel;
            Wheels(trip, into, running);
            Warnings(trip, into, running);
            Looks((float)(now % 3600.0));
            Beams();
        }

        void Wheels(long trip, float into, bool running)
        {
            if (!running || runs.Length == 0) return;
            var run = runs[RunOf(trip)];
            float spin = into * Speed / WheelRadius * Mathf.Rad2Deg;
            for (int w = 0; w < run.wheels.Length; w++)
                if (run.wheels[w]) run.wheels[w].localRotation = Quaternion.AngleAxis(spin, run.wheelAxis[w]) * run.wheelRest[w];
            if (run.beacon) run.beacon.enabled = Mathf.Repeat(into * 2.2f, 1f) < 0.5f;
        }

        // red while a tractor runs and for a moment before it leaves its door; green the rest of the time
        void Warnings(long trip, float into, bool running)
        {
            bool due = into >= Period - WarnLead;
            bool warning = running || due;
            bool blink = warning && Mathf.Repeat(into * 3f, 1f) < 0.55f;
            if (warnLamps) warnLamps.enabled = blink;
            foreach (var light in warnLights)
            {
                if (!light) continue;
                light.enabled = blink;
                light.intensity = warnIntensity;
            }
            if (goLamps) goLamps.enabled = !warning;
            foreach (var light in goLights)
                if (light) light.enabled = !warning;
            if (!warning) return;
            // the next trip's door: the one the tractor comes out of
            long coming = due ? trip + 1 : trip;
            Vector3 door = Loading(coming) ? gateShed : gateHold;
            if (due && Time.time >= nextBeep)
            {
                nextBeep = Time.time + 0.6f;
                SoundBank.PlayAt(SoundBank.Beep, door, 0.7f);
            }
            if (running && hornTrip != trip)
            {
                hornTrip = trip;
                SoundBank.PlayAt(SoundBank.Horn, door, 1f);
            }
        }

        // looks only: the ferry's scanner, the lighthouse's beam, things riding the water
        void Looks(float t)
        {
            if (radar) radar.Rotate(0f, 150f * Time.deltaTime, 0f, Space.World);
            if (beam) beam.Rotate(0f, 22f * Time.deltaTime, 0f, Space.World);
            if (lighthouse && beam) lighthouse.transform.rotation = Quaternion.LookRotation(beam.right, Vector3.up) * Quaternion.Euler(6f, 0f, 0f);
            for (int i = 0; i < floaters.Length; i++)
            {
                if (!floaters[i]) continue;
                float phase = i * 1.9f;
                floaters[i].SetPositionAndRotation(floatRest[i] + Vector3.up * (Mathf.Sin(t * 0.9f + phase) * 0.12f),
                    Quaternion.AngleAxis(Mathf.Sin(t * 0.7f + phase) * 3.5f, Vector3.right)
                    * Quaternion.AngleAxis(Mathf.Sin(t * 0.53f + phase * 1.3f) * 2.5f, Vector3.forward) * floatTurn[i]);
            }
        }

        void Beams()
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            int count = hall ? hall.Bays.Length : 0;
            bool on = net && gm && gm.IsSpawned && gm.Mode is ParkingMode
                      && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd && net.CellCount == count;
            bool cars = on && net.ParkedCarCount == count;
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 6f);
            for (int i = 0; i < count; i++)
            {
                bool lit = on && net.Cell(i) == 1 && !(cars && net.ParkedCar(i) != 0);
                beams.TryGetValue(i, out var shown);
                if (!lit)
                {
                    if (!shown.beam) continue;
                    Destroy(shown.beam);
                    if (shown.material) Destroy(shown.material);
                    beams.Remove(i);
                    continue;
                }
                if (!shown.beam)
                {
                    shown = NewBeam(i);
                    beams[i] = shown;
                }
                if (shown.material) ArenaKit.SetColor(shown.material, new Color(0.3f, 1f, 0.45f, 0.25f * pulse));
            }
        }

        (GameObject, Material) NewBeam(int bay)
        {
            Vector3 at = hall.transform.TransformPoint(hall.Bays[bay].position);
            var material = ArenaKit.Fade(new Color(0.3f, 1f, 0.45f, 0.25f));
            var holder = new GameObject($"BayBeam_{bay}");
            holder.transform.SetParent(transform, false);
            holder.transform.position = at;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(holder.transform, false);
            go.transform.localPosition = Vector3.up * 14f;
            go.transform.localScale = new Vector3(2.4f, 14f, 2.4f);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var sign = ArenaKit.Model(holder.transform, "ParkTargetSign");
            if (sign) sign.transform.position = at + Vector3.up * 3.5f;
            return (holder, material);
        }
    }
}

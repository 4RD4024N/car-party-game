using System;
using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>PARK USTASI's fairground (Map_Park_Izmir): clock-driven train round the ring track, crossing lamps, turning rides, bay beams</summary>
    public class ParkFairRig : MonoBehaviour
    {
        /// <summary>Seconds the train takes round the track</summary>
        public const float Lap = 24f;
        // carriage length and middle-to-middle spacing (ParkFair.py CAR_LEN, CAR_GAP)
        const float CarLength = 4.6f, Pitch = 5.2f, WheelRadius = 0.45f;
        // touch = car and train half widths; inside is closer
        const float TouchLateral = 2.1f, InsideLateral = 1.5f, AheadReach = 5f, ThrowAgain = 1.2f;
        const float WarnLead = 2.4f, CrossHalf = 4.3f;
        const float WheelTurn = 6f, CarouselTurn = 30f;

        [Serializable]
        public class Car
        {
            public Rigidbody body;
            public Transform[] wheels = Array.Empty<Transform>();
        }

        [SerializeField] ParkingHallView hall;
        [Tooltip("Engine first, then its carriages in order.")]
        [SerializeField] Car[] cars = Array.Empty<Car>();
        [Tooltip("World: the track's middle, a point on the rail line, and the point a quarter lap on (the way the train goes).")]
        [SerializeField] Vector3 centre, trackA, trackB;
        [Tooltip("World: where the roads cross the track; lamps and lights in the same order.")]
        [SerializeField] Vector3[] crossings = Array.Empty<Vector3>();
        [SerializeField] Renderer[] warnLamps = Array.Empty<Renderer>();
        [SerializeField] Light[] warnLights = Array.Empty<Light>();
        [SerializeField] float warnIntensity = 24f;
        [Tooltip("Radii of the roads inside and outside the track: a car the train ran over is put there.")]
        [SerializeField] float innerRoad = 16.6f, outerRoad = 43f;
        [SerializeField] Transform[] wheelParts = Array.Empty<Transform>(), gondolas = Array.Empty<Transform>();
        [SerializeField] Vector3 wheelHub, wheelAxis = Vector3.forward;
        [SerializeField] Transform[] carouselParts = Array.Empty<Transform>();
        [SerializeField] Vector3 carouselCentre;

#if UNITY_EDITOR
        public void Configure(ParkingHallView hall, Car[] cars, Vector3 centre, Vector3 trackA, Vector3 trackB, Vector3[] crossings,
            Renderer[] warnLamps, Light[] warnLights, float innerRoad, float outerRoad, Transform[] wheelParts, Transform[] gondolas,
            Vector3 wheelHub, Vector3 wheelAxis, Transform[] carouselParts, Vector3 carouselCentre)
        {
            this.hall = hall;
            this.cars = cars;
            this.centre = centre;
            this.trackA = trackA;
            this.trackB = trackB;
            this.crossings = crossings;
            this.warnLamps = warnLamps;
            this.warnLights = warnLights;
            this.innerRoad = innerRoad;
            this.outerRoad = outerRoad;
            this.wheelParts = wheelParts;
            this.gondolas = gondolas;
            this.wheelHub = wheelHub;
            this.wheelAxis = wheelAxis;
            this.carouselParts = carouselParts;
            this.carouselCentre = carouselCentre;
        }
#endif

        sealed class CarRun
        {
            public Rigidbody body;
            public Transform[] wheels;
            public Quaternion[] wheelRest;
            public Vector3[] wheelAxis;
        }

        struct Rest
        {
            public Vector3 position;
            public Quaternion rotation;
        }

        CarRun[] runs = Array.Empty<CarRun>();
        Vector3 u = Vector3.right, v = Vector3.forward;
        float radius = 1f, speed, pitchAngle, trainLength;
        float[] crossAngle = Array.Empty<float>(), nextBeep = Array.Empty<float>();
        long[] hornLap = Array.Empty<long>();
        Rest[] wheelRest = Array.Empty<Rest>(), gondolaRest = Array.Empty<Rest>(), carouselRest = Array.Empty<Rest>();
        readonly Dictionary<NetworkPlayer, float> thrown = new();
        readonly Dictionary<int, (GameObject beam, Material material)> beams = new();

        void Awake()
        {
            Vector3 a = trackA - centre, b = trackB - centre;
            a.y = b.y = 0f;
            radius = Mathf.Max(1f, a.magnitude);
            u = a / radius;
            v = b.sqrMagnitude > 0.01f ? b.normalized : Vector3.Cross(Vector3.up, u);
            speed = 2f * Mathf.PI * radius / Lap;
            pitchAngle = Pitch / radius;
            trainLength = Mathf.Max(1, cars.Length) * Pitch - (Pitch - CarLength);

            runs = new CarRun[cars.Length];
            for (int i = 0; i < cars.Length; i++)
            {
                var car = cars[i];
                var r = new CarRun { body = car.body, wheels = car.wheels ?? Array.Empty<Transform>() };
                r.wheelRest = new Quaternion[r.wheels.Length];
                r.wheelAxis = new Vector3[r.wheels.Length];
                if (car.body)
                {
                    car.body.isKinematic = true;
                    car.body.interpolation = RigidbodyInterpolation.Interpolate;
                    for (int w = 0; w < r.wheels.Length; w++)
                    {
                        if (!r.wheels[w]) continue;
                        r.wheelRest[w] = r.wheels[w].localRotation;
                        var parent = r.wheels[w].parent;
                        r.wheelAxis[w] = parent ? parent.InverseTransformDirection(car.body.transform.right) : Vector3.right;
                    }
                }
                runs[i] = r;
            }
            if (runs.Length > 0 && runs[0].body)
            {
                var rumble = runs[0].body.gameObject.AddComponent<AudioSource>();
                rumble.clip = SoundBank.Gust;
                rumble.loop = true;
                rumble.spatialBlend = 1f;
                rumble.minDistance = 5f;
                rumble.maxDistance = 55f;
                rumble.rolloffMode = AudioRolloffMode.Linear;
                rumble.pitch = 0.6f;
                rumble.volume = 0.45f;
                rumble.dopplerLevel = 0f;
                rumble.Play();
            }

            crossAngle = new float[crossings.Length];
            nextBeep = new float[crossings.Length];
            hornLap = new long[crossings.Length];
            for (int i = 0; i < crossings.Length; i++)
            {
                crossAngle[i] = AngleOf(crossings[i]);
                hornLap[i] = long.MinValue;
            }
            foreach (var light in warnLights)
                if (light) light.enabled = false;
            foreach (var lamp in warnLamps)
                if (lamp) lamp.enabled = false;

            wheelRest = Rests(wheelParts);
            gondolaRest = Rests(gondolas);
            carouselRest = Rests(carouselParts);
            Place(Now(), true);
        }

        static Rest[] Rests(Transform[] list)
        {
            var rests = new Rest[list.Length];
            for (int i = 0; i < list.Length; i++)
                if (list[i]) rests[i] = new Rest { position = list[i].position, rotation = list[i].rotation };
            return rests;
        }

        void OnDestroy()
        {
            foreach (var b in beams.Values) if (b.material) Destroy(b.material);
            beams.Clear();
        }

        static double Now()
        {
            var network = NetworkManager.Singleton;
            return network && network.IsListening ? network.ServerTime.FixedTime : Time.fixedTimeAsDouble;
        }

        // the engine's middle, radians round the track from A toward B, and the lap it is on
        static float EngineAngle(double now, out long lap)
        {
            lap = (long)Math.Floor(now / Lap);
            return (float)((now - lap * (double)Lap) / Lap) * 2f * Mathf.PI;
        }

        float AngleOf(Vector3 world)
        {
            Vector3 rel = world - centre;
            return Mathf.Atan2(Vector3.Dot(rel, v), Vector3.Dot(rel, u));
        }

        Vector3 Out(float angle) => u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
        Vector3 Along(float angle) => v * Mathf.Cos(angle) - u * Mathf.Sin(angle);

        void FixedUpdate()
        {
            double now = Now();
            Place(now, false);
            var network = NetworkManager.Singleton;
            if (!network || !network.IsListening || !network.IsServer) return;
            Shove(EngineAngle(now, out _));
        }

        void Place(double now, bool teleport)
        {
            float engine = EngineAngle(now, out _);
            for (int i = 0; i < runs.Length; i++)
            {
                var body = runs[i].body;
                if (!body) continue;
                float angle = engine - i * pitchAngle;
                Vector3 at = centre + Out(angle) * radius;
                var heading = Quaternion.LookRotation(Along(angle), Vector3.up);
                // a clock correction: jump rather than sweep through whatever is between
                if (teleport || (body.position - at).sqrMagnitude > 9f)
                {
                    body.transform.SetPositionAndRotation(at, heading);
                    body.position = at;
                    body.rotation = heading;
                }
                else
                {
                    body.MovePosition(at);
                    body.MoveRotation(heading);
                }
            }
        }

        // host: throw anyone ahead of the engine off the track, put anyone under or on the train on the nearer road
        void Shove(float engine)
        {
            float nose = engine + CarLength * 0.5f / radius;
            float now = Time.time;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.IsInWorld || p.TeleportPending) continue;
                Vector3 position = p.transform.position;
                Vector3 rel = position - centre;
                float high = rel.y;
                rel.y = 0f;
                float lateral = rel.magnitude - radius;
                if (Mathf.Abs(lateral) > TouchLateral || high > 6f) continue;
                float angle = AngleOf(position);
                float ahead = Mathf.DeltaAngle(nose * Mathf.Rad2Deg, angle * Mathf.Rad2Deg) * Mathf.Deg2Rad * radius;
                float sign = lateral >= 0f ? 1f : -1f;
                Vector3 outward = Out(angle), along = Along(angle);
                if (high < 2.6f && ahead > 0f && ahead < AheadReach)
                {
                    if (thrown.TryGetValue(p, out float last) && now - last < ThrowAgain) continue;
                    thrown[p] = now;
                    Vector3 blast = position - outward * (sign * 3f) - along * 1.5f;
                    blast.y = position.y - 0.5f;
                    Blasts.Strike(p, blast, 9f, 4.5f, 0.2f);
                    p.PlayHitEverywhere(position + Vector3.up, 5f);
                    continue;
                }
                if (ahead > 0.8f || ahead < -trainLength - 0.8f || Mathf.Abs(lateral) > InsideLateral) continue;
                Vector3 spot = centre + outward * (sign > 0f ? outerRoad : innerRoad) + Vector3.up * 0.8f;
                p.Teleport(spot, Quaternion.LookRotation(along, Vector3.up));
                p.PlayHitEverywhere(spot + Vector3.up, 6f);
            }
        }

        void Update()
        {
            double now = Now();
            float engine = EngineAngle(now, out long lap);
            Wheels(now);
            Warnings(now, engine, lap);
            Rides(now);
            Beams();
        }

        void Wheels(double now)
        {
            float spin = (float)(now * speed / WheelRadius * Mathf.Rad2Deg % 360.0);
            foreach (var run in runs)
                for (int w = 0; w < run.wheels.Length; w++)
                    if (run.wheels[w]) run.wheels[w].localRotation = Quaternion.AngleAxis(spin, run.wheelAxis[w]) * run.wheelRest[w];
        }

        void Warnings(double now, float engine, long lap)
        {
            float length = 2f * Mathf.PI * radius;
            float nose = engine * radius + CarLength * 0.5f;
            bool blink = now * 3.0 % 1.0 < 0.55;
            for (int i = 0; i < crossAngle.Length; i++)
            {
                // metres the engine's nose still has to the crossing's middle; just under a lap: it is going over it
                float to = Mathf.Repeat(crossAngle[i] * radius - nose, length);
                bool coming = to < WarnLead * speed + CrossHalf;
                bool over = to > length - (trainLength + CrossHalf + 1f);
                bool on = (coming || over) && blink;
                if (i < warnLamps.Length && warnLamps[i]) warnLamps[i].enabled = on;
                if (i < warnLights.Length && warnLights[i])
                {
                    warnLights[i].enabled = on;
                    warnLights[i].intensity = warnIntensity;
                }
                if (!coming || to < CrossHalf) continue;
                if (Time.time >= nextBeep[i])
                {
                    nextBeep[i] = Time.time + 0.7f;
                    SoundBank.PlayAt(SoundBank.Beep, crossings[i], 0.6f);
                }
                if (hornLap[i] != lap && to < CrossHalf + speed)
                {
                    hornLap[i] = lap;
                    SoundBank.PlayAt(SoundBank.Horn, crossings[i], 0.7f);
                }
            }
        }

        // looks only, still off the shared clock: the same wheel on every screen
        void Rides(double now)
        {
            var turn = Quaternion.AngleAxis((float)(now * WheelTurn % 360.0), wheelAxis);
            for (int i = 0; i < wheelParts.Length; i++)
                if (wheelParts[i])
                    wheelParts[i].SetPositionAndRotation(wheelHub + turn * (wheelRest[i].position - wheelHub), turn * wheelRest[i].rotation);
            // gondolas hang: carried round, never tipped
            for (int i = 0; i < gondolas.Length; i++)
                if (gondolas[i]) gondolas[i].position = wheelHub + turn * (gondolaRest[i].position - wheelHub);
            var spin = Quaternion.AngleAxis((float)(now * CarouselTurn % 360.0), Vector3.up);
            for (int i = 0; i < carouselParts.Length; i++)
                if (carouselParts[i])
                    carouselParts[i].SetPositionAndRotation(carouselCentre + spin * (carouselRest[i].position - carouselCentre), spin * carouselRest[i].rotation);
        }

        void Beams()
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            int count = hall ? hall.Bays.Length : 0;
            bool on = net && gm && gm.IsSpawned && gm.Mode is ParkingMode
                      && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd && net.CellCount == count;
            bool parked = on && net.ParkedCarCount == count;
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 6f);
            for (int i = 0; i < count; i++)
            {
                bool lit = on && net.Cell(i) == 1 && !(parked && net.ParkedCar(i) != 0);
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

using System;
using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The moving parts of PARK USTASI's <b>Otoyol Dinlenme Tesisi</b> (Map_Park_Stop, built by
    /// PrototypeBuilder.ParkStop), on every machine:
    /// <list type="bullet">
    /// <item>The trucks: one every <see cref="Period"/> seconds comes out of one underpass, drives the fixed lane through
    /// the lot and goes into the other, as a kinematic solid. Everything is a function of the server's clock (as
    /// <see cref="HillChessMover"/>), so every machine sees the same truck at the same place without anything synced.
    /// Studs down the lane and red lamps on the gantries blink before it comes, the booms lift for it, its horn sounds.</item>
    /// <item>The host throws whoever is in the lane ahead of a truck out to the side, and puts anyone still under it or
    /// riding on it beside the lane: nobody is crushed, or carried through the gate.</item>
    /// <item>A beam over every lit bay: the lot is open and wide, and the mode draws no beam over a hall's bays.</item>
    /// <item>Looks only: the diner's flickering neon, the arrow chasing to its door, the spinning sign, the swaying trees,
    /// the motorway's traffic.</item>
    /// </list>
    /// </summary>
    public class ParkStopRig : MonoBehaviour
    {
        /// <summary>Seconds from one truck's start to the next's, and the trucks' speed (m/s).</summary>
        public const float Period = 26f, Speed = 14f;
        const float TruckHalf = 8f, WheelRadius = 0.52f, WarnLead = 2.6f, BoomLift = 84f, BoomTime = 1.1f;
        // A car this far from the lane's middle (a car's half width + the truck's) touches the truck's side; closer than
        // InsideLateral it is inside it. The spot a car is put at is SideSpot beside the lane's middle, kept to the lot.
        const float TouchLateral = 2.7f, InsideLateral = 2f, AheadReach = 7f, SideSpot = 6.2f, SpotAlong = 70f;

        [Serializable]
        public class Truck
        {
            public Rigidbody body;
            public Transform[] wheels = Array.Empty<Transform>();
        }

        [SerializeField] ParkingHallView hall;
        [SerializeField] Truck[] trucks = Array.Empty<Truck>();
        [Tooltip("World: the truck's middle at the start and end of its run, both inside the underpasses.")]
        [SerializeField] Vector3 laneIn, laneOut;
        [Tooltip("World: where the lane goes through the wall on the way in and on the way out.")]
        [SerializeField] Vector3 gateIn, gateOut;
        [SerializeField] Transform boomIn, boomOut;
        [SerializeField] Renderer warnLamps;
        [SerializeField] Light[] warnLights = Array.Empty<Light>();
        [SerializeField] float warnIntensity = 26f;
        [SerializeField] Renderer neonWord;
        [SerializeField] Renderer[] arrows = Array.Empty<Renderer>();
        [SerializeField] Transform spinner;
        [SerializeField] Transform[] crowns = Array.Empty<Transform>();
        [Tooltip("The motorway's traffic going toward world +X, and toward -X.")]
        [SerializeField] Transform[] trafficUp = Array.Empty<Transform>(), trafficDown = Array.Empty<Transform>();

#if UNITY_EDITOR
        /// <summary>Editor (the map's builder): what it moves.</summary>
        public void Configure(ParkingHallView hall, Truck[] trucks, Vector3 laneIn, Vector3 laneOut, Vector3 gateIn, Vector3 gateOut,
            Transform boomIn, Transform boomOut, Renderer warnLamps, Light[] warnLights, Renderer neonWord, Renderer[] arrows,
            Transform spinner, Transform[] crowns, Transform[] trafficUp, Transform[] trafficDown)
        {
            this.hall = hall;
            this.trucks = trucks;
            this.laneIn = laneIn;
            this.laneOut = laneOut;
            this.gateIn = gateIn;
            this.gateOut = gateOut;
            this.boomIn = boomIn;
            this.boomOut = boomOut;
            this.warnLamps = warnLamps;
            this.warnLights = warnLights;
            this.neonWord = neonWord;
            this.arrows = arrows;
            this.spinner = spinner;
            this.crowns = crowns;
            this.trafficUp = trafficUp;
            this.trafficDown = trafficDown;
        }
#endif

        sealed class TruckRun
        {
            public Rigidbody body;
            public Collider[] colliders;
            public Renderer[] looks;
            public Transform[] wheels;
            public Quaternion[] wheelRest;
            public Vector3[] wheelAxis;
            public AudioSource rumble;
            public bool shown = true;
        }

        TruckRun[] runs = Array.Empty<TruckRun>();
        Vector3 dir, side, middle;
        float length, travel, noseIn, clearIn, noseOut, clearOut;
        Quaternion boomInRest, boomOutRest;
        Quaternion[] crownRest = Array.Empty<Quaternion>();
        Vector3[] upStart = Array.Empty<Vector3>(), downStart = Array.Empty<Vector3>();
        long hornTrip = long.MinValue, thrownTrip = long.MinValue;
        float nextBeep;
        readonly HashSet<NetworkPlayer> thrown = new();
        readonly Dictionary<int, (GameObject beam, Material material)> beams = new();

        void Awake()
        {
            Vector3 run = laneOut - laneIn;
            length = run.magnitude;
            dir = length > 0.01f ? run / length : Vector3.forward;
            side = Vector3.Cross(Vector3.up, dir);
            middle = (laneIn + laneOut) * 0.5f;
            travel = length / Speed;
            // When the nose reaches a gate and the tail has left it, in seconds into a run.
            noseIn = (Vector3.Dot(gateIn - laneIn, dir) - TruckHalf) / Speed;
            clearIn = (Vector3.Dot(gateIn - laneIn, dir) + TruckHalf) / Speed;
            noseOut = (Vector3.Dot(gateOut - laneIn, dir) - TruckHalf) / Speed;
            clearOut = (Vector3.Dot(gateOut - laneIn, dir) + TruckHalf) / Speed;

            var heading = Quaternion.LookRotation(dir, Vector3.up);
            runs = new TruckRun[trucks.Length];
            for (int i = 0; i < trucks.Length; i++)
            {
                var truck = trucks[i];
                var r = new TruckRun { body = truck.body, wheels = truck.wheels };
                if (truck.body)
                {
                    truck.body.isKinematic = true;
                    truck.body.interpolation = RigidbodyInterpolation.Interpolate;
                    truck.body.transform.SetPositionAndRotation(laneIn, heading);
                    truck.body.position = laneIn;
                    truck.body.rotation = heading;
                    r.colliders = truck.body.GetComponentsInChildren<Collider>(true);
                    r.looks = truck.body.GetComponentsInChildren<Renderer>(true);
                    r.rumble = truck.body.gameObject.AddComponent<AudioSource>();
                    r.rumble.clip = SoundBank.Gust;
                    r.rumble.loop = true;
                    r.rumble.spatialBlend = 1f;
                    r.rumble.minDistance = 6f;
                    r.rumble.maxDistance = 70f;
                    r.rumble.rolloffMode = AudioRolloffMode.Linear;
                    r.rumble.pitch = 0.45f;
                    r.rumble.volume = 0.55f;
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
                    r.wheelAxis[w] = parent ? parent.InverseTransformDirection(truck.body.transform.right) : Vector3.right;
                }
                runs[i] = r;
                Show(r, false);
            }

            if (boomIn) boomInRest = boomIn.rotation;
            if (boomOut) boomOutRest = boomOut.rotation;
            crownRest = new Quaternion[crowns.Length];
            for (int i = 0; i < crowns.Length; i++) if (crowns[i]) crownRest[i] = crowns[i].localRotation;
            upStart = Starts(trafficUp);
            downStart = Starts(trafficDown);
            foreach (var light in warnLights)
                if (light) light.enabled = false;
            if (warnLamps) warnLamps.enabled = false;
            Place(Now(), true);
        }

        static Vector3[] Starts(Transform[] list)
        {
            var starts = new Vector3[list.Length];
            for (int i = 0; i < list.Length; i++) if (list[i]) starts[i] = list[i].position;
            return starts;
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

        static void Split(double now, out long trip, out float into)
        {
            trip = (long)Math.Floor(now / Period);
            into = (float)(now - trip * (double)Period);
        }

        void Show(TruckRun run, bool on)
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
            if (into < travel) Shove(trip, laneIn + dir * (into * Speed));
        }

        void Place(double now, bool teleport)
        {
            if (runs.Length == 0) return;
            Split(now, out long trip, out float into);
            int active = (int)(((trip % runs.Length) + runs.Length) % runs.Length);
            for (int i = 0; i < runs.Length; i++)
            {
                var run = runs[i];
                if (!run.body) continue;
                bool moving = i == active && into < travel;
                if (!moving)
                {
                    // Off (no collider, not drawn) and back to the start, deep in the underpass.
                    if (run.shown || teleport)
                    {
                        Show(run, false);
                        run.body.transform.position = laneIn;
                        run.body.position = laneIn;
                    }
                    continue;
                }
                Vector3 at = laneIn + dir * (into * Speed);
                if (!run.shown || teleport)
                {
                    run.body.transform.position = at;
                    run.body.position = at;
                    Show(run, true);
                }
                else run.body.MovePosition(at);
            }
        }

        // Host: anyone in the lane ahead of the truck goes out to the side; anyone still inside it or on it is put beside
        // the lane (a car pinned against the gate would otherwise be pressed through the wall or carried out of the lot).
        void Shove(long trip, Vector3 truck)
        {
            if (thrownTrip != trip)
            {
                thrownTrip = trip;
                thrown.Clear();
            }
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.IsInWorld || p.TeleportPending) continue;
                Vector3 position = p.transform.position;
                Vector3 rel = position - truck;
                float along = Vector3.Dot(rel, dir), lateral = Vector3.Dot(rel, side), high = rel.y;
                float sign = lateral >= 0f ? 1f : -1f;
                float ahead = along - TruckHalf;
                if (high < 2.6f && ahead > 0f && ahead < AheadReach && Mathf.Abs(lateral) < TouchLateral && thrown.Add(p))
                {
                    Vector3 blast = position - side * (sign * 3f) - dir * 1.5f;
                    blast.y = position.y - 0.5f;
                    Blasts.Strike(p, blast, 10f, 5f, 0.2f);
                    p.PlayHitEverywhere(position + Vector3.up, 5f);
                    continue;
                }
                bool inside = Mathf.Abs(along) < TruckHalf + 0.8f && Mathf.Abs(lateral) < InsideLateral && high < 3.4f;
                bool riding = Mathf.Abs(along) < TruckHalf + 1f && Mathf.Abs(lateral) < InsideLateral && high >= 3.4f && high < 7f;
                if (!inside && !riding) continue;
                float place = Mathf.Clamp(Vector3.Dot(position - middle, dir), -SpotAlong, SpotAlong);
                Vector3 spot = middle + dir * place + side * (sign * SideSpot) + Vector3.up * 0.8f;
                p.Teleport(spot, Quaternion.LookRotation(dir, Vector3.up));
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
            Booms(into, running);
            Looks();
            Beams();
        }

        void Wheels(long trip, float into, bool running)
        {
            if (!running || runs.Length == 0) return;
            var run = runs[(int)(((trip % runs.Length) + runs.Length) % runs.Length)];
            float spin = into * Speed / WheelRadius * Mathf.Rad2Deg;
            for (int w = 0; w < run.wheels.Length; w++)
                if (run.wheels[w]) run.wheels[w].localRotation = Quaternion.AngleAxis(spin, run.wheelAxis[w]) * run.wheelRest[w];
        }

        void Warnings(long trip, float into, bool running)
        {
            bool warning = running && into >= noseIn - WarnLead && into <= clearOut;
            bool blink = warning && Mathf.Repeat(into * 3f, 1f) < 0.55f;
            if (warnLamps) warnLamps.enabled = blink;
            foreach (var light in warnLights)
            {
                if (!light) continue;
                light.enabled = blink;
                light.intensity = warnIntensity;
            }
            if (!warning) return;
            // Bells at the gate before it comes, the horn as its nose comes through.
            if (into < noseIn && Time.time >= nextBeep)
            {
                nextBeep = Time.time + 0.7f;
                SoundBank.PlayAt(SoundBank.Beep, gateIn, 0.7f);
            }
            if (hornTrip != trip && into >= noseIn - 0.6f)
            {
                hornTrip = trip;
                SoundBank.PlayAt(SoundBank.Horn, gateIn, 1f);
            }
        }

        void Booms(float into, bool running)
        {
            Boom(boomIn, boomInRest, into, noseIn, clearIn, running);
            Boom(boomOut, boomOutRest, into, noseOut, clearOut, running);
        }

        // Up a little before the nose gets there, down after the tail has gone. The boom lies along world -Z from its pivot
        // (Blender +Y), so a turn about world +X lifts it.
        static void Boom(Transform boom, Quaternion rest, float into, float nose, float clear, bool running)
        {
            if (!boom) return;
            float up = 0f;
            if (running)
            {
                float rise = Mathf.Clamp01((into - (nose - BoomTime - 0.3f)) / BoomTime);
                float fall = Mathf.Clamp01((into - (clear + 0.2f)) / BoomTime);
                up = rise * (1f - fall);
            }
            float eased = up * up * (3f - 2f * up);
            boom.rotation = Quaternion.AngleAxis(BoomLift * eased, Vector3.right) * rest;
        }

        void Looks()
        {
            float t = Time.time;
            if (neonWord) neonWord.enabled = Mathf.PerlinNoise(t * 5f, 3.7f) > 0.22f;
            if (arrows.Length > 0)
            {
                int lit = (int)(t * 3f) % (arrows.Length + 1);
                for (int i = 0; i < arrows.Length; i++)
                    if (arrows[i]) arrows[i].enabled = i < lit;
            }
            if (spinner) spinner.Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);
            for (int i = 0; i < crowns.Length; i++)
                if (crowns[i])
                    crowns[i].localRotation = Quaternion.AngleAxis(Mathf.Sin(t * 1.1f + i * 1.7f) * 2.2f, Vector3.right)
                                              * Quaternion.AngleAxis(Mathf.Sin(t * 0.8f + i) * 1.6f, Vector3.forward) * crownRest[i];
            Traffic(trafficUp, upStart, 1f, t);
            Traffic(trafficDown, downStart, -1f, t);
        }

        void Traffic(Transform[] cars, Vector3[] starts, float way, float t)
        {
            float origin = transform.position.x;
            for (int i = 0; i < cars.Length; i++)
            {
                if (!cars[i]) continue;
                Vector3 p = starts[i];
                p.x = origin + Mathf.Repeat(starts[i].x - origin + way * (26f + (i % 3) * 3f) * t + 900f, 1800f) - 900f;
                cars[i].position = p;
            }
        }

        // Every machine: a green beam and the mode's sign over each lit bay (in open air they are what you drive for).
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

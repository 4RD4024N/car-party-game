using System;
using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>PARK USTASI's airport car park (Map_Park_Airport): the short-stay zone's barrier gates on a clock-driven timetable, bay beams, looks-only tower radar, beacon, windsock and a departing airliner</summary>
    public class ParkAirportRig : MonoBehaviour
    {
        /// <summary>Seconds a gate's timetable takes, and how long of it the gate stands open</summary>
        public const float Period = 16f, OpenTime = 9f;
        // arm up or down in LiftTime; the signal blinks red WarnTime before it comes down; the way is shut until the arm is ShutUntil of the way up
        const float LiftTime = 0.8f, WarnTime = 2.5f, ShutUntil = 0.45f, ArmLift = 86f, BeepEvery = 0.6f;
        // the airliner: waits, rolls, climbs out, is gone until the next one
        const float JetPeriod = 46f, JetHold = 4f, JetRoll = 12f, JetFly = 17f, JetAccel = 6f, JetClimb = 13f, JetRotate = 3f;

        [Serializable]
        public class Gate
        {
            [Tooltip("The arm, turning about its own origin.")]
            public Transform boom;
            [Tooltip("World: from the arm's pivot along the lowered arm.")]
            public Vector3 armAlong = Vector3.right;
            [Tooltip("The wall across the gate while it is shut.")]
            public BoxCollider block;
            public Renderer stop, go;
            [Tooltip("Seconds into the timetable this gate opens.")]
            public float offset;
        }

        [SerializeField] ParkingHallView hall;
        [SerializeField] Gate[] gates = Array.Empty<Gate>();
        [SerializeField] Transform radar, sock;
        [SerializeField] Renderer beacon;
        [SerializeField] Transform jet;
        [Tooltip("World: where the airliner waits, a point down the runway it rolls toward, and the way its nose points in the model.")]
        [SerializeField] Vector3 jetFrom, jetToward, jetNose = Vector3.forward;

#if UNITY_EDITOR
        public void Configure(ParkingHallView hall, Gate[] gates, Transform radar, Transform sock, Renderer beacon, Transform jet,
            Vector3 jetFrom, Vector3 jetToward, Vector3 jetNose)
        {
            this.hall = hall;
            this.gates = gates;
            this.radar = radar;
            this.sock = sock;
            this.beacon = beacon;
            this.jet = jet;
            this.jetFrom = jetFrom;
            this.jetToward = jetToward;
            this.jetNose = jetNose;
        }
#endif

        Quaternion[] boomRest = Array.Empty<Quaternion>();
        Vector3[] liftAxis = Array.Empty<Vector3>();
        int[] beeped = Array.Empty<int>();
        Quaternion radarRest, sockRest, jetRest;
        Vector3 jetDir = Vector3.forward;
        Renderer[] jetLooks = Array.Empty<Renderer>();
        AudioSource jetRoar;
        bool jetShown = true;
        readonly Collider[] hits = new Collider[16];
        readonly Dictionary<int, (GameObject beam, Material material)> beams = new();

        /// <summary>True while this gate's timetable has it open at <paramref name="now"/> (the same on every machine)</summary>
        public static bool OpenAt(double now, float offset) => Into(now, offset) < OpenTime;

        static float Into(double now, float offset)
        {
            double t = (now - offset) % Period;
            return (float)(t < 0 ? t + Period : t);
        }

        void Awake()
        {
            boomRest = new Quaternion[gates.Length];
            liftAxis = new Vector3[gates.Length];
            beeped = new int[gates.Length];
            for (int i = 0; i < gates.Length; i++)
            {
                var gate = gates[i];
                beeped[i] = -1;
                if (gate.boom) boomRest[i] = gate.boom.rotation;
                Vector3 along = Vector3.ProjectOnPlane(gate.armAlong, Vector3.up);
                // a turn about this lifts the arm's tip
                liftAxis[i] = Vector3.Cross(along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.right, Vector3.up);
            }
            if (radar) radarRest = radar.rotation;
            if (sock) sockRest = sock.rotation;
            if (jet)
            {
                jetRest = jet.rotation;
                Vector3 run = Vector3.ProjectOnPlane(jetToward - jetFrom, Vector3.up);
                jetDir = run.sqrMagnitude > 1e-4f ? run.normalized : Vector3.forward;
                jetLooks = jet.GetComponentsInChildren<Renderer>(true);
                jetRoar = jet.gameObject.AddComponent<AudioSource>();
                jetRoar.clip = SoundBank.Gust;
                jetRoar.loop = true;
                jetRoar.spatialBlend = 1f;
                jetRoar.minDistance = 60f;
                jetRoar.maxDistance = 900f;
                jetRoar.rolloffMode = AudioRolloffMode.Linear;
                jetRoar.pitch = 0.6f;
                jetRoar.volume = 0f;
                jetRoar.dopplerLevel = 0f;
                jetRoar.playOnAwake = false;
            }
            Place(Now(false));
            Shut(Now(true));
        }

        void OnDestroy()
        {
            foreach (var b in beams.Values) if (b.material) Destroy(b.material);
            beams.Clear();
        }

        // the round's clock: the server's while a game is on, so every machine moves the gates alike
        static double Now(bool physics)
        {
            var network = NetworkManager.Singleton;
            if (network && network.IsListening) return physics ? network.ServerTime.FixedTime : network.ServerTime.Time;
            return physics ? Time.fixedTimeAsDouble : Time.timeAsDouble;
        }

        void FixedUpdate() => Shut(Now(true));

        // the wall across a shut gate. It comes on with the timetable, but never onto a car this machine drives: it waits until the gateway is clear
        void Shut(double now)
        {
            for (int i = 0; i < gates.Length; i++)
            {
                var block = gates[i].block;
                if (!block) continue;
                float into = Into(now, gates[i].offset);
                bool shut = into >= OpenTime || into < LiftTime * ShutUntil;
                if (!shut)
                {
                    if (block.enabled) block.enabled = false;
                    continue;
                }
                if (block.enabled || Occupied(block)) continue;
                block.enabled = true;
            }
        }

        bool Occupied(BoxCollider block)
        {
            var t = block.transform;
            Vector3 half = Vector3.Scale(block.size, t.lossyScale) * 0.5f + new Vector3(0f, 0f, 1.2f);
            int count = Physics.OverlapBoxNonAlloc(t.TransformPoint(block.center), half, hits, t.rotation, ~0, QueryTriggerInteraction.Ignore);
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                var body = hits[i].attachedRigidbody;
                hits[i] = null;
                if (body && !body.isKinematic) any = true;
            }
            return any;
        }

        void Update()
        {
            double now = Now(false);
            Place(now);
            Beams();
        }

        void Place(double now)
        {
            for (int i = 0; i < gates.Length; i++)
            {
                var gate = gates[i];
                float into = Into(now, gate.offset);
                bool open = into < OpenTime;
                float up = 0f;
                if (open) up = Mathf.Clamp01(into / LiftTime) * (1f - Mathf.Clamp01((into - (OpenTime - LiftTime)) / LiftTime));
                float eased = up * up * (3f - 2f * up);
                if (gate.boom) gate.boom.rotation = Quaternion.AngleAxis(ArmLift * eased, liftAxis[i]) * boomRest[i];

                bool warning = open && into >= OpenTime - WarnTime;
                bool green = open && !warning;
                if (gate.go) gate.go.enabled = green;
                if (gate.stop) gate.stop.enabled = !open || (warning && Mathf.Repeat(into * 3f, 1f) < 0.55f);
                int beep = warning ? Mathf.FloorToInt((into - (OpenTime - WarnTime)) / BeepEvery) : -1;
                if (beep != beeped[i])
                {
                    beeped[i] = beep;
                    if (beep >= 0 && gate.boom) SoundBank.PlayAt(SoundBank.Beep, gate.boom.position, 0.55f);
                }
            }

            float t = (float)(now % 3600.0);
            if (radar) radar.rotation = Quaternion.AngleAxis(t * 30f % 360f, Vector3.up) * radarRest;
            if (beacon) beacon.enabled = Mathf.Repeat(t, 1.6f) < 0.5f;
            if (sock)
                sock.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 0.37f) * 16f + Mathf.Sin(t * 1.3f) * 5f, Vector3.up)
                                * Quaternion.AngleAxis(Mathf.Sin(t * 2.1f) * 4f, sockRest * Vector3.forward) * sockRest;
            Jet(now);
        }

        // the airliner's whole run from the clock alone: nothing here but looks
        void Jet(double now)
        {
            if (!jet) return;
            float t = (float)(now % JetPeriod) - JetHold;
            bool shown = t < JetRoll + JetFly;
            if (shown != jetShown)
            {
                jetShown = shown;
                foreach (var r in jetLooks) if (r) r.enabled = shown;
            }
            float along = 0f, height = 0f, pitch = 0f, power = 0f;
            float speed = JetAccel * JetRoll;
            if (t > 0f && t <= JetRoll)
            {
                along = 0.5f * JetAccel * t * t;
                power = 0.4f + 0.6f * t / JetRoll;
            }
            else if (t > JetRoll)
            {
                float u = t - JetRoll;
                float nose = Mathf.Clamp01(u / JetRotate);
                float rise = speed * Mathf.Sin(JetClimb * Mathf.Deg2Rad);
                along = 0.5f * JetAccel * JetRoll * JetRoll + speed * u;
                height = rise * (u < JetRotate ? u * u / (2f * JetRotate) : u - JetRotate * 0.5f);
                pitch = JetClimb * nose;
                power = 1f;
            }
            Vector3 side = Vector3.Cross(Vector3.up, jetDir);
            var heading = Quaternion.AngleAxis(-pitch, side) * Quaternion.FromToRotation(Vector3.ProjectOnPlane(jetNose, Vector3.up).normalized, jetDir);
            jet.SetPositionAndRotation(jetFrom + jetDir * along + Vector3.up * height, heading * jetRest);
            if (!jetRoar) return;
            float volume = shown ? 0.7f * power : 0f;
            jetRoar.volume = volume;
            jetRoar.pitch = 0.45f + 0.35f * power;
            if (volume > 0.01f && !jetRoar.isPlaying) jetRoar.Play();
            else if (volume <= 0.01f && jetRoar.isPlaying) jetRoar.Stop();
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

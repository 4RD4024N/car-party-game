using System;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// SAVAŞ YARIŞI's "Askeri Poligon": what moves on the proving ground, none of it touching a car (nothing here has a
    /// collider): the target dummies sliding across the start straight on their rails and dropping flat at each end of a
    /// run, the radar, the amber beacons on the hangar, the range's flags, the patrol helicopter, the hangar's one bad lamp and
    /// the mast's red light. All on the shared clock (<see cref="PortClock"/>), so every machine sees the same.
    /// </summary>
    public class CombatPoligonShow : MonoBehaviour
    {
        [Serializable]
        public class Dummy
        {
            public Transform trolley, board;
            [Tooltip("The rail's ends (world).")]
            public Vector3 from, to;
            [Tooltip("Seconds for a run there and back.")]
            public float period = 8f;
            [Tooltip("Dummies on one rail share it: this one's share, of how many; they run together, never meeting.")]
            public int slot, slots = 1;
            public Quaternion boardRest = Quaternion.identity;
        }

        const float BoardLift = 0.34f; // the board's hinge over the trolley's foot
        const float RotorLift = 0.55f; // the rotor over the helicopter's mast foot
        const float FlatAngle = 82f;

        [SerializeField] Dummy[] dummies = Array.Empty<Dummy>();
        [SerializeField] Transform radar;
        [SerializeField] Transform[] beacons = Array.Empty<Transform>();
        [SerializeField] Transform[] flags = Array.Empty<Transform>();
        [SerializeField] Transform heli, heliRotor;
        [SerializeField] Vector3 heliCentre;
        [SerializeField] float heliRadius = 240f;
        [SerializeField] Light[] hangarLamps = Array.Empty<Light>();
        [SerializeField] Renderer mastLight;

        Quaternion radarRest, heliRest, rotorRest;
        Quaternion[] beaconRest = Array.Empty<Quaternion>(), flagRest = Array.Empty<Quaternion>();
        float lampIntensity;

#if UNITY_EDITOR
        /// <summary>Editor (the map's builder): what it moves.</summary>
        public void Setup(Dummy[] dummies, Transform radar, Transform[] beacons, Transform[] flags, Transform heli, Transform heliRotor,
            Vector3 heliCentre, float heliRadius, Light[] hangarLamps, Renderer mastLight)
        {
            this.dummies = dummies;
            this.radar = radar;
            this.beacons = beacons;
            this.flags = flags;
            this.heli = heli;
            this.heliRotor = heliRotor;
            this.heliCentre = heliCentre;
            this.heliRadius = heliRadius;
            this.hangarLamps = hangarLamps;
            this.mastLight = mastLight;
        }
#endif

        void Awake()
        {
            radarRest = radar ? radar.rotation : Quaternion.identity;
            heliRest = heli ? heli.rotation : Quaternion.identity;
            rotorRest = heliRotor ? heliRotor.rotation : Quaternion.identity;
            beaconRest = new Quaternion[beacons.Length];
            for (int i = 0; i < beacons.Length; i++) beaconRest[i] = beacons[i] ? beacons[i].rotation : Quaternion.identity;
            flagRest = new Quaternion[flags.Length];
            for (int i = 0; i < flags.Length; i++) flagRest[i] = flags[i] ? flags[i].rotation : Quaternion.identity;
            lampIntensity = hangarLamps.Length > 0 && hangarLamps[0] ? hangarLamps[0].intensity : 0f;
        }

        void Update()
        {
            float t = PortClock.Now;
            foreach (var dummy in dummies) MoveDummy(dummy, t);

            if (radar) radar.rotation = Quaternion.AngleAxis(t * 48f, Vector3.up) * radarRest;
            for (int i = 0; i < beacons.Length; i++)
                if (beacons[i]) beacons[i].rotation = Quaternion.AngleAxis(t * 210f + i * 90f, Vector3.up) * beaconRest[i];
            // The range's flags in the steppe's gusts.
            for (int i = 0; i < flags.Length; i++)
                if (flags[i]) flags[i].rotation = Quaternion.AngleAxis(Mathf.Sin(t * 2.3f + i * 1.7f) * 10f + Mathf.Sin(t * 5.1f + i) * 5f, Vector3.up) * flagRest[i];

            MoveHeli(t);

            // Every lamp steady but one, which stutters.
            for (int i = 0; i < hangarLamps.Length; i++)
            {
                if (!hangarLamps[i]) continue;
                bool bad = i == hangarLamps.Length / 2;
                hangarLamps[i].intensity = bad && Mathf.PerlinNoise(t * 4f, 3.1f) < 0.38f ? lampIntensity * 0.15f : lampIntensity;
            }
            if (mastLight) mastLight.enabled = Mathf.Repeat(t, 1.6f) < 0.5f;
        }

        // There, a wait with the board down, back, a wait: the board drops flat in the waits (a range's pop-up target).
        static void MoveDummy(Dummy d, float t)
        {
            if (!d.trolley || !d.board) return;
            float u = Mathf.Repeat(t / Mathf.Max(1f, d.period), 1f);
            const float run = 0.38f, wait = 0.12f;
            float along, down = 0f;
            if (u < run) along = Mathf.SmoothStep(0f, 1f, u / run);
            else if (u < run + wait)
            {
                along = 1f;
                down = Mathf.Sin((u - run) / wait * Mathf.PI);
            }
            else if (u < run + wait + run) along = 1f - Mathf.SmoothStep(0f, 1f, (u - run - wait) / run);
            else
            {
                along = 0f;
                down = Mathf.Sin((u - run - wait - run) / wait * Mathf.PI);
            }
            int slots = Mathf.Max(1, d.slots);
            Vector3 at = Vector3.Lerp(d.from, d.to, (d.slot + along) / slots);
            d.trolley.position = at;
            d.board.position = at + Vector3.up * BoardLift;
            Vector3 rail = d.to - d.from;
            d.board.rotation = Quaternion.AngleAxis(down * FlatAngle, rail.sqrMagnitude > 0.01f ? rail.normalized : Vector3.forward) * d.boardRest;
        }

        // A wide slow round over the range, leaning into it, rising and sinking a little.
        void MoveHeli(float t)
        {
            if (!heli) return;
            // About 31 m/s whatever the radius (7.5 degrees a second on the old 240 m round).
            float degreesPerSecond = 1800f / Mathf.Max(60f, heliRadius);
            float angle = t * degreesPerSecond * Mathf.Deg2Rad;
            var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * heliRadius;
            var tangent = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            Vector3 at = heliCentre + offset + Vector3.up * (Mathf.Sin(t * 0.31f) * 4f);
            float heading = Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg;
            var lean = Quaternion.AngleAxis(-6f, tangent);
            heli.SetPositionAndRotation(at, lean * Quaternion.AngleAxis(heading, Vector3.up) * heliRest);
            if (heliRotor)
                heliRotor.SetPositionAndRotation(at + lean * Vector3.up * RotorLift,
                    lean * Quaternion.AngleAxis(t * 760f, Vector3.up) * rotorRest);
        }
    }
}

using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Cranes swing on green, ease to a stop on amber, freeze on red; driven by a clock built from the host's phase ends so every machine agrees</summary>
    public sealed class RedLightSiteDeckRig : MonoBehaviour
    {
        const float SlewLimit = 14f;  // degrees/s; catches up after a jump
        const float EaseIn = 0.6f;
        const float TiltPerDegree = 0.8f, MaxTilt = 6f;

        sealed class Crane
        {
            public Transform Pivot, View;
            public Rigidbody Body;
            public Vector3 Tower;
            public float Radius, LoadY, Middle, Swing, Period, Phase;
            public float Yaw, LastYaw, Tilt;
        }

        readonly List<Crane> cranes = new();
        readonly List<Transform> spinners = new();
        readonly List<Renderer> beacons = new();
        Transform hoist;
        float hoistLow, hoistHigh;
        Material beaconOn, beaconOff;
        bool beaconLit;

        int shownPhase = RedLightMode.Idle;
        double shownStart, shownEnd;
        double banked;
        bool startKnown;

        public int LoadCount => cranes.Count;

        public Vector3 LoadPosition(int i) => cranes[i].Body.position;

        public void AddCrane(Transform pivot, Rigidbody body, Transform view, Vector3 tower, float radius, float loadY, float middle, float swing, float period, float phase)
        {
            cranes.Add(new Crane
            {
                Pivot = pivot, Body = body, View = view, Tower = tower, Radius = radius, LoadY = loadY, Middle = middle, Swing = swing,
                Period = period, Phase = phase, Yaw = middle, LastYaw = middle,
            });
        }

        public void AddSpinner(Transform spinner) => spinners.Add(spinner);

        public void AddHoist(Transform cage, float low, float high)
        {
            hoist = cage;
            hoistLow = low;
            hoistHigh = high;
        }

        public void AddBeacon(GameObject lamp)
        {
            var renderer = lamp.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!beaconOn)
            {
                beaconOn = ArenaKit.Glow(new Color(1f, 0.15f, 0.1f), 3f);
                beaconOff = ArenaKit.Lit(new Color(0.3f, 0.06f, 0.05f));
            }
            renderer.sharedMaterial = beaconOff;
            beacons.Add(renderer);
        }

        void OnDestroy()
        {
            if (beaconOn) Destroy(beaconOn);
            if (beaconOff) Destroy(beaconOff);
        }

        static double Eased(double seconds) => seconds < EaseIn ? seconds * seconds / (2.0 * EaseIn) : seconds - EaseIn * 0.5;

        double SwingClock()
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool live = net && gm && gm.IsSpawned && gm.Mode is RedLightMode && gm.State == GameState.Playing;
            int phase = live ? net.Phase : RedLightMode.Idle;
            double now = net ? net.ServerNow : Time.timeAsDouble;

            if (phase != shownPhase)
            {
                if (shownPhase == RedLightMode.Green)
                {
                    banked = startKnown ? banked + Eased(shownEnd - shownStart) : 0.0;
                    startKnown = true;
                }
                else if (shownPhase == RedLightMode.Amber) banked += (shownEnd - shownStart) * 0.5;

                shownStart = shownEnd;
                shownEnd = live ? now + net.PhaseRemaining : now;
                shownPhase = phase;
                if (phase == RedLightMode.Idle)
                {
                    banked = 0.0;
                    startKnown = false;
                }
            }

            switch (phase)
            {
                case RedLightMode.Green:
                    return startKnown ? banked + Eased(System.Math.Max(0.0, now - shownStart)) : now - shownEnd;
                case RedLightMode.Amber:
                    double span = System.Math.Max(0.01, shownEnd - shownStart);
                    double t = System.Math.Clamp(now - shownStart, 0.0, span);
                    return banked + t - t * t / (2.0 * span);
                default:
                    return banked;
            }
        }

        void FixedUpdate()
        {
            double clock = SwingClock();
            float dt = Time.fixedDeltaTime;
            foreach (var crane in cranes)
            {
                float wave = Mathf.Sin((float)(clock * 2.0 * System.Math.PI / crane.Period) + crane.Phase);
                float want = crane.Middle + crane.Swing * wave;
                crane.LastYaw = crane.Yaw;
                crane.Yaw = Mathf.MoveTowardsAngle(crane.Yaw, want, SlewLimit * dt);
                Quaternion turn = Quaternion.Euler(0f, crane.Yaw, 0f);
                crane.Body.MovePosition(new Vector3(crane.Tower.x, crane.LoadY, crane.Tower.z) + turn * Vector3.forward * crane.Radius);
                crane.Body.MoveRotation(turn);
                // look only: the collider stays square
                float rate = Mathf.DeltaAngle(crane.LastYaw, crane.Yaw) / dt;
                crane.Tilt = Mathf.Lerp(crane.Tilt, Mathf.Clamp(rate * TiltPerDegree, -MaxTilt, MaxTilt), 3f * dt);
            }
        }

        void Update()
        {
            float blend = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            foreach (var crane in cranes)
            {
                crane.Pivot.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(crane.LastYaw, crane.Yaw, blend), 0f);
                crane.View.localRotation = Quaternion.Euler(0f, 0f, crane.Tilt);
            }

            float dt = Time.deltaTime;
            foreach (var spinner in spinners)
                spinner.Rotate(0f, 110f * dt, 0f, Space.Self);

            if (hoist)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 0.13f);
                Vector3 at = hoist.position;
                at.y = Mathf.Lerp(hoistLow, hoistHigh, Mathf.SmoothStep(0f, 1f, k));
                hoist.position = at;
            }

            bool lit = Mathf.Repeat(Time.time, 1.4f) < 0.5f;
            if (lit != beaconLit)
            {
                beaconLit = lit;
                foreach (var beacon in beacons) beacon.sharedMaterial = lit ? beaconOn : beaconOff;
            }
        }
    }
}

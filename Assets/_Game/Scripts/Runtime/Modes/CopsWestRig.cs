using System;
using System.Reflection;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Map_Cops_West movers: mine carts in the tunnels and the small life (wheel, windmill, flag, tumbleweeds, falls); runs on the server clock, nothing synced</summary>
    public class CopsWestRig : MonoBehaviour
    {
        [Serializable]
        public class Cart
        {
            public Transform cart;
            public Vector3 a, b;
            [NonSerialized] public Rigidbody body;
        }

        [Serializable]
        public class Spinner
        {
            public Transform part;
            [Tooltip("The axis in world space.")]
            public Vector3 axis = Vector3.up;
            [Tooltip("Degrees a second it turns (0: it only swings).")]
            public float speed;
            [Tooltip("Degrees it swings each way, and how many swings a second.")]
            public float swing, swingRate;
            public float phase;
            [NonSerialized] public Quaternion rest;
        }

        [Serializable]
        public class Drift
        {
            public Transform part;
            public Vector3 a, b;
            [Tooltip("Seconds from a to b.")]
            public float seconds = 20f;
            [Tooltip("Share of the trip it starts at.")]
            public float phase;
            [Tooltip("Radius it rolls on (m), bouncing as it goes; 0: it slides.")]
            public float roll;
            [NonSerialized] public Quaternion rest;
            [NonSerialized] public Vector3 restScale;
        }

        const float CartTravel = 8f;    // s from one end to the other
        const float CartRest = 2.5f;    // s it stands at each end

        [SerializeField] Cart[] carts = Array.Empty<Cart>();
        [Tooltip("The carts in tunnel A start half a run after those in B (the pair moves together).")]
        [SerializeField] float[] cartPhases = Array.Empty<float>();
        [SerializeField] Spinner[] spinners = Array.Empty<Spinner>();
        [SerializeField] Drift[] drifts = Array.Empty<Drift>();
        [SerializeField] Light[] lamps = Array.Empty<Light>();
        [SerializeField] Transform[] flames = Array.Empty<Transform>();

        float[] lampBase;
        Vector3[] flameScale;

#if UNITY_EDITOR
        public void Configure(Cart[] carts, float[] cartPhases, Spinner[] spinners, Drift[] drifts, Light[] lamps, Transform[] flames)
        {
            this.carts = carts;
            this.cartPhases = cartPhases;
            this.spinners = spinners;
            this.drifts = drifts;
            this.lamps = lamps;
            this.flames = flames;
        }
#endif

        static double Clock(bool fixedStep)
        {
            var network = NetworkManager.Singleton;
            if (network && network.IsListening) return fixedStep ? network.ServerTime.FixedTime : network.ServerTime.Time;
            return fixedStep ? Time.fixedTimeAsDouble : Time.timeAsDouble;
        }

        // the mode caches map markers; forget them as this map comes and goes (reached by name, like MapLinks)
        static void ForgetModeLookups()
        {
            var mode = FindAnyObjectByType<CopsAndRobbersMode>(FindObjectsInactive.Include);
            if (!mode) return;
            foreach (string name in new[] { "navigation", "water", "hideout", "hideoutKnown" })
            {
                var field = typeof(CopsAndRobbersMode).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null) field.SetValue(mode, field.FieldType.IsValueType ? Activator.CreateInstance(field.FieldType) : null);
            }
        }

        void OnDestroy() => ForgetModeLookups();

        void Awake()
        {
            ForgetModeLookups();
            foreach (var c in carts)
            {
                if (!c.cart) continue;
                c.body = c.cart.GetComponent<Rigidbody>();
                Fx.SurfaceLibrary.AttachToObject(c.cart.gameObject);
            }
            foreach (var s in spinners) if (s.part) s.rest = s.part.rotation;
            foreach (var d in drifts)
            {
                if (!d.part) continue;
                d.rest = d.part.rotation;
                d.restScale = d.part.localScale;
            }
            flameScale = new Vector3[flames.Length];
            for (int i = 0; i < flames.Length; i++) if (flames[i]) flameScale[i] = flames[i].localScale;
            lampBase = new float[lamps.Length];
            for (int i = 0; i < lamps.Length; i++) if (lamps[i]) lampBase[i] = lamps[i].intensity;
        }

        void FixedUpdate()
        {
            double time = Clock(true);
            for (int i = 0; i < carts.Length; i++)
            {
                var c = carts[i];
                if (!c.body) continue;
                float phase = i < cartPhases.Length ? cartPhases[i] : 0f;
                c.body.MovePosition(Vector3.Lerp(c.a, c.b, CartAt(time, phase)));
            }
        }

        static float CartAt(double time, float phase)
        {
            float period = 2f * (CartTravel + CartRest);
            float t = (float)((time + phase * period) % period);
            if (t < CartRest) return 0f;
            t -= CartRest;
            if (t < CartTravel) return Mathf.SmoothStep(0f, 1f, t / CartTravel);
            t -= CartTravel;
            if (t < CartRest) return 1f;
            t -= CartRest;
            return Mathf.SmoothStep(1f, 0f, t / CartTravel);
        }

        void Update()
        {
            double time = Clock(false);
            foreach (var s in spinners)
            {
                if (!s.part) continue;
                float angle = (float)((time * s.speed) % 360.0);
                if (s.swing != 0f) angle += s.swing * Mathf.Sin((float)((time * s.swingRate + s.phase) % 1.0) * Mathf.PI * 2f);
                s.part.rotation = Quaternion.AngleAxis(angle, s.axis) * s.rest;
            }
            foreach (var d in drifts)
            {
                if (!d.part) continue;
                float share = (float)((time / Mathf.Max(0.1f, d.seconds) + d.phase) % 1.0);
                Vector3 at = Vector3.Lerp(d.a, d.b, share);
                if (d.roll > 0f)
                {
                    at.y += Mathf.Abs(Mathf.Sin(share * d.seconds * 2.7f)) * 0.55f;
                    Vector3 way = d.b - d.a;
                    way.y = 0f;
                    Vector3 axis = Vector3.Cross(Vector3.up, way.normalized);
                    float turned = share * way.magnitude / d.roll * Mathf.Rad2Deg;
                    d.part.rotation = Quaternion.AngleAxis(turned, axis) * d.rest;
                    // grows in and fades out at the ends of its way, so it never pops back across the map
                    float size = Mathf.Clamp01(Mathf.Min(share, 1f - share) * 25f);
                    d.part.localScale = d.restScale * size;
                }
                d.part.position = at;
            }
            for (int i = 0; i < lamps.Length; i++)
            {
                if (!lamps[i]) continue;
                float flicker = Mathf.PerlinNoise((float)(time % 1000.0) * 3f, i * 7.3f);
                lamps[i].intensity = lampBase[i] * (0.8f + 0.35f * flicker);
            }
            for (int i = 0; i < flames.Length; i++)
            {
                if (!flames[i]) continue;
                float n = Mathf.PerlinNoise((float)(time % 1000.0) * 6f, i * 3.1f);
                flames[i].localScale = Vector3.Scale(flameScale[i], new Vector3(0.9f + 0.2f * n, 0.75f + 0.55f * n, 0.9f + 0.2f * n));
            }
        }
    }
}

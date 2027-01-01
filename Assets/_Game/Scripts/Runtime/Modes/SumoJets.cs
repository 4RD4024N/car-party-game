using System;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Places on the floor where something comes with force: water through a dam's gates, fire up through a pad's gratings. It pushes the cars
    /// that are simulated here.</summary>
    public sealed class SumoJets : SumoStage
    {
        const float WarnTime = 3.2f, Swell = 0.5f, Ebb = 0.9f;

        [Serializable]
        public class Zone
        {
            public Vector3 middle, size;    // the map's own metres; middle is on the floor
            public float yaw;
            public Vector3 push;            // m/s², along the zone's own axes
            public Renderer[] shows;        // drawn by _Strength (fire) or by _Front and _Tail (water)
            public Transform gate;          // goes up before it comes
        }

        [SerializeField] Zone[] zones;
        [SerializeField] bool water;
        [SerializeField] float run = 60f;       // m the water goes
        [SerializeField] float lasts = 3.2f, gateLift = 3f;
        [SerializeField] int few = 2;

        GameObject[] marks;
        Material[] looks;
        MaterialPropertyBlock block;
        Light flare;
        bool struck;
        float spray;
        static readonly int StrengthId = Shader.PropertyToID("_Strength"), FrontId = Shader.PropertyToID("_Front"), TailId = Shader.PropertyToID("_Tail");

        public void Configure(Zone[] zones, bool water, float run, float lasts, float gateLift, int few) =>
            (this.zones, this.water, this.run, this.lasts, this.gateLift, this.few) = (zones, water, run, lasts, gateLift, few);

        public override ArenaHazard Next(float quick) => new()
        {
            Kind = ArenaHazard.Stage, Warn = WarnTime, Duration = lasts, A = transform.position, B = new Vector3(Pick(zones.Length, quick > 1f ? few + 1 : few), 0f, 0f),
        };

        /// <summary>How hard it comes <paramref name="t"/> s after it breaks out, 0..1.</summary>
        public static float Force(float t, float duration) => t < 0f || t > duration ? 0f : Mathf.Clamp01(t / Swell) * Mathf.Clamp01((duration - t) / Ebb);

        bool Has(int i) => ((int)Now.B.x & 1 << i) != 0;

        protected override void Announce()
        {
            struck = false;
            SoundBank.PlayAt(SoundBank.Alarm, transform.position, 0.9f);
            Clear();
            marks = new GameObject[zones.Length];
            looks = new Material[zones.Length];
            for (int i = 0; i < zones.Length; i++)
            {
                if (!Has(i)) continue;
                var zone = zones[i];
                marks[i] = Lane(transform.TransformPoint(zone.middle), transform.rotation * Quaternion.Euler(0f, zone.yaw, 0f), new Vector2(zone.size.x, zone.size.z), out looks[i]);
            }
        }

        void Clear()
        {
            if (marks == null) return;
            foreach (var mark in marks)
                if (mark) Destroy(mark);
            foreach (var look in looks)
                if (look) Destroy(look);
            marks = null;
        }

        void FixedUpdate()
        {
            if (!Playing(out float t))
            {
                Clear();
                return;
            }
            float force = Force(t, Now.Duration);
            if (force <= 0f) return;
            foreach (var car in CarController.All)
            {
                if (!car || !car.Simulate || !car.IsInWorld || !car.Body) continue;
                Vector3 at = transform.InverseTransformPoint(car.transform.position);
                for (int i = 0; i < zones.Length; i++)
                {
                    if (!Has(i)) continue;
                    var zone = zones[i];
                    var turn = Quaternion.Euler(0f, zone.yaw, 0f);
                    Vector3 off = Quaternion.Inverse(turn) * (at - zone.middle);
                    if (Mathf.Abs(off.x) > zone.size.x * 0.5f || Mathf.Abs(off.z) > zone.size.z * 0.5f || off.y < -1f || off.y > zone.size.y) continue;
                    // the water is not there yet
                    if (water && (off.z + zone.size.z * 0.5f) > Front(t)) continue;
                    car.Body.AddForce(transform.rotation * (turn * zone.push) * force, ForceMode.Acceleration);
                    break;
                }
            }
        }

        const float WaterSpeed = 26f;
        static float Front(float t) => WaterSpeed * Mathf.Max(0f, t);

        void Update()
        {
            bool on = Now.Kind == ArenaHazard.Stage && PartyModeNet.Instance;
            float t = on ? (float)(PartyModeNet.Instance.ServerNow - Now.StartsAt) : 1000f;
            float force = on ? Force(t, Now.Duration) : 0f;
            block ??= new MaterialPropertyBlock();
            for (int i = 0; i < zones.Length; i++)
            {
                bool mine = on && Has(i);
                bool shown = mine && t > 0f && t < Now.Duration + (water ? run / WaterSpeed : 0f);
                float front = Front(t), tail = Front(t - Now.Duration + 0.6f);
                block.SetFloat(StrengthId, mine ? force : 0f);
                block.SetFloat(FrontId, front);
                block.SetFloat(TailId, tail);
                foreach (var show in zones[i].shows)
                {
                    show.enabled = shown;
                    show.SetPropertyBlock(block);
                }
                if (zones[i].gate)
                {
                    float open = !mine ? 0f : Smooth((t + 1.2f) / 1.4f) * (1f - Smooth((t - Now.Duration + 0.4f) / 1.8f));
                    zones[i].gate.localPosition = Vector3.up * gateLift * open;
                }
                if (marks != null && marks[i])
                {
                    Pulse(looks[i], Mathf.Clamp01(1f + t / WarnTime));
                    if (t > 0f) Destroy(marks[i]);
                }
            }
            if (!water) Flare(force);
            if (!on || t < 0f || t > Now.Duration) return;
            if (!struck)
            {
                struck = true;
                if (t < 1f)
                {
                    SoundBank.PlayAt(water ? SoundBank.Gust : SoundBank.Launch, transform.position, 1f);
                    SoundBank.PlayAt(water ? SoundBank.Splat : SoundBank.Explosion, transform.position, water ? 0.7f : 0.6f);
                }
            }
            if ((spray -= Time.deltaTime) > 0f) return;
            spray = water ? 0.045f : 0.07f;
            for (int i = 0; i < zones.Length; i++)
            {
                if (!Has(i)) continue;
                var zone = zones[i];
                float z = water ? Mathf.Min(Front(t), zone.size.z) - UnityEngine.Random.Range(0f, 5f) : UnityEngine.Random.Range(0f, zone.size.z);
                Vector3 at = zone.middle + Quaternion.Euler(0f, zone.yaw, 0f) * new Vector3(UnityEngine.Random.Range(-0.5f, 0.5f) * zone.size.x, 0.4f, z - zone.size.z * 0.5f);
                if (water)
                {
                    var white = new Color(0.88f, 0.95f, 0.98f, 0.34f);
                    float front = Front(t);
                    // thrown up along its head, boiling out under the gate, smoking where it goes over the edge
                    if (front < zone.size.z + 4f) FxBursts.Splash(transform.TransformPoint(at + Vector3.up * 1.1f), 3.4f, white);
                    var turn = Quaternion.Euler(0f, zone.yaw, 0f);
                    float across = UnityEngine.Random.Range(-0.5f, 0.5f) * zone.size.x;
                    FxBursts.Splash(transform.TransformPoint(zone.middle + turn * new Vector3(across, 1f, -zone.size.z * 0.5f)), 2.4f, white);
                    if (front > zone.size.z && UnityEngine.Random.value < 0.5f)
                        FxBursts.Splash(transform.TransformPoint(zone.middle + turn * new Vector3(-across, 0.6f, zone.size.z * 0.5f)), 3.8f, white);
                }
                else FxBursts.Burst(transform.TransformPoint(at), 1.6f, new Color(1f, 0.6f, 0.2f), 6);
            }
        }

        // the fire lights the pad
        void Flare(float force)
        {
            if (!flare)
            {
                if (force <= 0f) return;
                flare = new GameObject("Stage flare").AddComponent<Light>();
                flare.transform.SetParent(transform, false);
                flare.transform.localPosition = new Vector3(0f, 9f, 0f);
                flare.type = LightType.Point;
                flare.range = 60f;
                flare.color = new Color(1f, 0.62f, 0.3f);
            }
            flare.enabled = force > 0f;
            flare.intensity = 260f * force * (0.85f + 0.15f * Mathf.Sin(Time.time * 41f));
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Clear();
        }
    }
}

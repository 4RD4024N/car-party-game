using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves in "Korsan Koyu": palms and sails swaying, boats riding, gulls wheeling, the skull's eyes and the lanterns
    /// breathing, rings on the lagoon; and the lagoon on the cars: on any machine the shallows take the speed of the car
    /// simulated there, and throw up spray round every car in them. Only looks and each machine's own car, so nothing is
    /// networked.
    /// </summary>
    public sealed class CtfPirateRig : MonoBehaviour
    {
        // The share of the speed over WadeFree the water takes per second.
        const float WadeDrag = 0.8f;
        const float WadeFree = 8f;
        const int MaxRipples = 14;

        struct Swayer
        {
            public Transform transform;
            public Quaternion rest;
            public float phase, pitch, roll, speed;
        }

        struct Bobber
        {
            public Transform transform;
            public Vector3 rest;
            public Quaternion turn;
            public float phase, height;
        }

        struct Gull
        {
            public Transform transform;
            public Vector3 middle;
            public float radius, speed, phase;
        }

        struct Glow
        {
            public Material material;
            public Color color;
            public float low, high, phase;
        }

        struct Lamp
        {
            public Light light;
            public float level, seed;
        }

        struct Ripple
        {
            public Transform ring;
            public Material material;
            public float born, size;
        }

        sealed class Wader
        {
            public Vector3 last;
            public bool seen, wet;
            public float nextSpray, nextSound;
        }

        Vector3 middle;
        readonly List<Swayer> swayers = new();
        readonly List<Bobber> bobbers = new();
        readonly List<Gull> gulls = new();
        readonly List<Glow> glows = new();
        readonly List<Lamp> lamps = new();
        readonly List<Ripple> ripples = new();
        readonly List<Object> owned = new();
        readonly Dictionary<NetworkPlayer, Wader> waders = new();
        ParticleSystem spray;
        float nextShoreRing;

        public void Setup(Vector3 center)
        {
            middle = center;
            var go = ArenaWeather.Snow(transform, center, Vector3.one, 0f);
            if (!go) return;
            spray = go.GetComponent<ParticleSystem>();
            spray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = spray.main;
            main.prewarm = false;
            main.startLifetime = 0.8f;
            main.gravityModifier = 1.1f;
            var noise = spray.noise;
            noise.enabled = false;
            var emission = spray.emission;
            emission.rateOverTime = 0f;
            spray.Play();
        }

        /// <summary>Something made for this arena alone (a mesh, a material): destroyed with it.</summary>
        public void Own(Object thing) => owned.Add(thing);

        public void AddPalm(Transform pivot, Quaternion rest, float phase)
        {
            pivot.rotation = rest;
            swayers.Add(new Swayer { transform = pivot, rest = rest, phase = phase, pitch = 1.5f, roll = 1.9f, speed = 0.9f });
        }

        public void AddSail(Transform pivot, Quaternion rest, float phase)
        {
            pivot.rotation = rest;
            swayers.Add(new Swayer { transform = pivot, rest = rest, phase = phase, pitch = 5f, roll = 1.2f, speed = 1.3f });
        }

        public void AddBobber(Transform body, float phase, float height) =>
            bobbers.Add(new Bobber { transform = body, rest = body.position, turn = body.rotation, phase = phase, height = height });

        public void AddGull(Transform body, Vector3 around, float radius, float speed, float phase) =>
            gulls.Add(new Gull { transform = body, middle = around, radius = radius, speed = speed, phase = phase });

        public void AddGlow(Material material, Color color, float low, float high, float phase) =>
            glows.Add(new Glow { material = material, color = color, low = low, high = high, phase = phase });

        public void AddLamp(Vector3 at, Color color, float range, float level)
        {
            var go = new GameObject("PirateLamp");
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = level;
            light.shadows = LightShadows.None;
            lamps.Add(new Lamp { light = light, level = level, seed = at.x + at.z });
        }

        void Update()
        {
            float t = Time.time;
            foreach (var s in swayers)
                if (s.transform)
                    s.transform.rotation = s.rest * Quaternion.Euler(
                        Mathf.Sin(t * s.speed + s.phase) * s.pitch, 0f, Mathf.Sin(t * s.speed * 0.73f + s.phase * 1.7f) * s.roll);
            foreach (var b in bobbers)
                if (b.transform)
                {
                    b.transform.position = b.rest + Vector3.up * (Mathf.Sin(t * 0.9f + b.phase) * b.height);
                    b.transform.rotation = b.turn * Quaternion.Euler(Mathf.Sin(t * 0.7f + b.phase) * 2f, 0f, Mathf.Sin(t * 1.05f + b.phase) * 3f);
                }
            foreach (var g in gulls)
                if (g.transform)
                {
                    float a = t * g.speed + g.phase;
                    g.transform.position = g.middle + new Vector3(Mathf.Cos(a) * g.radius, Mathf.Sin(a * 2.3f) * 1.4f, Mathf.Sin(a) * g.radius * 0.65f);
                    // Along its circle, banked into it, its wings beating now and then.
                    Vector3 heading = new(-Mathf.Sin(a) * g.speed, 0f, Mathf.Cos(a) * g.speed * 0.65f);
                    float bank = g.speed > 0f ? -14f : 14f;
                    float beat = Mathf.Max(0f, Mathf.Sin(a * 3.1f)) * Mathf.Sin(t * 11f + g.phase) * 8f;
                    if (heading.sqrMagnitude > 1e-6f)
                        g.transform.rotation = Quaternion.LookRotation(heading) * Quaternion.Euler(0f, 0f, bank + beat);
                }
            foreach (var g in glows)
                if (g.material)
                {
                    float k = 0.5f + 0.5f * Mathf.Sin(t * 1.4f + g.phase);
                    ArenaKit.SetGlow(g.material, g.color, Mathf.Lerp(g.low, g.high, k));
                }
            foreach (var l in lamps)
                if (l.light)
                    l.light.intensity = l.level * Mathf.Lerp(0.72f, 1.08f, Mathf.PerlinNoise(t * 2.7f, l.seed));

            if (t >= nextShoreRing)
            {
                nextShoreRing = t + 0.45f;
                float x = Random.Range(-34f, 34f), z = Random.Range(-37f, 37f);
                if (CaptureTheFlagMode.PirateHeight(x, z) < -0.25f) Ring(new Vector3(middle.x + x, 0f, middle.z + z), Random.Range(2.5f, 5f), 0.14f);
            }

            var gm = GameManager.Instance;
            if (gm && gm.IsSpawned && gm.Mode is CaptureTheFlagMode)
                foreach (var p in NetworkPlayer.All)
                    if (p && p.IsInWorld && p.Car) Wade(p, t);
            FadeRings(t);
        }

        void Wade(NetworkPlayer p, float t)
        {
            if (!waders.TryGetValue(p, out var w)) waders[p] = w = new Wader();
            Vector3 position = p.transform.position;
            Vector3 flat = position - w.last;
            flat.y = 0f;
            float dt = Mathf.Max(Time.deltaTime, 1e-3f);
            float speed = w.seen ? Mathf.Min(flat.magnitude / dt, 60f) : 0f;
            w.seen = true;
            w.last = position;

            float ground = CaptureTheFlagMode.PirateHeight(position.x - middle.x, position.z - middle.z);
            // In the water, on its bed: a car on a rope bridge over the same spot stands well above this.
            bool wet = ground < -0.12f && position.y - middle.y < 0.55f && Mathf.Abs(position.x - middle.x) < 72f;

            if (wet && !w.wet && speed > 4f)
            {
                Ring(position, Mathf.Lerp(3.5f, 7f, Mathf.Clamp01(speed / 25f)), 0.3f);
                SoundBank.PlayAt(SoundBank.Splat, position, Mathf.Lerp(0.12f, 0.3f, speed / 28f));
            }
            w.wet = wet;
            if (!wet) return;

            if (speed > 2.5f && t >= w.nextSpray)
            {
                w.nextSpray = t + 0.05f;
                Throw(position, flat / Mathf.Max(flat.magnitude, 1e-3f), speed);
                if (speed > 7f && t >= w.nextSound)
                {
                    w.nextSound = t + 0.55f;
                    SoundBank.PlayAt(SoundBank.Splat, position, Mathf.Lerp(0.08f, 0.2f, speed / 28f));
                }
            }

            // The water takes the speed: wherever the car is simulated, sideways only (a jump keeps its fall).
            if (p.IsOwner && p.Car.GroundedWheelCount > 0)
            {
                Vector3 v = p.Car.Velocity;
                v.y = 0f;
                if (v.sqrMagnitude > WadeFree * WadeFree)
                    p.Car.ApplyKnock(-v * (1f - Mathf.Exp(-WadeDrag * dt)), 0f);
            }
        }

        void Throw(Vector3 position, Vector3 heading, float speed)
        {
            var side = new Vector3(heading.z, 0f, -heading.x);
            float k = Mathf.Clamp01(speed / 22f);
            if (spray)
                foreach (float s in new[] { 1f, -1f })
                {
                    Vector3 from = new Vector3(position.x, middle.y + CaptureTheFlagMode.PirateWaterY + 0.08f, position.z) + side * s * 0.9f - heading * 1.1f;
                    Vector3 up = Vector3.up * Random.Range(1.2f, 2.4f + k * 2.2f);
                    Vector3 away = side * s * Random.Range(0.6f, 2.2f) - heading * Random.Range(0f, 1.6f);
                    var e = new ParticleSystem.EmitParams
                    {
                        position = from,
                        velocity = up + away,
                        startSize = Random.Range(0.18f, 0.32f + k * 0.28f),
                        startLifetime = Random.Range(0.45f, 0.85f),
                        startColor = new Color(0.86f, 0.96f, 1f, 0.7f),
                        applyShapeToPosition = false,
                    };
                    spray.Emit(e, 1);
                }
            if (Random.value < 0.12f) Ring(position, Mathf.Lerp(3f, 6f, k), 0.26f);
        }

        // A ring opening on the water, 3 cm over it, no depth written.
        void Ring(Vector3 position, float size, float alpha)
        {
            if (ripples.Count >= MaxRipples) return;
            var material = ArenaKit.Fade(new Color(0.92f, 0.98f, 1f, alpha));
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.name = "Ripple";
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(position.x, middle.y + CaptureTheFlagMode.PirateWaterY + 0.03f, position.z);
            go.transform.localScale = new Vector3(0.5f, 0.005f, 0.5f);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ripples.Add(new Ripple { ring = go.transform, material = material, born = Time.time, size = size });
        }

        void FadeRings(float t)
        {
            const float Life = 1.5f;
            for (int i = ripples.Count - 1; i >= 0; i--)
            {
                var r = ripples[i];
                float k = (t - r.born) / Life;
                if (k >= 1f || !r.ring)
                {
                    if (r.ring) Destroy(r.ring.gameObject);
                    if (r.material) Destroy(r.material);
                    ripples.RemoveAt(i);
                    continue;
                }
                float width = Mathf.Lerp(0.5f, r.size, Mathf.Sqrt(k));
                r.ring.localScale = new Vector3(width, 0.005f, width);
                Color c = r.material.GetColor("_BaseColor");
                c.a = (1f - k) * (1f - k) * 0.3f;
                ArenaKit.SetColor(r.material, c);
            }
        }

        void OnDestroy()
        {
            foreach (var r in ripples)
                if (r.material) Destroy(r.material);
            foreach (var thing in owned)
                if (thing) Destroy(thing);
            owned.Clear();
        }
    }
}

using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>
    /// The life of <see cref="HauntZooArena"/>, on every machine alike and all of it local looks: fish and a shark in the
    /// aquarium, white birds in the aviary, the sleepers breathing, the blue glow pulsing, the moon. And the lake: where a
    /// car is simulated, the water holds it back; on every machine it throws ripples. Nothing here is networked or
    /// needs to be: a car's speed follows from its own machine's simulation.
    /// </summary>
    public class HauntZooRig : MonoBehaviour
    {
        const float WaterDrag = 0.75f;     // of the speed per second, above WaterEasy
        const float WaterEasy = 6f;        // m/s: wading along at this speed costs nothing
        const float RippleEvery = 0.22f;   // s per car
        const int RippleCount = 16;
        const float RippleLife = 1.3f;
        const float MoonDistance = 62f;    // close enough that the fog lets it through; it follows the camera
        const float MoonSize = 6.5f;

        struct Swimmer
        {
            public Transform transform;
            public Vector3 middle;
            public float reach, speed, phase, wobble;
        }

        struct Flyer
        {
            public Transform transform;
            public Vector3 middle;
            public float radius, speed, phase, wing;
        }

        struct Pulse
        {
            public Light light;
            public float level;
            public Material material;
            public Color color;
            public float brightness, alpha;
        }

        struct Ripple
        {
            public Transform transform;
            public Material material;
            public float born;
        }

        readonly List<Swimmer> swimmers = new();
        readonly List<Flyer> flyers = new();
        readonly List<(Transform transform, float depth, float phase, Vector3 scale, Vector3 position)> sleepers = new();
        readonly List<(Transform transform, float degrees, float phase, Quaternion rest)> swayers = new();
        readonly List<Pulse> pulses = new();
        readonly List<Object> owned = new();
        readonly Ripple[] ripples = new Ripple[RippleCount];
        readonly Dictionary<NetworkPlayer, float> nextRipple = new();
        int nextRippleSlot;

        Vector3 center;
        Light moon;
        float moonIntensity;
        Vector3 toMoon;
        Transform moonDisc;
        System.Action afterBuild;

        public void Setup(Vector3 arenaCenter) => center = arenaCenter;

        /// <summary>Runs once, on the next frame.</summary>
        public void AfterBuild(System.Action action) => afterBuild = action;

        /// <summary>Something made for this arena alone (a mesh, a material): destroyed with it.</summary>
        public void Own(Object thing) => owned.Add(thing);

        public void AddSwimmer(Transform transform, Vector3 middle, float reach, float speed, float phase, float wobble) =>
            swimmers.Add(new Swimmer { transform = transform, middle = middle, reach = reach, speed = speed, phase = phase, wobble = wobble });

        public void AddFlyer(Transform transform, Vector3 middle, float radius, float speed, float phase) =>
            flyers.Add(new Flyer { transform = transform, middle = middle, radius = radius, speed = speed, phase = phase, wing = transform.localScale.z });

        /// <summary>Breathing: its height swells a little, from its own base.</summary>
        public void AddSleeper(Transform transform, float depth, float phase) =>
            sleepers.Add((transform, depth, phase, transform.localScale, transform.position));

        /// <summary>A slow sway to and fro about the vertical.</summary>
        public void AddSway(Transform transform, float degrees, float phase) =>
            swayers.Add((transform, degrees, phase, transform.rotation));

        public void AddPulsing(Light light, float level) => pulses.Add(new Pulse { light = light, level = level });

        public void AddPulsing(Material material, Color color, float brightness, float alpha) =>
            pulses.Add(new Pulse { material = material, color = color, brightness = brightness, alpha = alpha });

        /// <summary>
        /// The moon: a directional light, and a disc that hangs in the fog. The mode's night turns off every directional
        /// light it finds as it falls, so this one takes its level again each frame (see <see cref="LateUpdate"/>).
        /// </summary>
        public void AddMoon(Vector3 direction, Color color, float intensity)
        {
            toMoon = direction.normalized;
            moonIntensity = intensity;
            var go = new GameObject("ZooMoon");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.LookRotation(-toMoon);
            moon = go.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = color;
            moon.intensity = intensity;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.75f;

            var disc = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            disc.name = "ZooMoonDisc";
            Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(transform, false);
            disc.transform.localScale = Vector3.one * MoonSize;
            var material = ArenaKit.Glow(new Color(0.9f, 0.94f, 1f, 1f), 4f);
            Own(material);
            var renderer = disc.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            moonDisc = disc.transform;
        }

        void Update()
        {
            float t = Time.time;

            if (afterBuild != null)
            {
                afterBuild();
                afterBuild = null;
            }

            foreach (var s in swimmers)
            {
                if (!s.transform) continue;
                float a = t * s.speed + s.phase;
                Vector3 at = s.middle + new Vector3(Mathf.Sin(a) * s.reach, Mathf.Sin(a * 2.7f) * s.wobble * 0.5f, Mathf.Cos(a * 1.9f) * s.wobble);
                Vector3 velocity = new(Mathf.Cos(a), Mathf.Cos(a * 2.7f) * s.wobble * 0.05f, -Mathf.Sin(a * 1.9f) * s.wobble * 0.1f);
                s.transform.position = at;
                // The models swim along their +X.
                s.transform.rotation = Quaternion.LookRotation(velocity.normalized) * Quaternion.Euler(0f, -90f, 0f);
            }

            foreach (var f in flyers)
            {
                if (!f.transform) continue;
                float a = t * f.speed + f.phase;
                Vector3 at = f.middle + new Vector3(Mathf.Cos(a) * f.radius, Mathf.Sin(a * 1.3f) * 0.8f, Mathf.Sin(a) * f.radius);
                Vector3 velocity = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Sign(f.speed);
                f.transform.position = at;
                f.transform.rotation = Quaternion.LookRotation(velocity) * Quaternion.Euler(0f, -90f, 0f);
                // Flapping: the wings' span (the model's Z here) comes and goes.
                Vector3 scale = f.transform.localScale;
                scale.z = f.wing * Mathf.Lerp(0.55f, 1f, 0.5f + 0.5f * Mathf.Sin(t * 9f + f.phase));
                f.transform.localScale = scale;
            }

            foreach (var (shape, depth, phase, scale, position) in sleepers)
            {
                if (!shape) continue;
                float breath = 1f + depth * (0.5f + 0.5f * Mathf.Sin(t * 0.9f + phase));
                shape.localScale = new Vector3(scale.x, scale.y * breath, scale.z);
                shape.position = position + Vector3.up * (scale.y * (breath - 1f) * 0.5f);
            }

            foreach (var (shape, degrees, phase, rest) in swayers)
                if (shape) shape.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 0.5f + phase) * degrees, Vector3.up) * rest;

            float pulse = 0.82f + 0.18f * Mathf.Sin(t * 0.8f);
            foreach (var p in pulses)
            {
                if (p.light) p.light.intensity = p.level * pulse;
                if (p.material) ArenaKit.SetGlow(p.material, new Color(p.color.r, p.color.g, p.color.b, p.alpha), p.brightness * pulse);
            }

            UpdateRipples(t);
        }

        void LateUpdate()
        {
            if (moon) moon.intensity = moonIntensity;
            var camera = Camera.main;
            if (moonDisc && camera) moonDisc.position = camera.transform.position + toMoon * MoonDistance;
        }

        // ================= The lake =================

        static bool InWater(Vector3 local)
        {
            float r = new Vector2(local.x, local.z).magnitude;
            return r > HauntZooArena.WaterInner && r < HauntZooArena.WaterOuter && local.y < 0.9f;
        }

        void FixedUpdate()
        {
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.IsInWorld || !p.Car || !p.Car.Simulate || !p.Car.Body) continue;
                if (!InWater(p.transform.position - center)) continue;
                var body = p.Car.Body;
                Vector3 v = body.linearVelocity;
                float flat = new Vector2(v.x, v.z).magnitude;
                if (flat <= WaterEasy) continue;
                float keep = Mathf.Max(WaterEasy / flat, 1f - WaterDrag * Time.fixedDeltaTime);
                body.linearVelocity = new Vector3(v.x * keep, v.y, v.z * keep);
            }
        }

        void UpdateRipples(float t)
        {
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.IsInWorld) continue;
                Vector3 local = p.transform.position - center;
                if (!InWater(local)) continue;
                if (p.Car && Mathf.Abs(p.Car.ForwardSpeed) < 1.5f) continue;
                if (nextRipple.TryGetValue(p, out float at) && t < at) continue;
                nextRipple[p] = t + RippleEvery;
                SpawnRipple(center + new Vector3(local.x, HauntZooArena.WaterLevel + 0.04f, local.z), t);
            }
            for (int i = 0; i < ripples.Length; i++)
            {
                ref var r = ref ripples[i];
                if (!r.transform || !r.transform.gameObject.activeSelf) continue;
                float age = (t - r.born) / RippleLife;
                if (age >= 1f)
                {
                    r.transform.gameObject.SetActive(false);
                    continue;
                }
                float size = Mathf.Lerp(1.6f, 6f, age);
                r.transform.localScale = new Vector3(size, 0.004f, size);
                ArenaKit.SetColor(r.material, new Color(0.65f, 0.78f, 0.95f, (1f - age) * 0.3f));
            }
        }

        void SpawnRipple(Vector3 at, float t)
        {
            ref var r = ref ripples[nextRippleSlot];
            nextRippleSlot = (nextRippleSlot + 1) % ripples.Length;
            if (!r.transform)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "ZooRipple";
                DestroyImmediate(go.GetComponent<Collider>()); // not even for a frame: cars drive through it
                go.transform.SetParent(transform, false);
                r.material = ArenaKit.Fade(new Color(0.65f, 0.78f, 0.95f, 0.3f));
                Own(r.material);
                var renderer = go.GetComponent<Renderer>();
                renderer.sharedMaterial = r.material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                r.transform = go.transform;
            }
            r.transform.gameObject.SetActive(true);
            r.transform.position = at;
            r.transform.localScale = new Vector3(1.6f, 0.004f, 1.6f);
            r.born = t;
        }

        void OnDestroy()
        {
            foreach (var thing in owned)
                if (thing) Destroy(thing);
            owned.Clear();
        }
    }
}

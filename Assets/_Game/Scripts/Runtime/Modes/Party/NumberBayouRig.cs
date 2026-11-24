using System;
using System.Collections.Generic;
using CarParty.Core;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves in the bayou. The rafts bob on the shared clock from a phase made of whole numbers only, so they stand
    /// at the same height on every machine; so do the frogs' hops, the moss and the fireflies. Ripples, croaks and the
    /// flicker of the lamps are only looks and sounds, each machine its own. Everything goes with the arena's root.
    /// </summary>
    public class NumberBayouRig : MonoBehaviour
    {
        const float BobHeight = 0.08f;  // m, either way (MapPlan 3.9.2)
        const double BobPeriod = 3.8;   // s
        const double Tau = Math.PI * 2.0;

        sealed class Raft
        {
            public Transform Cell, Label;
            public Rigidbody Body;
            public Vector3 Top;
            public double Phase;
        }

        sealed class Frog
        {
            public Transform Body;
            public Vector3 Home, Away, Size;
            public int Seed;
            public float Croak;
        }

        sealed class Ripple
        {
            public Transform Ring;
            public Material Material;
            public float Born, Grow, Strength;
        }

        readonly List<Raft> rafts = new();
        readonly List<Frog> frogs = new();
        readonly List<Ripple> ripples = new();
        readonly List<(Transform pivot, float degrees, float speed, float seed)> sways = new();
        readonly List<(Transform fly, Vector3 at, int seed)> flies = new();
        readonly List<(Material material, Color color, float seed)> pulses = new();
        readonly List<(Material material, Color color, float brightness, float seed)> flames = new();
        readonly List<(Light lamp, float intensity, float seed)> lamps = new();
        readonly List<(Transform body, Vector3 at, Quaternion turn, float height, float degrees, float seed)> bobbers = new();
        readonly List<UnityEngine.Object> owned = new();
        readonly Dictionary<NetworkPlayer, float> lastHeight = new();

        Vector3 center;
        float half, waterY;
        AudioSource chorus, calls, splash;
        float nextCroak, nextRipple;
        int nextRing;

        public void Init(Vector3 center, float half, float waterY)
        {
            this.center = center;
            this.half = half;
            this.waterY = waterY;
        }

        // ================= What the arena hands over =================

        public void AddRaft(Transform cell, Rigidbody body, Transform label, Vector3 top, double phase) =>
            rafts.Add(new Raft { Cell = cell, Body = body, Label = label, Top = top, Phase = phase });

        public void AddSway(Transform pivot, float degrees, float speed, float seed) => sways.Add((pivot, degrees, speed, seed));
        public void AddFly(Transform fly, Vector3 at, int seed) => flies.Add((fly, at, seed));
        public void AddPulse(Material material, Color color, float seed) => pulses.Add((material, color, seed));
        public void AddFlicker(Material material, Color color, float brightness, float seed) => flames.Add((material, color, brightness, seed));
        public void AddLamp(Light lamp, float intensity, float seed) => lamps.Add((lamp, intensity, seed));

        public void AddBobber(Transform body, float height, float degrees, float seed) =>
            bobbers.Add((body, body.position, body.rotation, height, degrees, seed));

        public void AddFrog(Transform body, Vector3 home, Vector3 away, int seed) =>
            frogs.Add(new Frog { Body = body, Home = home, Away = away, Size = body.localScale, Seed = seed });

        public void AddRipple(Transform ring, Material material)
        {
            ring.gameObject.SetActive(false);
            ripples.Add(new Ripple { Ring = ring, Material = material });
        }

        public void Own(UnityEngine.Object thing) => owned.Add(thing);

        /// <summary>The mist, once the arena is standing: soft puffs in four strips round the floor, clear of the numbers.</summary>
        public void Finish()
        {
            var soft = SoftPuff();
            var material = ArenaKit.Fade(Color.white);
            material.SetTexture("_BaseMap", soft);
            Own(soft);
            Own(material);
            float reach = half + 38f, strip = 30f, inset = half + 9f;
            Mist(new Vector3(0f, 0f, inset + strip * 0.5f), new Vector3(reach * 2f, 1.2f, strip), material);
            Mist(new Vector3(0f, 0f, -inset - strip * 0.5f), new Vector3(reach * 2f, 1.2f, strip), material);
            Mist(new Vector3(inset + strip * 0.5f, 0f, 0f), new Vector3(strip, 1.2f, inset * 2f), material);
            Mist(new Vector3(-inset - strip * 0.5f, 0f, 0f), new Vector3(strip, 1.2f, inset * 2f), material);
        }

        void Mist(Vector3 offset, Vector3 box, Material material)
        {
            var go = new GameObject("BayouMist");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(center.x + offset.x, waterY + 1.1f, center.z + offset.z);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(11f, 20f);
            main.startColor = new Color(0.72f, 0.62f, 0.58f, 0.2f);
            main.maxParticles = 22;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            var emission = system.emission;
            emission.rateOverTime = 1.6f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            system.Play();
        }

        static Texture2D SoftPuff()
        {
            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "BayouPuff", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
            }
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>
        /// A raft's collider, in the cell's own space (a 1 m box stretched to the raft): flat on top, sloping out by
        /// <paramref name="flare"/> (of the raft's width) over <paramref name="drop"/> m, then straight down.
        /// </summary>
        public static Mesh RaftHull(float flare, float drop)
        {
            float a = 0.5f, b = 0.5f + flare, mid = 0.5f - drop;
            var mesh = new Mesh { name = "BayouRaftHull" };
            mesh.SetVertices(new[]
            {
                new Vector3(-a, 0.5f, -a), new Vector3(a, 0.5f, -a), new Vector3(a, 0.5f, a), new Vector3(-a, 0.5f, a),
                new Vector3(-b, mid, -b), new Vector3(b, mid, -b), new Vector3(b, mid, b), new Vector3(-b, mid, b),
                new Vector3(-b, -0.5f, -b), new Vector3(b, -0.5f, -b), new Vector3(b, -0.5f, b), new Vector3(-b, -0.5f, b),
            });
            var triangles = new List<int> { 0, 2, 1, 0, 3, 2, 8, 9, 10, 8, 10, 11 };
            for (int ring = 0; ring < 2; ring++)
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4, up = ring * 4, down = up + 4;
                triangles.AddRange(new[] { up + i, up + j, down + j, up + i, down + j, down + i });
            }
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The look of a part in a glowing or see-through material of its own, no shadows from it.</summary>
        public static void Paint(GameObject shape, Material material)
        {
            var own = shape.GetComponent<Renderer>();
            foreach (var r in shape.GetComponentsInChildren<Renderer>(true))
            {
                if (r == own) continue;
                var materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = material;
                r.sharedMaterials = materials;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        // ================= Motion =================

        static double Clock(bool physics)
        {
            var network = NetworkManager.Singleton;
            if (network && network.IsListening) return physics ? network.ServerTime.FixedTime : network.ServerTime.Time;
            return physics ? Time.fixedTimeAsDouble : Time.timeAsDouble;
        }

        static float Bob(double time, double phase) => BobHeight * (float)Math.Sin(Tau * (time / BobPeriod + phase));

        // The rafts themselves move with the physics: the cars ride them.
        void FixedUpdate()
        {
            double time = Clock(true);
            foreach (var raft in rafts)
            {
                if (!raft.Cell) continue;
                Vector3 at = raft.Top + Vector3.up * (Bob(time, raft.Phase) - 0.5f);
                if (raft.Cell.gameObject.activeSelf) raft.Body.MovePosition(at);
                else raft.Cell.position = at; // at the right height when it comes back
            }
        }

        void Update()
        {
            double clock = Clock(false);
            foreach (var raft in rafts)
                if (raft.Label && raft.Label.gameObject.activeSelf)
                    raft.Label.position = raft.Top + Vector3.up * (Bob(clock, raft.Phase) + 0.06f);

            float now = (float)(clock % 7200.0);
            foreach (var (pivot, degrees, speed, seed) in sways)
                if (pivot)
                    pivot.localRotation = Quaternion.Euler(degrees * Mathf.Sin(now * speed + seed), 0f,
                        degrees * 0.7f * Mathf.Sin(now * speed * 0.73f + seed * 1.7f));
            foreach (var (fly, at, seed) in flies)
            {
                if (!fly) continue;
                float s = seed * 1.31f, pace = 0.32f + 0.05f * (seed % 5);
                fly.position = at + new Vector3(2.6f * Mathf.Sin(now * pace + s) + 0.7f * Mathf.Sin(now * pace * 2.7f + s * 2f),
                    0.8f * Mathf.Sin(now * pace * 1.6f + s * 3f), 2.6f * Mathf.Cos(now * pace * 0.83f + s) + 0.7f * Mathf.Cos(now * pace * 2.3f + s * 2f));
            }
            // Mostly dim, a slow swell of light, as fireflies do.
            foreach (var (material, color, seed) in pulses)
                ArenaKit.SetGlow(material, color, 0.5f + 3.5f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(now * 1.1f + seed)), 3f));
            foreach (var (material, color, brightness, seed) in flames)
                ArenaKit.SetGlow(material, color, brightness * Flicker(now, seed));
            foreach (var (lamp, intensity, seed) in lamps)
                if (lamp) lamp.intensity = intensity * Flicker(now, seed);
            foreach (var (body, at, turn, height, degrees, seed) in bobbers)
                if (body)
                    body.SetPositionAndRotation(at + Vector3.up * (height * Mathf.Sin(now * 1.3f + seed)),
                        Quaternion.Euler(0f, degrees * Mathf.Sin(now * 0.31f + seed), 0f) * turn);

            MoveFrogs(clock);
            MoveRipples();
            Sounds();
            WatchSplashes();
        }

        static float Flicker(float now, float seed) =>
            0.86f + 0.1f * Mathf.Sin(now * 9.1f + seed) + 0.07f * Mathf.Sin(now * 23.7f + seed * 2.3f) + 0.05f * Mathf.Sin(now * 3.3f + seed * 0.7f);

        // Sat at home, a hop across, sat there, a hop back. A frog croaking swells a little.
        void MoveFrogs(double clock)
        {
            foreach (var frog in frogs)
            {
                if (!frog.Body) continue;
                Vector3 at = frog.Home;
                if (frog.Home != frog.Away)
                {
                    double period = 13.0 + frog.Seed % 4;
                    float p = (float)((clock / period + frog.Seed * 0.211) % 1.0);
                    const float hop = 0.055f;
                    float across = -1f;
                    bool back = false;
                    if (p >= 0.5f - hop && p < 0.5f)
                    {
                        across = (p - (0.5f - hop)) / hop;
                    }
                    else if (p >= 1f - hop)
                    {
                        across = (p - (1f - hop)) / hop;
                        back = true;
                    }
                    Vector3 from = back ? frog.Away : frog.Home, to = back ? frog.Home : frog.Away;
                    at = across < 0f ? (p < 0.5f ? frog.Home : frog.Away) : Vector3.Lerp(from, to, across) + Vector3.up * (5.2f * across * (1f - across));
                    Vector3 way = to - from;
                    way.y = 0f;
                    if (across >= 0f && way.sqrMagnitude > 0.01f) frog.Body.rotation = Quaternion.LookRotation(way);
                }
                frog.Body.position = at + Vector3.up * (frog.Size.y * 0.5f);
                float swell = frog.Croak > Time.time ? 1f + 0.16f * Mathf.Abs(Mathf.Sin(Time.time * 26f)) : 1f;
                frog.Body.localScale = new Vector3(frog.Size.x * swell, frog.Size.y, frog.Size.z * swell);
            }
        }

        void AddRing(Vector3 at, float grow, float strength)
        {
            if (ripples.Count == 0) return;
            var ripple = ripples[nextRing++ % ripples.Count];
            ripple.Born = Time.time;
            ripple.Grow = grow;
            ripple.Strength = strength;
            ripple.Ring.position = new Vector3(at.x, waterY + 0.17f + 0.006f * (nextRing % ripples.Count), at.z); // over the duckweed, each its own height
            ripple.Ring.gameObject.SetActive(true);
        }

        void MoveRipples()
        {
            const float life = 2.4f;
            foreach (var ripple in ripples)
            {
                if (!ripple.Ring || !ripple.Ring.gameObject.activeSelf) continue;
                float t = (Time.time - ripple.Born) / life;
                if (t >= 1f)
                {
                    ripple.Ring.gameObject.SetActive(false);
                    continue;
                }
                float across = (0.5f + ripple.Grow * Mathf.Sqrt(t)) * 2f;
                ripple.Ring.localScale = new Vector3(across, 0.02f, across);
                ArenaKit.SetColor(ripple.Material, new Color(1f, 0.85f, 0.65f, ripple.Strength * (1f - t) * Mathf.Clamp01(t * 12f)));
            }
            if (Time.time < nextRipple) return;
            nextRipple = Time.time + UnityEngine.Random.Range(0.8f, 2f);
            // Something rising near a frog's pad, or anywhere on the water beside the floor.
            Vector3 place = UnityEngine.Random.value < 0.6f && frogs.Count > 0
                ? frogs[UnityEngine.Random.Range(0, frogs.Count)].Home
                : center + new Vector3(UnityEngine.Random.Range(-half - 14f, half + 14f), 0f, UnityEngine.Random.Range(half + 1f, half + 14f) * (UnityEngine.Random.value < 0.5f ? 1f : -1f));
            AddRing(place + new Vector3(UnityEngine.Random.Range(-2f, 2f), 0f, UnityEngine.Random.Range(-2f, 2f)), 1.5f, 0.3f);
        }

        // A car going through the water's top: a ring and a splash, on every machine (the cars' places are replicated).
        void WatchSplashes()
        {
            foreach (var player in NetworkPlayer.All)
            {
                if (!player) continue;
                Vector3 at = player.transform.position;
                bool known = lastHeight.TryGetValue(player, out float before);
                lastHeight[player] = at.y;
                if (!known || player.TeleportPending || !player.IsInWorld || before < waterY || at.y >= waterY) continue;
                if (Mathf.Abs(at.x - center.x) > half + 60f || Mathf.Abs(at.z - center.z) > half + 60f) continue;
                AddRing(at, 4f, 0.7f);
                AddRing(at, 2.2f, 0.5f);
                if (!splash) continue;
                splash.transform.position = at;
                splash.pitch = UnityEngine.Random.Range(0.85f, 1.1f);
                splash.PlayOneShot(BayouSounds.Splash, 0.9f * GameSettings.EffectsVolume);
            }
        }

        // ================= Sound =================

        void Start()
        {
            chorus = Source(gameObject, BayouSounds.Night, true, 0f, 0f);
            chorus.spatialBlend = 0f;
            chorus.Play();
            calls = Source(new GameObject("Croaks"), null, false, 10f, 110f);
            calls.transform.SetParent(transform, false);
            splash = Source(new GameObject("Splash"), null, false, 12f, 120f);
            splash.transform.SetParent(transform, false);
            nextCroak = Time.time + 1.5f;
        }

        static AudioSource Source(GameObject host, AudioClip clip, bool loop, float near, float far)
        {
            var source = host.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = near;
            source.maxDistance = far;
            source.dopplerLevel = 0f;
            return source;
        }

        void Sounds()
        {
            float volume = GameSettings.EffectsVolume;
            // The swamp's chorus only while the camera is here.
            var view = Camera.main;
            bool here = view && (view.transform.position - center).sqrMagnitude < 400f * 400f;
            if (chorus) chorus.volume = here ? 0.16f * volume : 0f;
            if (!here || !calls || Time.time < nextCroak || frogs.Count == 0) return;
            nextCroak = Time.time + UnityEngine.Random.Range(0.9f, 3.6f);
            var frog = frogs[UnityEngine.Random.Range(0, frogs.Count)];
            if (!frog.Body) return;
            frog.Croak = Time.time + 0.55f;
            calls.transform.position = frog.Body.position;
            calls.pitch = UnityEngine.Random.Range(0.82f, 1.22f);
            calls.PlayOneShot(UnityEngine.Random.value < 0.35f ? BayouSounds.DeepCroak : BayouSounds.Croak, 0.85f * volume);
        }

        void OnDestroy()
        {
            foreach (var thing in owned) if (thing) Destroy(thing);
            owned.Clear();
        }

        // Made in code once, as the port's are: no audio files.
        static class BayouSounds
        {
            const int Rate = 44100;
            static AudioClip croak, deep, night, drop;
            static readonly System.Random Noise = new(211);
            static float White() => (float)(Noise.NextDouble() * 2.0 - 1.0);

            public static AudioClip Croak => croak ? croak : croak = Build("BayouCroak", 0.42f, t => Ribbit(t, 0.42f, 300f, 34f));
            public static AudioClip DeepCroak => deep ? deep : deep = Build("BayouDeepCroak", 0.62f, t => Ribbit(t, 0.62f, 150f, 22f));
            public static AudioClip Splash => drop ? drop : drop = Build("BayouSplash", 1.1f, SplashSample());
            public static AudioClip Night => night ? night : night = Loop("BayouNight", 8f, NightSample());

            static AudioClip Build(string name, float seconds, Func<float, float> sample)
            {
                var recorded = CarParty.Audio.SoundBank.Recorded(name);
                if (recorded) return recorded;
                int count = Mathf.RoundToInt(seconds * Rate);
                var data = new float[count];
                for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(sample(i / (float)Rate), -1f, 1f);
                return Clip(name, data);
            }

            static AudioClip Loop(string name, float seconds, Func<float, float> sample)
            {
                var recorded = CarParty.Audio.SoundBank.Recorded(name);
                if (recorded) return recorded;
                int count = Mathf.RoundToInt(seconds * Rate), fade = Rate / 2;
                var raw = new float[count + fade];
                for (int i = 0; i < raw.Length; i++) raw[i] = sample(i / (float)Rate);
                var data = new float[count];
                for (int i = 0; i < count; i++)
                {
                    float v = raw[i];
                    if (i < fade)
                    {
                        float w = i / (float)fade;
                        v = raw[i] * w + raw[count + i] * (1f - w);
                    }
                    data[i] = Mathf.Clamp(v, -1f, 1f);
                }
                return Clip(name, data);
            }

            static AudioClip Clip(string name, float[] data)
            {
                var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
                clip.SetData(data, 0);
                clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return clip;
            }

            // A frog: a buzzing voice rising then falling, broken into quick pulses.
            static float Ribbit(float t, float length, float pitch, float pulses)
            {
                float u = t / length;
                float f = pitch * (0.85f + 0.3f * Mathf.Sin(u * Mathf.PI));
                float phase = 2f * Mathf.PI * f * t;
                float voice = Mathf.Sin(phase) + 0.6f * Mathf.Sin(2f * phase) + 0.35f * Mathf.Sin(3f * phase) + 0.2f * Mathf.Sin(5f * phase);
                float beat = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * pulses * t), 2f);
                float env = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((length - t) / 0.08f);
                return voice * beat * env * 0.42f;
            }

            static Func<float, float> SplashSample()
            {
                float low = 0f;
                return t =>
                {
                    low += (White() - low) * 0.12f;
                    float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 50f, Mathf.Clamp01(t * 3f)) * t) * Mathf.Exp(-t * 9f);
                    float wash = (low * 0.8f + White() * 0.12f) * Mathf.Exp(-t * 3.2f) * Mathf.Clamp01(t * 40f);
                    return thump * 0.6f + wash * 0.9f;
                };
            }

            // The swamp at dusk: crickets chirping in slow waves over a low hum of far frogs. Whole cycles in the loop's 8 s.
            static Func<float, float> NightSample()
            {
                float low = 0f;
                return t =>
                {
                    low += (White() - low) * 0.01f;
                    float swell = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * t / 4f);
                    float chirp = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 3.125f * t)), 4f) * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 34f * t), 2f);
                    float cricket = Mathf.Sin(2f * Mathf.PI * 4300f * t) * chirp * swell * 0.14f;
                    float chirp2 = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 2.25f * t + 1f)), 6f);
                    float cricket2 = Mathf.Sin(2f * Mathf.PI * 3600f * t) * chirp2 * (1.1f - swell) * 0.09f;
                    float hum = Mathf.Sin(2f * Mathf.PI * 95f * t) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 11f * t)) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t / 2f)) * 0.08f;
                    return cricket + cricket2 + hum + low * 0.5f;
                };
            }
        }
    }
}

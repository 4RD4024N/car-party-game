using System.Collections.Generic;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves on the Holi street, on every machine and only for the eye (nothing here touches a car): the drums'
    /// beat, the garlands swinging, kites on the wind, puffs of powder from the stalls and the drums, and the tall cloud
    /// of colour of a bomb going off (<see cref="PartyModeNet.Splashed"/>). Goes with the map's root.
    /// </summary>
    public class PaintHoliRig : MonoBehaviour
    {
        const float BeatsPerMinute = 104f;
        const int MaxPowder = 280;

        static readonly Color[] Powders =
        {
            new(0.95f, 0.15f, 0.55f), new(0.98f, 0.8f, 0.2f), new(0.2f, 0.6f, 0.95f), new(0.3f, 0.75f, 0.35f), new(1f, 0.45f, 0.1f), new(0.6f, 0.35f, 0.9f),
        };

        readonly List<Transform> garlands = new();
        readonly List<Quaternion> garlandTurns = new();
        readonly List<(Transform shape, Vector3 scale)> drums = new();
        readonly List<(Transform kite, Vector3 home, float seed)> kites = new();
        readonly List<Vector3> puffSpots = new();

        Vector3 center;
        float halfX, halfZ, nextPuffAt;
        int lastBeat = -1, beatDrum;
        ParticleSystem powder;

        public void Begin(Vector3 middle, float halfLong, float halfShort)
        {
            center = middle;
            halfX = halfLong;
            halfZ = halfShort;
            powder = PowderSystem(transform, "HoliPowder", MaxPowder);
        }

        public void AddGarland(Transform holder)
        {
            garlands.Add(holder);
            garlandTurns.Add(holder.localRotation);
        }

        public void AddDrum(Transform shape) => drums.Add((shape, shape.localScale));
        public void AddKite(Transform kite) => kites.Add((kite, kite.position, kites.Count * 1.37f));
        public void AddPuffSpot(Vector3 spot) => puffSpots.Add(spot);

        void OnEnable() => PartyModeNet.Splashed += OnSplashed;
        void OnDisable() => PartyModeNet.Splashed -= OnSplashed;

        void OnSplashed(byte kind, Vector3 point, float size, int color)
        {
            if (kind != PartyModeNet.SplashPaint || !powder) return;
            Vector3 local = point - center;
            if (Mathf.Abs(local.x) > halfX + 5f || Mathf.Abs(local.z) > halfZ + 5f) return;
            Color paint = NetworkPlayer.SlotColors[Mathf.Abs(color) % NetworkPlayer.SlotColors.Length];
            float r = Mathf.Clamp(size * 0.45f, 3f, 9f);
            for (int i = 0; i < 26; i++)
            {
                Vector2 flat = Random.insideUnitCircle * r;
                Vector3 velocity = new(flat.x * 0.7f, Random.Range(1.5f, 7f), flat.y * 0.7f);
                Emit(powder, point + new Vector3(flat.x * 0.4f, Random.Range(0.2f, 2.5f), flat.y * 0.4f), velocity,
                    Random.Range(r * 0.5f, r * 1.1f), Random.Range(1.6f, 3.1f), new Color(paint.r, paint.g, paint.b, 0.72f));
            }
        }

        void Update()
        {
            float time = Time.time;
            for (int i = 0; i < garlands.Count; i++)
            {
                if (!garlands[i]) continue;
                // Each one about the line through its ends (its own Z), slowly, out of step with its neighbours.
                float swing = Mathf.Sin(time * 0.9f + i * 0.8f) * 5f + Mathf.Sin(time * 2.1f + i * 1.9f) * 1.5f;
                garlands[i].localRotation = garlandTurns[i] * Quaternion.Euler(0f, 0f, swing);
            }
            foreach (var (kite, home, seed) in kites)
            {
                if (!kite) continue;
                kite.position = home + new Vector3(Mathf.Sin(time * 0.31f + seed) * 7f, Mathf.Sin(time * 0.47f + seed * 2f) * 3f, Mathf.Cos(time * 0.23f + seed) * 5f);
                kite.rotation = Quaternion.Euler(Mathf.Sin(time * 0.8f + seed) * 14f, seed * 40f, Mathf.Sin(time * 0.6f + seed) * 18f);
            }
            Beat(time);
            AmbientPuffs(time);
        }

        // The dhol's pattern on eighth notes, some beats heavy, the rest light: the drums swell to it.
        void Beat(float time)
        {
            if (drums.Count == 0) return;
            float beats = time * BeatsPerMinute / 60f * 2f;
            int beat = Mathf.FloorToInt(beats);
            float decay = Mathf.Exp(-(beats - beat) * 3.2f);
            float strength = (beat % 8) switch { 0 => 1f, 3 => 0.8f, 4 => 0.9f, 6 => 0.6f, _ => 0.28f };
            foreach (var (shape, scale) in drums)
            {
                if (!shape) continue;
                float pulse = 0.055f * strength * decay;
                // Wider only, its height kept, so its foot stays on the stage.
                shape.localScale = new Vector3(scale.x * (1f + pulse), scale.y, scale.z * (1f + pulse));
            }
            if (beat == lastBeat) return;
            lastBeat = beat;
            if (!powder || strength < 0.75f) return;
            var (drum, _) = drums[beatDrum++ % drums.Count];
            if (!drum) return;
            Color c = Powders[(beat / 2) % Powders.Length];
            for (int i = 0; i < 4; i++)
                Emit(powder, drum.position + new Vector3(Random.Range(-1f, 1f), 2.6f, Random.Range(-1f, 1f)), new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(2f, 4f), Random.Range(-0.8f, 0.8f)),
                    Random.Range(1.4f, 2.6f), Random.Range(1.1f, 1.7f), new Color(c.r, c.g, c.b, 0.55f));
        }

        // Now and then a stall's powder lifts on the wind, low enough not to hide the floor from anyone.
        void AmbientPuffs(float time)
        {
            if (!powder || puffSpots.Count == 0 || time < nextPuffAt) return;
            nextPuffAt = time + Random.Range(0.25f, 0.7f);
            Vector3 at = puffSpots[Random.Range(0, puffSpots.Count)];
            Color c = Powders[Random.Range(0, Powders.Length)];
            for (int i = 0; i < 3; i++)
                Emit(powder, at + new Vector3(Random.Range(-3f, 3f), Random.Range(0f, 1f), Random.Range(-0.6f, 0.6f)), new Vector3(Random.Range(-1f, 1f), Random.Range(0.8f, 2.2f), Random.Range(-1f, 1f)),
                    Random.Range(1.2f, 2.4f), Random.Range(1.4f, 2.4f), new Color(c.r, c.g, c.b, 0.42f));
        }

        // ================= The powder =================

        /// <summary>
        /// A world-space system of soft puffs in the game's smoke flipbook, swelling and fading; null while no effects
        /// library has been built (the arena then does without).
        /// </summary>
        public static ParticleSystem PowderSystem(Transform parent, string name, int max)
        {
            if (!FxLibrary.Instance) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.gravityModifier = 0.015f;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            if (!FxLibrary.Dress(system, FxKind.Smoke))
            {
                Destroy(go);
                return null;
            }
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 2.2f), new Keyframe(1f, 1.7f)));
            var limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 1000f;
            limit.drag = 1.1f;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = true;
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.5f;
            noise.frequency = 0.22f;
            noise.scrollSpeed = 0.18f;
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            system.Play();
            return system;
        }

        public static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, float size, float life, Color color)
        {
            var p = new ParticleSystem.EmitParams
            {
                position = position, velocity = velocity, startSize = size, startLifetime = life, startColor = color, rotation = Random.Range(0f, 360f),
            };
            system.Emit(p, 1);
        }
    }

    /// <summary>
    /// A paint bomb on the Holi street: a cloud of soft lumps in the bomb's shifting colour, breathing, with powder
    /// streaming off it. Lives under the bomb (see <see cref="PaintHoliArena.DressBomb"/>), and goes with it.
    /// </summary>
    public class PaintHoliCloud : MonoBehaviour
    {
        // Lumps round the bomb's middle, in the bomb's own units (a 2 m ball: one unit is 2 m).
        static readonly (Vector3 at, float size)[] Lumps =
        {
            (new(0f, 0.05f, 0f), 1.15f), (new(0.5f, 0.05f, 0.1f), 0.75f), (new(-0.45f, 0.1f, 0.25f), 0.8f), (new(0.1f, -0.1f, -0.5f), 0.7f),
            (new(-0.15f, 0.42f, -0.1f), 0.72f), (new(0.2f, -0.25f, 0.45f), 0.62f), (new(-0.5f, -0.2f, -0.3f), 0.55f),
        };

        Material material;
        readonly List<Transform> lumps = new();
        ParticleSystem trail;
        float nextAt;

        public void Begin(Material shared)
        {
            material = shared;
            foreach (var (at, size) in Lumps)
            {
                var lump = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(lump.GetComponent<Collider>());
                lump.name = "Lump";
                lump.transform.SetParent(transform, false);
                lump.transform.localPosition = at;
                lump.transform.localScale = Vector3.one * size;
                var r = lump.GetComponent<Renderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lumps.Add(lump.transform);
            }
            trail = PaintHoliRig.PowderSystem(transform, "CloudTrail", 90);
        }

        void Update()
        {
            float time = Time.time;
            for (int i = 0; i < lumps.Count; i++)
                lumps[i].localScale = Vector3.one * (Lumps[i].size * (1f + 0.09f * Mathf.Sin(time * 2.4f + i * 1.3f)));
            if (!trail || !material || time < nextAt) return;
            nextAt = time + 0.09f;
            Color c = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
            Vector3 at = transform.position + Random.insideUnitSphere * 1.2f;
            PaintHoliRig.Emit(trail, at, new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-1.4f, 0.2f), Random.Range(-0.6f, 0.6f)),
                Random.Range(1.3f, 2.5f), Random.Range(0.9f, 1.5f), new Color(c.r, c.g, c.b, 0.55f));
        }
    }
}

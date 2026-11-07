using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The basement's small life, on each machine by itself (nothing touches a car): neon that hums and now and then
    /// stutters, bass cones thumping, vent rotors, fog machines puffing along the floor. Owns its neon materials.
    /// </summary>
    public class DynoUnderRig : MonoBehaviour
    {
        class NeonEntry
        {
            public Material material;
            public Color color;
            public float brightness, stutter, seed;
        }

        readonly List<NeonEntry> neon = new();
        readonly List<(Transform node, Vector3 scale)> cones = new();
        readonly List<(Transform node, float speed)> rotors = new();
        readonly List<(ParticleSystem system, Vector3 forward)> smokes = new();
        float nextPuff;

        /// <summary>A glowing material (one per call, kept up here); <paramref name="stutter"/> 0..1: how given it is to flickering.</summary>
        public Material Neon(Color color, float brightness, float stutter)
        {
            var material = ArenaKit.Glow(color, brightness);
            neon.Add(new NeonEntry { material = material, color = color, brightness = brightness, stutter = stutter, seed = Random.value * 100f });
            return material;
        }

        public void Cone(Transform node) => cones.Add((node, node.localScale));

        public void Rotor(Transform node, float degreesPerSecond) => rotors.Add((node, degreesPerSecond));

        /// <summary>A fog machine's nozzle here, blowing along <paramref name="forward"/>.</summary>
        public void Smoke(Transform parent, Vector3 at, Vector3 forward)
        {
            var go = new GameObject("Fog");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startColor = new Color(0.72f, 0.68f, 0.86f, 0.22f);
            main.gravityModifier = 0f;
            main.maxParticles = 60;
            var emission = ps.emission;
            emission.enabled = false; // puffs only
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            if (!Fx.FxLibrary.Dress(ps, Fx.FxKind.Smoke, 0.2f))
                go.GetComponent<ParticleSystemRenderer>().sharedMaterial = ArenaKit.Fade(new Color(0.72f, 0.68f, 0.86f, 0.3f));
            ps.Play();
            smokes.Add((ps, forward));
        }

        void Update()
        {
            float t = Time.time, dt = Time.deltaTime;

            foreach (var n in neon)
            {
                float hum = 1f + 0.05f * Mathf.Sin(t * 13f + n.seed);
                // Now and then a tube stutters: a short dip when its slow noise goes over the top.
                float noise = Mathf.PerlinNoise(n.seed, t * 0.55f);
                if (n.stutter > 0f && noise > 1f - 0.16f * n.stutter && Mathf.Sin(t * 47f + n.seed) > -0.2f) hum = 0.22f;
                ArenaKit.SetGlow(n.material, n.color, n.brightness * hum);
            }

            // The bass: a thump twice a second, quick up and slow back.
            float thump = Mathf.Repeat(t * 2f, 1f);
            float bass = Mathf.Exp(-thump * 7f);
            foreach (var (node, scale) in cones)
                if (node) node.localScale = new Vector3(scale.x, scale.y, scale.z * (1f + 0.55f * bass));

            foreach (var (node, speed) in rotors)
                if (node) node.Rotate(Vector3.forward, speed * dt, Space.Self);

            if (smokes.Count > 0 && t >= nextPuff)
            {
                nextPuff = t + Random.Range(1.6f, 3.2f);
                var (system, forward) = smokes[Random.Range(0, smokes.Count)];
                if (system)
                    for (int i = 0; i < 6; i++)
                    {
                        var puff = new ParticleSystem.EmitParams
                        {
                            position = system.transform.position + Random.insideUnitSphere * 0.15f,
                            velocity = forward * Random.Range(1.2f, 2.6f) + new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.02f, 0.18f), Random.Range(-0.3f, 0.3f)),
                        };
                        system.Emit(puff, 1);
                    }
            }
        }

        void OnDestroy()
        {
            foreach (var n in neon)
                if (n.material) Destroy(n.material);
        }
    }
}

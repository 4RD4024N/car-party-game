using System.Collections.Generic;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves on Savana, for the eye only (nothing here touches a car, so each machine runs it on its own clock):
    /// the herds walking up and down outside the fence, the acacias in the wind, the vultures, the dust, the sun keeping
    /// its place in the sky.
    /// </summary>
    public sealed class MineSavannaMotion : MonoBehaviour
    {
        public sealed class Walker
        {
            public Transform body;
            public Vector3 from, to;
            public float speed, phase, aside, stride, bob;
        }

        public Vector3 Center { get; set; }
        public Transform Sun { get; set; }
        public Vector3 SunOffset { get; set; }
        public Transform Flock { get; set; }
        public List<Walker> Walkers { get; } = new();
        public List<Transform> Trees { get; } = new();
        public List<Material> Materials { get; } = new();

        ParticleSystem dust, devil;
        float devilTurn;

        void Update()
        {
            float now = Time.time;
            foreach (var w in Walkers) Walk(w, now);
            for (int i = 0; i < Trees.Count; i++)
            {
                var tree = Trees[i];
                if (!tree) continue;
                float lean = Mathf.Sin(now * 0.5f + i * 1.7f) * 0.5f + Mathf.Sin(now * 1.27f + i) * 0.25f;
                tree.localRotation = Quaternion.Euler(lean, 0f, lean * 0.6f);
            }
            if (Flock) Flock.Rotate(0f, 7f * Time.deltaTime, 0f, Space.World);
            if (!dust) MakeDust();
            if (devil)
            {
                devilTurn += Time.deltaTime * 0.06f;
                devil.transform.position = Center + new Vector3(72f + Mathf.Sin(devilTurn * 2.3f) * 12f, 0f, -30f + Mathf.Sin(devilTurn) * 120f);
            }
        }

        void LateUpdate()
        {
            var view = Camera.main;
            if (!Sun || !view) return;
            Vector3 at = view.transform.position + SunOffset;
            at.y = Center.y + SunOffset.y;
            Sun.position = at;
        }

        // There and back, easing at the ends, a turn at each end; the steps are a little rise and fall.
        static void Walk(Walker w, float now)
        {
            if (!w.body) return;
            float length = Vector3.Distance(w.from, w.to);
            float along = Mathf.PingPong(now * w.speed + w.phase, length) / length;
            float eased = 0.5f - 0.5f * Mathf.Cos(along * Mathf.PI);
            Vector3 line = (w.to - w.from) / length;
            Vector3 side = new(line.z, 0f, -line.x);
            Vector3 place = Vector3.Lerp(w.from, w.to, eased) + side * w.aside;
            Vector3 was = w.body.position;
            place.y += Mathf.Abs(Mathf.Sin(now * w.stride + w.phase)) * w.bob;
            w.body.position = place;
            Vector3 step = place - was;
            step.y = 0f;
            if (step.sqrMagnitude > 1e-6f)
                w.body.rotation = Quaternion.RotateTowards(w.body.rotation, Quaternion.LookRotation(step), 45f * Time.deltaTime);
        }

        // The soft smoke of the cars' own effects (as the mode's sand spray): there once a car is in.
        void MakeDust()
        {
            Material smoke = null;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.Car) continue;
                var fx = p.Car.GetComponent<CarFx>();
                if (fx && fx.SmokeMaterial) { smoke = fx.SmokeMaterial; break; }
            }
            if (!smoke) return;

            dust = Particles("SavannaDust", smoke, 140);
            dust.transform.position = Center + new Vector3(0f, 1.5f, 0f);
            var main = dust.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(7f, 16f);
            main.startColor = new Color(0.95f, 0.66f, 0.38f, 0.17f);
            var emission = dust.emission;
            emission.enabled = true;
            emission.rateOverTime = 7f;
            var shape = dust.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(180f, 2f, 430f);
            var drift = dust.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = 1.7f;
            drift.y = 0.08f;
            drift.z = -0.6f;
            dust.Play();

            devil = Particles("SavannaDustDevil", smoke, 90);
            devil.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            main = devil.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(2f, 4.5f);
            main.startColor = new Color(0.82f, 0.6f, 0.38f, 0.3f);
            emission = devil.emission;
            emission.enabled = true;
            emission.rateOverTime = 20f;
            shape = devil.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 1.6f;
            drift = devil.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.Local;
            drift.orbitalZ = 2.6f;
            devil.Play();
        }

        ParticleSystem Particles(string name, Material material, int most)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.maxParticles = most;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        void OnDestroy()
        {
            foreach (var material in Materials) if (material) Destroy(material);
        }
    }
}

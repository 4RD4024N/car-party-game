using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves in Banliyö, none of it touching a car: the lawn sprinklers turning and throwing water (only those near the
    /// camera), the school's flag in the breeze, the clouds crossing the sky. Looks only, so each machine keeps its own clock.
    /// </summary>
    public class TrafficSubMotion : MonoBehaviour
    {
        public readonly List<Transform> Sprinklers = new();
        public readonly List<Transform> Clouds = new();
        public readonly List<Object> Owned = new();
        public Transform Flag;
        public Vector3 Center;

        const float WaterReach = 90f;
        const float CloudSpan = 620f, CloudSpeed = 2.4f;
        const float EmitEvery = 0.05f;
        ParticleSystem water;
        float nextEmit;
        bool triedWater;

        void Update()
        {
            float t = Time.time;
            for (int i = 0; i < Sprinklers.Count; i++)
                if (Sprinklers[i]) Sprinklers[i].localRotation = Quaternion.Euler(0f, t * (110f + i % 3 * 18f) + i * 47f, 0f);

            if (Flag) Flag.localRotation = Quaternion.Euler(0f, 18f * Mathf.Sin(t * 1.3f) + 6f * Mathf.Sin(t * 3.7f), 0f);

            float dt = Time.deltaTime;
            foreach (var cloud in Clouds)
            {
                if (!cloud) continue;
                Vector3 p = cloud.position + Vector3.right * (CloudSpeed * dt);
                if (p.x - Center.x > CloudSpan) p.x = Center.x - CloudSpan;
                cloud.position = p;
            }

            if (!triedWater)
            {
                triedWater = true;
                water = MakeWater();
            }
            if (water && t >= nextEmit)
            {
                nextEmit = t + EmitEvery;
                Spray();
            }
        }

        void Spray()
        {
            var cam = Camera.main;
            if (!cam) return;
            Vector3 eye = cam.transform.position;
            foreach (var head in Sprinklers)
            {
                if (!head || (head.position - eye).sqrMagnitude > WaterReach * WaterReach) continue;
                // A jet from each end of the arm, out and up.
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 out_ = head.right * s;
                    var emit = new ParticleSystem.EmitParams
                    {
                        position = head.position + Vector3.up * 0.2f + out_ * 0.3f,
                        velocity = out_ * Random.Range(4f, 6.5f) + head.forward * (s * 0.6f) + Vector3.up * Random.Range(2.6f, 3.8f),
                        startSize = Random.Range(0.14f, 0.3f),
                        startLifetime = Random.Range(0.8f, 1.1f),
                        startColor = new Color(0.82f, 0.93f, 1f, 0.9f),
                        rotation = Random.Range(0f, 360f),
                    };
                    water.Emit(emit, 1);
                }
            }
        }

        // Soft drops, the effects' own smoke sprite, in the world. None without the effects' library.
        ParticleSystem MakeWater()
        {
            if (!FxLibrary.Instance) return null;
            var go = new GameObject("SprinklerWater");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.9f;
            main.maxParticles = 500;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            if (!FxLibrary.Dress(ps, FxKind.Smoke))
            {
                Destroy(go);
                return null;
            }
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            ps.Play();
            return ps;
        }

        void OnDestroy()
        {
            foreach (var thing in Owned)
                if (thing) Destroy(thing);
        }
    }
}

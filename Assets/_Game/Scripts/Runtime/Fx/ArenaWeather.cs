using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// Weather over a whole arena, from the effects' particles: snow drifting down (the ice castle, the glacier),
    /// embers rising off lava. Looks only; nothing networked. Nothing is made without the effects' library.
    /// </summary>
    public static class ArenaWeather
    {
        /// <summary>Light snow falling over a box <paramref name="size"/> wide from <paramref name="top"/> down.</summary>
        public static GameObject Snow(Transform parent, Vector3 top, Vector3 size, float rate = 180f)
        {
            var ps = Make("Snowfall", parent, top, FxKind.Blob, 3000);
            if (!ps) return null;
            var main = ps.main;
            main.startLifetime = 14f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = new Color(0.97f, 0.98f, 1f);
            main.gravityModifier = 0.025f;
            Area(ps, size);
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.15f;
            noise.scrollSpeed = 0.1f;
            ps.Play();
            return ps.gameObject;
        }

        /// <summary>Embers lifting off lava over a box <paramref name="size"/> wide at <paramref name="surface"/>.</summary>
        public static GameObject Embers(Transform parent, Vector3 surface, Vector3 size, float rate = 60f)
        {
            var ps = Make("Embers", parent, surface, FxKind.Spark, 900);
            if (!ps) return null;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.15f), new Color(1f, 0.85f, 0.35f));
            main.gravityModifier = -0.04f;
            Area(ps, size);
            var shape = ps.shape;
            shape.rotation = Vector3.zero;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            velocity.y = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            ps.Play();
            return ps.gameObject;
        }

        static ParticleSystem Make(string name, Transform parent, Vector3 position, FxKind kind, int max)
        {
            if (!FxLibrary.Instance) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (!FxLibrary.Dress(ps, kind))
            {
                Object.Destroy(go);
                return null;
            }
            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            return ps;
        }

        static void Area(ParticleSystem ps, Vector3 size)
        {
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
        }
    }
}

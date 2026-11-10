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
        public static GameObject Snow(Transform parent, Vector3 top, Vector3 size, float rate = 180f) =>
            Drift("Snowfall", FxKind.Blob, parent, top, size, rate);

        /// <summary>
        /// The same drift in soft see-through puffs, for mist and foam: snow's flakes are solid little spheres that take
        /// no notice of a colour's alpha.
        /// </summary>
        public static GameObject Mist(Transform parent, Vector3 top, Vector3 size, float rate = 10f) =>
            Drift("Mist", FxKind.Smoke, parent, top, size, rate);

        static GameObject Drift(string name, FxKind kind, Transform parent, Vector3 top, Vector3 size, float rate)
        {
            var ps = Make(name, parent, top, kind, 3000);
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
            noise.quality = ParticleSystemNoiseQuality.Medium;
            ps.Play();
            return ps.gameObject;
        }

        /// <summary>
        /// Blows <paramref name="weather"/> (made by <see cref="Snow"/>) along <paramref name="wind"/>, in m/s, gusting a
        /// little. Its box is moved upwind by half the way a flake drifts in its life, so the flakes still fall over the
        /// ground they are meant for rather than piling up on one side.
        /// </summary>
        public static void Wind(GameObject weather, Vector3 wind)
        {
            if (!weather || !weather.TryGetComponent(out ParticleSystem ps)) return;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(wind.x * 0.7f, wind.x * 1.3f);
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.z = new ParticleSystem.MinMaxCurve(wind.z * 0.7f, wind.z * 1.3f);
            var noise = ps.noise;
            noise.strength = 0.9f; // gusts: the flakes swirl more in a wind
            float life = ps.main.startLifetime.constantMax;
            weather.transform.position -= new Vector3(wind.x, 0f, wind.z) * (life * 0.5f);
            ps.Clear();
            ps.Simulate(ps.main.duration, true, true); // the prewarm again, now with the wind
            ps.Play();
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
            // Flakes, ash and bubbles are far too small to cast a shadow anyone sees (the blob is a mesh: each one did).
            ps.GetComponent<ParticleSystemRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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

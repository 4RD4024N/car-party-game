using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// Effects that keep going on something that moves - a rocket's exhaust, a nitro jet, EMP crackle, a pickup's
    /// sparkle - built from the <see cref="FxLibrary"/> under a parent. Each returns its root (null without a library,
    /// so the caller keeps its old look); <see cref="Release"/> lets one go: it stops, is left where it is, and is
    /// gone once its last particles are.
    /// </summary>
    public static class FxEmitters
    {
        /// <summary>A rocket's exhaust at <paramref name="local"/> on <paramref name="parent"/> (pointing back along
        /// its -Z): licks of fire, a hot core, and a trail of smoke left in the air behind it.</summary>
        public static GameObject RocketExhaust(Transform parent, Vector3 local, Color color, float scale = 1f)
        {
            if (!FxLibrary.Instance) return null;
            var root = Root("FxExhaust", parent, local, Quaternion.LookRotation(Vector3.back));

            var fire = System(root, "Fire", FxKind.Fire, true, 200, 0.25f);
            var main = fire.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f * scale, 0.9f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(color, Color.white, 0.5f), Color.Lerp(color, new Color(1f, 0.5f, 0.15f), 0.5f));
            Cone(fire, 6f, 0.08f);
            Rate(fire, 90f);
            Shrink(fire, 1f, 0.3f);
            FadeOut(fire, 1f);

            var smoke = System(root, "Smoke", FxKind.Smoke, true, 300, 0.2f);
            main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f * scale, 0.8f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(1f, 1f, 1f, 0.32f);
            main.gravityModifier = -0.03f;
            var emission = smoke.emission;
            emission.enabled = true;
            emission.rateOverTime = 10f;
            emission.rateOverDistance = 2.2f;
            Grow(smoke, 0.6f, 2.8f);
            FadeInOut(smoke);

            var core = System(root, "Core", FxKind.Flare, false, 20, 0f);
            main = core.main;
            main.startLifetime = 0.06f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.1f * scale, 1.5f * scale);
            main.startColor = Color.Lerp(color, Color.white, 0.6f);
            Rate(core, 40f);
            return root.gameObject;
        }

        /// <summary>A jet of fire out of a car's tail (nitro): local to the car, so it keeps its shape at speed.
        /// Its strength (0..1) is set with <see cref="SetStrength"/>.</summary>
        public static GameObject Jet(Transform parent, Vector3 local, Color color)
        {
            if (!FxLibrary.Instance) return null;
            var root = Root("FxJet", parent, local, Quaternion.LookRotation(Vector3.back));
            var fire = System(root, "Fire", FxKind.Fire, false, 300, 0.3f);
            var main = fire.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.1f, 0.16f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(14f, 18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(color, Color.white, 0.6f), color);
            Cone(fire, 4f, 0.06f);
            Rate(fire, 160f);
            var size = fire.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.4f)));
            FadeOut(fire, 1f);

            var core = System(root, "Core", FxKind.Flare, false, 20, 0f);
            main = core.main;
            main.startLifetime = 0.05f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 1.6f);
            main.startColor = Color.Lerp(color, Color.white, 0.5f);
            Rate(core, 50f);
            return root.gameObject;
        }

        /// <summary>A jet's strength: how fast and how far its flame reaches (1 full, 0 out).</summary>
        public static void SetStrength(GameObject jet, float strength)
        {
            if (!jet) return;
            foreach (var system in jet.GetComponentsInChildren<ParticleSystem>())
            {
                var main = system.main;
                main.startSpeedMultiplier = system.name == "Fire" ? Mathf.Lerp(3f, 16f, strength) : 0f;
                main.startSizeMultiplier = system.name == "Fire" ? Mathf.Lerp(0.3f, 0.65f, strength) : Mathf.Lerp(0.6f, 1.4f, strength);
            }
        }

        /// <summary>Electricity crackling over a car for <paramref name="seconds"/>: little bolts jumping across its
        /// body (<paramref name="bounds"/>, in its own space) and sparks off it.</summary>
        public static GameObject Crackle(Transform parent, Bounds bounds, Color color, float seconds)
        {
            var library = FxLibrary.Instance;
            var beam = library ? library.Get(FxKind.Beam) : null;
            if (!beam) return null;
            var root = Root("FxCrackle", parent, Vector3.zero, Quaternion.identity);
            var sparks = System(root, "Sparks", FxKind.Spark, true, 200, 0f);
            var main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);
            main.gravityModifier = 0.6f;
            var shape = sparks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = bounds.center;
            shape.scale = bounds.size;
            Rate(sparks, 40f);
            FadeOut(sparks, 1f);
            var crackle = root.gameObject.AddComponent<FxCrackle>();
            crackle.Begin(bounds, color, beam, seconds);
            return root.gameObject;
        }

        /// <summary>A burning fuse's tip: a hot core spitting sparks every way, and a thin wisp of smoke
        /// (<paramref name="scale"/> 1: a carried bomb's; the giant statue's is bigger).</summary>
        public static GameObject Fuse(Transform parent, float scale)
        {
            if (!FxLibrary.Instance) return null;
            var root = Root("FxFuse", parent, Vector3.zero, Quaternion.identity);
            var sparks = System(root, "Sparks", FxKind.Spark, true, 300, 0f);
            var main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f * scale, 5f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f * scale, 0.07f * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.6f), new Color(1f, 0.55f, 0.15f));
            main.gravityModifier = 0.8f;
            var shape = sparks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.02f * scale;
            Rate(sparks, 70f);
            Shrink(sparks, 1f, 0.2f);
            FadeOut(sparks, 1f);

            var smoke = System(root, "Smoke", FxKind.Smoke, true, 60, 0.2f);
            main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f * scale, 0.4f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.55f, 0.55f, 0.55f, 0.35f);
            main.gravityModifier = -0.12f;
            Rate(smoke, 9f);
            Grow(smoke, 0.5f, 2.2f);
            FadeInOut(smoke);

            var core = System(root, "Core", FxKind.Flare, false, 20, 0f);
            main = core.main;
            main.startLifetime = 0.05f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f * scale, 0.75f * scale);
            main.startColor = new Color(1f, 0.75f, 0.35f);
            Rate(core, 50f);
            return root.gameObject;
        }

        /// <summary>A wreck burning: low flames and a column of dark smoke rising high over it.</summary>
        public static GameObject SmokeColumn(Transform parent, Vector3 position, float scale = 1f)
        {
            if (!FxLibrary.Instance) return null;
            var root = Root("FxSmokeColumn", parent, Vector3.zero, Quaternion.identity);
            root.position = position;
            var smoke = System(root, "Smoke", FxKind.Smoke, true, 120, 0.15f);
            var main = smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f * scale, 2.5f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(1.6f * scale, 2.4f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.2f, 0.19f, 0.18f, 0.7f), new Color(0.35f, 0.34f, 0.33f, 0.6f));
            main.gravityModifier = -0.02f;
            var shape = smoke.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.6f * scale;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            Rate(smoke, 6f);
            Grow(smoke, 0.5f, 3.2f);
            FadeInOut(smoke);
            var spin = smoke.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            var noise = smoke.noise;
            noise.enabled = true;
            noise.strength = 0.8f;
            noise.frequency = 0.15f;
            noise.scrollSpeed = 0.15f;

            var fire = System(root, "Fire", FxKind.Fire, true, 80, 0.3f);
            main = fire.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f * scale, 1.3f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.7f, 0.35f), new Color(1f, 0.45f, 0.15f));
            main.gravityModifier = -0.2f;
            var fireShape = fire.shape;
            fireShape.enabled = true;
            fireShape.shapeType = ParticleSystemShapeType.Sphere;
            fireShape.radius = 0.5f * scale;
            Rate(fire, 14f);
            Shrink(fire, 1f, 0.4f);
            FadeOut(fire, 1f);
            return root.gameObject;
        }

        /// <summary>A pickup's sparkle: motes of its colour rising round it.</summary>
        public static GameObject Sparkle(Transform parent, float radius, Color color)
        {
            if (!FxLibrary.Instance) return null;
            var root = Root("FxSparkle", parent, Vector3.zero, Quaternion.identity);
            var motes = System(root, "Motes", FxKind.Spark, true, 60, 0f);
            var main = motes.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);
            main.gravityModifier = -0.15f;
            var shape = motes.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
            shape.radiusThickness = 0.2f;
            Rate(motes, 9f);
            var colour = motes.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            return root.gameObject;
        }

        /// <summary>Lets an effect go: unparented where it is, no more emitting, gone after its last particles.</summary>
        public static void Release(GameObject fx, float linger = 2f)
        {
            if (!fx) return;
            fx.transform.SetParent(null, true);
            foreach (var system in fx.GetComponentsInChildren<ParticleSystem>())
                system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            foreach (var crackle in fx.GetComponentsInChildren<FxCrackle>()) crackle.enabled = false;
            Object.Destroy(fx, linger);
        }

        // ================= Building blocks =================

        static Transform Root(string name, Transform parent, Vector3 local, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(local, rotation);
            return go.transform;
        }

        static ParticleSystem System(Transform root, string name, FxKind kind, bool world, int max, float randomStart)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = max;
            main.playOnAwake = false;
            var shape = system.shape;
            shape.enabled = false;
            FxLibrary.Dress(system, kind, randomStart);
            system.Play();
            return system;
        }

        static void Rate(ParticleSystem system, float rate)
        {
            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;
        }

        static void Cone(ParticleSystem system, float angle, float radius)
        {
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = radius;
        }

        static void Shrink(ParticleSystem system, float from, float to)
        {
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, from, 1f, to));
        }

        static void Grow(ParticleSystem system, float from, float to)
        {
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from, 0f, 2f), new Keyframe(1f, to)));
        }

        static void FadeOut(ParticleSystem system, float start)
        {
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(start, 0f), new GradientAlphaKey(start * 0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
        }

        static void FadeInOut(ParticleSystem system)
        {
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
        }
    }

    /// <summary>
    /// A force-field bubble (the library's CarParty/Fx Shield): popping up round a car, shimmering, flashing when
    /// struck (<see cref="Flash"/>) and fading out when let go (<see cref="Drop"/>).
    /// </summary>
    public sealed class FxShieldBubble : MonoBehaviour
    {
        static readonly int ColorId = Shader.PropertyToID("_Color"), HitId = Shader.PropertyToID("_Hit"),
            FadeId = Shader.PropertyToID("_Fade"), FillId = Shader.PropertyToID("_Fill");

        Material material;
        Vector3 size;
        float age, hit, dropping = -1f;

        /// <summary>A bubble <paramref name="size"/> across round <paramref name="parent"/>, or null without a library.</summary>
        public static FxShieldBubble Create(Transform parent, Vector3 local, Vector3 size, Color color, float fill = 0.06f)
        {
            var library = FxLibrary.Instance;
            if (!library || !library.Shield) return null;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "FxShield";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var bubble = go.AddComponent<FxShieldBubble>();
            bubble.size = size;
            bubble.material = new Material(library.Shield);
            bubble.material.SetColor(ColorId, color * 3.2f);
            bubble.material.SetFloat(FillId, fill);
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = bubble.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            bubble.Apply();
            return bubble;
        }

        public void Flash() => hit = 1f;

        public void Drop()
        {
            if (dropping < 0f) dropping = 0f;
        }

        void Update()
        {
            age += Time.deltaTime;
            hit = Mathf.MoveTowards(hit, 0f, Time.deltaTime * 3f);
            if (dropping >= 0f)
            {
                dropping += Time.deltaTime;
                if (dropping > 0.35f)
                {
                    Destroy(gameObject);
                    return;
                }
            }
            Apply();
        }

        void Apply()
        {
            // Pops up with an overshoot; swells and fades when dropped.
            float pop = age < 0.25f ? Mathf.Sin(age / 0.25f * Mathf.PI * 0.5f) * 1.08f : Mathf.Lerp(1.08f, 1f, Mathf.Clamp01((age - 0.25f) / 0.15f));
            float fade = 1f;
            if (dropping >= 0f)
            {
                float k = dropping / 0.35f;
                pop *= 1f + 0.25f * k;
                fade = 1f - k;
            }
            transform.localScale = size * Mathf.Max(0.01f, pop) * (1f + 0.015f * Mathf.Sin(age * 9f));
            material.SetFloat(HitId, Mathf.Max(hit, age < 0.3f ? 1f - age / 0.3f : 0f));
            material.SetFloat(FadeId, fade);
        }

        void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }

    /// <summary>Little bolts jumping across a body for a while (<see cref="FxEmitters.Crackle"/>).</summary>
    public sealed class FxCrackle : MonoBehaviour
    {
        Bounds bounds;
        Color color;
        Material beam;
        float until, next;

        public void Begin(Bounds bounds, Color color, Material beam, float seconds)
        {
            this.bounds = bounds;
            this.color = color;
            this.beam = beam;
            until = Time.time + seconds;
        }

        void Update()
        {
            if (Time.time >= until)
            {
                FxEmitters.Release(gameObject, 0.6f);
                return;
            }
            if (Time.time < next) return;
            next = Time.time + Random.Range(0.03f, 0.08f);
            var parent = transform.parent ? transform.parent : transform;
            Vector3 a = parent.TransformPoint(Point()), b = parent.TransformPoint(Point());
            FxBolt.Strike(a, b, Random.Range(0.3f, 0.5f), color, beam, Random.Range(0.08f, 0.14f));
        }

        // A point on the body's outside: on one of its box's faces.
        Vector3 Point()
        {
            var p = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.2f, 1f), Random.Range(-1f, 1f));
            int axis = Random.Range(0, 3);
            if (axis == 1) p.y = 1f;
            else p[axis] = Mathf.Sign(p[axis]);
            return bounds.center + Vector3.Scale(p, bounds.extents);
        }
    }
}

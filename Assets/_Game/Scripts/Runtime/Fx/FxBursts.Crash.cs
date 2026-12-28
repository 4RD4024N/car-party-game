using CarParty.Impact;
using UnityEngine;

namespace CarParty.Fx
{
    // solid things breaking: a hot glow at the contact, a dense fan of fine sparks squeezed out sideways, slower ones that arc and bounce, wreckage on the road
    public static partial class FxBursts
    {
        static ParticleSystem crashSpray, chips;
        static Material crashSparkMaterial;
        static Vector3 lastCrashAt;
        static float lastCrashTime = -10f;

        static void MakeCrashSystems()
        {
            crashSpray = CrashSpray();
            chips = Chips();
            WearOrange(sparks);
            WearOrange(embers);
            lastCrashTime = -10f;
        }

        /// <summary>The gap between two faces that met: sparks leave along it, not back along the hit; off a wall they lean away from it.</summary>
        readonly struct Seam
        {
            readonly Vector3 point, normal, side, up;
            readonly float off, spread;
            readonly bool flat;

            public Seam(Vector3 point, Vector3 normal, float off, float strength)
            {
                this.point = point;
                this.normal = normal;
                this.off = off;
                spread = strength;
                flat = Mathf.Abs(normal.y) > 0.75f;
                side = flat ? Vector3.right : Vector3.Cross(Vector3.up, normal).normalized;
                up = flat ? Vector3.forward : Vector3.Cross(normal, side).normalized;
            }

            public Vector3 Fan(float low, float high) => (side * Random.Range(-1f, 1f) + up * Random.Range(flat ? -1f : low, high)
                + normal * (off + Random.Range(-0.4f, 0.4f)) + (flat ? Vector3.up * Random.Range(0.1f, 0.9f) : Vector3.zero)).normalized;

            public Vector3 Patch() => point + side * Random.Range(-0.35f, 0.35f) * spread + up * Random.Range(-0.12f, 0.2f) * spread;
        }

        static void Crash(in ImpactEvent e, Vector3 point, Vector3 normal, Vector3 sweep, float strength, float budget, Color paint)
        {
            // offline both cars report the same crash: the second only adds to the first
            bool echo = Time.time - lastCrashTime is >= 0f and < 0.12f && (point - lastCrashAt).sqrMagnitude < 2.5f;
            lastCrashAt = point;
            lastCrashTime = Time.time;
            float share = echo ? budget * 0.3f : budget;
            var seam = new Seam(point, normal, e.other == ImpactOther.Car ? 0f : 0.45f, strength);
            Strike(seam, sweep, strength, share);
            if (!echo) Glow(point, sweep, strength);
            if (e.Tier < ImpactTier.Smash) return;

            Vector3 Thrown(float speed) => seam.Fan(0f, 1.2f) * Random.Range(1.5f, speed) + sweep * 0.7f + Vector3.up * Random.Range(0.5f, 2.2f);
            bool two = e.other == ImpactOther.Car && e.otherColor.a > 0f;
            int pieces = Mathf.RoundToInt(Mathf.Lerp(5f, 26f, strength) * share);
            for (int i = 0; i < pieces; i++)
            {
                Color bit;
                if (i % 5 < 2)
                {
                    bit = two && (i & 1) == 1 ? e.otherColor : paint;
                    bit = Color.Lerp(bit, Color.black, Random.Range(0f, 0.25f));
                }
                else bit = i % 5 == 4 ? new Color(0.5f, 0.52f, 0.55f) : new Color(0.07f, 0.07f, 0.08f) * Random.Range(0.8f, 1.8f);
                bit.a = 1f;
                // small ones many, big ones few
                float big = Random.value;
                Emit(debris, seam.Patch(), Thrown(3.5f + 5f * strength), Mathf.Lerp(0.035f, 0.13f, big * big), Random.Range(2.5f, 5f), bit, true);
            }
            if (e.Tier == ImpactTier.Wreck)
                for (int i = Mathf.RoundToInt(Mathf.Lerp(8f, 24f, strength) * share); i > 0; i--)
                    Chip(seam.Patch(), Thrown(4f + 4f * strength), Random.Range(0.018f, 0.04f), 1f, Random.Range(2f, 4f), GlassColor);
            Dust(point, normal, sweep, Mathf.RoundToInt(Mathf.Lerp(1f, 5f, strength) * share), 0.7f + 0.9f * strength, new Color(0.42f, 0.39f, 0.36f, 0.42f));
        }

        static readonly Color GlassColor = new(0.72f, 0.88f, 0.92f, 1f);

        // fine sparks, dense and short, and slower ones that arc over, bounce and split
        static void Strike(in Seam seam, Vector3 sweep, float strength, float share)
        {
            int fine = Mathf.RoundToInt(Mathf.Lerp(10f, 300f, Mathf.Pow(strength, 1.25f)) * share);
            for (int i = 0; i < fine; i++)
            {
                // most stay near the contact, a few shoot far out
                float reach = Random.value;
                reach *= reach;
                Emit(crashSpray, seam.Patch(), seam.Fan(-0.35f, 1.15f) * Mathf.Lerp(3f, 10f + 13f * strength, reach) + sweep,
                    Random.Range(0.035f, 0.07f), Random.Range(0.3f, 0.75f) + 0.45f * strength * Random.value, SparkOrange());
            }
            int arcs = Mathf.RoundToInt(Mathf.Lerp(2f, 48f, strength) * share);
            for (int i = 0; i < arcs; i++)
                Emit(sparks, seam.Patch(), seam.Fan(0.1f, 1.3f) * Random.Range(2.5f, 6f + 5f * strength) + sweep,
                    Random.Range(0.045f, 0.085f), Random.Range(0.7f, 1.1f + 0.8f * strength), new Color(1f, Random.Range(0.42f, 0.66f), 0.16f, 1f));
        }

        static Color SparkOrange() => new(1f, Random.Range(0.36f, 0.66f), Random.Range(0.06f, 0.2f), 1f);

        static void Glow(Vector3 point, Vector3 sweep, float strength)
        {
            Emit(flash, point, Vector3.zero, Mathf.Lerp(0.7f, 4f, strength), Mathf.Lerp(0.08f, 0.2f, strength), new Color(1f, 0.58f, 0.22f, 1f));
            Emit(flash, point, sweep * 0.3f, Mathf.Lerp(0.3f, 1.5f, strength), Mathf.Lerp(0.05f, 0.12f, strength), new Color(1f, 0.86f, 0.62f, 1f));
            if (strength > 0.3f)
                lights.Flash(point + Vector3.up * 0.3f, new Color(1f, 0.6f, 0.28f), Mathf.Lerp(2f, 11f, strength), Mathf.Lerp(4f, 11f, strength), Mathf.Lerp(0.12f, 0.32f, strength));
        }

        /// <summary>A panel or wheel tearing off a car: sparks out of the break, bits of its paint and bracket, a puff of grit.</summary>
        public static bool Tear(Vector3 at, Vector3 outward, Vector3 carVelocity, Color paint)
        {
            if (!Ready()) return false;
            float budget = Core.GraphicsOptions.Effects.Value > 0f ? 1f : 0.5f;
            var normal = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.up;
            var sweep = Vector3.ClampMagnitude(carVelocity, 25f) * 0.5f;
            var seam = new Seam(at, normal, 0.8f, 0.4f);
            Strike(seam, sweep, 0.35f, budget);
            for (int i = Mathf.RoundToInt(9f * budget); i > 0; i--)
            {
                var bit = (i & 1) == 0 ? paint : new Color(0.09f, 0.09f, 0.1f);
                bit.a = 1f;
                Chip(at, seam.Fan(0f, 1.2f) * Random.Range(1.5f, 5f) + sweep + Vector3.up, Random.Range(0.03f, 0.08f), Random.Range(1f, 2f), Random.Range(1.5f, 3f), bit);
            }
            Dust(at, normal, sweep, Mathf.RoundToInt(4f * budget), 0.6f, new Color(0.55f, 0.52f, 0.48f, 0.5f));
            return true;
        }

        /// <summary>Loose ground thrown up by something going off in it (a buried mine), size metres across: a heave of grains and lumps, a glow from below.</summary>
        public static bool Earth(Vector3 point, float size, Color color)
        {
            if (!Ready()) return false;
            float s = Mathf.Clamp(size, 1f, 15f) / 5f, root_ = Mathf.Sqrt(s);
            int lumps = Mathf.RoundToInt(Mathf.Clamp(60f * s, 25f, 110f) * (Core.GraphicsOptions.Effects.Value > 0f ? 1f : 0.5f));
            for (int i = 0; i < lumps; i++)
            {
                var out_ = Random.insideUnitCircle;
                float big = Random.value;
                var tone = Color.Lerp(color, Color.black, Random.Range(0.05f, 0.45f));
                tone.a = 1f;
                Chip(point + new Vector3(out_.x, 0.1f, out_.y) * 0.4f * s, new Vector3(out_.x * 5.5f, Random.Range(4f, 11f), out_.y * 5.5f) * root_,
                    Mathf.Lerp(0.03f, 0.16f, big * big) * root_, 1f, Random.Range(1.3f, 2.4f), tone);
            }
            Emit(flash, point + Vector3.up * 0.3f, Vector3.zero, size * 0.9f, 0.16f, new Color(1f, 0.6f, 0.25f, 1f));
            lights.Flash(point + Vector3.up * 0.8f, new Color(1f, 0.6f, 0.28f), 9f * root_, size * 2.2f, 0.3f);
            return true;
        }

        /// <summary>One chip of solid stuff, tumbling, falling and lying a moment; longer than 1 it is a splinter.</summary>
        static void Chip(Vector3 position, Vector3 velocity, float size, float longer, float life, Color color)
        {
            chips.Emit(new ParticleSystem.EmitParams
            {
                position = position, velocity = velocity, startLifetime = life, startColor = color,
                startSize3D = new Vector3(size * longer, size, size),
                rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
            }, 1);
        }

        // what was drawn as round drops: chips of concrete, splinters, paint flakes, glass. Small and many, so no shadows
        static ParticleSystem Chips()
        {
            var system = Create("Chips", FxKind.Debris, 600);
            var main = system.main;
            main.gravityModifier = 1.9f;
            main.startRotation3D = true;
            main.startSize3D = true;
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-10f, 10f);
            spin.y = new ParticleSystem.MinMaxCurve(-10f, 10f);
            spin.z = new ParticleSystem.MinMaxCurve(-10f, 10f);
            Collide(system, 0.25f, 0.55f);
            SizeCurve(system, new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f));
            system.GetComponent<ParticleSystemRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return system;
        }

        // orange through and through: the shared spark's white heart washes out against a day sky
        static void WearOrange(ParticleSystem system)
        {
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            if (!crashSparkMaterial && renderer.sharedMaterial && renderer.sharedMaterial.HasProperty("_Core"))
            {
                crashSparkMaterial = new Material(renderer.sharedMaterial) { name = "FxHotSpark" };
                crashSparkMaterial.SetFloat("_Core", 0.35f);
            }
            if (crashSparkMaterial) renderer.sharedMaterial = crashSparkMaterial;
        }

        static ParticleSystem CrashSpray()
        {
            var system = Create("CrashSpray", FxKind.Spark, 1000);
            var main = system.main;
            main.gravityModifier = 0.9f;
            // thrown hard, then hanging: the air stops something this light at once
            Drag(system, 0.16f);
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.velocityScale = 0.055f;
            renderer.lengthScale = 1.4f;
            WearOrange(system);
            SizeCurve(system, new Keyframe(0f, 1f), new Keyframe(0.6f, 0.9f), new Keyframe(1f, 0.45f));
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.72f, 0.4f), 0.35f),
                    new GradientColorKey(new Color(1f, 0.28f, 0.07f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            return system;
        }
    }
}

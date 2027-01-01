using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>One-off effects shared by all modes; look only, per machine. Calls return false without a library.</summary>
    public static partial class FxBursts
    {
        static ParticleSystem flash, fireball, fire, smoke, sparks, tintSparks, embers, ring, debris, blobs, tracers, fireworks, burning, confetti, scorch,
            motes, pluses, heatRing, heatHaze, lavaBlobs, strandSpray;
        /// <summary>Bits of ground a tyre flings up, one system per shape (Surfaces.DebrisShape); null without the atlas.</summary>
        static ParticleSystem[] groundBits;
        static FxFlashLights lights;
        static FxClock clock;
        static GameObject root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => root = null;

        static bool Ready()
        {
            if (root) return true;
            if (!FxLibrary.Instance || !Application.isPlaying) return false;
            root = new GameObject("[Fx] Bursts");
            Object.DontDestroyOnLoad(root);
            flash = Flash();
            fireball = Fireball();
            fire = Fire();
            smoke = Smoke();
            sparks = Sparks();
            embers = Embers();
            ring = Ring();
            debris = Debris();
            blobs = Blobs();
            tintSparks = TintSparks();
            tracers = Tracers();
            fireworks = Fireworks();
            burning = Fireworks();
            burning.name = "Burning";
            var fall = burning.main;
            fall.gravityModifier = 1.1f;
            fall.maxParticles = 80;
            confetti = Confetti();
            scorch = Scorch();
            motes = Motes();
            pluses = Pluses();
            heatRing = HeatRing();
            heatHaze = HeatHaze();
            lavaBlobs = LavaBlobs();
            strandSpray = StrandSpray();
            MakeCrashSystems();
            groundBits = GroundBits(root.transform, Resources.Load<Material>(GroundBitsMaterial));
            clock = root.AddComponent<FxClock>();
            lights = root.AddComponent<FxFlashLights>();
            return true;
        }

        /// <summary>Explosion at point about size metres across (a car's is ~5).</summary>
        public static bool Explosion(Vector3 point, float size) => Explosion(point, size, null);

        /// <summary>Explosion as above; a car's (paint is its colour) throws bits of its own paintwork among the dark metal.</summary>
        public static bool Explosion(Vector3 point, float size, Color? paint)
        {
            if (!Ready()) return false;
            float s = Mathf.Clamp(size, 0.5f, 20f) / 5f;

            Emit(flash, point, Vector3.zero, size * 2.4f, 0.3f, new Color(1f, 0.6f, 0.26f, 1f));
            Emit(flash, point, Vector3.zero, size * 1.1f, 0.14f, new Color(1f, 0.88f, 0.66f, 1f));

            int balls = Mathf.Clamp(Mathf.RoundToInt(9 * Mathf.Sqrt(s)), 5, 14);
            for (int i = 0; i < balls; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.8f + 0.1f;
                var at = point + dir * Random.Range(0.1f, 0.6f) * s;
                Emit(fireball, at, dir * Random.Range(2f, 6f) * s + Vector3.up * 1.2f * s,
                    size * Random.Range(0.5f, 0.75f), Random.Range(1.5f, 2.1f), Color.white);
            }
            for (int i = 0; i < Mathf.Clamp(Mathf.RoundToInt(10 * Mathf.Sqrt(s)), 6, 16); i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.7f + 0.15f;
                Emit(fire, point + dir * Random.Range(0.1f, 0.5f) * s, dir * Random.Range(3f, 7f) * s,
                    size * Random.Range(0.45f, 0.7f), Random.Range(0.45f, 0.75f), new Color(1f, Random.Range(0.55f, 0.75f), 0.3f, 1f));
            }
            for (int i = 0; i < Mathf.Clamp(Mathf.RoundToInt(7 * s), 4, 12); i++)
            {
                var dir = Random.insideUnitSphere;
                Emit(smoke, point + dir * 0.8f * s + Vector3.up * 0.4f * s,
                    new Vector3(dir.x, 0f, dir.z) * 1.8f * s + Vector3.up * Random.Range(1.5f, 3f) * s,
                    size * Random.Range(0.55f, 0.85f), Random.Range(2.8f, 4.2f), new Color(0.42f, 0.4f, 0.38f, 0.6f));
            }
            lights.Flash(point, new Color(1f, 0.62f, 0.3f), 16f * Mathf.Sqrt(s), size * 3.4f, 0.65f);
            for (int i = 0; i < 3; i++)
                Emit(heatHaze, point + Vector3.up * (0.4f + 0.5f * i) * s + Random.insideUnitSphere * 0.4f * s, Vector3.up * Random.Range(1.2f, 2.2f) * s,
                    size * Random.Range(1.1f, 1.5f), Random.Range(1.2f, 1.8f), Color.white);
            if (Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out var hit, 4f + size, ~0, QueryTriggerInteraction.Ignore))
            {
                Emit(ring, hit.point + Vector3.up * 0.08f, Vector3.zero, size * 2.4f, 0.38f, new Color(1f, 0.82f, 0.62f, 0.42f));
                Emit(heatRing, hit.point + Vector3.up * 0.12f, Vector3.zero, size * 3.4f, 0.42f, new Color(1f, 0.9f, 0.8f, 1f));
                Emit(scorch, hit.point + Vector3.up * 0.04f, Vector3.zero, size * Random.Range(1f, 1.25f), Random.Range(3f, 4f), ScorchNavy);
                var dust = Surfaces.DriveSurfaces.Of(hit).smokeColor;
                dust.a = 0.5f;
                int puffs = Mathf.Clamp(Mathf.RoundToInt(14 * Mathf.Sqrt(s)), 8, 20);
                for (int i = 0; i < puffs; i++)
                {
                    float a = (i + Random.value * 0.6f) / puffs * Mathf.PI * 2f;
                    var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Emit(smoke, hit.point + outward * 0.6f * s + Vector3.up * 0.3f, outward * Random.Range(6f, 9f) * s + Vector3.up * 0.4f,
                        size * Random.Range(0.25f, 0.4f), Random.Range(1.4f, 2.2f), dust);
                }
            }

            int sparkCount = Mathf.Clamp(Mathf.RoundToInt(60 * s), 20, 120);
            for (int i = 0; i < sparkCount; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y);
                Emit(sparks, point, dir * Random.Range(6f, 20f) * Mathf.Sqrt(s), Random.Range(0.06f, 0.14f),
                    Random.Range(0.5f, 1.2f), new Color(1f, Random.Range(0.42f, 0.7f), 0.16f, 1f));
            }
            float budget = Core.GraphicsOptions.Effects.Value > 0f ? 1f : 0.5f;
            for (int i = Mathf.RoundToInt(Mathf.Clamp(140f * s, 40f, 260f) * budget); i > 0; i--)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y);
                float reach = Random.value;
                Emit(crashSpray, point, dir * Mathf.Lerp(5f, 30f, reach * reach) * Mathf.Sqrt(s), Random.Range(0.05f, 0.1f), Random.Range(0.4f, 1.1f), SparkOrange());
            }
            // burning lumps flying off in arcs, each with its own trail
            for (int i = Mathf.RoundToInt(Mathf.Clamp(9f * s, 4f, 16f) * budget); i > 0; i--)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.5f;
                Emit(burning, point, dir.normalized * Random.Range(7f, 15f) * Mathf.Sqrt(s), Random.Range(0.1f, 0.2f) * Mathf.Sqrt(s), Random.Range(0.9f, 1.7f),
                    new Color(1f, Random.Range(0.35f, 0.55f), 0.1f, 1f));
            }
            for (int i = 0; i < Mathf.Clamp(Mathf.RoundToInt(30 * s), 10, 60); i++)
            {
                var dir = Random.insideUnitSphere;
                Emit(embers, point + dir * s, dir * 3f * s + Vector3.up * Random.Range(1f, 4f),
                    Random.Range(0.05f, 0.1f), Random.Range(1.5f, 3f), new Color(1f, 0.45f, 0.12f, 1f));
            }
            for (int i = 0; i < Mathf.Clamp(Mathf.RoundToInt(20 * s), 8, 36); i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.4f;
                var bit = paint.HasValue && Random.value < 0.45f
                    ? Color.Lerp(paint.Value, new Color(0.1f, 0.09f, 0.08f), Random.Range(0.15f, 0.45f))
                    : new Color(0.12f, 0.11f, 0.1f) * Random.Range(0.8f, 1.3f);
                bit.a = 1f;
                float big = Random.value;
                Emit(debris, point + dir * 0.3f, dir.normalized * Random.Range(5f, 13f) * Mathf.Sqrt(s),
                    Mathf.Lerp(0.05f, 0.26f, big * big) * Mathf.Sqrt(s), Random.Range(2.2f, 4.5f), bit, true);
            }
            return true;
        }

        /// <summary>Hit at point, strength 0 (scrape) to 1 (crash): thrown sparks, a flash, and dust for a hard one.</summary>
        public static bool Impact(Vector3 point, float strength)
        {
            if (!Ready()) return false;
            strength = Mathf.Clamp01(strength);
            Strike(new Seam(point, Vector3.up, 0.3f, strength), Vector3.zero, strength, Core.GraphicsOptions.Effects.Value > 0f ? 1f : 0.5f);
            Glow(point, Vector3.zero, strength);
            if (strength > 0.3f)
                for (int i = 0; i < 1 + Mathf.RoundToInt(strength * 3f); i++)
                    Emit(smoke, point + Random.insideUnitSphere * 0.3f, Random.insideUnitSphere * 1.5f + Vector3.up * 0.6f,
                        Random.Range(0.8f, 1.5f) * (0.6f + strength), Random.Range(0.9f, 1.4f), new Color(0.75f, 0.72f, 0.68f, 0.55f));
            return true;
        }

        const int MaxImpactBurstsPerFrame = 3;
        static int impactBurstFrame = -1, impactBurstsThisFrame;

        /// <summary>Hit drawn as what was hit (docs/IMPACT_PLAN.md section 4); sparks, dust, chips or shards by material. At most three a frame.</summary>
        public static bool Impact(in CarParty.Impact.ImpactEvent e, Color carPaint, Vector3 along)
        {
            if (!Ready()) return false;
            if (e.other == CarParty.Impact.ImpactOther.Weapon && e.surface == CarParty.Impact.ImpactSurface.MetalCar)
                return Impact(e.point, Mathf.Clamp01(e.equivalent / 20f));
            if (Time.frameCount != impactBurstFrame)
            {
                impactBurstFrame = Time.frameCount;
                impactBurstsThisFrame = 0;
            }
            if (impactBurstsThisFrame >= MaxImpactBurstsPerFrame) return true;
            impactBurstsThisFrame++;

            var tier = e.Tier;
            float strength = Mathf.Clamp01(e.equivalent / 20f);
            // its own speed counts: a cone hit fast throws dust far
            float fling = Mathf.Clamp01(e.speed / 20f);
            float budget = Core.GraphicsOptions.Effects.Value > 0f ? 1f : 0.5f;
            Vector3 normal = e.normal.sqrMagnitude > 0.01f ? e.normal.normalized : Vector3.up;
            Vector3 sweep = Vector3.ClampMagnitude(along, 20f) * 0.35f;
            Vector3 point = e.point;
            int Count(float n) => Mathf.Max(0, Mathf.RoundToInt(n * budget));

            switch (e.surface)
            {
                case CarParty.Impact.ImpactSurface.MetalCar:
                case CarParty.Impact.ImpactSurface.MetalBarrier:
                    if (tier >= CarParty.Impact.ImpactTier.Hit) Crash(e, point, normal, sweep, strength, budget, carPaint);
                    break;
                case CarParty.Impact.ImpactSurface.Concrete:
                    if (tier >= CarParty.Impact.ImpactTier.Hit) Strike(new Seam(point, normal, 0.6f, strength), sweep, strength * 0.6f, budget * 0.6f);
                    Dust(point, normal, sweep, Count(1f + 4f * strength), 0.6f + strength, new Color(0.72f, 0.7f, 0.66f, 0.6f));
                    Bits(point, normal, sweep, Count(Mathf.Lerp(4f, 26f, strength)), 0.03f, 0.13f, fling, new Color(0.55f, 0.54f, 0.5f));
                    break;
                case CarParty.Impact.ImpactSurface.Wood:
                    Bits(point, normal, sweep, Count(Mathf.Lerp(5f, 28f, fling)), 0.03f, 0.08f, fling, new Color(0.66f, 0.48f, 0.27f), 4f);
                    Dust(point, normal, sweep, Count(1f + 2f * fling), 0.5f + fling, new Color(0.7f, 0.6f, 0.45f, 0.45f));
                    break;
                case CarParty.Impact.ImpactSurface.Plastic:
                    Dust(point, normal, sweep, Count(1f + 2f * fling), 0.35f + 0.5f * fling, new Color(0.85f, 0.85f, 0.82f, 0.4f));
                    break;
                case CarParty.Impact.ImpactSurface.Rubber:
                    Dust(point, normal, sweep, Count(1f + 2f * fling), 0.4f + 0.5f * fling, new Color(0.35f, 0.33f, 0.31f, 0.45f));
                    break;
                case CarParty.Impact.ImpactSurface.Soft:
                    Bits(point, normal, sweep, Count(Mathf.Lerp(8f, 30f, fling)), 0.015f, 0.03f, fling * 0.7f, new Color(0.86f, 0.74f, 0.36f), 7f);
                    Dust(point, normal, sweep, Count(2f + 3f * fling), 0.7f + fling, new Color(0.82f, 0.74f, 0.5f, 0.5f));
                    break;
                case CarParty.Impact.ImpactSurface.Glass:
                    Bits(point, normal, sweep, Count(Mathf.Lerp(10f, 40f, fling)), 0.02f, 0.06f, fling, GlassColor);
                    for (int i = 0; i < Count(6f + 10f * fling); i++)
                        Emit(tintSparks, point, Spray(normal, sweep, 0.9f) * Random.Range(2f, 6f), Random.Range(0.03f, 0.06f),
                            Random.Range(0.15f, 0.35f), new Color(0.85f, 0.97f, 1f, 1f));
                    break;
            }

            // metal has its own wreckage, glow and dust (Crash)
            bool metal = e.surface is CarParty.Impact.ImpactSurface.MetalCar or CarParty.Impact.ImpactSurface.MetalBarrier;
            if (tier >= CarParty.Impact.ImpactTier.Smash && !metal)
            {
                int flakes = Count(Mathf.Lerp(6f, 18f, strength));
                bool two = e.other == CarParty.Impact.ImpactOther.Car && e.otherColor.a > 0f;
                for (int i = 0; i < flakes; i++)
                {
                    var paint = two && (i & 1) == 1 ? e.otherColor : carPaint;
                    paint.a = 1f;
                    Chip(point, Spray(normal, sweep, 0.8f) * Random.Range(2f, 6f) + Vector3.up * 1.5f,
                        Random.Range(0.03f, 0.07f), Random.Range(1f, 1.8f), Random.Range(1.2f, 2.4f), paint);
                }
                bool hot = e.surface == CarParty.Impact.ImpactSurface.Concrete;
                if (hot)
                    Glow(point, sweep, strength * 0.65f);
                if (tier >= CarParty.Impact.ImpactTier.Wreck)
                    Dust(point, normal, sweep, Count(2f + 3f * strength), 1f + strength, new Color(0.6f, 0.58f, 0.55f, 0.55f));
            }
            return true;
        }

        /// <summary>Fractions of each particle a scrape still owes, carried frame to frame.</summary>
        public struct ScrapeDebt
        {
            public float sparks, streaks, glow, embers, flakes, bits, dust;
        }

        /// <summary>One frame of a scrape at point (docs/IMPACT_PLAN.md section 7) scaled by heat 0..1; output depends on the surface.</summary>
        public static bool Scrape(Vector3 point, Vector3 normal, Vector3 carVelocity, CarParty.Impact.ImpactSurface surface,
            bool roof, float heat, float dt, Color paint, ref ScrapeDebt debt)
        {
            if (!Ready() || !(dt > 0f)) return false;
            float h = Mathf.Clamp01(heat);
            float b = (Core.GraphicsOptions.Effects.Value > 0f ? 1f : 0.5f) * dt;
            if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
            normal.Normalize();
            Vector3 along = Vector3.ProjectOnPlane(carVelocity, normal);
            paint.a = 1f;
            bool metal = roof || surface == CarParty.Impact.ImpactSurface.MetalCar || surface == CarParty.Impact.ImpactSurface.MetalBarrier;
            bool concrete = !roof && surface == CarParty.Impact.ImpactSurface.Concrete;

            if (metal || concrete)
            {
                float rate = metal ? (40f + 260f * h) * (roof ? 1.3f : 1f) : 15f + 90f * h;
                for (int i = Take(ref debt.sparks, rate * b); i > 0; i--)
                {
                    // torn off the moving car: they keep part of its speed and fall behind it along the face
                    var v = along * Random.Range(0.15f, 0.75f) + normal * Random.Range(0.5f, 3f + 5f * h)
                            + Vector3.up * Random.Range(0.3f, 2.5f) + Random.insideUnitSphere * (1f + 3f * h);
                    var hot = Color.Lerp(new Color(1f, 0.62f, 0.22f, 1f), Color.white, h * Random.Range(0.3f, 1f));
                    float size = Random.Range(0.07f, 0.13f) * (concrete ? 1.3f : 1f) * (1f + 0.6f * h);
                    Emit(sparks, point + Random.insideUnitSphere * 0.08f, v, size, Random.Range(0.3f, 0.8f) * (0.8f + 0.6f * h), hot);
                }
                if (metal && h > 0.45f)
                    for (int i = Take(ref debt.streaks, (h - 0.45f) * 80f * b); i > 0; i--)
                        Emit(sparks, point, along * Random.Range(0.5f, 0.9f) + normal * Random.Range(4f, 9f) + Vector3.up * Random.Range(2f, 5f),
                            Random.Range(0.08f, 0.14f), Random.Range(0.5f, 0.9f), Color.Lerp(new Color(1f, 0.8f, 0.5f, 1f), Color.white, 0.6f));
                if (h > (metal ? 0.12f : 0.4f))
                    for (int i = Take(ref debt.glow, 30f * b); i > 0; i--)
                        Emit(flash, point + normal * 0.05f, Vector3.zero, (0.4f + 0.9f * h) * Random.Range(0.7f, 1.2f), 0.05f,
                            new Color(1f, 0.75f, 0.45f, 0.9f));
                if (metal)
                    for (int i = Take(ref debt.embers, (4f + 20f * h) * b); i > 0; i--)
                        Emit(embers, point + normal * 0.1f, along * 0.2f + normal * Random.Range(0.3f, 1f) + Vector3.up * 0.6f,
                            Random.Range(0.04f, 0.08f), Random.Range(0.6f, 1.4f), new Color(1f, 0.5f, 0.15f, 1f));
            }

            if (h > 0.35f && surface != CarParty.Impact.ImpactSurface.Soft)
                for (int i = Take(ref debt.flakes, (3f + 12f * h) * b); i > 0; i--)
                {
                    var c = Random.value < 0.65f ? paint : new Color(0.62f, 0.63f, 0.66f, 1f);
                    Chip(point, along * Random.Range(0.1f, 0.5f) + normal * Random.Range(1f, 3f) + Vector3.up * Random.Range(0.5f, 2f),
                        Random.Range(0.025f, 0.055f), 1.2f, Random.Range(0.8f, 1.5f), c);
                }

            Color bitColor = default, dustColor = default;
            float bitRate = 0f, dustRate = 0f, dustSize = 0.6f;
            switch (roof ? CarParty.Impact.ImpactSurface.MetalBarrier : surface)
            {
                case CarParty.Impact.ImpactSurface.MetalCar:
                case CarParty.Impact.ImpactSurface.MetalBarrier:
                    if (h > 0.5f) { dustRate = 2f + 6f * h; dustColor = new Color(0.55f, 0.55f, 0.55f, 0.35f); }
                    break;
                case CarParty.Impact.ImpactSurface.Concrete:
                    bitRate = 6f + 25f * h; bitColor = new Color(0.58f, 0.57f, 0.53f);
                    dustRate = 6f + 22f * h; dustColor = new Color(0.74f, 0.72f, 0.68f, 0.45f); dustSize = 0.6f + 0.8f * h;
                    break;
                case CarParty.Impact.ImpactSurface.Wood:
                    bitRate = 8f + 30f * h; bitColor = new Color(0.68f, 0.5f, 0.3f);
                    dustRate = 3f + 8f * h; dustColor = new Color(0.7f, 0.6f, 0.45f, 0.35f);
                    break;
                case CarParty.Impact.ImpactSurface.Plastic:
                    bitRate = 2f + 6f * h; bitColor = new Color(1f, 0.5f, 0.15f);
                    dustRate = 4f + 8f * h; dustColor = new Color(0.88f, 0.86f, 0.82f, 0.3f); dustSize = 0.4f;
                    break;
                case CarParty.Impact.ImpactSurface.Rubber:
                    dustRate = 6f + 14f * h; dustColor = new Color(0.2f, 0.19f, 0.18f, 0.45f); dustSize = 0.6f + 0.6f * h;
                    break;
                case CarParty.Impact.ImpactSurface.Soft:
                    bitRate = 10f + 30f * h; bitColor = new Color(0.86f, 0.74f, 0.36f);
                    dustRate = 4f + 10f * h; dustColor = new Color(0.82f, 0.74f, 0.5f, 0.4f); dustSize = 0.7f;
                    break;
                case CarParty.Impact.ImpactSurface.Glass:
                    bitRate = 4f + 10f * h; bitColor = new Color(0.78f, 0.93f, 1f);
                    for (int i = Mathf.RoundToInt((10f + 30f * h) * b); i > 0; i--)
                        Emit(tintSparks, point, along * 0.3f + normal * Random.Range(1f, 3f) + Random.insideUnitSphere,
                            Random.Range(0.02f, 0.04f), Random.Range(0.1f, 0.3f), new Color(0.9f, 0.97f, 1f, 1f));
                    break;
            }
            for (int i = Take(ref debt.bits, bitRate * b); i > 0; i--)
                Chip(point, along * Random.Range(0.1f, 0.4f) + normal * Random.Range(1f, 3f + 3f * h) + Vector3.up * Random.Range(0.5f, 2.5f),
                    Random.Range(0.025f, 0.07f), surface == CarParty.Impact.ImpactSurface.Wood && !roof ? Random.Range(2f, 4f) : 1f,
                    Random.Range(0.7f, 1.6f), Color.Lerp(bitColor, Color.black, Random.Range(0f, 0.3f)));
            for (int i = Take(ref debt.dust, dustRate * b); i > 0; i--)
                Emit(smoke, point + normal * 0.2f + Random.insideUnitSphere * 0.15f,
                    along * Random.Range(0.05f, 0.25f) + normal * Random.Range(0.4f, 1.2f) + Vector3.up * Random.Range(0.3f, 0.9f),
                    dustSize * Random.Range(0.7f, 1.3f), Random.Range(0.8f, 1.6f), dustColor);
            return true;
        }

        /// <summary>The underbody slamming the road on a hard landing (hard 0..1): a flat fan of sparks dragged out behind the
        /// car, keeping much of its speed, and a flash under it.</summary>
        public static bool Bottom(Vector3 point, Vector3 carVelocity, float hard)
        {
            if (!Ready()) return false;
            float h = Mathf.Clamp01(hard);
            float budget = Core.GraphicsOptions.Effects.Value > 0f ? 1f : 0.5f;
            var flat = Vector3.ProjectOnPlane(carVelocity, Vector3.up);
            bool moving = flat.sqrMagnitude > 1f;
            var back = moving ? -flat.normalized : Vector3.zero;
            var right = moving ? Vector3.Cross(Vector3.up, flat.normalized) : Vector3.right;
            int count = Mathf.RoundToInt(Mathf.Lerp(24f, 80f, h) * budget);
            for (int i = 0; i < count; i++)
            {
                float side = Random.Range(-1f, 1f);
                var at = point + right * side * 0.75f + back * Random.Range(-0.8f, 0.8f);
                var v = flat * Random.Range(0.35f, 0.85f) + back * Random.Range(0.5f, 4f) + right * side * Random.Range(1f, 4.5f)
                        + Vector3.up * Random.Range(0.3f, 1.8f + 2.2f * h);
                var hot = Color.Lerp(new Color(1f, 0.58f, 0.2f, 1f), Color.white, Random.Range(0.15f, 0.85f));
                Emit(sparks, at, v, Random.Range(0.06f, 0.13f), Random.Range(0.35f, 0.85f), hot);
            }
            Emit(flash, point + Vector3.up * 0.05f, Vector3.zero, Mathf.Lerp(1.4f, 2.8f, h), 0.09f, new Color(1f, 0.75f, 0.45f, 1f));
            lights.Flash(point + Vector3.up * 0.25f, new Color(1f, 0.7f, 0.4f), Mathf.Lerp(1.5f, 4f, h), Mathf.Lerp(3f, 5.5f, h), 0.12f);
            return true;
        }

        /// <summary>Something loose by the road pulled up into a passing car's wake: a dry leaf or a scrap of paper fluttering
        /// after it, or (wisp) a faint swirl of road dust.</summary>
        public static bool Litter(Vector3 point, Vector3 velocity, Color color, bool wisp)
        {
            if (!Ready()) return false;
            if (wisp)
            {
                Emit(smoke, point + Vector3.up * 0.15f, velocity * 0.6f, Random.Range(0.5f, 0.9f), Random.Range(0.7f, 1.2f), color);
                return true;
            }
            if (groundBits == null)
            {
                Emit(blobs, point, velocity, Random.Range(0.04f, 0.07f), Random.Range(0.9f, 1.5f), color, true);
                return true;
            }
            // light and flat: slower than the grass a tyre throws, and it hangs in the air a moment longer
            Emit(groundBits[(int)Surfaces.DebrisShape.Blade], point, velocity, Random.Range(0.16f, 0.28f), Random.Range(1.4f, 2.2f), color);
            return true;
        }

        static int Take(ref float debt, float add)
        {
            debt += add;
            int n = Mathf.FloorToInt(debt);
            debt -= n;
            return Mathf.Min(n, 40);
        }

        static Vector3 Spray(Vector3 normal, Vector3 sweep, float spread)
        {
            var dir = (normal + Random.insideUnitSphere * spread).normalized;
            dir.y = Mathf.Abs(dir.y) * 0.7f + 0.2f;
            return (dir + sweep * 0.1f).normalized;
        }

        static void Dust(Vector3 point, Vector3 normal, Vector3 sweep, int count, float size, Color color)
        {
            for (int i = 0; i < count; i++)
                Emit(smoke, point + Random.insideUnitSphere * 0.25f, Spray(normal, sweep, 1f) * Random.Range(0.8f, 2f) + sweep * 0.2f,
                    size * Random.Range(0.7f, 1.2f), Random.Range(0.7f, 1.3f), color);
        }

        static void Bits(Vector3 point, Vector3 normal, Vector3 sweep, int count, float minSize, float maxSize, float fling, Color color,
            float longest = 1.4f)
        {
            for (int i = 0; i < count; i++)
            {
                float big = Random.value;
                Chip(point, Spray(normal, sweep, 0.8f) * Random.Range(2f, 4f + 6f * fling) + sweep * 0.5f, Mathf.Lerp(minSize, maxSize, big * big),
                    Random.Range(longest * 0.5f, longest), Random.Range(1.2f, 2.6f), Color.Lerp(color, Color.black, Random.Range(0f, 0.3f)));
            }
        }

        /// <summary>Paint bomb bursting at point, paint reaching radius metres: flung falling drops, a cloud, a ring over the ground.</summary>
        public static bool Paint(Vector3 point, float radius, Color color)
        {
            if (!Ready()) return false;
            color.a = 1f;
            float r = Mathf.Clamp(radius, 1f, 20f);
            for (int i = 0; i < Mathf.Clamp(Mathf.RoundToInt(r * 9f), 25, 110); i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 1.2f + 0.3f;
                float speed = Random.Range(0.35f, 1f) * Mathf.Sqrt(r) * 4.5f;
                var tint = Color.Lerp(color, Color.white, Random.Range(0f, 0.15f));
                Emit(blobs, point + Vector3.up * 0.4f, dir.normalized * speed, Random.Range(0.07f, 0.22f),
                    Random.Range(1f, 1.8f), tint, true);
            }
            var mist = Color.Lerp(color, Color.black, 0.12f);
            int clouds = Random.Range(5, 8);
            for (int i = 0; i < clouds; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.5f;
                mist.a = Random.Range(0.6f, 0.85f);
                Emit(smoke, point + dir * 0.5f + Vector3.up * 0.5f, dir * r * Random.Range(0.6f, 1f) + Vector3.up * 0.8f,
                    r * Random.Range(0.3f, 0.6f), Random.Range(0.7f, 1.2f), mist);
            }
            if (Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                int skirt = Mathf.Clamp(Mathf.RoundToInt(r * 3f), 8, 18);
                float offset = Random.value * Mathf.PI * 2f;
                for (int i = 0; i < skirt; i++)
                {
                    float a = offset + (i + Random.Range(-0.4f, 0.4f)) / skirt * Mathf.PI * 2f;
                    var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    mist.a = Random.Range(0.45f, 0.7f);
                    Emit(smoke, hit.point + outward * r * 0.25f + Vector3.up * 0.25f,
                        outward * r * Random.Range(1.2f, 2.2f) + Vector3.up * Random.Range(0.1f, 0.5f),
                        r * Random.Range(0.18f, 0.32f), Random.Range(0.6f, 1.1f), mist);
                }
            }
            return true;
        }

        /// <summary>Lightning bolt from the sky striking point: flickering bolt, flash, ring, cold sparks off the ground.</summary>
        public static bool Zap(Vector3 point, float size, Color color)
        {
            if (!Ready()) return false;
            var library = FxLibrary.Instance;
            var beam = library ? library.Get(FxKind.Beam) : null;
            if (beam) FxBolt.Strike(point, point + Vector3.up * 22f, Mathf.Clamp(size, 1f, 6f) * 0.4f, color, beam, 0.45f);
            // brief and white at the heart; colour is in the light it throws, no glow left hanging
            Emit(flash, point + Vector3.up * 0.4f, Vector3.zero, size * 1.6f, 0.14f, Color.Lerp(color, Color.white, 0.6f));
            lights.Flash(point + Vector3.up * 1.5f, color, 9f, size * 4f, 0.22f);
            int count = Random.Range(45, 65);
            for (int i = 0; i < count; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.8f + 0.2f;
                Emit(tintSparks, point + Vector3.up * 0.2f, dir * Random.Range(3f, 13f), Random.Range(0.04f, 0.1f),
                    Random.Range(0.2f, 0.7f), Color.Lerp(color, Color.white, Random.Range(0.4f, 0.9f)));
            }
            if (Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                Emit(scorch, hit.point + Vector3.up * 0.04f, Vector3.zero, size * Random.Range(0.6f, 0.8f), Random.Range(2.5f, 3.5f), ScorchNavy);
                var dust = Surfaces.DriveSurfaces.Of(hit).smokeColor;
                dust.a = 0.45f;
                for (int i = 0; i < 6; i++)
                {
                    var outward = Quaternion.Euler(0f, i * 60f + Random.Range(-20f, 20f), 0f) * Vector3.forward;
                    Emit(smoke, hit.point + outward * 0.3f + Vector3.up * 0.2f, outward * Random.Range(2f, 4f) + Vector3.up * Random.Range(0.3f, 1f),
                        size * Random.Range(0.25f, 0.4f), Random.Range(0.8f, 1.3f), dust);
                }
            }
            return true;
        }

        /// <summary>Burst of a power-up's light at point (size metres): flash, ring and sparks of its colour. No bang, callers add sound.</summary>
        public static bool Burst(Vector3 point, float size, Color color, int sparkCount = 30)
        {
            if (!Ready()) return false;
            color.a = 1f;
            Emit(flash, point, Vector3.zero, size * Random.Range(0.8f, 1f), 0.12f, Color.Lerp(color, Color.white, 0.55f));
            lights.Flash(point, color, 4f, size * 2.2f, 0.2f);
            float reach = Mathf.Sqrt(size * 0.5f);
            for (int i = 0; i < sparkCount; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.9f + 0.15f;
                bool big = Random.value < 0.2f;
                Emit(tintSparks, point, dir.normalized * Random.Range(2.5f, big ? 9f : 6f) * reach,
                    big ? Random.Range(0.08f, 0.12f) : Random.Range(0.03f, 0.07f),
                    big ? Random.Range(0.5f, 0.9f) : Random.Range(0.15f, 0.45f), Color.Lerp(color, new Color(1f, 0.96f, 0.88f), Random.Range(0.35f, 0.8f)));
            }
            return true;
        }

        /// <summary>Short plain pop of light (size metres): flash and optionally a ring (pinball bumper lamp, kicker). No sparks.</summary>
        public static bool Pop(Vector3 point, float size, Color color, bool withRing = true)
        {
            if (!Ready()) return false;
            color.a = 1f;
            Emit(flash, point, Vector3.zero, size * 1.2f, 0.16f, Color.Lerp(color, Color.white, 0.25f));
            if (withRing) Emit(ring, point, Vector3.zero, size * 1.7f, 0.3f, color * 0.8f);
            return true;
        }

        /// <summary>Something glancing off a hard bright face (mirror, shield): pin-sharp flash and a few hot sparks skittering off and falling. No ring, no colour.</summary>
        public static bool Glint(Vector3 point, float size)
        {
            if (!Ready()) return false;
            Emit(flash, point, Vector3.zero, size * Random.Range(0.55f, 0.7f), 0.07f, new Color(1f, 0.98f, 0.94f, 1f));
            int count = Random.Range(6, 11);
            for (int i = 0; i < count; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.6f + 0.25f;
                Emit(sparks, point, dir.normalized * Random.Range(3f, 8f), Random.Range(0.03f, 0.07f), Random.Range(0.15f, 0.4f),
                    new Color(1f, Random.Range(0.85f, 1f), Random.Range(0.6f, 0.85f), 1f));
            }
            lights.Flash(point, new Color(0.95f, 0.95f, 1f), 3f, size * 2f, 0.1f);
            return true;
        }

        /// <summary>Dud at point (a gadget that found nothing): weak flicker of color, a couple of dead sparks, little grey smoke.</summary>
        public static bool Fizzle(Vector3 point, Color color)
        {
            if (!Ready()) return false;
            color.a = 1f;
            var dim = Color.Lerp(color, Color.white, 0.3f) * 0.6f;
            dim.a = 1f;
            Emit(flash, point, Vector3.zero, Random.Range(0.5f, 0.7f), 0.08f, dim);
            int count = Random.Range(3, 6);
            for (int i = 0; i < count; i++)
                Emit(tintSparks, point, new Vector3(Random.Range(-1f, 1f), Random.Range(0.2f, 1.2f), Random.Range(-1f, 1f)) * Random.Range(1f, 2.5f),
                    Random.Range(0.03f, 0.05f), Random.Range(0.2f, 0.45f), Color.Lerp(color, Color.white, Random.Range(0.3f, 0.6f)));
            for (int i = 0; i < 2; i++)
                Emit(smoke, point + Random.insideUnitSphere * 0.1f, Vector3.up * Random.Range(0.4f, 0.9f) + Random.insideUnitSphere * 0.3f,
                    Random.Range(0.35f, 0.55f), Random.Range(0.8f, 1.2f), new Color(0.55f, 0.55f, 0.56f, 0.4f));
            return true;
        }

        /// <summary>Liquid gout (oil, water) landing at point, size metres: drops in color thrown low, falling back into the slick, faint spray.</summary>
        public static bool Splash(Vector3 point, float size, Color color)
        {
            if (!Ready()) return false;
            float s = Mathf.Clamp(size, 0.3f, 6f);
            var wet = color;
            wet.a = 1f;
            int drops = Mathf.Clamp(Mathf.RoundToInt(10f * s), 6, 40);
            for (int i = 0; i < drops; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.7f + 0.35f;
                Emit(blobs, point + Random.insideUnitSphere * 0.15f * s, dir.normalized * Random.Range(1.5f, 4.5f) * Mathf.Sqrt(s),
                    Random.Range(0.04f, 0.12f) * Mathf.Sqrt(s), Random.Range(0.5f, 0.9f), Color.Lerp(wet, Color.white, Random.Range(0f, 0.08f)), true);
            }
            var spray = color;
            spray.a = Mathf.Min(color.a, 0.35f);
            for (int i = 0; i < 2; i++)
                Emit(smoke, point + Random.insideUnitSphere * 0.2f * s, Random.insideUnitSphere * 0.8f + Vector3.up * 0.4f,
                    s * Random.Range(0.3f, 0.5f), Random.Range(0.5f, 0.8f), spray);
            return true;
        }

        /// <summary>Ground kicked up under something pushing off or slamming onto it (spring, air blast) out to radius: dust in the ground's colour rolling out and settling, bits thrown up. False with no ground under it.</summary>
        public static bool Kick(Vector3 point, float radius)
        {
            if (!Ready()) return false;
            if (!Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) return false;
            var ground = Surfaces.DriveSurfaces.Of(hit);
            var dust = ground ? ground.smokeColor : new Color(0.75f, 0.72f, 0.68f);
            float r = Mathf.Clamp(radius, 0.5f, 15f);
            int count = Mathf.Clamp(Mathf.RoundToInt(5f + r * 2.5f), 8, 30);
            float offset = Random.value * Mathf.PI * 2f;
            for (int i = 0; i < count; i++)
            {
                float a = offset + (i + Random.Range(-0.45f, 0.45f)) / count * Mathf.PI * 2f;
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                dust.a = Random.Range(0.35f, 0.55f);
                Emit(smoke, hit.point + outward * Random.Range(0.2f, 0.5f) + Vector3.up * Random.Range(0.1f, 0.3f),
                    outward * r * Random.Range(1.4f, 2.6f) + Vector3.up * Random.Range(0.2f, 0.8f),
                    Random.Range(0.6f, 1f) * Mathf.Lerp(0.8f, 1.8f, Mathf.InverseLerp(1f, 8f, r)), Random.Range(0.8f, 1.5f), dust);
            }
            if (ground) Clods(hit.point + Vector3.up * 0.1f, Vector3.up * 1.5f, Mathf.Clamp(Mathf.RoundToInt(r * 1.5f), 3, 10), ground);
            return true;
        }

        /// <summary>Something hitting water at point (size metres), going this way: a crown of water that tears open, strands and drops flung out of it, a little mist, rings running out. No flash.</summary>
        public static bool Water(Vector3 point, float size, Vector3 velocity = default)
        {
            if (!Ready()) return false;
            float s = Mathf.Clamp(size, 0.5f, 10f), root_ = Mathf.Sqrt(s);
            WaterCrown.Throw(point, s * 0.42f, 0.55f + s * 0.42f, velocity);
            var along = new Vector3(velocity.x, 0f, velocity.z) * 0.65f;
            int strands = Mathf.Clamp(Mathf.RoundToInt(9f * s), 10, 46);
            for (int i = 0; i < strands; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float steep = Random.Range(0.9f, 2.6f);
                Emit(strandSpray, point + way * Random.Range(0.15f, 0.42f) * s, (way + Vector3.up * steep).normalized * (Random.Range(3f, 6.2f) * root_) + along,
                    Random.Range(0.16f, 0.4f) * root_, Random.Range(0.55f, 1.05f), new Color(1f, 1f, 1f, Random.Range(0.7f, 0.95f)));
            }
            int puffs = Mathf.Clamp(Mathf.RoundToInt(1.6f * s), 2, 7);
            for (int i = 0; i < puffs; i++)
                Emit(smoke, point + Random.insideUnitSphere * 0.3f * s + Vector3.up * 0.2f * s, Random.insideUnitSphere + Vector3.up * Random.Range(0.8f, 1.8f) + along,
                    s * Random.Range(0.35f, 0.6f), Random.Range(0.7f, 1.2f), new Color(0.93f, 0.97f, 1f, 0.2f));
            Emit(ring, point + Vector3.up * 0.05f, Vector3.zero, s * 2.4f, 0.9f, new Color(0.55f, 0.62f, 0.66f, 0.45f));
            Vector3 surface = point + Vector3.up * 0.08f;
            Emit(heatRing, surface, Vector3.zero, s * 2.6f, 0.8f, Color.white);
            clock.After(0.22f, () => Emit(heatRing, surface, Vector3.zero, s * 2f, 0.7f, Color.white));
            return true;
        }

        /// <summary>Repair kit mend round a car about size metres long: small green crosses drifting up off the body, soft ring at the wheels. No sparks or flash.</summary>
        public static bool Repair(Vector3 point, float size)
        {
            if (!Ready()) return false;
            float s = Mathf.Clamp(size, 1f, 8f);
            var green = new Color(0.35f, 0.95f, 0.5f, 1f);
            int count = Mathf.Clamp(Mathf.RoundToInt(5f * s), 10, 26);
            for (int i = 0; i < count; i++)
            {
                var around = Random.insideUnitSphere;
                around.y *= 0.4f;
                float delay = Random.Range(0f, 0.5f);
                var at = point + around * s * 0.45f;
                var colour = Color.Lerp(green, Color.white, Random.Range(0f, 0.3f));
                float plusSize = Random.Range(0.28f, 0.5f);
                float life = Random.Range(0.9f, 1.4f);
                var rise = Vector3.up * Random.Range(1.2f, 2.2f) + new Vector3(around.x, 0f, around.z) * 0.3f;
                if (delay < 0.05f) Emit(pluses, at, rise, plusSize, life, colour);
                else clock.After(delay, () => Emit(pluses, at, rise, plusSize, life, colour));
            }
            if (Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out var hit, 4f + s, ~0, QueryTriggerInteraction.Ignore))
                Emit(ring, hit.point + Vector3.up * 0.06f, Vector3.zero, s * 1.6f, 0.7f, green * 0.55f);
            return true;
        }

        /// <summary>Teleport at point (size metres): motes of its light rushing in to the middle and collapsing into a short flash.</summary>
        public static bool Teleport(Vector3 point, float size, Color color)
        {
            if (!Ready()) return false;
            color.a = 1f;
            float s = Mathf.Clamp(size, 0.5f, 10f);
            const float Collapse = 0.32f;
            int count = Mathf.Clamp(Mathf.RoundToInt(9f * s), 12, 60);
            for (int i = 0; i < count; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y *= 0.6f;
                float r = s * Random.Range(0.5f, 0.75f);
                float life = Collapse * Random.Range(0.8f, 1f);
                Emit(motes, point + dir * r, -dir * (r / life), Random.Range(0.06f, 0.11f), life,
                    Color.Lerp(color, Color.white, Random.Range(0f, 0.5f)));
            }
            Emit(flash, point, Vector3.zero, s * 0.6f, Collapse, color * 0.35f);
            clock.After(Collapse, () =>
            {
                Emit(flash, point, Vector3.zero, s * 1.1f, 0.14f, Color.Lerp(color, Color.white, 0.5f));
                lights.Flash(point, color, 5f, s * 2.5f, 0.25f);
            });
            return true;
        }

        /// <summary>Electric jolt at point (size metres): a few short arcs to the air round it, cold flash, tiny quick sparks.</summary>
        public static bool Electric(Vector3 point, float size, Color color)
        {
            if (!Ready()) return false;
            color.a = 1f;
            float s = Mathf.Clamp(size, 0.5f, 8f);
            var library = FxLibrary.Instance;
            var beam = library ? library.Get(FxKind.Beam) : null;
            if (beam)
            {
                int arcs = Random.Range(3, 6);
                var c = Color.Lerp(color, Color.white, 0.3f);
                for (int i = 0; i < arcs; i++)
                {
                    var end = point + Vector3.Scale(Random.onUnitSphere, new Vector3(1f, 0.6f, 1f)) * s * Random.Range(0.4f, 0.8f);
                    float delay = i * Random.Range(0.03f, 0.07f);
                    float life = Random.Range(0.12f, 0.22f);
                    if (delay <= 0f) FxBolt.Strike(end, point, 0.12f * s, c, beam, life);
                    else clock.After(delay, () => FxBolt.Strike(end, point, 0.12f * s, c, beam, life));
                }
            }
            Emit(flash, point, Vector3.zero, s * 0.9f, 0.1f, Color.Lerp(color, Color.white, 0.5f));
            for (int i = 0; i < Mathf.Clamp(Mathf.RoundToInt(8f * s), 8, 30); i++)
                Emit(motes, point, Random.onUnitSphere * Random.Range(5f, 11f), Random.Range(0.03f, 0.06f), Random.Range(0.06f, 0.16f),
                    Color.Lerp(color, Color.white, Random.Range(0.2f, 0.8f)));
            lights.Flash(point, color, 4f, s * 2.2f, 0.15f);
            return true;
        }

        /// <summary>Gout of lava or volcanic vent at point (size metres): flame licking up, embers thrown out and falling, dark smoke after.</summary>
        public static bool Lava(Vector3 point, float size)
        {
            if (!Ready()) return false;
            float s = Mathf.Clamp(size, 0.5f, 10f);
            for (int i = 0; i < Mathf.Clamp(Mathf.RoundToInt(6f * s), 6, 24); i++)
            {
                var dir = new Vector3(Random.Range(-0.35f, 0.35f), 1f, Random.Range(-0.35f, 0.35f));
                Emit(fire, point + Random.insideUnitSphere * 0.3f * s, dir * Random.Range(2f, 5f) * Mathf.Sqrt(s),
                    s * Random.Range(0.35f, 0.6f), Random.Range(0.4f, 0.8f), new Color(1f, Random.Range(0.4f, 0.65f), 0.2f, 1f));
            }
            for (int i = 0; i < Mathf.Clamp(Mathf.RoundToInt(10f * s), 10, 50); i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.8f;
                Emit(sparks, point, dir.normalized * Random.Range(4f, 9f) * Mathf.Sqrt(s), Random.Range(0.08f, 0.16f),
                    Random.Range(0.7f, 1.4f), new Color(1f, Random.Range(0.35f, 0.6f), 0.12f, 1f));
            }
            for (int i = 0; i < Mathf.Clamp(Mathf.RoundToInt(4f * s), 4, 14); i++)
            {
                var dir = Random.insideUnitSphere;
                Emit(smoke, point + Vector3.up * (0.4f + Random.value) * s * 0.4f,
                    new Vector3(dir.x, 0f, dir.z) * 0.8f + Vector3.up * Random.Range(1.5f, 3f) * Mathf.Sqrt(s),
                    s * Random.Range(0.5f, 0.8f), Random.Range(2.2f, 3.4f), new Color(0.16f, 0.14f, 0.13f, 0.7f));
            }
            for (int i = 0; i < Mathf.Clamp(Mathf.RoundToInt(5f * s), 5, 22); i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.9f;
                Emit(lavaBlobs, point + Random.insideUnitSphere * 0.2f * s, dir.normalized * Random.Range(3f, 7.5f) * Mathf.Sqrt(s),
                    Random.Range(0.1f, 0.26f) * Mathf.Sqrt(s), Random.Range(1.3f, 2.3f), new Color(1f, Random.Range(0.4f, 0.6f), 0.1f, 1f), true);
            }
            lights.Flash(point, new Color(1f, 0.45f, 0.15f), 6f, s * 3f, 0.6f);
            return true;
        }

        /// <summary>Cannon firing from point along direction: short muzzle flash, cone of grey powder smoke ahead, a few hot sparks.</summary>
        public static bool Muzzle(Vector3 point, Vector3 direction, float size)
        {
            if (!Ready()) return false;
            float s = Mathf.Clamp(size, 0.5f, 8f);
            var dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.up;
            Emit(flash, point + dir * 0.3f * s, Vector3.zero, s * 1.1f, 0.1f, new Color(1f, 0.85f, 0.6f, 1f));
            for (int i = 0; i < 4; i++)
                Emit(fire, point + dir * 0.2f * s, (dir + Random.insideUnitSphere * 0.25f) * Random.Range(4f, 8f),
                    s * Random.Range(0.3f, 0.5f), Random.Range(0.12f, 0.2f), new Color(1f, 0.7f, 0.35f, 1f));
            for (int i = 0; i < 9; i++)
                Emit(smoke, point + dir * Random.Range(0.2f, 0.8f) * s,
                    (dir + Random.insideUnitSphere * 0.35f) * Random.Range(2f, 6f) + Vector3.up * 0.5f,
                    s * Random.Range(0.4f, 0.7f), Random.Range(1.4f, 2.2f), new Color(0.78f, 0.77f, 0.75f, 0.55f));
            for (int i = 0; i < 26; i++)
                Emit(crashSpray, point, (dir + Random.insideUnitSphere * 0.35f) * Random.Range(5f, 20f), Random.Range(0.035f, 0.07f),
                    Random.Range(0.2f, 0.6f), SparkOrange());
            lights.Flash(point, new Color(1f, 0.7f, 0.4f), 5f, s * 3f, 0.12f);
            return true;
        }

        /// <summary>A round from a gun: streak of light from `from` to `to`, muzzle flash and, if it strikes, sparks where it lands.</summary>
        public static bool Tracer(Vector3 from, Vector3 to, Color color, float speed, bool strikes)
        {
            if (!Ready()) return false;
            Vector3 path = to - from;
            float distance = path.magnitude;
            if (distance < 0.01f) return true;
            float life = Mathf.Max(0.04f, distance / speed);
            Emit(tracers, from, path / life, Random.Range(0.2f, 0.26f), life, Color.Lerp(color, Color.white, 0.5f));
            Emit(flash, from + path.normalized * 0.4f, Vector3.zero, Random.Range(0.9f, 1.3f), 0.06f, Color.Lerp(color, Color.white, 0.4f));
            for (int i = 0; i < 3; i++)
                Emit(tintSparks, from, (path.normalized + Random.insideUnitSphere * 0.4f) * Random.Range(6f, 12f), 0.05f, 0.12f, color);
            if (strikes)
                clock.After(life, () =>
                {
                    for (int i = 0; i < 14; i++)
                        Emit(crashSpray, to, (Random.onUnitSphere - path.normalized * 0.7f) * Random.Range(2f, 11f), Random.Range(0.03f, 0.055f),
                            Random.Range(0.2f, 0.5f), SparkOrange());
                    Emit(flash, to, Vector3.zero, 0.7f, 0.06f, new Color(1f, 0.85f, 0.6f, 1f));
                });
            return true;
        }

        /// <summary>Short lick of flame at point (size m): a wrecked engine burning.</summary>
        public static bool Flame(Vector3 point, float size)
        {
            if (!Ready()) return false;
            float s = Mathf.Clamp(size, 0.1f, 3f);
            for (int i = 0; i < 4; i++)
                Emit(fire, point + Random.insideUnitSphere * 0.15f * s, Vector3.up * Random.Range(1f, 2.5f) + Random.insideUnitSphere * 0.4f,
                    s * Random.Range(0.6f, 1f), Random.Range(0.25f, 0.45f), new Color(1f, Random.Range(0.55f, 0.75f), 0.3f, 1f));
            Emit(embers, point, Vector3.up * 1.5f + Random.insideUnitSphere, Random.Range(0.04f, 0.08f), Random.Range(0.6f, 1.2f),
                new Color(1f, 0.5f, 0.15f, 1f));
            return true;
        }

        /// <summary>Runs action seconds from now (false without a library).</summary>
        public static bool After(float seconds, System.Action action)
        {
            if (!Ready()) return false;
            clock.After(seconds, action);
            return true;
        }

        /// <summary>How long a firework shell climbs before it bursts.</summary>
        public const float FireworkClimb = 1.1f;

        /// <summary>Firework: a shell climbing from `from` that bursts at the top into a sphere of trailing sparks of color.</summary>
        public static bool Firework(Vector3 from, float height, Color color)
        {
            if (!Ready()) return false;
            const float climb = FireworkClimb;
            float speed = height / climb + 0.5f * 9.81f * 0.35f * climb;
            Emit(fireworks, from, Vector3.up * speed + Random.insideUnitSphere * 1.5f, 0.4f, climb, new Color(1f, 0.85f, 0.6f, 1f));
            Vector3 top = from + Vector3.up * height;
            clock.After(climb, () =>
            {
                Emit(flash, top, Vector3.zero, height * 0.6f, 0.35f, Color.Lerp(color, Color.white, 0.5f));
                for (int i = 0; i < 90; i++)
                    Emit(fireworks, top, Random.onUnitSphere * Random.Range(10f, 12.5f), Random.Range(0.26f, 0.4f), Random.Range(1.4f, 2.1f),
                        Color.Lerp(color, Color.white, Random.Range(0f, 0.25f)));
                // a paler heart inside the shell, then a glitter as it dies
                for (int i = 0; i < 28; i++)
                    Emit(fireworks, top, Random.onUnitSphere * Random.Range(3f, 6f), Random.Range(0.2f, 0.3f), Random.Range(0.8f, 1.3f),
                        Color.Lerp(color, new Color(1f, 0.93f, 0.75f), 0.75f));
                clock.After(1.1f, () =>
                {
                    for (int i = 0; i < 40; i++)
                        Emit(motes, top + Random.onUnitSphere * height * Random.Range(0.15f, 0.32f), Vector3.down * Random.Range(0.5f, 2f), Random.Range(0.12f, 0.24f),
                            Random.Range(0.15f, 0.7f), new Color(1f, 0.95f, 0.82f, 1f));
                });
            });
            return true;
        }

        /// <summary>A confetti scrap from point (give or take spread), tumbling and fluttering down.</summary>
        public static bool Confetti(Vector3 point, Vector3 velocity, float spread, Color color)
        {
            if (!Ready()) return false;
            Emit(confetti, point + Random.insideUnitSphere * spread, velocity + Random.insideUnitSphere * 2f, Random.Range(0.14f, 0.26f),
                Random.Range(4f, 6.5f), color, true);
            return true;
        }

        /// <summary>Bits a tyre throws off loose ground (stones, earth, grass, sand) in the ground's colours: count of them along velocity, falling.</summary>
        public static bool Clods(Vector3 point, Vector3 velocity, int count, Surfaces.DriveSurface ground)
        {
            if (!Ready() || !ground) return false;
            for (int i = 0; i < count; i++)
            {
                var shape = ground.PickDebris(out var color);
                Vector3 at = point + Random.insideUnitSphere * 0.15f;
                Vector3 fling = velocity + Random.insideUnitSphere * 2.5f + Vector3.up * Random.Range(1.5f, 4f);
                if (groundBits == null)
                {
                    Emit(blobs, at, fling, Random.Range(0.04f, 0.1f), Random.Range(0.6f, 1.1f), color, true);
                    continue;
                }
                var (minSize, maxSize, minLife, maxLife, lift) = BitLook(shape);
                int n = shape == Surfaces.DebrisShape.Grain && Random.value < 0.5f ? 2 : 1;
                for (int k = 0; k < n; k++)
                    Emit(groundBits[(int)shape], at, fling * lift + Random.insideUnitSphere * 0.6f, Random.Range(minSize, maxSize),
                        Random.Range(minLife, maxLife), color);
            }
            return true;
        }

        /// <summary>One bit into systems (from GroundBits), as a tyre throws it.</summary>
        public static void EmitGroundBit(ParticleSystem[] systems, Surfaces.DebrisShape shape, Vector3 point, Vector3 velocity, Color color)
        {
            var (minSize, maxSize, minLife, maxLife, lift) = BitLook(shape);
            Emit(systems[(int)shape], point, velocity * lift, Random.Range(minSize, maxSize), Random.Range(minLife, maxLife), color);
        }

        // per shape: size (m), life (s), throw distance (light blades lift off less, grains spray further)
        static (float minSize, float maxSize, float minLife, float maxLife, float lift) BitLook(Surfaces.DebrisShape shape) => shape switch
        {
            Surfaces.DebrisShape.Pebble => (0.15f, 0.28f, 0.9f, 1.5f, 1f),
            Surfaces.DebrisShape.Blade => (0.26f, 0.44f, 1.3f, 2.1f, 0.8f),
            Surfaces.DebrisShape.Clod => (0.14f, 0.26f, 0.8f, 1.3f, 0.9f),
            Surfaces.DebrisShape.Flake => (0.16f, 0.4f, 0.7f, 1.3f, 1.1f),
            Surfaces.DebrisShape.Splinter => (0.12f, 0.24f, 0.8f, 1.4f, 0.9f),
            Surfaces.DebrisShape.Shard => (0.1f, 0.22f, 0.8f, 1.4f, 1.1f),
            Surfaces.DebrisShape.Chip => (0.07f, 0.15f, 0.6f, 1f, 1f),
            _ => (0.18f, 0.3f, 0.6f, 1f, 1.15f),
        };

        /// <summary>Puff of dust where something lands (size metres across).</summary>
        public static bool Dust(Vector3 point, float size, Color color)
        {
            if (!Ready()) return false;
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                var dir = new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a));
                Emit(smoke, point + dir * size * 0.2f, dir * Random.Range(2f, 4f) * size * 0.4f,
                    size * Random.Range(0.35f, 0.55f), Random.Range(0.8f, 1.3f), color);
            }
            return true;
        }

        /// <summary>Ring of dust kicked flat along the ground all round something landing (a car's clean landing): starts radius metres out from point, rolls outward and settles.</summary>
        public static bool DustRing(Vector3 point, float radius, Color color)
        {
            if (!Ready()) return false;
            int count = Mathf.RoundToInt(Mathf.Lerp(16f, 28f, Mathf.InverseLerp(1.5f, 4f, radius)));
            float offset = Random.value * Mathf.PI * 2f;
            for (int i = 0; i < count; i++)
            {
                float a = offset + (i + Random.Range(-0.3f, 0.3f)) / count * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Emit(smoke, point + dir * radius * Random.Range(0.45f, 0.6f) + Vector3.up * Random.Range(0.1f, 0.3f),
                    dir * radius * Random.Range(2.2f, 3.2f) + Vector3.up * Random.Range(0.2f, 0.7f),
                    radius * Random.Range(0.45f, 0.65f), Random.Range(0.9f, 1.5f), color);
            }
            // low faint shock ring under the dust
            var flat = color;
            flat.a *= 0.5f;
            Emit(ring, point + Vector3.up * 0.08f, Vector3.zero, radius * 3.2f, 0.45f, flat);
            return true;
        }

        static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, float size, float life, Color color,
            bool tumble = false)
        {
            if (!system) return;
            var p = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startSize = size,
                startLifetime = life,
                startColor = color,
                rotation = Random.Range(0f, 360f),
            };
            if (tumble) p.rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
            system.Emit(p, 1);
        }

        static ParticleSystem Create(string name, FxKind kind, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            FxLibrary.Dress(system, kind);
            system.Play();
            return system;
        }

        static Gradient Fade(params (float t, float a)[] alpha)
        {
            var keys = new GradientAlphaKey[alpha.Length];
            for (int i = 0; i < alpha.Length; i++) keys[i] = new GradientAlphaKey(alpha[i].a, alpha[i].t);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, keys);
            return g;
        }

        static void SizeCurve(ParticleSystem system, params Keyframe[] keys)
        {
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(keys));
        }

        static void Drag(ParticleSystem system, float drag)
        {
            var limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 1000f;
            limit.drag = drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = true;
        }

        static void Collide(ParticleSystem system, float bounce, float dampen)
        {
            var collision = system.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            // low: answers from a coarse cache of the world, not new ray casts; sparks, drops and confetti bounce the same, only a thin rail or curb edge might be missed
            collision.quality = ParticleSystemCollisionQuality.Low;
            collision.bounce = bounce;
            collision.dampen = dampen;
            collision.lifetimeLoss = 0.15f;
            collision.radiusScale = 0.5f;
            collision.enableDynamicColliders = false;
            collision.collidesWith = Physics.DefaultRaycastLayers;
        }

        static ParticleSystem Flash()
        {
            var system = Create("Flash", FxKind.Flare, 64);
            SizeCurve(system, new Keyframe(0f, 0.5f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.8f));
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            colour.color = Fade((0f, 1f), (0.3f, 0.8f), (1f, 0f));
            return system;
        }

        static ParticleSystem Fireball()
        {
            var system = Create("Fireball", FxKind.Explosion, 160);
            var main = system.main;
            main.gravityModifier = -0.06f;
            SizeCurve(system, new Keyframe(0f, 0.55f, 0f, 3f), new Keyframe(0.35f, 1f), new Keyframe(1f, 1.25f));
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            Drag(system, 2.2f);
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            colour.color = Fade((0f, 1f), (0.45f, 0.8f), (1f, 0f));
            return system;
        }

        static ParticleSystem Fire()
        {
            var system = Create("Fire", FxKind.Fire, 120);
            var main = system.main;
            main.gravityModifier = -0.15f;
            SizeCurve(system, new Keyframe(0f, 0.5f, 0f, 3f), new Keyframe(0.4f, 1f), new Keyframe(1f, 1.1f));
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-1f, 1f);
            Drag(system, 3f);
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.12f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            return system;
        }

        static ParticleSystem Smoke()
        {
            var system = Create("Smoke", FxKind.Smoke, 300);
            var main = system.main;
            main.gravityModifier = -0.03f;
            SizeCurve(system, new Keyframe(0f, 0.5f, 0f, 2f), new Keyframe(1f, 1.6f));
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            Drag(system, 1.4f);
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.2f;
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            colour.color = Fade((0f, 0f), (0.08f, 1f), (0.6f, 0.75f), (1f, 0f));
            return system;
        }

        static ParticleSystem Sparks()
        {
            var system = Create("Sparks", FxKind.Spark, 800);
            var main = system.main;
            main.gravityModifier = 1.4f;
            Drag(system, 0.6f);
            Collide(system, 0.35f, 0.3f);
            SizeCurve(system, new Keyframe(0f, 1f), new Keyframe(1f, 0.2f));
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.6f, 0.25f), 0.45f),
                    new GradientColorKey(new Color(0.9f, 0.18f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            SplitOnBounce(system);
            return system;
        }

        // a hot spark hitting the ground breaks: some burst into two or three tiny ones that skitter on and die fast
        static void SplitOnBounce(ParticleSystem system)
        {
            var child = Create(system.name + "Splits", FxKind.Spark, 400);
            child.transform.SetParent(system.transform, false);
            var main = child.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.1f, 0.28f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f);
            main.gravityModifier = 1.6f;
            var emission = child.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 2, 3) });
            var shape = child.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.01f;
            SizeCurve(child, new Keyframe(0f, 1f), new Keyframe(1f, 0.1f));
            var colour = child.colorOverLifetime;
            colour.enabled = true;
            colour.color = Fade((0f, 1f), (0.5f, 0.9f), (1f, 0f));
            var subs = system.subEmitters;
            subs.enabled = true;
            subs.AddSubEmitter(child, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritColor, 0.4f);
        }

        static ParticleSystem Embers()
        {
            var system = Create("Embers", FxKind.Spark, 300);
            var main = system.main;
            main.gravityModifier = -0.08f;
            Drag(system, 1.2f);
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 1.5f;
            noise.frequency = 0.6f;
            noise.scrollSpeed = 0.5f;
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.8f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.08f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            return system;
        }

        // Gece Laciverti #161E2E, never black
        static readonly Color ScorchNavy = new(0.086f, 0.118f, 0.18f, 0.75f);

        static ParticleSystem Scorch()
        {
            var system = Create("Scorch", FxKind.Smoke, 24);
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.sortingFudge = 50f;
            var burn = Shader.Find("CarParty/Fx Scorch");
            Material material;
            if (burn && burn.isSupported) material = new Material(burn) { name = "Scorch" };
            else
            {
                material = CarParty.Modes.ArenaKit.Fade(Color.white);
                material.name = "Scorch";
                material.SetTexture("_BaseMap", ScorchTexture());
            }
            renderer.sharedMaterial = material;
            var sheet = system.textureSheetAnimation;
            sheet.enabled = false;
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            colour.color = Fade((0f, 0f), (0.02f, 1f), (0.6f, 0.85f), (1f, 0f));
            return system;
        }

        static Texture2D ScorchTexture()
        {
            const int Side = 64;
            var texture = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { name = "Scorch", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Side * Side];
            for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                float u = (x + 0.5f) / Side * 2f - 1f, v = (y + 0.5f) / Side * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float angle = Mathf.Atan2(v, u);
                float rim = 0.78f + 0.12f * Mathf.PerlinNoise(Mathf.Cos(angle) * 2f + 5f, Mathf.Sin(angle) * 2f + 5f)
                            + 0.06f * Mathf.PerlinNoise(Mathf.Cos(angle) * 6f + 9f, Mathf.Sin(angle) * 6f + 9f);
                float alpha = Mathf.Clamp01((rim - r) / 0.35f);
                pixels[y * Side + x] = new Color32(255, 255, 255, (byte)(alpha * alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        static ParticleSystem Ring()
        {
            var system = Create("Shockwave", FxKind.Ring, 16);
            SizeCurve(system, new Keyframe(0f, 0.1f, 0f, 4f), new Keyframe(1f, 1f));
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            colour.color = Fade((0f, 1f), (0.4f, 0.7f), (1f, 0f));
            return system;
        }

        static ParticleSystem HeatRing()
        {
            var system = Create("HeatRing", FxKind.Ring, 12);
            FxHeat.Dress(system, flatRing: true);
            SizeCurve(system, new Keyframe(0f, 0.12f, 0f, 3.5f), new Keyframe(1f, 1f));
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            colour.color = Fade((0f, 1f), (0.5f, 0.6f), (1f, 0f));
            return system;
        }

        static ParticleSystem HeatHaze()
        {
            var system = Create("HeatHaze", FxKind.Ring, 24);
            FxHeat.Dress(system, flatRing: false);
            SizeCurve(system, new Keyframe(0f, 0.6f), new Keyframe(1f, 1.3f));
            Drag(system, 1.2f);
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            colour.color = Fade((0f, 0f), (0.15f, 1f), (0.6f, 0.7f), (1f, 0f));
            return system;
        }

        static ParticleSystem Blobs()
        {
            var system = Create("PaintDrops", FxKind.Blob, 400);
            var main = system.main;
            main.gravityModifier = 2.2f;
            main.startRotation3D = true;
            Collide(system, 0.05f, 0.85f);
            var collision = system.collision;
            collision.lifetimeLoss = 0.6f;
            SizeCurve(system, new Keyframe(0f, 0.6f), new Keyframe(0.1f, 1f), new Keyframe(0.75f, 0.9f), new Keyframe(1f, 0f));
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return system;
        }

        // water in the air: the same strands the wheels throw
        static ParticleSystem StrandSpray()
        {
            var system = Create("WaterStrands", FxKind.Smoke, 320);
            var main = system.main;
            main.gravityModifier = 1.25f;
            CarFx.WearWater(system);
            return system;
        }

        // molten drops: the blobs' fall, but giving their own light and crusting over (CarParty/Fx Drop's _Emission, _Crust)
        static ParticleSystem LavaBlobs()
        {
            var system = Create("LavaBlobs", FxKind.Blob, 200);
            var main = system.main;
            main.gravityModifier = 1.7f;
            main.startRotation3D = true;
            Collide(system, 0.05f, 0.85f);
            var collision = system.collision;
            collision.lifetimeLoss = 0.3f;
            SizeCurve(system, new Keyframe(0f, 0.6f), new Keyframe(0.1f, 1f), new Keyframe(0.8f, 0.9f), new Keyframe(1f, 0f));
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (renderer.sharedMaterial && renderer.sharedMaterial.HasProperty("_Crust"))
            {
                var material = new Material(renderer.sharedMaterial) { name = "FxLava" };
                material.SetFloat("_Emission", 4.5f);
                material.SetFloat("_Crust", 1f);
                material.SetFloat("_Gloss", 0.5f);
                material.SetFloat("_Reflect", 0.15f);
                renderer.sharedMaterial = material;
            }
            // the glow goes out of it as it cools
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.45f, 0.3f), 0.5f),
                    new GradientColorKey(new Color(0.3f, 0.14f, 0.1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            colour.color = g;
            return system;
        }

        static ParticleSystem TintSparks()
        {
            var system = Create("TintSparks", FxKind.Spark, 600);
            var main = system.main;
            main.gravityModifier = 1.2f;
            Drag(system, 0.8f);
            Collide(system, 0.4f, 0.3f);
            SizeCurve(system, new Keyframe(0f, 1f), new Keyframe(1f, 0.2f));
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.8f, 0.8f, 0.8f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            return system;
        }

        static ParticleSystem Tracers()
        {
            var system = Create("Tracers", FxKind.Spark, 300);
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.velocityScale = 0.014f;
            renderer.lengthScale = 1f;
            return system;
        }

        static ParticleSystem Fireworks()
        {
            var system = Create("Fireworks", FxKind.Spark, 2000);
            var main = system.main;
            main.gravityModifier = 0.35f;
            Drag(system, 1.3f);
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.velocityScale = 0.02f;
            var trails = system.trails;
            trails.enabled = true;
            trails.ratio = 1f;
            trails.lifetime = 0.22f;
            trails.minVertexDistance = 0.3f;
            trails.dieWithParticles = false;
            trails.inheritParticleColor = true;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            renderer.trailMaterial = renderer.sharedMaterial;
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            colour.color = Fade((0f, 1f), (0.7f, 0.9f), (1f, 0f));
            SizeCurve(system, new Keyframe(0f, 1f), new Keyframe(0.7f, 0.8f), new Keyframe(0.85f, 1.3f), new Keyframe(1f, 0f));
            return system;
        }

        static ParticleSystem Confetti()
        {
            var system = Create("Confetti", FxKind.Blob, 2000);
            var library = FxLibrary.Instance;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            if (library && library.ConfettiMesh) renderer.mesh = library.ConfettiMesh;
            var main = system.main;
            main.gravityModifier = 0.09f;
            main.startRotation3D = true;
            Drag(system, 2.2f);
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-7f, 7f);
            spin.y = new ParticleSystem.MinMaxCurve(-4f, 4f);
            spin.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 1.2f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.3f;
            noise.quality = ParticleSystemNoiseQuality.Medium; // up to 2000 pieces: 2D noise flutters them as well
            SizeCurve(system, new Keyframe(0f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f));
            Collide(system, 0f, 0.95f);
            var collision = system.collision;
            collision.lifetimeLoss = 0f;
            return system;
        }

        static ParticleSystem Motes()
        {
            var system = Create("Motes", FxKind.Spark, 400);
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.velocityScale = 0.02f;
            renderer.lengthScale = 1.2f;
            SizeCurve(system, new Keyframe(0f, 0.6f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0.3f));
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            colour.color = Fade((0f, 0.3f), (0.3f, 1f), (1f, 0.9f));
            return system;
        }

        static ParticleSystem Pluses()
        {
            var system = Create("Pluses", FxKind.Flare, 80);
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            if (renderer.sharedMaterial)
            {
                var material = new Material(renderer.sharedMaterial) { name = "FxPlus" };
                if (material.HasProperty("_Plus"))
                {
                    material.SetFloat("_Plus", 1f);
                    material.SetFloat("_SoftDistance", 0f);
                }
                else material.SetTexture("_BaseMap", PlusTexture());
                material.SetColor("_BaseColor", new Color(1.5f, 1.5f, 1.5f, 1f));
                renderer.sharedMaterial = material;
            }
            Drag(system, 1.5f);
            SizeCurve(system, new Keyframe(0f, 0.3f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.85f));
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            colour.color = Fade((0f, 0f), (0.12f, 1f), (0.6f, 0.8f), (1f, 0f));
            return system;
        }

        static Texture2D PlusTexture()
        {
            const int Side = 64;
            var texture = new Texture2D(Side, Side, TextureFormat.RGBA32, true) { name = "Plus", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Side * Side];
            for (int y = 0; y < Side; y++)
            for (int x = 0; x < Side; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / Side * 2f - 1f), v = Mathf.Abs((y + 0.5f) / Side * 2f - 1f);
                float d = Mathf.Min(Mathf.Max(u - 0.8f, v - 0.24f), Mathf.Max(u - 0.24f, v - 0.8f));
                float a = d <= 0f ? 1f : Mathf.Clamp01(1f - d / 0.12f) * 0.5f;
                byte b = (byte)(a * 255f);
                pixels[y * Side + x] = new Color32(b, b, b, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>Resources/DriveSurfaces/M_GroundBits: debris atlas (4x4, a row a shape) on a lit cutout particle material.</summary>
        public const string GroundBitsMaterial = "DriveSurfaces/M_GroundBits";

        // one system per shape with its own fall: stones heavy and bouncing, blades fluttering down, clods landing dead, grains a quick spray
        /// <summary>The four systems (one per shape, Surfaces.DebrisShape order) under parent; null without the material. Public for the editor preview.</summary>
        public static ParticleSystem[] GroundBits(Transform parent, Material material)
        {
            if (!material) return null;
            const int Rows = 8;
            var systems = new ParticleSystem[Rows];
            for (int row = 0; row < Rows; row++)
            {
                var shape = (Surfaces.DebrisShape)row;
                var go = new GameObject("GroundBits_" + shape);
                go.transform.SetParent(parent, false);
                var system = go.AddComponent<ParticleSystem>();
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = system.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.playOnAwake = false;
                main.maxParticles = 700;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                var emission = system.emission;
                emission.enabled = false;
                var emitShape = system.shape;
                emitShape.enabled = false;

                var sheet = system.textureSheetAnimation;
                sheet.enabled = true;
                sheet.mode = ParticleSystemAnimationMode.Grid;
                sheet.numTilesX = 4;
                sheet.numTilesY = Rows;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(row / (float)Rows, (row + 0.9975f) / Rows);
                sheet.cycleCount = 1;

                var renderer = system.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                renderer.minParticleSize = 0f;
                renderer.maxParticleSize = 1f;

                var spin = system.rotationOverLifetime;
                spin.enabled = true;
                switch (shape)
                {
                    case Surfaces.DebrisShape.Pebble:
                        main.gravityModifier = 2f;
                        spin.z = new ParticleSystem.MinMaxCurve(-11f, 11f);
                        Collide(system, 0.35f, 0.4f);
                        { var landed = system.collision; landed.lifetimeLoss = 0.25f; }
                        break;
                    case Surfaces.DebrisShape.Blade:
                        main.gravityModifier = 0.45f;
                        spin.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
                        Drag(system, 0.6f);
                        var flutter = system.noise;
                        flutter.enabled = true;
                        flutter.strength = 1.4f;
                        flutter.frequency = 1.6f;
                        flutter.scrollSpeed = 0.8f;
                        flutter.quality = ParticleSystemNoiseQuality.Low;
                        Collide(system, 0.05f, 0.9f);
                        { var landed = system.collision; landed.lifetimeLoss = 0.2f; }
                        break;
                    case Surfaces.DebrisShape.Clod:
                        main.gravityModifier = 2.2f;
                        spin.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
                        Collide(system, 0.08f, 0.85f);
                        { var landed = system.collision; landed.lifetimeLoss = 0.5f; }
                        break;
                    case Surfaces.DebrisShape.Flake:
                        main.gravityModifier = 0.75f;
                        spin.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
                        Drag(system, 1.3f);
                        Collide(system, 0.02f, 0.95f);
                        { var landed = system.collision; landed.lifetimeLoss = 0.7f; }
                        break;
                    case Surfaces.DebrisShape.Splinter:
                        main.gravityModifier = 1.5f;
                        spin.z = new ParticleSystem.MinMaxCurve(-14f, 14f);
                        Collide(system, 0.3f, 0.5f);
                        { var landed = system.collision; landed.lifetimeLoss = 0.3f; }
                        break;
                    case Surfaces.DebrisShape.Shard:
                        main.gravityModifier = 1.7f;
                        spin.z = new ParticleSystem.MinMaxCurve(-12f, 12f);
                        Collide(system, 0.45f, 0.15f);
                        { var landed = system.collision; landed.lifetimeLoss = 0.2f; }
                        break;
                    case Surfaces.DebrisShape.Chip:
                        main.gravityModifier = 2.2f;
                        spin.z = new ParticleSystem.MinMaxCurve(-16f, 16f);
                        Collide(system, 0.4f, 0.35f);
                        { var landed = system.collision; landed.lifetimeLoss = 0.35f; }
                        break;
                    default:
                        main.gravityModifier = 1.8f;
                        spin.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
                        Drag(system, 0.6f);
                        Collide(system, 0.2f, 0.6f);
                        { var landed = system.collision; landed.lifetimeLoss = 0.6f; }
                        break;
                }
                SizeCurve(system, new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f));
                system.Play();
                systems[row] = system;
            }
            return systems;
        }

        static ParticleSystem Debris()
        {
            var system = Create("Debris", FxKind.Debris, 320);
            var main = system.main;
            main.gravityModifier = 2f;
            main.startRotation3D = true;
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-8f, 8f);
            spin.y = new ParticleSystem.MinMaxCurve(-8f, 8f);
            spin.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
            Collide(system, 0.3f, 0.45f);
            SizeCurve(system, new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f));
            return system;
        }
    }
    /// <summary>Bursts' moment of light (hard hit, explosion): a few shadowless point lights reused round the pool, each fading in a fraction of a second.</summary>
    public sealed class FxFlashLights : MonoBehaviour
    {
        const int Count = 4;
        readonly Light[] pool = new Light[Count];
        readonly float[] born = new float[Count], life = new float[Count], peak = new float[Count];
        int next;

        void Awake()
        {
            for (int i = 0; i < Count; i++)
            {
                var go = new GameObject("FlashLight");
                go.transform.SetParent(transform, false);
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.enabled = false;
                pool[i] = light;
            }
        }

        public void Flash(Vector3 at, Color color, float intensity, float range, float seconds)
        {
            var light = pool[next];
            light.transform.position = at;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.enabled = true;
            born[next] = Time.time;
            life[next] = Mathf.Max(0.05f, seconds);
            peak[next] = intensity;
            next = (next + 1) % Count;
        }

        void Update()
        {
            for (int i = 0; i < Count; i++)
            {
                if (!pool[i].enabled) continue;
                float k = (Time.time - born[i]) / life[i];
                if (k >= 1f) pool[i].enabled = false;
                else pool[i].intensity = peak[i] * (1f - k) * (1f - k);
            }
        }
    }
}

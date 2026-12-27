using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Fx
{
    /// <summary>
    /// Water drops and mud on the camera's glass, each on its own: it lands on the rim of the picture, sticks, then runs down
    /// (outward with the car's speed), big drops taking the small ones in their way and leaving beads behind. Drawn by the
    /// Lens Splash shader at the end of <see cref="ScreenFeel"/>'s pass.
    /// </summary>
    public static class LensSplash
    {
        const int Most = 96;
        // seconds a drop stays
        const float WaterLife = 2.1f, MudLife = 2.4f;
        // drops of a full splash; screen heights: their radii. Mostly small ones
        const int Waters = 46, Muds = 13;
        const float WaterSmall = 0.004f, WaterBig = 0.034f, MudSmall = 0.007f, MudBig = 0.06f;
        // under this radius water does not run, it only dries
        const float Runs = 0.008f;

        struct Drop
        {
            public Vector2 at, speed;
            public float radius, seed, age, life, sinceBead;
            public bool mud;
        }

        static readonly Drop[] drops = new Drop[Most];
        static readonly Vector4[] a = new Vector4[Most], b = new Vector4[Most];
        static readonly int AId = Shader.PropertyToID("_DropA"), BId = Shader.PropertyToID("_DropB"), GlassId = Shader.PropertyToID("_Glass"),
            MudId = Shader.PropertyToID("_MudColor");
        static int count;
        static Color mudColor = new(0.36f, 0.27f, 0.18f);
        static Material material;

        public static bool Any => count > 0;
        public static int Count => count;

        public static void Clear() => count = 0;

        /// <summary>Throws water, or mud of this colour, on the glass: strength 0..1, aspect of the picture.</summary>
        public static void Throw(float strength, bool mud, Color color, float aspect)
        {
            if (strength <= 0.05f) return;
            if (mud) mudColor = color;
            int wanted = Mathf.CeilToInt((mud ? Muds : Waters) * Mathf.Clamp01(strength));
            for (int i = 0; i < wanted && count < Most; i++)
            {
                if (!Landing(aspect, out var at)) continue;
                float k = Random.value;
                k *= mud ? k * k : k;
                float life = (mud ? MudLife : WaterLife) * Random.Range(0.6f, 1f);
                drops[count++] = new Drop
                {
                    at = at, mud = mud, life = life,
                    radius = (mud ? Mathf.Lerp(MudSmall, MudBig, k) : Mathf.Lerp(WaterSmall, WaterBig, k)) * Mathf.Lerp(0.75f, 1f, strength),
                    seed = Random.Range(0f, 90f),
                    // they do not all hit in the same frame
                    age = -Random.Range(0f, 0.16f),
                };
            }
        }

        // toward the rim, more of it low, where the wheels throw it; the middle, where one looks, stays clean
        static bool Landing(float aspect, out Vector2 at)
        {
            at = default;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                at = new Vector2(Random.Range(-0.5f, 0.5f) * aspect, Random.Range(-0.5f, 0.5f));
                float rim = new Vector2(at.x * 2f / aspect * 0.95f, at.y * 2f * 0.8f).magnitude;
                float chance = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, rim)) * (at.y < 0f ? 1f : 0.6f);
                if (Random.value < chance) return true;
            }
            return false;
        }

        /// <summary>Moves them on by dt; speed 0..1: how hard the air pushes them outward.</summary>
        public static void Step(float dt, float speed)
        {
            if (dt <= 0f) return;
            for (int i = 0; i < count; i++)
            {
                ref var d = ref drops[i];
                d.age += dt;
                if (d.age < 0f) continue;
                float k = d.age / d.life;
                Vector2 pull;
                if (d.mud)
                {
                    // clings, then slowly gives way, the heavy ones first
                    float gives = Mathf.InverseLerp(0.15f, 0.7f, k) * Mathf.InverseLerp(MudSmall * 2f, MudBig, d.radius);
                    pull = new Vector2(0f, -0.075f) * gives + d.at * (0.03f * speed * gives);
                }
                else
                {
                    float weight = Mathf.InverseLerp(Runs, WaterBig, d.radius);
                    // stick and slip: it halts and runs on
                    float slip = Mathf.SmoothStep(0.1f, 1f, Mathf.PerlinNoise(d.seed, d.age * 4f) * 1.3f);
                    float held = Mathf.InverseLerp(0.08f, 0.3f, d.age);
                    pull = (new Vector2(Mathf.PerlinNoise(d.seed + 40f, d.age * 3f) - 0.47f, 0f) * 0.12f + Vector2.down * 0.5f
                            + d.at * (0.9f * speed)) * (weight * slip * held);
                }
                d.speed = Vector2.Lerp(d.speed, pull, 1f - Mathf.Exp(-dt * 9f));
                var step = d.speed * dt;
                d.at += step;
                if (d.mud) continue;
                Swallow(i);
                d.sinceBead += step.magnitude;
                if (d.sinceBead > d.radius * 1.9f && d.radius > Runs * 1.1f)
                {
                    d.sinceBead = 0f;
                    Bead(ref d);
                }
            }
            for (int i = count - 1; i >= 0; i--)
                if (drops[i].age >= drops[i].life || drops[i].radius <= 0f) drops[i] = drops[--count];
        }

        // left behind on its track; the drop is that much smaller
        static void Bead(ref Drop from)
        {
            if (count >= Most) return;
            float r = from.radius * Random.Range(0.16f, 0.32f);
            from.radius *= 0.985f;
            drops[count++] = new Drop
            {
                at = from.at - from.speed.normalized * (from.radius * 1.5f) + Random.insideUnitCircle * (from.radius * 0.2f),
                radius = r, seed = Random.Range(0f, 90f), life = Random.Range(0.35f, 0.7f),
            };
        }

        static void Swallow(int big)
        {
            ref var d = ref drops[big];
            if (d.speed.sqrMagnitude < 0.0004f) return;
            for (int j = 0; j < count; j++)
            {
                if (j == big) continue;
                ref var other = ref drops[j];
                if (other.mud || other.age < 0.12f || other.radius <= 0f || other.radius >= d.radius) continue;
                float reach = d.radius + other.radius * 0.4f;
                if ((other.at - d.at).sqrMagnitude > reach * reach) continue;
                d.radius = Mathf.Min(WaterBig * 1.3f, Mathf.Pow(d.radius * d.radius * d.radius + other.radius * other.radius * other.radius, 1f / 3f));
                other.radius = 0f;
            }
        }

        /// <summary>The material set up for this frame, and how many quads to draw with it; null when there is nothing to draw.</summary>
        public static Material Ready(float aspect, out int quads)
        {
            quads = 0;
            if (count == 0) return null;
            if (!material)
            {
                var shader = Shader.Find("Hidden/CarParty/Lens Splash");
                if (!shader || !shader.isSupported) return null;
                material = new Material(shader) { name = "LensSplash", hideFlags = HideFlags.HideAndDontSave };
            }
            // mud first: water runs over it
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < count; i++)
                {
                    ref var d = ref drops[i];
                    if (d.mud != (pass == 0) || d.age < 0f || d.radius <= 0f) continue;
                    float left = 1f - d.age / d.life;
                    // flattens out as it hits, then draws together; water dries smaller
                    float hit = Mathf.Clamp01(d.age / 0.09f);
                    float size = d.radius * Mathf.Lerp(0.5f, 1f, hit) * (1f + 0.22f * Mathf.Sin(hit * Mathf.PI)) * (d.mud ? 1f : Mathf.Lerp(0.55f, 1f, Mathf.Sqrt(left)));
                    float pace = d.speed.magnitude;
                    float tail = 1f + Mathf.Min(d.mud ? pace * 16f : pace * 2.8f, 1.2f);
                    // a lump of mud must not turn round as it starts to slide
                    Vector2 back = !d.mud && pace > 0.004f ? -d.speed / pace : Vector2.up;
                    a[quads] = new Vector4(d.at.x, d.at.y, size, d.seed);
                    b[quads] = new Vector4(back.x * tail, back.y * tail, d.mud ? 1f : 0f, left);
                    quads++;
                }
            if (quads == 0) return null;
            material.SetVectorArray(AId, a);
            material.SetVectorArray(BId, b);
            material.SetVector(GlassId, new Vector4(aspect, 0f, 0f, 0f));
            material.SetColor(MudId, mudColor);
            return material;
        }

        public static void Draw(IRasterCommandBuffer cmd, Material with, int quads) =>
            cmd.DrawProcedural(Matrix4x4.identity, with, 0, MeshTopology.Triangles, 6, quads);
    }
}

using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// The ice fjord's life (Map_Football_Fjord), looks only and nothing networked (timed on the server clock, so every
    /// machine sees much the same): snow falling over the rink, the icebreaker's funnel smoking and its searchlight
    /// sweeping to and fro across the ice, its radar turning, smoke from the village's chimneys, penguins waddling in
    /// a file round the outside of the boards, and the aurora's curtains slowly brightening and fading.
    /// </summary>
    public class FootballIceAmbience : MonoBehaviour
    {
        [Header("Ship")]
        [SerializeField] Transform searchlight;
        [Tooltip("Degrees the searchlight swings each way from where it was built aiming.")]
        [SerializeField] float sweepDegrees = 42f;
        [SerializeField] float sweepSeconds = 16f;
        [SerializeField] Transform radar;
        [SerializeField] Transform funnelSmoke;
        [SerializeField] Transform[] chimneys = System.Array.Empty<Transform>();

        [Header("Penguins")]
        [SerializeField] Transform[] penguins = System.Array.Empty<Transform>();
        [Tooltip("The path round the boards in this object's space: half length (X), half width (Z), corner radius, height.")]
        [SerializeField] Vector4 path = new(61.05f, 36.05f, 19.05f, -0.61f);
        [SerializeField] float waddleSpeed = 0.55f;

        [Header("Sky")]
        [SerializeField] Renderer[] aurora = System.Array.Empty<Renderer>();
        [SerializeField] Vector3 snowCentre = new(0f, 26f, 0f);
        [SerializeField] Vector3 snowSize = new(150f, 1f, 100f);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        Quaternion searchlightBase, radarBase;
        float[] penguinAt;
        MaterialPropertyBlock block;

        public void Configure(Transform searchlight, Transform radar, Transform funnelSmoke, Transform[] chimneys, Transform[] penguins,
            Vector4 path, Renderer[] aurora)
        {
            this.searchlight = searchlight;
            this.radar = radar;
            this.funnelSmoke = funnelSmoke;
            this.chimneys = chimneys;
            this.penguins = penguins;
            this.path = path;
            this.aurora = aurora;
        }

        void Awake()
        {
            if (searchlight) searchlightBase = searchlight.rotation;
            if (radar) radarBase = radar.rotation;
            // Two files of penguins on opposite sides of the rink, a body and a half apart.
            penguinAt = new float[penguins.Length];
            float perimeter = Perimeter;
            for (int i = 0; i < penguins.Length; i++)
                penguinAt[i] = (i < penguins.Length / 2 ? 0f : perimeter * 0.5f) + (i % Mathf.Max(1, penguins.Length / 2)) * -1.4f;
        }

        void Start()
        {
            ArenaWeather.Wind(ArenaWeather.Snow(transform, transform.TransformPoint(snowCentre), snowSize, 210f), new Vector3(1.8f, 0f, 0.7f));
            if (funnelSmoke) Smoke(funnelSmoke, 1f, new Color(0.22f, 0.22f, 0.24f, 0.65f), new Color(0.42f, 0.42f, 0.45f, 0.5f), 7f);
            foreach (var chimney in chimneys)
                if (chimney) Smoke(chimney, 0.32f, new Color(0.75f, 0.77f, 0.82f, 0.45f), new Color(0.9f, 0.9f, 0.95f, 0.35f), 2.5f);
        }

        void Update()
        {
            float t = PortClock.Now;
            if (searchlight)
                searchlight.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 2f * Mathf.PI / sweepSeconds) * sweepDegrees, Vector3.up) * searchlightBase;
            if (radar) radar.rotation = Quaternion.AngleAxis(t * 48f % 360f, Vector3.up) * radarBase;
            Penguins(t);
            Aurora(t);
        }

        // ================= Penguins =================

        float Perimeter
        {
            get
            {
                float a = Mathf.Max(0f, path.x - path.z), b = Mathf.Max(0f, path.y - path.z);
                return 4f * a + 4f * b + 2f * Mathf.PI * path.z;
            }
        }

        // A point on the rounded rectangle (this object's space, XZ) at arc length s, and the way along it there.
        (Vector3 point, Vector3 along) PathAt(float s)
        {
            float a = Mathf.Max(0f, path.x - path.z), b = Mathf.Max(0f, path.y - path.z), r = path.z;
            float quarter = Mathf.PI * 0.5f * r;
            float p = Perimeter;
            s = ((s % p) + p) % p;
            // Runs counter-clockwise from the middle of the +X end: up the end, a corner, along the side, a corner...
            float[] runs = { b, quarter, 2f * a, quarter, 2f * b, quarter, 2f * a, quarter, b };
            Vector2[] starts =
            {
                new(path.x, 0f), new(a, b), new(a, path.y), new(-a, b), new(-path.x, b), new(-a, -b), new(-a, -path.y), new(a, -b),
                new(path.x, -b),
            };
            Vector2[] dirs = { Vector2.up, Vector2.zero, Vector2.left, Vector2.zero, Vector2.down, Vector2.zero, Vector2.right, Vector2.zero, Vector2.up };
            float[] arcFrom = { 0f, 0f, 0f, 90f, 0f, 180f, 0f, 270f, 0f };
            for (int k = 0; k < runs.Length; k++)
            {
                if (s > runs[k] && k < runs.Length - 1)
                {
                    s -= runs[k];
                    continue;
                }
                Vector2 pt, dir;
                if (dirs[k] != Vector2.zero)
                {
                    pt = starts[k] + dirs[k] * s;
                    dir = dirs[k];
                }
                else
                {
                    float ang = (arcFrom[k] + s / Mathf.Max(0.001f, r) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    pt = starts[k] + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                    dir = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang));
                }
                return (new Vector3(pt.x, path.w, pt.y), new Vector3(dir.x, 0f, dir.y));
            }
            return (new Vector3(path.x, path.w, 0f), Vector3.forward);
        }

        void Penguins(float t)
        {
            for (int i = 0; i < penguins.Length; i++)
            {
                var p = penguins[i];
                if (!p) continue;
                // A little stop now and then (each its own beat), then on again.
                float pace = waddleSpeed * (0.75f + 0.25f * Mathf.Sin(t * 0.21f + i));
                float s = penguinAt[i] + t * pace;
                var (point, along) = PathAt(s);
                float step = t * 7.5f + i * 1.3f;
                point.y += Mathf.Abs(Mathf.Sin(step)) * 0.05f;
                Vector3 forward = transform.TransformDirection(along);
                p.SetPositionAndRotation(transform.TransformPoint(point),
                    Quaternion.LookRotation(forward, transform.up) * Quaternion.AngleAxis(Mathf.Sin(step) * 9f, Vector3.forward));
            }
        }

        // ================= Aurora =================

        void Aurora(float t)
        {
            if (aurora.Length == 0) return;
            block ??= new MaterialPropertyBlock();
            for (int i = 0; i < aurora.Length; i++)
            {
                var r = aurora[i];
                if (!r) continue;
                // The morning is coming: the curtains glow up and fade away again, slowly, each on its own beat.
                float glow = 0.35f + 0.3f * Mathf.Sin(t * 0.09f + i * 2.1f) + 0.1f * Mathf.Sin(t * 0.37f + i);
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, new Color(1f, 1f, 1f, Mathf.Clamp01(glow)));
                r.SetPropertyBlock(block);
            }
        }

        // ================= Smoke =================

        static void Smoke(Transform at, float scale, Color dark, Color light, float rate)
        {
            if (!FxLibrary.Instance) return;
            var go = new GameObject("Smoke");
            go.transform.SetParent(at, false);
            go.transform.localPosition = Vector3.zero;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (!FxLibrary.Dress(ps, FxKind.Smoke, 1f))
            {
                Destroy(go);
                return;
            }
            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.maxParticles = 200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f * scale, 2.6f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(2.2f * scale, 3.4f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(dark, light);
            main.gravityModifier = -0.01f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.radius = 0.8f * scale;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var emission = ps.emission;
            emission.rateOverTime = rate;
            // The morning breeze down the fjord bends the plume over.
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(1.2f * scale, 2.2f * scale);
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0.3f);
            velocity.z = new ParticleSystem.MinMaxCurve(0.2f * scale, 0.6f * scale);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 3.2f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.12f;
            noise.scrollSpeed = 0.1f;
            ps.Play();
        }
    }
}

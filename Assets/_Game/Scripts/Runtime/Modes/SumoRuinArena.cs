using CarParty.Core;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Kıyamet Stadyumu (sumo arena 05): a corner terrace breaks away in sudden death, picked from the round number and timed on the networked clock so every machine agrees; plus fire, floodlight and scoreboard flicker.</summary>
    public class SumoRuinArena : MonoBehaviour
    {
        public const float WarnSeconds = 2.5f;
        const float FallSeconds = 4f;
        const float Gravity = 9.81f;
        const float MaxTilt = 38f;

        [Tooltip("The four corner terraces (pivot at each one's centre, colliders below), in SECT_ruin_1..4 order.")]
        [SerializeField] Transform[] sections = System.Array.Empty<Transform>();
        [SerializeField] Light[] floodLights = System.Array.Empty<Light>();
        [SerializeField] Renderer[] floodGlows = System.Array.Empty<Renderer>();
        [SerializeField] Transform[] flames = System.Array.Empty<Transform>();
        [SerializeField] Light[] flameLights = System.Array.Empty<Light>();
        [SerializeField] Renderer screen;
        [Tooltip("Where smoke rises (arena-local), and how big each column is.")]
        [SerializeField] Vector3[] smokeAt = System.Array.Empty<Vector3>();
        [SerializeField] float[] smokeScale = System.Array.Empty<float>();
        [SerializeField] Color floodGlow = new(1f, 0.86f, 0.6f);
        [SerializeField] Color screenGlow = new(1f, 0.32f, 0.1f);

        public void Configure(Transform[] sections, Light[] floodLights, Renderer[] floodGlows, Transform[] flames, Light[] flameLights,
            Renderer screen, Vector3[] smokeAt, float[] smokeScale)
        {
            this.sections = sections;
            this.floodLights = floodLights;
            this.floodGlows = floodGlows;
            this.flames = flames;
            this.flameLights = flameLights;
            this.screen = screen;
            this.smokeAt = smokeAt;
            this.smokeScale = smokeScale;
        }

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        Vector3[] homePosition;
        Quaternion[] homeRotation;
        Vector3[] flameScale;
        float[] floodIntensity, flameIntensity;
        Material floodMaterial, screenMaterial;
        // section on its way down this round, -1 none
        int collapsing = -1;
        float nextDust;

        void Awake()
        {
            homePosition = new Vector3[sections.Length];
            homeRotation = new Quaternion[sections.Length];
            for (int i = 0; i < sections.Length; i++)
            {
                if (!sections[i]) continue;
                // world space: the arena node may carry the model's axis turn
                homePosition[i] = sections[i].position;
                homeRotation[i] = sections[i].rotation;
            }
            flameScale = new Vector3[flames.Length];
            for (int i = 0; i < flames.Length; i++) flameScale[i] = flames[i] ? flames[i].localScale : Vector3.one;
            floodIntensity = new float[floodLights.Length];
            for (int i = 0; i < floodLights.Length; i++) floodIntensity[i] = floodLights[i] ? floodLights[i].intensity : 0f;
            flameIntensity = new float[flameLights.Length];
            for (int i = 0; i < flameLights.Length; i++) flameIntensity[i] = flameLights[i] ? flameLights[i].intensity : 0f;
            // instance copies, the shared assets stay untouched
            if (floodGlows.Length > 0 && floodGlows[0])
            {
                floodMaterial = new Material(floodGlows[0].sharedMaterial);
                foreach (var r in floodGlows) if (r) r.sharedMaterial = floodMaterial;
            }
            if (screen)
            {
                screenMaterial = new Material(screen.sharedMaterial);
                screen.sharedMaterial = screenMaterial;
            }
        }

        void Start()
        {
            for (int i = 0; i < smokeAt.Length; i++)
            {
                float scale = i < smokeScale.Length ? smokeScale[i] : 1f;
                Vector3 at = transform.TransformPoint(smokeAt[i]);
                FxEmitters.SmokeColumn(ParentFor(at), at, scale);
            }
        }

        // smoke from a terrace's barrel rides with the terrace
        Transform ParentFor(Vector3 world)
        {
            foreach (var s in sections)
            {
                if (!s) continue;
                Vector3 d = world - s.position;
                if (Mathf.Abs(d.x) < 7f && Mathf.Abs(d.z) < 7f && Mathf.Abs(d.y) < 5f) return s;
            }
            return transform;
        }

        void OnDestroy()
        {
            Discard(floodMaterial);
            Discard(screenMaterial);
        }

        static void Discard(Object made)
        {
            if (!made) return;
            if (Application.isPlaying) Destroy(made);
            else DestroyImmediate(made);
        }

        void Update()
        {
            float now = PortClock.Now;
            Flicker(now);
            Collapse();
        }

        void Flicker(float now)
        {
            float sputter = Mathf.PerlinNoise(now * 0.7f, 3.1f);
            float level = sputter > 0.66f ? (Mathf.PerlinNoise(now * 22f, 7.3f) > 0.5f ? 1f : 0.08f) : 0.92f + 0.08f * Mathf.PerlinNoise(now * 5f, 1.7f);
            for (int i = 0; i < floodLights.Length; i++)
                if (floodLights[i]) floodLights[i].intensity = floodIntensity[i] * level;
            if (floodMaterial) floodMaterial.SetColor(EmissionId, floodGlow * (3.5f * level));

            for (int i = 0; i < flames.Length; i++)
            {
                if (!flames[i]) continue;
                float seed = i * 1.37f;
                float lick = 1f + 0.18f * Mathf.Sin(now * 9f + seed) + 0.14f * (Mathf.PerlinNoise(now * 3f, seed) - 0.5f);
                float sway = 0.9f + 0.2f * Mathf.PerlinNoise(seed, now * 2f);
                flames[i].localScale = Vector3.Scale(flameScale[i], new Vector3(sway, lick, sway));
            }
            for (int i = 0; i < flameLights.Length; i++)
                if (flameLights[i]) flameLights[i].intensity = flameIntensity[i] * (0.75f + 0.5f * Mathf.PerlinNoise(now * 6f, i * 2.3f));

            if (screenMaterial)
            {
                bool off = Mathf.Repeat(now, 5.3f) > 4.9f || Mathf.PerlinNoise(now * 4f, 9.1f) > 0.82f;
                screenMaterial.SetColor(EmissionId, off ? screenGlow * 0.15f : screenGlow * 2.5f);
            }
        }

        /// <summary>Same terrace on every machine for a given round.</summary>
        public static int SectionFor(int round, int count) => count > 0 ? Mathf.Abs(round * 7 + 3) % count : -1;

        void Collapse()
        {
            if (sections.Length == 0) return;
            var gm = GameManager.Instance;
            if (!gm || !(gm.Mode is SumoMode))
            {
                Restore();
                return;
            }
            switch (gm.State)
            {
                case GameState.Playing:
                    float left = gm.RoundTimeRemaining;
                    if (left > SumoMode.SuddenDeath || left <= 0f && collapsing < 0)
                    {
                        Restore();
                        return;
                    }
                    if (collapsing < 0) collapsing = SectionFor(gm.RoundNumber, sections.Length);
                    Animate(collapsing, SumoMode.SuddenDeath - left);
                    return;
                case GameState.RoundEnd:
                case GameState.MatchEnd:
                    return;
                default:
                    Restore();
                    return;
            }
        }

        void Animate(int index, float elapsed)
        {
            var section = sections[index];
            if (!section) return;
            Vector3 home = homePosition[index];
            // outward: from the arena's middle toward the terrace's corner
            Vector3 outward = Vector3.ProjectOnPlane(home - transform.position, Vector3.up).normalized;
            if (elapsed < WarnSeconds)
            {
                float shake = Mathf.Lerp(0.015f, 0.05f, elapsed / WarnSeconds);
                section.SetPositionAndRotation(home + new Vector3(Random.Range(-shake, shake), -0.04f * elapsed / WarnSeconds, Random.Range(-shake, shake)),
                    homeRotation[index]);
                SetSolid(section, true);
                if (Time.time >= nextDust)
                {
                    nextDust = Time.time + 0.35f;
                    Vector3 edge = home - outward * 6.5f + Vector3.Cross(Vector3.up, outward) * Random.Range(-6f, 6f);
                    FxBursts.Impact(edge + Vector3.up * 0.1f, 0.9f);
                }
                return;
            }
            float t = elapsed - WarnSeconds;
            if (t > FallSeconds)
            {
                if (section.gameObject.activeSelf) section.gameObject.SetActive(false);
                return;
            }
            if (!section.gameObject.activeSelf) section.gameObject.SetActive(true);
            SetSolid(section, false);
            if (t < Time.deltaTime * 1.5f) FxBursts.Impact(home, 1f);
            Vector3 axis = Vector3.Cross(Vector3.up, outward);
            float tilt = Mathf.Min(MaxTilt, 22f * t * t);
            section.SetPositionAndRotation(home + Vector3.down * (0.5f * Gravity * t * t) + outward * (0.8f * t),
                Quaternion.AngleAxis(tilt, axis) * homeRotation[index]);
        }

        void Restore()
        {
            if (collapsing < 0 && homePosition != null) return;
            collapsing = -1;
            for (int i = 0; i < sections.Length; i++)
            {
                var section = sections[i];
                if (!section) continue;
                if (!section.gameObject.activeSelf) section.gameObject.SetActive(true);
                section.SetPositionAndRotation(homePosition[i], homeRotation[i]);
                SetSolid(section, true);
            }
        }

        static void SetSolid(Transform section, bool solid)
        {
            foreach (var c in section.GetComponentsInChildren<Collider>(true))
                if (c.enabled != solid) c.enabled = solid;
        }
    }
}

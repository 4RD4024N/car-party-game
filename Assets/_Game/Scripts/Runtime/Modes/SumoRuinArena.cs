using CarParty.Core;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Kıyamet Stadyumu (sumo arena 05, the ruined stadium): its life and its twist. Built by
    /// <c>PrototypeBuilder.DressSumoRuin</c> from SumoRuin.fbx.
    /// <list type="bullet">
    /// <item>The twist: the floor's four corner terraces (<see cref="sections"/>) are loose slabs. When sumo's sudden death
    /// starts one of them (picked from the round number, so every machine picks the same) shudders and sheds dust for
    /// <see cref="WarnSeconds"/>, then breaks away and falls into the bowl with whoever is on it. Timed on the round's
    /// networked clock (<see cref="GameManager.RoundTimeRemaining"/>), so it happens at the same moment everywhere.</item>
    /// <item>Atmosphere: the leaning floodlight sputters, the burning barrels' flames lick and their light flickers,
    /// smoke columns rise from the barrels and the burning heaps on the old pitch, the broken scoreboard's digits blink.</item>
    /// </list>
    /// Everything it moves is put back when the round is not in sudden death any more (a new round, the lobby).
    /// </summary>
    public class SumoRuinArena : MonoBehaviour
    {
        public const float WarnSeconds = 2.5f;
        const float FallSeconds = 4f;
        const float Gravity = 9.81f;
        const float MaxTilt = 38f; // degrees, tipping outward as it goes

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
        int collapsing = -1;   // the section on its way down (or gone) this round, -1 none
        float nextDust;

        void Awake()
        {
            homePosition = new Vector3[sections.Length];
            homeRotation = new Quaternion[sections.Length];
            for (int i = 0; i < sections.Length; i++)
            {
                if (!sections[i]) continue;
                // World space: the arena node may carry the model's axis turn, the slab falls straight down regardless.
                homePosition[i] = sections[i].position;
                homeRotation[i] = sections[i].rotation;
            }
            flameScale = new Vector3[flames.Length];
            for (int i = 0; i < flames.Length; i++) flameScale[i] = flames[i] ? flames[i].localScale : Vector3.one;
            floodIntensity = new float[floodLights.Length];
            for (int i = 0; i < floodLights.Length; i++) floodIntensity[i] = floodLights[i] ? floodLights[i].intensity : 0f;
            flameIntensity = new float[flameLights.Length];
            for (int i = 0; i < flameLights.Length; i++) flameIntensity[i] = flameLights[i] ? flameLights[i].intensity : 0f;
            // Instances: the assets stay as they are.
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
            // Smoke over the fires (nothing without the effects library: the flames still burn).
            for (int i = 0; i < smokeAt.Length; i++)
            {
                float scale = i < smokeScale.Length ? smokeScale[i] : 1f;
                Vector3 at = transform.TransformPoint(smokeAt[i]);
                FxEmitters.SmokeColumn(ParentFor(at), at, scale);
            }
        }

        // Smoke from a barrel on a terrace rides with the terrace.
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

        // ================= Atmosphere =================

        void Flicker(float now)
        {
            // The floodlight: on, with sputters - a few short dropouts in a row now and then.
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

            // The scoreboard: its digits flash off for a moment every few seconds.
            if (screenMaterial)
            {
                bool off = Mathf.Repeat(now, 5.3f) > 4.9f || Mathf.PerlinNoise(now * 4f, 9.1f) > 0.82f;
                screenMaterial.SetColor(EmissionId, off ? screenGlow * 0.15f : screenGlow * 2.5f);
            }
        }

        // ================= The terrace that goes =================

        /// <summary>Which terrace collapses in round <paramref name="round"/> (the same on every machine).</summary>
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
                    return; // stays as it ended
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
            // Outward: from the arena's middle toward the terrace's corner (the slab tips over its far edge).
            Vector3 outward = Vector3.ProjectOnPlane(home - transform.position, Vector3.up).normalized;
            if (elapsed < WarnSeconds)
            {
                // The warning: it shudders and settles a little, dust puffing from the cracks round it.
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
            // Falls like a stone, tipping outward about its inner edge's direction.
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

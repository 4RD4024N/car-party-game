using CarParty.Core;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// The volcano caldera's life (Map_Football_Volcano), all looks except the last item:
    /// <list type="bullet">
    /// <item>the lava falls pour (their texture scrolls down) and the lava sea creeps;</item>
    /// <item>embers rise off the lava and over the pitch, ash drifts down, smoke columns stand on the cones;</item>
    /// <item>the orange lights under the bowl breathe;</item>
    /// <item>host: a car that got out of the glass shell anyhow (a seam, a wild launch) goes back to its start - the
    /// football mode's own check only catches falls.</item>
    /// </list>
    /// Nothing is networked; every machine runs its own copy from the same scene.
    /// </summary>
    public class FootballVolcanoAmbience : MonoBehaviour
    {
        [SerializeField] Renderer[] falls = System.Array.Empty<Renderer>();
        [SerializeField] Renderer[] sea = System.Array.Empty<Renderer>();
        [SerializeField] Transform[] smokes = System.Array.Empty<Transform>();
        [SerializeField] Light[] underLights = System.Array.Empty<Light>();
        [Tooltip("The play space (the glass shell with a margin), in this object's local space.")]
        [SerializeField] Bounds shell = new(new Vector3(0f, 4f, 0f), new Vector3(120f, 40f, 80f));
        [SerializeField] float fallSpeed = 0.32f;
        [SerializeField] Vector2 seaDrift = new(0.006f, 0.011f);

        Material fallMaterial, seaMaterial;
        float[] lightBase;
        float nextGuard;
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        /// <summary>Editor (the map builder): what it animates and where the play space is.</summary>
        public void Configure(Renderer[] lavaFalls, Renderer[] lavaSea, Transform[] smokePoints, Light[] lights, Bounds playSpace)
        {
            falls = lavaFalls ?? System.Array.Empty<Renderer>();
            sea = lavaSea ?? System.Array.Empty<Renderer>();
            smokes = smokePoints ?? System.Array.Empty<Transform>();
            underLights = lights ?? System.Array.Empty<Light>();
            shell = playSpace;
        }

        void Start()
        {
            // Own copies of the lava material (scrolled here, the asset untouched), one for the falls, one for the sea.
            fallMaterial = OwnMaterial(falls);
            seaMaterial = OwnMaterial(sea);
            lightBase = new float[underLights.Length];
            for (int i = 0; i < underLights.Length; i++) lightBase[i] = underLights[i] ? underLights[i].intensity : 0f;

            Vector3 c = transform.position;
            Vector3 middle = transform.TransformPoint(shell.center);
            // Embers: thick off the lava ring all round, a thin drift over the pitch itself.
            float lava = c.y - 9.6f;
            foreach (var (offset, size, rate) in new[]
                     {
                         (new Vector3(0f, 0f, 80f), new Vector3(230f, 0.5f, 70f), 45f), (new Vector3(0f, 0f, -80f), new Vector3(230f, 0.5f, 70f), 45f),
                         (new Vector3(90f, 0f, 0f), new Vector3(60f, 0.5f, 90f), 30f), (new Vector3(-90f, 0f, 0f), new Vector3(60f, 0.5f, 90f), 30f),
                     })
                ArenaWeather.Embers(transform, new Vector3(c.x + offset.x, lava, c.z + offset.z), size, rate);
            ArenaWeather.Embers(transform, new Vector3(middle.x, c.y + 0.5f, middle.z), new Vector3(100f, 0.5f, 60f), 14f);
            // Ash: grey flakes drifting down over the whole caldera.
            var ash = ArenaWeather.Snow(transform, new Vector3(middle.x, c.y + 34f, middle.z), new Vector3(170f, 1f, 130f), 120f);
            if (ash && ash.TryGetComponent(out ParticleSystem ps))
            {
                var main = ps.main;
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.3f, 0.28f, 0.27f, 0.9f), new Color(0.55f, 0.52f, 0.5f, 0.8f));
                main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
                main.gravityModifier = 0.035f;
                ArenaWeather.Wind(ash, new Vector3(1f, 0f, 0.4f));
            }
            foreach (var point in smokes)
                if (point) FxEmitters.SmokeColumn(transform, point.position, 7f);
        }

        static Material OwnMaterial(Renderer[] renderers)
        {
            if (renderers.Length == 0 || !renderers[0] || !renderers[0].sharedMaterial) return null;
            var material = new Material(renderers[0].sharedMaterial);
            foreach (var r in renderers)
                if (r) r.sharedMaterial = material;
            return material;
        }

        void Update()
        {
            float t = Time.time;
            // The falls' UVs run down the sheet (v grows downward): the texture moves the same way.
            if (fallMaterial) fallMaterial.SetTextureOffset(BaseMapId, new Vector2(0f, -t * fallSpeed));
            if (seaMaterial) seaMaterial.SetTextureOffset(BaseMapId, seaDrift * t);
            for (int i = 0; i < underLights.Length; i++)
            {
                if (!underLights[i]) continue;
                float n = Mathf.PerlinNoise(t * 0.9f + i * 3.1f, i * 1.7f);
                underLights[i].intensity = lightBase[i] * (0.75f + 0.45f * n);
            }
        }

        void FixedUpdate()
        {
            if (Time.time < nextGuard) return;
            nextGuard = Time.time + 0.5f;
            var nm = NetworkManager.Singleton;
            var gm = GameManager.Instance;
            if (!nm || !nm.IsListening || !nm.IsServer || !gm || gm.State != GameState.Playing || !gm.Mode) return;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.IsInWorld || p.TeleportPending) continue;
                if (shell.Contains(transform.InverseTransformPoint(p.transform.position))) continue;
                var pose = gm.Mode.GetSpawnPose(p.Slot);
                p.Teleport(pose.position, pose.rotation);
                Debug.Log($"[CarParty] Volcano: {p.name} got out of the shell, back to its start.");
            }
        }

        void OnDestroy()
        {
            if (fallMaterial) Destroy(fallMaterial);
            if (seaMaterial) Destroy(seaMaterial);
        }
    }
}

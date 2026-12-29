using System.Collections;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Tire pad in the lobby: driving through toggles the local car between normal and Drift V2 tires; restores normal handling when a match starts or the lobby unloads</summary>
    public class LobbyTireBay : MonoBehaviour
    {
        [SerializeField] Transform pad;
        [SerializeField] float padRadius = 3.8f;
        [SerializeField] TextMesh[] labels;
        [Tooltip("The pad's edge and the lines under the eaves, in the colour of the tyres that are on.")]
        [SerializeField] Renderer state;
        [Tooltip("Turns over the pad.")]
        [SerializeField] Transform wheel;

        const float Cooldown = 3.0f, SignWidth = 7.6f;
        static readonly Color ReadyColor = new(1f, 0.78f, 0.12f);
        static readonly Color DriftColor = new(1f, 0.35f, 0.78f);
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        bool driftActive;
        bool wasInside;
        float nextAllowedAt;
        AudioSource audioSource;
        AudioClip[] ratchets;
        AudioClip clank;
        AudioClip confirm;
        Coroutine sfxRoutine;

        Transform indicatorRoot;
        Material beamMaterial;
        Material fillMaterial;
        Material stateMaterial;
        float wheelHeight;

        public void Configure(Transform padTransform, float radius, TextMesh[] statusLabels, Renderer stateRenderer = null, Transform turningWheel = null)
        {
            pad = padTransform;
            padRadius = radius;
            labels = statusLabels;
            state = stateRenderer;
            wheel = turningWheel;
            if (wheel) wheelHeight = wheel.localPosition.y;
        }

        /// <summary>What the bay does and which tyres it gives next, on two lines that fit its board.</summary>
        public static void Write(TextMesh label, bool drift)
        {
            string text = Localization.Loc.T(drift ? "lobby.tires.on" : "lobby.tires.off").Replace(" · ", "\n");
            label.color = drift ? DriftColor : ReadyColor;
            if (label.text == text) return;
            label.text = text;
            float width = label.GetComponent<Renderer>().localBounds.size.x;
            label.transform.localScale = Vector3.one * (width > SignWidth ? SignWidth / width : 1f);
        }

        void Awake()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0f;
            audioSource.playOnAwake = false;
            ratchets = new[]
            {
                Resources.Load<AudioClip>("Sfx/Ratchet_1"),
                Resources.Load<AudioClip>("Sfx/Ratchet_2"),
                Resources.Load<AudioClip>("Sfx/Ratchet_3"),
            };
            clank = Resources.Load<AudioClip>("Sfx/Clank_2");
            confirm = Resources.Load<AudioClip>("Sfx/PowerUp_1");
            BuildIndicatorVisuals();
        }

        void OnDestroy()
        {
            if (beamMaterial) Destroy(beamMaterial);
            if (fillMaterial) Destroy(fillMaterial);
            if (stateMaterial) Destroy(stateMaterial);
        }

        void OnDisable()
        {
            RestoreNormalIfActive();
        }

        void BuildIndicatorVisuals()
        {
            if (!pad || indicatorRoot) return;

            indicatorRoot = new GameObject("TireBayIndicator").transform;
            indicatorRoot.SetParent(pad, false);
            indicatorRoot.localPosition = Vector3.zero;

            // flat green marker, no light beams (docs/ART_DIRECTION.md)
            beamMaterial = Fx.FxGroundMarker.NewMaterial(Fx.FxGroundMarker.Kind.Go);
            if (beamMaterial) Fx.FxGroundMarker.Create(indicatorRoot, indicatorRoot.position, 5.4f, Fx.FxGroundMarker.Kind.Go, beamMaterial).name = "TireBayMarker";

            fillMaterial = ArenaKit.Fade(new Color(ReadyColor.r, ReadyColor.g, ReadyColor.b, 0.24f));
            var fill = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(fill.GetComponent<Collider>());
            fill.name = "TireBayGroundGlow";
            fill.transform.SetParent(indicatorRoot, false);
            fill.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            fill.transform.localScale = new Vector3(7.9f, 0.015f, 5.9f);
            var fillRenderer = fill.GetComponent<MeshRenderer>();
            fillRenderer.sharedMaterial = fillMaterial;
            fillRenderer.shadowCastingMode = ShadowCastingMode.Off;

            stateMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = "TireBayState" };
            stateMaterial.EnableKeyword("_EMISSION");
            stateMaterial.SetFloat("_Smoothness", 0.4f);
            foreach (var r in new[] { state, wheel ? wheel.GetComponent<Renderer>() : null })
            {
                if (!r) continue;
                var materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] && materials[i].name.EndsWith("_State")) materials[i] = stateMaterial;
                r.sharedMaterials = materials;
            }
        }

        void UpdateIndicatorVisuals()
        {
            if (!indicatorRoot && pad) BuildIndicatorVisuals();
            Color accent = driftActive ? DriftColor : ReadyColor;
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 5.5f);

            if (beamMaterial)
                Fx.FxGroundMarker.Tint(beamMaterial, driftActive ? new Color(DriftColor.r, DriftColor.g, DriftColor.b, 0.35f) : Fx.FxGroundMarker.GoGreen);
            if (fillMaterial)
                ArenaKit.SetColor(fillMaterial, new Color(accent.r, accent.g, accent.b, 0.26f * pulse));
            if (wheel)
            {
                wheel.localPosition = new Vector3(0f, wheelHeight + 0.12f * Mathf.Sin(Time.time * 1.8f), 0f);
                wheel.localRotation = Quaternion.Euler(0f, Time.time * 40f, 0f);
            }
            if (stateMaterial)
            {
                stateMaterial.SetColor(BaseColorId, accent);
                stateMaterial.SetColor(ColorId, accent);
                stateMaterial.SetColor(EmissionColorId, accent * (0.35f + 0.25f * pulse));
            }
        }

        void Update()
        {
            UpdateIndicatorVisuals();

            if (labels != null)
                foreach (var label in labels)
                    if (label) Write(label, driftActive);

            var gm = GameManager.Instance;
            bool inRoom = gm && gm.State == GameState.Lobby;
            if (!inRoom)
            {
                RestoreNormalIfActive();
                wasInside = false;
                return;
            }

            var player = NetworkPlayer.Local;
            if (!player || !pad || !player.IsInWorld || !player.InputEnabled || player.TeleportPending)
            {
                wasInside = false;
                return;
            }

            var offset = player.transform.position - pad.position;
            offset.y = 0f;
            bool inside = offset.sqrMagnitude <= padRadius * padRadius && Mathf.Abs(player.transform.position.y - pad.position.y) < 3f;
            if (inside && !wasInside && Time.time >= nextAllowedAt)
            {
                ToggleTireSetup(player);
                nextAllowedAt = Time.time + Cooldown;
            }
            wasInside = inside;
        }

        void ToggleTireSetup(NetworkPlayer player)
        {
            if (!player.TryGetComponent(out CarController car)) return;
            driftActive = !driftActive;
            if (driftActive)
            {
                CarController.SetSessionDrivingVersion(DrivingVersion.V2);
                car.SetHandling(CarHandling.DriftMode);
            }
            else
            {
                car.SetHandling(CarHandling.Normal);
            }
            if (sfxRoutine != null) StopCoroutine(sfxRoutine);
            sfxRoutine = StartCoroutine(PlayTireChangeSfx(driftActive));
        }

        void RestoreNormalIfActive()
        {
            if (!driftActive) return;
            driftActive = false;
            var player = NetworkPlayer.Local;
            if (player && player.TryGetComponent(out CarController car))
                car.SetHandling(CarHandling.Normal);
        }

        IEnumerator PlayTireChangeSfx(bool toDrift)
        {
            if (!audioSource) yield break;
            for (int i = 0; i < 3; i++)
            {
                var clip = ratchets != null && ratchets.Length > 0 ? ratchets[i % ratchets.Length] : null;
                if (clip)
                {
                    audioSource.pitch = (toDrift ? 1.05f : 0.92f) + i * 0.08f;
                    audioSource.PlayOneShot(clip, 0.72f);
                }
                yield return new WaitForSeconds(0.11f);
            }
            if (clank)
            {
                audioSource.pitch = toDrift ? 1.1f : 0.95f;
                audioSource.PlayOneShot(clank, 0.55f);
            }
            yield return new WaitForSeconds(0.08f);
            if (confirm)
            {
                audioSource.pitch = toDrift ? 1.15f : 0.88f;
                audioSource.PlayOneShot(confirm, 0.45f);
            }
            sfxRoutine = null;
        }
    }
}

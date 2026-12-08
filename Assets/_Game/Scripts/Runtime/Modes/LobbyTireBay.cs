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
        [SerializeField] TextMesh label;
        [SerializeField] Renderer[] borderRenderers;

        const float Cooldown = 3.0f;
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
        Transform bobbingChevron;
        Material beamMaterial;
        Material fillMaterial;
        Material chevronMaterial;
        Material borderMaterial;

        public void Configure(Transform padTransform, float radius, TextMesh statusLabel, Renderer[] borders = null)
        {
            pad = padTransform;
            padRadius = radius;
            label = statusLabel;
            borderRenderers = borders;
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
            if (chevronMaterial) Destroy(chevronMaterial);
            if (borderMaterial) Destroy(borderMaterial);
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

            // Parking Master style translucent pulsing vertical light beam visible across the lobby
            // a column of light (CarParty/Fx Light Column: fading upwards, no outline, bands climbing it); a plain tinted cylinder without it
            var column = Shader.Find("CarParty/Fx Light Column");
            if (column && column.isSupported)
            {
                beamMaterial = new Material(column) { name = "TireBayColumn" };
                ArenaKit.SetColor(beamMaterial, new Color(ReadyColor.r, ReadyColor.g, ReadyColor.b, 0.22f));
            }
            else beamMaterial = ArenaKit.Fade(new Color(ReadyColor.r, ReadyColor.g, ReadyColor.b, 0.22f));
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(beam.GetComponent<Collider>());
            beam.name = "TireBayBeam";
            beam.transform.SetParent(indicatorRoot, false);
            beam.transform.localPosition = Vector3.up * 7.5f;
            beam.transform.localScale = new Vector3(2.8f, 7.5f, 2.8f);
            var beamRenderer = beam.GetComponent<MeshRenderer>();
            beamRenderer.sharedMaterial = beamMaterial;
            beamRenderer.shadowCastingMode = ShadowCastingMode.Off;

            // Soft glowing translucent ground pad fill inside the 4-sided border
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

            // Bobbing glowing downward arrow / chevron inside the bay so the target spot is unmistakable
            chevronMaterial = ArenaKit.Glow(new Color(ReadyColor.r, ReadyColor.g, ReadyColor.b, 0.92f), 1.6f);
            bobbingChevron = new GameObject("TireBayArrow").transform;
            bobbingChevron.SetParent(indicatorRoot, false);
            bobbingChevron.localPosition = new Vector3(0f, 2.65f, 0f);

            void ArrowBar(string partName, Vector3 pos, Vector3 scale, Vector3 euler)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(part.GetComponent<Collider>());
                part.name = partName;
                part.transform.SetParent(bobbingChevron, false);
                part.transform.localPosition = pos;
                part.transform.localRotation = Quaternion.Euler(euler);
                part.transform.localScale = scale;
                var r = part.GetComponent<MeshRenderer>();
                r.sharedMaterial = chevronMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Two crossed downward V-chevrons so it reads clearly from every camera angle
            ArrowBar("ArmL_X", new Vector3(-0.42f, 0.22f, 0f), new Vector3(1.1f, 0.22f, 0.18f), new Vector3(0f, 0f, -40f));
            ArrowBar("ArmR_X", new Vector3(0.42f, 0.22f, 0f), new Vector3(1.1f, 0.22f, 0.18f), new Vector3(0f, 0f, 40f));
            ArrowBar("ArmL_Z", new Vector3(0f, 0.22f, -0.42f), new Vector3(0.18f, 0.22f, 1.1f), new Vector3(40f, 0f, 0f));
            ArrowBar("ArmR_Z", new Vector3(0f, 0.22f, 0.42f), new Vector3(0.18f, 0.22f, 1.1f), new Vector3(-40f, 0f, 0f));
            ArrowBar("Shaft", new Vector3(0f, 0.72f, 0f), new Vector3(0.24f, 0.9f, 0.24f), Vector3.zero);

            // Dedicated emissive material for the 4-sided ground frame & canopy trim
            if (borderRenderers != null && borderRenderers.Length > 0)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                borderMaterial = new Material(shader) { name = "TireBayBorderGlow" };
                borderMaterial.EnableKeyword("_EMISSION");
                borderMaterial.SetFloat("_Smoothness", 0.35f);
                for (int i = 0; i < borderRenderers.Length; i++)
                    if (borderRenderers[i]) borderRenderers[i].sharedMaterial = borderMaterial;
            }
        }

        void UpdateIndicatorVisuals()
        {
            if (!indicatorRoot && pad) BuildIndicatorVisuals();
            Color accent = driftActive ? DriftColor : ReadyColor;
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 5.5f);

            if (beamMaterial)
                ArenaKit.SetColor(beamMaterial, new Color(accent.r, accent.g, accent.b, 0.22f * pulse));
            if (fillMaterial)
                ArenaKit.SetColor(fillMaterial, new Color(accent.r, accent.g, accent.b, 0.26f * pulse));
            if (chevronMaterial)
                ArenaKit.SetGlow(chevronMaterial, new Color(accent.r, accent.g, accent.b, 0.92f), 1.3f + 0.6f * pulse);
            if (bobbingChevron)
            {
                bobbingChevron.localPosition = new Vector3(0f, 2.55f + 0.28f * Mathf.Sin(Time.time * 3.6f), 0f);
                bobbingChevron.localRotation = Quaternion.Euler(0f, Time.time * 55f, 0f);
            }
            if (borderMaterial)
            {
                borderMaterial.SetColor(BaseColorId, accent);
                borderMaterial.SetColor(ColorId, accent);
                borderMaterial.SetColor(EmissionColorId, accent * (1.2f + 1.0f * pulse));
            }
        }

        void Update()
        {
            UpdateIndicatorVisuals();

            if (label && Camera.main)
            {
                string text = Localization.Loc.T(driftActive ? "lobby.tires.on" : "lobby.tires.off");
                if (label.text != text) label.text = text;
                label.color = driftActive ? DriftColor : ReadyColor;
                var toCamera = label.transform.position - Camera.main.transform.position;
                toCamera.y = 0f;
                if (toCamera.sqrMagnitude > 0.01f) label.transform.rotation = Quaternion.LookRotation(toCamera);
            }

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

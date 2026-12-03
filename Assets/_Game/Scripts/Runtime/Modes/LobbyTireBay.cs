using System.Collections;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Motorpark Tire Change Bay (Map_Lobby): drive through the pit-stop tire pad to toggle the local car between
    /// standard race tires (<see cref="CarHandling.Normal"/>) and Drift V2 tires (<see cref="CarHandling.DriftMode"/>
    /// with <see cref="DrivingVersion.V2"/>), accompanied by a pneumatic pit-stop ratchet/impact-wrench sound sequence.
    /// Automatically restores normal handling when a match starts or the lobby unloads.
    /// </summary>
    public class LobbyTireBay : MonoBehaviour
    {
        [SerializeField] Transform pad;
        [SerializeField] float padRadius = 3.8f;
        [SerializeField] TextMesh label;

        const float Cooldown = 3.0f;

        bool driftActive;
        bool wasInside;
        float nextAllowedAt;
        AudioSource audioSource;
        AudioClip[] ratchets;
        AudioClip clank;
        AudioClip confirm;
        Coroutine sfxRoutine;

        public void Configure(Transform padTransform, float radius, TextMesh statusLabel)
        {
            pad = padTransform;
            padRadius = radius;
            label = statusLabel;
        }

        void Awake()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0f; // crisp local pit-stop feedback
            audioSource.playOnAwake = false;
            ratchets = new[]
            {
                Resources.Load<AudioClip>("Sfx/Ratchet_1"),
                Resources.Load<AudioClip>("Sfx/Ratchet_2"),
                Resources.Load<AudioClip>("Sfx/Ratchet_3"),
            };
            clank = Resources.Load<AudioClip>("Sfx/Clank_2");
            confirm = Resources.Load<AudioClip>("Sfx/PowerUp_1");
        }

        void OnDisable()
        {
            RestoreNormalIfActive();
        }

        void Update()
        {
            if (label && Camera.main)
            {
                string text = Localization.Loc.T(driftActive ? "lobby.tires.on" : "lobby.tires.off");
                if (label.text != text) label.text = text;
                label.color = driftActive ? new Color(1f, 0.45f, 0.8f) : new Color(1f, 0.85f, 0.25f);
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
            // Rapid 3-lug pneumatic impact wrench burst + clank + confirmation chime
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

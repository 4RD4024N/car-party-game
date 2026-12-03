using System;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Lobby showroom: drive onto the pad and your car moves onto its platform while the garage panel is open; local only, a match start or reset ends the visit</summary>
    public class LobbyShowroom : MonoBehaviour
    {
        [SerializeField] Transform entry;
        [SerializeField] float entryRadius = 2.3f;
        [SerializeField] Transform exit;
        [SerializeField] Transform[] slots = Array.Empty<Transform>();
        [SerializeField] TextMesh label;

        const float LeaveCooldown = 2.5f;
        const float SlotDrift = 5f;

        public static LobbyShowroom Current { get; private set; }
        public static bool LocalInside => Current && Current.inside;
        public static event Action Entered, Left;

        bool inside;
        int slotIndex;
        float enterAllowedAt;

        public Transform LocalSlot => slots.Length > 0 ? slots[slotIndex] : null;

        public void Configure(Transform entryPad, float radius, Transform way, Transform[] platforms, TextMesh entryLabel)
        {
            entry = entryPad;
            entryRadius = radius;
            exit = way;
            slots = platforms;
            label = entryLabel;
        }

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (inside)
            {
                inside = false;
                var local = NetworkPlayer.Local;
                if (local) RestoreInput(local);
                Left?.Invoke();
            }
            if (Current == this) Current = null;
        }

        void Update()
        {
            if (label && Camera.main)
            {
                label.text = Loc.T("lobby.showroom.enter");
                var toCamera = label.transform.position - Camera.main.transform.position;
                toCamera.y = 0f;
                if (toCamera.sqrMagnitude > 0.01f) label.transform.rotation = Quaternion.LookRotation(toCamera);
            }

            var player = NetworkPlayer.Local;
            if (!player || slots.Length == 0 || !entry)
            {
                inside = false;
                return;
            }
            var gm = GameManager.Instance;
            bool inRoom = gm && gm.State == GameState.Lobby;
            if (inside)
            {
                // match began or the car was put back at its spawn: visit over
                if (!inRoom || (player.transform.position - slots[slotIndex].position).sqrMagnitude > SlotDrift * SlotDrift)
                {
                    inside = false;
                    enterAllowedAt = Time.time + LeaveCooldown;
                    RestoreInput(player);
                    Left?.Invoke();
                }
                return;
            }
            if (!inRoom || Time.time < enterAllowedAt || !player.IsInWorld || !player.InputEnabled || player.TeleportPending) return;
            var offset = player.transform.position - entry.position;
            offset.y = 0f;
            if (offset.sqrMagnitude < entryRadius * entryRadius && Mathf.Abs(player.transform.position.y - entry.position.y) < 2f)
                Enter(player);
        }

        void Enter(NetworkPlayer player)
        {
            slotIndex = Mathf.Abs(player.Slot) % slots.Length;
            var slot = slots[slotIndex];
            player.Teleport(slot.position + Vector3.up * 0.3f, slot.rotation, freshStart: true);
            if (player.TryGetComponent(out CarController car)) car.InputEnabled = false;
            inside = true;
            Entered?.Invoke();
        }

        public void Leave()
        {
            if (!inside) return;
            inside = false;
            enterAllowedAt = Time.time + LeaveCooldown;
            var player = NetworkPlayer.Local;
            if (player)
            {
                var at = exit.position + exit.right * ((slotIndex % 2) * 3.2f) - exit.forward * ((slotIndex / 2) % 2 * 5.5f);
                player.Teleport(at + Vector3.up * 0.3f, exit.rotation, freshStart: true);
                RestoreInput(player);
            }
            Left?.Invoke();
        }

        static void RestoreInput(NetworkPlayer player)
        {
            if (player.TryGetComponent(out CarController car)) car.InputEnabled = player.InputEnabled;
        }
    }
}

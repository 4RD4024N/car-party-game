using System;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The lobby's showroom (Map_Lobby, Car Party Motors): drive onto the glowing pad at its door and your car is taken
    /// in onto your own platform - the garage panel opens and the camera circles the car while you pick it and its
    /// paint (the look changes for everyone, live, on the platform). Closing the panel, opening another tab of it or
    /// hiding it takes you back out onto the street.
    /// <para>
    /// Only the local player's own car, and only in the room (not in a match): the car's owner may move it, so it all
    /// happens on this machine; the others just see the car sitting on its platform. A match starting, or the reset
    /// key putting the car back at its spawn, ends the visit by itself.
    /// </para>
    /// </summary>
    public class LobbyShowroom : MonoBehaviour
    {
        [SerializeField] Transform entry;
        [SerializeField] float entryRadius = 2.3f;
        [SerializeField] Transform exit;
        [SerializeField] Transform[] slots = Array.Empty<Transform>();
        [SerializeField] TextMesh label;

        const float LeaveCooldown = 2.5f;       // out of the door: not straight back in
        const float SlotDrift = 5f;             // the car this far off its platform: it was put somewhere else

        /// <summary>The showroom of the lobby loaded now (none outside the room).</summary>
        public static LobbyShowroom Current { get; private set; }
        /// <summary>The local player's car is on its platform, picking.</summary>
        public static bool LocalInside => Current && Current.inside;
        /// <summary>The local car was taken in / came out (the UI opens / closes the garage).</summary>
        public static event Action Entered, Left;

        bool inside;
        int slotIndex;
        float enterAllowedAt;

        /// <summary>The platform the local car stands on (the camera circles it).</summary>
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
                // A match began (the cars go to its map) or the car was put back at its spawn: the visit is over.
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

        /// <summary>Out of the showroom onto the street (the garage panel closed).</summary>
        public void Leave()
        {
            if (!inside) return;
            inside = false;
            enterAllowedAt = Time.time + LeaveCooldown;
            var player = NetworkPlayer.Local;
            if (player)
            {
                // Side by side on the way out, should two come out at once.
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

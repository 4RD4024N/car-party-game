using System;
using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Players
{
    /// <summary>
    /// Handles local joining. Two players can share one keyboard (WASD / arrows),
    /// and every gamepad can join as its own player.
    /// </summary>
    public class PlayerJoinManager : MonoBehaviour
    {
        public const string KeyboardLeftScheme = "KeyboardLeft";
        public const string KeyboardRightScheme = "KeyboardRight";
        public const string GamepadScheme = "Gamepad";

        [SerializeField] GameObject carPrefab;
        [SerializeField, Range(1, 8)] int maxPlayers = 4;
        [SerializeField] Color[] playerColors =
        {
            new(0.95f, 0.26f, 0.21f),
            new(0.13f, 0.59f, 0.95f),
            new(1.00f, 0.80f, 0.10f),
            new(0.30f, 0.80f, 0.31f),
            new(0.61f, 0.15f, 0.69f),
            new(1.00f, 0.60f, 0.00f),
            new(0.00f, 0.74f, 0.83f),
            new(0.91f, 0.12f, 0.39f),
        };

        readonly List<PlayerSlot> players = new();

        public IReadOnlyList<PlayerSlot> Players => players;
        public int MaxPlayers => maxPlayers;
        public bool IsFull => players.Count >= maxPlayers;

        /// <summary>Set by the game manager to only allow joining in the lobby.</summary>
        public Func<bool> CanJoin { get; set; }

        public event Action<PlayerSlot> PlayerJoined;

        void Update()
        {
            if (IsFull || (CanJoin != null && !CanJoin())) return;

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.spaceKey.wasPressedThisFrame && !IsSchemeTaken(KeyboardLeftScheme))
                    Join(KeyboardLeftScheme, keyboard);
                if ((keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                    && !IsSchemeTaken(KeyboardRightScheme))
                    Join(KeyboardRightScheme, keyboard);
            }

            foreach (var gamepad in Gamepad.all)
            {
                if (gamepad.buttonSouth.wasPressedThisFrame && !IsDeviceTaken(gamepad))
                    Join(GamepadScheme, gamepad);
            }
        }

        public bool IsSchemeTaken(string scheme) => players.Exists(p => p.ControlScheme == scheme);
        public bool IsDeviceTaken(InputDevice device) => players.Exists(p => p.Device == device);

        PlayerSlot Join(string scheme, InputDevice device)
        {
            if (IsFull) return null;

            int index = players.Count;
            var input = PlayerInput.Instantiate(carPrefab, index, scheme, -1, device);
            input.gameObject.name = $"Car_P{index + 1}";

            var car = input.GetComponent<CarController>();
            var color = playerColors[index % playerColors.Length];
            car.SetColor(color);

            var slot = new PlayerSlot(index, $"P{index + 1}", color, scheme, device, input, car);
            players.Add(slot);
            PlayerJoined?.Invoke(slot);
            return slot;
        }
    }
}

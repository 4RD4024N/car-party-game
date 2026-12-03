using System;
using CarParty.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.Utilities;

// Not CarParty.Input: a namespace by that name would hide UnityEngine.Input from every CarParty.* file.
namespace CarParty.Controls
{
    public enum InputScheme
    {
        Keyboard,
        Xbox,
        PlayStation,
        SteamDeck,
    }

    /// <summary>Tracks which device was used last (key/mouse = keyboard, pad input = that pad's family) and raises <see cref="Changed"/>.</summary>
    public static class InputDeviceWatcher
    {
        public static InputScheme Current { get; private set; } = InputScheme.Keyboard;

        public static event Action Changed;

        static IDisposable anyButton;
        static bool? onSteamDeck;
        static Vector2 lastMouse;

        public static bool OnSteamDeck
        {
            get
            {
                if (onSteamDeck.HasValue) return onSteamDeck.Value;
                if (!SteamBootstrap.IsReady) return false;
                try
                {
                    onSteamDeck = Steamworks.SteamUtils.IsSteamRunningOnSteamDeck();
                }
                catch (Exception)
                {
                    onSteamDeck = false;
                }
                return onSteamDeck.Value;
            }
        }

        public static InputScheme SchemeOf(InputDevice device)
        {
            if (device is Gamepad)
            {
                if (OnSteamDeck) return InputScheme.SteamDeck;
                if (device is DualShockGamepad) return InputScheme.PlayStation;
                string maker = device.description.manufacturer ?? string.Empty;
                if (maker.IndexOf("Sony", StringComparison.OrdinalIgnoreCase) >= 0) return InputScheme.PlayStation;
                return InputScheme.Xbox;
            }
            return InputScheme.Keyboard;
        }

        public static void Use(InputScheme scheme)
        {
            if (scheme == Current) return;
            Current = scheme;
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            anyButton?.Dispose();
            anyButton = null;
            InputSystem.onAfterUpdate -= Poll;
            Changed = null;
            onSteamDeck = null;
            Current = InputScheme.Keyboard;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start()
        {
            anyButton = InputSystem.onAnyButtonPress.Call(control =>
            {
                if (control?.device != null) Use(SchemeOf(control.device));
            });
            InputSystem.onAfterUpdate += Poll;
            if (Gamepad.current != null && Keyboard.current == null) Use(SchemeOf(Gamepad.current));
        }

        // sticks and the mouse are not buttons: a big enough push or move counts too
        static void Poll()
        {
            var pad = Gamepad.current;
            if (Current == InputScheme.Keyboard && pad != null
                && (pad.leftStick.ReadValue().sqrMagnitude > 0.36f || pad.rightStick.ReadValue().sqrMagnitude > 0.36f))
                Use(SchemeOf(pad));
            var mouse = Mouse.current;
            if (mouse == null) return;
            var position = mouse.position.ReadValue();
            if (Current != InputScheme.Keyboard && (position - lastMouse).sqrMagnitude > 900f) Use(InputScheme.Keyboard);
            lastMouse = position;
        }
    }
}

using System;
using CarParty.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.Utilities; // IObservable.Call (onAnyButtonPress)

// Not CarParty.Input: a namespace by that name would hide UnityEngine.Input from every CarParty.* file.
namespace CarParty.Controls
{
    /// <summary>The set of key labels / button glyphs the HUD draws (UI_HUD_PLAN 12).</summary>
    public enum InputScheme
    {
        Keyboard,
        Xbox,
        PlayStation,
        SteamDeck,
    }

    /// <summary>
    /// Which device the player used last: a key or a mouse button → keyboard; a pad's button or a stick pushed →
    /// that pad's family (Steam Deck when the game runs on one). <see cref="Changed"/> fires on a switch, and every
    /// key hint redraws itself (see InputGlyphs, GlyphText).
    /// </summary>
    public static class InputDeviceWatcher
    {
        public static InputScheme Current { get; private set; } = InputScheme.Keyboard;

        /// <summary>Raised when <see cref="Current"/> changes.</summary>
        public static event Action Changed;

        static IDisposable anyButton;
        static bool? onSteamDeck;
        static Vector2 lastMouse;

        public static bool OnSteamDeck
        {
            get
            {
                if (onSteamDeck.HasValue) return onSteamDeck.Value;
                if (!SteamBootstrap.IsReady) return false; // asked again once Steam is up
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

        /// <summary>The scheme a device is drawn with.</summary>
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

        /// <summary>Switches to <paramref name="scheme"/> (tests, a settings override).</summary>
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
            // A pad already in hand and no keyboard (the Deck): start on the pad's glyphs.
            if (Gamepad.current != null && Keyboard.current == null) Use(SchemeOf(Gamepad.current));
        }

        // Sticks and the mouse are not buttons: a stick pushed well over, or the mouse moved a fair way, counts too.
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

using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace CarParty.Controls
{
    /// <summary>The F710's input report with its switch on D: report id, four stick bytes, then the hat and twelve buttons.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 8)]
    public struct LogitechF710State : IInputStateTypeInfo
    {
        public FourCC format => new FourCC('H', 'I', 'D');

        const string Axis = "normalize,normalizeMin=0,normalizeMax=1,normalizeZero=0.5";
        const string LowHalf = Axis + ",clamp=1,clampMin=0,clampMax=0.5,invert";
        const string HighHalf = Axis + ",clamp=1,clampMin=0.5,clampMax=1,invert=false";

        [FieldOffset(0)] public byte reportId;

        // The sticks' up is the low end.
        [InputControl(name = "leftStick", layout = "Stick", format = "VC2B")]
        [InputControl(name = "leftStick/x", offset = 0, format = "BYTE", defaultState = 128, parameters = Axis)]
        [InputControl(name = "leftStick/left", offset = 0, format = "BYTE", defaultState = 128, parameters = LowHalf)]
        [InputControl(name = "leftStick/right", offset = 0, format = "BYTE", defaultState = 128, parameters = HighHalf)]
        [InputControl(name = "leftStick/y", offset = 1, format = "BYTE", defaultState = 128, parameters = "invert," + Axis)]
        [InputControl(name = "leftStick/up", offset = 1, format = "BYTE", defaultState = 128, parameters = LowHalf)]
        [InputControl(name = "leftStick/down", offset = 1, format = "BYTE", defaultState = 128, parameters = HighHalf)]
        [FieldOffset(1)] public byte leftStickX;
        [FieldOffset(2)] public byte leftStickY;

        [InputControl(name = "rightStick", layout = "Stick", format = "VC2B")]
        [InputControl(name = "rightStick/x", offset = 0, format = "BYTE", defaultState = 128, parameters = Axis)]
        [InputControl(name = "rightStick/left", offset = 0, format = "BYTE", defaultState = 128, parameters = LowHalf)]
        [InputControl(name = "rightStick/right", offset = 0, format = "BYTE", defaultState = 128, parameters = HighHalf)]
        [InputControl(name = "rightStick/y", offset = 1, format = "BYTE", defaultState = 128, parameters = "invert," + Axis)]
        [InputControl(name = "rightStick/up", offset = 1, format = "BYTE", defaultState = 128, parameters = LowHalf)]
        [InputControl(name = "rightStick/down", offset = 1, format = "BYTE", defaultState = 128, parameters = HighHalf)]
        [FieldOffset(3)] public byte rightStickX;
        [FieldOffset(4)] public byte rightStickY;

        // Hat: 0 is up, clockwise to 7, 8 is let go.
        [InputControl(name = "dpad", format = "BIT", layout = "Dpad", bit = 0, sizeInBits = 4, defaultState = 8)]
        [InputControl(name = "dpad/up", format = "BIT", layout = "DiscreteButton", parameters = "minValue=7,maxValue=1,nullValue=8,wrapAtValue=7", bit = 0, sizeInBits = 4)]
        [InputControl(name = "dpad/right", format = "BIT", layout = "DiscreteButton", parameters = "minValue=1,maxValue=3", bit = 0, sizeInBits = 4)]
        [InputControl(name = "dpad/down", format = "BIT", layout = "DiscreteButton", parameters = "minValue=3,maxValue=5", bit = 0, sizeInBits = 4)]
        [InputControl(name = "dpad/left", format = "BIT", layout = "DiscreteButton", parameters = "minValue=5,maxValue=7", bit = 0, sizeInBits = 4)]
        [InputControl(name = "buttonWest", displayName = "X", bit = 4)]
        [InputControl(name = "buttonSouth", displayName = "A", bit = 5)]
        [InputControl(name = "buttonEast", displayName = "B", bit = 6)]
        [InputControl(name = "buttonNorth", displayName = "Y", bit = 7)]
        [FieldOffset(5)] public byte hatAndFace;

        // On D the triggers are plain buttons: all or nothing.
        [InputControl(name = "leftShoulder", bit = 0)]
        [InputControl(name = "rightShoulder", bit = 1)]
        [InputControl(name = "leftTrigger", format = "BIT", bit = 2, sizeInBits = 1)]
        [InputControl(name = "rightTrigger", format = "BIT", bit = 3, sizeInBits = 1)]
        [InputControl(name = "select", displayName = "Back", bit = 4)]
        [InputControl(name = "start", displayName = "Start", bit = 5)]
        [InputControl(name = "leftStickPress", bit = 6)]
        [InputControl(name = "rightStickPress", bit = 7)]
        [FieldOffset(6)] public byte buttons;

        [FieldOffset(7)] public byte vendor;
    }

    /// <summary>
    /// Logitech F710 with its switch on D. macOS does not take its X mode, and on D the Input System only knows it as a generic
    /// joystick, which no Gamepad binding hears; this layout makes it a <see cref="Gamepad"/>. It has no rumble on D.
    /// </summary>
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoad]
#endif
    [InputControlLayout(stateType = typeof(LogitechF710State), displayName = "Logitech F710")]
    public sealed class LogitechF710Gamepad : Gamepad
    {
        const int VendorId = 0x46d;
        const int ProductId = 0xc219;

        static LogitechF710Gamepad()
        {
            var ids = new InputDeviceMatcher()
                .WithInterface("HID")
                .WithCapability("vendorId", VendorId)
                .WithCapability("productId", ProductId);
            InputSystem.RegisterLayout<LogitechF710Gamepad>(matches: ids);
            // A pad plugged in before this ran already has a generated joystick layout: only a closer match than that one replaces it.
            InputSystem.RegisterLayoutMatcher<LogitechF710Gamepad>(ids
                .WithManufacturer("Logitech")
                .WithProduct("Logitech Cordless RumblePad 2")
                .WithCapability("usage", 5)
                .WithCapability("usagePage", 1));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            // runs the static constructor
        }
    }
}

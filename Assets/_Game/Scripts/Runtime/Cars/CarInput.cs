using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Cars
{
    public enum CarTurnSignal : byte { Off, Left, Right, Hazards }

    /// <summary>Compact driving input sent from the owning client to the host every network tick.</summary>
    public struct CarInputState : INetworkSerializeByMemcpy, IEquatable<CarInputState>
    {
        const float Scale = 100f;

        sbyte throttle;
        sbyte steer;
        byte flags;

        public float Throttle => throttle / Scale;
        public float Steer => steer / Scale;
        public bool Handbrake => (flags & 1) != 0;
        public bool Boost => (flags & 2) != 0;
        public bool Horn => (flags & 4) != 0;
        public bool Headlights => (flags & 8) != 0;
        public CarTurnSignal Signal => (CarTurnSignal)((flags >> 4) & 3);
        /// <summary>
        /// The exhaust shut (the Muffle key held, see <see cref="CarController.IsMuffled"/>). Read from the keys, the driver's
        /// wish; the owner sends whether the car really is muffled now (<see cref="WithMuffle"/>), which every machine hears.
        /// </summary>
        public bool Muffle => (flags & 64) != 0;
        public bool Burnout => (flags & 128) != 0;
        public CarInputState WithBurnout(bool burnout)
        {
            var state = this;
            state.flags = (byte)(burnout ? flags | 128 : flags & ~128);
            return state;
        }

        /// <summary>The same input with the exhaust shut or open.</summary>
        public CarInputState WithMuffle(bool muffle)
        {
            var state = this;
            state.flags = (byte)(muffle ? flags | 64 : flags & ~64);
            return state;
        }

        public CarInputState(float throttle, float steer, bool handbrake, bool boost)
            : this(throttle, steer, handbrake, boost, false, false, CarTurnSignal.Off) { }

        public CarInputState(float throttle, float steer, bool handbrake, bool boost,
            bool horn, bool headlights, CarTurnSignal signal)
        {
            this.throttle = (sbyte)Mathf.RoundToInt(Mathf.Clamp(throttle, -1f, 1f) * Scale);
            this.steer = (sbyte)Mathf.RoundToInt(Mathf.Clamp(steer, -1f, 1f) * Scale);
            flags = (byte)((handbrake ? 1 : 0) | (boost ? 2 : 0) | (horn ? 4 : 0)
                | (headlights ? 8 : 0) | ((int)signal << 4));
        }

        public bool Equals(CarInputState other) =>
            throttle == other.throttle && steer == other.steer && flags == other.flags;

        public override bool Equals(object obj) => obj is CarInputState other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(throttle, steer, flags);
    }

    /// <summary>
    /// Reads the local machine's controls (keyboard WASD/arrows and any gamepad all work at once), as the player bound
    /// them (<see cref="Controls.KeyBindings"/>: one shared copy of the actions, overrides applied, always enabled).
    /// Only enabled on the car owned by this client.
    /// </summary>
    public class CarInput : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;

        InputActionAsset instance;
        bool ownInstance; // the shared bindings missing: this car's own copy of its asset, as authored
        InputAction throttle;
        InputAction steer;
        InputAction handbrake;
        InputAction boost;
        InputAction ready;
        InputAction horn;
        InputAction headlightsAction;
        InputAction leftSignal;
        InputAction rightSignal;
        InputAction hazards;
        bool headlightsOn;
        CarTurnSignal signal;

        /// <summary>Set while a menu has the keyboard (typing a room name must not drive the car).</summary>
        public static bool Blocked { get; set; }

        public bool ReadyPressedThisFrame => !Blocked && ready != null && ready.WasPressedThisFrame();

        /// <summary>
        /// Back to start / last checkpoint: the Reset key (Backspace by default), or a tap of the gamepad's select button (held, select shows the
        /// match table instead: <see cref="Controls.PadInput"/>).
        /// </summary>
        public static bool ResetPressedThisFrame =>
            !Blocked && (Controls.KeyBindings.WasPressed("Reset") || Controls.PadInput.SelectTapped);

        void Awake()
        {
            instance = Controls.KeyBindings.Asset;
            if (!instance)
            {
                instance = Instantiate(actions);
                ownInstance = true;
            }
            throttle = instance.FindAction("Throttle", true);
            steer = instance.FindAction("Steer", true);
            handbrake = instance.FindAction("Handbrake", true);
            boost = instance.FindAction("Boost", true);
            ready = instance.FindAction("Ready", true);
            horn = instance.FindAction("Horn", true);
            headlightsAction = instance.FindAction("Headlights", true);
            leftSignal = instance.FindAction("LeftSignal", true);
            rightSignal = instance.FindAction("RightSignal", true);
            hazards = instance.FindAction("Hazards", true);
        }

        void OnEnable()
        {
            if (!ownInstance) return; // the shared bindings stay enabled; the hints read them already
            instance.Enable();
            UI.InputGlyphs.Register(instance);
        }

        void OnDisable()
        {
            if (ownInstance && instance) instance.Disable();
        }

        void OnDestroy()
        {
            if (ownInstance && instance) Destroy(instance);
        }

        public CarInputState ReadState()
        {
            if (!Blocked)
            {
                // The keys' press switches the lights; on the pad it is a tap of d-pad up (held, it opens the emote wheel).
                bool keyLights = headlightsAction.WasPressedThisFrame() && !(headlightsAction.activeControl?.device is Gamepad);
                if (keyLights || Controls.PadInput.UpTapped) headlightsOn = !headlightsOn;
                if (leftSignal.WasPressedThisFrame())
                    signal = signal == CarTurnSignal.Left ? CarTurnSignal.Off : CarTurnSignal.Left;
                if (rightSignal.WasPressedThisFrame())
                    signal = signal == CarTurnSignal.Right ? CarTurnSignal.Off : CarTurnSignal.Right;
                if (hazards.WasPressedThisFrame())
                    signal = signal == CarTurnSignal.Hazards ? CarTurnSignal.Off : CarTurnSignal.Hazards;
            }
            float gas = Controls.KeyBindings.PartValue(throttle, "positive");
            float brake = Controls.KeyBindings.PartValue(throttle, "negative");
            bool both = !Blocked && gas > .05f && brake > .05f;
            return new CarInputState(
                Blocked ? 0f : both ? gas : throttle.ReadValue<float>(),
                Blocked ? 0f : steer.ReadValue<float>(),
                !Blocked && handbrake.IsPressed(),
                !Blocked && boost.IsPressed(),
                !Blocked && horn.IsPressed(), headlightsOn, signal).WithMuffle(MuffleHeld).WithBurnout(both);
        }

        /// <summary>
        /// The Muffle key (left Ctrl by default; not Alt, which Windows keeps for Alt+Tab) or the gamepad's left stick
        /// pressed in: shut the exhaust while held (where a mode allows).
        /// </summary>
        static bool MuffleHeld => !Blocked && Controls.KeyBindings.IsPressed("Muffle");
    }
}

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
        /// <summary>Exhaust shut (Muffle key held); the owner sends it and every machine hears it</summary>
        public bool Muffle => (flags & 64) != 0;
        public bool Burnout => (flags & 128) != 0;
        public CarInputState WithBurnout(bool burnout)
        {
            var state = this;
            state.flags = (byte)(burnout ? flags | 128 : flags & ~128);
            return state;
        }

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

    /// <summary>Reads the local controls as bound (Controls.KeyBindings); only enabled on the car this client owns</summary>
    public class CarInput : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;

        InputActionAsset instance;
        bool ownInstance; // shared bindings missing: this car's own copy of the asset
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
        bool lampsDue, litByItself;
        CarTurnSignal signal;
        readonly Controls.PedalCurve gasPedal = new(false), brakePedal = new(true);
        bool pedalKeys = true;

        /// <summary>Set while a menu has the keyboard (typing a room name must not drive).</summary>
        public static bool Blocked { get; set; }

        public bool ReadyPressedThisFrame => !Blocked && ready != null && ready.WasPressedThisFrame();

        /// <summary>Back to start or last checkpoint: Reset key, or a tap of pad select (held shows the match table)</summary>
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
            if (!ownInstance) return; // shared bindings stay enabled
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
                // keys: a press toggles the lights; pad: a tap of d-pad up (held, it opens the emote wheel)
                bool keyLights = headlightsAction.WasPressedThisFrame() && !(headlightsAction.activeControl?.device is Gamepad);
                // a dark map turns them on once; the driver's own switch has the last word
                if (CarLightBudget.LampsDue != lampsDue)
                {
                    lampsDue = !lampsDue;
                    if (lampsDue && !headlightsOn) headlightsOn = litByItself = true;
                    else if (!lampsDue && litByItself) headlightsOn = litByItself = false;
                }
                if (keyLights || Controls.PadInput.UpTapped)
                {
                    headlightsOn = !headlightsOn;
                    litByItself = false;
                }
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
            float turn = Blocked ? 0f : steer.ReadValue<float>();
            if (steer.activeControl?.device is Gamepad) turn = Controls.PedalCurve.Stick(turn);
            // which device last worked the pedals: after a release nothing is active, and its curve still runs out
            if (throttle.activeControl != null) pedalKeys = throttle.activeControl.device is not Gamepad;
            if (Blocked)
            {
                gasPedal.Reset();
                brakePedal.Reset();
            }
            else
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                gas = gasPedal.Step(gas, pedalKeys, turn, dt);
                brake = brakePedal.Step(brake, pedalKeys, turn, dt);
            }
            return new CarInputState(
                Blocked ? 0f : both ? gas : Mathf.Clamp(gas - brake, -1f, 1f),
                turn,
                !Blocked && handbrake.IsPressed(),
                !Blocked && boost.IsPressed(),
                !Blocked && horn.IsPressed(), headlightsOn, signal).WithMuffle(MuffleHeld).WithBurnout(both);
        }

        // the Muffle key (left Ctrl, not Alt: Windows keeps it for Alt+Tab) or the pad's left stick pressed in
        static bool MuffleHeld => !Blocked && Controls.KeyBindings.IsPressed("Muffle");
    }
}

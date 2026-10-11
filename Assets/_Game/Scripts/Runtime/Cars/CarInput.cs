using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Cars
{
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

        public CarInputState(float throttle, float steer, bool handbrake, bool boost)
        {
            this.throttle = (sbyte)Mathf.RoundToInt(Mathf.Clamp(throttle, -1f, 1f) * Scale);
            this.steer = (sbyte)Mathf.RoundToInt(Mathf.Clamp(steer, -1f, 1f) * Scale);
            flags = (byte)((handbrake ? 1 : 0) | (boost ? 2 : 0));
        }

        public bool Equals(CarInputState other) =>
            throttle == other.throttle && steer == other.steer && flags == other.flags;

        public override bool Equals(object obj) => obj is CarInputState other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(throttle, steer, flags);
    }

    /// <summary>
    /// Reads the local machine's controls (keyboard WASD/arrows and any gamepad all work at once).
    /// Only enabled on the car owned by this client.
    /// </summary>
    public class CarInput : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;

        InputActionAsset instance;
        InputAction throttle;
        InputAction steer;
        InputAction handbrake;
        InputAction boost;
        InputAction ready;

        public bool ReadyPressedThisFrame => ready != null && ready.WasPressedThisFrame();

        void Awake()
        {
            instance = Instantiate(actions);
            throttle = instance.FindAction("Throttle", true);
            steer = instance.FindAction("Steer", true);
            handbrake = instance.FindAction("Handbrake", true);
            boost = instance.FindAction("Boost", true);
            ready = instance.FindAction("Ready", true);
        }

        void OnEnable() => instance.Enable();
        void OnDisable() => instance.Disable();
        void OnDestroy() => Destroy(instance);

        public CarInputState ReadState() => new(
            throttle.ReadValue<float>(),
            steer.ReadValue<float>(),
            handbrake.IsPressed(),
            boost.IsPressed());
    }
}

using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Cars
{
    /// <summary>Feeds the owning player's "Car" action map into the CarController.</summary>
    [RequireComponent(typeof(PlayerInput), typeof(CarController))]
    public class CarInput : MonoBehaviour
    {
        PlayerInput playerInput;
        CarController car;
        InputAction throttle;
        InputAction steer;
        InputAction handbrake;
        InputAction boost;

        void Awake()
        {
            playerInput = GetComponent<PlayerInput>();
            car = GetComponent<CarController>();
        }

        void Start()
        {
            // PlayerInput clones the actions asset per player, so resolve after it has enabled.
            var actions = playerInput.actions;
            throttle = actions.FindAction("Throttle", true);
            steer = actions.FindAction("Steer", true);
            handbrake = actions.FindAction("Handbrake", true);
            boost = actions.FindAction("Boost", true);
        }

        void Update()
        {
            if (throttle == null) return;
            car.SetInput(
                throttle.ReadValue<float>(),
                steer.ReadValue<float>(),
                handbrake.IsPressed(),
                boost.IsPressed());
        }
    }
}

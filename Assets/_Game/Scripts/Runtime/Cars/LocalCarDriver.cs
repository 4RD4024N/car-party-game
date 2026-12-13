using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Offline driving for playground and test scenes; respawns on fall or reset key.</summary>
    [RequireComponent(typeof(CarController), typeof(CarInput))]
    public class LocalCarDriver : MonoBehaviour
    {
        [SerializeField] float respawnHeight = -20f;

        CarController car;
        CarInput input;
        CarLights lights;
        Vector3 startPosition;
        Quaternion startRotation;

        void Awake()
        {
            car = GetComponent<CarController>();
            input = GetComponent<CarInput>();
            lights = GetComponent<CarLights>();
            startPosition = transform.position;
            startRotation = transform.rotation;
        }

        /// <summary>Where the reset key puts the car from now on.</summary>
        public void SetStart(Vector3 position, Quaternion rotation)
        {
            startPosition = position;
            startRotation = rotation;
        }

        void OnEnable() => input.enabled = true;
        void OnDisable() => input.enabled = false;

        void Update()
        {
            var state = input.ReadState();
            car.SetInput(state.Throttle, state.Steer, state.Handbrake, state.Boost, state.Burnout);
            if (!lights) lights = GetComponent<CarLights>();
            if (lights) lights.ApplyState(state);

            if (CarInput.ResetPressedThisFrame || transform.position.y < respawnHeight)
                car.Teleport(startPosition, startRotation);
        }
    }
}

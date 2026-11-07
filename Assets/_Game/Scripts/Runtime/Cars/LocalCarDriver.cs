using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Offline driving without networking (playground / test scenes): feeds local input straight
    /// into the car and respawns it when it falls or the reset key is pressed.
    /// </summary>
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

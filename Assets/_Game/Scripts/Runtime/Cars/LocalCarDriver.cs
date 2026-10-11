using UnityEngine;
using UnityEngine.InputSystem;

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
        [SerializeField] bool showHelp = true;

        CarController car;
        CarInput input;
        Vector3 startPosition;
        Quaternion startRotation;
        GUIStyle helpStyle;

        void Awake()
        {
            car = GetComponent<CarController>();
            input = GetComponent<CarInput>();
            startPosition = transform.position;
            startRotation = transform.rotation;
        }

        void OnEnable() => input.enabled = true;
        void OnDisable() => input.enabled = false;

        void Update()
        {
            var state = input.ReadState();
            car.SetInput(state.Throttle, state.Steer, state.Handbrake, state.Boost);

            bool resetPressed = !CarInput.Blocked &&
                                ((Keyboard.current != null && Keyboard.current.backspaceKey.wasPressedThisFrame) ||
                                 (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame));
            if (resetPressed || transform.position.y < respawnHeight)
                car.Teleport(startPosition, startRotation);
        }

        void OnGUI()
        {
            if (!showHelp) return;
            helpStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            const string help = "WASD / Oklar: Sür    Space: El freni    Shift: Boost    Backspace: Başa dön    Esc: Online menü";
            var rect = new Rect(20f, Screen.height - 40f, Screen.width - 40f, 30f);
            helpStyle.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), help, helpStyle);
            helpStyle.normal.textColor = Color.white;
            GUI.Label(rect, help, helpStyle);

            string speed = $"{Mathf.Abs(car.ForwardSpeed) * 3.6f:0} km/s   Boost {car.BoostNormalized * 100f:0}%";
            GUI.Label(new Rect(20f, Screen.height - 70f, 400f, 30f), speed, helpStyle);
        }
    }
}

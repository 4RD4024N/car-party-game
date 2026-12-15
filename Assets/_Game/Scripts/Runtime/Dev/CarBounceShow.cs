using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Dev
{
    /// <summary>
    /// For marketing shots, editor and dev builds: F7 makes every car on this screen bob to the beat like rubber (bots and
    /// other players too), F7 again stops; PageUp and PageDown change the tempo. Looks only and not networked: just the
    /// body model (its wheels are in it) is moved and scaled, after CarController has placed it for the frame.
    /// </summary>
    [DefaultExecutionOrder(-100)] // Update before CarController's, LateUpdate before what reads the body there
    public class CarBounceShow : MonoBehaviour
    {
        const float FadeSeconds = 0.2f;

        [SerializeField, Range(60f, 200f)] float beatsPerMinute = 132f;
        [SerializeField, Range(0f, 0.6f), Tooltip("Share of its height the car loses at the bottom; it widens as it flattens.")] float squash = 0.28f;
        [SerializeField, Range(0f, 0.6f), Tooltip("Share of its height the car gains at the top.")] float stretch = 0.16f;
        [SerializeField, Range(0f, 1f), Tooltip("m the tyres leave the ground at the top; 0 keeps them down.")] float lift = 0.12f;

        [SerializeField, Range(0.1f, 5f), Tooltip("How long it lingers at the top and bottom, with a quicker snap between; 0.1 is a plain sine.")] float hold = 2f;

        // bodies scaled last frame, and their own scale
        readonly Dictionary<Transform, Vector3> scaled = new();
        bool on;
        float strength, beat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (!Debug.isDebugBuild || Application.isBatchMode) return;
            var go = new GameObject("CarBounceShow");
            DontDestroyOnLoad(go);
            go.AddComponent<CarBounceShow>();
        }

        void Update()
        {
            // before CarController places the wheels inside the body; paused it doesn't, and the pose stays
            if (Time.deltaTime > 0f) Restore();
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.f7Key.wasPressedThisFrame)
            {
                on = !on;
                if (on && strength <= 0f) beat = 0f;
            }
            if (!on) return;
            float step = (keys.pageUpKey.wasPressedThisFrame ? 1f : 0f) - (keys.pageDownKey.wasPressedThisFrame ? 1f : 0f);
            if (step == 0f) return;
            beatsPerMinute = Mathf.Clamp(beatsPerMinute + step, 60f, 200f);
            Debug.Log($"Car bounce: {beatsPerMinute:0} BPM");
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            strength = Mathf.MoveTowards(strength, on ? 1f : 0f, dt / FadeSeconds);
            if (strength <= 0f) return;
            beat = Mathf.Repeat(beat + dt * beatsPerMinute / 60f, 1f);

            // 0 at the bottom of the beat, 1 at the top
            float wave = -Mathf.Cos(beat * 2f * Mathf.PI);
            float rise = 0.5f + 0.5f * (float)(System.Math.Tanh(hold * wave) / System.Math.Tanh(hold));
            float tall = 1f + Mathf.Lerp(-squash, stretch, rise) * strength;
            float off = lift * Mathf.SmoothStep(0f, 1f, rise * 2f - 1f) * strength;
            foreach (var car in CarController.All)
                if (car) Pose(car, tall, off);
        }

        void OnDisable() => Restore();

        void Restore()
        {
            foreach (var pair in scaled)
                if (pair.Key) pair.Key.localScale = pair.Value;
            scaled.Clear();
        }

        void Pose(CarController car, float tall, float off)
        {
            var body = car.transform.Find("Body");
            if (!body) return;
            float wide = 1f / Mathf.Sqrt(tall); // keeps the volume
            Vector3 up = car.transform.up, origin = car.transform.position;

            // squashed against the bottom of its tyres, so they neither sink nor float
            float ground = float.MaxValue;
            foreach (var wheel in car.Wheels)
                if (wheel.visual)
                    ground = Mathf.Min(ground, Vector3.Dot(wheel.visual.position - origin, up)
                                               - (wheel.visualRadius > 0.05f ? wheel.visualRadius : car.WheelRadius));
            if (ground == float.MaxValue) ground = 0f;
            Vector3 foot = origin + up * ground;
            Vector3 from = body.position - foot;
            Vector3 height = Vector3.Project(from, up);

            // the model may be imported turned: scale whichever of its own axes points up
            Vector3 axis = body.InverseTransformDirection(up);
            axis = new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z));
            int upAxis = axis.x > axis.y && axis.x > axis.z ? 0 : axis.y >= axis.z ? 1 : 2;
            Vector3 factor = Vector3.one * wide;
            factor[upAxis] = tall;

            scaled[body] = body.localScale;
            body.localScale = Vector3.Scale(body.localScale, factor);
            body.position = foot + height * tall + (from - height) * wide + up * off;
        }
    }
}

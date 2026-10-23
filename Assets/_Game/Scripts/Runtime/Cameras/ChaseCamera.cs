using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Cameras
{
    public enum CarCameraMode { Follow, Far, Fixed, Hood, Overview }

    /// <summary>Local camera controls and automatic spectating, using replicated in-world state.</summary>
    [RequireComponent(typeof(Camera))]
    public class ChaseCamera : MonoBehaviour
    {
        static readonly int ModeCount = System.Enum.GetValues(typeof(CarCameraMode)).Length;

        [SerializeField] Transform target;
        [SerializeField] float distance = 9f;
        [SerializeField] float height = 4f;
        [SerializeField] float lookHeight = 1f;
        [SerializeField] float positionSmoothTime = 0.25f;
        [SerializeField] float headingSharpness = 2.5f;
        [SerializeField] bool followLocalPlayer = true;
        [Header("Mouse look")]
        [SerializeField] CameraLook mouseLook = new();
        [Header("Driving feedback")]
        [SerializeField] DrivingCameraMotion motion = new();

        Vector3 velocity, heading, smoothedPosition;
        Vector3 cameraUp = Vector3.up;
        Camera lens;
        CarController targetCar;
        float overviewFov, headingVelocity;
        Vector3 previousTargetPosition;
        Vector3 focusVelocity, smoothedFocus;
        float clearDistance = float.MaxValue, clearVelocity;
        bool looking;
        /// <summary>B or the gamepad's right stick pressed in, held: the view turned round to what is behind.</summary>
        bool lookingBack;
        CursorLockMode savedLock;
        bool savedVisible;
        NetworkPlayer spectatedPlayer;
        Transform offlineTarget;

        public Transform Target
        {
            get => target;
            set { target = value; offlineTarget = value; if (target) Snap(); }
        }
        public CarCameraMode Mode { get; private set; }
        public bool IsSpectating { get; private set; }
        public NetworkPlayer SpectatedPlayer => IsSpectating ? spectatedPlayer : null;
        public bool InputBlocked { get; set; }
        public Vector2 LookAngles => new Vector2(mouseLook.Pitch, mouseLook.Yaw);
        public Vector3 LastFocus { get; private set; }
        /// <summary>The current mode places the camera itself (see <see cref="Modes.GameMode.CameraPose"/>); C does nothing.</summary>
        public bool ModeOverride { get; private set; }
        public string ModeName => Mode switch
        {
            CarCameraMode.Far => "Uzak takip",
            CarCameraMode.Fixed => "Sabit takip",
            CarCameraMode.Hood => "Kaput",
            CarCameraMode.Overview => "Arena",
            _ => "Takip",
        };

        void Awake()
        {
            lens = GetComponent<Camera>();
            overviewFov = lens.fieldOfView;
            offlineTarget = target;
            if (!GetComponent<SharedCamera>()) gameObject.AddComponent<SharedCamera>();
            if (!GetComponent<SlipstreamStreaks>()) gameObject.AddComponent<SlipstreamStreaks>();
        }

        void Start() { if (target) Snap(); }
        void OnDisable()
        {
            ReleaseMouse();
            if (lens) lens.fieldOfView = overviewFov;
        }
        void OnApplicationFocus(bool focused) { if (!focused) ReleaseMouse(); }

        void LateUpdate()
        {
            ResolveTarget();
            ReadControls();
            if (ApplyModeCamera()) return;
            if (!target) return; // With no survivors, hold the last view until the next round.
            float dt = Time.deltaTime;
            // Respawns and arena teleports must not create a huge spring or collision kick.
            float expectedTravel = targetCar ? targetCar.Velocity.magnitude * dt : 0f;
            if (Vector3.Distance(previousTargetPosition, target.position) > Mathf.Max(15f, expectedTravel * 3f)) Snap();
            previousTargetPosition = target.position;
            StepCameraUp(dt);
            LastFocus = target.position + cameraUp * lookHeight;
            Vector3 forward = FlatForward();
            if (targetCar)
                motion.Step(targetCar.Velocity, Quaternion.LookRotation(forward, cameraUp), targetCar.Throttle, targetCar.Handbrake, dt);
            lens.fieldOfView = Mode == CarCameraMode.Overview ? overviewFov
                : Mode == CarCameraMode.Fixed ? motion.RestFov
                : motion.Fov;
            if (Mode == CarCameraMode.Overview) return;
            smoothedFocus = Vector3.SmoothDamp(smoothedFocus, LastFocus, ref focusVelocity, 0.08f);

            heading = Vector3.ProjectOnPlane(heading, cameraUp);
            if (heading.sqrMagnitude < 0.001f) heading = forward;
            else heading.Normalize();
            float signedAngle = Vector3.SignedAngle(heading, forward, cameraUp);
            float stepAngle = Mathf.SmoothDampAngle(0f, signedAngle, ref headingVelocity,
                1f / Mathf.Max(0.1f, headingSharpness), Mathf.Infinity, dt);
            heading = (Quaternion.AngleAxis(stepAngle, cameraUp) * heading).normalized;
            if (Mode == CarCameraMode.Hood)
            {
                // Stay ahead of the cabin; follow the stunt surface's up on loops and walls.
                transform.position = target.position + forward * (1.8f - Mathf.Clamp(motion.Pushback * 0.06f, -0.06f, 0.12f)) + cameraUp * 1.35f;
                Vector3 look = Vector3.Slerp(heading, forward, 0.8f);
                transform.rotation = Quaternion.LookRotation(lookingBack ? -look : look, cameraUp);
                smoothedPosition = transform.position;
                velocity = Vector3.zero;
            }
            else if (Mode == CarCameraMode.Fixed)
            {
                // Rigidly behind the car: no positional lag, pushback or FOV widening, so speed never pulls it away.
                smoothedFocus = LastFocus;
                smoothedPosition = DesiredPosition();
                focusVelocity = velocity = Vector3.zero;
                transform.position = LastFocus + Unblocked(LastFocus, OrbitOffset(smoothedPosition - LastFocus), dt);
                transform.LookAt(LastFocus, cameraUp);
            }
            else
            {
                smoothedPosition = Vector3.SmoothDamp(smoothedPosition, DesiredPosition(), ref velocity, positionSmoothTime);
                // Smooth only the car-following motion; mouse orbit applies immediately.
                transform.position = smoothedFocus + Unblocked(smoothedFocus, OrbitOffset(smoothedPosition - smoothedFocus), dt);
                transform.LookAt(smoothedFocus, cameraUp);
            }
            Vector3 feedback = motion.Kick + motion.Vibration(Time.time);
            float feedbackScale = Mode == CarCameraMode.Hood || Mode == CarCameraMode.Fixed ? 0.35f : 1f;
            transform.position += transform.rotation * (feedback * feedbackScale) + CameraShake.Offset * (feedbackScale * 0.45f);
            transform.rotation *= Quaternion.Euler(-motion.Kick.z * 3f * feedbackScale, 0f, -motion.Kick.x * 3f * feedbackScale);
        }

        bool wasOverridden;

        /// <summary>The mode's own camera (the labyrinth's fixed top-down view), while its round runs.</summary>
        bool ApplyModeCamera()
        {
            var gm = GameManager.Instance;
            ModeOverride = false;
            // A staged shot (the podium) comes before anything else.
            if (CameraDirector.Active)
            {
                transform.SetPositionAndRotation(CameraDirector.Position + CameraShake.Offset * 0.3f, CameraDirector.Rotation);
                lens.fieldOfView = CameraDirector.FieldOfView;
                wasOverridden = true;
                return true;
            }
            if (target && gm && gm.IsSpawned && gm.State is GameState.Countdown or GameState.Playing && gm.Mode
                && gm.Mode.CameraPose(target, out Vector3 position, out Quaternion rotation, out float fov))
            {
                ModeOverride = true;
                transform.SetPositionAndRotation(position + CameraShake.Offset * 0.3f, rotation);
                lens.fieldOfView = fov;
                wasOverridden = true;
                return true;
            }
            if (wasOverridden)
            {
                wasOverridden = false;
                if (target) Snap();
            }
            return false;
        }

        void ResolveTarget()
        {
            if (!followLocalPlayer) return;
            var local = NetworkPlayer.Local;
            var gm = GameManager.Instance;
            IsSpectating = local && !local.IsInWorld && gm && gm.IsSpawned && gm.State != GameState.Lobby;
            Transform next;
            if (IsSpectating)
            {
                if (!CanSpectate(spectatedPlayer)) spectatedPlayer = FindSpectatorTarget(1);
                next = spectatedPlayer ? spectatedPlayer.transform : null;
            }
            else
            {
                spectatedPlayer = null;
                next = local ? local.transform : offlineTarget && offlineTarget.gameObject.activeInHierarchy ? offlineTarget : null;
            }
            if (target == next) return;
            target = next;
            mouseLook.Reset();
            if (target) Snap();
        }

        bool CanSpectate(NetworkPlayer player) => player && player.IsSpawned && player != NetworkPlayer.Local && player.IsInWorld;

        NetworkPlayer FindSpectatorTarget(int direction)
        {
            var players = NetworkPlayer.All;
            int current = -1;
            for (int i = 0; i < players.Count; i++)
                if (players[i] == spectatedPlayer) { current = i; break; }
            if (current < 0) current = direction > 0 ? -1 : 0;
            for (int step = 1; step <= players.Count; step++)
            {
                int index = (current + direction * step + players.Count) % players.Count;
                if (CanSpectate(players[index])) return players[index];
            }
            return null;
        }

        public void CycleSpectator(int direction)
        {
            if (!IsSpectating || direction == 0) return;
            spectatedPlayer = FindSpectatorTarget(direction > 0 ? 1 : -1);
            target = spectatedPlayer ? spectatedPlayer.transform : null;
            mouseLook.Reset();
            if (target) Snap();
        }

        public void SetMode(CarCameraMode mode)
        {
            Mode = mode;
            mouseLook.Reset();
            if (target) Snap();
        }

        void ReadControls()
        {
            lookingBack = false;
            if (InputBlocked || CarInput.Blocked || !Application.isFocused)
            {
                ReleaseMouse();
                return;
            }
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.cKey.wasPressedThisFrame && !ModeOverride) SetMode((CarCameraMode)(((int)Mode + 1) % ModeCount));
                if (keyboard.qKey.wasPressedThisFrame) CycleSpectator(-1);
                if (keyboard.eKey.wasPressedThisFrame) CycleSpectator(1);
                lookingBack = keyboard.bKey.isPressed;
            }
            if (Gamepad.current != null && Gamepad.current.rightStickButton.isPressed) lookingBack = true;
            if (ModeOverride) lookingBack = false;
            var mouse = Mouse.current;
            if (!target || mouse == null)
            {
                ReleaseMouse();
                mouseLook.Step(Vector2.zero, Time.unscaledDeltaTime);
                return;
            }
            if (!looking)
            {
                savedLock = Cursor.lockState;
                savedVisible = Cursor.visible;
                looking = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                return; // Ignore any cursor warp when entering gameplay.
            }
            // The hood view looks where the car points; the mouse does not turn it (nor a mode's fixed camera).
            if (Mode == CarCameraMode.Hood || ModeOverride) mouseLook.Reset();
            else mouseLook.Step(mouse.delta.ReadValue(), Time.unscaledDeltaTime);
        }

        void ReleaseMouse()
        {
            if (!looking) return;
            looking = false;
            Cursor.lockState = savedLock;
            Cursor.visible = savedVisible;
        }

        void Snap()
        {
            targetCar = target.GetComponent<CarController>();
            cameraUp = TargetUp();
            heading = FlatForward();
            motion.Reset(targetCar ? targetCar.Velocity : Vector3.zero, Quaternion.LookRotation(heading, cameraUp));
            headingVelocity = 0f;
            previousTargetPosition = target.position;
            focusVelocity = velocity = Vector3.zero;
            clearDistance = float.MaxValue;
            clearVelocity = 0f;
            LastFocus = target.position + cameraUp * lookHeight;
            smoothedFocus = LastFocus;
            smoothedPosition = DesiredPosition();
            transform.position = smoothedFocus + OrbitOffset(smoothedPosition - smoothedFocus);
            transform.LookAt(LastFocus, cameraUp);
        }

        void StepCameraUp(float dt)
        {
            Vector3 desiredUp = TargetUp();
            if (Vector3.Dot(cameraUp, desiredUp) < -0.99f && target)
                cameraUp = (cameraUp + target.right * 0.1f).normalized;
            Vector3 nextUp = Vector3.Slerp(cameraUp, desiredUp, 1f - Mathf.Exp(-8f * dt)).normalized;
            heading = Quaternion.FromToRotation(cameraUp, nextUp) * heading;
            cameraUp = nextUp;
        }

        Vector3 TargetUp()
        {
            if (StuntSurface.Count == 0 || !target) return Vector3.up;
            if (targetCar && targetCar.OnStuntSurface) return target.up;
            if (Physics.Raycast(target.position + target.up * 0.5f, -target.up, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<StuntSurface>())
                return target.up;
            return Vector3.up;
        }

        Vector3 FlatForward()
        {
            Vector3 forward = Vector3.ProjectOnPlane(target.forward, cameraUp);
            if (forward.sqrMagnitude > 0.01f) return forward.normalized;
            Vector3 fallback = Vector3.ProjectOnPlane(heading, cameraUp);
            return fallback.sqrMagnitude > 0.001f ? fallback.normalized : Vector3.forward;
        }

        Vector3 DesiredPosition()
        {
            // Far sits higher as well as further back, so it reads as a different view, not a zoomed-out Follow.
            float back = Mode == CarCameraMode.Far ? distance * 1.8f : distance;
            float up = Mode == CarCameraMode.Far ? height * 2.3f : height;
            float pushback = Mode == CarCameraMode.Fixed ? 0f : motion.Pushback;
            return LastFocus - heading * (back + pushback) + cameraUp * (up - lookHeight);
        }

        /// <summary>
        /// The camera offset, shortened when a wall, a building or the hillside is in the way. It moves in at once
        /// (never a frame inside a wall) and eases back out, so passing a lamp post does not make it pump.
        /// </summary>
        Vector3 Unblocked(Vector3 focus, Vector3 offset, float dt)
        {
            float wanted = offset.magnitude;
            if (wanted < 0.01f) return offset;
            float clear = CameraOcclusion.ClearDistance(focus, offset / wanted, wanted);
            if (clear < wanted - 0.01f && clear < clearDistance)
            {
                clearDistance = clear;
                clearVelocity = 0f;
            }
            else if (clearDistance < wanted)
            {
                clearDistance = Mathf.SmoothDamp(clearDistance, clear, ref clearVelocity, 0.35f, Mathf.Infinity, dt);
                // Back out in the open: follow the wanted distance freely again (no lag when it changes with speed).
                if (clearDistance >= wanted - 0.05f) clearDistance = float.MaxValue;
            }
            else
            {
                clearDistance = float.MaxValue;
            }
            return clearDistance < wanted ? offset * (clearDistance / wanted) : offset;
        }

        Vector3 OrbitOffset(Vector3 offset)
        {
            offset = Quaternion.AngleAxis(mouseLook.Yaw + (lookingBack ? 180f : 0f), cameraUp) * offset;
            Vector3 right = Vector3.Cross(cameraUp, -offset).normalized;
            offset = Quaternion.AngleAxis(mouseLook.Pitch, right) * offset;
            return offset;
        }
    }
}

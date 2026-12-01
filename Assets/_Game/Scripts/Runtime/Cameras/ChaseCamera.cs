using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Cameras
{
    public enum CarCameraMode { Hood, Close, Follow, Far, Overview }

    /// <summary>Local camera controls and automatic spectating, using replicated in-world state.</summary>
    [RequireComponent(typeof(Camera))]
    public class ChaseCamera : MonoBehaviour
    {
        static readonly int ModeCount = System.Enum.GetValues(typeof(CarCameraMode)).Length;

        [SerializeField] Transform target;
        [SerializeField] float distance = 9f;
        [SerializeField] float height = 4f;
        [SerializeField] float lookHeight = 1f;
        [SerializeField] float positionSmoothTime = 0.095f;
        [SerializeField] float headingSharpness = 2.5f;
        [SerializeField] float modeTransitionTime = 0.42f;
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
        LaunchFeedback cameraLaunch;
        float launchSpin, launchSpinVelocity;
        float launchPullback, launchPullbackVelocity, launchTugPhase, lastRawKick;
        bool launchActive;
        /// <summary>B or the gamepad's right stick pressed in, held: the view turned round to what is behind.</summary>
        bool lookingBack;
        CursorLockMode savedLock;
        bool savedVisible;
        NetworkPlayer spectatedPlayer;
        Transform offlineTarget;
        Vector3 transitionFromOffset;
        Quaternion transitionFromRotation = Quaternion.identity;
        float transitionFromFov = 60f;
        float transitionProgress = 1f;

        public Transform Target
        {
            get => target;
            set { target = value; offlineTarget = value; if (target) Snap(); }
        }
        public CarCameraMode Mode { get; private set; } = CarCameraMode.Follow;
        public bool IsTransitioning => transitionProgress < 1f;
        public bool IsSpectating { get; private set; }
        public NetworkPlayer SpectatedPlayer => IsSpectating ? spectatedPlayer : null;
        public bool InputBlocked { get; set; }
        public Vector2 LookAngles => new Vector2(mouseLook.Pitch, mouseLook.Yaw);
        public Vector3 LastFocus { get; private set; }
        /// <summary>The current mode places the camera itself (see <see cref="Modes.GameMode.CameraPose"/>); C does nothing.</summary>
        public bool ModeOverride { get; private set; }
        public string ModeName => Mode switch
        {
            CarCameraMode.Hood => Localization.Loc.T("ui.camera.hood"),
            CarCameraMode.Close => Localization.Loc.T("ui.camera.close"),
            CarCameraMode.Far => Localization.Loc.T("ui.camera.far"),
            CarCameraMode.Overview => Localization.Loc.T("ui.camera.cinematic"),
            _ => Localization.Loc.T("ui.camera.follow"),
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
            LastFocus = target.position + cameraUp * FocusHeight();
            Vector3 forward = FlatForward();
            if (targetCar)
            {
                float cameraTopSpeed = targetCar.TopSpeed * (targetCar.Sim != null ? 1.48f : 1f);
                motion.Step(targetCar.Velocity, Quaternion.LookRotation(forward, cameraUp), targetCar.Throttle, targetCar.Handbrake, dt, cameraTopSpeed);
            }
            if (Mode == CarCameraMode.Overview)
            {
                lens.fieldOfView = overviewFov;
                return;
            }
            float followSmoothTime = Mode == CarCameraMode.Close ? 0.06f : 0.075f;
            smoothedFocus = Vector3.SmoothDamp(smoothedFocus, LastFocus, ref focusVelocity, followSmoothTime);

            heading = Vector3.ProjectOnPlane(heading, cameraUp);
            if (heading.sqrMagnitude < 0.001f) heading = forward;
            else heading.Normalize();
            float signedAngle = Vector3.SignedAngle(heading, forward, cameraUp);
            float sharpness = Mode == CarCameraMode.Close ? headingSharpness * 1.35f : headingSharpness;
            float stepAngle = Mathf.SmoothDampAngle(0f, signedAngle, ref headingVelocity,
                1f / Mathf.Max(0.1f, sharpness), Mathf.Infinity, dt);
            heading = (Quaternion.AngleAxis(stepAngle, cameraUp) * heading).normalized;
            var rawLaunch = targetCar ? targetCar.LaunchMotion : default;
            cameraLaunch = LaunchFeedback.Lerp(cameraLaunch, rawLaunch, 1f - Mathf.Exp(-dt / .10f));
            if (rawLaunch.preload > .05f || rawLaunch.kick > .05f) launchActive = true;
            float rawSpin = 0f;
            if (launchActive && targetCar)
            {
                float rearSlip = targetCar.Sim != null ? targetCar.Sim.RearLaunchSlip : 0f;
                float speedFade = Mathf.InverseLerp(18f, 3f, Mathf.Abs(targetCar.ForwardSpeed));
                float tireSpin = targetCar.Throttle > .1f ? targetCar.BurnoutIntensity : 0f;
                rawSpin = Mathf.Max(cameraLaunch.kick, Mathf.Max(rearSlip * .85f, tireSpin * .8f) * speedFade);
                if (rawSpin < .02f && rawLaunch.preload < .02f) launchActive = false;
            }
            else launchActive = false;
            launchSpin = Mathf.SmoothDamp(launchSpin, rawSpin, ref launchSpinVelocity, rawSpin > launchSpin ? .08f : .55f, Mathf.Infinity, dt);
            float targetPullback = rawLaunch.preload > .05f
                ? -.06f * rawLaunch.preload
                : launchActive ? Mathf.Clamp01(cameraLaunch.kick * .85f + rawSpin * .65f) * .16f : 0f;
            launchPullback = Mathf.SmoothDamp(launchPullback, targetPullback, ref launchPullbackVelocity,
                targetPullback > launchPullback ? .16f : .40f, Mathf.Infinity, dt);
            lastRawKick = rawLaunch.kick;
            lens.fieldOfView = Mathf.Lerp(motion.RestFov, motion.Fov, 0.55f) + Mathf.Max(0f, launchPullback) * 1.2f
                               + DrivingCameraMotion.PulseFov;

            float feedbackScale = Mode == CarCameraMode.Hood ? .35f : 1f;
            float shakeSetting = GraphicsOptions.Shake.Value;
            float launchScale = feedbackScale * shakeSetting;
            Vector3 launchTravel = Quaternion.LookRotation(forward, cameraUp)
                * (cameraLaunch.CameraTravel + cameraLaunch.CameraSwayOffset(Time.time, launchSpin)) * launchScale;
            if (Mode == CarCameraMode.Hood)
            {
                HoodPose(forward, launchTravel, out Vector3 hoodPos, out Quaternion hoodRot);
                transform.SetPositionAndRotation(hoodPos, hoodRot);
                smoothedPosition = transform.position;
                velocity = Vector3.zero;
            }
            else
            {
                Vector3 desiredPos = DesiredPosition();
                smoothedPosition = Vector3.SmoothDamp(smoothedPosition, desiredPos, ref velocity, followSmoothTime);
                Vector3 followOffset = smoothedPosition - smoothedFocus;
                float launchBack = Mode == CarCameraMode.Close ? launchPullback * 0.80f : launchPullback;
                float launchDown = Mathf.Max(0f, launchPullback) * 0.08f;
                Vector3 launchOffset = -heading * launchBack - cameraUp * launchDown;
                // Smooth only the car-following motion; mouse orbit and launch offset apply immediately.
                transform.position = smoothedFocus + Unblocked(smoothedFocus, OrbitOffset(followOffset + launchOffset) + launchTravel, dt);
                transform.LookAt(smoothedFocus, cameraUp);
            }
            float vibScale = 0.45f + 0.35f * motion.TopSpeedRatio;
            Vector3 feedback = motion.Kick + (motion.Vibration(Time.time) * vibScale + motion.SwayOffset(Time.time) + motion.BrakeSwayOffset(Time.time)) * shakeSetting;
            Vector3 tiltAngles = (cameraLaunch.CameraTilt + cameraLaunch.CameraSwayAngles(Time.time, launchSpin)) * launchScale
                + (motion.SwayAngles(Time.time) + motion.BrakeSwayAngles(Time.time)) * (feedbackScale * shakeSetting)
                + new Vector3(-Mathf.Max(0f, launchPullback) * 0.65f * feedbackScale, 0f, 0f);
            transform.rotation *= Quaternion.Euler(tiltAngles);
            transform.position += transform.rotation * (feedback * feedbackScale) + CameraShake.Offset * (feedbackScale * 0.45f);
            transform.rotation *= Quaternion.Euler(-motion.Kick.z * 3f * feedbackScale, 0f, -motion.Kick.x * 3f * feedbackScale)
                                  * Quaternion.Euler(CameraShake.Tilt * feedbackScale);
            // The landing dip: sunk with the car and nodding down with it (the screen-shake setting scales it).
            float dip = DrivingCameraMotion.LandDip * feedbackScale * shakeSetting;
            if (dip != 0f)
            {
                transform.position -= cameraUp * dip;
                transform.rotation *= Quaternion.Euler(dip * 9f, 0f, 0f);
            }
            ApplyModeTransition(dt);
        }

        internal void ApplyModeTransition(float dt)
        {
            if (transitionProgress >= 1f || !target) return;
            float duration = Mathf.Max(0.01f, modeTransitionTime);
            transitionProgress = Mathf.MoveTowards(transitionProgress, 1f, Mathf.Max(0f, dt) / duration);
            float t = Mathf.SmoothStep(0f, 1f, transitionProgress);
            Quaternion basis = TransitionBasis();
            Vector3 fromPos = target.position + basis * transitionFromOffset;
            Quaternion fromRot = basis * transitionFromRotation;
            transform.SetPositionAndRotation(
                Vector3.Lerp(fromPos, transform.position, t),
                Quaternion.Slerp(fromRot, transform.rotation, t));
            if (lens) lens.fieldOfView = Mathf.Lerp(transitionFromFov, lens.fieldOfView, t);
        }

        Quaternion TransitionBasis()
        {
            Vector3 up = TargetUp();
            Vector3 forward = Vector3.ProjectOnPlane(target.forward, up);
            if (forward.sqrMagnitude < 0.001f) forward = FlatForward();
            else forward.Normalize();
            return Quaternion.LookRotation(forward, up);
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
                transform.SetPositionAndRotation(CameraDirector.Position + CameraShake.Offset * 0.3f, CameraDirector.Rotation * Quaternion.Euler(CameraShake.Tilt * 0.3f));
                lens.fieldOfView = CameraDirector.FieldOfView;
                wasOverridden = true;
                return true;
            }
            // Out of the round and flying: the drone's view.
            var drone = CarParty.Modes.ChaosDrone.Instance;
            if (drone && drone.Flying)
            {
                ModeOverride = true;
                transform.SetPositionAndRotation(drone.CameraPosition + CameraShake.Offset * 0.3f, drone.CameraRotation * Quaternion.Euler(CameraShake.Tilt * 0.3f));
                lens.fieldOfView = drone.CameraFieldOfView;
                wasOverridden = true;
                return true;
            }
            if (target && gm && gm.IsSpawned && gm.State is GameState.Countdown or GameState.Playing && gm.Mode
                && gm.Mode.CameraPose(target, out Vector3 position, out Quaternion rotation, out float fov))
            {
                ModeOverride = true;
                transform.SetPositionAndRotation(position + CameraShake.Offset * 0.3f, rotation * Quaternion.Euler(CameraShake.Tilt * 0.3f));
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
            bool modeChanged = mode != Mode;
            if (modeChanged && target && modeTransitionTime > 0.001f)
            {
                Quaternion invBasis = Quaternion.Inverse(TransitionBasis());
                transitionFromOffset = invBasis * (transform.position - target.position);
                transitionFromRotation = invBasis * transform.rotation;
                transitionFromFov = lens ? lens.fieldOfView : overviewFov;
                transitionProgress = 0f;
            }
            Mode = mode;
            mouseLook.Reset();
            if (target)
            {
                Snap(!modeChanged);
                if (modeChanged && modeTransitionTime > 0.001f) ApplyModeTransition(0f);
            }
        }

        /// <summary>Finishes any active camera mode transition immediately.</summary>
        public void CompleteTransition()
        {
            transitionProgress = 1f;
            if (target) Snap(true);
        }

        /// <summary>Advances the active camera mode transition by <paramref name="dt"/> seconds.</summary>
        public void StepTransition(float dt)
        {
            if (!target) return;
            Snap(false);
            if (Mode == CarCameraMode.Overview && TryGetComponent(out SharedCamera shared))
                shared.StepView();
            else
                ApplyModeTransition(dt);
        }

        void ReadControls()
        {
            lookingBack = false;
            if (InputBlocked || CarInput.Blocked || !Application.isFocused || ResultsUp)
            {
                ReleaseMouse();
                if (ResultsUp && Application.isFocused)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                return;
            }
            // The keys as the player bound them (C, Q / E, B by default: Controls.KeyBindings).
            if (Controls.KeyBindings.WasPressed("Camera") && !ModeOverride) SetMode((CarCameraMode)(((int)Mode + 1) % ModeCount));
            if (Controls.KeyBindings.WasPressed("SpectatePrev")) CycleSpectator(-1);
            if (Controls.KeyBindings.WasPressed("SpectateNext")) CycleSpectator(1);
            lookingBack = Controls.KeyBindings.IsPressed("LookBack");
            // The pad (G-02): R3 changes the camera; RB held looks back while driving; watching, LB / RB go through
            // the cars still in.
            var pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.rightStickButton.wasPressedThisFrame && !ModeOverride) SetMode((CarCameraMode)(((int)Mode + 1) % ModeCount));
                if (IsSpectating)
                {
                    if (pad.leftShoulder.wasPressedThisFrame) CycleSpectator(-1);
                    if (pad.rightShoulder.wasPressedThisFrame) CycleSpectator(1);
                }
                else if (pad.rightShoulder.isPressed) lookingBack = true;
            }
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

        // The match's results are up: the mouse is free for their buttons (back to the room, leave) without Esc; the
        // next look after them (the room, a new match) takes it back.
        static bool ResultsUp
        {
            get
            {
                var gm = GameManager.Instance;
                return gm && gm.IsSpawned && gm.State == GameState.MatchEnd;
            }
        }

        void ReleaseMouse()
        {
            if (!looking) return;
            looking = false;
            Cursor.lockState = savedLock;
            Cursor.visible = savedVisible;
        }

        void Snap(bool clearTransition = true)
        {
            if (clearTransition) transitionProgress = 1f;
            cameraLaunch = default;
            launchSpin = launchSpinVelocity = 0f;
            launchPullback = launchPullbackVelocity = launchTugPhase = lastRawKick = 0f;
            launchActive = false;
            targetCar = target.GetComponent<CarController>();
            cameraUp = TargetUp();
            heading = FlatForward();
            float cameraTopSpeed = targetCar ? targetCar.TopSpeed * (targetCar.Sim != null ? 1.48f : 1f) : 0f;
            motion.Reset(targetCar ? targetCar.Velocity : Vector3.zero, Quaternion.LookRotation(heading, cameraUp), cameraTopSpeed);
            headingVelocity = 0f;
            previousTargetPosition = target.position;
            focusVelocity = velocity = Vector3.zero;
            clearDistance = float.MaxValue;
            clearVelocity = 0f;
            LastFocus = target.position + cameraUp * FocusHeight();
            smoothedFocus = LastFocus;
            smoothedPosition = DesiredPosition();
            if (Mode == CarCameraMode.Hood)
            {
                HoodPose(heading, Vector3.zero, out Vector3 hoodPos, out Quaternion hoodRot);
                transform.SetPositionAndRotation(hoodPos, hoodRot);
                smoothedPosition = hoodPos;
            }
            else
            {
                transform.position = smoothedFocus + OrbitOffset(smoothedPosition - smoothedFocus);
                transform.LookAt(LastFocus, cameraUp);
            }
            if (TryGetComponent(out SharedCamera shared)) shared.Snap();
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

        float FocusHeight()
        {
            float baseLook = Mode == CarCameraMode.Close ? lookHeight * 0.88f : lookHeight;
            return baseLook + (targetCar ? targetCar.CameraHeightOffset * 0.65f : 0f);
        }

        void HoodPose(Vector3 forward, Vector3 launchTravel, out Vector3 position, out Quaternion rotation)
        {
            float launchPush = Mathf.Clamp(launchPullback * 0.14f, -0.05f, 0.20f);
            float push = Mathf.Clamp(motion.Pushback * 0.04f, -0.04f, 0.08f) + launchPush;
            if (targetCar && targetCar.HoodCameraAnchor)
                position = targetCar.HoodCameraAnchor.position - target.forward * push + launchTravel;
            else
                position = target.position + forward * (1.8f - Mathf.Clamp(motion.Pushback * 0.06f, -0.06f, 0.12f) - launchPush) + cameraUp * 1.35f + launchTravel;
            Vector3 look = Vector3.Slerp(heading, forward, 0.8f);
            float slopePitch = Vector3.Dot(target.forward, cameraUp);
            Vector3 dir = (lookingBack ? -look : look) + cameraUp * (lookingBack ? -slopePitch : slopePitch);
            if (dir.sqrMagnitude < 0.001f) dir = lookingBack ? -forward : forward;
            rotation = Quaternion.LookRotation(dir.normalized, cameraUp);
        }

        Vector3 DesiredPosition()
        {
            float extraBack = targetCar ? targetCar.CameraDistanceOffset : 0f;
            float extraUp = targetCar ? targetCar.CameraHeightOffset : 0f;
            // Far sits higher as well as further back; Close sits tighter and lower behind the bumper.
            float back = (Mode == CarCameraMode.Far ? distance * 1.8f
                : Mode == CarCameraMode.Close ? distance * 0.62f
                : distance) + extraBack;
            float up = (Mode == CarCameraMode.Far ? height * 2.3f
                : Mode == CarCameraMode.Close ? height * 0.62f
                : height) + extraUp;
            float pushScale = motion.Pushback < 0f
                ? (Mode == CarCameraMode.Close ? 0.42f : 0.58f)
                : (Mode == CarCameraMode.Close ? 0.28f : 0.42f);
            float brakeLean = (Mode == CarCameraMode.Close ? 0.07f : 0.11f) * motion.BrakeRatio;
            float brakeLift = 0.04f * motion.BrakeRatio;
            float pushback = motion.Pushback * pushScale - brakeLean;
            return LastFocus - heading * (back + pushback) + cameraUp * (up + brakeLift - FocusHeight());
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

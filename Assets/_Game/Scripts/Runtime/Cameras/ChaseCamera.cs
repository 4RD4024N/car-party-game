using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Cameras
{
    public enum CarCameraMode { Cockpit, Hood, Close, Follow, Far, Overview }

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
        float speedWiden, speedWidenVelocity, boostWiden, boostWidenVelocity;
        bool lookingBack;
        CursorLockMode savedLock;
        bool savedVisible;
        NetworkPlayer spectatedPlayer;
        Transform offlineTarget;
        Vector3 transitionFromOffset;
        Quaternion transitionFromRotation = Quaternion.identity;
        float transitionFromFov = 60f;
        // the lens opens with the car's own speed (a slow car near its top feels as fast as a quick one) and kicks wider on boost
        const float SpeedWidenDegrees = 10f, BoostWidenDegrees = 5f, MostWiden = 14f, WidestFov = 110f;
        float transitionProgress = 1f;
        CarCameraMode transitionFromMode = CarCameraMode.Follow;
        float savedNear = -1f;
        CameraCarShell shell;
        CarController shellCar;
        int shellVersion;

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
        /// <summary>The pointer stays free for a panel beside the driving (the drive lab); held, the right button looks around.</summary>
        public bool FreeMouse { get; set; }
        public Vector2 LookAngles => new Vector2(mouseLook.Pitch, mouseLook.Yaw);
        public Vector3 LastFocus { get; private set; }
        /// <summary>The mode places the camera itself (GameMode.CameraPose); C does nothing.</summary>
        public bool ModeOverride { get; private set; }
        public string ModeName => Mode switch
        {
            CarCameraMode.Cockpit => Localization.Loc.T("ui.camera.cockpit"),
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
            CockpitClip(false);
            if (lens) lens.fieldOfView = overviewFov;
        }
        void OnApplicationFocus(bool focused) { if (!focused) ReleaseMouse(); }

        void LateUpdate()
        {
            ResolveTarget();
            ReadControls();
            bool overridden = ApplyModeCamera();
            CockpitClip(!overridden && Mode == CarCameraMode.Cockpit && target);
            if (overridden) return;
            if (!target) return; // no survivors: hold the last view until the next round
            float dt = Time.deltaTime;
            // respawns and teleports must not kick the spring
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
                StepWiden(cameraTopSpeed, dt);
            }
            else StepWiden(0f, dt);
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
            // inside the car the lens opens less: the dash fills the edges anyway; half as much with camera shake off
            float widenScale = (Inside(Mode) ? 0.6f : 1f) * (0.5f + 0.5f * GraphicsOptions.Shake.Value);
            float widen = Mathf.Min(MostWiden, speedWiden + boostWiden) * widenScale;
            lens.fieldOfView = Mathf.Min(WidestFov, motion.RestFov + widen + Mathf.Max(0f, launchPullback) * 1.2f
                               + DrivingCameraMotion.PulseFov);

            float feedbackScale = Mode == CarCameraMode.Cockpit ? .25f : Mode == CarCameraMode.Hood ? .35f : 1f;
            float shakeSetting = GraphicsOptions.Shake.Value;
            float launchScale = feedbackScale * shakeSetting;
            Vector3 launchTravel = Quaternion.LookRotation(forward, cameraUp)
                * (cameraLaunch.CameraTravel + cameraLaunch.CameraSwayOffset(Time.time, launchSpin)) * launchScale;
            if (Inside(Mode))
            {
                InsidePose(forward, launchTravel, out Vector3 insidePos, out Quaternion insideRot);
                transform.SetPositionAndRotation(insidePos, insideRot);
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
                // car-following is smoothed; mouse orbit and launch offset apply at once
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
            // landing dip: sunk with the car, nodding down; the shake setting scales it
            float dip = DrivingCameraMotion.LandDip * feedbackScale * shakeSetting;
            if (dip != 0f)
            {
                transform.position -= cameraUp * dip;
                transform.rotation *= Quaternion.Euler(dip * 9f, 0f, 0f);
            }
            ApplyModeTransition(dt);
            KeepOutOfCar();
        }

        /// <summary>Last step of every car-following pose: a camera that ended up in the watched car's body (a wall pulled
        /// it in, the mouse turned it, the switch to or from the hood view went through the cabin) rises over the roof and
        /// keeps looking at the same point. The hood view's own spot stays where it is.</summary>
        void KeepOutOfCar()
        {
            if (!target || !targetCar) return;
            float t = Mathf.SmoothStep(0f, 1f, transitionProgress);
            bool moving = transitionProgress < 1f;
            // from one inside view to the other: through the cabin, as it should
            if (Inside(Mode) && moving && Inside(transitionFromMode)) return;
            float hoodShare = Inside(Mode) ? t : moving && Inside(transitionFromMode) ? 1f - t : 0f;
            if (hoodShare >= 0.999f) return;
            if (shellCar != targetCar || shellVersion != targetCar.BodyVersion)
            {
                shellCar = targetCar;
                shellVersion = targetCar.BodyVersion;
                shell = CameraCarShell.Build(targetCar, Mathf.Max(0.25f, (savedNear > 0f ? savedNear : lens.nearClipPlane) * 1.35f));
            }
            if (shell == null) return;
            bool up = Vector3.Dot(target.up, cameraUp) >= 0f;
            Vector3 local = target.InverseTransformPoint(transform.position);
            if (!shell.Inside(local, up, out float exit)) return;
            float lift = exit - local.y;
            if (hoodShare > 0f)
            {
                // near the hood the move fades out, so the hood view lands on its own spot
                Vector3 hood = InsideLocal(Inside(Mode) ? Mode : transitionFromMode);
                if (shell.Inside(hood, up, out float hoodExit)) lift -= (hoodExit - hood.y) * hoodShare;
                if (lift * (exit - local.y) <= 0f) return;
            }
            Vector3 from = transform.position;
            local.y += lift;
            Vector3 to = target.TransformPoint(local);
            Vector3 look = smoothedFocus - from, next = smoothedFocus - to;
            if (look.sqrMagnitude > 0.01f && next.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.FromToRotation(look, next) * transform.rotation;
            transform.position = to;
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

        /// <summary>The mode's own camera (labyrinth's top-down view) while its round runs.</summary>
        bool ApplyModeCamera()
        {
            var gm = GameManager.Instance;
            ModeOverride = false;
            // the studio camera (filming) over everything, the podium included
            if (Studio.StudioCam.Live)
            {
                transform.SetPositionAndRotation(Studio.StudioCam.Position, Studio.StudioCam.Rotation);
                lens.fieldOfView = Studio.StudioCam.FieldOfView;
                wasOverridden = true;
                return true;
            }
            // a staged shot (the podium) comes first
            if (CameraDirector.Active)
            {
                transform.SetPositionAndRotation(CameraDirector.Position + CameraShake.Offset * 0.3f, CameraDirector.Rotation * Quaternion.Euler(CameraShake.Tilt * 0.3f));
                lens.fieldOfView = CameraDirector.FieldOfView;
                wasOverridden = true;
                return true;
            }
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
            // a spectator watches the park between matches too
            IsSpectating = local && !local.IsInWorld && gm && gm.IsSpawned && (gm.State != GameState.Lobby || local.IsSpectator);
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
            // the studio films this car with the driving camera
            var filmed = Studio.StudioCam.GameView ? Studio.StudioCam.Instance.Target : null;
            if (filmed) next = filmed.transform;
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
                transitionFromMode = Mode;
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

        public void NextMode() => SetMode((CarCameraMode)(((int)Mode + 1) % ModeCount));

        public void CompleteTransition()
        {
            transitionProgress = 1f;
            if (target) Snap(true);
        }

        public void StepTransition(float dt)
        {
            if (!target) return;
            Snap(false);
            if (Mode == CarCameraMode.Overview && TryGetComponent(out SharedCamera shared))
                shared.StepView();
            else
            {
                ApplyModeTransition(dt);
                KeepOutOfCar();
            }
        }

        void ReadControls()
        {
            lookingBack = false;
            // filming with this camera: the studio has the keys and holds the mouse, which still looks around
            if (Studio.StudioCam.GameView)
            {
                looking = false;
                bool turns = Application.isFocused && !UI.GameUI.KeyboardTaken && !Studio.StageDirector.HasMouse && Mouse.current != null;
                if (Mode == CarCameraMode.Hood) mouseLook.Reset();
                else mouseLook.Step(turns ? Mouse.current.delta.ReadValue() : Vector2.zero, Time.unscaledDeltaTime);
                return;
            }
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
            if (Controls.KeyBindings.WasPressed("Camera") && !ModeOverride) SetMode((CarCameraMode)(((int)Mode + 1) % ModeCount));
            if (Controls.KeyBindings.WasPressed("SpectatePrev")) CycleSpectator(-1);
            if (Controls.KeyBindings.WasPressed("SpectateNext")) CycleSpectator(1);
            lookingBack = Controls.KeyBindings.IsPressed("LookBack");
            // pad (G-02): R3 changes camera, RB held looks back; spectating, LB / RB cycle the cars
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
            // d-pad up held: the right stick picks an emote instead
            Vector2 stick = pad != null && !pad.dpad.up.isPressed ? pad.rightStick.ReadValue() : Vector2.zero;
            bool stickLook = target && stick != Vector2.zero && Mode != CarCameraMode.Hood && !ModeOverride;
            if (stickLook) mouseLook.StepStick(stick, Time.unscaledDeltaTime);
            var mouse = Mouse.current;
            // the stage's panel has the pointer: the right button held still looks around
            bool pointer = FreeMouse || Studio.StageDirector.HasMouse;
            if (!target || mouse == null || pointer && !mouse.rightButton.isPressed)
            {
                ReleaseMouse();
                if (!stickLook) mouseLook.Step(Vector2.zero, Time.unscaledDeltaTime);
                return;
            }
            if (!looking)
            {
                savedLock = Cursor.lockState;
                savedVisible = Cursor.visible;
                looking = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                return; // ignore the cursor warp on entering gameplay
            }
            // hood view follows the car, not the mouse (nor a mode's fixed camera)
            if (Mode == CarCameraMode.Hood || ModeOverride) mouseLook.Reset();
            else if (!stickLook) mouseLook.Step(mouse.delta.ReadValue(), Time.unscaledDeltaTime);
        }

        // results are up: free the mouse for their buttons without Esc; the next look takes it back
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
            if (Inside(Mode))
            {
                InsidePose(heading, Vector3.zero, out Vector3 insidePos, out Quaternion insideRot);
                transform.SetPositionAndRotation(insidePos, insideRot);
                smoothedPosition = insidePos;
            }
            else
            {
                transform.position = smoothedFocus + OrbitOffset(smoothedPosition - smoothedFocus);
                transform.LookAt(LastFocus, cameraUp);
            }
            if (TryGetComponent(out SharedCamera shared)) shared.Snap();
        }

        void StepWiden(float topSpeed, float dt)
        {
            float speedTarget = 0f, boostTarget = 0f;
            if (targetCar && topSpeed > 1f && targetCar.IsInWorld)
            {
                float ratio = Mathf.InverseLerp(topSpeed * 0.15f, topSpeed * 0.95f, targetCar.ForwardSpeed);
                speedTarget = Mathf.SmoothStep(0f, 1f, ratio) * SpeedWidenDegrees;
                if (targetCar.IsBoosting && targetCar.ForwardSpeed > 3f) boostTarget = BoostWidenDegrees;
            }
            speedWiden = Mathf.SmoothDamp(speedWiden, speedTarget, ref speedWidenVelocity, 0.5f, Mathf.Infinity, dt);
            // boost: opens in a snap, closes slowly
            boostWiden = Mathf.SmoothDamp(boostWiden, boostTarget, ref boostWidenVelocity, boostTarget > boostWiden ? 0.12f : 0.6f, Mathf.Infinity, dt);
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

        static bool Inside(CarCameraMode mode) => mode is CarCameraMode.Hood or CarCameraMode.Cockpit;

        void InsidePose(Vector3 forward, Vector3 launchTravel, out Vector3 position, out Quaternion rotation)
        {
            if (Mode == CarCameraMode.Cockpit && targetCar && targetCar.DriverEyeAnchor) CockpitPose(launchTravel, out position, out rotation);
            else HoodPose(forward, launchTravel, out position, out rotation);
        }

        // car space spot of an inside view (the cockpit falls back on the hood's on a car without a cabin)
        Vector3 InsideLocal(CarCameraMode mode)
        {
            if (mode == CarCameraMode.Cockpit && targetCar.DriverEyeAnchor) return target.InverseTransformPoint(targetCar.DriverEyeAnchor.position);
            return targetCar.HoodCameraAnchor ? target.InverseTransformPoint(targetCar.HoodCameraAnchor.position) : targetCar.HoodCameraLocal;
        }

        /// <summary>The driver's seat: rides the body's lean, half the car's roll; mouse and stick look round the cabin.</summary>
        void CockpitPose(Vector3 launchTravel, out Vector3 position, out Quaternion rotation)
        {
            var eye = targetCar.DriverEyeAnchor;
            float push = Mathf.Clamp(motion.Pushback * 0.02f, -0.02f, 0.04f);
            position = eye.position - eye.forward * push + launchTravel * 0.5f;
            Quaternion look = Quaternion.Euler(mouseLook.Pitch, mouseLook.Yaw + (lookingBack ? 180f : 0f), 0f);
            Vector3 up = Vector3.Slerp(eye.up, cameraUp, 0.5f);
            rotation = Quaternion.LookRotation(eye.rotation * look * Vector3.forward, up);
        }

        // inside the cabin the pillars and the wheel sit closer than the usual near plane
        void CockpitClip(bool on)
        {
            if (!lens) return;
            if (on && savedNear < 0f)
            {
                savedNear = lens.nearClipPlane;
                lens.nearClipPlane = Mathf.Min(savedNear, 0.05f);
            }
            else if (!on && savedNear >= 0f)
            {
                lens.nearClipPlane = savedNear;
                savedNear = -1f;
            }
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
            // Far sits higher and further back; Close tighter and lower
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

        // shortens the offset against walls and hillside: in at once, eases out so lamp posts don't pump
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
                // back in the open: follow the wanted distance freely, no lag as it changes with speed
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

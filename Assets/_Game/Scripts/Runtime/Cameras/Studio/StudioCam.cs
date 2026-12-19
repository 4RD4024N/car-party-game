using System.Linq;
using CarParty.Core;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CarParty.Cameras.Studio
{
    /// <summary>The studio: a camera for filming that works in every mode, for players and spectators alike (F5). Ten shots
    /// (auto director, FPV drone, free, orbit, tracking, heli, front chase, wheel, tripod, the driving camera's own views), a car to film, lens and focus,
    /// a clean screen and letterbox, slow motion in practice, photos and films. ChaseCamera takes its pose</summary>
    [DefaultExecutionOrder(-100)]
    public class StudioCam : MonoBehaviour
    {
        public static StudioCam Instance { get; private set; }
        public static bool Active => Instance && Instance.open;
        /// <summary>A pose is ready this frame (ChaseCamera reads it).</summary>
        public static bool Live => Active && Instance.posed;
        public static Vector3 Position => Instance.pose.position;
        public static Quaternion Rotation => Instance.pose.rotation;
        public static float FieldOfView => Instance.fov;

        /// <summary>Starts on the view the player drives by; nothing cuts by itself until the auto director is picked.</summary>
        public StudioShot Shot { get; private set; } = StudioShot.Game;
        /// <summary>The driving camera films the target itself, in any of its views (ChaseCamera).</summary>
        public static bool GameView => Active && Instance.Shot == StudioShot.Game;
        /// <summary>The shot on screen: the auto director's pick while in auto.</summary>
        public StudioShot ShownShot => Shot == StudioShot.Auto ? autoShot : Shot;
        public NetworkPlayer Target { get; set; }
        public bool Clean { get; set; }
        public bool Letterbox { get; set; }
        public bool Focus { get; set; }
        public bool Help { get; set; }
        public float Zoom { get; private set; }
        public float TimeScale { get; private set; } = 1f;
        public DroneRig Drone => drone;
        public AutoDirector Director => director;
        /// <summary>A short message for the studio's panel (photo saved, film started), and when it was set.</summary>
        public string Note { get; private set; } = string.Empty;
        public float NoteAt { get; private set; } = float.NegativeInfinity;

        /// <summary>Slow motion and freeze only where nobody else plays: practice, or no session.</summary>
        public static bool CanBendTime
        {
            get
            {
                var session = SessionManager.Instance;
                return !session || session.IsPractice || session.Status == SessionStatus.Offline;
            }
        }

        static readonly float[] TimeSteps = { 1f, 0.5f, 0.25f, 0f };

        bool open, posed;
        Pose pose;
        float fov = 60f;
        StudioShot autoShot = StudioShot.Orbit;
        StudioRig rig;
        readonly AutoDirector director = new();
        readonly DroneRig drone = new();
        readonly FreeRig free = new();
        readonly OrbitRig orbit = new();
        readonly TrackingRig tracking = new();
        readonly HeliRig heli = new();
        readonly FrontChaseRig front = new();
        readonly WheelRig wheel = new();
        readonly TripodRig tripod = new();
        Volume volume;
        DepthOfField depth;
        bool spectatorSeen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindAnyObjectByType<StudioCam>()) return;
            var go = new GameObject("StudioCam");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<StudioCam>();
        }

        public static void Toggle()
        {
            if (!Instance) return;
            if (Instance.open) Instance.Close();
            else Instance.Open();
        }

        public void Open()
        {
            if (open) return;
            open = true;
            var main = Camera.main;
            pose = main ? new Pose(main.transform.position, main.transform.rotation) : new Pose(Vector3.up * 5f, Quaternion.identity);
            fov = main ? main.fieldOfView : 60f;
            fov = main ? main.fieldOfView : 60f;
            if (!Target || !Target.IsInWorld) Target = DefaultTarget();
            director.Begin();
            Select(Shot);
        }

        public void Close()
        {
            if (!open) return;
            open = posed = lensKnown = false;
            director.End();
            SetTimeScale(1f);
            Clean = Help = false;
            if (depth) depth.active = false;
        }

        // the car to film first: the one the game camera follows, else the local car, else anyone
        static NetworkPlayer DefaultTarget()
        {
            // the stage is being filmed with the player's car put away
            if (StageDirector.Hides(NetworkPlayer.Local)) return StageDirector.Cars().FirstOrDefault();
            var chase = FindAnyObjectByType<ChaseCamera>();
            if (chase && chase.SpectatedPlayer) return chase.SpectatedPlayer;
            var local = NetworkPlayer.Local;
            if (local && local.IsInWorld) return local;
            return NetworkPlayer.All.FirstOrDefault(p => p && p.IsInWorld);
        }

        /// <summary>By hand: a shot (Auto hands the choice to the director).</summary>
        public void Select(StudioShot shot)
        {
            Shot = shot;
            if (shot == StudioShot.Auto)
            {
                director.Begin();
                return;
            }
            if (shot == StudioShot.Game)
            {
                rig = null;
                Zoom = 0f;
                return;
            }
            Enter(shot, ManualBlend);
        }

        const float ManualBlend = 0.6f;

        /// <summary>The director's change, within auto: a hard cut, or a glide of <paramref name="blend"/> seconds into the new shot.</summary>
        public void CutTo(StudioShot shot, float blend = 0f)
        {
            if (Shot != StudioShot.Auto) return;
            autoShot = shot;
            Enter(shot, blend);
        }

        public void StandTripodNear(Vector3 near, NetworkPlayer target)
        {
            var velocity = target && target.Car ? target.Car.Velocity : Vector3.zero;
            var along = Vector3.ProjectOnPlane(velocity, Vector3.up);
            if (along.sqrMagnitude < 1f) along = target ? target.transform.forward : Vector3.forward;
            var side = Vector3.Cross(Vector3.up, along.normalized) * (Random.value < 0.5f ? -1f : 1f);
            var watch = target ? target.transform.position + Vector3.up : near;
            float height = Random.Range(0.6f, 1.8f);
            // a few spots by the path, nearer and on the other side if need be: on real ground at a person's height,
            // seeing the car with nothing between
            for (int i = 0; i < 8; i++)
            {
                float reach = Mathf.Lerp(12f, 4f, i / 7f) * Random.Range(0.8f, 1f);
                var spot = near + (i % 2 == 0 ? side : -side) * reach;
                // from a little above the car's height, so a roof or an arena's lid isn't taken for the ground
                float from = Mathf.Max(spot.y, watch.y) + 6f;
                if (!StudioRig.Floor(new Vector3(spot.x, from, spot.z), 30f, out var hit) || hit.normal.y < 0.6f) continue;
                var lens = hit.point + Vector3.up * height;
                if (StudioRig.SolidBetween(lens, watch, 0.2f, cars: false)) continue;
                tripod.PlaceAt(lens, target);
                return;
            }
            tripod.PlaceAt(near + Vector3.up * 4f, target);
        }

        // a change of shot glides from where the lens was: position, turn and lens eased over the blend
        Pose blendFrom;
        float blendFov, blendAt, blendTime;

        // the lens on screen last frame, outside everything; a cut (entered without a glide) starts over from the new spot
        Vector3 lastLens;
        bool lensKnown, entered;
        const float LensRadius = 0.3f;

        void Enter(StudioShot shot, float blend = 0f)
        {
            entered = true;
            blendFrom = pose;
            blendFov = fov;
            blendAt = Time.unscaledTime;
            blendTime = blend;
            // the drone flies itself for the director, by hand otherwise
            drone.Autopilot = Shot == StudioShot.Auto;
            rig = shot switch
            {
                StudioShot.Drone => drone,
                StudioShot.Free => free,
                StudioShot.Orbit => orbit,
                StudioShot.Tracking => tracking,
                StudioShot.Heli => heli,
                StudioShot.FrontChase => front,
                StudioShot.Wheel => wheel,
                StudioShot.Tripod => tripod,
                _ => orbit,
            };
            rig.Enter(pose.position, pose.rotation, Target);
            Zoom = 0f;
        }

        public void CycleTarget(int step)
        {
            var cars = StageDirector.Cars();
            if (cars.Count == 0) return;
            int at = Target ? cars.IndexOf(Target) : -1;
            Target = cars[((at + step) % cars.Count + cars.Count) % cars.Count];
            // a tracking shot starts over on the new car
            if (rig != null && rig.NeedsTarget) rig.Enter(pose.position, pose.rotation, Target);
        }

        public void StepTime()
        {
            if (!CanBendTime) return;
            int at = System.Array.IndexOf(TimeSteps, TimeScale);
            SetTimeScale(TimeSteps[(at + 1) % TimeSteps.Length]);
        }

        void SetTimeScale(float value)
        {
            if (Mathf.Approximately(TimeScale, value)) return;
            TimeScale = value;
            Time.timeScale = value;
        }

        public void Say(string text)
        {
            Note = text;
            NoteAt = Time.unscaledTime;
        }

        void Update()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            // F11 too, as it was: macOS keeps that one for showing the desktop
            if (keys != null && (keys.f5Key.wasPressedThisFrame || keys.f11Key.wasPressedThisFrame) && !Typing) Toggle();
            WatchSpectator();
            HoldMouse();
            if (!open) return;
            // a session left or a bent clock outside practice: back to the real speed
            if (!CanBendTime && TimeScale != 1f) SetTimeScale(1f);
            if (Target && !Target.IsSpawned && !StageDirector.Has(Target) || StageDirector.Hides(Target)) Target = null;
            if (!Target || !Target.IsInWorld && rig != null && rig.NeedsTarget) Target = DefaultTarget() ?? Target;
            if (!Typing) ReadKeys(keys, pad);
        }

        bool mouseHeld;

        // the mouse turns the lens: kept in the window while filming, given back to a menu or the chat
        void HoldMouse()
        {
            bool want = open && !Typing && !StageDirector.HasMouse && Application.isFocused;
            if (want == mouseHeld) return;
            mouseHeld = want;
            Cursor.lockState = want ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !want;
        }

        // a spectator comes in with the studio up, on the auto director; it goes when they drive again
        void WatchSpectator()
        {
            var local = NetworkPlayer.Local;
            bool spectating = local && local.IsSpectator;
            if (spectating && !spectatorSeen)
            {
                Shot = StudioShot.Auto;
                Open();
            }
            // back to driving: the car needs the keys again
            if (!spectating && spectatorSeen)
            {
                Close();
                Shot = StudioShot.Game;
            }
            spectatorSeen = spectating;
        }

        // a menu or the chat has the keyboard
        static bool Typing => UI.GameUI.KeyboardTaken;

        void ReadKeys(Keyboard keys, Gamepad pad)
        {
            if (keys != null)
            {
                for (int i = 0; i < 9; i++)
                    if (keys[Key.Digit1 + i].wasPressedThisFrame || keys[Key.Numpad1 + i].wasPressedThisFrame) Select((StudioShot)i);
                if (keys.digit0Key.wasPressedThisFrame || keys.numpad0Key.wasPressedThisFrame) Select(StudioShot.Game);
                if (Controls.KeyBindings.WasPressed("Camera")) NextGameView();
                if (keys.qKey.wasPressedThisFrame) CycleTarget(-1);
                if (keys.eKey.wasPressedThisFrame) CycleTarget(1);
                if (keys.hKey.wasPressedThisFrame) Clean = !Clean;
                if (keys.lKey.wasPressedThisFrame) Letterbox = !Letterbox;
                if (keys.fKey.wasPressedThisFrame) Focus = !Focus;
                if (keys.tKey.wasPressedThisFrame) StepTime();
                if (keys.f1Key.wasPressedThisFrame) Help = !Help;
                if (keys.yKey.wasPressedThisFrame) drone.Acro = !drone.Acro;
                if (keys.pKey.wasPressedThisFrame) TakePhoto();
                if (keys.rKey.wasPressedThisFrame) ToggleFilm();
                if (keys.mKey.wasPressedThisFrame) MarkMoment();
                if (keys.kKey.wasPressedThisFrame) ToggleAutoRecord();
            }
            var mouse = Mouse.current;
            if (mouse != null && !StageDirector.HasMouse && rig is not FreeRig and not DroneRig)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) Zoom = Mathf.Clamp(Zoom + Mathf.Sign(scroll) * 4f, -40f, 40f);
            }
            if (pad != null)
            {
                if (pad.dpad.right.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame) CycleTarget(1);
                if (pad.dpad.left.wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame) CycleTarget(-1);
                if (pad.dpad.up.wasPressedThisFrame) Select((StudioShot)(((int)Shot + 1) % ShotCount));
                if (pad.dpad.down.wasPressedThisFrame) Select((StudioShot)(((int)Shot + ShotCount - 1) % ShotCount));
                if (pad.buttonNorth.wasPressedThisFrame) drone.Acro = !drone.Acro;
                if (pad.buttonWest.wasPressedThisFrame) TakePhoto();
                if (pad.buttonEast.wasPressedThisFrame) Close();
                if (pad.selectButton.wasPressedThisFrame) Clean = !Clean;
            }
        }

        public static readonly int ShotCount = System.Enum.GetValues(typeof(StudioShot)).Length;
        ChaseCamera chase;

        ChaseCamera Chase => chase ? chase : chase = FindAnyObjectByType<ChaseCamera>();

        /// <summary>The driving camera's view on screen (hood, close, follow ...).</summary>
        public string GameViewName => Chase ? Chase.ModeName : string.Empty;

        // the Camera key as in driving: to the driving camera first, then through its views
        void NextGameView()
        {
            if (Shot != StudioShot.Game) Select(StudioShot.Game);
            else if (Chase) Chase.NextMode();
        }

        public void TakePhoto()
        {
            string path = StudioRecorder.Photo();
            Say(Localization.Loc.T("studio.note.photo", ("a", System.IO.Path.GetFileName(path))));
        }

        public void ToggleFilm()
        {
            var recorder = StudioRecorder.Instance;
            if (!recorder || !StudioRecorder.Available)
            {
                Say(Localization.Loc.T("studio.note.noffmpeg"));
                return;
            }
            bool was = recorder.Recording;
            recorder.Toggle();
            Say(Localization.Loc.T(was ? "studio.note.filmdone" : recorder.Recording ? "studio.note.filming" : "studio.note.filmfail"));
        }

        /// <summary>The auto recorder: films every round from its start to its end (needs ffmpeg).</summary>
        public void ToggleAutoRecord()
        {
            if (!StudioRecorder.Available)
            {
                Say(Localization.Loc.T("studio.note.noffmpeg"));
                return;
            }
            StudioRecorder.AutoRecord = !StudioRecorder.AutoRecord;
            Say(Localization.Loc.T(StudioRecorder.AutoRecord ? "studio.note.autoon" : "studio.note.autooff"));
        }

        public void MarkMoment()
        {
            HighlightFeed.Report(HighlightFeed.Kind.Marked, Target, Target ? Target.transform.position : pose.position, 3f);
            Say(Localization.Loc.T("studio.note.marked"));
        }

        void LateUpdate()
        {
            posed = false;
            if (!open) return;
            if (Shot == StudioShot.Game)
            {
                // ChaseCamera places the lens; the next shot glides from where it is
                var main = Camera.main;
                if (main)
                {
                    pose = new Pose(main.transform.position, main.transform.rotation);
                    fov = main.fieldOfView;
                }
                lensKnown = false;
                UpdateFocus();
                return;
            }
            if (Shot == StudioShot.Auto) director.Tick(this);
            if (rig == null) Enter(Shot == StudioShot.Auto ? autoShot : Shot);
            if (rig.NeedsTarget && !Target)
            {
                // nobody to film: hold the last frame
                posed = true;
                return;
            }
            float dt = Time.unscaledDeltaTime;
            rig.Tick(dt, ReadSticks(), Target);
            bool cut = entered && blendTime <= 0f || !lensKnown;
            // a glide whose straight way goes through a wall or a car is a cut instead
            if (entered && blendTime > 0f && StudioRig.SolidBetween(blendFrom.position, rig.Position, LensRadius)) { blendTime = 0f; cut = true; }
            entered = false;
            var position = rig.Position;
            var rotation = rig.Rotation;
            float lens = rig.FieldOfView;
            float k = blendTime > 0f ? Mathf.Clamp01((Time.unscaledTime - blendAt) / blendTime) : 1f;
            if (k < 1f)
            {
                k = k * k * (3f - 2f * k);
                position = Vector3.Lerp(blendFrom.position, position, k);
                rotation = Quaternion.Slerp(blendFrom.rotation, rotation, k);
                lens = Mathf.Lerp(blendFov + Zoom, lens, k);
            }
            // never under the ground, nor inside a car or a wall, whatever the shot or the glide between two
            position = Guard(position, cut);
            // a shot flown by hand carries on from where the lens really is
            if (k >= 1f && rig is DroneRig or FreeRig) rig.Position = position;
            pose = new Pose(position, rotation);
            fov = Mathf.Clamp(lens - Zoom, 5f, 120f);
            posed = true;
            UpdateFocus();
        }

        // from last frame's lens to this one without passing through anything (cars too), then out of whatever moved into it
        Vector3 Guard(Vector3 want, bool cut)
        {
            var p = want;
            if (!cut)
            {
                var slid = StudioRig.Slide(lastLens, want - lastLens, LensRadius, cars: true);
                // the shot jumped further than a slide follows (a car fell, a target respawned): take its spot, it was aimed from the car
                p = (slid - want).sqrMagnitude > 2.5f * 2.5f ? want : slid;
            }
            p = StudioRig.PushOut(StudioRig.AboveGround(p), LensRadius);
            p = StudioRig.AboveGround(p);
            lastLens = p;
            lensKnown = true;
            return p;
        }

        StudioInput ReadSticks()
        {
            var input = new StudioInput { Throttle = -1f };
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            bool menu = Typing;
            if (keys != null && !menu)
            {
                input.Move = new Vector2((keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f),
                    (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f));
                input.Lift = (keys.spaceKey.isPressed ? 1f : 0f) - (keys.leftCtrlKey.isPressed ? 1f : 0f);
                input.Yaw = (keys.rightArrowKey.isPressed ? 1f : 0f) - (keys.leftArrowKey.isPressed ? 1f : 0f);
                input.Fast = keys.leftShiftKey.isPressed;
                input.Slow = keys.leftAltKey.isPressed;
            }
            if (mouse != null && !menu && !StageDirector.HasMouse) input.Look = mouse.delta.ReadValue() * 0.12f;
            if (pad != null)
            {
                var left = pad.leftStick.ReadValue();
                var right = pad.rightStick.ReadValue();
                if (rig is DroneRig)
                {
                    // mode 2: left stick throttle and yaw, right stick pitch and roll
                    input.Yaw += left.x;
                    if (drone.Acro) input.Throttle = Mathf.Clamp01((left.y + 1f) * 0.5f);
                    else input.Lift += left.y;
                    input.Move += new Vector2(right.x, right.y);
                }
                else
                {
                    input.Move += left;
                    input.Look += new Vector2(right.x, right.y) * 120f * Time.unscaledDeltaTime;
                    input.Lift += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
                }
                input.Fast |= pad.leftStickButton.isPressed;
            }
            input.Move = Vector2.ClampMagnitude(input.Move, 1f);
            return input;
        }

        // the focus on the filmed car (URP's depth of field, on a volume of the studio's own)
        void UpdateFocus()
        {
            if (!Focus || !Target)
            {
                if (depth) depth.active = false;
                return;
            }
            if (!volume)
            {
                var go = new GameObject("StudioFocus");
                go.transform.SetParent(transform, false);
                volume = go.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 100f;
                volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
                depth = volume.profile.Add<DepthOfField>(true);
                depth.mode.Override(DepthOfFieldMode.Bokeh);
                depth.aperture.Override(2.8f);
            }
            depth.active = true;
            depth.focusDistance.Override(Mathf.Max(0.5f, Vector3.Distance(pose.position, Target.transform.position)));
            // a longer lens blurs more, as a real one does
            float focal = Mathf.Clamp(18f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), 20f, 200f);
            depth.focalLength.Override(focal);
        }

        void OnDestroy()
        {
            if (TimeScale != 1f) Time.timeScale = 1f;
            director.End();
            if (volume && volume.profile) Destroy(volume.profile);
        }
    }
}

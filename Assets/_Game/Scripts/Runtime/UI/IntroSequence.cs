using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Modes;
using CarParty.Players;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// The few seconds before the title screen when the game starts: a pack of show cars (every model, in everyday
    /// paints) blasts down the Grand Prix's start straight past a low roadside camera, the logo slams in, then a fade
    /// to the title. Any key skips it. Plays once per launch, in the scene the game started in (not in tests, not
    /// headless). Show cars are bare painted bodies with spinning wheels, no physics.
    /// </summary>
    public class IntroSequence : MonoBehaviour
    {
        const float FadeIn = 0.3f;
        const float LogoAt = 1.35f;
        const float LogoPop = 0.35f;
        const float FadeOutAt = 3.0f;
        const float FadeTime = 0.35f;
        const float CarSpeed = 48f;
        /// <summary>When the first car passes the camera.</summary>
        const float PassAt = 1.5f;
        const float CameraAhead = 35f;
        const float CameraSide = -9.5f;
        const float CameraHeight = 1.1f;
        const float WheelRadius = 0.35f;
        /// <summary>Where in each model's rev range the show cars are heard (0 idle, 1 redline): mid revs, not flat out.</summary>
        const float EngineRevs = 0.3f;
        const float EngineVolume = 0.3f;
        /// <summary>Engine tone through a low-pass that opens as a car closes in: muffled far off, never shrill.</summary>
        const float FarCutoff = 700f, NearCutoff = 2600f;

        // Lane (m right of the centre line) and gap behind the leader of each show car.
        static readonly (float lane, float behind)[] Pack = { (1f, 0f), (-3.5f, 6f), (4.5f, 10f), (-0.5f, 15f), (2.5f, 21f) };

        // Paints off a real car park, not a palette: a few classic colours and a few greys, shuffled each launch.
        static readonly Color[] ShowPaints =
        {
            new(0.62f, 0.05f, 0.06f),  // deep red
            new(0.07f, 0.12f, 0.26f),  // midnight blue
            new(0.72f, 0.73f, 0.74f),  // silver
            new(0.06f, 0.06f, 0.07f),  // gloss black
            new(0.9f, 0.9f, 0.87f),    // off-white
            new(0.08f, 0.22f, 0.14f),  // racing green
            new(0.33f, 0.35f, 0.37f),  // gunmetal
            new(0.85f, 0.42f, 0.06f),  // burnt orange
            new(0.55f, 0.6f, 0.68f),   // pale blue-grey
        };

        static bool played;
        static string launchScene;

        class ShowCar
        {
            public Transform root;
            public Material material;
            public Transform[] wheels;
            public Quaternion[] wheelRest;
            public float lane, behind, lift, wheelAngle, roadY;
            public AudioSource engine;
            public AudioLowPassFilter muffle;
            public float volume;
        }

        readonly List<ShowCar> cars = new();
        Vector3 start, forward, right;
        Camera cam;
        ChaseCamera chase;
        float savedFov;
        Vector3 look, lookVelocity;
        float time, dt, cameraRoadY;
        bool finished;
        VisualElement layer, logoBox, fade;

        /// <summary>The intro still has the screen (the title waits until it's done).</summary>
        public bool IsPlaying => !finished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            played = false;
            launchScene = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void RememberLaunchScene() => launchScene = SceneManager.GetActiveScene().name;

        /// <summary>Starts the intro on <paramref name="host"/> once per launch, in the game's first scene, with graphics.</summary>
        public static IntroSequence TryPlay(GameObject host, VisualElement uiRoot)
        {
            if (played || Application.isBatchMode || SceneManager.GetActiveScene().name != launchScene) return null;
            return Play(host, uiRoot);
        }

        /// <summary>Starts the intro on <paramref name="host"/> now, if the scene has a stage for it (a race track).</summary>
        public static IntroSequence Play(GameObject host, VisualElement uiRoot)
        {
            var library = FindAnyObjectByType<CarVisuals>()?.Library;
            var camera = FindAnyObjectByType<Camera>();
            if (!library || library.Count == 0 || !camera || !FindStage(out var stage)) return null;
            played = true;
            var intro = host.AddComponent<IntroSequence>();
            intro.Begin(stage, library, camera, uiRoot);
            return intro;
        }

        /// <summary>The Grand Prix's start line (or the first race track's), facing the way the cars race.</summary>
        static bool FindStage(out Pose stage)
        {
            stage = default;
            var set = FindAnyObjectByType<RaceTrackSet>();
            if (!set) return false;
            RaceTrackSet.Track pick = null;
            foreach (var track in set.Tracks)
            {
                if (track.gates.Length == 0 || !track.gates[0]) continue;
                if (pick == null || track.name.Contains("Grand Prix")) pick = track;
            }
            if (pick == null) return false;
            var gate = pick.gates[0];
            stage = new Pose(gate.position, Quaternion.LookRotation(Vector3.ProjectOnPlane(gate.forward, Vector3.up).normalized));
            return true;
        }

        void Begin(Pose stage, CarModelLibrary library, Camera camera, VisualElement uiRoot)
        {
            start = stage.position;
            cameraRoadY = start.y;
            forward = stage.forward;
            right = stage.right;
            cam = camera;
            savedFov = cam.fieldOfView;
            chase = cam.GetComponent<ChaseCamera>();
            if (chase) chase.enabled = false;

            int paintStart = Random.Range(0, ShowPaints.Length);
            for (int i = 0; i < Pack.Length; i++)
            {
                int model = library.Selectable((i * 3 + 1) % library.Count); // spread across the line-up
                cars.Add(SpawnCar(library, model, ShowPaints[(paintStart + i * 2) % ShowPaints.Length], Pack[i].lane, Pack[i].behind));
            }
            BuildOverlay(uiRoot);
            look = CarPosition(cars[0], 0f);
            PlaceCamera();
        }

        ShowCar SpawnCar(CarModelLibrary library, int model, Color paint, float lane, float behind)
        {
            var root = new GameObject("IntroCar").transform;
            root.SetPositionAndRotation(start, Quaternion.LookRotation(forward));
            CarVisuals.SpawnShowBody(library, model, paint, root, out var wheels, out var material);

            // Stand it on its wheels: lift the root so the lowest part of the body touches the road.
            var bounds = new Bounds(root.position, Vector3.zero);
            foreach (var r in root.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
            var car = new ShowCar
            {
                root = root, material = material, wheels = wheels, lane = lane, behind = behind,
                lift = root.position.y - bounds.min.y, roadY = start.y,
                wheelRest = System.Array.ConvertAll(wheels, w => w ? w.localRotation : Quaternion.identity),
            };

            var tuning = library[model].tuning;
            car.engine = root.gameObject.AddComponent<AudioSource>();
            SoundBank.Configure3D(car.engine);
            var voice = root.gameObject.AddComponent<EngineSynth>();
            voice.SetVoice(tuning.engineSound, 1f, tuning.engineDepth);
            // Mid revs, cruising: five engines near their redline at once is a shriek.
            voice.Drive(EngineRevs, 0.5f, 1f);
            car.volume = EngineVolume * tuning.engineVolume;
            car.engine.volume = 0f; // faded in with the picture
            car.engine.maxDistance = 140f;
            car.engine.dopplerLevel = 0f; // the pass-by is the filter opening and closing, not a pitch jump
            car.muffle = root.gameObject.AddComponent<AudioLowPassFilter>();
            car.muffle.cutoffFrequency = FarCutoff;
            return car;
        }

        void BuildOverlay(VisualElement uiRoot)
        {
            layer = Layer("intro-layer");
            layer.Add(Layer("intro-bar", "intro-bar-top"));
            layer.Add(Layer("intro-bar", "intro-bar-bottom"));
            logoBox = Layer("intro-logo-box");
            logoBox.Add(Layer("logo-mark", "intro-logo-mark"));
            logoBox.Add(Label(GameUI.Tagline, "tagline", "intro-tagline"));
            logoBox.style.opacity = 0f;
            layer.Add(logoBox);
            layer.Add(Label(Loc.T("ui.intro.skip"), "intro-skip"));
            fade = Layer("intro-fade");
            layer.Add(fade);
            uiRoot.Add(layer);
        }

        static VisualElement Layer(params string[] classes)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (var c in classes) element.AddToClassList(c);
            return element;
        }

        static Label Label(string text, params string[] classes)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var c in classes) label.AddToClassList(c);
            return label;
        }

        void Update()
        {
            // Capped: the first frames after loading can be long, and the intro mustn't skip ahead through them.
            dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            time += dt;
            if (!finished && time < FadeOutAt && SkipPressed()) time = FadeOutAt;

            if (!finished)
            {
                foreach (var car in cars) MoveCar(car);
                if (time >= LogoAt) PopLogo(time - LogoAt);
                if (time >= FadeOutAt + FadeTime) Finish();
            }

            // Black at the start, fading in; black again at the end, then fading out over the title.
            float black = time < FadeIn ? 1f - time / FadeIn
                : time < FadeOutAt ? 0f
                : time < FadeOutAt + FadeTime ? (time - FadeOutAt) / FadeTime
                : 1f - (time - FadeOutAt - FadeTime) / FadeTime;
            fade.style.opacity = Mathf.Clamp01(black);
            // The engines fade with the picture (in from black, out into the title).
            foreach (var car in cars)
            {
                if (!car.engine) continue;
                car.engine.volume = car.volume * (1f - Mathf.Clamp01(black));
                float near = Mathf.InverseLerp(60f, 6f, Vector3.Distance(car.root.position, cam.transform.position));
                car.muffle.cutoffFrequency = Mathf.Lerp(FarCutoff, NearCutoff, near * near);
            }
            if (finished && time >= FadeOutAt + 2f * FadeTime)
            {
                layer.RemoveFromHierarchy();
                Destroy(this);
            }
        }

        void LateUpdate()
        {
            if (!finished) PlaceCamera();
        }

        static bool SkipPressed()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
            if (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame)) return true;
            foreach (var pad in Gamepad.all)
                if (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame) return true;
            return false;
        }

        // The road under a point: cast from just above the road's height there (not from high up, which would land on the
        // start portal or a gate banner).
        static float GroundY(Vector3 point, float roadY)
        {
            return Physics.Raycast(new Vector3(point.x, roadY + 3f, point.z), Vector3.down, out var hit, 10f, ~0,
                QueryTriggerInteraction.Ignore) ? hit.point.y : roadY;
        }

        // Where a car is at intro time t: the leader passes the camera at PassAt, the rest in its slipstream.
        Vector3 CarPosition(ShowCar car, float t)
        {
            float along = CameraAhead + (t - PassAt) * CarSpeed - car.behind;
            float weave = Mathf.Sin(t * 2.3f + car.behind) * 0.35f;
            return start + forward * along + right * (car.lane + weave);
        }

        void MoveCar(ShowCar car)
        {
            Vector3 position = CarPosition(car, time);
            Vector3 ahead = CarPosition(car, time + 0.05f);
            car.roadY = position.y = GroundY(position, car.roadY);
            car.root.SetPositionAndRotation(position + Vector3.up * car.lift,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead - position, Vector3.up).normalized + forward * 0.01f));

            car.wheelAngle = Mathf.Repeat(car.wheelAngle + CarSpeed / WheelRadius * Mathf.Rad2Deg * dt, 360f);
            for (int i = 0; i < car.wheels.Length; i++)
                if (car.wheels[i]) car.wheels[i].localRotation = car.wheelRest[i] * Quaternion.Euler(car.wheelAngle, 0f, 0f);
        }

        // Low at the roadside, creeping forward, swinging round to follow the pack as it blasts past.
        void PlaceCamera()
        {
            Vector3 position = start + forward * (CameraAhead + time * 3f) + right * CameraSide + Vector3.up * CameraHeight;
            cameraRoadY = GroundY(position, cameraRoadY);
            position.y = cameraRoadY + CameraHeight;

            Vector3 pack = Vector3.zero;
            foreach (var car in cars) pack += car.root.position;
            pack = pack / cars.Count + Vector3.up * 0.4f;
            look = Vector3.SmoothDamp(look, pack, ref lookVelocity, 0.12f, Mathf.Infinity, dt);

            cam.transform.position = position;
            cam.transform.rotation = Quaternion.LookRotation(look - position);
            // A little punch of the lens as they go by.
            float passing = Mathf.Exp(-Mathf.Pow((time - PassAt - 0.2f) / 0.35f, 2f));
            cam.fieldOfView = savedFov + 10f * passing;
        }

        void PopLogo(float t)
        {
            float k = Mathf.Clamp01(t / LogoPop);
            // Ease out with an overshoot: in big, past its size, settle.
            const float back = 2.2f;
            float eased = 1f + (back + 1f) * Mathf.Pow(k - 1f, 3f) + back * Mathf.Pow(k - 1f, 2f);
            float scale = Mathf.LerpUnclamped(2.4f, 1f, eased);
            logoBox.style.scale = new Scale(new Vector3(scale, scale, 1f));
            logoBox.style.opacity = Mathf.Clamp01(k * 2f);
        }

        void Finish()
        {
            finished = true;
            foreach (var car in cars)
            {
                if (car.root) Destroy(car.root.gameObject);
                if (car.material) Destroy(car.material);
            }
            cars.Clear();
            cam.fieldOfView = savedFov;
            if (chase) chase.enabled = true;
            logoBox.style.display = DisplayStyle.None;
            layer.Q(className: "intro-skip").style.display = DisplayStyle.None;
            foreach (var bar in layer.Query(className: "intro-bar").ToList()) bar.style.display = DisplayStyle.None;
        }

        void OnDestroy()
        {
            foreach (var car in cars)
            {
                if (car.root) Destroy(car.root.gameObject);
                if (car.material) Destroy(car.material);
            }
            layer?.RemoveFromHierarchy();
        }
    }
}

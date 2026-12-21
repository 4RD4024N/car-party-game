using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;
using UnityEngine.Serialization;

namespace CarParty.Audio
{
    /// <summary>Engine and tyre sounds of one car; a proxy's tyres are estimated from how it moves</summary>
    [RequireComponent(typeof(CarController))]
    public class CarAudio : MonoBehaviour
    {
        [SerializeField] float engineVolume = 0.35f;
        const float MuffledEngine = 0.08f;
        [FormerlySerializedAs("skidVolume")]
        [SerializeField] float tireVolume = 0.35f;

        CarController car;
        EngineSynth engine;
        TireSoundMixer tires;
        float rearAxleOffset = 1.2f;
        float lastYaw, trailingSpeed;
        float engineLoudness = 1f;
        float load;
        // while held on the limiter the voice fakes shifting up and climbing again (UpdateEngine)
        bool pretending;
        float pretendRevs, pretendShift;
        const float PretendDrop = 0.62f, PretendTop = 0.96f, PretendClimb = 0.075f, PretendShiftTime = 0.3f;
        int lastGear = 1;
        // reverse whine is full at this speed backwards (m/s), about the cars' top reverse speed
        const float ReverseWhineFull = 10f;
        float volumeScale = 1f, volumeCheck, settingsScale = 1f;
        NetworkPlayer player;

        public float VolumeScale => volumeScale;

        static float duckDepth, duckStart = -10f, duckLength = 0.25f;

        /// <summary>Dips every car's engine and tyres by depth (0..1), back over seconds, so a crash stands out</summary>
        public static void Duck(float depth, float seconds)
        {
            if (!float.IsFinite(depth) || !(seconds > 0f)) return;
            if (depth < 1f - DuckFactor) return;
            duckDepth = Mathf.Clamp01(depth);
            duckLength = seconds;
            duckStart = Time.unscaledTime;
        }

        /// <summary>The main menu: the cars there stand switched off, no engine and no tyres.</summary>
        public static bool EnginesOff { get; set; }

        public static float DuckFactor
        {
            get
            {
                float t = (Time.unscaledTime - duckStart) / duckLength;
                if (t < 0f || t >= 1f) return 1f;
                return 1f - duckDepth * (1f - t * t);
            }
        }

        // dyno holds revs and load until this time
        float heldRevs, heldLoad, heldUntil = -1f;

        /// <summary>Sounds these revs (0..1) and load instead of the gearbox's; call every frame, it holds 0.25 s</summary>
        public void HoldEngine(float revs01, float load01)
        {
            heldRevs = Mathf.Clamp01(revs01);
            heldLoad = Mathf.Clamp01(load01);
            heldUntil = Time.time + 0.25f;
        }

        void Awake()
        {
            car = GetComponent<CarController>();
            var engineObject = new GameObject("Engine");
            engineObject.transform.SetParent(transform, false);
            engineSource = engineObject.AddComponent<AudioSource>();
            SoundBank.Configure3D(engineSource);
            // logarithmic: linear fall-off kept eight cars on the grid as loud as your own
            engineSource.rolloffMode = AudioRolloffMode.Logarithmic;
            engineSource.maxDistance = 150f;
            engine = engineObject.AddComponent<EngineSynth>();
            // after the synth, so far engines lose their top and sit behind yours
            distanceFilter = engineObject.AddComponent<AudioLowPassFilter>();
            distanceFilter.cutoffFrequency = 22000f;
            tires = new TireSoundMixer(transform);
            roll = new SurfaceRollMixer(transform);
            lastYaw = transform.eulerAngles.y;
            awakeAt = Time.unscaledTime;
            car.TuningChanged += ApplyTuning;
            ApplyTuning();
        }

        void Start()
        {
            float rear = 0f;
            int count = 0;
            foreach (var wheel in car.Wheels)
            {
                if (wheel.steers || !wheel.anchor) continue;
                rear += transform.InverseTransformPoint(wheel.anchor.position).z;
                count++;
            }
            if (count > 0) rearAxleOffset = Mathf.Max(0.5f, transform.InverseTransformPoint(car.Body.worldCenterOfMass).z - rear / count);
        }

        public TireSoundMixer Tires => tires;
        public SurfaceRollMixer Roll => roll;
        SurfaceRollMixer roll;
        public EngineSynth Engine => engine;

        void OnDestroy()
        {
            if (car) car.TuningChanged -= ApplyTuning;
        }

        // the followed car is heard up front; only the closest few others are heard, each quieter the more there are
        const float FocusMinDistance = 14f;
        // AudioSource priority (0 first .. 256): heard engines over tyres and one-shots, unheard ones last
        const int OtherEnginePriority = 64, SilentEnginePriority = 200;
        const float OtherMinDistance = 4f;
        const float OtherShare = 0.7f;
        const int AudibleOthers = 4;
        const float NearFilter = 15f, FarFilter = 70f, FarCutoff = 1400f;

        static readonly System.Collections.Generic.List<CarAudio> Everyone = new();
        static readonly System.Collections.Generic.List<CarAudio> Ranked = new();
        static int mixedFrame = -1;
        static Transform listener;
        static AudioListener earListener;
        static Cameras.ChaseCamera chase;
        static float nextLookup;
        // the ear's own motion, for the Doppler of the others
        static Vector3 earVelocity, lastEar;
        static float lastEarTime = -1f;
        // share of real Doppler (sound at 343 m/s): enough to hear a car go by, not enough to sound like a siren
        const float DopplerShare = 0.55f, SpeedOfSound = 343f;
        // wind: from this speed (m/s) to full at that
        const float WindFrom = 8f, WindFull = 48f;

        AudioSource engineSource;
        AudioLowPassFilter distanceFilter;
        // engines' default loudness, raised ~4 dB with the recordings
        const float EngineLevel = 0.95f;
        float mixTarget = 1f, mixLevel = 1f;
        // eased 0..1 while your own car's nitro burns, and what it adds to the wind and to the engine's pitch
        float boostFeel;
        const float BoostWind = 0.45f, BoostPitch = 0.05f;
        bool focused;
        // the studio films it from afar: the loudest, but still passing by and fading as a car out there does
        bool filmed;

        void OnEnable() => Everyone.Add(this);
        void OnDisable() => Everyone.Remove(this);

        // one cached comparison: a lambda capturing the ear made a new closure every frame
        static Vector3 sortEar;
        static readonly System.Comparison<CarAudio> ByDistanceToEar = (x, y) =>
            (x.transform.position - sortEar).sqrMagnitude.CompareTo((y.transform.position - sortEar).sqrMagnitude);

        static void Mix()
        {
            if (mixedFrame == Time.frameCount) return;
            mixedFrame = Time.frameCount;
            // what was found before can be left behind by a mode or a map, switched off but still there: then the wrong
            // car was taken for the followed one (and the wrong ear measured from). Looked for again, twice a second at most
            bool staleEar = !earListener || !earListener.isActiveAndEnabled;
            bool staleChase = !chase || !chase.isActiveAndEnabled;
            if ((staleEar || staleChase) && Time.unscaledTime >= nextLookup)
            {
                nextLookup = Time.unscaledTime + 0.5f;
                if (staleEar)
                {
                    earListener = null;
                    foreach (var l in FindObjectsByType<AudioListener>())
                        if (l.isActiveAndEnabled) { earListener = l; break; }
                }
                if (staleChase)
                {
                    chase = null;
                    foreach (var c in FindObjectsByType<Cameras.ChaseCamera>())
                        if (c.isActiveAndEnabled) { chase = c; break; }
                }
            }
            listener = earListener && earListener.isActiveAndEnabled ? earListener.transform : null;
            if (chase && !chase.isActiveAndEnabled) chase = null;
            Transform followed = chase ? chase.Target : null;
            if (!followed && NetworkPlayer.Local) followed = NetworkPlayer.Local.transform;
            Vector3 ear = listener ? listener.position : Vector3.zero;
            float now = Time.time;
            if (lastEarTime >= 0f && now > lastEarTime)
            {
                // a cut or respawn moves the ear in one frame: that is not speed
                var step = (ear - lastEar) / (now - lastEarTime);
                earVelocity = step.sqrMagnitude < 120f * 120f ? Vector3.Lerp(earVelocity, step, 0.3f) : Vector3.zero;
            }
            lastEar = ear;
            lastEarTime = now;

            var studioCar = Cameras.Studio.StudioCam.Active && !Cameras.Studio.StudioCam.GameView ? Cameras.Studio.StudioCam.Instance.Target : null;
            Ranked.Clear();
            foreach (var a in Everyone)
            {
                if (!a || !a.car) continue;
                a.filmed = studioCar && a.transform == studioCar.transform;
                a.focused = !studioCar && followed && a.transform == followed;
                if (!a.focused && !a.filmed && a.car.IsInWorld) Ranked.Add(a);
            }
            sortEar = ear;
            Ranked.Sort(ByDistanceToEar);
            int heard = Mathf.Min(Ranked.Count, AudibleOthers);
            float crowd = 1f / (1f + 0.15f * Mathf.Max(0, heard - 1));
            for (int i = 0; i < Ranked.Count; i++) Ranked[i].mixTarget = i < AudibleOthers ? OtherShare * crowd : 0f;
            foreach (var a in Everyone)
                if (a && (a.focused || a.filmed)) a.mixTarget = 1f;
        }

        float EngineMix(float dt)
        {
            Mix();
            mixLevel = Mathf.MoveTowards(mixLevel, mixTarget, dt * 1.5f);
            engineSource.minDistance = focused || filmed ? FocusMinDistance : OtherMinDistance;
            // Unity drops the lowest priority past the real voices: never your own engine (a dropped synth clicks on return)
            engineSource.priority = focused || filmed ? 0 : mixTarget > 0f ? OtherEnginePriority : SilentEnginePriority;
            float distance = listener ? Vector3.Distance(listener.position, transform.position) : 0f;
            float far = focused ? 0f : Mathf.InverseLerp(NearFilter, FarFilter, distance);
            // equal steps of pitch, not Hz
            distanceFilter.cutoffFrequency = 22000f * Mathf.Pow(FarCutoff / 22000f, far);
            // your own nitro: the air roars louder round the car and the engine is pushed a little higher
            // faded in and out (eased), not switched
            boostFeel = Mathf.MoveTowards(boostFeel, focused && car.IsBoosting && car.IsInWorld ? 1f : 0f, dt * (car.IsBoosting ? 2f : 1.1f));
            float boostEased = boostFeel * boostFeel * (3f - 2f * boostFeel);
            float wind = focused ? Mathf.InverseLerp(WindFrom, WindFull, car.Velocity.magnitude) : 0f;
            engine.Wind = Mathf.Min(1f, wind + BoostWind * boostEased);
            engine.Doppler = (focused || !listener ? 1f : DopplerOf(listener.position)) * (1f + BoostPitch * boostEased);
            return mixLevel;
        }

        // closing speed along the line between car and ear, a share of it heard as pitch
        float DopplerOf(Vector3 ear)
        {
            Vector3 toEar = ear - transform.position;
            float distance = toEar.magnitude;
            if (distance < 0.5f) return 1f;
            float closing = Vector3.Dot(car.Velocity - earVelocity, toEar / distance) * DopplerShare;
            return Mathf.Clamp(SpeedOfSound / (SpeedOfSound - Mathf.Clamp(closing, -150f, 150f)), 0.8f, 1.25f);
        }

        void ApplyTuning()
        {
            var tuning = car.Tuning;
            if (tuning == null) return;
            // a new model on the lift or in the room's garage starts up and revs once; not the first look a car is built with
            if (tuning != shownTuning)
            {
                // only where a car is picked: the menu's garage and the room; a mode handing out cars at a round's start stays quiet
                var gm = GameManager.Instance;
                bool picking = EnginesOff || gm && gm.State == GameState.Lobby;
                if (shownTuning != null && picking && Time.unscaledTime - awakeAt > 1.5f && isActiveAndEnabled) StartShow(tuning);
                shownTuning = tuning;
            }
            engineLoudness = tuning.engineVolume;
            engine.SetVoice(tuning.engineSound, tuning.maxPitch / TypicalMaxPitch(tuning.engineSound), tuning.engineDepth, tuning.engineRecording);
            engine.Turbocharged = tuning.turbo && tuning.engineSound != EngineSound.Electric;
            engine.SetTurbo(tuning.turboVoice);
            engine.SetCharacter(tuning.summary, tuning.idlePitch / TypicalIdlePitch(tuning.engineSound));
        }

        static float TypicalIdlePitch(EngineSound sound) => sound switch
        {
            EngineSound.Sport => 0.85f,
            EngineSound.Buzzy => 0.95f,
            EngineSound.V10 => 0.9f,
            EngineSound.Electric => 0.6f,
            EngineSound.V8 => 0.65f,
            EngineSound.Diesel => 0.7f,
            _ => 0.75f,
        };

        static float TypicalMaxPitch(EngineSound sound) => sound switch
        {
            EngineSound.Sport => 2.6f,
            EngineSound.Buzzy => 2.7f,
            EngineSound.V10 => 3f,
            EngineSound.Electric => 2.4f,
            EngineSound.V8 => 1.9f,
            EngineSound.Diesel => 1.8f,
            _ => 2.3f,
        };

        void Update()
        {
            float dt = Time.deltaTime;
            volumeCheck -= dt;
            if (volumeCheck <= 0f)
            {
                volumeCheck = 0.5f;
                if (!player) player = GetComponent<NetworkPlayer>();
                settingsScale = GameSettings.CarVolume * GameSettings.PlayerCarVolume(player ? player.SettingsKey : null);
            }
            volumeScale = settingsScale * DuckFactor;
            bool showing = car.IsInWorld && UpdateShow(dt);
            if (!car.IsInWorld || EnginesOff)
            {
                if (!showing)
                {
                    engine.Drive(0f, 0f, 0f);
                    engine.Reverse = 0f;
                }
                tires.Silence();
                roll.Silence();
                return;
            }

            if (!showing) UpdateEngine(dt);

            UpdateTires(dt);
        }


        void UpdateEngine(float dt)
        {
            float mix = EngineMix(dt);
            if (Time.time < heldUntil)
            {
                load = Mathf.MoveTowards(load, heldLoad, dt * 6f);
                engine.Limiter = false;
                engine.Reverse = 0f;
                engine.Drive(heldRevs, load, engineVolume * engineLoudness * EngineLevel * volumeScale * mix);
                return;
            }
            var gearbox = car.Gearbox;
            float throttle = car.Throttle;
            float speed = car.ForwardSpeed;
            // the engine works when pulling the car, goes slack while the clutch is out in a shift
            bool braking = throttle * speed < 0f && Mathf.Abs(speed) > 1f;
            float pull = braking ? 0f : Mathf.Abs(throttle);
            if (car.IsBoosting) pull = 1f;
            float revs = Mathf.InverseLerp(SimEngine.Idle, 1f, car.EngineRpm);
            if (car.HasTireFeedback && !car.UsesDriftHandling && !braking && !car.IsBoosting) pull = car.EngineLoad;
            float drive = gearbox.DriveFactor;

            // drone on the limiter in top gear: the car stays held, the voice fakes shift up, drop and slow climb
            bool electric = car.Tuning != null && car.Tuning.engineSound == EngineSound.Electric;
            if (!electric && car.EngineLimiting && !car.BurnoutBraking && speed > 5f && gearbox.Gear == gearbox.GearCount
                && pull > 0.5f && GameSettings.Limiter == LimiterSound.EndlessShift)
            {
                if (!pretending)
                {
                    pretending = true;
                    pretendRevs = revs;
                    pretendShift = PretendShiftTime;
                    engine.Shift(0.8f);
                }
                if (pretendShift > 0f)
                {
                    pretendShift -= dt;
                    pretendRevs = Mathf.MoveTowards(pretendRevs, PretendDrop, dt * 2.5f);
                    drive = 0f;
                }
                else
                {
                    pretendRevs += dt * PretendClimb;
                    drive = 1f;
                    if (pretendRevs >= PretendTop)
                    {
                        pretendShift = PretendShiftTime;
                        engine.Shift(0.8f);
                    }
                }
                revs = pretendRevs;
            }
            else if (pretending)
            {
                pretendRevs = Mathf.MoveTowards(pretendRevs, revs, dt * 1.5f);
                revs = pretendRevs;
                if (Mathf.Abs(pretendRevs - Mathf.InverseLerp(SimEngine.Idle, 1f, car.EngineRpm)) < 0.01f) pretending = false;
            }

            // an upshift on the gas knocks through the body; a lift, a downshift or a kick out of reverse doesn't
            int gear = gearbox.Gear;
            if (!electric && gear > lastGear && lastGear >= 1 && pull > 0.3f) engine.Shift(0.5f + 0.5f * pull);
            lastGear = gear;
            engine.Reverse = !electric && gear == -1 ? Mathf.Clamp01(-speed / ReverseWhineFull) : 0f;

            load = Mathf.MoveTowards(load, pull * drive, dt * 6f);
            // opt-in limiter stutter
            engine.Limiter = !electric && car.EngineLimiting && GameSettings.Limiter == LimiterSound.Limiter;

            // night hunt's Alt shuts the exhaust
            float muffle = car.IsMuffled ? MuffledEngine : 1f;
            engine.Drive(revs, load, engineVolume * engineLoudness * EngineLevel * volumeScale * muffle * mix);
        }

        // ---- start-up on a new model: starter, catch, settle, one blip; in the menu's garage the key goes off again ----
        CarTuning shownTuning;
        float awakeAt, showStart = -100f;
        bool showFromCold;
        // seconds into the show: the starter turns it over, it catches and flares, settles, one blip, idles, dies
        const float ShowCatch = 0.55f, ShowSettle = 0.95f, ShowBlip = 1.35f, ShowBlipTop = 1.6f, ShowIdle = 2.25f, ShowOff = 3.1f, ShowEnd = 3.5f;

        void StartShow(CarTuning tuning)
        {
            bool electric = tuning.engineSound == EngineSound.Electric;
            showFromCold = EnginesOff;
            // a running engine (the room) or an electric one has nothing to crank: straight to the blip
            showStart = Time.unscaledTime - (showFromCold && !electric ? 0f : ShowSettle);
            if (showFromCold && !electric) SoundBank.PlayAt(SoundBank.EngineStarter, transform.position, 0.55f * volumeScale);
        }

        bool UpdateShow(float dt)
        {
            float t = Time.unscaledTime - showStart;
            float end = showFromCold ? ShowEnd : ShowIdle;
            if (t < 0f || t >= end) return false;
            float revs = 0f, pull = 0f, level = 1f;
            if (t < ShowCatch) level = 0f;
            else if (t < ShowSettle)
            {
                // catches with a flare, a little over the idle
                float u = (t - ShowCatch) / (ShowSettle - ShowCatch);
                revs = 0.32f * Mathf.Sin(Mathf.Min(1f, u * 1.6f) * Mathf.PI * 0.5f) * (1f - Mathf.SmoothStep(0f, 1f, (u - 0.5f) * 2f));
                pull = 0.5f * (1f - u);
                level = Mathf.Clamp01((t - ShowCatch) / 0.05f);
            }
            else if (t < ShowBlip) revs = 0.02f;
            else if (t < ShowBlipTop)
            {
                revs = 0.62f * Mathf.SmoothStep(0f, 1f, (t - ShowBlip) / (ShowBlipTop - ShowBlip));
                pull = 1f;
            }
            else if (t < ShowIdle) revs = 0.62f * Mathf.Exp(-(t - ShowBlipTop) / 0.18f);
            else if (t >= ShowOff) level = 1f - Mathf.Clamp01((t - ShowOff) / (ShowEnd - ShowOff));
            float mix = EngineMix(dt);
            load = Mathf.MoveTowards(load, pull, dt * 10f);
            engine.Limiter = false;
            engine.Reverse = 0f;
            engine.Drive(revs, load, engineVolume * engineLoudness * EngineLevel * volumeScale * mix * level);
            return true;
        }

        void UpdateTires(float dt)
        {
            if (dt <= 0f) return;
            bool heavy = car.Tuning != null && car.Tuning.massScale >= 1.3f;
            float volume = tireVolume * (car.IsBoosting ? 0.8f : 1f) * volumeScale;
            float yaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(lastYaw, yaw) * Mathf.Deg2Rad / dt;
            lastYaw = yaw;

            var road = Surfaces.DriveSurfaces.Default;
            float carSpeed = car.Velocity.magnitude;
            roll.Begin(carSpeed);
            if (car.GroundedWheelCount == 0)
            {
                tires.Update(0f, 0f, 1f, 0, heavy, volume, dt);
                roll.End(volume, dt);
                return;
            }

            if (car.HasTireFeedback)
            {
                float slip = 0f, rubSpeed = 0f, load = 1f, loudest = -1f;
                int sliding = 0;
                Vector3 where = Vector3.zero;
                var loudGround = road;
                foreach (var wheel in car.Wheels)
                {
                    roll.CountWheel();
                    if (!wheel.grounded) continue;
                    var ground = wheel.surface ? wheel.surface : road;
                    roll.Add(ground, Mathf.Max(Mathf.Abs(wheel.rollingSpeed), carSpeed), wheel.combinedSlip);
                    if (wheel.combinedSlip > 1f) sliding++;
                    float worked = wheel.combinedSlip * (0.3f + wheel.slipSpeed);
                    if (worked <= loudest) continue;
                    loudest = worked;
                    slip = wheel.combinedSlip;
                    rubSpeed = wheel.slipSpeed;
                    load = wheel.loadShare;
                    loudGround = ground;
                    where = transform.InverseTransformPoint(wheel.anchor.position)
                            - Vector3.up * (wheel.suspensionLength + car.WheelRadius);
                }
                tires.Place(where, dt);
                tires.SurfaceScale = loudGround.tireSqueal;
                tires.Update(slip, rubSpeed, load, sliding, heavy, volume, dt);
                roll.End(volume, dt);
                return;
            }

            // proxy: estimate from movement, the rear axle's sideways slide
            Vector3 v = car.Velocity;
            float forward = Vector3.Dot(v, transform.forward);
            float side = Vector3.Dot(v, transform.right) - yawRate * rearAxleOffset;
            float peakSlipAngle = car.Sim != null ? car.Sim.Profile.peakSlipAngleDeg : 7f;
            float slipAngle = Mathf.Atan2(Mathf.Abs(side), Mathf.Max(Mathf.Abs(forward), 2f)) * Mathf.Rad2Deg;
            float lateralSlip = slipAngle / peakSlipAngle;

            // speed trails 0.25 s behind since a proxy's comes in steps
            trailingSpeed = Mathf.Lerp(trailingSpeed, forward, 1f - Mathf.Exp(-dt / 0.25f));
            float longAccel = Mathf.Abs(forward - trailingSpeed) / 0.25f;
            float grip = (car.Sim != null ? car.Sim.Profile.tireFriction : 1.15f) * 9.81f;
            float longSlip = longAccel > 0.6f * grip ? 0.8f + 0.5f * Mathf.InverseLerp(0.6f * grip, grip, longAccel) : 0f;

            float estimate = Mathf.Max(lateralSlip, longSlip);
            float rub = Mathf.Abs(side) + (longSlip > 0f ? 1.5f : 0f);
            int wheelsSliding = estimate > 1f ? Mathf.Clamp(car.GroundedWheelCount / 2, 1, 4) : 0;
            float squeal = 0f;
            int onGround = 0;
            foreach (var wheel in car.Wheels)
            {
                roll.CountWheel();
                if (!wheel.grounded) continue;
                var ground = wheel.surface ? wheel.surface : road;
                roll.Add(ground, carSpeed, estimate);
                squeal += ground.tireSqueal;
                onGround++;
            }
            tires.SurfaceScale = onGround > 0 ? squeal / onGround : 1f;
            tires.Place(new Vector3(0f, 0f, lateralSlip >= longSlip ? -rearAxleOffset : 0f), dt);
            tires.Update(estimate, rub, 1f, wheelsSliding, heavy, volume, dt);
            roll.End(volume, dt);
        }
    }
}

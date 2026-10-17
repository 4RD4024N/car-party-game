using System.Collections.Generic;
using System.Linq;
using System.Text;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Modes
{
    /// <summary>
    /// A dyno run as a quick-time event. Every car sits on its own rollers; keys to press come up one after another
    /// on the screen, each a little quicker than the last. The right key in time raises the car's dyno power (with a
    /// growing streak bonus); the wrong one, or none in time, costs one of three tries. Three misses and your run is
    /// over. Most power when every run is over (or time is up) takes the round.
    /// The keys are read on each player's own machine, which reports its power and misses to the host (the host
    /// trusts it, like the touches of the ball); bots are played by the host.
    /// </summary>
    public class DynoMode : GameMode
    {
        [Header("Dyno hall")]
        [SerializeField] Vector3 center = new(0f, 300f, 400f);
        [SerializeField] float bayWidth = 7f;

        [Header("Rules")]
        [SerializeField] int lives = 3;
        [Tooltip("Seconds for the first key; each right key leaves a little less.")]
        [SerializeField] float firstWindow = 1.6f;
        [SerializeField] float fastestWindow = 0.42f;
        [Tooltip("Each right key multiplies the time for the next by this.")]
        [SerializeField] float speedUp = 0.955f;
        [SerializeField] int powerPerKey = 12;

        /// <summary>The keys, as shown, and the key that answers each (arrows answer the W A S D ones too).</summary>
        static readonly string[] KeyNames = { "W", "A", "S", "D", "J", "K", "L" };
        static readonly Key[][] KeyAnswers =
        {
            new[] { Key.W, Key.UpArrow }, new[] { Key.A, Key.LeftArrow }, new[] { Key.S, Key.DownArrow },
            new[] { Key.D, Key.RightArrow }, new[] { Key.J }, new[] { Key.K }, new[] { Key.L },
        };
        static readonly Key[] AllKeys = KeyAnswers.SelectMany(k => k).ToArray();

        // ---- Host ----
        class Run
        {
            public int power;
            public int misses;
            public bool done;
            // Bots only:
            public float window, nextAt;
            public int streak;
        }
        readonly Dictionary<NetworkPlayer, Run> runs = new();
        bool playing;

        // ---- Local run (this machine's player) ----
        readonly List<int> queue = new();
        System.Random localRandom;
        float localWindow, localDeadline;
        int localPower, localMisses, localStreak;
        bool localActive, localStarted, localDone;
        float flashGood, flashBad;
        GameState lastState = GameState.Lobby;

        // ---- Hall ----
        Transform root;
        readonly List<Transform> rollers = new();
        readonly List<Transform> fanRotors = new();
        TextMesh screenLeaderLabel;
        const float RollerDiameter = 0.5f, RollerLength = 2.4f;
        /// <summary>The rollers' axles above the floor: the cars stand on them, wheels on top (they have colliders).</summary>
        const float RollerHeight = 0.18f;
        const float RollerAxleOffset = 1.25f; // from the bay's middle, with no car in it
        const float BayMeterMaxWidth = 4.5f;

        /// <summary>One bay's car on the rollers, as every machine shows it.</summary>
        class Bay
        {
            public ulong owner = ulong.MaxValue;
            public int power;
            public float revs, blip, nextPuff;
            public ParticleSystem smoke;
            public TextMesh nameLabel;
            public TextMesh hpLabel;
            public Transform barFill;
            public Renderer barRenderer;
        }
        readonly Bay[] bays = new Bay[8];
        // Cars whose wheels the hall spins (cleared when they leave it).
        readonly HashSet<CarController> onRollers = new();
        readonly HashSet<CarController> stillOnRollers = new();
        /// <summary>Revs at idle and the most the dyno takes the engines to; how much power brings them a long way up.</summary>
        const float DynoIdleRevs = 0.06f, DynoTopRevs = 0.93f, RevsPower = 900f;
        /// <summary>How quickly the revs follow the power (share of the range a second): slowly, a run's worth.</summary>
        const float RevsClimb = 0.12f;
        /// <summary>Tread speed (m/s) at the top revs: the wheels and rollers a blur.</summary>
        const float TopTreadSpeed = 42f;

        // ---- Key strip slide ----
        float slideStart, slideTime;
        /// <summary>How far the strip moves for one key (em): from one key's place to the next.</summary>
        const float KeySlotEm = 2.4f;

        public override string DisplayName => "DYNO";
        public override string Instructions => "Ekrandaki tuşlara sırayla bas! Doğru tuş gücü artırır, 3 hatada biter.";
        public override bool IsRoundOver => TimeRemaining <= 0f || (playing && runs.Count > 0 && runs.Values.All(r => r.done));

        public override string Status
        {
            get
            {
                var leader = runs.Where(r => r.Key).OrderByDescending(r => r.Value.power).FirstOrDefault();
                string lead = leader.Key ? $"Lider: {leader.Key.DisplayName} {leader.Value.power} HP" : "Lider yok";
                return $"{lead}   ·   Devam eden: {runs.Values.Count(r => !r.done)}   ·   {Seconds(TimeRemaining)} sn";
            }
        }

        protected override bool BuildsMap => true;
        protected override void BuildMap() => BuildHall();

        protected override void ClearMap()
        {
            ReleaseCars(clearAll: true);
            if (root) Destroy(root.gameObject);
            root = null;
            rollers.Clear();
            fanRotors.Clear();
            screenLeaderLabel = null;
            for (int i = 0; i < bays.Length; i++) bays[i] = null;
        }

        // ================= Hall (every machine) =================

        void BuildHall()
        {
            root = ArenaKit.Root("DynoHall");
            float width = bayWidth * 8f + 6f;
            ArenaKit.Box(root, "Floor", center - Vector3.up * 0.5f, new Vector3(width, 1f, 30f), new Color(0.28f, 0.29f, 0.32f), art: "DynoFloor");
            ArenaKit.Box(root, "BackWall", center + new Vector3(0f, 5f, 12f), new Vector3(width, 10f, 1f), new Color(0.16f, 0.17f, 0.2f), art: "DynoWall");
            // On top of the wall, clear of the DYNO sign on it.
            ArenaKit.Box(root, "Screen", center + new Vector3(0f, 12.1f, 11.6f), new Vector3(width * 0.8f, 4f, 0.2f), new Color(0.1f, 0.6f, 0.95f),
                collider: false, art: "DynoScreen");
            ArenaKit.Label(root, "ScreenHeader", center + new Vector3(0f, 13.25f, 11.42f), Quaternion.identity,
                "DYNO TELEMETRİ   ·   CANLI GÜÇ SIRALAMASI", 0.13f, new Color(0.62f, 0.95f, 1f));
            screenLeaderLabel = ArenaKit.Label(root, "ScreenLeader", center + new Vector3(0f, 11.85f, 11.42f), Quaternion.identity,
                "DYNO HAZIR", 0.23f, new Color(1f, 0.89f, 0.48f));

            for (int bay = 0; bay < 8; bay++)
            {
                Vector3 c = BayCenter(bay);
                ArenaKit.Box(root, "Bay", c + Vector3.up * 0.01f, new Vector3(bayWidth - 1.2f, 0.02f, 7f), new Color(0.95f, 0.75f, 0.1f),
                    collider: false, art: "DynoBay");
                // A roller under each axle, rear then front. The car stands on them, and they follow its own wheelbase
                // (UpdateBays), so every model's wheels sit right on top of them.
                for (int axle = -1; axle <= 1; axle += 2)
                {
                    var roller = ArenaKit.Cylinder(root, "Roller", c + new Vector3(0f, RollerHeight, axle * RollerAxleOffset),
                        RollerDiameter, RollerLength, new Color(0.7f, 0.72f, 0.75f), collider: true, art: "DynoRoller");
                    roller.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                    rollers.Add(roller.transform);
                }

                // Industrial radiator cooling fan unit in front of each bay.
                ArenaKit.Box(root, "FanStand", c + new Vector3(0f, 0.8f, 4.3f), new Vector3(1.8f, 1.6f, 1.0f),
                    new Color(0.23f, 0.24f, 0.27f), collider: false, art: "DynoFanStand");
                var fanRotor = ArenaKit.Box(root, "FanRotor", c + new Vector3(0f, 0.88f, 4.3f), new Vector3(1.1f, 1.1f, 0.24f),
                    new Color(0.95f, 0.54f, 0.12f), collider: false, art: "DynoFanRotor");
                fanRotors.Add(fanRotor.transform);

                // Per-bay live telemetry board on the back wall directly ahead of the car.
                ArenaKit.Box(root, "BayBoard", c + new Vector3(0f, 2.85f, 11.46f), new Vector3(5.2f, 2.2f, 0.06f),
                    new Color(0.09f, 0.11f, 0.15f), collider: false);
                ArenaKit.Box(root, "BayMeterBg", c + new Vector3(0f, 2.08f, 11.42f), new Vector3(BayMeterMaxWidth + 0.16f, 0.34f, 0.06f),
                    new Color(0.04f, 0.05f, 0.07f), collider: false);
                var fillGo = ArenaKit.Box(root, "BayMeterFill", c + new Vector3(-BayMeterMaxWidth * 0.5f + 0.04f, 2.08f, 11.39f),
                    new Vector3(0.08f, 0.24f, 0.06f), new Color(0.16f, 0.72f, 1f), collider: false);

                var b = new Bay
                {
                    nameLabel = ArenaKit.Label(root, $"BayName_{bay}", c + new Vector3(0f, 3.45f, 11.38f), Quaternion.identity,
                        $"BÖLME {bay + 1}", 0.095f, new Color(0.75f, 0.78f, 0.84f)),
                    hpLabel = ArenaKit.Label(root, $"BayHp_{bay}", c + new Vector3(0f, 2.75f, 11.38f), Quaternion.identity,
                        "0 HP", 0.15f, Color.white),
                    barFill = fillGo.transform,
                    barRenderer = fillGo.GetComponent<Renderer>(),
                };
                bays[bay] = b;

                // Side posts between the bays.
                ArenaKit.Box(root, "Post", c + new Vector3(bayWidth * 0.5f, 1f, 0f), new Vector3(0.3f, 2f, 6f), new Color(0.35f, 0.36f, 0.4f), art: "DynoPost");
            }
        }

        Vector3 BayCenter(int bay) => center + Vector3.right * ((bay - 3.5f) * bayWidth);

        void Update()
        {
            var gm = GameManager.Instance;
            bool mine = gm && gm.IsSpawned && gm.Mode == this;
            var state = mine ? gm.State : GameState.Lobby;
            UpdateBays(mine, state);
            if (state != lastState)
            {
                // A new run with every round of this mode (its countdown, or straight into play for a late look).
                if (state == GameState.Countdown || (state == GameState.Playing && lastState != GameState.Countdown)) ResetLocal();
                if (state is not (GameState.Countdown or GameState.Playing)) localActive = false;
                lastState = state;
            }
            if (state == GameState.Playing && localActive) PlayLocal();
        }

        /// <summary>
        /// Each bay's car on its rollers, on every machine from the replicated power: the rollers under its own axles,
        /// the engine revving higher as the power grows (slowly, with a flick of the revs on every key), the wheels and
        /// rollers turning with it, the cooling fan ramping up, and the wall telemetry updating live.
        /// </summary>
        void UpdateBays(bool mine, GameState state)
        {
            // The hall is up only while the dyno is played on (BuildMap).
            if (rollers.Count < 16 || !mine)
            {
                ReleaseCars(clearAll: true);
                return;
            }
            float dt = Time.deltaTime;
            bool running = state == GameState.Playing;
            stillOnRollers.Clear();

            NetworkPlayer topPlayer = null;
            int topPower = 0;
            foreach (var p in NetworkPlayer.All)
            {
                if (p && p.ModeValue > topPower)
                {
                    topPower = p.ModeValue;
                    topPlayer = p;
                }
            }
            if (screenLeaderLabel)
            {
                screenLeaderLabel.text = topPlayer
                    ? $"LİDER: {topPlayer.DisplayName.ToUpperInvariant()}   ·   {topPower} HP"
                    : (running ? "TEST BAŞLADI — GAZA BAS!" : "DYNO HAZIR");
            }

            for (int bay = 0; bay < 8; bay++)
            {
                var b = bays[bay];
                var player = NetworkPlayer.All.FirstOrDefault(p => p && BayOf(p) == bay);
                var car = player ? player.Car : null;
                float tread = 0f;
                float revs = 0f;
                int power = player ? player.ModeValue : 0;
                if (car && car.IsInWorld && InBay(car, bay))
                {
                    if (b.owner != player.NetworkObjectId)
                    {
                        b.owner = player.NetworkObjectId;
                        b.power = power;
                        b.revs = b.blip = 0f;
                    }
                    // Each key's horsepower: a quick flick of the revs, settling back.
                    if (power > b.power) b.blip = Mathf.Min(0.18f, b.blip + 0.07f);
                    b.power = power;
                    b.blip = Mathf.MoveTowards(b.blip, 0f, dt * 0.3f);
                    float target = running ? DynoIdleRevs + (DynoTopRevs - DynoIdleRevs) * (1f - Mathf.Exp(-power / RevsPower)) : 0f;
                    b.revs = Mathf.MoveTowards(b.revs, target, dt * RevsClimb);
                    revs = Mathf.Clamp01(b.revs + b.blip);

                    // Heard (and turning) while running, and on the way back down after it.
                    if (running || revs > 0.01f)
                    {
                        var audio = car.GetComponent<CarAudio>();
                        if (audio) audio.HoldEngine(revs, running ? 0.6f + 2f * b.blip : 0f);
                        tread = running ? Mathf.Max(revs, 0.05f) * TopTreadSpeed : revs * TopTreadSpeed;
                        car.StandInTreadSpeed = tread;
                        onRollers.Add(car);
                        stillOnRollers.Add(car);
                    }
                    PlaceRollers(bay, car);
                    if (running) Smoke(b, car, revs);
                }
                else PlaceRollers(bay, null);

                // A roller turns against the tyre on top of it (Self up: the world's -X after its quarter turn).
                for (int axle = 0; axle < 2; axle++)
                    rollers[bay * 2 + axle].Rotate(Vector3.up, tread / (RollerDiameter * 0.5f) * Mathf.Rad2Deg * dt, Space.Self);

                // Cooling fan rotor spins with the bay's revs.
                if (bay < fanRotors.Count && fanRotors[bay])
                {
                    float fanDegPerSec = (player ? 180f : 45f) + revs * 960f;
                    fanRotors[bay].Rotate(Vector3.forward, fanDegPerSec * dt, Space.Self);
                }

                UpdateBayTelemetry(bay, b, player, power, revs, topPlayer && player == topPlayer && topPower > 0);
            }
            ReleaseCars(clearAll: false);
        }

        void UpdateBayTelemetry(int bay, Bay b, NetworkPlayer player, int power, float revs, bool isLeader)
        {
            if (b == null) return;
            Vector3 c = BayCenter(bay);
            if (b.nameLabel)
            {
                if (player)
                {
                    b.nameLabel.text = isLeader ? $"★ #1 {player.DisplayName}" : player.DisplayName;
                    b.nameLabel.color = isLeader ? new Color(1f, 0.88f, 0.35f) : new Color(0.88f, 0.91f, 0.96f);
                }
                else
                {
                    b.nameLabel.text = $"BÖLME {bay + 1}";
                    b.nameLabel.color = new Color(0.48f, 0.51f, 0.58f);
                }
            }
            if (b.hpLabel)
            {
                int rpm = player ? Mathf.RoundToInt(Mathf.Lerp(900f, 8800f, revs)) : 0;
                b.hpLabel.text = player ? $"{power} HP  ·  {rpm} RPM" : "BOŞ";
                b.hpLabel.color = isLeader ? new Color(1f, 0.92f, 0.45f)
                    : revs > 0.72f ? new Color(1f, 0.42f, 0.28f)
                    : Color.white;
            }
            if (b.barFill)
            {
                float fillShare = player ? Mathf.Clamp01(power / 750f) : 0.02f;
                float width = Mathf.Max(0.08f, fillShare * BayMeterMaxWidth);
                b.barFill.position = c + new Vector3((-BayMeterMaxWidth + width) * 0.5f, 2.08f, 11.39f);
                b.barFill.localScale = new Vector3(width, 0.24f, 0.06f);
                if (b.barRenderer)
                {
                    Color barColor = fillShare < 0.4f
                        ? Color.Lerp(new Color(0.16f, 0.72f, 1f), new Color(0.3f, 0.95f, 0.42f), fillShare / 0.4f)
                        : Color.Lerp(new Color(0.95f, 0.76f, 0.18f), new Color(1f, 0.28f, 0.22f), (fillShare - 0.4f) / 0.6f);
                    b.barRenderer.sharedMaterial = ArenaKit.Lit(barColor);
                }
            }
        }

        bool InBay(CarController car, int bay)
        {
            Vector3 d = car.transform.position - BayCenter(bay);
            return Mathf.Abs(d.x) < bayWidth * 0.5f && Mathf.Abs(d.z) < 6f && Mathf.Abs(d.y) < 4f;
        }

        /// <summary>The bay's rollers under the car's rear and front axles (straight across, at their own height).</summary>
        void PlaceRollers(int bay, CarController car)
        {
            Vector3 c = BayCenter(bay);
            Vector3 rear = c + Vector3.back * RollerAxleOffset, front = c + Vector3.forward * RollerAxleOffset;
            if (car)
            {
                Vector3 f = Vector3.zero, r = Vector3.zero;
                int nf = 0, nr = 0;
                foreach (var wheel in car.Wheels)
                {
                    if (!wheel.anchor) continue;
                    if (wheel.steers) { f += wheel.anchor.position; nf++; }
                    else { r += wheel.anchor.position; nr++; }
                }
                if (nf > 0 && nr > 0)
                {
                    front = f / nf;
                    rear = r / nr;
                }
            }
            float y = c.y + RollerHeight;
            rollers[bay * 2].position = new Vector3(rear.x, y, rear.z);
            rollers[bay * 2 + 1].position = new Vector3(front.x, y, front.z);
        }

        /// <summary>Now and then a light puff of tyre smoke off the rear wheels, more often the higher the revs.</summary>
        void Smoke(Bay b, CarController car, float revs)
        {
            if (revs < 0.2f || Time.time < b.nextPuff) return;
            b.nextPuff = Time.time + Random.Range(1.5f, 4f) / (0.4f + revs);
            if (!b.smoke) b.smoke = CreateSmoke(car);
            if (!b.smoke) return;
            foreach (var wheel in car.Wheels)
            {
                if (!wheel.anchor || wheel.steers) continue;
                Vector3 contact = wheel.anchor.position - car.transform.up * (wheel.suspensionLength + car.WheelRadius);
                var puff = new ParticleSystem.EmitParams
                {
                    position = contact + car.transform.forward * -0.3f,
                    applyShapeToPosition = true,
                };
                b.smoke.Emit(puff, Random.Range(2, 5));
            }
        }

        ParticleSystem CreateSmoke(CarController car)
        {
            var fx = car.GetComponent<CarParty.Fx.CarFx>();
            var material = fx ? fx.SmokeMaterial : null;
            if (!material || !root) return null;
            var go = new GameObject("DynoSmoke");
            go.transform.SetParent(root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startColor = new Color(0.85f, 0.85f, 0.87f, 0.28f);
            main.gravityModifier = -0.08f;
            main.maxParticles = 60;
            var emission = ps.emission;
            emission.enabled = false; // puffs only (Emit)
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.2f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            ps.Play();
            return ps;
        }

        /// <summary>Wheels back to their own spin for the cars no longer on the rollers (or all of them).</summary>
        void ReleaseCars(bool clearAll)
        {
            if (onRollers.Count == 0) return;
            foreach (var car in onRollers)
                if (car && (clearAll || !stillOnRollers.Contains(car))) car.StandInTreadSpeed = 0f;
            if (clearAll) onRollers.Clear();
            else onRollers.IntersectWith(stillOnRollers);
        }

        int BayOf(NetworkPlayer player)
        {
            var ordered = NetworkPlayer.All;
            for (int i = 0; i < ordered.Count; i++) if (ordered[i] == player) return i % 8;
            return 0;
        }

        // ================= The local run =================

        void ResetLocal()
        {
            var local = NetworkPlayer.Local;
            localActive = local;
            if (!local) return;
            localRandom = new System.Random(System.Environment.TickCount ^ (int)local.NetworkObjectId);
            queue.Clear();
            for (int i = 0; i < 4; i++) queue.Add(localRandom.Next(KeyNames.Length));
            localWindow = firstWindow;
            localPower = localMisses = localStreak = 0;
            localStarted = localDone = false;
            slideTime = 0f;
        }

        void PlayLocal()
        {
            var local = NetworkPlayer.Local;
            if (!local || localDone || CarInput.Blocked) return;
            if (!localStarted)
            {
                // The first key's clock starts with the round, not the countdown.
                localStarted = true;
                localDeadline = Time.time + localWindow;
            }

            int pressed = PressedKey();
            if (pressed >= 0)
            {
                if (pressed == queue[0]) Hit();
                else Miss();
            }
            else if (Time.time > localDeadline)
            {
                Miss();
            }
        }

        static int PressedKey()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return -1;
            for (int i = 0; i < KeyAnswers.Length; i++)
                foreach (var key in KeyAnswers[i])
                    if (keyboard[key].wasPressedThisFrame) return i;
            return -1;
        }

        void Hit()
        {
            localStreak++;
            localPower += powerPerKey + Mathf.Min(localStreak, 20) * 2;
            flashGood = Time.time;
            CameraShake.Add(0.08f);
            SoundBank.Play2D(SoundBank.Beep, 0.35f);
            Next();
            localWindow = Mathf.Max(fastestWindow, localWindow * speedUp);
            localDeadline = Time.time + localWindow;
            NetworkPlayer.Local.ReportToMode(localPower, localMisses);
        }

        void Miss()
        {
            localStreak = 0;
            localMisses++;
            flashBad = Time.time;
            CameraShake.Add(0.25f);
            Next();
            if (localMisses >= lives) localDone = true;
            localDeadline = Time.time + localWindow;
            NetworkPlayer.Local.ReportToMode(localPower, localMisses);
        }

        void Next()
        {
            queue.RemoveAt(0);
            queue.Add(localRandom.Next(KeyNames.Length));
            // The strip slides one key along: quicker as the keys come quicker.
            slideStart = Time.time;
            slideTime = Mathf.Clamp(localWindow * 0.3f, 0.06f, 0.24f);
        }

        public override (string main, string sub) CenterText(NetworkPlayer local)
        {
            if (!localActive) return base.CenterText(local);
            string hearts = new string('♥', Mathf.Max(0, lives - localMisses)) + new string('♡', Mathf.Min(lives, localMisses));
            if (localDone) return ($"{localPower} HP", $"Koşun bitti!   {hearts}");

            bool good = Time.time - flashGood < 0.15f, bad = Time.time - flashBad < 0.3f;
            string colour = bad ? "#FF4A3D" : good ? "#5CFF7A" : "#FFFFFF";
            // Sliding in from the right after each key: the strip starts a key's width over and eases into place (a
            // lead space of twice that moves a centred line by it), the newest key fading in at the end.
            float t = slideTime > 0f ? Mathf.Clamp01((Time.time - slideStart) / slideTime) : 1f;
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            float lead = 2f * KeySlotEm * (1f - eased);
            var text = new StringBuilder();
            if (lead > 0.01f) text.Append("<space=").Append(lead.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)).Append("em>");
            text.Append($"<size=150%><color={colour}>[ {KeyNames[queue[0]]} ]</color></size>");
            for (int i = 1; i < queue.Count; i++)
            {
                string alpha = i == queue.Count - 1 ? $"<alpha=#{Mathf.RoundToInt(eased * 255f):X2}>" : "";
                text.Append($"  <color=#8A8F99>{alpha}{KeyNames[queue[i]]}</color>");
            }

            float left = Mathf.Clamp01((localDeadline - Time.time) / Mathf.Max(0.05f, localWindow));
            int bars = Mathf.RoundToInt(left * 12f);
            string timer = new string('█', bars) + new string('░', 12 - bars);
            return (text.ToString(), $"{localPower} HP   ·   {hearts}   ·   Seri x{localStreak}\n{timer}");
        }

        public override bool CameraPose(Transform target, out Vector3 position, out Quaternion rotation, out float fieldOfView)
        {
            if (!target)
            {
                position = default;
                rotation = Quaternion.identity;
                fieldOfView = 60f;
                return false;
            }
            int bay = Mathf.Clamp(Mathf.RoundToInt((target.position.x - center.x) / bayWidth + 3.5f), 0, 7);
            Vector3 anchor = BayCenter(bay);
            float revs = bays[bay] != null ? Mathf.Clamp01(bays[bay].revs + bays[bay].blip) : 0f;
            // Angle slightly from the outer edge of the bay toward the hall centre so neighbouring cars, the cooling fan,
            // and the wall telemetry stay in frame together.
            float side = bay < 4 ? -1f : 1f;
            float sway = Mathf.Sin(Time.time * 0.55f) * 0.25f;
            float vib = revs * revs * 0.032f;
            Vector3 rumble = new(Mathf.Sin(Time.time * 47f) * vib, Mathf.Cos(Time.time * 61f) * vib, 0f);
            position = anchor + new Vector3(side * 2.15f + sway, 2.05f - revs * 0.16f, -5.6f + revs * 0.35f) + rumble;
            Vector3 lookAt = anchor + new Vector3(-side * 0.55f, 1.72f + revs * 0.15f, 3.4f);
            rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
            fieldOfView = 56f + revs * 8f;
            return true;
        }

        // ================= Round (host) =================

        public override Pose GetSpawnPose(int slot)
        {
            int index = 0;
            var all = NetworkPlayer.All;
            for (int i = 0; i < all.Count; i++) if (all[i].Slot == slot) index = i;
            // Dropped onto the rollers (their tops 0.43 m up), wheels on top of them.
            Vector3 position = BayCenter(index % 8) + Vector3.up * 1.1f;
            return new Pose(position, Quaternion.LookRotation(Vector3.forward));
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            runs.Clear();
            playing = false;
            foreach (var p in players)
            {
                runs[p] = new Run { window = firstWindow };
                p.SetModeValue(0);
            }
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            // On the rollers: nobody drives off (the keys are read apart from the car's controls).
            foreach (var p in Players) if (p) p.SetInputEnabled(false);
            float now = Time.time;
            foreach (var run in runs.Values) run.nextAt = now + firstWindow * 0.8f;
        }

        public override void OnPlayerReport(NetworkPlayer player, int power, int misses)
        {
            if (!playing || !runs.TryGetValue(player, out var run) || run.done || player.IsBot) return;
            // Believed, within reason: power only goes up, and not faster than the keys allow.
            run.power = Mathf.Clamp(power, run.power, run.power + 200);
            run.misses = Mathf.Clamp(misses, run.misses, lives);
            run.done = run.misses >= lives;
            player.SetModeValue(run.power);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            if (!playing) return;
            float now = Time.time;
            // Bots: each key right or wrong by a chance that drops as the keys come quicker.
            foreach (var pair in runs)
            {
                var bot = pair.Key;
                var run = pair.Value;
                if (!bot || !bot.IsBot || run.done || now < run.nextAt) continue;
                float chance = Mathf.Lerp(0.6f, 0.97f, Mathf.InverseLerp(fastestWindow, firstWindow, run.window));
                if (Random.value < chance)
                {
                    run.streak++;
                    run.power += powerPerKey + Mathf.Min(run.streak, 20) * 2;
                    run.window = Mathf.Max(fastestWindow, run.window * speedUp);
                }
                else
                {
                    run.streak = 0;
                    run.misses++;
                    run.done = run.misses >= lives;
                }
                run.nextAt = now + run.window * Random.Range(0.45f, 0.9f);
                bot.SetModeValue(run.power);
            }
        }

        public override void OnPlayerLeft(NetworkPlayer player) => runs.Remove(player);

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            int best = runs.Count > 0 ? runs.Values.Max(r => r.power) : 0;
            if (best <= 0) return new List<NetworkPlayer>();
            return runs.Where(r => r.Key && r.Value.power == best).Select(r => r.Key).ToList();
        }

        public override string DescribeForPlayer(NetworkPlayer player) => $"Dyno gücün: {player.ModeValue} HP";
    }
}

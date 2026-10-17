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
        [SerializeField] float bayWidth = 4.6f;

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
        int builtBayCount;
        readonly List<Transform> rollers = new();
        readonly List<Transform> fanRotors = new();
        TextMesh qteKeysLabel, qteLeftLabel, qteRightLabel;
        Transform qteTimerFill;
        Renderer qteTimerRenderer;
        float currentTimerMaxWidth = 7.6f;
        const float RollerDiameter = 0.5f, RollerLength = 2.4f;
        /// <summary>The rollers' axles above the floor: the cars stand on them, wheels on top (they have colliders).</summary>
        const float RollerHeight = 0.18f;
        const float RollerAxleOffset = 1.25f; // from the bay's middle, with no car in it
        const float ColumnBarMaxHeight = 2.15f;

        /// <summary>One bay's car on the rollers, as every machine shows it.</summary>
        class Bay
        {
            public ulong owner = ulong.MaxValue;
            public int power;
            public float revs, blip, nextPuff, nextSpark, misfireFlash;
            public ParticleSystem smoke;
            public ParticleSystem glow;
            public TextMesh nameLabel;
            public TextMesh hpLabel;
            public Transform barFill;
            public Renderer barRenderer;
            public Renderer stripLeft;
            public Renderer stripRight;
        }
        readonly List<Bay> bays = new();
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
        public override string Instructions => "Karşıdaki dev ekranda çıkan tuşlara sırayla bas! Doğru tuş gücü artırır, 3 hatada biter.";
        public override bool ShowNameTags => false;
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
        protected override void BuildMap() => BuildHall(ActiveBayCount());

        protected override void ClearMap()
        {
            ReleaseCars(clearAll: true);
            if (root) Destroy(root.gameObject);
            root = null;
            builtBayCount = 0;
            rollers.Clear();
            fanRotors.Clear();
            bays.Clear();
            qteKeysLabel = qteLeftLabel = qteRightLabel = null;
            qteTimerFill = null;
            qteTimerRenderer = null;
        }

        static int ActiveBayCount()
        {
            int count = NetworkPlayer.All.Count;
            return Mathf.Clamp(count > 0 ? count : 1, 1, 8);
        }

        void EnsureHallCount(int count)
        {
            if (!MapShown) return;
            if (!root || builtBayCount != count)
            {
                ClearMap();
                BuildHall(count);
            }
        }

        // ================= Hall (every machine) =================

        void BuildHall(int count)
        {
            count = Mathf.Clamp(count, 1, 8);
            builtBayCount = count;
            root = ArenaKit.Root("DynoHall");

            float columnsSpan = count * bayWidth;
            float screenWidth = Mathf.Max(columnsSpan + 2.0f, 18.8f);
            float width = screenWidth + 5.2f;
            currentTimerMaxWidth = Mathf.Min(7.8f, screenWidth * 0.34f);

            ArenaKit.Box(root, "Floor", center - Vector3.up * 0.5f, new Vector3(width, 1f, 28f), new Color(0.28f, 0.29f, 0.32f), art: "DynoFloor");
            ArenaKit.Box(root, "BackWall", center + new Vector3(0f, 6.2f, 11.5f), new Vector3(width, 12.4f, 1f), new Color(0.16f, 0.17f, 0.2f), art: "DynoWall");

            // Single giant stadium screen flush on the back wall, centered on the active bays.
            ArenaKit.Box(root, "Screen", center + new Vector3(0f, 6.6f, 10.9f), new Vector3(screenWidth, 8.8f, 0.2f), new Color(0.08f, 0.13f, 0.22f),
                collider: false, art: "DynoScreen");

            // Upper band: QTE key strip + 3D countdown bar + side status readouts (strictly separated so nothing ever overlaps).
            float sideOffset = screenWidth * 0.33f;
            qteKeysLabel = ArenaKit.Label(root, "QteKeys", center + new Vector3(0f, 9.42f, 10.72f), Quaternion.identity,
                "HAZIR OL!", 0.145f, Color.white);
            qteLeftLabel = ArenaKit.Label(root, "QteLeft", center + new Vector3(-sideOffset, 9.10f, 10.72f), Quaternion.identity,
                "♥ ♥ ♥   ·   SERİ x0", 0.086f, new Color(0.62f, 0.95f, 1f));
            qteRightLabel = ArenaKit.Label(root, "QteRight", center + new Vector3(sideOffset, 9.10f, 10.72f), Quaternion.identity,
                "0 HP", 0.086f, new Color(1f, 0.89f, 0.48f));

            ArenaKit.Box(root, "QteTimerBg", center + new Vector3(0f, 8.36f, 10.75f), new Vector3(currentTimerMaxWidth + 0.16f, 0.28f, 0.04f),
                new Color(0.04f, 0.05f, 0.08f), collider: false);
            var qteFillGo = ArenaKit.Box(root, "QteTimerFill", center + new Vector3(0f, 8.36f, 10.72f), new Vector3(currentTimerMaxWidth, 0.18f, 0.04f),
                new Color(0.3f, 0.95f, 0.48f), collider: false);
            qteTimerFill = qteFillGo.transform;
            qteTimerRenderer = qteFillGo.GetComponent<Renderer>();

            // Vertical dividers framing and separating the active player columns on the screen.
            for (int div = 0; div <= count; div++)
            {
                float x = (div - count * 0.5f) * bayWidth;
                ArenaKit.Box(root, "ColDivider", center + new Vector3(x, 5.5f, 10.76f), new Vector3(0.05f, 4.1f, 0.03f),
                    new Color(0.14f, 0.24f, 0.38f), collider: false);
            }

            for (int bay = 0; bay < count; bay++)
            {
                Vector3 c = BayCenter(bay, count);
                ArenaKit.Box(root, "Bay", c + Vector3.up * 0.01f, new Vector3(bayWidth - 0.6f, 0.02f, 6.6f), new Color(0.95f, 0.75f, 0.1f),
                    collider: false, art: "DynoBay");

                // Dynamic LED floor status strips flanking the bay.
                float stripX = (bayWidth - 0.6f) * 0.5f - 0.12f;
                var stripL = ArenaKit.Box(root, "BayStripL", c + new Vector3(-stripX, 0.03f, 0f), new Vector3(0.12f, 0.03f, 5.8f),
                    new Color(0.16f, 0.72f, 1f), collider: false);
                var stripR = ArenaKit.Box(root, "BayStripR", c + new Vector3(stripX, 0.03f, 0f), new Vector3(0.12f, 0.03f, 5.8f),
                    new Color(0.16f, 0.72f, 1f), collider: false);

                // A roller under each axle, rear then front. The car stands on them, and they follow its own wheelbase
                // (UpdateBays), so every model's wheels sit right on top of them.
                for (int axle = -1; axle <= 1; axle += 2)
                {
                    var roller = ArenaKit.Cylinder(root, "Roller", c + new Vector3(0f, RollerHeight, axle * RollerAxleOffset),
                        RollerDiameter, RollerLength, new Color(0.7f, 0.72f, 0.75f), collider: true, art: "DynoRoller");
                    roller.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                    rollers.Add(roller.transform);
                }

                // Industrial radiator cooling fan unit in front of each bay (compact so it never blocks the giant screen).
                ArenaKit.Box(root, "FanStand", c + new Vector3(0f, 0.68f, 3.85f), new Vector3(1.5f, 1.36f, 0.85f),
                    new Color(0.23f, 0.24f, 0.27f), collider: false, art: "DynoFanStand");
                var fanRotor = ArenaKit.Box(root, "FanRotor", c + new Vector3(0f, 0.75f, 3.85f), new Vector3(0.92f, 0.92f, 0.20f),
                    new Color(0.95f, 0.54f, 0.12f), collider: false, art: "DynoFanRotor");
                fanRotors.Add(fanRotor.transform);

                // Per-bay vertical power bar track and fill inside the lower half of the giant screen.
                ArenaKit.Box(root, "BayMeterBg", c + new Vector3(0f, 5.38f, 10.75f), new Vector3(1.36f, ColumnBarMaxHeight + 0.14f, 0.04f),
                    new Color(0.04f, 0.06f, 0.10f), collider: false);
                var fillGo = ArenaKit.Box(root, "BayMeterFill", c + new Vector3(0f, 4.34f, 10.72f),
                    new Vector3(1.20f, 0.08f, 0.04f), new Color(0.16f, 0.72f, 1f), collider: false);

                var b = new Bay
                {
                    hpLabel = ArenaKit.Label(root, $"BayHp_{bay}", c + new Vector3(0f, 7.02f, 10.70f), Quaternion.identity,
                        "0 HP", 0.082f, Color.white),
                    nameLabel = ArenaKit.Label(root, $"BayName_{bay}", c + new Vector3(0f, 3.78f, 10.70f), Quaternion.identity,
                        $"#{bay + 1}", 0.068f, new Color(0.68f, 0.73f, 0.82f)),
                    barFill = fillGo.transform,
                    barRenderer = fillGo.GetComponent<Renderer>(),
                    stripLeft = stripL.GetComponent<Renderer>(),
                    stripRight = stripR.GetComponent<Renderer>(),
                };
                bays.Add(b);
            }
        }

        Vector3 BayCenter(int bay, int count) => center + Vector3.right * ((bay - (count - 1) * 0.5f) * bayWidth);
        Vector3 BayCenter(int bay) => BayCenter(bay, Mathf.Max(1, builtBayCount));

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
            if (mine) UpdateScreenQte(state);
        }

        /// <summary>
        /// Each bay's car on its rollers, on every machine from the replicated power: the rollers under its own axles,
        /// the engine revving higher as the power grows (slowly, with a flick of the revs on every key), the wheels and
        /// rollers turning with it, chassis torque rock, exhaust backfire &amp; roller sparks, and live screen columns.
        /// </summary>
        void UpdateBays(bool mine, GameState state)
        {
            if (!mine)
            {
                ReleaseCars(clearAll: true);
                return;
            }
            int desiredCount = ActiveBayCount();
            if (builtBayCount != desiredCount || rollers.Count < desiredCount * 2)
            {
                EnsureHallCount(desiredCount);
                if (rollers.Count < desiredCount * 2) return;
            }

            float dt = Time.deltaTime;
            bool running = state == GameState.Playing;
            stillOnRollers.Clear();

            var orderedPlayers = NetworkPlayer.All;
            NetworkPlayer topPlayer = null;
            int topPower = 0;
            foreach (var p in orderedPlayers)
            {
                if (p && p.ModeValue > topPower)
                {
                    topPower = p.ModeValue;
                    topPlayer = p;
                }
            }

            for (int bay = 0; bay < builtBayCount; bay++)
            {
                var b = bays[bay];
                var player = bay < orderedPlayers.Count ? orderedPlayers[bay] : null;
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
                    bool gainedPower = power > b.power;
                    if (gainedPower) b.blip = Mathf.Min(0.22f, b.blip + 0.085f);
                    b.power = power;
                    b.blip = Mathf.MoveTowards(b.blip, 0f, dt * 0.32f);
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

                        // Chassis dyno squat + continuous high-RPM engine torque rock.
                        float squatPitch = -(revs * 1.9f + b.blip * 8.5f);
                        float engineRock = Mathf.Sin(Time.time * (18f + revs * 24f) + bay * 1.3f) * (0.25f + revs * 0.95f);
                        car.StandInBodyTilt = running ? new Vector2(squatPitch, engineRock) : Vector2.zero;

                        if (gainedPower && running)
                        {
                            car.KickBodyLean(-24f - revs * 12f, Random.Range(-14f, 14f));
                            Smoke(b, car, revs, burst: true);
                            if (revs > 0.22f) EmitBackfire(b, car, revs);
                        }

                        onRollers.Add(car);
                        stillOnRollers.Add(car);
                    }
                    PlaceRollers(bay, car);
                    if (running)
                    {
                        Smoke(b, car, revs, burst: false);
                        EmitHighLoadFx(b, car, revs);
                    }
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

        static string ClipName(string raw, int maxChars)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            return raw.Length <= maxChars ? raw : raw.Substring(0, maxChars - 1) + "…";
        }

        void UpdateBayTelemetry(int bay, Bay b, NetworkPlayer player, int power, float revs, bool isLeader)
        {
            if (b == null) return;
            Vector3 c = BayCenter(bay);
            bool isLocal = player && player == NetworkPlayer.Local;
            if (b.nameLabel)
            {
                if (player)
                {
                    string shortName = ClipName(player.DisplayName, 9);
                    b.nameLabel.text = isLocal ? $"▸ {shortName}" : shortName;
                    b.nameLabel.color = isLeader ? new Color(1f, 0.88f, 0.35f)
                        : isLocal ? new Color(0.45f, 0.95f, 1f)
                        : new Color(0.85f, 0.89f, 0.95f);
                }
                else
                {
                    b.nameLabel.text = $"BÖLME {bay + 1}";
                    b.nameLabel.color = new Color(0.42f, 0.46f, 0.54f);
                }
            }
            if (b.hpLabel)
            {
                b.hpLabel.text = player ? (isLeader ? $"★ {power} HP" : $"{power} HP") : "—";
                b.hpLabel.color = isLeader ? new Color(1f, 0.92f, 0.45f)
                    : revs > 0.72f ? new Color(1f, 0.42f, 0.28f)
                    : player ? Color.white : new Color(0.42f, 0.46f, 0.54f);
            }
            float fillShare = player ? Mathf.Clamp01(power / 750f) : 0.03f;
            Color barColor = !player ? new Color(0.14f, 0.18f, 0.26f)
                : fillShare < 0.4f ? Color.Lerp(new Color(0.16f, 0.72f, 1f), new Color(0.3f, 0.95f, 0.42f), fillShare / 0.4f)
                : Color.Lerp(new Color(0.95f, 0.76f, 0.18f), new Color(1f, 0.28f, 0.22f), (fillShare - 0.4f) / 0.6f);

            if (b.barFill)
            {
                float height = Mathf.Max(0.08f, fillShare * ColumnBarMaxHeight);
                float bottomY = 5.38f - ColumnBarMaxHeight * 0.5f;
                b.barFill.position = c + new Vector3(0f, bottomY + height * 0.5f, 10.72f);
                b.barFill.localScale = new Vector3(1.20f, height, 0.04f);
                if (b.barRenderer) b.barRenderer.sharedMaterial = ArenaKit.Lit(barColor);
            }

            bool misfiring = Time.time - b.misfireFlash < 0.35f;
            Color stripColor = misfiring ? new Color(1f, 0.18f, 0.14f) : barColor;
            var stripMat = ArenaKit.Lit(stripColor);
            if (b.stripLeft) b.stripLeft.sharedMaterial = stripMat;
            if (b.stripRight) b.stripRight.sharedMaterial = stripMat;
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

        /// <summary>Progressive tyre smoke off the rear wheels: grows thicker and faster as dyno power and revs climb.</summary>
        void Smoke(Bay b, CarController car, float revs, bool burst)
        {
            if (!burst && (revs < 0.16f || Time.time < b.nextPuff)) return;
            if (!burst)
            {
                float interval = Mathf.Lerp(0.42f, 0.055f, Mathf.InverseLerp(0.16f, 0.9f, revs));
                b.nextPuff = Time.time + interval * Random.Range(0.75f, 1.25f);
            }
            if (!b.smoke) b.smoke = CreateSmoke(car);
            if (!b.smoke) return;

            float intensity = Mathf.InverseLerp(0.15f, 0.92f, revs);
            float alpha = Mathf.Lerp(0.24f, 0.62f, intensity) + (burst ? 0.12f : 0f);
            float size = Mathf.Lerp(0.42f, 1.05f, intensity) * (burst ? 1.15f : 1f);
            int count = burst ? Random.Range(3, 6) : Mathf.RoundToInt(Mathf.Lerp(1f, 4f, intensity));

            foreach (var wheel in car.Wheels)
            {
                if (!wheel.anchor || wheel.steers) continue;
                Vector3 contact = wheel.anchor.position - car.transform.up * (wheel.suspensionLength + car.WheelRadius);
                var puff = new ParticleSystem.EmitParams
                {
                    position = contact - car.transform.forward * 0.28f + Vector3.up * 0.08f,
                    velocity = -car.transform.forward * Random.Range(1.4f, 3.8f + revs * 4f) + Vector3.up * Random.Range(0.4f, 1.2f),
                    startSize = size * Random.Range(0.85f, 1.2f),
                    startLifetime = Random.Range(0.9f, 1.6f),
                    startColor = new Color(0.88f, 0.89f, 0.92f, Mathf.Clamp01(alpha)),
                    applyShapeToPosition = true,
                };
                b.smoke.Emit(puff, count);
            }
        }

        /// <summary>Twin exhaust afterburn flame pop on throttle blips and high-RPM overrun.</summary>
        void EmitBackfire(Bay b, CarController car, float revs)
        {
            if (!b.glow) b.glow = CreateGlow(car);
            if (!b.glow) return;
            Vector3 back = -car.transform.forward;
            Vector3 rearBase = car.transform.position + back * 2.05f + car.transform.up * 0.42f;
            int pipes = revs > 0.55f ? 2 : 1;
            for (int p = 0; p < pipes; p++)
            {
                float side = pipes == 2 ? (p == 0 ? -0.45f : 0.45f) : 0.42f;
                Vector3 pos = rearBase + car.transform.right * side;
                // Hot cyan-blue inner core
                var core = new ParticleSystem.EmitParams
                {
                    position = pos,
                    velocity = back * Random.Range(7f, 12f) + Random.insideUnitSphere * 0.7f,
                    startSize = Random.Range(0.24f, 0.42f),
                    startLifetime = Random.Range(0.08f, 0.15f),
                    startColor = new Color(0.35f, 0.82f, 1f, 0.95f),
                };
                b.glow.Emit(core, Random.Range(3, 6));
                // Orange-gold outer flame burst
                var flame = new ParticleSystem.EmitParams
                {
                    position = pos + back * 0.15f,
                    velocity = back * Random.Range(5f, 10f) + Random.insideUnitSphere * 1.2f,
                    startSize = Random.Range(0.38f, 0.68f) * (0.7f + revs * 0.5f),
                    startLifetime = Random.Range(0.14f, 0.26f),
                    startColor = new Color(1f, Random.Range(0.45f, 0.72f), 0.12f, 0.9f),
                };
                b.glow.Emit(flame, Random.Range(5, 10));
            }
        }

        /// <summary>Continuous roller friction sparks and occasional redline exhaust crackles at high dyno power.</summary>
        void EmitHighLoadFx(Bay b, CarController car, float revs)
        {
            if (revs < 0.48f || Time.time < b.nextSpark) return;
            b.nextSpark = Time.time + Mathf.Lerp(0.18f, 0.035f, Mathf.InverseLerp(0.48f, 0.93f, revs));
            if (!b.glow) b.glow = CreateGlow(car);
            if (!b.glow) return;

            Vector3 back = -car.transform.forward;
            foreach (var wheel in car.Wheels)
            {
                if (!wheel.anchor || wheel.steers) continue;
                Vector3 contact = wheel.anchor.position - car.transform.up * (wheel.suspensionLength + car.WheelRadius);
                var spark = new ParticleSystem.EmitParams
                {
                    position = contact + back * 0.18f,
                    velocity = back * Random.Range(6f, 13f) + Vector3.up * Random.Range(1.2f, 3.6f) + car.transform.right * Random.Range(-1.5f, 1.5f),
                    startSize = Random.Range(0.08f, 0.16f),
                    startLifetime = Random.Range(0.18f, 0.38f),
                    startColor = new Color(1f, Random.Range(0.68f, 0.88f), 0.25f, 1f),
                };
                b.glow.Emit(spark, revs > 0.75f ? 3 : 1);
            }

            if (revs > 0.76f && Random.value < 0.28f)
                EmitBackfire(b, car, revs);
        }

        /// <summary>Dark soot cloud + misfire pop + chassis shudder when the player misses a key.</summary>
        void TriggerLocalMisfire()
        {
            var local = NetworkPlayer.Local;
            if (!local || !local.Car) return;
            var ordered = NetworkPlayer.All;
            int bayIndex = -1;
            for (int i = 0; i < ordered.Count; i++)
                if (ordered[i] == local) { bayIndex = i; break; }
            if (bayIndex < 0 || bayIndex >= bays.Count) return;

            var b = bays[bayIndex];
            var car = local.Car;
            b.misfireFlash = Time.time;
            b.blip = 0f;
            car.KickBodyLean(34f, Random.Range(-28f, 28f));
            SoundBank.PlayImpact(car.transform.position, 14f);

            if (!b.smoke) b.smoke = CreateSmoke(car);
            if (b.smoke)
            {
                Vector3 exhaustPos = car.transform.position - car.transform.forward * 2.0f + Vector3.up * 0.55f;
                for (int i = 0; i < 14; i++)
                {
                    var soot = new ParticleSystem.EmitParams
                    {
                        position = exhaustPos + Random.insideUnitSphere * 0.35f,
                        velocity = -car.transform.forward * Random.Range(2.5f, 6.5f) + Vector3.up * Random.Range(1.2f, 3.0f) + Random.insideUnitSphere * 1.4f,
                        startSize = Random.Range(0.85f, 1.55f),
                        startLifetime = Random.Range(1.1f, 1.9f),
                        startColor = new Color(0.11f, 0.11f, 0.13f, 0.88f),
                    };
                    b.smoke.Emit(soot, 1);
                }
            }
            if (!b.glow) b.glow = CreateGlow(car);
            if (b.glow)
            {
                Vector3 exhaustPos = car.transform.position - car.transform.forward * 2.0f + Vector3.up * 0.45f;
                for (int i = 0; i < 12; i++)
                {
                    var pop = new ParticleSystem.EmitParams
                    {
                        position = exhaustPos,
                        velocity = -car.transform.forward * Random.Range(4f, 9f) + Random.insideUnitSphere * 3f,
                        startSize = Random.Range(0.22f, 0.48f),
                        startLifetime = Random.Range(0.12f, 0.25f),
                        startColor = new Color(1f, 0.32f, 0.12f, 0.9f),
                    };
                    b.glow.Emit(pop, 1);
                }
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
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startColor = new Color(0.88f, 0.89f, 0.92f, 0.38f);
            main.gravityModifier = -0.08f;
            main.maxParticles = 180;
            var emission = ps.emission;
            emission.enabled = false; // puffs only (Emit)
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.22f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 2.7f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            ps.Play();
            return ps;
        }

        ParticleSystem CreateGlow(CarController car)
        {
            var fx = car.GetComponent<CarParty.Fx.CarFx>();
            var material = fx ? fx.GlowMaterial : null;
            if (!material || !root) return null;
            var go = new GameObject("DynoGlow");
            go.transform.SetParent(root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.gravityModifier = 0.35f;
            main.maxParticles = 160;
            var emission = ps.emission;
            emission.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.45f, 0.15f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.35f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            ps.Play();
            return ps;
        }

        /// <summary>Wheels and body tilt back to their own state for the cars no longer on the rollers (or all of them).</summary>
        void ReleaseCars(bool clearAll)
        {
            if (onRollers.Count == 0) return;
            foreach (var car in onRollers)
            {
                if (car && (clearAll || !stillOnRollers.Contains(car)))
                {
                    car.StandInTreadSpeed = 0f;
                    car.StandInBodyTilt = Vector2.zero;
                }
            }
            if (clearAll) onRollers.Clear();
            else onRollers.IntersectWith(stillOnRollers);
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
            TriggerLocalMisfire();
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

        public override (string main, string sub) CenterText(NetworkPlayer local) => (string.Empty, string.Empty);

        void UpdateScreenQte(GameState state)
        {
            if (!qteKeysLabel) return;
            string hearts = new string('♥', Mathf.Max(0, lives - localMisses)) + new string('♡', Mathf.Min(lives, localMisses));

            if (!localActive || state == GameState.Countdown)
            {
                qteKeysLabel.transform.position = center + new Vector3(0f, 9.42f, 10.72f);
                qteKeysLabel.text = "HAZIR OL!";
                qteKeysLabel.color = new Color(1f, 0.92f, 0.48f);
                if (qteLeftLabel) qteLeftLabel.text = $"{hearts}   ·   SERİ x0";
                if (qteRightLabel) qteRightLabel.text = "0 HP";
                SetQteTimerBar(1f, new Color(0.28f, 0.85f, 1f));
                return;
            }

            if (localDone)
            {
                qteKeysLabel.transform.position = center + new Vector3(0f, 9.42f, 10.72f);
                qteKeysLabel.text = $"KOŞUN BİTTİ — {localPower} HP";
                qteKeysLabel.color = new Color(1f, 0.78f, 0.32f);
                if (qteLeftLabel) qteLeftLabel.text = $"{hearts}   ·   BİTTİ";
                if (qteRightLabel) qteRightLabel.text = $"{localPower} HP   ·   {Seconds(TimeRemaining)} sn";
                SetQteTimerBar(0f, new Color(0.35f, 0.38f, 0.44f));
                return;
            }

            bool good = Time.time - flashGood < 0.15f;
            bool bad = Time.time - flashBad < 0.3f;
            string activeHex = bad ? "#FF4A3D" : good ? "#5CFF7A" : "#FFFFFF";

            float t = slideTime > 0f ? Mathf.Clamp01((Time.time - slideStart) / slideTime) : 1f;
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            qteKeysLabel.transform.position = center + new Vector3((1f - eased) * 0.55f, 9.42f, 10.72f);

            if (queue.Count > 0)
            {
                var sb = new StringBuilder();
                sb.Append($"<color={activeHex}>[ {KeyNames[queue[0]]} ]</color>");
                if (queue.Count > 1)
                {
                    sb.Append("<color=#7A8699>");
                    for (int i = 1; i < queue.Count; i++) sb.Append("   ").Append(KeyNames[queue[i]]);
                    sb.Append("</color>");
                }
                qteKeysLabel.text = sb.ToString();
                qteKeysLabel.color = Color.white;
            }

            if (qteLeftLabel)
            {
                qteLeftLabel.text = $"{hearts}   ·   SERİ x{localStreak}";
                qteLeftLabel.color = bad ? new Color(1f, 0.38f, 0.32f) : new Color(0.62f, 0.95f, 1f);
            }
            if (qteRightLabel)
            {
                qteRightLabel.text = $"{localPower} HP   ·   {Seconds(TimeRemaining)} sn";
            }

            float left = localStarted ? Mathf.Clamp01((localDeadline - Time.time) / Mathf.Max(0.05f, localWindow)) : 1f;
            Color timerColor = left > 0.5f
                ? Color.Lerp(new Color(0.95f, 0.82f, 0.2f), new Color(0.3f, 0.95f, 0.48f), (left - 0.5f) * 2f)
                : Color.Lerp(new Color(1f, 0.28f, 0.22f), new Color(0.95f, 0.82f, 0.2f), left * 2f);
            SetQteTimerBar(left, timerColor);
        }

        void SetQteTimerBar(float share, Color color)
        {
            if (!qteTimerFill) return;
            float w = Mathf.Max(0.06f, Mathf.Clamp01(share) * currentTimerMaxWidth);
            qteTimerFill.position = center + new Vector3(0f, 8.36f, 10.72f);
            qteTimerFill.localScale = new Vector3(w, 0.18f, 0.04f);
            if (qteTimerRenderer) qteTimerRenderer.sharedMaterial = ArenaKit.Lit(color);
        }

        public override bool CameraPose(Transform target, out Vector3 position, out Quaternion rotation, out float fieldOfView)
        {
            // Shared party stage camera: frames only the active dyno bays and the centered giant LED screen behind them.
            int count = Mathf.Max(1, builtBayCount);
            float maxRevs = 0f;
            for (int i = 0; i < bays.Count; i++)
                if (bays[i] != null) maxRevs = Mathf.Max(maxRevs, Mathf.Clamp01(bays[i].revs + bays[i].blip));

            float vib = maxRevs * maxRevs * 0.018f;
            Vector3 rumble = new(Mathf.Sin(Time.time * 43f) * vib, Mathf.Cos(Time.time * 57f) * vib, 0f);
            float dist = Mathf.Lerp(16.2f, 23.5f, Mathf.InverseLerp(1f, 8f, count));
            float camHeight = Mathf.Lerp(5.3f, 5.8f, Mathf.InverseLerp(1f, 8f, count));
            position = center + new Vector3(0f, camHeight, -dist) + rumble;
            Vector3 lookAt = center + new Vector3(0f, 5.15f, 8.2f);
            rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
            fieldOfView = 52f;
            return true;
        }

        // ================= Round (host) =================

        public override void PrepareRound()
        {
            EnsureHallCount(ActiveBayCount());
        }

        public override Pose GetSpawnPose(int slot)
        {
            int count = ActiveBayCount();
            EnsureHallCount(count);
            int index = 0;
            var all = NetworkPlayer.All;
            for (int i = 0; i < all.Count; i++) if (all[i].Slot == slot) index = i;
            // Dropped onto the rollers (their tops 0.43 m up), wheels on top of them, centered for the active player count.
            Vector3 position = BayCenter(Mathf.Clamp(index, 0, count - 1), count) + Vector3.up * 1.1f;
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

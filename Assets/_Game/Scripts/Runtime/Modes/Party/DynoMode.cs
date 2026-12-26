using CarParty.Localization;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Fx;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using CarParty.UI.Hud;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Modes
{
    /// <summary>Dyno quick-time event: right key in time raises power, the third miss of the round blows the engine and its player is out. Last one running wins,
    /// else the highest power among those still running; clients report to the host, which trusts them.</summary>
    public class DynoMode : GameMode
    {
        [Header("Dyno hall")]
        [SerializeField] Vector3 center = new(0f, 300f, 400f);
        [SerializeField] float bayWidth = 4.6f;
        [SerializeField] DynoHallView hall;
        [SerializeField] bool bakedPlayerLayouts;

        [Header("Dyno Camera")]
        [Tooltip("Camera offset relative to the player's bay center in gameplay focus.")]
        [SerializeField] Vector3 focusOffset = new(-1.8f, 1.95f, -4.8f);
        [Tooltip("LookAt offset relative to the player's bay center in gameplay focus.")]
        [SerializeField] Vector3 focusLookAtOffset = new(0.1f, 2.0f, 3.5f);
        [Tooltip("Bias towards framing the top middle screen (0 = bay forward, 1 = direct screen).")]
        [Range(0f, 1f)]
        [SerializeField] float screenLookAtWeight = 0.55f;
        [Tooltip("Field of view when focused on the player's bay.")]
        [SerializeField] float focusFov = 54f;
        [Tooltip("Field of view at the wide start of the intro sweep.")]
        [SerializeField] float sweepFov = 62f;
        [Tooltip("Duration in seconds of the opening cinematic sweep across cars.")]
        [SerializeField] float cinematicSweepDuration = 3.0f;

        float cameraIntroTime;

        // map choice = theme + ThemeCount * workshop layout (by player count)
        // workshop is baked per room size, the other three are built in code
        const int ThemeCount = 4, ThemeWorkshop = 0, ThemeSanayi = 1, ThemeLab = 2, ThemeUnder = 3;
        static readonly string[] ThemeNames = { "Motorsport Atölyesi", "Mahalle Sanayisi", "Ar-Ge Laboratuvarı", "Yeraltı Tuning Garajı" };
        [Tooltip("Play on this map only (0 Motorsport Atölyesi, 1 Mahalle Sanayisi, 2 Ar-Ge Laboratuvarı, 3 Yeraltı Tuning Garajı); -1: every map, another than last round.")]
        [SerializeField] int onlyMap = -1;
        int lastTheme = -1;
        // code-built hall for this round's map (the workshop's comes with its scene)
        DynoSanayiHall sanayi;
        DynoLabHall lab;
        DynoUnderHall under;

        static int ThemeOf(int choice) => Mathf.Abs(choice) % ThemeCount;
        protected override int CodeMapCount => ThemeCount;
        protected override int SceneIndexFor(int choice) => Mathf.Abs(choice) / ThemeCount;
        protected override bool BuildsOverSceneFor(int choice) => ThemeOf(choice) == ThemeWorkshop;

        DynoHallView BuiltHall => sanayi ? sanayi : lab ? lab.View : under;
        string MapName => Loc.T("map.dyno." + ThemeOf(MapChoice));

        public override int PickMapChoice()
        {
            int theme = onlyMap >= 0 ? onlyMap % ThemeCount : -1;
            if (theme < 0)
            {
                bool skipLast = lastTheme >= 0;
                theme = Random.Range(0, ThemeCount - (skipLast ? 1 : 0));
                if (skipLast && theme >= lastTheme) theme++;
                lastTheme = theme;
            }
            return MapChoiceForOption(theme);
        }

        public override string MapOptionKey(int option) => "map.dyno." + option;

        public override int MapChoiceForOption(int option)
        {
            int layout = bakedPlayerLayouts ? Mathf.Clamp(NetworkPlayer.All.Count, 1, 8) - 1 : base.PickMapChoice();
            return ThemeOf(option) + ThemeCount * layout;
        }

        [Header("Rules")]
        [Tooltip("Misses in a round that blow the engine: out.")]
        [SerializeField] int lives = 3;
        [Tooltip("Seconds for the first key; each right key leaves a little less.")]
        [SerializeField] float firstWindow = 1.6f;
        [SerializeField] float fastestWindow = 0.42f;
        [Tooltip("Each right key multiplies the time for the next by this.")]
        [SerializeField] float speedUp = 0.955f;
        [SerializeField] int powerPerKey = 12;

        const int DriveKeyCount = 4;
        const int ShiftKey = 4;
        const int MaxGear = 6;
        const int HitsPerGear = 5;
        // top-gear shift on the longest streak bonus, timed perfectly (see Hit), plus a margin
        int MaxKeyPower => Mathf.CeilToInt((powerPerKey + MaxGear * 18 + 20 * 2) * PerfectShift) + PerfectShiftBonus + 10;

        // the shift is timed (owner, 2026-12-16): once it is due the needle climbs to the redline over the shift's time;
        // shifting in the green band of that climb is a perfect shift, before it early (the engine bogs), after it late
        // (it bounced off the limiter). Shares of the climb:
        public const float ShiftGreenFrom = 0.58f, ShiftGreenTo = 0.82f;
        const float PerfectShift = 1.35f, EarlyShift = 0.5f, LateShift = 0.7f;
        const int PerfectShiftBonus = 10;
        public enum ShiftGrade { None, Perfect, Early, Late }
        ShiftGrade lastShift;

        // a blown engine is final (owner, 2026-12-26). Everyone hears of it in the player's mode value: power while running, -(best + 1) once blown
        static bool Blown(NetworkPlayer p) => p && p.ModeValue < 0;
        static int LivePower(NetworkPlayer p) => p ? Mathf.Max(0, p.ModeValue) : 0;
        static int BestPower(NetworkPlayer p) => !p ? 0 : p.ModeValue < 0 ? -p.ModeValue - 1 : p.ModeValue;
        // the round goes on this long after the blast that decides it
        const float LastBlastTime = 2.4f;

        float ShiftWindow => Mathf.Max(localWindow * 1.25f, 0.85f);

        /// <summary>How far the due shift's climb has gone, 0..1 (1: at the redline, missed)</summary>
        float ShiftProgress => 1f - Mathf.Clamp01((localDeadline - Time.time) / ShiftWindow);
        const float MinKeyGap = 0.05f;

        // WASD/Arrow keys 0..3, SPACE 4 for the gear upshift
        static readonly Key[][] KeyAnswers =
        {
            new[] { Key.W, Key.UpArrow },
            new[] { Key.A, Key.LeftArrow },
            new[] { Key.S, Key.DownArrow },
            new[] { Key.D, Key.RightArrow },
            new[] { Key.Space },
        };

        class Run
        {
            public int power;
            public int peak;
            public int misses;
            public bool done;
            public float reportedAt;
            public float window, nextAt;
            public int streak, gear = 1;
        }
        readonly Dictionary<NetworkPlayer, Run> runs = new();
        bool playing;
        float decidedAt = -1f;

        readonly List<int> queue = new();
        System.Random localRandom;
        float localWindow, localDeadline;
        int localPower, localPeakPower, localMisses, localStreak, localGear = 1, localGearHits;
        bool localActive, localStarted, localDone, localBlown;
        float flashGood, flashBad, flashShift;
        GameState lastState = GameState.Lobby;

        Transform root;
        int builtBayCount;
        readonly List<Transform> rollers = new();
        readonly List<Transform> fanRotors = new();
        readonly List<ulong> bayOwners = new();
        TextMesh qteKeysLabel, qteLeftLabel, qteRightLabel;
        Transform qteTimerFill;
        Renderer qteTimerRenderer;
        float currentTimerMaxWidth = 7.6f;
        const float RollerDiameter = 0.46f;
        const float RollerHeight = 0.38f;
        const float RollerAxleOffset = 1.25f;
        const float ColumnBarMaxHeight = 2.15f;

        class Bay
        {
            public ulong owner = ulong.MaxValue;
            public int power;
            public int peakPower;
            public float revs, blip, nextPuff, nextSpark, nextFume, misfireFlash = -10f;
            // misses as seen here (its power fell), and the blast
            public int hurt;
            public bool blown;
            public CarController wreck;
            public ParticleSystem smoke;
            public ParticleSystem glow;
            public TextMesh nameLabel;
            public TextMesh hpLabel;
            public Transform barFill;
            public Renderer barRenderer;
            public Transform peakMarker;
            public Renderer peakRenderer;
            public Renderer stripLeft;
            public Renderer stripRight;
        }
        readonly List<Bay> bays = new();
        readonly HashSet<CarController> onRollers = new();
        readonly HashSet<CarController> stillOnRollers = new();
        const float DynoIdleRevs = 0.06f, DynoTopRevs = 0.93f, RevsPower = 900f;
        const float RevsClimb = 0.12f;
        // m/s at top revs
        const float TopTreadSpeed = 42f;

        float slideStart, slideTime;
        const float KeySlotEm = 2.4f;

        public override string DisplayName => Loc.T("mode.dyno.name");
        public override bool AllowsMutators => false; // on the rollers: the car does not drive
        public override string RecordKey => "dyno";
        public override string RecordName => Loc.T("mode.dyno.record");
        public override int RecordValue(NetworkPlayer player) => BestPower(player);
        public override string RecordUnit => Loc.T("mode.dyno.record.unit");

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var pair in runs)
                if (pair.Key) yield return ("feat.dyno.power", "featunit.dyno.power", pair.Key, pair.Value.peak);
        }
        public override string Instructions => Loc.T("mode.dyno.rules");
        public override bool ShowNameTags => false;

        public override bool BotsUseGrid => false;
        public override bool IsRoundOver => TimeRemaining <= 0f || (playing && decidedAt >= 0f && Time.time - decidedAt >= LastBlastTime);

        // ShowMap may precede the additive scene load; binding retries until MapLinks supplies it
        protected override bool BuildsMap => true;
        // stations go into the baked workshop scene, which still loads
        protected override bool BuildsOverScene => true;
        protected override void BuildMap()
        {
            if (!BuiltHall)
                switch (ThemeOf(MapChoice))
                {
                    case ThemeSanayi: sanayi = DynoSanayiHall.Build(center); break;
                    case ThemeLab: lab = DynoLabHall.Build(); break;
                    case ThemeUnder: under = DynoUnderHall.Build(center); break;
                }
            if (BuiltHall) hall = BuiltHall;
            EnsureHallCount(ActiveBayCount());
            Loc.Changed -= WriteQteLabels;
            Loc.Changed += WriteQteLabels;
        }

        protected override void ClearMap()
        {
            Loc.Changed -= WriteQteLabels;
            ClearHall();
            var built = BuiltHall;
            if (built && hall == built) hall = null;
            if (sanayi) sanayi.Teardown();
            // off now, not at frame end: its atmosphere returns the light before the next map's takes over
            if (lab)
            {
                lab.gameObject.SetActive(false);
                Destroy(lab.gameObject);
            }
            if (under)
            {
                under.gameObject.SetActive(false);
                Destroy(under.gameObject);
            }
            sanayi = null;
            lab = null;
            under = null;
        }

        void ClearHall()
        {
            ReleaseCars(clearAll: true);
            foreach (var b in bays)
            {
                Mend(b);
                if (b.smoke) Destroy(b.smoke.gameObject);
                if (b.glow) Destroy(b.glow.gameObject);
            }
            root = null;
            builtBayCount = 0;
            rollers.Clear();
            fanRotors.Clear();
            bays.Clear();
            bayOwners.Clear();
            qteKeysLabel = qteLeftLabel = qteRightLabel = null;
            qteTimerFill = null;
            qteTimerRenderer = null;
            if (screen) Destroy(screen.gameObject);
            screen = null;
        }

        bool RoundLayoutLocked
        {
            get
            {
                var gm = GameManager.Instance;
                return builtBayCount > 0 && gm && gm.Mode == this &&
                    gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            }
        }

        int ActiveBayCount() => RoundLayoutLocked ? builtBayCount : Mathf.Clamp(NetworkPlayer.All.Count, 1, 8);

        NetworkPlayer PlayerInBay(int index)
        {
            if (index < 0 || index >= bayOwners.Count) return null;
            ulong id = bayOwners[index];
            foreach (var p in NetworkPlayer.All) if (p && p.NetworkObjectId == id) return p;
            return null;
        }

        void EnsureHallCount(int count)
        {
            // workshop scene unloading after a built hall went up clears hall (MapLinks); keep the built one
            if (BuiltHall) hall = BuiltHall;
            if (!MapShown || !hall) return;
            count = Mathf.Clamp(count, 1, hall.Capacity);
            bool sameOwners = bayOwners.Count == NetworkPlayer.All.Count;
            if (sameOwners)
                for (int i = 0; i < bayOwners.Count; i++)
                    sameOwners &= bayOwners[i] == NetworkPlayer.All[i].NetworkObjectId;
            if (root == hall.transform && builtBayCount == count && (RoundLayoutLocked || sameOwners)) return;
            ClearHall();
            root = hall.transform;
            center = root.position;
            bayWidth = hall.BayWidth;
            builtBayCount = count;
            hall.Configure(count);
            if (sanayi) sanayi.ApplyLayout(count);
            else if (lab) lab.Arrange(count);
            qteKeysLabel = hall.QteKeys;
            qteLeftLabel = hall.QteLeft;
            qteRightLabel = hall.QteRight;
            WriteQteLabels();
            qteTimerFill = hall.TimerFill;
            qteTimerRenderer = hall.TimerRenderer;
            currentTimerMaxWidth = hall.TimerWidth;
            for (int i = 0; i < count; i++)
            {
                var v = hall.Bays[i];
                bayOwners.Add(i < NetworkPlayer.All.Count ? NetworkPlayer.All[i].NetworkObjectId : ulong.MaxValue);
                rollers.Add(v.RearRoller);
                rollers.Add(v.FrontRoller);
                fanRotors.Add(v.FanRotor);
                bays.Add(new Bay
                {
                    hpLabel = v.HpLabel, nameLabel = v.NameLabel,
                    barFill = v.BarFill, barRenderer = v.BarRenderer,
                    peakMarker = v.PeakMarker, peakRenderer = v.PeakRenderer,
                    stripLeft = v.StripLeft, stripRight = v.StripRight,
                });
            }
        }

        // world text in the local language; the console covers it once up
        void WriteQteLabels()
        {
            if (qteKeysLabel) qteKeysLabel.text = Loc.T("hud.dyno.ready");
            if (qteLeftLabel) qteLeftLabel.text = "♥ ♥ ♥   ·   " + Loc.T("hud.dyno.gear", ("a", 1)) + "   ·   " + Loc.T("hud.dyno.streak", ("a", 0));
            if (qteRightLabel) qteRightLabel.text = Loc.T("hud.dyno.now", ("a", 0)) + "   ·   " + Loc.T("hud.dyno.peak", ("a", 0));
        }

        Vector3 ScreenCenter => lab ? lab.KeysPosition : under ? under.ScreenCenter(Mathf.Max(1, builtBayCount)) : center + (hall && hall.IsModular ? hall.QteKeyPosition : new Vector3(0f, 6.2f, 7.1f));
        Vector3 QtePosition => lab ? lab.KeysPosition : under ? under.QtePosition(Mathf.Max(1, builtBayCount)) : center + (hall && hall.IsModular ? hall.QteKeyPosition : new Vector3(0f, 9.18f, 10.72f));
        Vector3 TimerPosition => lab ? lab.TimerPosition : under ? under.TimerPosition(Mathf.Max(1, builtBayCount)) : center + (hall && hall.IsModular ? hall.TimerPosition : new Vector3(0f, 8.24f, 10.72f));

        Vector3 BayCenter(int bay, int count) => sanayi ? sanayi.BayPose(bay, count).position
            : lab ? lab.BayCenter(bay, count)
            : under ? under.BayCenter(bay, count)
            : center + Vector3.right * ((bay - (count - 1) * 0.5f) * bayWidth);
        Vector3 BayCenter(int bay) => BayCenter(bay, Mathf.Max(1, builtBayCount));

        Quaternion BayTurn(int bay, int count) => sanayi ? sanayi.BayPose(bay, count).rotation
            : lab ? lab.BayRotation(bay, count)
            : under ? under.BayFacing(bay, count)
            : Quaternion.identity;
        Quaternion BayTurn(int bay) => BayTurn(bay, Mathf.Max(1, builtBayCount));

        void Update()
        {
            if (MapShown) EnsureHallCount(ActiveBayCount());
            var gm = GameManager.Instance;
            bool mine = gm && gm.IsSpawned && gm.Mode == this;
            var state = mine ? gm.State : GameState.Lobby;
            UpdateBays(mine, state);
            if (state != lastState)
            {
                if (state == GameState.Countdown || (state == GameState.Playing && lastState != GameState.Countdown))
                {
                    ResetLocal();
                    cameraIntroTime = 0f;
                }
                if (state is not (GameState.Countdown or GameState.Playing)) localActive = false;
                lastState = state;
            }
            if (state is GameState.Countdown or GameState.Playing)
            {
                cameraIntroTime += Time.deltaTime;
            }
            if (state == GameState.Playing && localActive) PlayLocal();
            if (mine) UpdateScreenQte(state);
        }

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

            int topPeakPower = 0;
            for (int i = 0; i < builtBayCount; i++)
            {
                var p = PlayerInBay(i);
                int live = BestPower(p);
                if (state is GameState.Countdown or GameState.Lobby) Mend(bays[i]);
                bays[i].peakPower = Mathf.Max(bays[i].peakPower, live);
                if (bays[i].peakPower > topPeakPower) topPeakPower = bays[i].peakPower;
            }

            for (int bay = 0; bay < builtBayCount; bay++)
            {
                var b = bays[bay];
                var player = PlayerInBay(bay);
                var car = player ? player.Car : null;
                float tread = 0f;
                float revs = 0f;
                int power = LivePower(player);
                if (car && car.IsInWorld && InBay(car, bay))
                {
                    if (b.owner != player.NetworkObjectId)
                    {
                        b.owner = player.NetworkObjectId;
                        b.power = power;
                        b.peakPower = power;
                        b.revs = b.blip = 0f;
                        b.hurt = 0;
                    }
                    if (state is GameState.Playing or GameState.RoundEnd && Blown(player) && !b.blown) BlowUp(b, player, car);
                    bool gainedPower = power > b.power;
                    bool lostPower = power < b.power;
                    if (gainedPower) b.blip = Mathf.Min(0.22f, b.blip + 0.085f);
                    if (lostPower)
                    {
                        b.blip = 0f;
                        if (running && !b.blown) b.hurt = Mathf.Min(lives - 1, b.hurt + 1);
                    }
                    if (running && player == NetworkPlayer.Local) b.hurt = Mathf.Min(lives - 1, localMisses);
                    b.power = power;
                    b.blip = Mathf.MoveTowards(b.blip, 0f, dt * 0.32f);

                    float target = !running ? 0f
                        : b.blown ? 0f
                        : DynoIdleRevs + (DynoTopRevs - DynoIdleRevs) * (1f - Mathf.Exp(-power / RevsPower));
                    float revRate = b.blown ? 1.4f : (target < b.revs ? 0.48f : RevsClimb);
                    b.revs = Mathf.MoveTowards(b.revs, target, dt * revRate);
                    revs = Mathf.Clamp01(b.revs + b.blip);

                    if (running || revs > 0.01f)
                    {
                        var audio = car.GetComponent<CarAudio>();
                        float throttleLoad = (!running || b.blown) ? 0f : 0.6f + 2f * b.blip;
                        if (audio) audio.HoldEngine(revs, throttleLoad);
                        tread = running && !b.blown ? Mathf.Max(revs, 0.05f) * TopTreadSpeed : revs * TopTreadSpeed;
                        car.StandInTreadSpeed = tread;

                        float squatPitch = -(revs * 1.9f + b.blip * 8.5f);
                        // a hurt engine runs rough
                        float engineRock = Mathf.Sin(Time.time * (18f + revs * 24f) + bay * 1.3f) * (0.25f + revs * 0.95f) * (1f + b.hurt * 0.6f);
                        car.StandInBodyTilt = running && !b.blown ? new Vector2(squatPitch, engineRock) : Vector2.zero;

                        if (gainedPower && running && !b.blown)
                        {
                            car.KickBodyLean(-24f - revs * 12f, Random.Range(-14f, 14f));
                            Smoke(b, car, revs, burst: true);
                            if (revs > 0.22f) EmitBackfire(b, car, revs);
                        }

                        onRollers.Add(car);
                        stillOnRollers.Add(car);
                    }
                    PlaceRollers(bay, car);
                    if (b.blown || running && b.hurt > 0) Fumes(b, car);
                    if (running && !b.blown)
                    {
                        Smoke(b, car, revs, burst: false);
                        EmitHighLoadFx(b, car, revs);
                    }
                }
                else PlaceRollers(bay, null);

                for (int axle = 0; axle < 2; axle++)
                    foreach (Transform drum in rollers[bay * 2 + axle])
                        drum.Rotate(Vector3.right, tread / (RollerDiameter * 0.5f) * Mathf.Rad2Deg * dt, Space.Self);

                if (bay < fanRotors.Count && fanRotors[bay])
                {
                    float fanDegPerSec = b.blown ? 1480f : (player ? 180f : 45f) + revs * 960f;
                    fanRotors[bay].Rotate(Vector3.forward, fanDegPerSec * dt, Space.Self);
                }

                UpdateBayTelemetry(bay, b, player, power, revs, topPeakPower > 0 && b.peakPower == topPeakPower);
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
                    b.nameLabel.text = isLocal ? Loc.T("mode.dyno.bay.you", ("player", shortName)) : shortName;
                    b.nameLabel.color = b.blown ? new Color(1f, 0.36f, 0.3f)
                        : isLeader ? new Color(1f, 0.88f, 0.35f)
                        : isLocal ? new Color(0.45f, 0.95f, 1f)
                        : new Color(0.85f, 0.89f, 0.95f);
                }
                else
                {
                    b.nameLabel.text = Loc.T("mode.dyno.bay", ("a", bay + 1));
                    b.nameLabel.color = new Color(0.42f, 0.46f, 0.54f);
                }
            }
            int shownPeak = Mathf.Max(b.peakPower, power);
            if (b.hpLabel)
            {
                b.hpLabel.text = !player ? "—" : b.blown ? Loc.T("mode.dyno.bay.blown") : Loc.T("mode.dyno.bay.hp", ("a", shownPeak));
                b.hpLabel.color = b.blown ? new Color(1f, 0.36f, 0.3f)
                    : isLeader ? new Color(1f, 0.92f, 0.45f)
                    : revs > 0.72f ? new Color(1f, 0.42f, 0.28f)
                    : player ? Color.white : new Color(0.42f, 0.46f, 0.54f);
            }
            float fillShare = player ? Mathf.Clamp01(power / 750f) : 0.03f;
            float peakShare = player ? Mathf.Clamp01(shownPeak / 750f) : 0.03f;
            Color barColor = !player ? new Color(0.14f, 0.18f, 0.26f)
                : fillShare < 0.4f ? Color.Lerp(new Color(0.16f, 0.72f, 1f), new Color(0.3f, 0.95f, 0.42f), fillShare / 0.4f)
                : Color.Lerp(new Color(0.95f, 0.76f, 0.18f), new Color(1f, 0.28f, 0.22f), (fillShare - 0.4f) / 0.6f);

            float barHeight = sanayi ? sanayi.ColumnBarHeight : lab ? DynoLabHall.BarHeight : under ? under.BarHeight : hall && hall.IsModular ? .16f : ColumnBarMaxHeight;
            float bottomY = lab ? DynoLabHall.BarBottom : under ? under.BarBottomY : hall && hall.IsModular ? 3.22f : 5.38f - barHeight * .5f;
            if (b.barFill)
            {
                float height = Mathf.Max(0.08f, fillShare * barHeight);
                b.barFill.position = sanayi ? sanayi.ColumnBase(bay, builtBayCount) + Vector3.up * (height * 0.5f)
                    : lab ? lab.BayPoint(bay, builtBayCount, new Vector3(0f, bottomY + height * 0.5f, DynoLabHall.BarZ))
                    : under ? under.ScreenColumn(bay, builtBayCount) + Vector3.up * (bottomY + height * 0.5f)
                    : c + new Vector3(0f, bottomY + height * 0.5f, hall && hall.IsModular ? 7.09f : 10.72f);
                b.barFill.localScale = new Vector3(1.20f, height, 0.04f);
                if (b.barRenderer) b.barRenderer.sharedMaterial = ArenaKit.Lit(barColor);
            }
            if (b.peakMarker)
            {
                float peakHeight = Mathf.Max(0.08f, peakShare * barHeight);
                b.peakMarker.position = sanayi ? sanayi.ColumnBase(bay, builtBayCount) + new Vector3(0f, peakHeight, -0.02f)
                    : lab ? lab.BayPoint(bay, builtBayCount, new Vector3(0f, bottomY + peakHeight, DynoLabHall.PeakZ))
                    : under ? under.ScreenColumn(bay, builtBayCount) + new Vector3(0f, bottomY + peakHeight, -0.02f)
                    : c + new Vector3(0f, bottomY + peakHeight, hall && hall.IsModular ? 7.08f : 10.70f);
                Color peakColor = shownPeak > 0
                    ? (isLeader ? new Color(1f, 0.92f, 0.32f) : new Color(0.95f, 0.78f, 0.25f))
                    : new Color(0.14f, 0.18f, 0.26f);
                if (b.peakRenderer) b.peakRenderer.sharedMaterial = ArenaKit.Lit(peakColor);
            }

            bool lastTry = !b.blown && b.hurt >= lives - 1;
            bool misfiring = Time.time - b.misfireFlash < 0.35f;
            Color stripColor = b.blown ? new Color(0.32f, 0.03f, 0.03f)
                : lastTry ? Color.Lerp(new Color(1f, 0.14f, 0.10f), new Color(1f, 0.58f, 0.12f), 0.5f + 0.5f * Mathf.Sin(Time.time * 18f))
                : misfiring ? new Color(1f, 0.18f, 0.14f) : barColor;
            var stripMat = ArenaKit.Lit(stripColor);
            if (b.stripLeft) b.stripLeft.sharedMaterial = stripMat;
            if (b.stripRight) b.stripRight.sharedMaterial = stripMat;
        }

        bool InBay(CarController car, int bay)
        {
            Vector3 d = Quaternion.Inverse(BayTurn(bay)) * (car.transform.position - BayCenter(bay));
            return Mathf.Abs(d.x) < bayWidth * 0.5f && Mathf.Abs(d.z) < 6f && Mathf.Abs(d.y) < 4f;
        }

        void PlaceRollers(int bay, CarController car)
        {
            Vector3 c = BayCenter(bay);
            Quaternion turn = BayTurn(bay);
            Vector3 rear = c + turn * Vector3.back * RollerAxleOffset, front = c + turn * Vector3.forward * RollerAxleOffset;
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

        void EmitBackfire(Bay b, CarController car, float revs)
        {
            if (!b.glow) b.glow = CreateGlow(car);
            if (!b.glow) return;
            if (!car.TryGetComponent(out CarParty.Fx.CarFx pipesOf) || pipesOf.ExhaustCount == 0) return;
            // out of the car's own pipes; at low revs one of them spits
            int pipes = revs > 0.55f ? pipesOf.ExhaustCount : 1, first = pipes == 1 ? Random.Range(0, pipesOf.ExhaustCount) : 0;
            float share = pipes > 2 ? 2f / pipes : 1f;
            for (int p = 0; p < pipes; p++)
            {
                pipesOf.ExhaustAt(first + p, out Vector3 pos, out Vector3 back, out float size);
                var core = new ParticleSystem.EmitParams
                {
                    position = pos,
                    velocity = back * Random.Range(7f, 12f) + Random.insideUnitSphere * 0.7f,
                    startSize = Random.Range(0.24f, 0.42f) * size,
                    startLifetime = Random.Range(0.08f, 0.15f),
                    startColor = new Color(0.35f, 0.82f, 1f, 0.95f),
                };
                b.glow.Emit(core, Mathf.CeilToInt(Random.Range(3, 6) * share));
                var flame = new ParticleSystem.EmitParams
                {
                    position = pos + back * 0.15f,
                    velocity = back * Random.Range(5f, 10f) + Random.insideUnitSphere * 1.2f,
                    startSize = Random.Range(0.38f, 0.68f) * (0.7f + revs * 0.5f) * size,
                    startLifetime = Random.Range(0.14f, 0.26f),
                    startColor = new Color(1f, Random.Range(0.45f, 0.72f), 0.12f, 0.9f),
                };
                b.glow.Emit(flame, Mathf.CeilToInt(Random.Range(5, 10) * share));
            }
        }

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

        int LocalBayIndex()
        {
            var local = NetworkPlayer.Local;
            if (!local) return -1;
            // bay by id: a player leaving mid-round shifts list positions
            for (int i = 0; i < bayOwners.Count; i++)
                if (bayOwners[i] == local.NetworkObjectId) return i < bays.Count ? i : -1;
            var ordered = NetworkPlayer.All;
            for (int i = 0; i < ordered.Count; i++)
                if (ordered[i] == local) return i < bays.Count ? i : -1;
            return -1;
        }

        void TriggerLocalUpshift()
        {
            int bayIndex = LocalBayIndex();
            if (bayIndex < 0) return;
            var b = bays[bayIndex];
            var car = NetworkPlayer.Local ? NetworkPlayer.Local.Car : null;
            if (!car) return;

            b.revs = Mathf.Max(DynoIdleRevs, b.revs - 0.14f);
            b.blip = 0.26f;
            car.KickBodyLean(-36f, Random.Range(-18f, 18f));
            SoundBank.PlayAt(SoundBank.Backfire, car.transform.position - car.transform.forward * 2f, 0.55f);
            EmitBackfire(b, car, 0.92f);
            Smoke(b, car, Mathf.Max(0.55f, b.revs), burst: true);
        }

        void TriggerLocalMisfire()
        {
            int bayIndex = LocalBayIndex();
            if (bayIndex < 0) return;
            var b = bays[bayIndex];
            var car = NetworkPlayer.Local ? NetworkPlayer.Local.Car : null;
            if (!car) return;

            b.misfireFlash = Time.time;
            b.revs = Mathf.Max(DynoIdleRevs, b.revs - 0.12f);
            b.blip = 0f;
            car.KickBodyLean(34f, Random.Range(-28f, 28f));
            SoundBank.PlayImpact(car.transform.position, 14f);

            if (!b.smoke) b.smoke = CreateSmoke(car);
            if (b.smoke)
            {
                Vector3 exhaustPos = car.transform.position - car.transform.forward * 2.0f + Vector3.up * 0.55f;
                const int sootCount = 14;
                for (int i = 0; i < sootCount; i++)
                {
                    var soot = new ParticleSystem.EmitParams
                    {
                        position = exhaustPos + Random.insideUnitSphere * 0.35f,
                        velocity = -car.transform.forward * Random.Range(2.5f, 6.5f) + Vector3.up * Random.Range(1.2f, 3.4f) + Random.insideUnitSphere * 1.4f,
                        startSize = Random.Range(0.85f, 1.55f),
                        startLifetime = Random.Range(1.1f, 2.0f),
                        startColor = new Color(0.11f, 0.11f, 0.13f, 0.90f),
                    };
                    b.smoke.Emit(soot, 1);
                }
            }
            if (!b.glow) b.glow = CreateGlow(car);
            if (b.glow)
            {
                Vector3 exhaustPos = car.transform.position - car.transform.forward * 2.0f + Vector3.up * 0.45f;
                const int popCount = 12;
                for (int i = 0; i < popCount; i++)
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

        /// <summary>Every machine: a player's third miss. The engine goes off under the bonnet, which flies; the car stands there burning.</summary>
        void BlowUp(Bay b, NetworkPlayer player, CarController car)
        {
            b.blown = true;
            b.wreck = car;
            b.blip = 0f;
            Vector3 engine = car.transform.position + car.transform.forward * 1.3f + Vector3.up * 0.75f;
            PartyFx.Explosion(engine, 3.4f);
            CarParty.Fx.FxBursts.Flame(engine, 2f);
            car.KickBodyLean(60f, Random.Range(-40f, 40f));
            if (car.TryGetComponent(out CarDamage damage)) damage.BlowEngine();
            HudEvents.Raise(HudEvent.Feed(HudIcon.Explosion, player));
        }

        // before the next round: the wreck is whole again on every machine
        static void Mend(Bay b)
        {
            b.peakPower = 0;
            b.hurt = 0;
            b.blown = false;
            if (b.wreck && b.wreck.TryGetComponent(out CarDamage damage)) damage.Repair();
            b.wreck = null;
        }

        // out from under the bonnet: a thin grey wisp after one miss, dark and thick on the last try, black once blown
        void Fumes(Bay b, CarController car)
        {
            if (Time.time < b.nextFume) return;
            float bad = b.blown ? 1f : Mathf.Clamp01(b.hurt / (float)Mathf.Max(1, lives - 1)) * 0.7f;
            b.nextFume = Time.time + Mathf.Lerp(0.22f, 0.07f, bad);
            if (!b.smoke) b.smoke = CreateSmoke(car);
            if (!b.smoke) return;
            float shade = Mathf.Lerp(0.72f, 0.09f, bad);
            b.smoke.Emit(new ParticleSystem.EmitParams
            {
                position = car.transform.position + car.transform.forward * 1.5f + Vector3.up * 0.9f + car.transform.right * Random.Range(-0.5f, 0.5f),
                velocity = Vector3.up * Random.Range(1.1f, 2.2f) + Random.insideUnitSphere * 0.4f,
                startSize = Mathf.Lerp(0.45f, 1.3f, bad) * Random.Range(0.8f, 1.2f),
                startLifetime = Random.Range(1.1f, 2f),
                startColor = new Color(shade, shade, shade * 1.03f, Mathf.Lerp(0.35f, 0.85f, bad)),
            }, 1);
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
            emission.enabled = false;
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
            if (FxLibrary.Dress(ps, FxKind.Smoke, 0.2f))
            {
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var spin = ps.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            }
            else go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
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
            if (FxLibrary.Dress(ps, FxKind.Fire, 0.3f)) main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            else go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            ps.Play();
            return ps;
        }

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


        int NextDriveKey()
        {
            int pick = localRandom.Next(DriveKeyCount);
            if (queue.Count >= 2 && queue[queue.Count - 1] == pick && queue[queue.Count - 2] == pick)
                pick = (pick + 1 + localRandom.Next(DriveKeyCount - 1)) % DriveKeyCount;
            return pick;
        }

        void ResetLocal()
        {
            cameraIntroTime = 0f;
            var local = NetworkPlayer.Local;
            localActive = local;
            if (!local) return;
            localRandom = new System.Random(System.Environment.TickCount ^ (int)local.NetworkObjectId);
            queue.Clear();
            for (int i = 0; i < 4; i++) queue.Add(NextDriveKey());
            localWindow = firstWindow;
            localPower = localPeakPower = localMisses = localStreak = localGearHits = 0;
            localGear = 1;
            lastShift = ShiftGrade.None;
            localStarted = localDone = localBlown = false;
            slideTime = 0f;
            trace.Clear();
            nextTraceAt = 0f;
        }

        void PlayLocal()
        {
            var local = NetworkPlayer.Local;
            if (!local || localDone) return;
            if (LastRunning(local))
            {
                // everyone else is out: won, no more to press
                localDone = true;
                return;
            }
            if (CarInput.Blocked) return;
            if (!localStarted)
            {
                // first key's clock starts with the round, not the countdown
                localStarted = true;
                localStartedAt = Time.time;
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

        static bool LastRunning(NetworkPlayer local)
        {
            int others = 0;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || p == local || !p.IsInWorld) continue;
                if (!Blown(p)) return false;
                others++;
            }
            return others > 0;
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
            bool wasShift = queue[0] == ShiftKey;
            localStreak++;
            if (wasShift)
            {
                float at = ShiftProgress;
                lastShift = at < ShiftGreenFrom ? ShiftGrade.Early : at > ShiftGreenTo ? ShiftGrade.Late : ShiftGrade.Perfect;
                localGear = Mathf.Min(MaxGear, localGear + 1);
                localGearHits = 0;
                int gain = powerPerKey + localGear * 18 + Mathf.Min(localStreak, 20) * 2;
                localPower += lastShift switch
                {
                    ShiftGrade.Perfect => Mathf.RoundToInt(gain * PerfectShift) + PerfectShiftBonus,
                    ShiftGrade.Early => Mathf.RoundToInt(gain * EarlyShift),
                    _ => Mathf.RoundToInt(gain * LateShift),
                };
                flashShift = Time.time;
                flashGood = Time.time;
                bool perfect = lastShift == ShiftGrade.Perfect;
                CameraShake.Rumble(perfect ? 0.45f : 0.2f, perfect ? 0.5f : 0.3f);
                SoundBank.Play2D(SoundBank.PowerUp, perfect ? 0.6f : 0.3f);
                TriggerLocalUpshift();
                Next();
                localWindow = Mathf.Clamp(localWindow * 1.08f, fastestWindow, firstWindow * 0.88f);
            }
            else
            {
                localGearHits++;
                localPower += powerPerKey + (localGear - 1) * 4 + Mathf.Min(localStreak, 20) * 2;
                flashGood = Time.time;
                CameraShake.Add(0.08f);
                SoundBank.Play2D(SoundBank.Ratchet, 0.45f);
                Next();
                localWindow = Mathf.Max(fastestWindow, localWindow * speedUp);
            }
            localPeakPower = Mathf.Max(localPeakPower, localPower);
            localDeadline = Time.time + (queue[0] == ShiftKey ? Mathf.Max(localWindow * 1.25f, 0.85f) : localWindow);
            NetworkPlayer.Local.ReportToMode(localPower, localMisses);
        }

        void Miss()
        {
            localStreak = 0;
            localGearHits = 0;
            localMisses++;
            flashBad = Time.time;
            localBlown = localDone = localMisses >= lives;
            CameraShake.Hit(localBlown ? 0.5f : 0.25f);
            // the blast itself comes with the host's word, to every machine alike (see BlowUp)
            TriggerLocalMisfire();
            Next();
            localPower = Mathf.Max(0, localPower - (15 + localGear * 6));
            localDeadline = Time.time + (queue[0] == ShiftKey ? Mathf.Max(localWindow * 1.25f, 0.85f) : localWindow);
            NetworkPlayer.Local.ReportToMode(localPower, localMisses);
        }

        void Next()
        {
            queue.RemoveAt(0);
            bool queueShiftAtEnd = localGear < MaxGear && localGearHits >= HitsPerGear && !queue.Contains(ShiftKey);
            if (queueShiftAtEnd)
            {
                localGearHits = 0;
                queue.Add(ShiftKey);
            }
            else
            {
                queue.Add(NextDriveKey());
            }
            slideStart = Time.time;
            slideTime = Mathf.Clamp(localWindow * 0.3f, 0.06f, 0.24f);
        }

        // the hall's one screen, drawn per machine for its own player; bays' power columns stay shared

        DynoScreen screen;
        readonly List<Vector2> trace = new();
        float nextTraceAt, localStartedAt;

        void UpdateScreenQte(GameState state)
        {
            if (!qteKeysLabel) return;
            if (lab) lab.FacePlayerBay(LocalBayIndex());
            if (!screen && ScreenPose(out var parent, out var position, out var rotation, out var size))
            {
                screen = DynoScreen.Create(parent, position, rotation, size);
                if (screen)
                {
                    foreach (var label in new[] { qteKeysLabel, qteLeftLabel, qteRightLabel })
                        if (label) label.gameObject.SetActive(false);
                    if (qteTimerFill) qteTimerFill.gameObject.SetActive(false);
                }
            }
            if (!screen) return;
            RecordTrace(state);
            HudConsole(out var view, state);
            screen.Refresh(view);
        }

        // console sits across the screen's text band, facing the text
        bool ScreenPose(out Transform parent, out Vector3 localPosition, out Quaternion localRotation, out Vector2 size)
        {
            var keys = qteKeysLabel.transform;
            parent = keys.parent ? keys.parent : root;
            localPosition = Vector3.zero;
            localRotation = Quaternion.identity;
            size = Vector2.zero;
            if (!parent) return false;
            Quaternion facing = keys.rotation;
            Quaternion back = Quaternion.Inverse(facing);
            Vector3 origin = QtePosition;
            float top = 0.4f;
            foreach (var label in new[] { qteLeftLabel, qteRightLabel })
                if (label) top = Mathf.Max(top, (back * (label.transform.position - origin)).y);
            float bottom = Mathf.Min(-0.4f, (back * (TimerPosition - origin)).y);
            float up = top + 0.45f, down = bottom - 0.3f;
            float scale = qteTimerFill && qteTimerFill.parent ? qteTimerFill.parent.lossyScale.x : 1f;
            size = new Vector2(currentTimerMaxWidth * scale + 0.8f, up - down);
            if (size.x < 1f || size.y < 0.5f) return false;
            Vector3 middle = origin + facing * new Vector3(0f, (up + down) * 0.5f, -0.03f);
            localPosition = parent.InverseTransformPoint(middle);
            localRotation = Quaternion.Inverse(parent.rotation) * facing;
            return true;
        }

        // power samples for the curve (x: share of the round gone)
        void RecordTrace(GameState state)
        {
            if (state != GameState.Playing || !localActive || !localStarted || localDone || Time.time < nextTraceAt) return;
            nextTraceAt = Time.time + 0.2f;
            float gone = Time.time - localStartedAt;
            float total = Mathf.Max(1f, gone + TimeRemaining);
            trace.Add(new Vector2(Mathf.Clamp01(gone / total), localPower));
        }

        public enum DynoPhase { Ready, Running, Blown, Done }

        /// <summary>Console state from the local run, never the host.</summary>
        public struct DynoConsole
        {
            public DynoPhase Phase;
            /// <summary>Keys to come, first is the one to press (0..3 WASD, 4 shift).</summary>
            public IReadOnlyList<int> Keys;
            /// <summary>0..1 of the key's time left.</summary>
            public float Left;
            public int HeatLeft, Heat, Streak, StreakTop, Gear, MaxGear, Power, Peak;
            public float GearShare;
            public float SinceGood, SinceBad, SinceShift;
            /// <summary>While a shift is due: how far its climb to the redline has gone (0..1); else -1</summary>
            public float ShiftAt;
            /// <summary>How the last shift was timed</summary>
            public ShiftGrade LastShift;
            /// <summary>The strip's slide by one key, 0 (just moved) .. 1 (settled).</summary>
            public float Slide;
            public IReadOnlyList<Vector2> Trace;
        }

        public const int ShiftKeyIndex = ShiftKey;
        static readonly string[] KeyLetters = { "W", "A", "S", "D" }; // the shift (4): the language's name of the space bar

        public static string KeyLabel(int key) => key == ShiftKey ? Loc.T("mode.dyno.key.space") : key >= 0 && key < KeyLetters.Length ? KeyLetters[key] : "?";

        public bool HudConsole(out DynoConsole view) =>
            HudConsole(out view, GameManager.Instance && GameManager.Instance.Mode == this ? GameManager.Instance.State : GameState.Lobby);

        bool HudConsole(out DynoConsole view, GameState state)
        {
            bool shifting = queue.Count > 0 && queue[0] == ShiftKey;
            float window = shifting ? Mathf.Max(localWindow * 1.25f, 0.85f) : localWindow;
            view = new DynoConsole
            {
                Phase = localBlown ? DynoPhase.Blown
                    : state == GameState.RoundEnd || localDone ? DynoPhase.Done
                    : !localActive || state != GameState.Playing ? DynoPhase.Ready
                    : DynoPhase.Running,
                Keys = queue,
                Left = localStarted ? Mathf.Clamp01((localDeadline - Time.time) / Mathf.Max(0.05f, window)) : 1f,
                Heat = lives,
                HeatLeft = Mathf.Clamp(lives - localMisses, 0, lives),
                Streak = localStreak,
                StreakTop = 20,
                Gear = localGear,
                MaxGear = MaxGear,
                GearShare = shifting || localGear >= MaxGear ? 1f : Mathf.Clamp01(localGearHits / (float)HitsPerGear),
                Power = localPower,
                Peak = localPeakPower,
                SinceGood = Time.time - flashGood,
                SinceBad = Time.time - flashBad,
                SinceShift = Time.time - flashShift,
                ShiftAt = shifting && !localDone && localStarted && state == GameState.Playing ? ShiftProgress : -1f,
                LastShift = lastShift,
                Slide = slideTime > 0f ? Mathf.Clamp01((Time.time - slideStart) / slideTime) : 1f,
                Trace = trace,
            };
            var gm = GameManager.Instance;
            return gm && gm.Mode == this && state is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
        }

        // live power is ModeValue; best is tracked here as this machine sees it

        readonly RaceHudKit hudKit = new();
        readonly Dictionary<ulong, int> hudPeaks = new();

        public override HudArchetype HudLayout => HudArchetype.Special;
        public override string HudMetricKey => "hud.metric.power";

        int HudPeak(NetworkPlayer p)
        {
            if (!p) return 0;
            if (hudKit.Begin(this))
            {
                if (hudKit.FreshRound) hudPeaks.Clear();
                foreach (var o in NetworkPlayer.All)
                    if (o) hudPeaks[o.NetworkObjectId] = Mathf.Max(hudPeaks.GetValueOrDefault(o.NetworkObjectId), BestPower(o));
            }
            int seen = Mathf.Max(hudPeaks.GetValueOrDefault(p.NetworkObjectId), BestPower(p));
            return p == NetworkPlayer.Local && localActive ? Mathf.Max(seen, localPeakPower) : seen;
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            int peak = HudPeak(player);
            bool blown = Blown(player);
            int rank = 1;
            foreach (var o in NetworkPlayer.All)
                if (o && o != player && (Blown(o) == blown ? HudPeak(o) > peak : blown)) rank++;
            entry.Rank = rank;
            entry.State = blown ? HudRankState.Out : HudRankState.Playing;
            if (blown) entry.Badge = HudIcon.Skull;
            entry.Kind = HudValueKind.Count;
            entry.Value = peak;
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            into.MapKey = "map.dyno." + ThemeOf(MapChoice);
            int best = 0;
            foreach (var p in NetworkPlayer.All) best = Mathf.Max(best, HudPeak(p));
            into.Counters.Add(new HudCounter { Icon = HudIcon.Trophy, Key = "hud.dyno.top", Value = best, Team = -1 });
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            if (Blown(local))
            {
                into.Main = new HudText("hud.dyno.blown");
                into.Sub = new HudText("hud.dyno.peak", HudPeak(local));
                into.Done = true;
                return;
            }
            into.Main = new HudText("hud.dyno.peak", HudPeak(local));
            into.Sub = new HudText("hud.dyno.now", local == NetworkPlayer.Local && localActive ? localPower : LivePower(local));
        }

        public override bool CameraPose(Transform target, out Vector3 position, out Quaternion rotation, out float fieldOfView)
        {
            int count = Mathf.Max(1, builtBayCount);

            int targetBay = LocalBayIndex();
            bool spectator = targetBay < 0;
            if (targetBay < 0 && target != null)
            {
                float bestDist = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    float d = BuiltHall ? Vector3.Distance(target.position, BayCenter(i, count)) : Mathf.Abs(target.position.x - BayCenter(i, count).x);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        targetBay = i;
                    }
                }
            }
            if (targetBay < 0 || targetBay >= count) targetBay = count / 2;

            Vector3 targetBayCenter = BayCenter(targetBay, count);

            Vector3 focusPos = targetBayCenter + focusOffset;
            Vector3 directLookAt = targetBayCenter + focusLookAtOffset;
            Vector3 focusLookAt = Vector3.Lerp(directLookAt, ScreenCenter, screenLookAtWeight);

            int sweepBay = (targetBay < count / 2) ? (count - 1) : 0;
            Vector3 sweepBayCenter = BayCenter(sweepBay, count);
            float sideDir = sweepBay == 0 ? -1f : 1f;
            Vector3 sweepPos = sweepBayCenter + (count > 1
                ? new Vector3(sideDir * 3.0f, 2.2f, -6.8f)
                : new Vector3(-4.5f, 2.6f, -9.0f));
            Vector3 sweepLookAt = center + new Vector3(0f, 1.8f, 1.5f);

            float focusFovHere = focusFov;
            if (sanayi) sanayi.CameraPoses(targetBay, count, out focusPos, out focusLookAt, out sweepPos, out sweepLookAt);
            else if (under) under.CameraPoses(targetBay, count, out focusPos, out focusLookAt, out sweepPos, out sweepLookAt, out focusFovHere);
            else if (lab)
            {
                // lab bays ring the screen, each viewing it from its own side; the wide view has all
                lab.FocusPose(targetBay, count, out focusPos, out focusLookAt);
                lab.WidePose(out sweepPos, out sweepLookAt);
                if (spectator)
                {
                    focusPos = sweepPos;
                    focusLookAt = sweepLookAt;
                }
            }

            Vector3 midPos = Vector3.Lerp(sweepPos, focusPos, 0.45f) + new Vector3(0f, 0.8f, -1.5f);
            Vector3 midLookAt = Vector3.Lerp(sweepLookAt, focusLookAt, 0.45f);

            var gm = GameManager.Instance;
            float t;
            if (gm != null && gm.State == GameState.Countdown)
            {
                float countdownTotal = 3f;
                t = Mathf.Clamp01(1f - (gm.StateTimeRemaining / countdownTotal));
            }
            else
            {
                t = Mathf.Clamp01(cameraIntroTime / Mathf.Max(0.1f, cinematicSweepDuration));
            }

            float ease = Mathf.SmoothStep(0f, 1f, t);
            float u = 1f - ease;

            Vector3 currentPos = u * u * sweepPos + 2f * u * ease * midPos + ease * ease * focusPos;
            Vector3 currentLookAt = u * u * sweepLookAt + 2f * u * ease * midLookAt + ease * ease * focusLookAt;
            fieldOfView = Mathf.Lerp(sweepFov, focusFovHere, ease);

            float maxRevs = 0f;
            for (int i = 0; i < bays.Count; i++)
                if (bays[i] != null) maxRevs = Mathf.Max(maxRevs, Mathf.Clamp01(bays[i].revs + bays[i].blip));

            float vib = maxRevs * maxRevs * 0.018f;
            Vector3 rumble = new Vector3(Mathf.Sin(Time.time * 43f) * vib, Mathf.Cos(Time.time * 57f) * vib, 0f) * Mathf.Lerp(0.2f, 1f, ease);

            position = currentPos + rumble;
            rotation = Quaternion.LookRotation(currentLookAt - position, Vector3.up);
            return true;
        }


        public override void PrepareRound()
        {
            EnsureHallCount(ActiveBayCount());
        }

        public override Pose GetSpawnPose(int slot)
        {
            int count = ActiveBayCount();
            EnsureHallCount(count);
            int index = 0;
            for (int i = 0; i < bayOwners.Count; i++)
            {
                var p = PlayerInBay(i);
                if (p && p.Slot == slot) index = i;
            }
            // roller tops are 0.43 m up; wheels sit on them, centered for the player count
            int bay = Mathf.Clamp(index, 0, count - 1);
            Vector3 position = BayCenter(bay, count) + Vector3.up * 1.1f;
            return new Pose(position, BayTurn(bay, count));
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            runs.Clear();
            playing = false;
            decidedAt = -1f;
            foreach (var p in players)
            {
                runs[p] = new Run { window = firstWindow, gear = 1 };
                p.SetModeValue(0);
            }
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            // nobody drives off (keys are read apart from car controls)
            foreach (var p in Players) if (p) p.SetInputEnabled(false);
            float now = Time.time;
            foreach (var run in runs.Values) run.nextAt = now + firstWindow * 0.8f;
        }

        public override void OnPlayerReport(NetworkPlayer player, int power, int misses)
        {
            if (!playing || decidedAt >= 0f || !runs.TryGetValue(player, out var run) || run.done || player.IsBot) return;
            // each report adds at most MaxKeyPower, and no faster than hands press (a bunched report is made up later)
            float now = Time.time;
            int keys = Mathf.Clamp(Mathf.FloorToInt((now - run.reportedAt) / MinKeyGap), 0, 4);
            run.reportedAt = now;
            run.power = Mathf.Clamp(power, 0, run.power + MaxKeyPower * keys);
            run.peak = Mathf.Max(run.peak, run.power);
            // a miss is never taken back
            run.misses = Mathf.Clamp(misses, run.misses, lives);
            Show(player, run);
        }

        // host: the player's power, or its blown engine, to everyone
        void Show(NetworkPlayer player, Run run)
        {
            run.done = run.misses >= lives;
            player.SetModeValue(run.done ? -run.peak - 1 : run.power);
            if (run.done) Debug.Log($"[CarParty] Dyno: {player.DisplayName} blew the engine at {run.peak} HP");
        }

        // one left of several, or nobody at all
        bool Decided()
        {
            int running = 0;
            foreach (var pair in runs)
                if (pair.Key && !pair.Value.done) running++;
            return runs.Count > 0 && running <= (runs.Count > 1 ? 1 : 0);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            // off the rollers or out of the hall (shoved, bad drop): back to its bay
            if (Players != null)
                foreach (var p in Players)
                    if (p && p.IsInWorld && Fell(p, center.y - 10f)) PlaceAtSpawn(p);
            if (!playing) return;
            float now = Time.time;
            if (decidedAt < 0f && Decided()) decidedAt = now;
            if (decidedAt >= 0f) return;
            foreach (var pair in runs)
            {
                var bot = pair.Key;
                var run = pair.Value;
                if (!bot || !bot.IsBot || run.done || now < run.nextAt) continue;
                // bolder bots press quicker and slip more often
                float temper = Aggression(bot);
                float chance = Mathf.Lerp(0.9f, 0.995f, Mathf.InverseLerp(fastestWindow, firstWindow, run.window)) - temper * 0.02f;
                if (Random.value < chance)
                {
                    run.streak++;
                    if (run.streak % (HitsPerGear + 1) == 0 && run.gear < MaxGear)
                    {
                        run.gear++;
                        // bots time their shifts too: about half perfect
                        float roll = Random.value;
                        float grade = roll < 0.5f ? PerfectShift : roll < 0.75f ? EarlyShift : LateShift;
                        run.power += Mathf.RoundToInt((powerPerKey + run.gear * 18 + Mathf.Min(run.streak, 20) * 2) * grade)
                                     + (roll < 0.5f ? PerfectShiftBonus : 0);
                        run.window = Mathf.Clamp(run.window * 1.08f, fastestWindow, firstWindow * 0.88f);
                    }
                    else
                    {
                        run.power += powerPerKey + (run.gear - 1) * 4 + Mathf.Min(run.streak, 20) * 2;
                        run.window = Mathf.Max(fastestWindow, run.window * speedUp);
                    }
                    run.peak = Mathf.Max(run.peak, run.power);
                    run.nextAt = now + run.window * Random.Range(0.45f, 0.9f) * Mathf.Lerp(1.1f, 0.85f, temper);
                }
                else
                {
                    run.streak = 0;
                    run.misses++;
                    run.power = Mathf.Max(0, run.power - (15 + run.gear * 6));
                    run.nextAt = now + run.window * Random.Range(0.55f, 0.95f);
                }
                Show(bot, run);
            }
        }

        public override void OnPlayerLeft(NetworkPlayer player) => runs.Remove(player);

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            foreach (var pair in runs)
                if (pair.Key) pair.Key.SetModeValue(pair.Value.done ? -pair.Value.peak - 1 : pair.Value.peak);
            // an engine still running beats any blown one, whatever it had made
            var field = runs.Where(r => r.Key && !r.Value.done).ToList();
            bool alone = field.Count == 1 && runs.Count > 1;
            if (field.Count == 0) field = runs.Where(r => r.Key).ToList();
            int best = field.Count > 0 ? field.Max(r => r.Value.peak) : 0;
            if (best <= 0 && !alone) return new List<NetworkPlayer>();
            return field.Where(r => r.Value.peak == best).Select(r => r.Key).ToList();
        }

        public override float Placing(NetworkPlayer player) =>
            !player ? 0f : !runs.TryGetValue(player, out var run) ? BestPower(player) : run.done ? run.peak : run.peak + StillRunning;

        // above any power a round can make
        const float StillRunning = 100000f;
    }
}

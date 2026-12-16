using System.Collections.Generic;
using System.Linq;
using CarParty.Localization;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Blind valet: one driver at a time parks in a dark car park, seeing only their headlights; the others watch it lit and guide by voice and beeps</summary>
    // replicated: phase (low two bits) and turn number (above) in PartyModeNet.Phase, the driver's slot + 1 in Pick,
    // the target bay in cells (1 target, 2 missed, 3 + points parked), the driver's hits in the slot items
    public partial class ValetMode : GameMode
    {
        [Header("Car park")]
        [SerializeField] Vector3 center = new(-3800f, 300f, 3800f);

        [Header("Rules")]
        [Tooltip("Seconds a driver has to park, up to 6 players (7-8 get the shorter one).")]
        [SerializeField] float turnTime = 30f;
        [SerializeField] float crowdedTurnTime = 25f;
        [Tooltip("Seconds between turns: the next driver is placed, then the result shows.")]
        [SerializeField] float readyTime = 3f;
        [SerializeField] float resultTime = 3.5f;
        [Tooltip("Seconds a car must stand still in the bay to be parked.")]
        [SerializeField] float holdTime = 1f;
        [Tooltip("Seconds between one guide's beeps.")]
        [SerializeField] float beepCooldown = 2.5f;

        const int Ready = 1, Driving = 2, Result = 3;
        const byte Target = 1, Missed = 2, ParkedBase = 3;
        const int BasePoints = 3, GuidePoints = 1;
        const int ReportHit = 1, ReportBeep = 2;
        // a beep's Splash colour: this plus the guide's slot
        const int BeepCode = 7300;

        readonly List<NetworkPlayer> order = new();
        readonly PartyMotion motion = new();
        readonly Dictionary<NetworkPlayer, float> beepReady = new();
        int turn, target = -1, hits, lastStart = -1;
        float phaseEnds, holdSince = -1f, turnSeconds;
        Pose start;
        NetworkPlayer driver;
        bool playing, done;

        public override string DisplayName => Loc.T("mode.valet.name");
        public override string Instructions => Loc.T("mode.valet.rules");
        public override bool IsRoundOver => done || TimeRemaining <= 0f;
        public override bool AllowsMutators => false;
        public override bool ShowNameTags => false;

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in order.Where(p => p && p.ModeValue > 0))
                yield return ("feat.valet.points", "featunit.valet.points", p, p.ModeValue);
        }

        protected override bool BuildsMap => true;

        float TurnLength(int players) => players >= 7 ? crowdedTurnTime : turnTime;

        float TurnSlot => readyTime + turnSeconds + resultTime;

        public override Pose GetSpawnPose(int slot)
        {
            if (starts.Count == 0) return new Pose(center + Vector3.up, Quaternion.identity);
            return starts[Mathf.Abs(slot) % starts.Count];
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            order.Clear();
            order.AddRange(players.Where(p => p).OrderBy(_ => Random.value));
            motion.Clear();
            beepReady.Clear();
            turn = 0;
            target = -1;
            lastStart = -1;
            playing = done = false;
            turnSeconds = TurnLength(order.Count);
            // the first driver has the countdown to get ready
            TimeRemaining = order.Count * TurnSlot - readyTime + 2f;
            var net = PartyModeNet.Instance;
            if (net)
            {
                net.ResetCells(bays.Count);
                net.ClearItems();
            }
            PrepareTurn(false);
        }

        public override void OnPlayingStarted()
        {
            // a shorter or longer round set in the room: every turn alike
            float budget = order.Count * TurnSlot - readyTime + 2f;
            if (budget > 0f) turnSeconds *= Mathf.Clamp(TimeRemaining / budget, 0.5f, 2f);
            playing = true;
            StartDriving();
        }

        NetworkPlayer DriverAt(int index) => index >= 0 && index < order.Count ? order[index] : null;

        /// <summary>Host: the next driver in at a new start, everyone else out, a new target bay lit</summary>
        void PrepareTurn(bool wait)
        {
            var net = PartyModeNet.Instance;
            while (turn < order.Count && !order[turn]) turn++;
            driver = DriverAt(turn);
            if (!driver || !net || bays.Count == 0)
            {
                done = playing;
                return;
            }
            foreach (var p in order)
                if (p && p != driver && p.IsInWorld) p.SetInWorld(false);

            PickTargetAndStart();
            for (int i = 0; i < bays.Count; i++) net.SetCell(i, i == target ? Target : (byte)0);
            hits = 0;
            holdSince = -1f;
            net.SetItem(driver.Slot, 0);
            if (!driver.IsInWorld) driver.SetInWorld(true);
            driver.Teleport(start.position, start.rotation, freshStart: true);
            if (wait) driver.SetInputEnabled(false);
            net.SetPhase(PhaseValue(Ready), wait ? readyTime : 0f, driver.Slot + 1);
            phaseEnds = Time.time + readyTime;
        }

        int PhaseValue(int phase) => phase | (Mathf.Min(turn + 1, 63) << 2);

        void PickTargetAndStart()
        {
            var free = Enumerable.Range(0, bays.Count).Where(i => !bays[i].blocked && i != target).OrderBy(_ => Random.value).ToList();
            target = free.Count > 0 ? free[0] : 0;
            Vector3 goal = bays[target].middle;
            // a start some way off, round a corner or two, and not last turn's
            var picks = Enumerable.Range(0, starts.Count).Where(i => i != lastStart)
                .Where(i => { float d = Flat(starts[i].position - goal).magnitude; return d > 16f && d < 42f; })
                .OrderBy(_ => Random.value).ToList();
            int s = picks.Count > 0 ? picks[0] : Random.Range(0, starts.Count);
            lastStart = s;
            start = starts[s];
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        void StartDriving()
        {
            var net = PartyModeNet.Instance;
            if (!net || !driver)
            {
                done = true;
                return;
            }
            driver.SetInputEnabled(true);
            net.SetPhase(PhaseValue(Driving), turnSeconds, driver.Slot + 1);
            phaseEnds = Time.time + turnSeconds;
            holdSince = -1f;
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var net = PartyModeNet.Instance;
            if (!playing || done || !net) return;
            float now = Time.time;
            int phase = net.Phase & 3;
            motion.Sample(order);
            EstimateClock(phase, now);

            if (phase == Ready)
            {
                if (now >= phaseEnds) StartDriving();
                return;
            }
            if (phase == Result)
            {
                if (now < phaseEnds) return;
                turn++;
                if (turn >= order.Count) done = true;
                else PrepareTurn(true);
                return;
            }
            if (!driver)
            {
                Finish(false);
                return;
            }
            if (driver.IsInWorld && Fell(driver, center.y - 10f)) driver.Teleport(start.position, start.rotation);
            bool parked = target >= 0 && Fit(driver.transform, bays[target], out _) == Fitting.Parked && motion.Speed(driver) < 0.8f;
            if (!parked) holdSince = -1f;
            else if (holdSince < 0f) holdSince = now;
            if (parked && now - holdSince >= holdTime) Finish(true);
            else if (now >= phaseEnds) Finish(false);
        }

        // the header's clock: this turn's rest and every turn still to come
        void EstimateClock(int phase, float now)
        {
            float left = Mathf.Max(0f, phaseEnds - now);
            if (phase == Ready) left += turnSeconds + resultTime;
            else if (phase == Driving) left += resultTime;
            int after = Mathf.Max(0, order.Count - turn - 1);
            TimeRemaining = Mathf.Max(0.1f, left + after * TurnSlot);
        }

        void Finish(bool parked)
        {
            var net = PartyModeNet.Instance;
            int points = 0;
            if (parked && driver)
            {
                Fit(driver.transform, bays[target], out bool neat);
                float spare = Mathf.Max(0f, phaseEnds - Time.time) / Mathf.Max(1f, turnSeconds);
                int quick = spare > 0.66f ? 2 : spare > 0.33f ? 1 : 0;
                points = Mathf.Max(1, BasePoints + quick + (neat ? 1 : 0) - hits);
                driver.SetModeValue(driver.ModeValue + points);
                foreach (var p in order)
                    if (p && p != driver) p.SetModeValue(p.ModeValue + GuidePoints);
                driver.PlayHitEverywhere(driver.transform.position + Vector3.up, 2f);
            }
            if (driver) driver.SetInputEnabled(false);
            if (net)
            {
                if (target >= 0) net.SetCell(target, parked ? (byte)Mathf.Min(255, ParkedBase + points) : Missed);
                net.SetPhase(PhaseValue(Result), resultTime, driver ? driver.Slot + 1 : 0);
            }
            phaseEnds = Time.time + resultTime;
            holdSince = -1f;
        }

        public override void OnPlayerReport(NetworkPlayer player, int a, int b)
        {
            var net = PartyModeNet.Instance;
            if (!playing || done || !net || !player || (net.Phase & 3) != Driving) return;
            if (a == ReportHit && player == driver)
            {
                hits = Mathf.Min(hits + 1, 9);
                net.SetItem(driver.Slot, hits);
            }
            else if (a == ReportBeep && player != driver && order.Contains(player) && target >= 0)
            {
                float now = Time.time;
                if (beepReady.TryGetValue(player, out float ready) && now < ready) return;
                beepReady[player] = now + beepCooldown - 0.2f;
                net.Splash(PartyModeNet.SplashPing, bays[target].middle + Vector3.up * 1.2f, 1f, BeepCode + player.Slot);
            }
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            var net = PartyModeNet.Instance;
            if (player && player == driver && player.IsInWorld && net && (net.Phase & 3) == Driving)
                player.Teleport(start.position, start.rotation);
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            motion.Forget(player);
            beepReady.Remove(player);
            if (player != driver || !playing) return;
            var net = PartyModeNet.Instance;
            if (net && (net.Phase & 3) != Result) Finish(false);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            var net = PartyModeNet.Instance;
            if (net)
            {
                for (int i = 0; i < net.CellCount; i++) net.SetCell(i, 0);
                net.SetPhase(0, 0f);
                net.ClearItems();
            }
            var scored = order.Where(p => p).ToList();
            int best = scored.Count > 0 ? scored.Max(p => p.ModeValue) : 0;
            return best > 0 ? scored.Where(p => p.ModeValue == best).ToList() : new List<NetworkPlayer>();
        }

        public override float Placing(NetworkPlayer player) => player ? player.ModeValue : 0f;

        // bots go away soon: straight at the bay
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!playing || bot != driver || target < 0) return BotGoal.None;
            return BotGoal.DriveTo(bays[target].middle, 6f).Precisely();
        }

        enum Fitting { Outside, Crooked, Parked }

        /// <summary>Like the parking master's test: in the lines and straight either way round; neat is centred and dead straight</summary>
        static Fitting Fit(Transform car, Bay bay, out bool neat)
        {
            neat = false;
            Vector3 rel = car.position - bay.middle;
            float along = Vector3.Dot(rel, bay.into), across = Vector3.Dot(rel, bay.right);
            if (Mathf.Abs(across) > BayWidth * 0.5f || Mathf.Abs(along) > BayDepth * 0.5f) return Fitting.Outside;
            Vector3 forward = car.forward;
            forward.y = 0f;
            float angle = Vector3.Angle(forward, bay.into);
            float off = Mathf.Min(angle, 180f - angle);
            if (Mathf.Abs(across) > 0.8f || Mathf.Abs(along) > 1.3f || off > 18f) return Fitting.Crooked;
            neat = Mathf.Abs(across) < 0.35f && off < 6f;
            return Fitting.Parked;
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;
using CarParty.Localization;

namespace CarParty.Modes
{
    /// <summary>Car curling: one at a time each player runs up the lane and lets go at the line; the car slides on the ice and stays as a stone.
    /// After everyone threw, the closest cars to the button score 3, 2, 1. The host keeps the turns in PartyModeNet (phase, pick = thrower's
    /// slot + 1, cells: each slot's stone state, then the throw order, the end and the ends); each car's own machine makes it glide</summary>
    [DefaultExecutionOrder(200)]
    public partial class CurlingMode : GameMode
    {
        [Header("Sheet")]
        [SerializeField] Vector3 center = new(3600f, 300f, -4200f);

        [Header("Rules")]
        [Tooltip("Seconds to run up and let go before the throttle is cut where the car is.")]
        [SerializeField] float runUpTime = 8f;
        [Tooltip("Seconds a let-go car may slide before the turn is judged anyway.")]
        [SerializeField] float slideTime = 9f;
        [Tooltip("Seconds the result of a throw stays up before the next one.")]
        [SerializeField] float restTime = 1.6f;
        [SerializeField] float scoreTime = 4f;
        [Tooltip("Seconds before the second end's first throw.")]
        [SerializeField] float readyTime = 2.5f;
        [Tooltip("Ice friction (m/s²): a car let go at about 62 km/h stops on the button.")]
        [SerializeField] float iceFriction = 2.6f;
        [Tooltip("Degrees per second steering bends the slide at speed.")]
        [SerializeField] float curlRate = 3f;

        // phases
        const int Ready = 1, RunUp = 2, Slide = 3, Rest = 4, Score = 5, Done = 6;
        // a slot's stone this end
        const byte Waiting = 0, Throwing = 1, InPlay = 2, Out = 3;
        // cells: 16 slot states, 16 throw order entries (slot + 1), end, ends
        const int Slots = 16, OrderCell = 16, EndCell = 32, EndsCell = 33, CellTotal = 34;
        static readonly int[] EndPoints = { 3, 2, 1 };

        // sheet, in metres from the release line's middle, +z down the ice
        const float LaneHalf = 6.5f, LaneStart = -52f, SheetHalf = 13f, SheetEnd = 80f;
        const float FarHog = 36f, ButtonZ = 56f, HouseRadius = 12f, BackLine = 68f;
        // a car touching the rings counts: its middle may be this far past them
        const float StoneSlack = 1f;
        const float StartZ = -46f, PenZ = -60f;

        readonly List<NetworkPlayer> order = new();
        readonly PartyMotion motion = new();
        int turn, end, ends;
        float phaseEnds, stillSince;
        bool playing, finished, scored;

        public override string DisplayName => Loc.T("mode.curling.name");
        public override string Instructions => Loc.T("mode.curling.rules");
        public override bool IsRoundOver => finished || TimeRemaining <= 0f;
        public override bool AllowsMutators => false;
        public override bool BotsUseGrid => false;

        Vector3 W(float x, float y, float z) => center + new Vector3(x, y, z);
        Vector3 Local(Vector3 world) => world - center;
        Vector3 Button => W(0f, 0f, ButtonZ);

        public override Pose GetSpawnPose(int slot) => PenPose(slot);

        Pose PenPose(int slot)
        {
            int s = Mathf.Abs(slot) % Slots;
            return new Pose(W(-14f + (s % 8) * 4f, 0.6f, PenZ - (s / 8) * 6f), Quaternion.identity);
        }

        Pose StartPose => new(W(0f, 0.6f, StartZ), Quaternion.identity);

        static byte StateOf(PartyModeNet net, NetworkPlayer p) =>
            net && p && p.Slot >= 0 && p.Slot < Slots && net.CellCount == CellTotal ? net.Cell(p.Slot) : Waiting;

        void SetState(PartyModeNet net, NetworkPlayer p, byte state)
        {
            if (net && p && p.Slot >= 0 && p.Slot < Slots) net.SetCell(p.Slot, state);
        }

        /// <summary>Flat distance from the button.</summary>
        float FromButton(NetworkPlayer p)
        {
            Vector3 d = p.transform.position - Button;
            d.y = 0f;
            return d.magnitude;
        }

        bool InHouse(NetworkPlayer p) => FromButton(p) <= HouseRadius + StoneSlack;

        /// <summary>Cars in play inside the house, closest first (any machine, from replicated positions).</summary>
        void RankHouse(IEnumerable<NetworkPlayer> players, List<NetworkPlayer> into)
        {
            into.Clear();
            var net = PartyModeNet.Instance;
            foreach (var p in players)
                if (p && p.IsInWorld && StateOf(net, p) == InPlay && InHouse(p)) into.Add(p);
            into.Sort((a, b) => FromButton(a).CompareTo(FromButton(b)));
        }

        NetworkPlayer Thrower(PartyModeNet net)
        {
            if (!net || net.Pick <= 0) return null;
            int slot = net.Pick - 1;
            foreach (var p in NetworkPlayer.All) if (p && p.Slot == slot) return p;
            return null;
        }

        // leader first, the one behind last (the last stone is the edge); this round's points first from the second end
        List<NetworkPlayer> ThrowOrder(IEnumerable<NetworkPlayer> players) => players.Where(p => p)
            .OrderByDescending(p => end > 1 ? p.ModeValue : 0).ThenByDescending(p => p.Score).ThenBy(p => p.Slot).ToList();

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            motion.Clear();
            playing = finished = scored = false;
            turn = -1;
            end = 1;
            ends = 1;
            var net = PartyModeNet.Instance;
            order.Clear();
            order.AddRange(ThrowOrder(players));
            if (net)
            {
                net.ResetCells(CellTotal);
                net.ClearItems();
                WriteOrder(net);
            }
            // the first thrower waits at the lane's start through the countdown
            if (order.Count > 0)
            {
                order[0].Teleport(StartPose.position, StartPose.rotation, true);
                if (net) net.SetPhase(Ready, 0f, order[0].Slot + 1);
            }
        }

        void WriteOrder(PartyModeNet net)
        {
            for (int i = 0; i < Slots; i++) net.SetCell(OrderCell + i, i < order.Count ? (byte)(order[i].Slot + 1) : (byte)0);
            net.SetCell(EndCell, (byte)end);
            net.SetCell(EndsCell, (byte)ends);
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            int n = order.Count;
            // two ends where they fit in the round, one for a big room
            float endLength = n * (runUpTime * 0.6f + slideTime * 0.7f + restTime) + scoreTime + readyTime;
            ends = n <= 6 && TimeRemaining >= endLength * 2f ? 2 : 1;
            StartEnd(1, ready: false);
        }

        void StartEnd(int number, bool ready)
        {
            var net = PartyModeNet.Instance;
            if (!net) return;
            end = number;
            scored = false;
            turn = -1;
            var stillHere = order.Where(p => p && PlayedRound(p)).ToList();
            order.Clear();
            order.AddRange(ThrowOrder(stillHere));
            for (int i = 0; i < Slots; i++) net.SetCell(i, Waiting);
            net.ClearItems();
            WriteOrder(net);
            foreach (var p in order)
            {
                p.SetInputEnabled(false);
                if (!ready && p == order[0]) continue;
                var pen = PenPose(p.Slot);
                p.Teleport(pen.position, pen.rotation, true);
            }
            if (ready)
            {
                net.SetPhase(Ready, readyTime, order.Count > 0 ? order[0].Slot + 1 : 0);
                phaseEnds = Time.time + readyTime;
            }
            else NextTurn();
        }

        void NextTurn()
        {
            var net = PartyModeNet.Instance;
            if (!net) return;
            turn++;
            while (turn < order.Count && (!order[turn] || !order[turn].IsSpawned)) turn++;
            if (turn >= order.Count)
            {
                ScoreEnd();
                return;
            }
            var p = order[turn];
            if (Vector3.Distance(p.transform.position, StartPose.position) > 3f)
                p.Teleport(StartPose.position, StartPose.rotation, true);
            SetState(net, p, Throwing);
            p.SetInputEnabled(true);
            net.SetPhase(RunUp, runUpTime, p.Slot + 1);
            phaseEnds = Time.time + runUpTime;
            stillSince = -1f;
        }

        void Release(PartyModeNet net, NetworkPlayer p)
        {
            SetState(net, p, InPlay);
            p.SetInputEnabled(false);
            net.SetPhase(Slide, slideTime, p.Slot + 1);
            phaseEnds = Time.time + slideTime;
            stillSince = -1f;
        }

        void TakeOut(PartyModeNet net, NetworkPlayer p)
        {
            SetState(net, p, Out);
            p.SetInputEnabled(false);
            var pen = PenPose(p.Slot);
            p.Teleport(pen.position, pen.rotation, true);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var net = PartyModeNet.Instance;
            if (!playing || finished || !net || net.CellCount != CellTotal || Players == null) return;
            float now = Time.time;
            motion.Sample(Players);

            // off the sheet's end or sides: out this end (waiting cars just go back to the bench)
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || !Fell(p, center.y - 6f)) continue;
                byte state = StateOf(net, p);
                if (state == Throwing || state == InPlay) TakeOut(net, p);
                else
                {
                    var pen = PenPose(p.Slot);
                    p.Teleport(pen.position, pen.rotation, true);
                }
            }

            var thrower = turn >= 0 && turn < order.Count ? order[turn] : null;
            switch (net.Phase)
            {
                case Ready:
                    if (now >= phaseEnds) NextTurn();
                    break;

                case RunUp:
                    if (!thrower || !thrower.IsSpawned) { NextTurn(); break; }
                    if (StateOf(net, thrower) == Out) { Judge(net, thrower); break; }
                    // over the line (seen a moment late here; its own machine cut the throttle on the line), or out of time
                    if (Local(thrower.transform.position).z >= 0f || now >= phaseEnds) Release(net, thrower);
                    break;

                case Slide:
                    if (!thrower || !thrower.IsSpawned) { NextTurn(); break; }
                    bool moving = false;
                    foreach (var p in Players)
                        if (p && p.IsInWorld && StateOf(net, p) == InPlay && motion.Speed(p) > 0.35f) moving = true;
                    if (moving) stillSince = -1f;
                    else if (stillSince < 0f) stillSince = now;
                    if ((stillSince >= 0f && now - stillSince > 0.6f) || now >= phaseEnds) Judge(net, thrower);
                    break;

                case Rest:
                    if (now >= phaseEnds) NextTurn();
                    break;

                case Score:
                    if (now < phaseEnds) break;
                    if (end < ends) StartEnd(end + 1, ready: true);
                    else
                    {
                        net.SetPhase(Done, 0f);
                        finished = true;
                        TimeRemaining = 0f;
                    }
                    break;
            }
        }

        /// <summary>Host: everything stopped after a throw: short of the far hog line (the thrown car), past the back line or off the sheet is out</summary>
        void Judge(PartyModeNet net, NetworkPlayer thrower)
        {
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || StateOf(net, p) != InPlay) continue;
                Vector3 l = Local(p.transform.position);
                bool outside = l.z > BackLine + StoneSlack || l.z < 0f || Mathf.Abs(l.x) > SheetHalf + 0.5f || l.z > SheetEnd;
                if (p == thrower && l.z < FarHog) outside = true;
                if (outside) TakeOut(net, p);
            }
            if (thrower && StateOf(net, thrower) == Throwing) TakeOut(net, thrower);
            net.SetPhase(Rest, restTime, thrower ? thrower.Slot + 1 : 0);
            phaseEnds = Time.time + restTime;
        }

        readonly List<NetworkPlayer> ranked = new();

        void ScoreEnd()
        {
            var net = PartyModeNet.Instance;
            if (!net || scored) return;
            scored = true;
            RankHouse(Players, ranked);
            for (int i = 0; i < ranked.Count && i < EndPoints.Length; i++)
            {
                var p = ranked[i];
                p.SetModeValue(p.ModeValue + EndPoints[i]);
                net.SetItem(p.Slot, EndPoints[i]);
            }
            net.SetPhase(Score, scoreTime, ranked.Count > 0 ? ranked[0].Slot + 1 : 0);
            phaseEnds = Time.time + scoreTime;
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            motion.Forget(player);
            glides.Remove(player);
            letGo.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            // the clock ran out mid-end: it is scored as the stones lie
            if (playing && !scored && !finished) ScoreEnd();
            playing = false;
            finished = false;
            var net = PartyModeNet.Instance;
            if (net && net.CellCount == CellTotal)
                for (int i = 0; i < CellTotal; i++) net.SetCell(i, 0);
            var scoredPlayers = (Players ?? new List<NetworkPlayer>()).Where(p => p).ToList();
            int best = scoredPlayers.Count > 0 ? scoredPlayers.Max(p => p.ModeValue) : 0;
            return best > 0 ? scoredPlayers.Where(p => p.ModeValue == best).ToList() : new List<NetworkPlayer>();
        }

        public override float Placing(NetworkPlayer player) => player ? player.ModeValue : 0f;

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p && p.ModeValue > 0))
                yield return ("feat.curling.points", "featunit.curling.points", p, p.ModeValue);
        }

        // bots are on their way out: the thrower drives at the button at about the right speed and lets go
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var net = PartyModeNet.Instance;
            if (!playing || !net || net.Phase != RunUp || StateOf(net, bot) != Throwing) return BotGoal.None;
            return BotGoal.DriveTo(Button, 17f);
        }

        // where each car is simulated: let go on the line, then glide

        readonly Dictionary<NetworkPlayer, Vector3> glides = new();
        readonly Dictionary<NetworkPlayer, float> lastZ = new();
        readonly HashSet<NetworkPlayer> letGo = new();

        bool RoundLive(out PartyModeNet net)
        {
            net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            return net && gm && gm.IsSpawned && gm.Mode == this && gm.State == GameState.Playing && net.CellCount == CellTotal && MapShown;
        }

        void FixedUpdate()
        {
            if (!RoundLive(out var net))
            {
                if (glides.Count > 0 || letGo.Count > 0 || lastZ.Count > 0)
                {
                    glides.Clear();
                    letGo.Clear();
                    lastZ.Clear();
                }
                return;
            }
            float dt = Time.fixedDeltaTime;
            var thrower = Thrower(net);
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.IsOwner || !p.Car || !p.Car.Simulate || !p.IsInWorld) continue;
                byte state = StateOf(net, p);
                Vector3 l = Local(p.transform.position);
                float before = lastZ.TryGetValue(p, out float z) ? z : l.z;
                lastZ[p] = l.z;
                // back at the lane or the bench (a new throw, a new end): nothing let go any more
                if ((state != Throwing && state != InPlay) || l.z < StartZ + 10f) letGo.Remove(p);
                // the line: throttle and brake cut here, not when the host sees it
                if (state == Throwing && before < 0f && l.z >= 0f && Mathf.Abs(l.x) <= LaneHalf + 1f) letGo.Add(p);
                if (state == Throwing && letGo.Contains(p)) p.Car.InputEnabled = false;
                bool onIce = l.z >= 0f && l.z <= SheetEnd && Mathf.Abs(l.x) <= SheetHalf + 0.5f && Mathf.Abs(l.y) < 2f;
                if ((state == InPlay || letGo.Contains(p)) && onIce) Glide(p, p == thrower, dt);
                else glides.Remove(p);
            }
        }

        /// <summary>Every step on the ice: the car keeps its slide (way and speed) less a steady friction, whatever its tyres would do;
        /// a knock, a wall or a car takes over as the new slide. At rest it is left alone until something moves it</summary>
        void Glide(NetworkPlayer p, bool thrower, float dt)
        {
            var body = p.Car.Body;
            if (!body || body.isKinematic) return;
            Vector3 v = body.linearVelocity;
            Vector3 flat = new(v.x, 0f, v.z);
            if (!glides.TryGetValue(p, out var slide)) slide = flat;
            else if (slide == Vector3.zero)
            {
                if (flat.magnitude < 0.6f) return;
                slide = flat;
            }
            else if ((flat - slide).magnitude > 0.5f || Time.time - p.Car.LastHitTime < 0.2f) slide = flat;

            float speed = slide.magnitude;
            if (speed < 0.25f)
            {
                glides[p] = Vector3.zero;
                body.linearVelocity = new Vector3(0f, v.y, 0f);
                return;
            }
            slide *= Mathf.Max(0f, speed - iceFriction * dt) / speed;
            // the thrower's steering bends the slide a little (curl), less as it slows
            if (thrower)
            {
                float steer = Mathf.Clamp(p.InputState.Steer, -1f, 1f);
                if (Mathf.Abs(steer) > 0.05f)
                    slide = Quaternion.Euler(0f, steer * curlRate * Mathf.Clamp01(speed / 8f) * dt, 0f) * slide;
            }
            glides[p] = slide;
            body.linearVelocity = new Vector3(slide.x, v.y, slide.z);
        }
    }
}

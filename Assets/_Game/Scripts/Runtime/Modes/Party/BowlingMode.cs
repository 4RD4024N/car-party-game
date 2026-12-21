using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Car bowling: everybody rolls at once, each down a lane of their own. Run up, let go at the foul line (throttle and brake
    /// are cut there, the car rolls on), knock the ten giant pins down. Two rolls a frame, three frames (two in a big room); a strike
    /// scores 10 + 5 and the lane is set up again, a spare 3 extra. The host keeps the turns in PartyModeNet (phase; cells: every lane's
    /// pins standing for the next roll, the lane order, frame and roll; items: what each slot's last roll did); the pins are loose bodies
    /// on every machine, and each lane's result is the one its own player's machine saw (it reports it)</summary>
    [DefaultExecutionOrder(200)]
    public partial class BowlingMode : GameMode
    {
        [Header("Alley")]
        [SerializeField] Vector3 center = new(5000f, 300f, 2600f);

        [Header("Rules")]
        [Tooltip("Seconds to run up and let go before the throttle is cut where the car is.")]
        [SerializeField] float runUpTime = 9f;
        [Tooltip("Seconds a roll may last before it is counted anyway.")]
        [SerializeField] float rollTime = 8f;
        [Tooltip("Seconds the result stays up before the next roll.")]
        [SerializeField] float sweepTime = 3f;
        [SerializeField] float readyTime = 2f;
        [Tooltip("How fast a let-go car slows on the oiled lane (m/s²).")]
        [SerializeField] float laneFriction = 1.1f;

        // phases
        const int Ready = 1, RunUp = 2, Roll = 3, Sweep = 4, Done = 5;
        public const int Slots = 16, Lanes = 16, PinCount = 10;
        const int AllPins = (1 << PinCount) - 1;
        // cells: two a slot (the pins standing for its next roll, low and high bits), the lane order (slot + 1), frame, roll, frames
        const int MaskCell = 0, LaneCell = 32, FrameCell = 48, RollCell = 49, FramesCell = 50, CellTotal = 51;
        // items: what a slot's last roll did: pins down, plus these flags
        const int StrikeFlag = 16, SpareFlag = 32;
        public const int StrikeBonus = 5, SpareBonus = 3;

        // the alley, in metres from the middle of the foul line: lanes side by side along x, rolled down +z
        const float LanePitch = 12f, LaneHalf = 3.25f, GutterWidth = 2.2f, GutterDepth = 0.7f;
        const float ApproachStart = -50f, StartZ = -42f, LaneEnd = 46f, HeadPinZ = 37f, PinRowStep = 1.75f, PinSpread = 1.75f;
        const float PitEnd = 58f, PitDepth = 4f;

        readonly List<NetworkPlayer> rollers = new();
        readonly Dictionary<NetworkPlayer, int> reported = new();
        readonly Dictionary<NetworkPlayer, int> strikes = new();
        // this roll: seen back behind the foul line (the teleport home has landed), then over it
        readonly HashSet<NetworkPlayer> behindLine = new(), overLine = new();
        readonly PartyMotion motion = new();
        float phaseEnds, stillSince;
        bool playing, finished;

        public override string DisplayName => Loc.T("mode.bowling.name");
        public override string Instructions => Loc.T("mode.bowling.rules");
        public override bool IsRoundOver => finished || TimeRemaining <= 0f;
        public override bool AllowsMutators => false;
        public override bool BotsUseGrid => false;
        public override string MapOptionKey(int option) => "map.bowling.0";

        Vector3 W(float x, float y, float z) => center + new Vector3(x, y, z);
        Vector3 Local(Vector3 world) => world - center;

        static float LaneX(int lane) => (lane - (Lanes - 1) * 0.5f) * LanePitch;

        /// <summary>Where pin <paramref name="i"/> (0 the head pin, rows of 1, 2, 3, 4) stands, from the middle of its lane's foul line</summary>
        static Vector2 PinSpot(int i)
        {
            int row = i < 1 ? 0 : i < 3 ? 1 : i < 6 ? 2 : 3;
            int first = row * (row + 1) / 2;
            int k = i - first;
            return new Vector2((k - row * 0.5f) * PinSpread, HeadPinZ + row * PinRowStep);
        }

        Pose LaneStart(int lane) => new(W(LaneX(lane), 0.6f, StartZ), Quaternion.identity);

        // lanes from the middle out, in slot order
        static int FirstLane(int players) => Mathf.Max(0, (Lanes - Mathf.Clamp(players, 1, Lanes)) / 2);

        /// <summary>The lane the slot rolls down this round (any machine, from the cells), -1 none</summary>
        static int LaneOf(PartyModeNet net, int slot)
        {
            if (!net || net.CellCount != CellTotal) return -1;
            for (int i = 0; i < Lanes; i++)
                if (net.Cell(LaneCell + i) == slot + 1) return i;
            return -1;
        }

        static NetworkPlayer OnLane(PartyModeNet net, int lane)
        {
            if (!net || net.CellCount != CellTotal || lane < 0 || lane >= Lanes) return null;
            int slot = net.Cell(LaneCell + lane) - 1;
            if (slot < 0) return null;
            foreach (var p in NetworkPlayer.All) if (p && p.Slot == slot) return p;
            return null;
        }

        static int RackOf(PartyModeNet net, int slot) =>
            net && net.CellCount == CellTotal && slot >= 0 && slot < Slots ? net.Cell(MaskCell + slot * 2) | (net.Cell(MaskCell + slot * 2 + 1) << 8) : AllPins;

        static void SetRack(PartyModeNet net, int slot, int mask)
        {
            if (!net || slot < 0 || slot >= Slots) return;
            net.SetCell(MaskCell + slot * 2, (byte)(mask & 0xFF));
            net.SetCell(MaskCell + slot * 2 + 1, (byte)((mask >> 8) & 0xFF));
        }

        static int Count(int mask)
        {
            int n = 0;
            for (int i = 0; i < PinCount; i++) if ((mask & (1 << i)) != 0) n++;
            return n;
        }

        /// <summary>Frame and roll as everybody sees them, for the reports' tag</summary>
        static int RollKey(PartyModeNet net) => net && net.CellCount == CellTotal ? net.Cell(FrameCell) * 4 + net.Cell(RollCell) : 0;

        public override Pose GetSpawnPose(int slot)
        {
            var net = PartyModeNet.Instance;
            int lane = LaneOf(net, slot);
            if (lane < 0)
            {
                var players = NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot).ToList();
                int rank = Mathf.Max(0, players.FindIndex(p => p.Slot == slot));
                lane = Mathf.Clamp(FirstLane(players.Count) + rank, 0, Lanes - 1);
            }
            return LaneStart(lane);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            motion.Clear();
            reported.Clear();
            strikes.Clear();
            playing = finished = false;
            rollers.Clear();
            rollers.AddRange(players.Where(p => p).OrderBy(p => p.Slot).Take(Lanes));
            var net = PartyModeNet.Instance;
            if (!net) return;
            net.ResetCells(CellTotal);
            net.ClearItems();
            int first = FirstLane(rollers.Count);
            for (int i = 0; i < Lanes; i++) net.SetCell(LaneCell + i, 0);
            for (int i = 0; i < rollers.Count; i++) net.SetCell(LaneCell + first + i, (byte)(rollers[i].Slot + 1));
            for (int s = 0; s < Slots; s++) SetRack(net, s, AllPins);
            net.SetCell(FrameCell, 1);
            net.SetCell(RollCell, 1);
            net.SetCell(FramesCell, (byte)(rollers.Count <= 8 ? 3 : 2));
            foreach (var p in rollers)
            {
                var start = LaneStart(LaneOf(net, p.Slot));
                p.Teleport(start.position, start.rotation, true);
            }
            net.SetPhase(Ready, 0f);
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            StartRoll();
        }

        void StartRoll()
        {
            var net = PartyModeNet.Instance;
            if (!net) return;
            reported.Clear();
            behindLine.Clear();
            overLine.Clear();
            foreach (var p in rollers)
            {
                if (!p || !p.IsSpawned) continue;
                var start = LaneStart(LaneOf(net, p.Slot));
                if (Vector3.Distance(p.transform.position, start.position) > 2f) p.Teleport(start.position, start.rotation, true);
                p.SetInputEnabled(true);
            }
            net.SetPhase(RunUp, runUpTime);
            phaseEnds = Time.time + runUpTime;
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var net = PartyModeNet.Instance;
            if (!playing || finished || !net || net.CellCount != CellTotal) return;
            float now = Time.time;
            motion.Sample(rollers);

            foreach (var p in rollers)
            {
                if (!p || !p.IsInWorld) continue;
                // off the alley altogether: back to its lane's start, out of this roll
                if (Fell(p, center.y - PitDepth - 6f))
                {
                    var start = LaneStart(LaneOf(net, p.Slot));
                    p.SetInputEnabled(false);
                    p.Teleport(start.position, start.rotation, true);
                }
                else if (net.Phase == RunUp)
                {
                    float z = Local(p.transform.position).z;
                    if (z < -1f) behindLine.Add(p);
                    // over the foul line (its own machine cut the throttle on the line)
                    else if (z >= 0f && behindLine.Contains(p) && overLine.Add(p)) p.SetInputEnabled(false);
                }
            }

            switch (net.Phase)
            {
                case RunUp:
                    bool allGone = rollers.All(p => !p || !p.IsSpawned || !p.IsInWorld || overLine.Contains(p));
                    if (allGone || now >= phaseEnds)
                    {
                        foreach (var p in rollers) if (p && p.IsSpawned) p.SetInputEnabled(false);
                        net.SetPhase(Roll, rollTime);
                        phaseEnds = now + rollTime;
                        stillSince = -1f;
                    }
                    break;

                case Roll:
                    bool moving = false;
                    foreach (var p in rollers)
                    {
                        if (!p || !p.IsInWorld) continue;
                        float z = Local(p.transform.position).z;
                        if (z > 0f && z < LaneEnd && motion.Speed(p) > 0.5f) moving = true;
                    }
                    if (PinsMoving()) moving = true;
                    if (moving) stillSince = -1f;
                    else if (stillSince < 0f) stillSince = now;
                    if ((stillSince >= 0f && now - stillSince > 1.2f) || now >= phaseEnds) CallRoll(net);
                    break;

                case Sweep:
                    if (now < phaseEnds) break;
                    int roll = net.Cell(RollCell), frame = net.Cell(FrameCell), frames = net.Cell(FramesCell);
                    if (roll < 2) net.SetCell(RollCell, 2);
                    else
                    {
                        net.SetCell(RollCell, 1);
                        net.SetCell(FrameCell, (byte)(frame + 1));
                        if (frame + 1 > frames)
                        {
                            net.SetPhase(Done, 0f);
                            finished = true;
                            TimeRemaining = 0f;
                            break;
                        }
                    }
                    StartRoll();
                    break;
            }
        }

        /// <summary>Host: the roll is over: every lane's pins as its own machine saw them (the host's view where none came), scored</summary>
        void CallRoll(PartyModeNet net)
        {
            int roll = net.Cell(RollCell);
            int key = RollKey(net);
            foreach (var p in rollers)
            {
                if (!p) continue;
                int lane = LaneOf(net, p.Slot);
                int before = RackOf(net, p.Slot);
                int standing = reported.TryGetValue(p, out int seen) && (seen >> 16) == key ? seen & AllPins : StandingMask(lane);
                standing &= before;
                int down = Count(before) - Count(standing);
                bool strike = roll == 1 && standing == 0;
                bool spare = roll == 2 && standing == 0 && down > 0 && before != AllPins;
                // a strike on the second roll (the lane was set up again after the first) is a strike too
                if (roll == 2 && standing == 0 && before == AllPins) strike = true;
                int gained = down + (strike ? StrikeBonus : 0) + (spare ? SpareBonus : 0);
                p.SetModeValue(p.ModeValue + gained);
                if (strike) strikes[p] = strikes.GetValueOrDefault(p) + 1;
                net.SetItem(p.Slot, down + (strike ? StrikeFlag : 0) + (spare ? SpareFlag : 0));
                // the next roll's pins: what stands, or a fresh set after a strike or a frame's end
                SetRack(net, p.Slot, roll == 1 && !strike ? standing : AllPins);
            }
            net.SetPhase(Sweep, sweepTime);
            phaseEnds = Time.time + sweepTime;
        }

        public override void OnPlayerReport(NetworkPlayer player, int a, int b)
        {
            var net = PartyModeNet.Instance;
            if (!player || !net || net.CellCount != CellTotal || b != RollKey(net) || !rollers.Contains(player)) return;
            // pins only go down within a roll
            int mask = a & AllPins;
            if (reported.TryGetValue(player, out int had) && (had >> 16) == b) mask &= had & AllPins;
            reported[player] = (b << 16) | mask;
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            motion.Forget(player);
            reported.Remove(player);
            behindLine.Remove(player);
            overLine.Remove(player);
            glides.Remove(player);
            letGo.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            finished = false;
            var scored = rollers.Where(p => p).ToList();
            int best = scored.Count > 0 ? scored.Max(p => p.ModeValue) : 0;
            return best > 0 ? scored.Where(p => p.ModeValue == best).ToList() : new List<NetworkPlayer>();
        }

        public override float Placing(NetworkPlayer player) => player ? player.ModeValue : 0f;

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, n) in strikes)
                if (p && n > 0) yield return ("feat.bowling.strikes", "featunit.bowling.strikes", p, n);
        }

        // bots are on their way out: straight at the head pin, fast
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var net = PartyModeNet.Instance;
            int lane = LaneOf(net, bot ? bot.Slot : -1);
            if (!playing || !net || net.Phase != RunUp || lane < 0) return BotGoal.None;
            return BotGoal.DriveTo(W(LaneX(lane), 0f, HeadPinZ), 20f);
        }
    }
}

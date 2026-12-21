using System.Collections.Generic;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Car bowling's HUD, on every machine from replicated state: frame and roll, the run-up, what the roll did</summary>
    public partial class BowlingMode
    {
        readonly RaceHudKit hud = new();
        int hudPhase = -1, hudRoll = -1;

        public override HudArchetype HudLayout => HudArchetype.Points;
        public override string HudMetricKey => "hud.metric.points";

        bool HudReady(out PartyModeNet net)
        {
            net = PartyModeNet.Instance;
            return net && net.CellCount == CellTotal;
        }

        int PlaceOf(NetworkPlayer p)
        {
            int place = 1;
            foreach (var q in NetworkPlayer.All)
                if (q && q != p && q.ModeValue > p.ModeValue) place++;
            return place;
        }

        void ObserveHud()
        {
            if (!hud.Begin(this) || !HudReady(out var net)) return;
            bool quiet = hud.FreshRound;
            var local = NetworkPlayer.Local;
            int phase = net.Phase, roll = RollKey(net);

            if (!quiet && (phase != hudPhase || roll != hudRoll))
            {
                if (phase == RunUp)
                {
                    int frame = net.Cell(FrameCell), frames = Mathf.Max(1, net.Cell(FramesCell));
                    HudEvents.Raise(net.Cell(RollCell) == 1
                        ? HudEvent.Center(new HudText("hud.bowling.frame", frame, frames), new HudText("hud.bowling.go"))
                        : HudEvent.Center(new HudText("hud.bowling.second"), new HudText("hud.bowling.go")));
                }
                else if (phase == Sweep && local && LaneOf(net, local.Slot) >= 0)
                {
                    int item = net.Item(local.Slot);
                    if (item >= 0)
                    {
                        int down = item & 15;
                        bool strike = (item & StrikeFlag) != 0, spare = (item & SpareFlag) != 0;
                        if (strike)
                        {
                            HudEvents.Raise(HudEvent.Center(new HudText("hud.bowling.strike"), new HudText("hud.bowling.bonus", StrikeBonus)));
                            Audio.SoundBank.Play2D(Audio.SoundBank.Celebrate, 0.7f);
                        }
                        else if (spare)
                        {
                            HudEvents.Raise(HudEvent.Center(new HudText("hud.bowling.spare"), new HudText("hud.bowling.bonus", SpareBonus)));
                            Audio.SoundBank.Play2D(Audio.SoundBank.Ding, 0.8f);
                        }
                        else if (down == 0) HudEvents.Raise(HudEvent.Center(new HudText("hud.bowling.gutter")));
                        else HudEvents.Raise(HudEvent.Center(new HudText("hud.bowling.down", down)));
                        int gained = down + (strike ? StrikeBonus : 0) + (spare ? SpareBonus : 0);
                        if (gained > 0) HudEvents.Raise(HudEvent.Popup(new HudText("hud.bowling.gain", gained), HudTone.Gain));
                    }
                }
                // somebody else's strike: in the feed
                if (phase == Sweep)
                    foreach (var p in NetworkPlayer.All)
                        if (p && p != local && p.Slot >= 0 && p.Slot < Slots && LaneOf(net, p.Slot) >= 0 && net.Item(p.Slot) >= 0 && (net.Item(p.Slot) & StrikeFlag) != 0)
                            HudEvents.Raise(HudEvent.Feed(HudIcon.Star, p, null));
            }
            hudPhase = phase;
            hudRoll = roll;
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            entry.Rank = PlaceOf(player);
            entry.Kind = HudValueKind.Count;
            entry.Value = player.ModeValue;
            if (!HudReady(out var net) || LaneOf(net, player.Slot) < 0) return entry;
            int item = net.Item(player.Slot);
            if (net.Phase == Sweep && item >= 0 && (item & StrikeFlag) != 0) entry.Badge = HudIcon.Star;
            else if (net.Phase is RunUp or Roll) entry.Badge = HudIcon.Car;
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            if (!HudReady(out var net)) return;
            int frames = Mathf.Max(1, net.Cell(FramesCell));
            into.Counters.Add(new HudCounter { Icon = HudIcon.Flag, Key = "hud.bowling.framecount", Value = Mathf.Clamp(net.Cell(FrameCell), 1, frames), Max = frames, Team = -1 });
            into.Counters.Add(new HudCounter { Icon = HudIcon.Number, Key = "hud.bowling.roll", Value = Mathf.Clamp(net.Cell(RollCell), 1, 2), Max = 2, Team = -1 });
            if (net.Phase == RunUp)
                into.Chips.Add(new HudChip(HudChipKind.Event, "hud.bowling.runup", net.PhaseRemaining));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local || !HudReady(out var net)) return;
            into.Main = new HudText("hud.bowling.points", local.ModeValue);
            into.Trend = hud.Trend(PlaceOf(local));
            int lane = LaneOf(net, local.Slot);
            if (lane < 0) return;
            int standing = Count(RackOf(net, local.Slot));
            if (net.Phase == RunUp && Local(local.transform.position).z < 0f)
            {
                float kmh = local.Car ? Mathf.Abs(local.Car.ForwardSpeed) * 3.6f : 0f;
                into.Main = new HudText("hud.bowling.speed", Mathf.Round(kmh));
                into.Sub = new HudText("hud.bowling.standing", standing);
                into.Hint = new HudText("hud.bowling.hint");
                return;
            }
            into.Sub = new HudText("hud.bowling.lane", lane + 1);
        }

        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            if (!local || !HudReady(out var net) || net.Phase != RunUp) return;
            int lane = LaneOf(net, local.Slot);
            if (lane < 0) return;
            into.Add(new HudArrow { Icon = HudIcon.Star, Position = W(LaneX(lane), 1f, HeadPinZ), Team = -1, Primary = true, OnScreen = true });
        }
    }
}

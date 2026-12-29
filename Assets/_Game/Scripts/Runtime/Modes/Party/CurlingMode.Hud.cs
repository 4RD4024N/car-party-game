using System.Collections.Generic;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Car curling's HUD, on every machine from replicated state: whose throw, the order, the house and the calls</summary>
    public partial class CurlingMode
    {
        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudHouse = new();
        readonly byte[] hudStates = new byte[Slots];
        int hudPhase = -1, hudPick = -1, hudHouseFrame = -1;

        public override HudArchetype HudLayout => HudArchetype.Points;
        public override string HudMetricKey => "hud.metric.points";

        bool HudReady(out PartyModeNet net)
        {
            net = PartyModeNet.Instance;
            return net && net.CellCount == CellTotal;
        }

        List<NetworkPlayer> HudHouse(PartyModeNet net)
        {
            if (hudHouseFrame == Time.frameCount) return hudHouse;
            hudHouseFrame = Time.frameCount;
            RankHouse(NetworkPlayer.All, hudHouse);
            return hudHouse;
        }

        /// <summary>Where the slot is in this end's throw order (0 first), -1 not in it</summary>
        static int OrderOf(PartyModeNet net, int slot)
        {
            for (int i = 0; i < Slots; i++)
                if (net.Cell(OrderCell + i) == slot + 1) return i;
            return -1;
        }

        static int OrderCount(PartyModeNet net)
        {
            int n = 0;
            for (int i = 0; i < Slots; i++) if (net.Cell(OrderCell + i) != 0) n++;
            return n;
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
            int phase = net.Phase, pick = net.Pick;
            var thrower = Thrower(net);

            if (!quiet && (phase != hudPhase || pick != hudPick))
            {
                if (phase == RunUp && thrower)
                    HudEvents.Raise(thrower == local
                        ? HudEvent.Center(new HudText("hud.curling.yourthrow"), new HudText("hud.curling.yourthrow.sub"))
                        : HudEvent.Center(new HudText("hud.curling.throws", player: thrower)));
                else if (phase == Rest && hudPhase is RunUp or Slide && thrower)
                {
                    byte state = StateOf(net, thrower);
                    var house = HudHouse(net);
                    int at = house.IndexOf(thrower);
                    if (state == Out) HudEvents.Raise(HudEvent.Center(new HudText("hud.curling.out"), new HudText("hud.curling.out.sub", player: thrower)));
                    else if (at == 0) HudEvents.Raise(HudEvent.Center(new HudText("hud.curling.house"), new HudText("hud.curling.shot", player: thrower)));
                    else if (at > 0) HudEvents.Raise(HudEvent.Center(new HudText("hud.curling.house"), new HudText("hud.curling.house.rank", at + 1, player: thrower)));
                    else HudEvents.Raise(HudEvent.Center(new HudText("hud.curling.guard"), new HudText("hud.curling.guard.sub", player: thrower)));
                    if (thrower == local && at >= 0) Audio.SoundBank.Play2D(Audio.SoundBank.Ding, 0.8f);
                }
                else if (phase == Score)
                {
                    int number = net.Cell(EndCell);
                    var top = Thrower(net);
                    HudEvents.Raise(top
                        ? HudEvent.Center(new HudText("hud.curling.endover", number), new HudText("hud.curling.endwin", net.Item(top.Slot), player: top))
                        : HudEvent.Center(new HudText("hud.curling.endover", number), new HudText("hud.curling.endnone")));
                    if (local && net.Item(local.Slot) > 0)
                        HudEvents.Raise(HudEvent.Popup(new HudText("hud.curling.gain", net.Item(local.Slot)), HudTone.Gain));
                }
                else if (phase == Ready && hudPhase == Score)
                    HudEvents.Raise(HudEvent.Center(new HudText("hud.curling.endstart", net.Cell(EndCell), net.Cell(EndsCell))));
            }
            hudPhase = phase;
            hudPick = pick;

            // stones knocked out by someone else's throw: in the feed
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || p.Slot < 0 || p.Slot >= Slots) continue;
                byte now = StateOf(net, p), was = hudStates[p.Slot];
                hudStates[p.Slot] = now;
                if (quiet || now != Out || was != InPlay || p == thrower) continue;
                HudEvents.Raise(HudEvent.Feed(HudIcon.Explosion, thrower, p));
            }
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            entry.Rank = PlaceOf(player);
            entry.Kind = HudValueKind.Count;
            entry.Value = player.ModeValue;
            if (!HudReady(out var net)) return entry;
            byte state = StateOf(net, player);
            if (player == Thrower(net) && net.Phase is RunUp or Slide) entry.Badge = HudIcon.Car;
            else if (state == InPlay && HudHouse(net).Contains(player)) entry.Badge = HudIcon.Ring;
            else if (state == Out) entry.Badge = HudIcon.Skull;
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            if (!HudReady(out var net)) return;
            int ends = Mathf.Max(1, net.Cell(EndsCell));
            into.Counters.Add(new HudCounter { Icon = HudIcon.Flag, Key = "hud.curling.end", Value = Mathf.Max(1, net.Cell(EndCell)), Max = ends, Team = -1 });
            var thrower = Thrower(net);
            int count = OrderCount(net);
            if (thrower && count > 0 && net.Phase is RunUp or Slide or Rest)
                into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.curling.throw", Value = OrderOf(net, thrower.Slot) + 1, Max = count, Team = -1 });
            into.Counters.Add(new HudCounter { Icon = HudIcon.Ring, Key = "hud.curling.inhouse", Value = HudHouse(net).Count, Team = -1 });
            if (net.Phase is RunUp or Slide)
                into.Chips.Add(new HudChip(HudChipKind.Event, "hud.curling.turn", net.PhaseRemaining));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local || !HudReady(out var net)) return;
            int place = PlaceOf(local);
            into.Main = new HudText("hud.curling.points", local.ModeValue);
            into.Trend = hud.Trend(place);
            byte state = StateOf(net, local);
            var thrower = Thrower(net);
            if (thrower == local && state == Throwing && net.Phase == RunUp)
            {
                float kmh = local.Car ? Mathf.Abs(local.Car.ForwardSpeed) * 3.6f : 0f;
                into.Main = new HudText("hud.curling.speed", Mathf.Round(kmh));
                into.Sub = new HudText("hud.curling.release");
                into.Hint = new HudText("hud.curling.hint");
                return;
            }
            if (thrower == local && net.Phase == Slide)
            {
                into.Sub = new HudText("hud.curling.curl");
                return;
            }
            int at = HudHouse(net).IndexOf(local);
            if (state == InPlay) into.Sub = at >= 0 ? new HudText("hud.curling.house.rank", at + 1) : new HudText("hud.curling.guard");
            else if (state == Out) into.Sub = new HudText("hud.curling.out");
            else
            {
                int mine = OrderOf(net, local.Slot), now = thrower ? OrderOf(net, thrower.Slot) : -1;
                int wait = mine - Mathf.Max(0, now);
                into.Sub = mine < 0 ? default : wait <= 1 && now >= 0 && net.Phase != Ready ? new HudText("hud.curling.next") : new HudText("hud.curling.wait", Mathf.Max(1, wait));
            }
        }

        // the speed at the line that a slide of this many metres takes, km/h
        float SpeedFor(float metres) => Mathf.Sqrt(2f * iceFriction * Mathf.Max(0f, metres)) * 3.6f;

        /// <summary>The run-up: green is what comes to rest in the house, its middle on the button.</summary>
        public override bool HudAimSpeed(NetworkPlayer local, out HudAim aim)
        {
            aim = default;
            if (!local || !HudReady(out var net) || Thrower(net) != local || net.Phase != RunUp || StateOf(net, local) != Throwing) return false;
            aim = new HudAim
            {
                Speed = local.Car ? Mathf.Abs(local.Car.ForwardSpeed) * 3.6f : 0f,
                Low = 30f, High = 90f, From = SpeedFor(ButtonZ - HouseRadius), To = SpeedFor(ButtonZ + HouseRadius), Best = SpeedFor(ButtonZ),
            };
            return true;
        }

        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            if (!local || !HudReady(out var net) || Thrower(net) != local || net.Phase != RunUp) return;
            into.Add(new HudArrow { Icon = HudIcon.Ring, Position = Button, Team = -1, Primary = true, OnScreen = true });
        }
    }
}

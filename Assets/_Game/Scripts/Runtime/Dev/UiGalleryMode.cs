#if UNITY_EDITOR
using System.Collections.Generic;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Modes;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Dev
{
    /// <summary>Editor only: a round that never runs, its HUD data made up, so the UI gallery fills the HUD the way a mode does.</summary>
    public sealed class UiGalleryMode : GameMode
    {
        public enum Kind { Race, Elimination, Team, Items, Points }

        /// <summary>The combat race's moments, for the plain HUD's signs.</summary>
        public enum Moment { Driving, RocketFar, RocketNear, LeaderRocket, Gunfire, Burning, Empty, Emp, WrongWay, Bomb, Lava, Rival, Passing, BestLap, TrackRecord, Discard, EmpRepair,
            Park, Hill, HillContested, Fuse, FuseShort, Noise, EyeFilling, Seen, LightOut, Bag, Aim, Watch, WatchBet, Drone }

        public Kind Look;
        public Moment Now;

        public override string DisplayName => Loc.T(Look switch
        {
            Kind.Race => "mode.race.name",
            Kind.Team => "mode.football.name",
            Kind.Items => "mode.combat.name",
            Kind.Points => "mode.drift.name",
            _ => "mode.sumo.name",
        });

        public override bool IsRoundOver => false;
        public override List<NetworkPlayer> EndRound() => new();

        public override HudArchetype HudLayout => Look switch
        {
            Kind.Team => HudArchetype.Team,
            Kind.Elimination => HudArchetype.Elimination,
            Kind.Points => HudArchetype.Points,
            _ => HudArchetype.Race,
        };

        public override void HudRanks(IReadOnlyList<NetworkPlayer> players, List<HudRankEntry> into)
        {
            int count = players.Count;
            for (int i = 0; i < count; i++)
            {
                // second and third, sixth and seventh trade places again and again
                bool swapped = Now == Moment.Passing && Mathf.Repeat(Time.realtimeSinceStartup, 2.4f) < 1.2f;
                int who = swapped ? i switch { 1 => 2, 2 => 1, 5 => 6, 6 => 5, _ => i } : i;
                var e = HudRankEntry.For(players[Mathf.Min(who, count - 1)]);
                e.Rank = i + 1;
                // on the grid nobody has anything to show yet
                if (GameManager.Instance.State == GameState.Countdown)
                {
                    into.Add(e);
                    continue;
                }
                switch (Look)
                {
                    case Kind.Elimination:
                        e.Kind = HudValueKind.Health;
                        e.Max = 100f;
                        e.Value = 100f - i * (90f / count);
                        if (i == count - 1)
                        {
                            e.State = HudRankState.Out;
                            e.Value = 0f;
                            e.Badge = HudIcon.Skull;
                        }
                        break;
                    case Kind.Points:
                        e.Kind = HudValueKind.Count;
                        e.Value = 4200f - i * 510f;
                        break;
                    case Kind.Team:
                        if (i == 4) e.Badge = HudIcon.Flag;
                        e.Team = i % 2;
                        e.Kind = HudValueKind.Count;
                        e.Value = (count - i) / 2;
                        break;
                    default:
                        e.Kind = HudValueKind.GapSeconds;
                        e.Value = i * 1.7f;
                        if (i == 0 && Look == Kind.Race && Now == Moment.Driving)
                        {
                            e.State = HudRankState.Finished;
                            e.ValueKey = "hud.state.finished";
                        }
                        break;
                }
                into.Add(e);
            }
        }

        public override void FillHudObjective(HudObjective into)
        {
            switch (Look)
            {
                case Kind.Elimination:
                    into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.derby.left", Value = NetworkPlayer.All.Count - 1, Team = -1 });
                    into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.elim.sudden.chip", 12f));
                    break;
                case Kind.Points: break;
                case Kind.Team:
                    into.Counters.Add(new HudCounter { Icon = HudIcon.Ball, Key = "hud.team.score.red", Value = 2, Team = 0 });
                    into.Counters.Add(new HudCounter { Icon = HudIcon.Ball, Key = "hud.team.score.blue", Value = 1, Team = 1 });
                    into.Chips.Add(new HudChip(HudChipKind.Mutator, "hud.football.golden"));
                    break;
                default:
                    into.Counters.Add(new HudCounter { Icon = HudIcon.Lap, Key = "hud.race.lap", Value = 3, Max = 3, Team = -1 });
                    if (Look == Kind.Race) into.Chips.Add(new HudChip(HudChipKind.Event, "hud.race.finallap"));
                    break;
            }
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            switch (Look)
            {
                case Kind.Elimination:
                    into.Main = new HudText("hud.derby.health", 74f);
                    into.Sub = new HudText("hud.sumo.knocks", 2f);
                    break;
                case Kind.Points:
                    into.Main = new HudText("hud.drift.points", 3690f);
                    into.Sub = new HudText("hud.race.rank", 2f, NetworkPlayer.All.Count);
                    into.Trend = 1;
                    break;
                case Kind.Team:
                    into.Main = new HudText("hud.team.blue");
                    break;
                default:
                    into.Main = new HudText("hud.race.rank", 2f, NetworkPlayer.All.Count);
                    into.Trend = 1;
                    if (Look == Kind.Items) break;
                    into.Sub = new HudText("hud.race.gate", 7f, 9f);
                    break;
            }
        }

        public override void FillHudLaps(NetworkPlayer local, HudLaps into)
        {
            if (Look is not (Kind.Race or Kind.Items)) return;
            var all = NetworkPlayer.All;
            into.On = true;
            into.Running = 41.3f;
            into.Last = Now is Moment.BestLap or Moment.TrackRecord ? 61.08f : 62.34f;
            into.Best = 61.08f;
            into.Ahead = all[0];
            into.AheadGap = 1.7f;
            into.Behind = all[2];
            into.BehindGap = 0.6f;
        }

        public override void FillHudSlots(NetworkPlayer local, List<HudSlot> into)
        {
            if (Look != Kind.Items) return;
            var held = Now is Moment.RocketNear ? WeaponType.Shield : Now is Moment.EmpRepair ? WeaponType.Repair : WeaponType.Homing;
            var hand = HudSlot.Make(Weapons.Icon(held), "Fire", Weapons.NameKey(held));
            hand.Kind = HudSlotKind.Selected;
            hand.Tint = Weapons.HudTint(held);
            hand.Lit = true;
            hand.Alert = Now is Moment.RocketNear or Moment.EmpRepair;
            // held down, let go for a moment, held down again
            if (Now == Moment.Discard) (hand.Discard, hand.NameKey) = (Mathf.Clamp01(Mathf.Repeat(CarParty.UI.UiClock.Now, 1.6f)), "hud.slot.discard");
            if (Weapons.AimsBothWays(held)) (hand.Aim, hand.BackAction) = (1, "FireBack");
            into.Add(hand);
            var spare = HudSlot.Make(HudIcon.Oil, "SwapItem", "item.oil");
            spare.Kind = HudSlotKind.Spare;
            spare.Tint = Weapons.HudTint(WeaponType.Oil);
            into.Add(spare);
        }
    }
}
#endif

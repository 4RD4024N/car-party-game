using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Hırsız Polis on the screen: every machine from replicated state only. Names stay hidden: the tower lists only the local side, the other is a count.</summary>
    public partial class CopsAndRobbersMode
    {
        // a gauge further off than this is somebody else's business (m)
        const float GaugeNear = 70f;
        static readonly Color MateCop = new(0.36f, 0.62f, 1f), MateRobber = new(1f, 0.62f, 0.2f);

        readonly RaceHudKit hud = new();
        readonly Dictionary<NetworkPlayer, CopsRules.Fate> hudFates = new();
        int hudOpenZone = -1;

        // what this machine's side knows of the other
        readonly RivalSight localSight = new();
        readonly List<NetworkPlayer> side = new(), rivals = new();
        bool sightOfCops;

        public override HudArchetype HudLayout => HudArchetype.Asymmetric;
        public override string HudMetricKey => "hud.metric.score";

        static bool IsCop(NetworkPlayer p) => p && p.Badge == CopBadge;
        static bool IsRobber(NetworkPlayer p) => p && p.Badge.StartsWith(RobberBadge);
        static int Carried(NetworkPlayer p) => p ? CopsRules.BagsOf(p.ModeValue) : 0;
        static CopsRules.Fate FateOf(NetworkPlayer p) => p ? CopsRules.FateOf(p.ModeValue) : CopsRules.Fate.Free;
        static bool IsFree(NetworkPlayer p) => IsRobber(p) && FateOf(p) == CopsRules.Fate.Free;

        int OpenZoneShown => lootState ? lootState.OpenZone : -1;

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            if (quiet) hudFates.Clear();
            var local = NetworkPlayer.Local;
            foreach (var p in NetworkPlayer.All)
            {
                if (!IsRobber(p)) continue;
                var fate = FateOf(p);
                hudFates.TryGetValue(p, out var before);
                hudFates[p] = fate;
                if (quiet || fate == before || fate == CopsRules.Fate.Free) continue;
                bool busted = fate == CopsRules.Fate.Busted;
                HudEvents.Raise(p == local
                    ? HudEvent.Center(new HudText(busted ? "hud.cops.jailed.you" : "hud.cops.away.you"))
                    : HudEvent.Center(new HudText(busted ? "hud.cops.busted" : "hud.cops.away", player: p)));
            }
            int open = OpenZoneShown;
            if (!quiet && open >= 0 && hudOpenZone < 0)
                HudEvents.Raise(HudEvent.Center(new HudText("hud.cops.getaway"), new HudText(IsCop(local) ? "hud.cops.getaway.cop" : "hud.cops.getaway.robber")));
            hudOpenZone = open;
        }

        public override void HudRanks(IReadOnlyList<NetworkPlayer> players, List<HudRankEntry> into)
        {
            var local = NetworkPlayer.Local;
            bool cop = IsCop(local), robber = IsRobber(local);
            if (!cop && !robber || players == null) return;
            foreach (var p in players)
                if (p && (cop ? IsCop(p) : IsRobber(p))) into.Add(HudRank(p, players));
            into.Sort(CompareRows);
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            if (IsCop(player))
            {
                entry.Badge = HudIcon.Police;
                if (player.ModeValue > 0)
                {
                    entry.Kind = HudValueKind.Count;
                    entry.Value = player.ModeValue;
                }
                return entry;
            }
            switch (FateOf(player))
            {
                case CopsRules.Fate.Busted:
                    entry.State = HudRankState.Out;
                    entry.ValueKey = "hud.cops.jailed";
                    entry.Badge = HudIcon.Handcuffs;
                    return entry;
                case CopsRules.Fate.Away:
                    entry.State = HudRankState.Finished;
                    entry.ValueKey = "hud.cops.gone";
                    entry.Badge = HudIcon.Money;
                    return entry;
            }
            int carried = Carried(player);
            if (carried > 0)
            {
                entry.Kind = HudValueKind.Count;
                entry.Value = carried;
                entry.Badge = HudIcon.Money;
            }
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            if (MapScenes.Contains(MapScene ?? string.Empty)) into.MapKey = "map." + MapScene;
            int robbers = 0, bags = 0, busted = 0, cops = 0;
            foreach (var p in NetworkPlayer.All)
            {
                if (IsCop(p)) cops++;
                if (!IsRobber(p)) continue;
                robbers++;
                if (IsFree(p)) bags += Carried(p);
                else if (FateOf(p) == CopsRules.Fate.Busted) busted++;
            }
            bool open = OpenZoneShown >= 0;
            if (!open) into.Counters.Add(new HudCounter { Icon = HudIcon.Money, Key = "hud.cops.vault", Value = bags, Max = Mathf.Max(1, bags + BagsIn(lootState ? lootState.LootMask : 0)), Team = -1 });
            if (cops > 0)
                into.Counters.Add(new HudCounter { Icon = HudIcon.Handcuffs, Key = "hud.cops.arrests", Value = busted, Max = Mathf.Max(1, robbers), Team = -1 });
            if (open) into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.cops.getaway.chip"));
            if (!IsCop(NetworkPlayer.Local)) return;
            into.Chips.Add(TrackerShowing ? new HudChip(HudChipKind.Warning, "hud.cops.radar.on")
                : new HudChip(HudChipKind.Event, "hud.cops.radar", TrackerIn));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            bool open = OpenZoneShown >= 0;
            if (IsCop(local))
            {
                into.Main = new HudText("hud.cops.role.cop");
                into.Sub = new HudText(open ? "hud.cops.block" : "hud.cops.hunt");
                return;
            }
            if (!IsRobber(local)) return;
            var fate = FateOf(local);
            if (fate != CopsRules.Fate.Free)
            {
                into.Main = new HudText(fate == CopsRules.Fate.Busted ? "hud.cops.jailed.you" : "hud.cops.away.you");
                into.Done = fate == CopsRules.Fate.Away;
                return;
            }
            into.Main = new HudText("hud.cops.role.robber");
            int carried = Carried(local);
            into.Sub = open ? new HudText("hud.cops.run") : NearBag(local) ? new HudText("hud.cops.stop") : carried > 0 ? new HudText("hud.cops.carry", carried) : new HudText("hud.cops.collect");
        }

        // close enough to a bag to be told to stop there
        const float StopHintReach = 22f;

        bool NearBag(NetworkPlayer local)
        {
            var bag = local.IsInWorld ? NearestBag(local.transform.position) : null;
            return bag && Horizontal(bag.position, local.transform.position) < StopHintReach;
        }

        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            if (!IsFree(local) || !local.IsInWorld) return;
            int open = OpenZoneShown;
            // no arrow to a bag: which one is next is the robber's own choice, off the map
            if (open >= 0 && open < dropZones.Length && dropZones[open])
                into.Add(new HudArrow { Icon = HudIcon.Money, Position = dropZones[open].position, Team = -1, Primary = true, OnScreen = true });
        }

        Transform NearestBag(Vector3 at)
        {
            int mask = lootState ? lootState.LootMask : 0;
            Transform nearest = null;
            float best = float.MaxValue;
            for (int i = 0; i < lootPoints.Length; i++)
            {
                if ((mask & (1 << i)) == 0 || !lootPoints[i]) continue;
                float d = Horizontal(lootPoints[i].position, at);
                if (d >= best) continue;
                best = d;
                nearest = lootPoints[i];
            }
            return nearest;
        }

        public override bool HudBust(NetworkPlayer local, out float gauge, out HudText caption, out HudGaugeLook look)
        {
            gauge = 0f;
            caption = default;
            look = HudGaugeLook.Theirs;
            var net = PartyModeNet.Instance;
            if (!net || !local) return false;
            if (IsFree(local))
            {
                gauge = net.Gauge(local.Slot);
                look = HudGaugeLook.Danger;
                caption = new HudText("hud.cops.bust.you");
                if (gauge > 0f) return true;
                // nobody holds it: the bag it is loading
                gauge = net.SecondGauge(local.Slot);
                look = HudGaugeLook.Work;
                caption = new HudText("hud.cops.load");
                return gauge > 0f;
            }
            if (!IsCop(local)) return false;
            foreach (var p in NetworkPlayer.All)
                if (IsFree(p) && Horizontal(p.transform.position, local.transform.position) < GaugeNear) gauge = Mathf.Max(gauge, net.Gauge(p.Slot));
            caption = new HudText("hud.cops.bust.cop");
            return gauge > 0f;
        }

        /// <summary>The gauges of <see cref="HudBust"/> where they happen: by the robber's own car, over the one a cop is holding.</summary>
        public override void FillHudSigns(NetworkPlayer local, List<HudSign> into)
        {
            var net = PartyModeNet.Instance;
            if (!net || !local) return;
            if (IsFree(local))
            {
                float held = net.Gauge(local.Slot), bag = net.SecondGauge(local.Slot);
                if (held > 0f) into.Add(new HudSign { Icon = HudIcon.Handcuffs, Own = true, Look = HudSignLook.Danger, Share = held, Words = "hud.cops.bust.you" });
                else if (bag > 0f) into.Add(new HudSign { Icon = HudIcon.Money, Own = true, Look = HudSignLook.Work, Share = bag, Words = "hud.cops.load" });
                return;
            }
            if (!IsCop(local)) return;
            foreach (var p in NetworkPlayer.All)
            {
                if (!IsFree(p) || !p.IsInWorld || Horizontal(p.transform.position, local.transform.position) >= GaugeNear) continue;
                float gauge = net.Gauge(p.Slot);
                if (gauge > 0f)
                    into.Add(new HudSign { Icon = HudIcon.Handcuffs, Position = p.transform.position + Vector3.up * 2.6f, Look = HudSignLook.Theirs, Share = gauge, Words = "hud.cops.bust.cop" });
            }
        }

        public override bool FillHudMap(NetworkPlayer local, HudMap into)
        {
            bool cop = IsCop(local);
            if (!cop && !IsRobber(local)) return false;
            float now = Time.time;
            side.Clear();
            rivals.Clear();
            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                bool mate = cop ? IsCop(p) : IsRobber(p);
                if (mate) side.Add(p);
                else if (cop ? IsFree(p) : IsCop(p)) rivals.Add(p);
            }
            if (sightOfCops != cop)
            {
                sightOfCops = cop;
                localSight.Clear();
            }
            localSight.Look(side, rivals, now, cop && TrackerShowing);

            int open = OpenZoneShown;
            for (int i = 0; i < dropZones.Length; i++)
            {
                if (!dropZones[i]) continue;
                // the robbers are told which one it is; the cops only that it is one of these
                bool goal = !cop && i == open;
                if (!cop && open >= 0 && !goal) continue;
                into.Marks.Add(new HudMapMark { Kind = goal ? HudMapKind.Goal : HudMapKind.MaybeGoal, Position = dropZones[i].position, Strength = 1f, Pinned = goal || cop && open >= 0 });
            }
            int mask = lootState ? lootState.LootMask : 0;
            var nearest = cop ? null : NearestBag(local.transform.position);
            for (int i = 0; i < lootPoints.Length; i++)
                if ((mask & (1 << i)) != 0 && lootPoints[i])
                    into.Marks.Add(new HudMapMark { Kind = HudMapKind.Money, Position = lootPoints[i].position, Strength = 1f, Pinned = lootPoints[i] == nearest });
            foreach (var p in side)
                if (p != local && p.IsInWorld)
                    into.Marks.Add(new HudMapMark { Kind = HudMapKind.Mate, Position = p.transform.position, Forward = p.transform.forward, Strength = 1f, Pinned = true, Tint = cop ? MateCop : MateRobber });
            foreach (var p in rivals)
            {
                if (!localSight.Knows(p, now, out var known)) continue;
                into.Marks.Add(new HudMapMark
                {
                    Kind = known.Now ? HudMapKind.Rival : HudMapKind.LastSeen, Position = known.Position, Forward = p.transform.forward,
                    Strength = known.Now ? 1f : 1f - (now - known.At) / RivalSight.Remember, Pinned = known.Now,
                });
            }
            return true;
        }
    }
}

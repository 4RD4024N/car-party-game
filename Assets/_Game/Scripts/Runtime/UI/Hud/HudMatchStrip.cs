using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// Zone C, top right (UI_HUD_PLAN 5, 8.1): the match points, small and quiet during a round - a dot in each player's
    /// colour and their points, the leader crowned - with the round's twist under it and a "MATCH POINT" chip once
    /// someone is three points or less from the target. A point won pulses its dot ("+3"). The full table is
    /// <see cref="HudScoreTable"/> (Tab held).
    /// </summary>
    public sealed class HudMatchStrip : VisualElement
    {
        sealed class Item
        {
            public VisualElement Root, Dot;
            public Label Points;
            public int Shown = -1;
        }

        readonly VisualElement items;
        readonly Label matchPoint;
        readonly Dictionary<ulong, Item> byPlayer = new();
        readonly List<ulong> gone = new();
        int hash;

        public HudMatchStrip()
        {
            AddToClassList("hud-strip");
            pickingMode = PickingMode.Ignore;
            items = Make(new VisualElement(), "strip-items");
            matchPoint = NewLabel("hud-chip", "hud-chip--mutator", "strip-match-point");
            Add(items);
            Add(matchPoint);
            Show(matchPoint, false);
        }

        /// <summary>The round's twist chip (GameUI fills it) goes under the points.</summary>
        public void Hold(VisualElement twistChip) => Add(twistChip);

        public void Refresh(GameManager gm)
        {
            var players = gm.Players.Where(p => p).OrderByDescending(p => p.Score).ThenBy(p => p.Slot).ToList();
            int h = gm.PointsToWin;
            foreach (var p in players) h = h * 31 + (int)p.NetworkObjectId * 7 + p.Score;
            if (h == hash) return;
            hash = h;

            int best = players.Count > 0 ? players[0].Score : 0;
            bool soleLeader = players.Count > 1 ? best > players[1].Score : best > 0;
            foreach (var item in byPlayer.Values) item.Root.userData = null;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                var item = Get(p);
                item.Root.userData = p;
                item.Dot.style.backgroundColor = p.Color;
                Set(item.Points, p.Score.ToString());
                item.Root.EnableInClassList("strip-item--leader", i == 0 && soleLeader);
                item.Root.EnableInClassList("strip-item--local", p == NetworkPlayer.Local);
                if (item.Shown >= 0 && p.Score > item.Shown) Pulse(item, p.Score - item.Shown);
                item.Shown = p.Score;
                items.Add(item.Root); // in score order (Add moves an element already in place)
            }
            gone.Clear();
            foreach (var (id, item) in byPlayer)
                if (item.Root.userData == null)
                {
                    item.Root.RemoveFromHierarchy();
                    gone.Add(id);
                }
            foreach (var id in gone) byPlayer.Remove(id);

            // Match point: the leader within three of the target.
            var close = players.FirstOrDefault(p => p.Score > 0 && gm.PointsToWin - p.Score <= 3 && p.Score < gm.PointsToWin);
            Show(matchPoint, close);
            if (close) Set(matchPoint, Loc.T("hud.match.point", ("player", close.DisplayName)));
        }

        Item Get(NetworkPlayer p)
        {
            if (byPlayer.TryGetValue(p.NetworkObjectId, out var item)) return item;
            item = new Item
            {
                Root = Make(new VisualElement(), "strip-item"),
                Dot = Make(new VisualElement(), "strip-dot"),
                Points = NewLabel("hud-text", "strip-points"),
            };
            item.Root.Add(item.Dot);
            item.Root.Add(item.Points);
            byPlayer[p.NetworkObjectId] = item;
            return item;
        }

        static void Pulse(Item item, int gained)
        {
            item.Root.AddToClassList("strip-item--pulse");
            item.Root.schedule.Execute(() => item.Root.RemoveFromClassList("strip-item--pulse")).ExecuteLater(320);
            var plus = NewLabel("hud-text", "strip-plus");
            plus.text = "+" + gained;
            item.Root.Add(plus);
            plus.schedule.Execute(() => plus.AddToClassList("strip-plus--gone")).ExecuteLater(40);
            plus.schedule.Execute(() => plus.RemoveFromHierarchy()).ExecuteLater(1400);
        }
    }
}

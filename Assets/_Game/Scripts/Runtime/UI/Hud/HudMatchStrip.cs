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
    /// <summary>Zone C: match points per player, leader crowned, "MATCH POINT" chip near the target.</summary>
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
        readonly List<NetworkPlayer> sorted = new();
        static readonly System.Comparison<NetworkPlayer> ByScore = (a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.Slot.CompareTo(b.Slot);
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

        public void Hold(VisualElement twistChip) => Add(twistChip);

        /// <summary>No points during the round (they are on Tab and at its end); who is a win away shows for its first seconds.</summary>
        public bool Plain;
        const float MatchPointFor = 6f;
        float plainSince = -1f;
        bool close;

        void Quieten(GameManager gm)
        {
            Show(items, !Plain);
            if (gm.State != GameState.Playing) plainSince = -1f;
            else if (plainSince < 0f) plainSince = UiClock.Now;
            Show(matchPoint, close && !(Plain && plainSince >= 0f && UiClock.Now - plainSince > MatchPointFor));
        }

        public void Refresh(GameManager gm)
        {
            // every frame: one kept list, sorted in place (slots are unique, so the order is stable)
            var players = sorted;
            players.Clear();
            foreach (var p in gm.Players) if (p) players.Add(p);
            players.Sort(ByScore);
            int h = gm.PointsToWin;
            foreach (var p in players) h = h * 31 + (int)p.NetworkObjectId * 7 + p.Score;
            if (h == hash)
            {
                Quieten(gm);
                return;
            }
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
                items.Add(item.Root); // Add moves an element already in place
            }
            gone.Clear();
            foreach (var (id, item) in byPlayer)
                if (item.Root.userData == null)
                {
                    item.Root.RemoveFromHierarchy();
                    gone.Add(id);
                }
            foreach (var id in gone) byPlayer.Remove(id);

            var winner = players.FirstOrDefault(p => p.Score > 0 && gm.PointsToWin - p.Score <= 3 && p.Score < gm.PointsToWin);
            close = winner;
            if (winner) Set(matchPoint, Loc.T("hud.match.point", ("player", winner.DisplayName)));
            Quieten(gm);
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

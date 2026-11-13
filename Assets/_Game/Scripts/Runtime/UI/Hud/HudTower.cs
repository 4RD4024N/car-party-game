using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// Zone A (UI_HUD_PLAN 5, 8.1): the round's standings by the round's own measure (the mode's
    /// <see cref="Modes.GameMode.HudRanks"/>), not the match points. A row per player, made once and moved: a change of
    /// place slides it to its new spot (no rows built again). The local player's row is framed yellow; a player out is
    /// dimmed, struck through and at the bottom; 5 to 8 players get slimmer rows; a team round groups the rows under
    /// ▲ and ● heads.
    /// </summary>
    public sealed class HudTower : VisualElement
    {
        const float RowHeight = 46f, CompactHeight = 34f, HeadHeight = 30f, Gap = 4f;

        sealed class Row
        {
            public VisualElement Root, Fill, Bar, Badge;
            public Label Rank, Slot, Name, Value;
            public bool Seen;
            public HudIcon ShownBadge = (HudIcon)(-1);
        }

        readonly Dictionary<ulong, Row> rows = new();
        readonly List<HudRankEntry> entries = new();
        readonly List<HudRankEntry> ordered = new();
        readonly Label[] heads = new Label[2];
        readonly List<ulong> gone = new();

        /// <summary>The rows as last shown, top to bottom (the match table reads this round's places from it).</summary>
        public IReadOnlyList<HudRankEntry> Entries => ordered;

        public HudTower()
        {
            AddToClassList("hud-tower");
            pickingMode = PickingMode.Ignore;
            for (int team = 0; team < 2; team++)
            {
                heads[team] = Loc.Bind(NewLabel("tower-team-head", team == 0 ? "tower-team-head--red" : "tower-team-head--blue"),
                    team == 0 ? "hud.team.red" : "hud.team.blue");
                heads[team].style.color = TeamColor(team);
                Show(heads[team], false);
                Add(heads[team]);
            }
        }

        public void Refresh(GameManager gm)
        {
            entries.Clear();
            var mode = gm ? gm.Mode : null;
            var players = gm ? gm.Players : null;
            if (mode) mode.HudRanks(players, entries);
            else if (players != null)
                foreach (var p in players)
                    if (p) entries.Add(HudRankEntry.For(p));

            // A team round: one group per team (red first), each in the mode's order.
            ordered.Clear();
            bool teams = entries.Any(e => e.Team >= 0);
            ordered.AddRange(teams ? entries.OrderBy(e => e.Team < 0 ? 2 : e.Team) : entries);

            bool compact = ordered.Count > 4;
            EnableInClassList("hud-tower--compact", compact);
            float height = compact ? CompactHeight : RowHeight;

            foreach (var row in rows.Values) row.Seen = false;
            Show(heads[0], false);
            Show(heads[1], false);
            var local = NetworkPlayer.Local;
            float y = 0f;
            int lastTeam = -2;
            foreach (var e in ordered)
            {
                if (!e.Player) continue;
                if (teams && e.Team >= 0 && e.Team <= 1 && e.Team != lastTeam)
                {
                    if (lastTeam >= 0) y += Gap * 2f;
                    lastTeam = e.Team;
                    var head = heads[e.Team];
                    Show(head, true);
                    head.style.top = y;
                    y += HeadHeight;
                }
                var r = Get(e.Player);
                r.Seen = true;
                Fill(r, e, e.Player == local);
                r.Root.style.top = y;
                r.Root.style.height = height;
                y += height + Gap;
            }

            gone.Clear();
            foreach (var (id, row) in rows)
                if (!row.Seen)
                {
                    row.Root.RemoveFromHierarchy();
                    gone.Add(id);
                }
            foreach (var id in gone) rows.Remove(id);
            style.height = y;
        }

        Row Get(NetworkPlayer player)
        {
            ulong id = player.NetworkObjectId;
            if (rows.TryGetValue(id, out var row)) return row;
            row = new Row
            {
                Root = Make(new VisualElement(), "tower-row"),
                Rank = NewLabel("tower-rank"),
                Slot = NewLabel("tower-slot"),
                Name = NewLabel("tower-name"),
                Value = NewLabel("tower-value"),
                Badge = Make(new VisualElement(), "tower-badge"),
                Bar = Make(new VisualElement(), "tower-bar"),
                Fill = Make(new VisualElement(), "tower-fill"),
            };
            var strike = Make(new VisualElement(), "tower-strike");
            row.Bar.Add(row.Fill);
            row.Root.Add(row.Rank);
            row.Root.Add(row.Slot);
            row.Root.Add(row.Name);
            row.Root.Add(row.Badge);
            row.Root.Add(row.Value);
            row.Root.Add(row.Bar);
            row.Root.Add(strike);
            // Placed before the slide is switched on: a new row appears in its place, it does not fly in.
            row.Root.AddToClassList("tower-row--new");
            row.Root.schedule.Execute(() => row.Root.RemoveFromClassList("tower-row--new")).ExecuteLater(50);
            rows[id] = row;
            Add(row.Root);
            return row;
        }

        static void Fill(Row r, in HudRankEntry e, bool local)
        {
            var p = e.Player;
            Set(r.Rank, e.Rank > 0 ? e.Rank.ToString() : string.Empty);
            Set(r.Slot, (p.Slot + 1).ToString());
            Set(r.Name, p.DisplayName);
            Set(r.Value, Value(e));
            r.Root.style.borderLeftColor = p.Color;
            r.Slot.style.backgroundColor = p.Color;
            r.Slot.style.color = p.TextColor.grayscale > 0.5f ? new Color(0.08f, 0.08f, 0.1f) : Color.white;
            r.Name.style.color = local ? Color.white : p.TextColor;
            r.Root.EnableInClassList("tower-row--local", local);
            r.Root.EnableInClassList("tower-row--out", e.State == HudRankState.Out);
            bool done = e.State == HudRankState.Finished;
            r.Root.EnableInClassList("tower-row--done", done);
            r.Root.EnableInClassList("tower-row--first", done && e.Rank == 1);
            r.Root.EnableInClassList("tower-row--watching", e.State == HudRankState.Watching);
            if (e.Team >= 0) r.Root.style.borderRightColor = TeamColor(e.Team);
            r.Root.EnableInClassList("tower-row--team", e.Team >= 0);

            bool bar = e.Max > 0f;
            Show(r.Bar, bar);
            if (bar) r.Fill.style.width = Length.Percent(Mathf.Clamp01(e.Value / e.Max) * 100f);

            // Through: a chequered flag on the row, the cup for the first (unless the mode has its own badge for it).
            var badge = e.Badge > HudIcon.None ? e.Badge : done ? (e.Rank == 1 ? HudIcon.Trophy : HudIcon.Finish) : HudIcon.None;
            if (r.ShownBadge != badge)
            {
                if (r.ShownBadge > HudIcon.None) r.Badge.RemoveFromClassList(HudSlots.IconClass(r.ShownBadge));
                r.ShownBadge = badge;
                if (badge > HudIcon.None) r.Badge.AddToClassList(HudSlots.IconClass(badge));
                Show(r.Badge, badge > HudIcon.None);
            }
        }
    }
}

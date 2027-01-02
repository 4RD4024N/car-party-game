using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Modes;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Zone A: the round's standings, a row per player, made once and slid to the new place.</summary>
    public sealed class HudTower : VisualElement
    {
        const float RowHeight = 46f, CompactHeight = 34f, MiniHeight = 33f, HeadHeight = 30f, Gap = 4f;

        sealed class Row
        {
            public VisualElement Root, Fill, Bar, Badge;
            public Label Rank, Slot, Name, Value, Move;
            public bool Seen;
            public PlaceWatch Place;
            public int Way;
            public HudIcon ShownBadge = (HudIcon)(-1);
        }

        readonly Dictionary<ulong, Row> rows = new();
        readonly List<HudRankEntry> entries = new();
        readonly List<HudRankEntry> ordered = new();
        readonly Label[] heads = new Label[2];
        readonly List<ulong> gone = new();

        public IReadOnlyList<HudRankEntry> Entries => ordered;

        /// <summary>The local player and the cars right ahead and behind in full, everybody else a smaller card in their place, each with the gap to the one ahead (or a row of squares, GameMode.HudPips). All in full while out.</summary>
        public bool Near;

        readonly HudPips pips = new();
        bool squares;

        readonly List<HudRankEntry> shown = new();
        bool board;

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
            Show(pips, false);
            Add(pips);
        }

        public void Refresh(GameManager gm)
        {
            entries.Clear();
            var mode = gm ? gm.Mode : null;
            squares = Near && mode && mode.HudPips;
            board = false;
            if (mode) mode.HudRanks(gm.Players, entries);
            else if (gm)
                foreach (var p in gm.Players)
                    if (p) entries.Add(HudRankEntry.For(p));
            Lay();
        }

        /// <summary>The room's own board, without a mode: best laps round its circuit.</summary>
        public void Refresh(LapCircuit circuit)
        {
            entries.Clear();
            squares = false;
            board = true;
            circuit.HudRanks(entries);
            Lay();
        }

        void Lay()
        {
            ordered.Clear();
            bool teams = entries.Any(e => e.Team >= 0);
            ordered.AddRange(teams ? entries.OrderBy(e => e.Team < 0 ? 2 : e.Team) : entries);

            var local = NetworkPlayer.Local;
            shown.Clear();
            // out of it there is time to read: the whole list
            bool squared = (squares || Near && teams) && ordered.Exists(e => e.Player && e.Player == local && e.State == HudRankState.Playing);
            Show(pips, squared);
            if (squared) pips.Refresh(ordered);
            int mine = squared ? -1 : Near && !teams ? ordered.FindIndex(e => e.Player && e.Player == local && e.State == HudRankState.Playing) : -1;
            if (squared) shown.Clear();
            else shown.AddRange(ordered);
            int first = 0;
            if (mine >= 0) first = FirstNear(ordered.Count, mine);
            if (Near && !teams && !board) Intervals(shown);
            EnableInClassList("hud-tower--near", mine >= 0);

            bool compact = mine < 0 && shown.Count > 4;
            EnableInClassList("hud-tower--compact", compact);
            float height = compact ? CompactHeight : RowHeight;

            foreach (var row in rows.Values) row.Seen = false;
            Show(heads[0], false);
            Show(heads[1], false);
            float y = 0f;
            int lastTeam = -2;
            for (int i = 0; i < shown.Count; i++)
            {
                var e = shown[i];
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
                bool mini = mine >= 0 && (i < first || i >= first + NearRows);
                r.Root.EnableInClassList("tower-row--mini", mini);
                Move(r, teams || e.Rank <= 0 ? 0 : r.Place.Step(e.Rank, shown.Count, UiClock.Now));
                // too small, or on green or red: white; the square beside it has the colour
                if (mini || r.Way != 0) r.Name.style.color = Color.white;
                float tall = mini ? MiniHeight : height;
                r.Root.style.top = y;
                r.Root.style.height = tall;
                y += tall + Gap;
            }

            gone.Clear();
            foreach (var (id, row) in rows)
                if (!row.Seen)
                {
                    row.Root.RemoveFromHierarchy();
                    gone.Add(id);
                }
            foreach (var id in gone) rows.Remove(id);
            style.height = squared ? StyleKeyword.Auto : y;
        }

        // the car that got by goes over the other one, both marked
        static void Move(Row r, int way)
        {
            if (r.Way == way) return;
            r.Way = way;
            Set(r.Move, way > 0 ? "▲" : way < 0 ? "▼" : string.Empty);
            r.Root.EnableInClassList("tower-row--up", way > 0);
            r.Root.EnableInClassList("tower-row--down", way < 0);
            if (way > 0) r.Root.BringToFront();
        }

        const int NearRows = 3;

        static int FirstNear(int count, int mine) => Mathf.Clamp(mine - 1, 0, Mathf.Max(0, count - NearRows));

        /// <summary>The gaps to the leader turned into the gap to the car right ahead, as on a race broadcast; the leader's row names the column. Scores stay as they are.</summary>
        public static void Intervals(List<HudRankEntry> all)
        {
            if (!all.Exists(static e => IsGap(e.Kind))) return;
            // from the back, so that the one ahead still has its gap to the leader
            for (int i = all.Count - 1; i > 0; i--)
            {
                var e = all[i];
                if (!IsGap(e.Kind) || !string.IsNullOrEmpty(e.ValueKey)) continue;
                if (IsGap(e.AheadKind))
                {
                    (e.Kind, e.Value) = (e.AheadKind, e.Ahead);
                    all[i] = e;
                    continue;
                }
                var ahead = all[i - 1];
                // no gap of its own: the leader, or in right behind it
                bool zero = i == 1 || !IsGap(ahead.Kind) && ahead.State == HudRankState.Finished;
                // seconds to one and metres to the other do not subtract
                if (zero || ahead.Kind == e.Kind) e.Value = Mathf.Max(0f, e.Value - (zero ? 0f : ahead.Value));
                else e.Kind = HudValueKind.None;
                all[i] = e;
            }
            var first = all[0];
            if (first.State == HudRankState.Playing && string.IsNullOrEmpty(first.ValueKey)) first.ValueKey = "hud.tower.interval";
            all[0] = first;
        }

        static bool IsGap(HudValueKind kind) => kind is HudValueKind.GapSeconds or HudValueKind.GapMetres;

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
                Move = NewLabel("hud-text", "tower-move"),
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
            row.Root.Add(row.Move);
            // before the slide is switched on: a new row appears in place, it does not fly in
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
            r.Slot.style.color = p.Color.grayscale > 0.5f ? new Color(0.08f, 0.08f, 0.1f) : Color.white;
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
            if (bar) SmoothBar.Width(r.Fill, e.Value / e.Max);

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

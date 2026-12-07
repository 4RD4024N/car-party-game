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
    /// <summary>The full match table while Tab is held; rebuilt only when something changes.</summary>
    public sealed class HudScoreTable : VisualElement
    {
        readonly VisualElement rows;
        int hash;

        public HudScoreTable()
        {
            AddToClassList("score-table");
            pickingMode = PickingMode.Ignore;
            Add(Loc.Bind(NewLabel("score-table-title"), "hud.table.title"));
            var head = Make(new VisualElement(), "score-table-row", "score-table-row--head");
            head.Add(Make(new Label(), "score-table-rank"));
            head.Add(Loc.Bind(NewLabel("score-table-name"), "hud.table.player"));
            head.Add(Loc.Bind(NewLabel("score-table-cell"), "hud.table.points"));
            head.Add(Loc.Bind(NewLabel("score-table-cell"), "hud.table.left"));
            head.Add(Loc.Bind(NewLabel("score-table-cell"), "hud.table.round"));
            head.Add(Loc.Bind(NewLabel("score-table-cell", "score-table-ping"), "hud.table.ping"));
            Add(head);
            rows = Make(new VisualElement(), "score-table-rows");
            Add(rows);
        }

        public void Refresh(GameManager gm, IReadOnlyList<HudRankEntry> round)
        {
            var players = gm.Players.Where(p => p).OrderByDescending(p => p.Score).ThenBy(p => p.Slot).ToList();
            int h = gm.PointsToWin * 17 + Loc.Language.GetHashCode();
            foreach (var p in players) h = h * 31 + (int)p.NetworkObjectId * 7 + p.Score * 3 + RoundPlace(round, p) + PingOf(p) / PingStep * 13;
            if (h == hash) return;
            hash = h;

            rows.Clear();
            int place = 0, lastScore = int.MinValue;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p.Score != lastScore) place = i + 1; // a tie shares the place
                lastScore = p.Score;
                var row = Make(new VisualElement(), "score-table-row");
                row.style.borderLeftColor = p.Color;
                row.EnableInClassList("score-table-row--local", p == NetworkPlayer.Local);
                row.Add(Text(place.ToString(), "score-table-rank"));
                var name = Text(p.DisplayName, "score-table-name");
                name.style.color = p.TextColor;
                row.Add(name);
                row.Add(Text(p.Score.ToString(), "score-table-cell", "score-table-points"));
                row.Add(Text(Mathf.Max(0, gm.PointsToWin - p.Score).ToString(), "score-table-cell"));
                int roundPlace = RoundPlace(round, p);
                row.Add(Text(roundPlace > 0 ? roundPlace + "." : "—", "score-table-cell"));
                int ping = PingOf(p);
                var pingCell = Text(ping > 0 ? ping + " ms" : "—", "score-table-cell", "score-table-ping");
                pingCell.EnableInClassList("score-table-ping--bad", ping > BadPing);
                row.Add(pingCell);
                rows.Add(row);
            }
        }

        // rebuilt in steps, not at every millisecond of change
        const int PingStep = 10, BadPing = 150;

        // the host and bots have no trip to the host: no number
        static int PingOf(NetworkPlayer p) => p.IsBot || p.IsHostPlayer ? 0 : p.Ping;

        static int RoundPlace(IReadOnlyList<HudRankEntry> round, NetworkPlayer p)
        {
            if (round == null) return 0;
            foreach (var e in round)
                if (e.Player == p) return e.Rank;
            return 0;
        }

        static Label Text(string text, params string[] classes)
        {
            var label = NewLabel(classes);
            label.text = text;
            return label;
        }
    }
}

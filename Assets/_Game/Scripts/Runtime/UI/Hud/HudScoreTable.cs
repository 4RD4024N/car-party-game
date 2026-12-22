using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Modes.Hud;
using CarParty.Networking;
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

            // the round's mode in full: the card only gets its first sentence in
            rules = Make(new VisualElement(), "score-table-rules");
            rulesTitle = NewLabel("score-table-rules-title");
            rulesText = new GlyphText();
            rulesText.AddToClassList("score-table-rules-text");
            rulesRole = NewLabel("score-table-rules-role");
            rulesKeys = new GlyphText();
            rulesKeys.AddToClassList("score-table-rules-keys");
            rules.Add(rulesTitle);
            rules.Add(rulesRole);
            rules.Add(rulesText);
            rules.Add(rulesKeys);
            Add(rules);
        }

        readonly VisualElement rules;
        readonly Label rulesTitle, rulesRole;
        readonly GlyphText rulesText, rulesKeys;

        void RefreshRules(GameManager gm)
        {
            var mode = gm.Mode;
            string text = mode ? mode.Instructions : string.Empty;
            Show(rules, !string.IsNullOrEmpty(text));
            if (string.IsNullOrEmpty(text)) return;
            Set(rulesTitle, mode.DisplayName);
            rulesText.Template = text;
            var local = NetworkPlayer.Local;
            string role = local && local.IsInWorld ? Modes.GameMode.BadgeLabel(local.Badge) : string.Empty;
            Show(rulesRole, !string.IsNullOrEmpty(role));
            if (!string.IsNullOrEmpty(role)) Set(rulesRole, Loc.T("hud.table.role", ("a", role)));
            rulesKeys.Key = ModeIntro.KeysKey(mode);
            Show(rulesKeys, !rulesKeys.IsEmpty);
        }

        public void Refresh(GameManager gm, IReadOnlyList<HudRankEntry> round)
        {
            RefreshRules(gm);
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
                if (p.Score != lastScore) place = i + 1;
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
                pingCell.EnableInClassList("score-table-ping--bad", ping > LinkHealth.BadPing);
                row.Add(pingCell);
                rows.Add(row);
            }
        }

        const int PingStep = 10;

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

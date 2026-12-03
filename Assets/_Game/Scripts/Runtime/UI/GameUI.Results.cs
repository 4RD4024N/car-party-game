using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    public partial class GameUI
    {
        // ================= Results (match end) =================

        void BuildResults()
        {
            resultsPanel = With(new VisualElement(), "panel", "results-panel", "anim-in", "anim-swoosh", "pop");
            resultsTitle = Text("", "title");
            resultsPanel.Add(resultsTitle);
            // The table: place, player (their titles under the name), rounds won, match points.
            var columns = With(new VisualElement(), "result-columns");
            columns.Add(With(Loc.Bind(Text("", "result-col", "result-col--rank"), "results.col.rank"), "result-rank-col"));
            columns.Add(Loc.Bind(Text("", "result-col", "result-col--player"), "results.col.player"));
            columns.Add(Loc.Bind(Text("", "result-col", "result-col--rounds"), "results.col.rounds"));
            columns.Add(Loc.Bind(Text("", "result-col", "result-col--points"), "results.col.points"));
            resultsPanel.Add(columns);
            resultsRows = new VisualElement();
            resultsPanel.Add(resultsRows);

            resultsXp = With(new VisualElement(), "level-block", "results-xp");
            var head = With(new VisualElement(), "level-head");
            resultsLevel = Text("", "level-number");
            resultsXpNote = Text("", "level-xp");
            head.Add(resultsLevel);
            head.Add(resultsXpNote);
            resultsXp.Add(head);
            var bar = With(new VisualElement(), "level-bar");
            resultsXpFill = With(new VisualElement(), "level-fill");
            bar.Add(resultsXpFill);
            resultsXp.Add(bar);
            resultsGains = With(new VisualElement(), "xp-gains");
            resultsXp.Add(resultsGains);
            resultsUnlocked = Text("", "level-up");
            resultsXp.Add(resultsUnlocked);
            resultsPanel.Add(resultsXp);

            resultsSummary = new VisualElement();
            resultsPanel.Add(resultsSummary);

            resultsBack = Btn(string.Empty, OnResultsBack, "btn-primary", "results-button");
            resultsLeave = Btn(string.Empty, () => SessionManager.Instance.LeaveRoom(), "results-button");
            Loc.Bind(resultsLeave, "results.leave");
            resultsPanel.Add(With(Row(resultsBack, resultsLeave), "results-buttons"));
            resultsFooter = Text("", "muted");
            resultsFooter.style.unityTextAlign = TextAnchor.MiddleCenter;
            resultsFooter.style.marginTop = 10;
            resultsPanel.Add(resultsFooter);
            root.Add(resultsPanel);
        }

        void OnResultsBack()
        {
            var gm = GameManager.Instance;
            if (!gm || gm.State != GameState.MatchEnd || resultsAskedBack) return;
            resultsAskedBack = true;
            gm.RequestBackToRoom();
            SoundBank.PlayUi(SoundBank.UiConfirm, 0.6f);
        }

        // The match's XP (Progression): the bar fills from where the match began to now, a level at a time, and every
        // level it passes says so - with a fanfare and what it opened.
        void RefreshResultsXp()
        {
            int start = Progression.MatchStartXp, now = Progression.Xp;
            var local = NetworkPlayer.Local;
            bool earned = local && !local.IsBot && now > start && Progression.MatchGains.Count > 0;
            Show(resultsXp, earned);
            if (!earned) return;
            if (resultsXpSince < 0f)
            {
                resultsXpSince = Time.unscaledTime;
                resultsShownLevel = Progression.LevelAt(start);
                resultsUnlocked.text = string.Empty;
                Show(resultsUnlocked, false);
                resultsGainsSignature = null;
            }

            string gainsSignature = string.Join("|", Progression.MatchGains.Select(g => $"{g.reason}:{g.xp}"));
            if (gainsSignature != resultsGainsSignature)
            {
                resultsGainsSignature = gainsSignature;
                resultsGains.Clear();
                foreach (var (reason, xp) in Progression.MatchGains)
                {
                    var row = With(new VisualElement(), "xp-gain");
                    row.Add(Text(reason, "xp-gain-name"));
                    row.Add(Text($"+{xp}", "xp-gain-value"));
                    resultsGains.Add(row);
                }
            }

            // A moment for the panel to come in (and the match's own XP to be counted), then the bar runs.
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - resultsXpSince - 0.8f) / 2.4f));
            int shown = Mathf.RoundToInt(Mathf.Lerp(start, now, t));
            int level = Progression.LevelAt(shown);
            if (level > resultsShownLevel)
            {
                var opened = new List<string>();
                for (int l = Progression.LevelAt(start) + 1; l <= level; l++)
                    opened.AddRange(Progression.OpenedAt(l).Select(u => u.Name));
                resultsShownLevel = level;
                resultsUnlocked.text = opened.Count > 0 ? Loc.T("results.levelup.opened", ("a", string.Join(", ", opened))) : Loc.T("results.levelup");
                Show(resultsUnlocked, true);
                resultsXp.AddToClassList("results-xp--up");
                resultsXp.schedule.Execute(() => resultsXp.RemoveFromClassList("results-xp--up")).ExecuteLater(400);
                SoundBank.Play2D(SoundBank.LevelUp, 0.6f);
            }
            SetText(resultsLevel, Loc.T("results.level", ("a", level)));
            SetText(resultsXpNote, Loc.T("results.xp.gain", ("a", shown - start)));
            resultsXpFill.style.width = Length.Percent(Progression.LevelProgress(shown) * 100f);
        }

        void RefreshResults(GameManager gm)
        {
            RefreshResultsXp();
            var champions = gm.MatchChampions;
            SetText(resultsTitle, champions.Count > 0
                ? Loc.T("results.champion", ("player", string.Join(" & ", champions.Select(c => c.DisplayName)))) : Loc.T("results.over"));
            if (champions.Count > 0) resultsTitle.style.color = champions[0].Color;

            // The buttons: back to the room (pressed: waiting for the others, the host's press ends it), leave.
            string back = resultsAskedBack
                ? Loc.T("results.waiting", ("a", Mathf.Max(1, gm.BackToRoomVotes)), ("b", gm.BackToRoomNeeded))
                : Loc.T("results.back");
            if (resultsBack.text != back) resultsBack.text = back;
            resultsBack.EnableInClassList("results-button--waiting", resultsAskedBack);
            SetText(resultsFooter, Loc.T("results.auto", ("a", Mathf.CeilToInt(gm.StateTimeRemaining))));

            var ranked = gm.Players.Where(p => p).OrderByDescending(p => p.Score).ToList();
            var awards = gm.Awards.ToList();
            string signature = string.Join("|", ranked.Select(p => $"{p.DisplayName}:{p.Score}:{gm.RoundWinsOf(p)}")) + $"#{awards.Count}";
            if (signature == resultsSignature) return;
            resultsSignature = signature;
            resultsRows.Clear();
            for (int i = 0; i < ranked.Count; i++)
            {
                var p = ranked[i];
                int place = 1 + ranked.Count(o => o.Score > p.Score);
                var dot = With(new VisualElement(), "dot");
                dot.style.backgroundColor = p.Color;
                var name = With(new Label(p.DisplayName), "result-name");
                name.enableRichText = false;
                name.style.color = p.TextColor;
                // The titles this player took (the match's awards go by name).
                var titles = awards.Where(a => a.who == p.DisplayName).Select(a => a.title).ToList();
                var who = With(new VisualElement(), "result-who");
                who.Add(name);
                if (titles.Count > 0)
                {
                    var title = With(new Label(string.Join("  ·  ", titles)), "result-title");
                    title.enableRichText = false;
                    who.Add(title);
                }
                var row = With(Row(With(new Label(Loc.T("results.rank", ("a", place))), "result-rank"), dot, who,
                    With(new Label(gm.RoundWinsOf(p).ToString()), "result-rounds"),
                    With(new Label(p.Score.ToString()), "result-score")), "result-row");
                if (place <= 3) row.AddToClassList($"result-row--{place}"); // gold, silver, bronze
                row.EnableInClassList("result-row--local", p == NetworkPlayer.Local);
                resultsRows.Add(row);
            }
            resultsSummary.Clear();
        }
    }
}

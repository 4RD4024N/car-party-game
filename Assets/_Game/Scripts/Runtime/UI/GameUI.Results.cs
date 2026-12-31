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
        void BuildResults()
        {
            podiumNames = new PodiumNames();
            root.Add(podiumNames);
            // no swoosh from Show: the panel waits for the podium and plays its own entrance (RefreshResults)
            resultsPanel = With(new VisualElement(), "panel", "results-panel", "anim-in", "pop");
            resultsTitle = Text("", "title");
            resultsPanel.Add(resultsTitle);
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
            resultsLeave = Btn(string.Empty, null, "results-button");
            resultsLeaving = new AskTwice(resultsLeave, "results.leave", "ui.sure.room", () => SessionManager.Instance.LeaveRoom());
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

        void RefreshResultsXp()
        {
            int start = Progression.MatchStartXp, now = Progression.Xp;
            var local = NetworkPlayer.Local;
            bool earned = local && !local.IsBot && Progression.MatchGains.Count > 0;
            Show(resultsXp, earned);
            if (!earned) return;
            if (resultsXpSince < 0f)
            {
                resultsXpSince = UiClock.Now;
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
                    var value = Text(xp >= 0 ? $"+{xp}" : $"−{-xp}", "xp-gain-value");
                    value.EnableInClassList("xp-gain-value--lost", xp < 0);
                    row.Add(value);
                    resultsGains.Add(row);
                }
            }

            // let the panel animate in first
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((UiClock.Now - resultsXpSince - 0.8f) / 2.4f));
            int shown = Mathf.RoundToInt(Mathf.Lerp(start, now, t));
            int level = Progression.LevelAt(shown);
            if (level > resultsShownLevel)
            {
                var opened = new List<string>();
                for (int l = Progression.LevelAt(start) + 1; l <= level; l++)
                    opened.AddRange(Progression.OpenedAt(l).Select(u => u.Name));
                resultsShownLevel = level;
                resultsUnlocked.text = opened.Count > 0 ? Loc.T("results.levelup.opened", ("a", string.Join(", ", opened))) : Loc.T("results.levelup");
                if (WheelTickets.Pool().Count > 0) resultsUnlocked.text += " · " + Loc.Plural("ui.feed.wheel.turn", level - Progression.LevelAt(start));
                Show(resultsUnlocked, true);
                resultsXp.AddToClassList("results-xp--up");
                resultsXp.schedule.Execute(() => resultsXp.RemoveFromClassList("results-xp--up")).ExecuteLater(400);
                SoundBank.Play2D(SoundBank.LevelUp, 0.6f);
            }
            SetText(resultsLevel, Loc.T("results.level", ("a", level)));
            SetText(resultsXpNote, Loc.T("results.xp.gain", ("a", shown - start)));
            resultsXpFill.style.width = Length.Percent(Progression.LevelProgress(shown) * 100f);
        }

        PodiumNames podiumNames;

        bool PodiumEye(Vector3 world, out Vector2 at)
        {
            at = default;
            var cam = Camera.main;
            if (!cam || root.panel == null || cam.WorldToViewportPoint(world).z < 0.5f) return false;
            at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, cam);
            return true;
        }

        int resultsCeremony = -1;

        void RefreshResults(GameManager gm)
        {
            // the podium's reveal plays first; the panel comes in beside its wide shot
            bool held = PodiumStage.HoldsResults;
            resultsPanel.style.visibility = held ? Visibility.Hidden : Visibility.Visible;
            if (held) return;
            if (resultsCeremony != PodiumStage.Shows)
            {
                resultsCeremony = PodiumStage.Shows;
                PlayIn(resultsPanel);
                SoundBank.PlayUi(SoundBank.UiSwoosh, 0.5f);
            }
            RefreshResultsXp();
            // the match is over: only the host still takes something from the others by leaving
            var session = SessionManager.Instance;
            resultsLeaving.Say("results.leave", "ui.sure.room", ask: session && session.IsHost && !session.IsPractice);
            var champions = gm.MatchChampions;
            SetText(resultsTitle, champions.Count > 0
                ? Loc.T("results.champion", ("player", string.Join(" & ", champions.Select(c => c.DisplayName)))) : Loc.T("results.over"));
            if (champions.Count > 0) resultsTitle.style.color = champions[0].TextColor;
            // shared wins and a full room: smaller, so the panel stays on the screen
            resultsPanel.EnableInClassList("results-panel--shared", champions.Count > 1);
            resultsPanel.EnableInClassList("results-panel--full", gm.Players.Count(p => p) > 5);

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
            // the first time the table is up its rows slide in under the panel and the totals roll up
            bool roll = !resultsRowsRolled;
            resultsRowsRolled = true;
            for (int i = 0; i < ranked.Count; i++)
            {
                var p = ranked[i];
                int place = 1 + ranked.Count(o => o.Score > p.Score);
                var dot = With(new VisualElement(), "dot");
                dot.style.backgroundColor = p.Color;
                var name = With(new Label(p.DisplayName), "result-name");
                name.enableRichText = false;
                name.style.color = p.TextColor;
                var titles = awards.Where(a => a.who == p.DisplayName).Select(a => a.title).ToList();
                var who = With(new VisualElement(), "result-who");
                who.Add(name);
                if (titles.Count > 0)
                {
                    var title = With(new Label(string.Join("  ·  ", titles)), "result-title");
                    title.enableRichText = false;
                    who.Add(title);
                }
                var score = With(new Label(p.Score.ToString()), "result-score");
                var row = With(Row(With(new Label(Loc.T("results.rank", ("a", place))), "result-rank"), dot, who,
                    With(new Label(gm.RoundWinsOf(p).ToString()), "result-rounds"), score), "result-row");
                if (roll)
                {
                    BroadcastMotion.SlideIn(row, i, 32f, 0.2f);
                    BroadcastMotion.Roll(score, 0, p.Score, 0.3f + i * BroadcastMotion.RowStagger, 0.7f, v => v.ToString());
                }
                if (place <= 3) row.AddToClassList($"result-row--{place}");
                row.EnableInClassList("result-row--local", p == NetworkPlayer.Local);
                resultsRows.Add(row);
            }
            resultsSummary.Clear();
        }
    }
}

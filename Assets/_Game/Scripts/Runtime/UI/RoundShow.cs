using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Modes.Hud;
using CarParty.Players;
using CarParty.UI.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// A round's end as a short sequence (task A-01; UI_HUD_PLAN 8.2), before the vote opens
    /// (<see cref="GameManager.RoundShowSeconds"/>):
    /// <list type="number">
    /// <item>the banner - ROUND OVER and the winners' names, or DRAW · NO POINTS - with confetti when this machine won, the
    /// camera circling the winning car;</item>
    /// <item>the round's standings dropping in row by row, each with the mode's own measure (as the tower showed it at
    /// the end: a time, health, points, %);</item>
    /// <item>the points: +3 / +2 / +1 on the rows that scored, a separate +1 DRONE for a hit from the drone;</item>
    /// <item>the match table: the board turns into the match points, the bars growing from before the round to now,
    /// the rows sliding into their new order, the leader crowned; one within three of the target pulses yellow;</item>
    /// <item>the round's feats and this machine's new best, as one-line cards (when there are any).</item>
    /// </list>
    /// All of it from replicated state: the scores, the round's winners, the match log's feats, the tower as this
    /// machine last saw it.
    /// </summary>
    public sealed class RoundShow : VisualElement
    {
        // The beats, in seconds into the round's end.
        const float BoardAt = 1.4f, PointsAt = 3.4f, MatchAt = 5f, FeatsAt = 7.6f;
        // Inside the match table's step: the round's badges fly to the match points, the points count up as they land
        // (the bar's new part growing in a lighter shade, a +N staying beside them), then the rows take their new order.
        const float FlyAt = 0.15f, FlyTime = 0.4f, CountAt = 0.55f, CountTime = 1f, ReorderAt = 1.7f;
        const float CutAfter = 0.35f;   // s into the round's end before the camera cuts to the winner
        const float RowHeight = 48f, RowStagger = 0.09f, ReorderTime = 0.5f, BarGrowTime = 0.8f;
        const int MaxNames = 4;

        sealed class Row
        {
            public NetworkPlayer player;
            public VisualElement root, badges, bar, fill, gain, crown;
            public Label rank, name, metric, score, gained;
            public int roundIndex, matchIndex, before, drone, after, shown = -1;
            // How far each badge flies to land on the match points (px, measured once the table is laid out).
            public readonly List<float> flights = new();
            public float from, to;
            public bool point, outOfIt, crownWanted;
        }

        readonly VisualElement banner, board, columns, rowsBox, featsBox;
        readonly Label bannerTag, bannerNames, bannerSub, boardTitle, leaderRibbon, colPlayer, colMetric, colPoints, colMatch;
        readonly Confetti confetti;
        readonly List<Row> rows = new();
        // Every machine: each player's match points as the round began, their drone hits in it, and the tower as it last
        // stood while the round was on (who, place, the mode's value).
        readonly Dictionary<ulong, int> before = new();
        readonly Dictionary<ulong, int> droneHits = new();
        readonly List<(ulong id, int rank, string value, bool outOfIt)> tower = new();
        readonly List<HudRankEntry> towerRows = new();
        // The measure's name for the column header (the mode's own, else by the kind of number); null: no numbers.
        string metricKey;
        float nextTowerLook;
        bool showing, boardBuilt, pointsShown, matchShown, featsShown, leaderChanged;
        float shownAt;
        NetworkPlayer winner;

        /// <summary>Up now (GameUI leaves its own round-end line out meanwhile).</summary>
        public bool IsShowing => showing;

        public RoundShow()
        {
            AddToClassList("cp-layer");
            pickingMode = PickingMode.Ignore;
            confetti = new Confetti();
            Add(confetti);

            banner = Make<VisualElement>("rs-banner");
            bannerTag = Make<Label>("rs-banner-tag");
            bannerNames = Make<Label>("rs-banner-names");
            bannerNames.enableRichText = false;
            bannerSub = Make<Label>("rs-banner-sub");
            banner.Add(bannerTag);
            banner.Add(bannerNames);
            banner.Add(bannerSub);
            Add(banner);

            board = Make<VisualElement>("rs-board");
            var head = Make<VisualElement>("rs-board-head");
            boardTitle = Make<Label>("rs-board-title");
            leaderRibbon = Make<Label>("rs-leader");
            head.Add(boardTitle);
            head.Add(leaderRibbon);
            board.Add(head);
            // The column headers: what the number beside each name is (the mode's measure), then the points, then the
            // match points.
            columns = Make<VisualElement>("rs-columns");
            columns.Add(Make<VisualElement>("rs-col-rank"));
            colPlayer = Make<Label>("rs-col");
            colPlayer.AddToClassList("rs-col--player");
            colMetric = Make<Label>("rs-col");
            colMetric.AddToClassList("rs-col--metric");
            colPoints = Make<Label>("rs-col");
            colPoints.AddToClassList("rs-col--points");
            colMatch = Make<Label>("rs-col");
            colMatch.AddToClassList("rs-col--match");
            columns.Add(colPlayer);
            columns.Add(colMetric);
            columns.Add(colPoints);
            columns.Add(colMatch);
            board.Add(columns);
            rowsBox = Make<VisualElement>("rs-rows");
            board.Add(rowsBox);
            Add(board);

            featsBox = Make<VisualElement>("rs-feats");
            Add(featsBox);

            GameManager.ChaosScored += OnDroneHit;
            style.display = DisplayStyle.None;
        }

        static T Make<T>(string className) where T : VisualElement, new()
        {
            var e = new T { pickingMode = PickingMode.Ignore };
            e.AddToClassList(className);
            return e;
        }

        void OnDroneHit(NetworkPlayer by)
        {
            if (by) droneHits[by.NetworkObjectId] = droneHits.GetValueOrDefault(by.NetworkObjectId) + 1;
        }

        /// <summary>Every frame.</summary>
        public void Refresh(GameManager gm, bool inMatch)
        {
            confetti.Tick();
            var state = inMatch && gm ? gm.State : GameState.Lobby;
            // The round's start: the match points the bars grow from, no drone hits yet.
            if (state == GameState.Countdown)
            {
                droneHits.Clear();
                tower.Clear();
                metricKey = null;
                foreach (var p in gm.Players)
                    if (p) before[p.NetworkObjectId] = p.Score;
            }
            if (state == GameState.Playing)
            {
                foreach (var p in gm.Players)
                    if (p && !before.ContainsKey(p.NetworkObjectId)) before[p.NetworkObjectId] = p.Score;
                LookAtTower(gm);
            }

            // Up for the round's end, until the vote takes the screen.
            bool up = state == GameState.RoundEnd && !gm.VoteOpen;
            if (up && !showing) Begin(gm);
            if (!up && showing) End();
            if (!showing) return;

            float age = Time.unscaledTime - shownAt;
            // The banner: in with a punch and a little overshoot, then it holds still.
            float pop = EaseOutBack(Mathf.Clamp01(age / 0.3f));
            float s = Mathf.Lerp(0.8f, 1f, pop);
            banner.style.scale = new Scale(new Vector3(s, s, 1f));
            banner.style.opacity = Mathf.Clamp01(age / 0.12f);

            if (age >= BoardAt && !boardBuilt) BuildBoard(gm);
            if (age >= PointsAt && !pointsShown) ShowPoints();
            if (age >= MatchAt && !matchShown) ShowMatch(gm);
            if (age >= FeatsAt && !featsShown) ShowFeats(gm);
            Animate(age);
            StageWinnerShot(age);
        }

        // A few times a second while the round is on: the tower's rows as the HUD would show them.
        void LookAtTower(GameManager gm)
        {
            if (Time.unscaledTime < nextTowerLook || !gm.Mode) return;
            nextTowerLook = Time.unscaledTime + 0.25f;
            towerRows.Clear();
            gm.Mode.HudRanks(gm.Players, towerRows);
            tower.Clear();
            var kinds = new Dictionary<HudValueKind, int>();
            bool words = false;
            foreach (var r in towerRows)
            {
                if (!r.Player || r.State == HudRankState.Watching) continue;
                tower.Add((r.Player.NetworkObjectId, r.Rank, HudFormat.Value(r), r.State == HudRankState.Out));
                if (!string.IsNullOrEmpty(r.ValueKey)) words = true;
                else if (r.Kind != HudValueKind.None) kinds[r.Kind] = kinds.GetValueOrDefault(r.Kind) + 1;
            }
            var kind = kinds.Count > 0 ? kinds.OrderByDescending(k => k.Value).First().Key : HudValueKind.None;
            metricKey = gm.Mode.HudMetricKey ?? kind switch
            {
                HudValueKind.Count => "hud.metric.points",
                HudValueKind.Seconds => "hud.metric.time",
                HudValueKind.Metres => "hud.metric.distance",
                HudValueKind.Percent => "hud.metric.share",
                HudValueKind.Health => "hud.metric.health",
                HudValueKind.GapMetres or HudValueKind.GapSeconds => "hud.metric.gap",
                _ => words ? "hud.metric.status" : null,
            };
        }

        void Begin(GameManager gm)
        {
            showing = true;
            boardBuilt = pointsShown = matchShown = featsShown = leaderChanged = false;
            shownAt = Time.unscaledTime;
            style.display = DisplayStyle.Flex;
            board.style.display = DisplayStyle.None;
            featsBox.style.display = DisplayStyle.None;
            featsBox.Clear();
            rowsBox.Clear();
            rows.Clear();

            var winners = gm.RoundWinners.Where(p => p).ToList();
            winner = winners.FirstOrDefault(p => p.IsInWorld) ?? winners.FirstOrDefault();
            Color accent = winners.Count > 0 ? winners[0].Color : new Color(0.75f, 0.78f, 0.88f);
            bool mine = winners.Contains(NetworkPlayer.Local);
            bool draw = winners.Count == 0;
            bannerTag.text = Loc.T(mine ? "round.won.you" : "round.over");
            var names = winners.Take(MaxNames).Select(p => p.DisplayName).ToList();
            if (winners.Count > MaxNames) names.Add("+" + (winners.Count - MaxNames));
            bannerNames.text = draw ? Loc.T("round.draw") : string.Join("  ·  ", names);
            bannerNames.style.color = draw ? Color.white : accent;
            bannerSub.text = draw ? Loc.T("round.draw.sub") : string.Empty;
            bannerSub.style.display = draw ? DisplayStyle.Flex : DisplayStyle.None;
            banner.style.borderBottomColor = accent;

            if (!draw)
            {
                // Confetti only for the round this machine won: on every round's end it stops meaning anything.
                if (mine) confetti.Burst(new List<Color> { accent, Color.white, new(1f, 0.78f, 0.17f), accent }, 160);
                SoundBank.Play2D(SoundBank.RoundWin, mine ? 0.85f : 0.55f);
            }
            if (mine) CameraShake.Add(0.25f);
        }

        // Step 2: the round's standings in the tower's order (those it did not show, after), the mode's value on each.
        void BuildBoard(GameManager gm)
        {
            boardBuilt = true;
            board.style.display = DisplayStyle.Flex;
            boardTitle.text = Loc.T("round.board.round");
            leaderRibbon.text = Loc.T("round.leader");
            leaderRibbon.style.display = DisplayStyle.None;
            colPlayer.text = Loc.T("round.col.player");
            colMetric.text = metricKey != null ? Loc.T(metricKey) : string.Empty;
            colMetric.style.display = DisplayStyle.Flex;
            colPoints.text = Loc.T("round.col.points");
            colPoints.style.opacity = 0f;
            colMatch.text = Loc.T("round.col.match");
            colMatch.style.display = DisplayStyle.None;
            var order = new List<(NetworkPlayer p, int rank, string value, bool outOfIt)>();
            foreach (var (id, rank, value, outOfIt) in tower)
            {
                var p = GameManager.FindPlayer(id);
                if (p) order.Add((p, rank, value, outOfIt));
            }
            foreach (var p in gm.Players)
                if (p && order.All(o => o.p != p)) order.Add((p, 0, string.Empty, false));
            var winners = gm.RoundWinners.ToList();
            for (int i = 0; i < order.Count; i++)
            {
                var (p, rank, value, outOfIt) = order[i];
                var row = new Row { player = p, roundIndex = i, outOfIt = outOfIt, root = Make<VisualElement>("rs-row") };
                row.root.style.borderLeftColor = p.Color;
                row.root.EnableInClassList("rs-row--local", p == NetworkPlayer.Local);
                row.root.EnableInClassList("rs-row--winner", winners.Contains(p));
                row.rank = Make<Label>("rs-rank");
                row.rank.text = (rank > 0 ? rank : i + 1).ToString();
                row.crown = Make<VisualElement>("rs-crown");
                row.crown.AddToClassList("hud-icon--crown");
                row.crown.style.display = DisplayStyle.None;
                row.name = Make<Label>("rs-name");
                row.name.text = p.DisplayName;
                row.name.enableRichText = false;
                row.name.style.color = p.TextColor;
                row.metric = Make<Label>("rs-metric");
                row.metric.text = value;
                row.badges = Make<VisualElement>("rs-badges");
                row.bar = Make<VisualElement>("rs-bar");
                row.fill = Make<VisualElement>("rs-fill");
                row.fill.style.backgroundColor = p.Color;
                row.bar.Add(row.fill);
                // This round's part of the bar, in a lighter shade of the colour.
                row.gain = Make<VisualElement>("rs-gain");
                row.gain.style.backgroundColor = Color.Lerp(p.Color, Color.white, 0.55f);
                row.bar.Add(row.gain);
                row.bar.style.display = DisplayStyle.None;
                row.score = Make<Label>("rs-score");
                row.score.style.display = DisplayStyle.None;
                row.gained = Make<Label>("rs-gained");
                row.gained.style.display = DisplayStyle.None;
                row.root.Add(row.rank);
                row.root.Add(row.crown);
                row.root.Add(row.name);
                row.root.Add(row.metric);
                row.root.Add(row.badges);
                row.root.Add(row.bar);
                row.root.Add(row.score);
                row.root.Add(row.gained);
                row.root.style.top = i * RowHeight;
                row.root.style.opacity = 0f;
                rowsBox.Add(row.root);
                rows.Add(row);
            }
            rowsBox.style.height = order.Count * RowHeight;
        }

        // Step 3: what each one scored this round - the round's places, and the drone's +1 apart.
        void ShowPoints()
        {
            pointsShown = true;
            bool any = false;
            foreach (var row in rows)
            {
                if (!row.player) continue;
                ulong id = row.player.NetworkObjectId;
                row.before = before.TryGetValue(id, out int b) ? b : row.player.Score;
                row.drone = droneHits.GetValueOrDefault(id);
                int place = row.player.Score - row.before - row.drone;
                if (place > 0) AddBadge(row, Loc.T("round.points", ("a", place)), "rs-badge--" + Mathf.Clamp(place, 1, 3));
                if (row.drone > 0) AddBadge(row, Loc.T("round.drone"), "rs-badge--drone");
                row.root.EnableInClassList("rs-row--scored", place > 0 || row.drone > 0);
                any |= place > 0 || row.drone > 0;
            }
            if (any) SoundBank.Play2D(SoundBank.PointsTick, 0.55f);
        }

        static void AddBadge(Row row, string text, string kind)
        {
            var badge = Make<Label>("rs-badge");
            badge.AddToClassList(kind);
            badge.text = text;
            badge.style.scale = new Scale(Vector3.zero);
            row.badges.Add(badge);
        }

        // Step 4: the board becomes the match table - match points, the bars, the new order, the crown.
        void ShowMatch(GameManager gm)
        {
            matchShown = true;
            boardTitle.text = Loc.T("round.board.match");
            colMetric.style.display = DisplayStyle.None;
            colMatch.style.display = DisplayStyle.Flex;
            int target = Mathf.Max(1, gm.PointsToWin);
            var ranked = rows.Where(r => r.player).OrderByDescending(r => r.player.Score).ThenBy(r => r.roundIndex).ToList();
            int best = ranked.Count > 0 ? ranked[0].player.Score : 0;
            bool soleLeader = best > 0 && ranked.Count(r => r.player.Score == best) == 1;
            for (int i = 0; i < ranked.Count; i++)
            {
                var row = ranked[i];
                int score = row.player.Score;
                row.matchIndex = i;
                row.outOfIt = false;
                row.rank.text = (1 + ranked.Count(o => o.player.Score > score)).ToString();
                row.metric.style.display = DisplayStyle.None;
                row.bar.style.display = DisplayStyle.Flex;
                row.score.style.display = DisplayStyle.Flex;
                row.after = score;
                row.shown = -1;
                row.flights.Clear();
                row.score.userData = target;
                SetScore(row, row.before);
                int delta = score - row.before;
                row.gained.text = delta > 0 ? Loc.T("round.points", ("a", delta)) : string.Empty;
                row.gained.style.display = DisplayStyle.Flex;
                row.gained.style.opacity = 0f;
                row.from = Mathf.Clamp01(row.before / (float)target);
                row.to = Mathf.Clamp01(score / (float)target);
                row.point = score > 0 && score < target && target - score <= 3;
                row.crownWanted = soleLeader && i == 0;
            }
            foreach (var row in rows.Where(r => !r.player)) row.matchIndex = row.roundIndex;
            leaderChanged = LeaderChanged(ranked.Select(r => r.player).ToList());
        }

        // Step 5: the round's feats (from the match log) and this machine's new best, one line each.
        void ShowFeats(GameManager gm)
        {
            featsShown = true;
            var cards = gm.RoundFeatsOf(gm.RoundNumber).Select(f => (f.title, line: $"{f.who}  ·  {f.what}")).ToList();
            if (gm.LocalRecordRound == gm.RoundNumber && !string.IsNullOrEmpty(gm.LocalRecord))
                cards.Insert(0, (Loc.T("round.record"), gm.LocalRecord));
            if (cards.Count == 0) return;
            foreach (var (title, line) in cards.Take(4))
            {
                var card = Make<VisualElement>("rs-feat");
                var t = Make<Label>("rs-feat-title");
                t.text = title;
                var l = Make<Label>("rs-feat-line");
                l.text = line;
                l.enableRichText = false;
                card.Add(t);
                card.Add(l);
                featsBox.Add(card);
            }
            featsBox.style.display = DisplayStyle.Flex;
            featsBox.style.opacity = 0f;
        }

        void Animate(float age)
        {
            float intoMatch = age - MatchAt;
            foreach (var row in rows)
            {
                // Dropping in, one after another.
                float drop = Mathf.Clamp01((age - BoardAt - row.roundIndex * RowStagger) / 0.25f);
                float slot = row.roundIndex;
                if (matchShown)
                {
                    // The points count up as the badges land, the bar's new part growing with them.
                    float count = Mathf.Clamp01((intoMatch - CountAt) / CountTime);
                    float eased = 1f - (1f - count) * (1f - count);
                    int now = row.before + Mathf.RoundToInt((row.after - row.before) * eased);
                    if (now != row.shown) SetScore(row, now);
                    float landed = Mathf.Clamp01((intoMatch - CountAt) / 0.18f);
                    // One punch per gaining row when its count lands, down the board one after another (not all
                    // at once, and no shaking while it counts).
                    float punchAt = CountAt + CountTime + row.roundIndex * 0.12f;
                    float punch = row.after > row.before ? Mathf.Sin(Mathf.Clamp01((intoMatch - punchAt) / 0.28f) * Mathf.PI) : 0f;
                    float pop = 1f + 0.18f * punch;
                    row.score.style.scale = new Scale(new Vector3(pop, pop, 1f));
                    row.fill.style.width = Length.Percent(row.from * 100f);
                    row.gain.style.left = Length.Percent(row.from * 100f);
                    row.gain.style.width = Length.Percent((row.to - row.from) * eased * 100f);
                    bool gained = !string.IsNullOrEmpty(row.gained.text) && landed > 0f;
                    row.gained.style.opacity = gained ? 1f : 0f;
                    float g = gained ? EaseOutBack(landed) : 0f;
                    row.gained.style.scale = new Scale(new Vector3(g, g, 1f));
                    row.root.EnableInClassList("rs-row--counting", count > 0f && count < 1f && row.after > row.before);

                    // Then everyone to the new order.
                    float move = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((intoMatch - ReorderAt) / ReorderTime));
                    slot = Mathf.Lerp(row.roundIndex, row.matchIndex, move);
                    row.crown.style.display = row.crownWanted && move >= 1f ? DisplayStyle.Flex : DisplayStyle.None;
                    row.root.EnableInClassList("rs-row--point", row.point && move >= 1f && Mathf.Repeat(age * 2.5f, 1f) < 0.55f);
                }
                row.root.style.top = slot * RowHeight - (1f - drop) * 22f;
                row.root.style.opacity = drop * (row.outOfIt ? 0.55f : 1f);

                // The badges pop in down the board; with the match table they fly across to the match points and land.
                int k = 0;
                foreach (var badge in row.badges.Children())
                {
                    float popIn = EaseOutBack(Mathf.Clamp01((age - PointsAt - row.roundIndex * RowStagger - k * 0.15f) / 0.3f));
                    float scale = Mathf.Max(0f, popIn);
                    float dx = 0f, fade = 1f;
                    if (matchShown)
                    {
                        float way = row.flights.Count > k ? row.flights[k] : Flight(badge, row.score);
                        if (row.flights.Count == k && !float.IsNaN(way)) row.flights.Add(way);
                        if (float.IsNaN(way)) way = 300f;
                        float fly = Mathf.Clamp01((intoMatch - FlyAt - k * 0.08f) / FlyTime);
                        float f = fly * fly;
                        dx = way * f;
                        scale *= Mathf.Lerp(1f, 0.6f, f);
                        fade = fly >= 1f ? 0f : 1f;
                    }
                    badge.style.scale = new Scale(new Vector3(scale, scale, 1f));
                    badge.style.translate = new Translate(dx, 0f);
                    badge.style.opacity = fade;
                    k++;
                }
            }
            if (boardBuilt) colPoints.style.opacity = pointsShown && !matchShown ? Mathf.Clamp01((age - PointsAt) / 0.25f) : 0f;
            leaderRibbon.style.display = leaderChanged && intoMatch >= ReorderAt + ReorderTime ? DisplayStyle.Flex : DisplayStyle.None;
            if (featsShown) featsBox.style.opacity = Mathf.Clamp01((age - FeatsAt) / 0.25f);
        }

        // The way from a badge to the match points beside it; NaN until both are laid out.
        static float Flight(VisualElement badge, VisualElement score)
        {
            var from = badge.worldBound;
            var to = score.worldBound;
            if (float.IsNaN(from.x) || float.IsNaN(to.x) || to.width <= 0f || from.width <= 0f) return float.NaN;
            return to.center.x - from.center.x;
        }

        static void SetScore(Row row, int value)
        {
            row.shown = value;
            int target = row.score.userData is int t ? t : 0;
            row.score.text = $"{value}/{target}";
        }

        // The one in front before the round is not (alone) in front now.
        bool LeaderChanged(List<NetworkPlayer> ranked)
        {
            if (ranked.Count < 2) return false;
            var leadNow = ranked.Where(p => p.Score == ranked[0].Score).ToList();
            if (leadNow.Count != 1 || leadNow[0].Score == 0) return false;
            int bestBefore = ranked.Max(p => before.TryGetValue(p.NetworkObjectId, out int b) ? b : 0);
            if (bestBefore == 0) return false;
            var leadBefore = ranked.Where(p => (before.TryGetValue(p.NetworkObjectId, out int b) ? b : 0) == bestBefore).ToList();
            return leadBefore.Count == 1 && leadBefore[0] != leadNow[0];
        }

        void End()
        {
            showing = false;
            winner = null;
            style.display = DisplayStyle.None;
            confetti.Stop();
            confetti.MarkDirtyRepaint();
        }

        // The camera on the winning car, circling slowly, a little low; not through a wall.
        void StageWinnerShot(float age)
        {
            if (age < CutAfter || !winner || !winner.IsInWorld) return;
            Vector3 car = winner.transform.position + Vector3.up * 0.9f;
            float yaw = winner.transform.eulerAngles.y + 140f + (age - CutAfter) * 14f;
            Vector3 eye = car + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 1.6f, -7.5f);
            if (Physics.Linecast(car, eye, out var hit, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(winner.transform))
                eye = hit.point + (car - eye).normalized * 0.4f;
            CameraDirector.Set(eye, Quaternion.LookRotation(car - eye), 50f);
        }

        static float EaseOutBack(float t)
        {
            const float c = 1.7f;
            float u = t - 1f;
            return 1f + (c + 1f) * u * u * u + c * u * u;
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// A round's end, made a moment: the winner's banner punches in on sun rays with confetti in their colour, the
    /// camera cuts to the winning car and circles it, and the standings slide in from the right - every bar growing
    /// from its score before the round to its score now, a "+1" on the round's winners, "LİDER DEĞİŞTİ!" when the
    /// lead changed hands.
    /// </summary>
    public sealed class RoundShow : VisualElement
    {
        const float CutAfter = 0.35f;   // s into the round's end before the camera cuts to the winner
        const float BarGrowTime = 0.7f;

        readonly VisualElement banner, standings, rows;
        readonly Label bannerTitle, bannerNames, leaderRibbon;
        readonly Confetti confetti;
        readonly Dictionary<ulong, int> before = new();
        readonly List<(VisualElement fill, float from, float to)> bars = new();
        bool showing;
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

            banner = Make<VisualElement>("round-banner");
            bannerTitle = Make<Label>("round-banner-title");
            bannerNames = Make<Label>("round-banner-names");
            bannerNames.enableRichText = false;
            banner.Add(bannerTitle);
            banner.Add(bannerNames);
            Add(banner);

            standings = Make<VisualElement>("round-standings");
            standings.AddToClassList("anim-in");
            standings.AddToClassList("slide-right");
            var header = Make<Label>("round-standings-title");
            header.text = "SIRALAMA";
            standings.Add(header);
            leaderRibbon = Make<Label>("leader-ribbon");
            leaderRibbon.text = "LİDER DEĞİŞTİ!";
            standings.Add(leaderRibbon);
            rows = Make<VisualElement>("round-standings-rows");
            standings.Add(rows);
            Add(standings);
            style.display = DisplayStyle.None;
        }

        static T Make<T>(string className) where T : VisualElement, new()
        {
            var e = new T { pickingMode = PickingMode.Ignore };
            e.AddToClassList(className);
            return e;
        }

        /// <summary>Every frame.</summary>
        public void Refresh(GameManager gm, bool inMatch)
        {
            confetti.Tick();
            var state = inMatch && gm ? gm.State : GameState.Lobby;
            // While a round is on, the scores as they were: what the bars grow from.
            if (state is GameState.Playing or GameState.Countdown)
                foreach (var p in gm.Players)
                    if (p) before[p.NetworkObjectId] = p.Score;

            bool up = state == GameState.RoundEnd;
            if (up && !showing) Begin(gm);
            if (!up && showing) End();
            if (!showing) return;

            float age = Time.unscaledTime - shownAt;
            // The banner: in with a punch and a little overshoot, then a slow breath.
            float pop = EaseOutBack(Mathf.Clamp01(age / 0.35f));
            float breathe = 1f + 0.02f * Mathf.Sin(age * 4f);
            float s = Mathf.Lerp(0.3f, 1f, pop) * breathe;
            banner.style.scale = new Scale(new Vector3(s, s, 1f));
            banner.style.opacity = Mathf.Clamp01(age / 0.12f);
            banner.style.rotate = new Rotate(Angle.Degrees(Mathf.Lerp(-8f, -2f, pop)));

            float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((age - 0.45f) / BarGrowTime));
            foreach (var (fill, from, to) in bars)
                fill.style.width = Length.Percent(Mathf.Lerp(from, to, grow) * 100f);

            StageWinnerShot(age);
        }

        void Begin(GameManager gm)
        {
            showing = true;
            shownAt = Time.unscaledTime;
            style.display = DisplayStyle.Flex;
            var winners = gm.RoundWinners.Where(p => p).ToList();
            winner = winners.FirstOrDefault(p => p.IsInWorld) ?? winners.FirstOrDefault();

            Color accent = winners.Count > 0 ? winners[0].Color : new Color(0.75f, 0.78f, 0.88f);
            bool mine = winners.Contains(NetworkPlayer.Local);
            bannerTitle.text = winners.Count == 0 ? "BERABERE!" : mine ? "TURU KAZANDIN!" : "TURU KAZANDI!";
            bannerNames.text = winners.Count == 0 ? "Bu tur kimse puan alamadı" : string.Join("  &  ", winners.Select(p => p.DisplayName));
            bannerTitle.style.color = winners.Count == 0 ? Color.white : accent;
            banner.style.borderBottomColor = accent;

            // The standings slide in a moment later (the new scores have reached every machine by then).
            rows.Clear();
            bars.Clear();
            standings.style.display = DisplayStyle.None;
            standings.schedule.Execute(() =>
            {
                if (!showing) return;
                BuildStandings(gm);
                standings.AddToClassList("anim-start");
                standings.style.display = DisplayStyle.Flex;
                standings.schedule.Execute(() => standings.RemoveFromClassList("anim-start")).ExecuteLater(30);
            }).ExecuteLater(300);

            if (winners.Count > 0)
            {
                var colors = new List<Color> { accent, Color.white, new(1f, 0.8f, 0.16f), accent, new(0.3f, 0.85f, 1f) };
                confetti.Burst(colors, mine ? 220 : 140);
                SoundBank.Play2D(SoundBank.UiReady, mine ? 0.9f : 0.6f);
            }
            if (mine) CameraShake.Add(0.25f);
        }

        // Best first: each bar from its score before the round to now.
        void BuildStandings(GameManager gm)
        {
            rows.Clear();
            bars.Clear();
            int target = Mathf.Max(1, gm.PointsToWin);
            var ranked = gm.Players.Where(p => p).OrderByDescending(p => p.Score).ToList();
            foreach (var p in ranked)
            {
                int was = before.TryGetValue(p.NetworkObjectId, out int b) ? b : p.Score;
                var row = Make<VisualElement>("standing-row");
                row.style.borderLeftColor = p.Color;
                var name = Make<Label>("standing-name");
                name.text = p.DisplayName;
                name.enableRichText = false;
                name.style.color = p.TextColor;
                var bar = Make<VisualElement>("standing-bar");
                var fill = Make<VisualElement>("standing-fill");
                fill.style.backgroundColor = p.Color;
                bar.Add(fill);
                var score = Make<Label>("standing-score");
                score.text = $"{p.Score}/{target}";
                row.Add(name);
                row.Add(bar);
                row.Add(score);
                if (p.Score > was)
                {
                    var plus = Make<Label>("standing-plus");
                    plus.text = $"+{p.Score - was}";
                    row.Add(plus);
                    row.AddToClassList("standing-row--scored");
                }
                rows.Add(row);
                bars.Add((fill, Mathf.Clamp01(was / (float)target), Mathf.Clamp01(p.Score / (float)target)));
            }
            leaderRibbon.style.display = LeaderChanged(ranked) ? DisplayStyle.Flex : DisplayStyle.None;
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

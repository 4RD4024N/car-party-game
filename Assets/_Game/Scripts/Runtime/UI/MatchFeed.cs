using System.Collections.Generic;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// The feed at the top right (zone D, under the match points): short lines that slide in for what just happened
    /// (someone out, the lead changing hands, a player ready in the room), a few at a time, the oldest leaving first.
    /// A mode's event (<see cref="Push(HudEvent)"/>) is two names and an icon between them, never a sentence
    /// (UI_HUD_PLAN 11: no endings to fit to a name in any language).
    /// </summary>
    public sealed class MatchFeed : VisualElement
    {
        const int MaxLines = 4;
        const float Seconds = 4f;

        readonly List<(VisualElement line, float until)> lines = new();

        public MatchFeed()
        {
            AddToClassList("match-feed");
            pickingMode = PickingMode.Ignore;
        }

        /// <summary>A line in the feed: its edge (and its first word, if <paramref name="lead"/>) in <paramref name="color"/>.</summary>
        public void Push(string lead, string rest, Color color)
        {
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.AddToClassList("feed-line");
            line.AddToClassList("feed-line--in");
            line.style.borderLeftColor = color;
            if (!string.IsNullOrEmpty(lead))
            {
                var who = new Label(lead) { pickingMode = PickingMode.Ignore, enableRichText = false };
                who.AddToClassList("feed-lead");
                who.style.color = color;
                line.Add(who);
            }
            var what = new Label(rest) { pickingMode = PickingMode.Ignore };
            what.AddToClassList("feed-text");
            line.Add(what);
            Insert(0, line);
            lines.Insert(0, (line, Time.unscaledTime + Seconds));
            line.schedule.Execute(() => line.RemoveFromClassList("feed-line--in")).ExecuteLater(30);
            while (lines.Count > MaxLines)
            {
                lines[^1].line.RemoveFromHierarchy();
                lines.RemoveAt(lines.Count - 1);
            }
        }

        /// <summary>A mode's event: who, an icon, to whom ("Vites [boom] Turbo"); a word only when an icon is not enough.</summary>
        public void Push(HudEvent e)
        {
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.AddToClassList("feed-line");
            line.AddToClassList("feed-line--in");
            line.style.borderLeftColor = e.By ? e.By.Color : Color.white;
            if (e.By) line.Add(Name(e.By.DisplayName, e.By.Color));
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("feed-icon");
            if (e.Icon > HudIcon.None)
            {
                icon.AddToClassList("hud-icon--" + e.Icon.ToString().ToLowerInvariant());
                icon.AddToClassList("feed-icon--art");
            }
            line.Add(icon);
            if (!e.Text.IsEmpty)
            {
                var what = new Label(e.Text.Render()) { pickingMode = PickingMode.Ignore };
                what.AddToClassList("feed-text");
                line.Add(what);
            }
            if (e.To) line.Add(Name(e.To.DisplayName, e.To.Color));
            Insert(0, line);
            lines.Insert(0, (line, Time.unscaledTime + Seconds));
            line.schedule.Execute(() => line.RemoveFromClassList("feed-line--in")).ExecuteLater(30);
            while (lines.Count > MaxLines)
            {
                lines[^1].line.RemoveFromHierarchy();
                lines.RemoveAt(lines.Count - 1);
            }
        }

        static Label Name(string name, Color color)
        {
            var label = new Label(name) { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.AddToClassList("feed-lead");
            label.style.color = color;
            return label;
        }

        public void Clear()
        {
            foreach (var (line, _) in lines) line.RemoveFromHierarchy();
            lines.Clear();
        }

        /// <summary>Every frame: old lines fade out and go.</summary>
        public void Tick()
        {
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                var (line, until) = lines[i];
                float left = until - Time.unscaledTime;
                if (left <= 0f)
                {
                    line.RemoveFromHierarchy();
                    lines.RemoveAt(i);
                }
                else if (left < 0.4f) line.style.opacity = left / 0.4f;
            }
        }
    }
}

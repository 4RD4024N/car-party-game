using System.Collections.Generic;
using CarParty.Modes.Hud;
using CarParty.Players;
using CarParty.UI.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>Zone D feed: short lines that slide in for events, oldest leaves first. Mode events are two names and an icon, never a sentence.</summary>
    public sealed class MatchFeed : VisualElement
    {
        const int MostLines = 4, PlainLines = 2;

        /// <summary>Two lines at most, and only what the local player was in, a finish or a car out.</summary>
        public bool Plain;
        int MaxLines => Plain ? PlainLines : MostLines;
        const float Seconds = 4f;

        readonly List<(VisualElement line, float until)> lines = new();

        /// <summary>Stays on top of the lines; they move down for it.</summary>
        public readonly HudLinkWarning Link = new();

        public MatchFeed()
        {
            AddToClassList("match-feed");
            pickingMode = PickingMode.Ignore;
            Add(Link);
        }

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
                who.style.color = NetworkPlayer.Readable(color);
                line.Add(who);
            }
            var what = new Label(rest) { pickingMode = PickingMode.Ignore };
            what.AddToClassList("feed-text");
            line.Add(what);
            Insert(1, line);
            lines.Insert(0, (line, UiClock.Now + Seconds));
            line.schedule.Execute(() => line.RemoveFromClassList("feed-line--in")).ExecuteLater(30);
            while (lines.Count > MaxLines)
            {
                lines[^1].line.RemoveFromHierarchy();
                lines.RemoveAt(lines.Count - 1);
            }
        }

        public void Push(HudEvent e)
        {
            var me = NetworkPlayer.Local;
            if (Plain && me && e.By != me && e.To != me && e.Icon is not (HudIcon.Finish or HudIcon.Skull or HudIcon.Explosion)) return;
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
            Insert(1, line);
            lines.Insert(0, (line, UiClock.Now + Seconds));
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
            label.style.color = NetworkPlayer.Readable(color);
            return label;
        }

        public void Clear()
        {
            foreach (var (line, _) in lines) line.RemoveFromHierarchy();
            lines.Clear();
        }

        public void Tick()
        {
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                var (line, until) = lines[i];
                float left = until - UiClock.Now;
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

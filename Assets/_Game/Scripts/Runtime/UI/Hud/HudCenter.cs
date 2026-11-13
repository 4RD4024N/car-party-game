using System.Collections.Generic;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// Zone E's events (UI_HUD_PLAN 3.4, 5): one big thing at a time in the middle ("GOAL!", "YOU'RE OUT") for a short
    /// while, punched in; the next waits its turn. Fed by <see cref="HudEvents"/> (<see cref="HudEventPlace.Center"/>).
    /// While one shows, the mode's own middle text steps aside (<see cref="Busy"/>).
    /// </summary>
    public sealed class HudCenter : VisualElement
    {
        const float Seconds = 1.2f;
        const int MaxWaiting = 4;

        readonly Queue<(HudText main, HudText sub)> waiting = new();
        readonly Label main, sub;
        float until = -1f;

        public HudCenter()
        {
            AddToClassList("hud-event");
            pickingMode = PickingMode.Ignore;
            main = NewLabel("hud-text", "hud-event-main");
            sub = NewLabel("hud-text", "hud-event-sub");
            Add(main);
            Add(sub);
            Show(this, false);
        }

        /// <summary>One shows now.</summary>
        public bool Busy => until > Time.unscaledTime;

        public void Push(HudText text, HudText subText = default)
        {
            if (text.IsEmpty && subText.IsEmpty) return;
            if (waiting.Count >= MaxWaiting) waiting.Dequeue(); // a pile-up: the oldest waiting goes
            waiting.Enqueue((text, subText));
        }

        public void Clear()
        {
            waiting.Clear();
            until = -1f;
            Show(this, false);
        }

        /// <summary>Every frame.</summary>
        public void Tick()
        {
            if (Busy) return;
            if (waiting.Count == 0)
            {
                Show(this, false);
                return;
            }
            var (text, subText) = waiting.Dequeue();
            Set(main, text.Render());
            Show(main, !text.IsEmpty);
            Set(sub, subText.Render());
            Show(sub, !subText.IsEmpty);
            Show(this, true);
            until = Time.unscaledTime + Seconds;
            AddToClassList("hud-event--in");
            schedule.Execute(() => RemoveFromClassList("hud-event--in")).ExecuteLater(40);
        }
    }
}

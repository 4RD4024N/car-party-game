using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Hud
{
    /// <summary>Bars and rings told a new value now and then (the HUD polls at 10 Hz, the host in steps) glide to it every frame instead of jumping.</summary>
    public static class SmoothBar
    {
        const float Quickest = 0.08f, Slowest = 0.25f;
        // not told for this long: it was hidden, so it starts at the new value
        const float Forgotten = 0.5f;

        public sealed class Glide
        {
            float from, to, startedAt, changedAt, seconds, toldAt = -10f;

            public float Shown { get; private set; }

            /// <summary>True while there is still some way to go.</summary>
            public bool Aim(float value, float now)
            {
                bool fresh = now - toldAt > Forgotten;
                toldAt = now;
                if (fresh)
                {
                    from = to = Shown = value;
                    changedAt = now;
                    seconds = 0f;
                    return false;
                }
                if (Mathf.Abs(value - to) < 0.0001f) return Shown != to;
                // as long as the steps are apart, so steady steps make one even movement
                seconds = Mathf.Clamp(now - changedAt, Quickest, Slowest);
                from = Shown;
                to = value;
                startedAt = changedAt = now;
                return true;
            }

            /// <summary>True while there is still some way to go.</summary>
            public bool Step(float now)
            {
                float t = seconds > 0f ? Mathf.Clamp01((now - startedAt) / seconds) : 1f;
                Shown = t >= 1f ? to : Mathf.Lerp(from, to, t);
                return t < 1f;
            }
        }

        sealed class Bar
        {
            public VisualElement Element;
            public readonly Glide Glide = new();
            public bool Moving;
        }

        static readonly ConditionalWeakTable<VisualElement, Bar> bars = new();
        static readonly List<Bar> moving = new();

        /// <summary>Width of a bar's fill, 0..1 of its track.</summary>
        public static void Width(VisualElement fill, float share) => Aim(fill, share);

        public static void Fill(HudRing ring, float share) => Aim(ring, share);

        static void Aim(VisualElement element, float share)
        {
            var bar = bars.GetValue(element, e => new Bar { Element = e });
            bool going = bar.Glide.Aim(Mathf.Clamp01(share), Time.unscaledTime);
            if (going && !bar.Moving)
            {
                bar.Moving = true;
                moving.Add(bar);
            }
            if (!going && !bar.Moving) Apply(bar);
        }

        /// <summary>Once per frame, from GameUI.</summary>
        public static void Tick()
        {
            float now = Time.unscaledTime;
            for (int i = moving.Count - 1; i >= 0; i--)
            {
                var bar = moving[i];
                bar.Moving = bar.Glide.Step(now);
                Apply(bar);
                if (!bar.Moving) moving.RemoveAt(i);
            }
        }

        static void Apply(Bar bar)
        {
            if (bar.Element is HudRing ring)
            {
                ring.Value = bar.Glide.Shown;
                return;
            }
            var width = Length.Percent(bar.Glide.Shown * 100f);
            if (bar.Element.style.width != width) bar.Element.style.width = width;
        }
    }
}

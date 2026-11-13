using System.Collections.Generic;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// Numbers popping up over the slots, bottom centre (UI_HUD_PLAN 3.4, 6: the derby's damage, the points modes'
    /// gains): each punches in, floats up and fades within a second - a gain yellow, a loss red. Several at once stand
    /// side by side. Fed by <see cref="HudEvents"/> (<see cref="HudEventPlace.Popup"/>); labels are pooled.
    /// </summary>
    public sealed class HudPopups : VisualElement
    {
        const float Life = 1.1f, Rise = 70f;
        const int Max = 5;
        // Where each stands across the middle (px from the centre): the first in the middle, the rest either side.
        static readonly float[] Across = { 0f, -120f, 120f, -240f, 240f };

        sealed class Pop
        {
            public Label Label;
            public float Born = -1f;
        }

        readonly List<Pop> pops = new();

        public HudPopups()
        {
            AddToClassList("hud-popups");
            pickingMode = PickingMode.Ignore;
            for (int i = 0; i < Max; i++)
            {
                var pop = new Pop { Label = NewLabel("hud-text", "hud-popup") };
                pop.Label.style.left = Length.Percent(50f);
                pop.Label.style.marginLeft = Across[i];
                Show(pop.Label, false);
                pops.Add(pop);
                Add(pop.Label);
            }
        }

        public void Push(HudText text, HudTone tone)
        {
            if (text.IsEmpty) return;
            // The free one, else the oldest goes.
            Pop pick = pops[0];
            foreach (var p in pops)
            {
                if (p.Born < 0f) { pick = p; break; }
                if (p.Born < pick.Born) pick = p;
            }
            pick.Born = Time.unscaledTime;
            Set(pick.Label, text.Render());
            pick.Label.EnableInClassList("hud-popup--gain", tone == HudTone.Gain);
            pick.Label.EnableInClassList("hud-popup--loss", tone == HudTone.Loss);
            pick.Label.BringToFront();
            Show(pick.Label, true);
        }

        public void Clear()
        {
            foreach (var p in pops)
            {
                p.Born = -1f;
                Show(p.Label, false);
            }
        }

        /// <summary>Every frame: up, and fading.</summary>
        public void Tick()
        {
            float now = Time.unscaledTime;
            foreach (var p in pops)
            {
                if (p.Born < 0f) continue;
                float k = (now - p.Born) / Life;
                if (k >= 1f)
                {
                    p.Born = -1f;
                    Show(p.Label, false);
                    continue;
                }
                // A punch in its first tenth, then a steady climb; the last third fades.
                float punch = k < 0.1f ? 1f + 0.35f * (1f - k / 0.1f) : 1f;
                p.Label.style.scale = new Scale(new Vector3(punch, punch, 1f));
                p.Label.style.translate = new Translate(Length.Percent(-50f), -Rise * Mathf.Sqrt(k));
                p.Label.style.opacity = k < 0.66f ? 1f : 1f - (k - 0.66f) / 0.34f;
            }
        }
    }
}

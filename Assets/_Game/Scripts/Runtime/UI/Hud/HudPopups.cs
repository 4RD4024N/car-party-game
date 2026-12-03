using System.Collections.Generic;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Numbers popping up over the slots, floating up and fading; labels are pooled.</summary>
    public sealed class HudPopups : VisualElement
    {
        const float Life = 1.1f, Rise = 70f;
        const int Max = 5;
        // px from the centre: first in the middle, the rest either side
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
                float punch = k < 0.1f ? 1f + 0.35f * (1f - k / 0.1f) : 1f;
                p.Label.style.scale = new Scale(new Vector3(punch, punch, 1f));
                p.Label.style.translate = new Translate(Length.Percent(-50f), -Rise * Mathf.Sqrt(k));
                p.Label.style.opacity = k < 0.66f ? 1f : 1f - (k - 0.66f) / 0.34f;
            }
        }
    }
}

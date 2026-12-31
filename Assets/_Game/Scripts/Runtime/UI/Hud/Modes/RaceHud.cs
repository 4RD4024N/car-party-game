using CarParty.Localization;
using CarParty.Modes;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Red light's lamp (three bulbs, the lit one named for colour blindness) and a thin frame in the light's colour.</summary>
    public sealed class RaceHud
    {
        static readonly string[] Words = { null, "hud.redlight.green", "hud.redlight.amber", "hud.redlight.red" };
        static readonly string[] Tones = { null, "green", "amber", "red" };

        readonly VisualElement[] bulbs = new VisualElement[3];
        readonly Label word;
        readonly VisualElement left, leftFill;
        float whole;
        int shown = -1;

        public VisualElement Lamp { get; }

        public VisualElement Frame { get; }

        public RaceHud()
        {
            Lamp = Make(new VisualElement(), "race-lamp");
            var housing = Make(new VisualElement(), "race-lamp-housing");
            for (int i = 0; i < 3; i++)
            {
                bulbs[i] = Make(new VisualElement(), "race-lamp-bulb", "race-lamp-bulb--" + Tones[i + 1]);
                housing.Add(bulbs[i]);
            }
            word = NewLabel("hud-text", "race-lamp-word");
            Lamp.Add(housing);
            Lamp.Add(word);
            left = Make(new VisualElement(), "race-lamp-left");
            leftFill = Make(new VisualElement(), "race-lamp-left-fill");
            left.Add(leftFill);
            Lamp.Add(left);
            Frame = Make(new VisualElement(), "cp-layer", "race-edge");
            Show(Lamp, false);
            Show(Frame, false);
            Loc.Changed += OnLanguage;
        }

        void OnLanguage() => shown = -1;

        /// <summary>The screen goes: the event would keep it in memory.</summary>
        public void Release() => Loc.Changed -= OnLanguage;

        public void Refresh(GameMode mode)
        {
            int light = mode is RedLightMode red ? red.HudLight : RedLightMode.Idle;
            if (light is < RedLightMode.Green or > RedLightMode.Red) light = RedLightMode.Idle;
            Wait(light);
            if (light == shown) return;
            shown = light;
            bool on = light != RedLightMode.Idle;
            Show(Lamp, on);
            Show(Frame, on);
            for (int i = 0; i < 3; i++) bulbs[i].EnableInClassList("race-lamp-bulb--on", light == i + 1);
            for (int t = 1; t <= 3; t++)
            {
                Lamp.EnableInClassList("race-lamp--" + Tones[t], light == t);
                Frame.EnableInClassList("race-edge--" + Tones[t], light == t);
            }
            Set(word, on ? Loc.T(Words[light]) : string.Empty);
        }

        // how much of the red is left to sit out; the green's end is not told
        void Wait(int light)
        {
            var net = PartyModeNet.Instance;
            bool red = light == RedLightMode.Red && net;
            if (light != shown) whole = red ? net.PhaseRemaining : 0f;
            Show(left, red);
            if (!red) return;
            whole = Mathf.Max(whole, net.PhaseRemaining);
            leftFill.style.width = Length.Percent(whole > 0f ? Mathf.Clamp01(net.PhaseRemaining / whole) * 100f : 0f);
        }
    }
}

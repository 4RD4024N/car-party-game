using CarParty.Localization;
using CarParty.Modes;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// The race package's own HUD pieces (task M-01; UI_HUD_PLAN 7, row 21): red light's lamp copied up top in zone B
    /// (the three bulbs, the lit one named under it - its place and its word as well as its colour, for colour
    /// blindness) and a thin frame round the screen's edge in the light's colour, seen out of the corner of an eye.
    /// Everything else the race modes show comes through the shared zones (the HUD data). From
    /// <see cref="RedLightMode.HudLight"/>, replicated; nothing for any other mode.
    /// </summary>
    public sealed class RaceHud
    {
        static readonly string[] Words = { null, "hud.redlight.green", "hud.redlight.amber", "hud.redlight.red" };
        static readonly string[] Tones = { null, "green", "amber", "red" };

        readonly VisualElement[] bulbs = new VisualElement[3];
        readonly Label word;
        int shown = -1;

        /// <summary>The lamp: goes under the header (zone B).</summary>
        public VisualElement Lamp { get; }

        /// <summary>The frame round the screen: goes low in the HUD, under everything else.</summary>
        public VisualElement Frame { get; }

        public RaceHud()
        {
            Lamp = Make(new VisualElement(), "race-lamp");
            var housing = Make(new VisualElement(), "race-lamp-housing");
            // Left to right in the order they come: green, amber, red.
            for (int i = 0; i < 3; i++)
            {
                bulbs[i] = Make(new VisualElement(), "race-lamp-bulb", "race-lamp-bulb--" + Tones[i + 1]);
                housing.Add(bulbs[i]);
            }
            word = NewLabel("hud-text", "race-lamp-word");
            Lamp.Add(housing);
            Lamp.Add(word);
            Frame = Make(new VisualElement(), "cp-layer", "race-edge");
            Show(Lamp, false);
            Show(Frame, false);
            Loc.Changed += () => shown = -1;
        }

        /// <param name="mode">The mode being played (null outside a round): only red light has a lamp.</param>
        public void Refresh(GameMode mode)
        {
            int light = mode is RedLightMode red ? red.HudLight : RedLightMode.Idle;
            if (light is < RedLightMode.Green or > RedLightMode.Red) light = RedLightMode.Idle;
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
    }
}

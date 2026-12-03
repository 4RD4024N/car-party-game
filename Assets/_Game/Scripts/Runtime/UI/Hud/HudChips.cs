using CarParty.Localization;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Hud
{
    /// <summary>The HUD chip: a small tag in one line, with seconds left when it has them.</summary>
    public static class HudChips
    {
        public static Label Make() => HudFormat.NewLabel("hud-text", "hud-chip");

        public static void Apply(Label label, in HudChip chip)
        {
            string text = Loc.T(chip.Key);
            if (chip.Seconds >= 0f) text += " · " + Mathf.CeilToInt(chip.Seconds);
            HudFormat.Set(label, text);
            label.EnableInClassList("hud-chip--mutator", chip.Kind == HudChipKind.Mutator);
            label.EnableInClassList("hud-chip--event", chip.Kind == HudChipKind.Event);
            label.EnableInClassList("hud-chip--warning", chip.Kind == HudChipKind.Warning);
        }
    }
}

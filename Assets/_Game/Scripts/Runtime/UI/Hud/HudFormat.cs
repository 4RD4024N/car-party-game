using CarParty.Localization;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Hud
{
    /// <summary>The HUD's small shared pieces: values in this machine's language, team colours, element helpers.</summary>
    public static class HudFormat
    {
        public static readonly Color TeamRed = new(0.894f, 0.259f, 0.290f);  // #E4424A ▲
        public static readonly Color TeamBlue = new(0.239f, 0.545f, 1f);     // #3D8BFF ●

        /// <summary>A tower row's value as this machine writes it ("+38 m", "1,2 sn", "%45", "DONE").</summary>
        public static string Value(in HudRankEntry e)
        {
            // Through first: not just done, the winner.
            if (e.ValueKey == "hud.state.finished" && e.Rank == 1 && e.State == HudRankState.Finished) return Loc.T("hud.state.winner");
            if (!string.IsNullOrEmpty(e.ValueKey)) return Loc.T(e.ValueKey);
            switch (e.Kind)
            {
                case HudValueKind.Count: return Loc.Number(e.Value);
                case HudValueKind.Seconds: return Loc.Seconds(e.Value, e.Value < 10f ? 1 : 0);
                case HudValueKind.Metres: return Loc.Distance(e.Value);
                case HudValueKind.Percent: return Loc.T("unit.percent", ("v", Loc.Number(e.Value)));
                case HudValueKind.Health: return Loc.Number(Mathf.Ceil(e.Value));
                case HudValueKind.GapMetres: return e.Value < 0.5f ? string.Empty : "+" + Loc.Distance(e.Value);
                case HudValueKind.GapSeconds: return e.Value < 0.05f ? string.Empty : "+" + Loc.Number(e.Value, 1);
                default: return string.Empty;
            }
        }

        public static Color TeamColor(int team) => team == 0 ? TeamRed : TeamBlue;

        public static T Make<T>(T element, params string[] classes) where T : VisualElement
        {
            foreach (var c in classes) element.AddToClassList(c);
            element.pickingMode = PickingMode.Ignore;
            return element;
        }

        public static Label NewLabel(params string[] classes) => Make(new Label(), classes);

        public static void Set(Label label, string text)
        {
            text ??= string.Empty;
            if (label.text != text) label.text = text;
        }

        public static void Show(VisualElement e, bool visible)
        {
            var display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display != display) e.style.display = display;
        }
    }
}

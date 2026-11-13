using CarParty.Modes;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// Zone G, top left at the head of the tower (UI_HUD_PLAN 5): the local player's one big value ("4/8"), a line under
    /// it ("GATE 3/9") and a short ▲/▼ when the place just changed - read together with the standings under it. Its
    /// hint ("{Reset}: back on track", the key drawn as the device in use has it) is a separate element,
    /// <see cref="Hint"/>, that sits bottom centre under the slots where the eye is. From
    /// <see cref="GameMode.FillHudPersonal"/>.
    /// </summary>
    public sealed class HudPersonalPlate : VisualElement
    {
        readonly HudPersonal data = new();
        readonly Label main, trend, sub;

        /// <summary>The plate's hint, placed by the HUD bottom centre; shown and hidden with the plate's data.</summary>
        public GlyphText Hint { get; }

        public HudPersonalPlate()
        {
            AddToClassList("personal-plate");
            pickingMode = PickingMode.Ignore;
            var top = Make(new VisualElement(), "personal-top");
            main = NewLabel("hud-text", "personal-main");
            trend = NewLabel("hud-text", "personal-trend");
            top.Add(main);
            top.Add(trend);
            sub = NewLabel("hud-text", "personal-sub");
            Hint = Make(new GlyphText(), "hud-text", "personal-hint");
            Add(top);
            Add(sub);
            Show(Hint, false);
        }

        /// <summary>Fills the plate and its hint; false when the mode had nothing to show (both stay hidden).</summary>
        public bool Refresh(GameMode mode, NetworkPlayer local)
        {
            data.Clear();
            if (mode && local) mode.FillHudPersonal(local, data);
            bool plate = !data.Main.IsEmpty || !data.Sub.IsEmpty;
            Show(this, plate);
            EnableInClassList("personal-plate--done", data.Done);
            Hint.Key = data.Hint.IsEmpty ? null : data.Hint.Key;
            Show(Hint, !data.Hint.IsEmpty);
            if (!plate) return !data.Hint.IsEmpty;

            Set(main, data.Main.Render());
            Show(main, !data.Main.IsEmpty);
            Set(sub, data.Sub.Render());
            Show(sub, !data.Sub.IsEmpty);
            Set(trend, data.Trend > 0 ? "▲" : data.Trend < 0 ? "▼" : string.Empty);
            trend.EnableInClassList("personal-trend--up", data.Trend > 0);
            trend.EnableInClassList("personal-trend--down", data.Trend < 0);
            Show(trend, data.Trend != 0);
            return true;
        }

        /// <summary>Nothing of the plate on screen (watching, the drone, a mode still on text).</summary>
        public void Hide()
        {
            Show(this, false);
            Show(Hint, false);
        }
    }
}

using CarParty.Modes;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Zone G: the local player's big value, a line under it and a short place-change arrow.</summary>
    public sealed class HudPersonalPlate : VisualElement
    {
        readonly HudPersonal data = new();
        readonly Label main, trend, sub;

        /// <summary>Hint shown bottom centre under the slots, not inside the plate.</summary>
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

        /// <summary>False when the mode had nothing to show (both stay hidden).</summary>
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

        public void Hide()
        {
            Show(this, false);
            Show(Hint, false);
        }
    }
}

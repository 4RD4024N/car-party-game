using CarParty.Modes;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Zone G: the local player's big value, a line under it and a short place-change arrow.</summary>
    public sealed class HudPersonalPlate : VisualElement
    {
        readonly HudPersonal data = new();
        readonly Label main, trend, sub;

        /// <summary>Only what no other piece tells (<see cref="HudSay"/>).</summary>
        public bool Plain;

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
            schedule.Execute(Animate).Every(16);
        }

        // a place won or lost: the figure slides in, swollen, green or red, then settles
        const float SlideSeconds = 0.32f, ColourSeconds = 0.9f;
        static readonly Color Won = new(0.47f, 0.93f, 0.63f), Lost = new(1f, 0.44f, 0.39f);
        int shownTrend, moveWay;
        float moveSince = -10f;
        bool moving;

        void Animate()
        {
            if (!moving) return;
            float age = UiClock.Now - moveSince;
            if (age >= ColourSeconds)
            {
                moving = false;
                main.style.translate = StyleKeyword.Null;
                main.style.scale = StyleKeyword.Null;
                main.style.color = StyleKeyword.Null;
                return;
            }
            float slide = Mathf.Clamp01(age / SlideSeconds);
            float settle = 1f - (1f - slide) * (1f - slide) * (1f - slide);
            main.style.translate = new Translate(0f, moveWay * 34f * (1f - settle));
            float size = 1f + 0.3f * (1f - settle);
            main.style.scale = new Scale(new Vector3(size, size, 1f));
            float back = Mathf.Clamp01((age - SlideSeconds) / (ColourSeconds - SlideSeconds));
            main.style.color = Color.Lerp(moveWay > 0 ? Won : Lost, Color.white, back * back);
        }

        /// <summary>False when the mode had nothing to show (both stay hidden).</summary>
        public bool Refresh(GameMode mode, NetworkPlayer local)
        {
            data.Clear();
            if (mode && local) mode.FillHudPersonal(local, data);
            if (Plain)
            {
                data.Main = HudSay.Main(data.Main);
                data.Sub = HudSay.Sub(data.Sub);
                data.Hint = HudSay.Hint(data.Hint);
            }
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
            if (data.Trend != shownTrend)
            {
                shownTrend = data.Trend;
                if (data.Trend != 0)
                {
                    moveWay = data.Trend;
                    moveSince = UiClock.Now;
                    moving = true;
                }
            }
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

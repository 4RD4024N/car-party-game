using CarParty.Modes;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Plate showing that left drives right and right drives left while an EMP has swapped the steering.</summary>
    public sealed class CombatRaceHud
    {
        const float Left = -90f, Right = 90f;

        public VisualElement Plate { get; }
        readonly VisualElement left;
        float whole;

        public CombatRaceHud()
        {
            Plate = Make(new VisualElement(), "emp-plate");
            AddCell(Left, Right);
            AddCell(Right, Left);
            // how long it lasts, as a line that runs out
            var time = Make(new VisualElement(), "emp-time");
            left = Make(new VisualElement(), "emp-time-left");
            time.Add(left);
            Plate.Add(time);
            Show(Plate, false);
        }

        void AddCell(float pushed, float drives)
        {
            var cell = Make(new VisualElement(), "emp-cell");
            cell.Add(Arrow(pushed, "emp-arrow--pushed"));
            cell.Add(Make(new VisualElement(), "emp-link"));
            cell.Add(Arrow(drives, "emp-arrow--drives"));
            Plate.Add(cell);
        }

        static HudArrowShape Arrow(float turn, string look)
        {
            var arrow = Make(new HudArrowShape(), "emp-arrow", look);
            arrow.style.rotate = new Rotate(new Angle(turn, AngleUnit.Degree));
            return arrow;
        }

        public void Refresh(GameMode mode, NetworkPlayer local) =>
            Refresh(mode is CombatRaceMode && local && local.IsInWorld && local.SteerSwapped ? local.ScrambledFor : 0f);

        public void Refresh(float seconds)
        {
            Show(Plate, seconds > 0f);
            whole = seconds > 0f ? Mathf.Max(whole, seconds) : 0f;
            if (whole > 0f) left.style.width = Length.Percent(seconds / whole * 100f);
        }
    }
}

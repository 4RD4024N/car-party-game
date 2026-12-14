using CarParty.Modes;
using CarParty.Players;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Plate showing that left drives right and right drives left while an EMP has swapped the steering.</summary>
    public sealed class CombatRaceHud
    {
        const float Left = -90f, Right = 90f;

        public VisualElement Plate { get; }

        public CombatRaceHud()
        {
            Plate = Make(new VisualElement(), "emp-plate");
            AddCell(Left, Right);
            AddCell(Right, Left);
            Show(Plate, false);
        }

        // the way pushed above, the way the car goes below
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
            Show(Plate, mode is CombatRaceMode && local && local.IsInWorld && local.SteerSwapped);
    }
}

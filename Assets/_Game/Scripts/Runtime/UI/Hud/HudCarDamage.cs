using CarParty.Cars;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Hud
{
    /// <summary>The car from above beside the speedometer: bumpers, bonnet, doors and wheels go amber as they take dents, red once gone.
    /// Hidden until the first dent.</summary>
    public sealed class HudCarDamage : VisualElement
    {
        static readonly Color Shell = new(0.04f, 0.047f, 0.063f, 0.8f);
        static readonly Color Whole = new(1f, 1f, 1f, 0.32f);
        static readonly Color Worn = new(1f, 0.78f, 0.17f, 1f);
        static readonly Color Gone = new(1f, 0.33f, 0.27f, 1f);

        // per piece, in a 0..1 box (x right, y down, front at the top)
        static readonly (CarPiece piece, Rect rect)[] Layout =
        {
            (CarPiece.BumperFront, new Rect(0.24f, 0.02f, 0.52f, 0.07f)),
            (CarPiece.Bonnet, new Rect(0.27f, 0.12f, 0.46f, 0.22f)),
            (CarPiece.DoorLeft, new Rect(0.2f, 0.4f, 0.07f, 0.24f)),
            (CarPiece.DoorRight, new Rect(0.73f, 0.4f, 0.07f, 0.24f)),
            (CarPiece.BumperRear, new Rect(0.24f, 0.91f, 0.52f, 0.07f)),
            (CarPiece.WheelFrontLeft, new Rect(0.04f, 0.14f, 0.12f, 0.17f)),
            (CarPiece.WheelFrontRight, new Rect(0.84f, 0.14f, 0.12f, 0.17f)),
            (CarPiece.WheelRearLeft, new Rect(0.04f, 0.7f, 0.12f, 0.17f)),
            (CarPiece.WheelRearRight, new Rect(0.84f, 0.7f, 0.12f, 0.17f)),
        };

        readonly float[] wear = new float[Layout.Length];
        readonly bool[] lost = new bool[Layout.Length];
        readonly bool[] has = new bool[Layout.Length];
        readonly float[] lostAt = new float[Layout.Length];

        public HudCarDamage()
        {
            AddToClassList("car-damage");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>Per frame from the local car's damage; null or untouched hides it.</summary>
        public void Drive(CarDamage damage, bool shown)
        {
            bool any = shown && damage && damage.AnyPieceWorn;
            style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
            if (!any) return;
            bool changed = false;
            for (int i = 0; i < Layout.Length; i++)
            {
                has[i] = damage.PieceState(Layout[i].piece, out float w, out bool l);
                if (l && !lost[i]) lostAt[i] = Time.unscaledTime;
                changed |= !Mathf.Approximately(w, wear[i]) || l != lost[i] || Time.unscaledTime - lostAt[i] < 1f;
                wear[i] = w;
                lost[i] = l;
            }
            if (changed) MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            var area = contentRect;
            if (area.width < 10f || area.height < 10f) return;
            var painter = context.painter2D;

            // the body under the pieces
            painter.fillColor = Shell;
            Box(painter, area, new Rect(0.18f, 0f, 0.64f, 1f), 0.2f);
            painter.Fill();
            // the glass, a hint of where the cabin is
            painter.fillColor = new Color(1f, 1f, 1f, 0.1f);
            Box(painter, area, new Rect(0.31f, 0.38f, 0.38f, 0.3f), 0.15f);
            painter.Fill();

            for (int i = 0; i < Layout.Length; i++)
            {
                if (!has[i]) continue;
                Color colour;
                if (lost[i])
                {
                    // a beat of flashing when it goes
                    float since = Time.unscaledTime - lostAt[i];
                    colour = since < 1f && Mathf.Repeat(since * 6f, 1f) > 0.5f ? Color.white : Gone;
                }
                else colour = wear[i] <= 0f ? Whole : Color.Lerp(Whole, Worn, 0.35f + 0.65f * wear[i]);
                painter.fillColor = colour;
                Box(painter, area, Layout[i].rect, 0.3f);
                painter.Fill();
            }
        }

        static void Box(Painter2D painter, Rect area, Rect unit, float roundness)
        {
            var r = new Rect(area.x + unit.x * area.width, area.y + unit.y * area.height, unit.width * area.width, unit.height * area.height);
            float c = Mathf.Min(r.width, r.height) * roundness;
            painter.BeginPath();
            painter.MoveTo(new Vector2(r.xMin + c, r.yMin));
            painter.LineTo(new Vector2(r.xMax - c, r.yMin));
            painter.ArcTo(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMin + c), c);
            painter.LineTo(new Vector2(r.xMax, r.yMax - c));
            painter.ArcTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - c, r.yMax), c);
            painter.LineTo(new Vector2(r.xMin + c, r.yMax));
            painter.ArcTo(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMax - c), c);
            painter.LineTo(new Vector2(r.xMin, r.yMin + c));
            painter.ArcTo(new Vector2(r.xMin, r.yMin), new Vector2(r.xMin + c, r.yMin), c);
            painter.ClosePath();
        }
    }
}

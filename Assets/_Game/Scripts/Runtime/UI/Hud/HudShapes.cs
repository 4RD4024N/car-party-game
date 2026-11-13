using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// A cooldown ring drawn in code (no texture): an arc from the top, clockwise, <see cref="Value"/> of the way round,
    /// in the element's text colour (set <c>color</c> in USS).
    /// </summary>
    public sealed class HudRing : VisualElement
    {
        float value;
        public float Width = 6f;

        public HudRing()
        {
            AddToClassList("hud-ring");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>0..1 of the ring drawn (0: none).</summary>
        public float Value
        {
            get => value;
            set
            {
                value = Mathf.Clamp01(value);
                if (Mathf.Abs(this.value - value) < 0.002f) return;
                this.value = value;
                MarkDirtyRepaint();
            }
        }

        void Draw(MeshGenerationContext context)
        {
            if (value <= 0.002f) return;
            var rect = contentRect;
            float radius = Mathf.Min(rect.width, rect.height) * 0.5f - Width * 0.5f;
            if (radius <= 0f) return;
            var painter = context.painter2D;
            painter.lineWidth = Width;
            painter.strokeColor = resolvedStyle.color;
            painter.lineCap = LineCap.Butt;
            painter.BeginPath();
            painter.Arc(rect.center, radius, new Angle(-90f, AngleUnit.Degree), new Angle(-90f + 360f * value, AngleUnit.Degree));
            painter.Stroke();
        }
    }

    /// <summary>An arrow head pointing up (rotate it with <c>style.rotate</c>), filled in the element's text colour.</summary>
    public sealed class HudArrowShape : VisualElement
    {
        public HudArrowShape()
        {
            AddToClassList("hud-arrow-shape");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width <= 0f || r.height <= 0f) return;
            var painter = context.painter2D;
            painter.fillColor = resolvedStyle.color;
            painter.BeginPath();
            painter.MoveTo(new Vector2(r.width * 0.5f, 0f));
            painter.LineTo(new Vector2(r.width, r.height));
            painter.LineTo(new Vector2(r.width * 0.5f, r.height * 0.7f));
            painter.LineTo(new Vector2(0f, r.height));
            painter.ClosePath();
            painter.Fill();
        }
    }
}

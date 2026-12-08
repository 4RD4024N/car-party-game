using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Hud
{
    /// <summary>The speedometer's dial, drawn in code: a small dark face cut flat at the bottom, the speed as one arc and the nitro tank as a thin arc outside it, which burns white while the nitro is on. The number is a label laid over it (GameUI).</summary>
    public sealed class HudGauge : VisualElement
    {
        // degrees, clockwise from the right: the dial opens downward
        const float From = 150f, Sweep = 240f;
        const float RedLine = 0.86f;

        static readonly Color Face = new(0.04f, 0.047f, 0.063f, 0.8f);
        static readonly Color Track = new(1f, 1f, 1f, 0.13f);
        static readonly Color Reading = new(1f, 0.78f, 0.17f, 1f);
        static readonly Color Hot = new(1f, 0.33f, 0.27f, 1f);
        static readonly Color Nitro = new(0.3f, 0.72f, 1f, 1f);
        static readonly Color NitroOut = new(0.43f, 0.45f, 0.5f, 1f);
        static readonly Color White = new(1f, 1f, 1f, 1f);

        float speed, boost, shownSpeed, flashAt = -10f;
        bool boosting, empty;

        public HudGauge()
        {
            AddToClassList("hud-gauge");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>Every frame: speed 0..1 of the dial, the nitro tank 0..1, whether it is burning, and whether it ran dry and is waiting to refill.</summary>
        public void Drive(float speed, float boost, bool boosting, bool empty)
        {
            this.speed = Mathf.Clamp01(speed);
            this.boost = Mathf.Clamp01(boost);
            this.boosting = boosting;
            this.empty = empty;
            // the arc chases the speed, so a crash stop sweeps down instead of jumping
            shownSpeed = Mathf.Lerp(shownSpeed, this.speed, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f));
            MarkDirtyRepaint();
        }

        /// <summary>The tank just filled: the nitro arc flashes white.</summary>
        public void Flash() => flashAt = Time.unscaledTime;

        void Draw(MeshGenerationContext context)
        {
            var rect = contentRect;
            float radius = Mathf.Min(rect.width * 0.5f, rect.height / 1.5f) - 16f;
            if (radius <= 30f) return;
            var middle = new Vector2(rect.center.x, rect.yMin + radius + 16f);
            var painter = context.painter2D;
            painter.lineCap = LineCap.Butt;

            // the face: a disc with its bottom cut off level with the ends of the arcs
            painter.fillColor = Face;
            painter.BeginPath();
            painter.Arc(middle, radius + 14f, new Angle(From - 8f, AngleUnit.Degree), new Angle(From + Sweep + 8f, AngleUnit.Degree));
            painter.ClosePath();
            painter.Fill();

            // nitro, a thin line round the outside
            float flash = Mathf.Clamp01(1f - (Time.unscaledTime - flashAt) / 0.35f);
            float flicker = boosting ? 0.55f + 0.45f * Mathf.PerlinNoise(Time.unscaledTime * 22f, 0.3f) : 0f;
            Color tank = Color.Lerp(empty ? NitroOut : Nitro, White, Mathf.Max(flash, flicker * 0.75f));
            Arc(painter, middle, radius + 6f, 0f, 1f, 4f, Track);
            if (boost > 0.004f) Arc(painter, middle, radius + 6f, 0f, boost, 4f + 3f * flash + (boosting ? 2f * flicker : 0f), tank);

            // speed
            float shown = shownSpeed;
            Arc(painter, middle, radius - 6f, 0f, 1f, 10f, Track);
            if (shown > 0.004f)
            {
                Arc(painter, middle, radius - 6f, 0f, Mathf.Min(shown, RedLine), 10f, Reading);
                if (shown > RedLine) Arc(painter, middle, radius - 6f, RedLine, shown, 10f, Hot);
            }
        }

        static void Arc(Painter2D painter, Vector2 middle, float radius, float from, float to, float width, Color color)
        {
            painter.lineWidth = width;
            painter.strokeColor = color;
            painter.BeginPath();
            painter.Arc(middle, radius, new Angle(From + Sweep * from, AngleUnit.Degree), new Angle(From + Sweep * to, AngleUnit.Degree));
            painter.Stroke();
        }
    }

    /// <summary>The start's light, drawn in code over the whole screen: a ring thrown out from behind each number of the countdown, and at "go" a flash with bars of light racing out along the top and bottom edges.</summary>
    public sealed class HudStartShow : VisualElement
    {
        const float RingSeconds = 0.45f, GoSeconds = 0.6f;
        static readonly Color Go = new(1f, 0.78f, 0.17f, 1f);

        Vector2 ringAt;
        Color ringColor;
        float ringSince = -10f, goSince = -10f;

        public HudStartShow()
        {
            AddToClassList("cp-layer");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>A number just landed at this point (in this element's space).</summary>
        public void Ring(Vector2 at, Color color)
        {
            ringAt = at;
            ringColor = color;
            ringSince = Time.unscaledTime;
        }

        public void GoNow(Vector2 at)
        {
            Ring(at, Go);
            goSince = Time.unscaledTime;
        }

        /// <summary>Every frame while a start may be showing.</summary>
        public void Tick()
        {
            float now = Time.unscaledTime;
            bool busy = now - ringSince < RingSeconds || now - goSince < GoSeconds;
            if (busy || wasBusy) MarkDirtyRepaint();
            wasBusy = busy;
        }

        bool wasBusy;

        void Draw(MeshGenerationContext context)
        {
            var rect = contentRect;
            var painter = context.painter2D;
            float now = Time.unscaledTime;

            float ring = (now - ringSince) / RingSeconds;
            if (ring >= 0f && ring < 1f)
            {
                float eased = 1f - (1f - ring) * (1f - ring);
                var color = ringColor;
                color.a = (1f - ring) * 0.7f;
                painter.strokeColor = color;
                painter.lineWidth = Mathf.Lerp(26f, 3f, eased);
                painter.BeginPath();
                painter.Arc(ringAt, Mathf.Lerp(90f, 330f, eased), new Angle(0f, AngleUnit.Degree), new Angle(360f, AngleUnit.Degree));
                painter.Stroke();
            }

            float go = (now - goSince) / GoSeconds;
            if (go >= 0f && go < 1f)
            {
                float eased = 1f - Mathf.Pow(1f - go, 3f);
                // the whole screen lit for an instant
                painter.fillColor = new Color(Go.r, Go.g, Go.b, 0.16f * (1f - go) * (1f - go));
                Box(painter, rect.xMin, rect.yMin, rect.width, rect.height);
                // bars racing out from the middle along both edges, thinning as they go
                float half = rect.width * 0.5f * eased;
                float thick = Mathf.Lerp(14f, 2f, eased);
                painter.fillColor = new Color(Go.r, Go.g, Go.b, 1f - go);
                Box(painter, rect.center.x - half, rect.yMin, half * 2f, thick);
                Box(painter, rect.center.x - half, rect.yMax - thick, half * 2f, thick);
                // and their bright heads
                painter.fillColor = new Color(1f, 1f, 1f, 1f - go);
                float headLength = Mathf.Min(120f, half);
                foreach (float y in new[] { rect.yMin, rect.yMax - thick })
                {
                    Box(painter, rect.center.x - half, y, headLength, thick);
                    Box(painter, rect.center.x + half - headLength, y, headLength, thick);
                }
            }
        }

        static void Box(Painter2D painter, float x, float y, float width, float height)
        {
            painter.BeginPath();
            painter.MoveTo(new Vector2(x, y));
            painter.LineTo(new Vector2(x + width, y));
            painter.LineTo(new Vector2(x + width, y + height));
            painter.LineTo(new Vector2(x, y + height));
            painter.ClosePath();
            painter.Fill();
        }
    }
}

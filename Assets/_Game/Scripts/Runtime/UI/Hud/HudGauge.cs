using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Hud
{
    /// <summary>The speedometer's dial, drawn in code: a dark face cut flat at the bottom, the speed as an arc with ticks and a marker at its end, the revs as a thin arc inside it and the nitro tank as an arc outside, which burns white while the nitro is on. The numbers are labels laid over it (GameUI).</summary>
    public sealed class HudGauge : VisualElement
    {
        // degrees, clockwise from the right: the dial opens downward
        const float From = 150f, Sweep = 240f;
        const int Ticks = 12;
        const float RedLine = 0.86f;

        static readonly Color Face = new(0.04f, 0.047f, 0.063f, 0.8f);
        static readonly Color Rim = new(1f, 1f, 1f, 0.1f);
        static readonly Color Track = new(1f, 1f, 1f, 0.13f);
        static readonly Color TickOff = new(1f, 1f, 1f, 0.3f);
        static readonly Color TickOn = new(1f, 1f, 1f, 0.95f);
        static readonly Color Reading = new(1f, 0.78f, 0.17f, 1f);
        static readonly Color Hot = new(1f, 0.33f, 0.27f, 1f);
        static readonly Color Revs = new(1f, 1f, 1f, 0.55f);
        static readonly Color Nitro = new(0.3f, 0.72f, 1f, 1f);
        static readonly Color NitroLow = new(1f, 0.44f, 0.39f, 1f);
        static readonly Color NitroOut = new(0.43f, 0.45f, 0.5f, 1f);
        static readonly Color White = new(1f, 1f, 1f, 1f);

        float speed, revs, boost, shownSpeed, flashAt = -10f;
        bool boosting, empty;

        public HudGauge()
        {
            AddToClassList("hud-gauge");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>Every frame: speed and revs 0..1 of the dial, the nitro tank 0..1, whether it is burning, and whether it ran dry and is waiting to refill.</summary>
        public void Drive(float speed, float revs, float boost, bool boosting, bool empty)
        {
            this.speed = Mathf.Clamp01(speed);
            this.revs = Mathf.Clamp01(revs);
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
            float radius = Mathf.Min(rect.width * 0.5f, rect.height / 1.5f) - 22f;
            if (radius <= 30f) return;
            var middle = new Vector2(rect.center.x, rect.yMin + radius + 22f);
            var painter = context.painter2D;
            painter.lineCap = LineCap.Butt;

            // the face: a disc with its bottom cut off level with the ends of the arcs
            painter.fillColor = Face;
            painter.BeginPath();
            painter.Arc(middle, radius + 20f, new Angle(From - 8f, AngleUnit.Degree), new Angle(From + Sweep + 8f, AngleUnit.Degree));
            painter.ClosePath();
            painter.Fill();
            painter.lineWidth = 2f;
            painter.strokeColor = Rim;
            painter.Stroke();

            // nitro, outermost
            float flash = Mathf.Clamp01(1f - (Time.unscaledTime - flashAt) / 0.35f);
            float flicker = boosting ? 0.55f + 0.45f * Mathf.PerlinNoise(Time.unscaledTime * 22f, 0.3f) : 0f;
            Color tank = empty ? NitroOut : boost < 0.2f && !boosting ? Color.Lerp(NitroLow, Nitro, boost / 0.2f) : Nitro;
            tank = Color.Lerp(tank, White, Mathf.Max(flash, flicker * 0.75f));
            float tankWidth = 9f + 5f * flash + (boosting ? 3f * flicker : 0f);
            Arc(painter, middle, radius + 9f, 0f, 1f, 9f, Track);
            if (boost > 0.004f) Arc(painter, middle, radius + 9f, 0f, boost, tankWidth, tank);
            // the tank in quarters
            painter.strokeColor = Face;
            painter.lineWidth = 3f;
            for (int i = 1; i < 4; i++) Spoke(painter, middle, i / 4f, radius + 2f, radius + 17f);

            // speed
            float shown = shownSpeed;
            Arc(painter, middle, radius - 8f, 0f, 1f, 12f, Track);
            Arc(painter, middle, radius - 8f, RedLine, 1f, 12f, new Color(Hot.r, Hot.g, Hot.b, 0.4f));
            if (shown > 0.004f)
            {
                Arc(painter, middle, radius - 8f, 0f, Mathf.Min(shown, RedLine), 12f, boosting ? Color.Lerp(Reading, White, 0.35f * flicker) : Reading);
                if (shown > RedLine) Arc(painter, middle, radius - 8f, RedLine, shown, 12f, Hot);
            }
            for (int i = 0; i <= Ticks; i++)
            {
                float at = i / (float)Ticks;
                bool major = i % 2 == 0;
                painter.strokeColor = at <= shown + 0.001f ? TickOn : TickOff;
                painter.lineWidth = major ? 3f : 2f;
                Spoke(painter, middle, at, radius - (major ? 32f : 26f), radius - 18f);
            }
            // the marker at the end of the reading
            painter.strokeColor = White;
            painter.lineWidth = 4f;
            Spoke(painter, middle, shown, radius - 36f, radius + 1f);

            // revs, innermost: climbs and drops with each gear
            Arc(painter, middle, radius - 44f, 0f, 1f, 4f, Track);
            if (revs > 0.004f) Arc(painter, middle, radius - 44f, 0f, revs, 4f, revs > 0.92f ? Hot : Revs);
        }

        static void Arc(Painter2D painter, Vector2 middle, float radius, float from, float to, float width, Color color)
        {
            painter.lineWidth = width;
            painter.strokeColor = color;
            painter.BeginPath();
            painter.Arc(middle, radius, new Angle(From + Sweep * from, AngleUnit.Degree), new Angle(From + Sweep * to, AngleUnit.Degree));
            painter.Stroke();
        }

        static void Spoke(Painter2D painter, Vector2 middle, float at, float inner, float outer)
        {
            float angle = (From + Sweep * at) * Mathf.Deg2Rad;
            var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            painter.BeginPath();
            painter.MoveTo(middle + way * inner);
            painter.LineTo(middle + way * outer);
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

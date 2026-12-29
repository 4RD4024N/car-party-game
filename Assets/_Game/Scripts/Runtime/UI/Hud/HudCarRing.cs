using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Localization;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// What the driver must know without looking away from the road, drawn round the car itself: the nitro as an arc behind it (only
    /// while it burns, waits or fills) and whatever comes for the car as an arc on the side it comes from.
    /// </summary>
    public sealed class HudCarRing : VisualElement
    {
        public const int MostThreats = 2;
        const float NitroSpan = 46f, DeniedFor = 0.3f, FullFor = 0.55f;
        // how far out they stand, in the ring's own size: the nitro clear of the bumper, the threats outside it
        const float NitroOut = 1.12f, ThreatOut = 1.38f;

        static readonly Color Under = new(0.03f, 0.03f, 0.04f, 0.62f), Empty = new(1f, 1f, 1f, 0.24f);
        static readonly Color Nitro = new(0.24f, 0.68f, 1f, 1f), NitroHot = new(0.72f, 0.92f, 1f, 1f), Waiting = new(0.82f, 0.83f, 0.86f, 0.9f);
        static readonly Color Denied = new(1f, 0.44f, 0.39f, 1f);
        static readonly Color Chasing = new(1f, 0.25f, 0.2f, 1f), Leader = new(0.3f, 0.62f, 1f, 1f), Hitting = new(1f, 0.62f, 0.16f, 1f);

        struct Arc
        {
            public HudThreatLook Look;
            public float Angle, Near, Beat;
        }

        readonly List<Arc> arcs = new();
        readonly VisualElement[] pins = new VisualElement[MostThreats], icons = new VisualElement[MostThreats];
        readonly HudIcon[] shown = new HudIcon[MostThreats];
        readonly Label words;

        Vector2 centre, radius;
        bool placed;
        float level, waited, waitWhole;
        bool burning, nitroUp;
        float nitroAlpha, fullSince = -10f, deniedSince = -10f;
        bool armed;

        public HudCarRing()
        {
            AddToClassList("cp-layer");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            for (int i = 0; i < MostThreats; i++)
            {
                pins[i] = Make(new VisualElement(), "threat-pin");
                icons[i] = Make(new VisualElement(), "threat-icon");
                pins[i].Add(icons[i]);
                Show(pins[i], false);
                Add(pins[i]);
            }
            words = NewLabel("hud-text", "threat-words");
            Show(words, false);
            Add(words);
        }

        /// <summary>Per frame: where the car is on the screen. From inside the car, or with it out of the picture, a place at the bottom.</summary>
        public void Place(Camera cam, CarController car, bool inside)
        {
            if (panel == null || !cam || !car) return;
            var size = panel.visualTree.layout.size;
            // the box round the body as it is on the screen
            var box = car.BodyBounds;
            Vector2 low = new(float.MaxValue, float.MaxValue), high = new(float.MinValue, float.MinValue);
            bool seen = !inside;
            for (int i = 0; seen && i < 8; i++)
            {
                var corner = car.transform.TransformPoint(box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                if (cam.WorldToViewportPoint(corner).z < 0.5f) seen = false;
                else
                {
                    Vector2 at = RuntimePanelUtils.CameraTransformWorldToPanel(panel, corner, cam);
                    low = Vector2.Min(low, at);
                    high = Vector2.Max(high, at);
                }
            }
            var middle = (low + high) * 0.5f;
            if (!seen || middle.x < 0f || middle.x > size.x || middle.y < 0f || middle.y > size.y) PlaceAt(new Vector2(size.x * 0.5f, size.y - 330f), new Vector2(250f, 110f));
            else PlaceAt(middle, (high - low) * 0.5f);
        }

        /// <summary>The car's middle and half size in panel pixels; the ring goes round it, kept clear of the item cards below.</summary>
        public void PlaceAt(Vector2 at, Vector2 half)
        {
            var want = new Vector2(Mathf.Clamp(half.x * 1.6f, 150f, 330f), Mathf.Clamp(half.y * 1.3f, 95f, 190f));
            // the car stays put on the screen while its size shifts with every bump: only the size is smoothed
            radius = placed ? Vector2.Lerp(radius, want, 1f - Mathf.Exp(-UiClock.Delta * 6f)) : want;
            float floor = (layout.height > 0f ? layout.height : 1080f) - 235f;
            centre = new Vector2(at.x, Mathf.Min(at.y, floor - radius.y * ThreatOut));
            placed = true;
        }

        /// <summary>Beside the car, up on its right: clear of the road ahead, a crown over the roof and the nitro behind.</summary>
        public Vector2 Side => At(48f, ThreatOut) + new Vector2(26f, 0f);

        /// <summary>Per frame: what is left (0..1), whether it burns, and the seconds an emptied tank still waits. True as it gets full.</summary>
        public bool DriveNitro(float amount, bool isBurning, float wait)
        {
            // the wait starts anew with every use: its longest is the whole of it
            waitWhole = wait <= 0f ? 0f : Mathf.Max(waitWhole, wait);
            waited = waitWhole > 0f ? 1f - wait / waitWhole : 1f;
            level = Mathf.Clamp01(amount);
            burning = isBurning;
            bool full = false;
            if (level < 0.95f) armed = true;
            else if (level >= 0.999f && armed)
            {
                armed = false;
                full = true;
                fullSince = UiClock.Now;
            }
            nitroUp = burning || level < 0.999f;
            // some left but resting: there, not calling
            float want = !nitroUp ? 0f : burning || level <= 0.02f || waitWhole <= 0f ? 1f : 0.55f;
            nitroAlpha = Mathf.MoveTowards(nitroAlpha, want, UiClock.Delta * 5f);
            return full;
        }

        /// <summary>The nitro asked for with none in the tank.</summary>
        public void Deny() => deniedSince = UiClock.Now;

        /// <summary>Per frame: nearest first (see HudThreat.KeepNearest). The words stand by the nearest while the sign is still new.</summary>
        public void Threaten(List<HudThreat> threats, Vector3 cameraForward, Vector3 car, string wordsKey)
        {
            arcs.Clear();
            for (int i = 0; i < pins.Length; i++)
            {
                bool on = threats != null && i < threats.Count;
                Show(pins[i], on);
                if (!on) continue;
                var t = threats[i];
                var arc = new Arc { Look = t.Look, Near = t.Near, Beat = t.Beat, Angle = HudThreat.Bearing(cameraForward, car, t.Position) };
                arcs.Add(arc);
                if (shown[i] != t.Icon)
                {
                    if (shown[i] > HudIcon.None) icons[i].RemoveFromClassList(HudSlots.IconClass(shown[i]));
                    shown[i] = t.Icon;
                    if (t.Icon > HudIcon.None) icons[i].AddToClassList(HudSlots.IconClass(t.Icon));
                }
                var colour = ColourOf(t.Look);
                pins[i].style.borderTopColor = pins[i].style.borderBottomColor = pins[i].style.borderLeftColor = pins[i].style.borderRightColor = colour;
                var at = At(arc.Angle, ThreatOut) + Out(arc.Angle) * Mathf.Lerp(40f, 52f, arc.Near);
                pins[i].style.left = at.x;
                pins[i].style.top = at.y;
                float size = Mathf.Lerp(0.8f, 1.1f, arc.Near) * (1f + 0.12f * Pulse(arc.Beat));
                pins[i].style.scale = new Scale(new Vector3(size, size, 1f));
            }
            bool speaks = arcs.Count > 0 && !string.IsNullOrEmpty(wordsKey);
            Show(words, speaks);
            if (speaks)
            {
                Set(words, Loc.T(wordsKey));
                // beside the pin, on the side with room
                var at = At(arcs[0].Angle, ThreatOut) + Out(arcs[0].Angle) * 46f;
                bool left = arcs[0].Angle is > 200f and < 340f;
                words.style.left = at.x + (left ? -46f : 46f);
                words.style.top = at.y;
                words.style.translate = new Translate(Length.Percent(left ? -100f : 0f), Length.Percent(-50f));
            }
            Tick();
        }

        bool drew;

        void Tick()
        {
            float now = UiClock.Now;
            bool draws = arcs.Count > 0 || nitroAlpha > 0.01f || now - fullSince < FullFor || now - deniedSince < DeniedFor;
            if (draws || drew) MarkDirtyRepaint();
            drew = draws;
        }

        public void Clear()
        {
            if (!placed && arcs.Count == 0 && !drew) return;
            Threaten(null, default, default, null);
            placed = armed = false;
            nitroAlpha = waitWhole = 0f;
            fullSince = deniedSince = -10f;
        }

        static Color ColourOf(HudThreatLook look) => look switch
        {
            HudThreatLook.Leader => Leader,
            HudThreatLook.Hitting => Hitting,
            _ => Chasing,
        };

        // 1 on the beep, gone well before the next
        static float Pulse(float beat) => (1f - Mathf.Clamp01(beat)) * (1f - Mathf.Clamp01(beat));

        static Vector2 Out(float degrees) => new(Mathf.Sin(degrees * Mathf.Deg2Rad), -Mathf.Cos(degrees * Mathf.Deg2Rad));

        Vector2 At(float degrees, float share) => centre + Vector2.Scale(Out(degrees), radius) * share;

        void Draw(MeshGenerationContext context)
        {
            if (!placed) return;
            var painter = context.painter2D;
            // round joins leave hairline seams along so flat a bend
            painter.lineJoin = LineJoin.Miter;
            DrawNitro(painter);
            foreach (var arc in arcs) DrawThreat(painter, arc);
        }

        void DrawNitro(Painter2D painter)
        {
            float now = UiClock.Now;
            float denied = (now - deniedSince) / DeniedFor, full = (now - fullSince) / FullFor;
            var home = centre;
            if (denied is >= 0f and < 1f) centre.x += Mathf.Sin(denied * Mathf.PI * 5f) * 9f * (1f - denied);
            if (nitroAlpha > 0.01f)
            {
                painter.lineCap = LineCap.Round;
                Line(painter, 180f, NitroSpan, NitroOut, 20f, Fade(Under, nitroAlpha));
                Line(painter, 180f, NitroSpan, NitroOut, 11f, Fade(Empty, nitroAlpha));
                bool dry = level <= 0.001f && waited < 1f;
                var colour = denied is >= 0f and < 1f ? Denied : dry ? Waiting : burning ? NitroHot : Nitro;
                float share = dry ? waited : level;
                if (share > 0.01f) Line(painter, 180f, NitroSpan * share, NitroOut, burning ? 13f : 11f, Fade(colour, nitroAlpha));
            }
            // full: one bright line that runs off outwards
            if (full is >= 0f and < 1f)
                Line(painter, 180f, NitroSpan, NitroOut + 0.16f * full, 12f * (1f - full) + 1f, new Color(0.85f, 0.96f, 1f, 1f - full));
            centre = home;
        }

        void DrawThreat(Painter2D painter, in Arc arc)
        {
            float pulse = Pulse(arc.Beat);
            float share = ThreatOut + 0.05f * pulse, span = Mathf.Lerp(15f, 34f, arc.Near), width = Mathf.Lerp(9f, 24f, arc.Near);
            var colour = ColourOf(arc.Look);
            colour.a = Mathf.Lerp(0.72f, 1f, pulse);
            painter.lineCap = LineCap.Butt;
            switch (arc.Look)
            {
                case HudThreatLook.Leader:
                    Line(painter, arc.Angle, span, share, width + 8f, Under);
                    Line(painter, arc.Angle, span, share - width * 0.003f, width * 0.36f, colour);
                    Line(painter, arc.Angle, span, share + width * 0.003f, width * 0.36f, colour);
                    break;
                case HudThreatLook.Hitting:
                    for (int i = -1; i <= 1; i++)
                    {
                        Line(painter, arc.Angle + i * 12f, 4.5f, share, 15f, Under);
                        Line(painter, arc.Angle + i * 12f, 4f, share, 9f, colour);
                    }
                    break;
                default:
                    Line(painter, arc.Angle, span + 1f, share, width + 8f, Under);
                    Line(painter, arc.Angle, span, share, width, colour);
                    break;
            }
        }

        static Color Fade(Color colour, float by) => new(colour.r, colour.g, colour.b, colour.a * by);

        // a stretch of the ring, half as long to each side of the angle
        void Line(Painter2D painter, float angle, float half, float share, float width, Color colour)
        {
            const int Steps = 20;
            painter.lineWidth = width;
            painter.strokeColor = colour;
            painter.BeginPath();
            for (int i = 0; i <= Steps; i++)
            {
                var at = At(angle - half + 2f * half * i / Steps, share);
                if (i == 0) painter.MoveTo(at);
                else painter.LineTo(at);
            }
            painter.Stroke();
        }
    }

    /// <summary>Driving against the road: an arrow that turns back, in place of words.</summary>
    public sealed class HudTurnBack : VisualElement
    {
        public HudTurnBack()
        {
            AddToClassList("hud-turnback");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public void Refresh(bool on)
        {
            Show(this, on);
            if (!on) return;
            float beat = 1f + 0.05f * Mathf.Sin(UiClock.Now * 9f);
            style.scale = new Scale(new Vector3(beat, beat, 1f));
        }

        void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width <= 0f || r.height <= 0f) return;
            var painter = context.painter2D;
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;
            Turn(painter, r, r.width * 0.25f, new Color(0.03f, 0.03f, 0.04f, 0.85f), 7f);
            Turn(painter, r, r.width * 0.15f, resolvedStyle.color, 0f);
        }

        // up on the right, over the top, down on the left into a head
        static void Turn(Painter2D painter, Rect r, float width, Color colour, float grow)
        {
            float left = r.width * 0.32f, right = r.width * 0.78f, bend = (right - left) * 0.5f, top = r.height * 0.36f, neck = r.height * 0.6f;
            painter.lineWidth = width;
            painter.strokeColor = colour;
            painter.BeginPath();
            painter.MoveTo(new Vector2(right, r.height * 0.84f));
            painter.LineTo(new Vector2(right, top));
            painter.Arc(new Vector2(left + bend, top), bend, new Angle(0f, AngleUnit.Degree), new Angle(-180f, AngleUnit.Degree), ArcDirection.CounterClockwise);
            painter.LineTo(new Vector2(left, neck));
            painter.Stroke();
            float wing = r.width * 0.2f;
            painter.fillColor = colour;
            painter.BeginPath();
            painter.MoveTo(new Vector2(left - wing - grow * 1.6f, neck - grow));
            painter.LineTo(new Vector2(left + wing + grow * 1.6f, neck - grow));
            painter.LineTo(new Vector2(left, r.height * 0.88f + grow * 1.6f));
            painter.ClosePath();
            painter.Fill();
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Loading
{
    /// <summary>Drawing for the loading scenes: a toy car seen from above, shapes, glows. All in the stage's pixels.</summary>
    public static class LoadingArt
    {
        public static readonly Color Ink = new(0.05f, 0.06f, 0.09f, 1f);
        public static readonly Color ReadyGreen = new(0.36f, 0.9f, 0.52f, 1f);

        /// <summary>A car's length for this stage: one size for every scene, read at the stage's height.</summary>
        public static float CarLength(Rect box) => Mathf.Clamp(box.height * 0.085f, 26f, 54f);

        public static Vector2 At(Rect box, float u, float v) => new(box.x + u * box.width, box.y + v * box.height);

        static Vector2 Rot(Vector2 v, float radians)
        {
            float c = Mathf.Cos(radians), s = Mathf.Sin(radians);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        /// <summary>A rounded box turned by an angle (degrees, 0 facing right, clockwise on screen).</summary>
        public static void Box(Painter2D painter, Vector2 centre, float length, float width, float angle, float corner, Color color)
        {
            float a = angle * Mathf.Deg2Rad;
            float hl = length * 0.5f, hw = width * 0.5f;
            corner = Mathf.Min(corner, hw - 0.01f, hl - 0.01f);
            var c0 = centre + Rot(new Vector2(hl, -hw), a);
            var c1 = centre + Rot(new Vector2(hl, hw), a);
            var c2 = centre + Rot(new Vector2(-hl, hw), a);
            var c3 = centre + Rot(new Vector2(-hl, -hw), a);
            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo((c3 + c0) * 0.5f);
            if (corner > 0.3f)
            {
                painter.ArcTo(c0, c1, corner);
                painter.ArcTo(c1, c2, corner);
                painter.ArcTo(c2, c3, corner);
                painter.ArcTo(c3, c0, corner);
            }
            else
            {
                painter.LineTo(c0);
                painter.LineTo(c1);
                painter.LineTo(c2);
                painter.LineTo(c3);
            }
            painter.ClosePath();
            painter.Fill();
        }

        /// <summary>The toy car from above: wheels, a body in the player's colour, a dark cabin, a light windscreen; a ring
        /// round your own, a green one once its player is ready.</summary>
        public static void Car(Painter2D painter, Vector2 centre, float angle, float length, Color color, bool ready, bool local, float glow = 0f)
        {
            float a = angle * Mathf.Deg2Rad;
            float width = length * 0.52f;
            if (glow > 0f) Disc(painter, centre, length * 0.9f, new Color(color.r, color.g, color.b, 0.18f * glow));
            // shadow
            Box(painter, centre + new Vector2(2f, 3f), length * 1.02f, width * 1.04f, angle, width * 0.35f, new Color(0f, 0f, 0f, 0.35f));
            if (local || ready)
            {
                var ring = ready ? ReadyGreen : Color.white;
                Box(painter, centre, length + 7f, width + 7f, angle, width * 0.5f, new Color(ring.r, ring.g, ring.b, 0.9f));
            }
            // wheels
            var tyre = new Color(0.08f, 0.08f, 0.09f, 1f);
            for (int i = 0; i < 4; i++)
            {
                float x = (i < 2 ? 0.3f : -0.3f) * length;
                float y = (i % 2 == 0 ? -0.5f : 0.5f) * width;
                Box(painter, centre + Rot(new Vector2(x, y), a), length * 0.22f, width * 0.24f, angle, 1.5f, tyre);
            }
            Box(painter, centre, length, width, angle, width * 0.32f, color);
            // a lighter stripe down the bonnet, the cabin, the windscreen
            Box(painter, centre + Rot(new Vector2(length * 0.28f, 0f), a), length * 0.3f, width * 0.18f, angle, 1f, Color.Lerp(color, Color.white, 0.35f));
            Box(painter, centre + Rot(new Vector2(-length * 0.06f, 0f), a), length * 0.42f, width * 0.74f, angle, width * 0.2f, Color.Lerp(color, Ink, 0.55f));
            Box(painter, centre + Rot(new Vector2(length * 0.12f, 0f), a), length * 0.1f, width * 0.66f, angle, 1.5f, new Color(0.75f, 0.88f, 1f, 0.9f));
            // headlights
            for (int s = -1; s <= 1; s += 2)
                Disc(painter, centre + Rot(new Vector2(length * 0.47f, s * width * 0.3f), a), length * 0.045f, new Color(1f, 0.97f, 0.8f, 1f));
        }

        public static void Disc(Painter2D painter, Vector2 centre, float radius, Color color)
        {
            if (radius <= 0.1f || color.a <= 0.001f) return;
            painter.fillColor = color;
            painter.BeginPath();
            painter.Arc(centre, radius, new Angle(0f, AngleUnit.Degree), new Angle(360f, AngleUnit.Degree));
            painter.ClosePath();
            painter.Fill();
        }

        public static void Ring(Painter2D painter, Vector2 centre, float radius, float width, Color color)
        {
            if (radius <= 0.1f || color.a <= 0.001f) return;
            painter.strokeColor = color;
            painter.lineWidth = width;
            painter.BeginPath();
            painter.Arc(centre, radius, new Angle(0f, AngleUnit.Degree), new Angle(360f, AngleUnit.Degree));
            painter.ClosePath();
            painter.Stroke();
        }

        /// <summary>Soft glow: a few discs fading out.</summary>
        public static void Glow(Painter2D painter, Vector2 centre, float radius, Color color, int layers = 5)
        {
            for (int i = layers; i >= 1; i--)
            {
                float k = i / (float)layers;
                Disc(painter, centre, radius * k, new Color(color.r, color.g, color.b, color.a * (1f - k) * 0.6f + 0.04f));
            }
        }

        public static void Poly(Painter2D painter, Color color, params Vector2[] points)
        {
            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo(points[0]);
            for (int i = 1; i < points.Length; i++) painter.LineTo(points[i]);
            painter.ClosePath();
            painter.Fill();
        }

        public static void Line(Painter2D painter, Vector2 a, Vector2 b, float width, Color color, LineCap cap = LineCap.Round)
        {
            painter.strokeColor = color;
            painter.lineWidth = width;
            painter.lineCap = cap;
            painter.BeginPath();
            painter.MoveTo(a);
            painter.LineTo(b);
            painter.Stroke();
        }

        /// <summary>A polyline up to a share of its length.</summary>
        public static void Path(Painter2D painter, IReadOnlyList<Vector2> points, float upTo, float width, Color color)
        {
            if (points.Count < 2 || upTo <= 0f) return;
            float total = Length(points);
            float left = total * Mathf.Clamp01(upTo);
            painter.strokeColor = color;
            painter.lineWidth = width;
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;
            painter.BeginPath();
            painter.MoveTo(points[0]);
            for (int i = 1; i < points.Count && left > 0f; i++)
            {
                float seg = Vector2.Distance(points[i - 1], points[i]);
                if (seg >= left)
                {
                    painter.LineTo(Vector2.Lerp(points[i - 1], points[i], left / Mathf.Max(seg, 1e-4f)));
                    break;
                }
                painter.LineTo(points[i]);
                left -= seg;
            }
            painter.Stroke();
        }

        public static float Length(IReadOnlyList<Vector2> points)
        {
            float total = 0f;
            for (int i = 1; i < points.Count; i++) total += Vector2.Distance(points[i - 1], points[i]);
            return total;
        }

        /// <summary>The point and heading (degrees) a share of the way along a polyline.</summary>
        public static Vector2 Along(IReadOnlyList<Vector2> points, float share, out float angle)
        {
            angle = 0f;
            if (points.Count == 0) return Vector2.zero;
            if (points.Count == 1) return points[0];
            float left = Length(points) * Mathf.Clamp01(share);
            for (int i = 1; i < points.Count; i++)
            {
                var d = points[i] - points[i - 1];
                float seg = d.magnitude;
                if (seg < 1e-4f) continue;
                angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                if (seg >= left) return points[i - 1] + d * (left / seg);
                left -= seg;
            }
            return points[points.Count - 1];
        }

        /// <summary>Background: a vertical gradient in bands.</summary>
        public static void Sky(Painter2D painter, Rect box, Color top, Color bottom, int bands = 12)
        {
            for (int i = 0; i < bands; i++)
            {
                float y0 = box.y + box.height * i / bands, y1 = box.y + box.height * (i + 1) / bands + 1f;
                var c = Color.Lerp(top, bottom, (i + 0.5f) / bands);
                Poly(painter, c, new Vector2(box.x, y0), new Vector2(box.xMax, y0), new Vector2(box.xMax, y1), new Vector2(box.x, y1));
            }
        }

        public static void Rect(Painter2D painter, Rect r, Color color, float corner = 0f)
        {
            Box(painter, r.center, r.width, r.height, 0f, corner, color);
        }

        public static Color Shade(Color c, float k) => k >= 0f ? Color.Lerp(c, Color.white, k) : Color.Lerp(c, Ink, -k);

        public static Color Alpha(Color c, float a) => new(c.r, c.g, c.b, a);
    }
}

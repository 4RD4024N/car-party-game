using System.Collections.Generic;
using CarParty.Modes;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Hud
{
    /// <summary>The minefield's proximity display, under the car at the bottom of the screen: the car from above, nose up and to scale, and the mines a few metres round it as green dots.
    /// Only thin lines over the picture, no plate: two hexagons and a dashed cross that thins out. An unseen ripple runs out from the car over and over; a mine shows from the time it first passes, brightest right after.</summary>
    public sealed class MineRadar : VisualElement
    {
        static readonly Color Green = new(0.35f, 0.95f, 0.5f, 1f);
        static readonly Color Car = new(1f, 1f, 1f, 0.92f);

        const float Resting = 0.45f, DotMetres = 0.55f;
        // the lines, and the breath of shadow under them that keeps them readable on pale sand
        const float LineAlpha = 0.34f, ShadowAlpha = 0.16f;
        const float InnerHexagon = 0.53f, DashLong = 6f, DashGap = 5f;

        readonly List<(int index, Vector3 at)> mines = new();
        // when the ripple last passed each mine
        readonly Dictionary<int, float> passedAt = new();
        readonly List<(Vector2 at, float light)> dots = new();
        readonly List<int> gone = new();
        // the ripple, 0 at the car .. 1 at the edge
        float ripple;
        float reach = 10f;
        Vector2 car = new(1.8f, 4.3f);

        public bool Shown { get; private set; }

        public MineRadar()
        {
            AddToClassList("mine-radar");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            style.display = DisplayStyle.None;
        }

        /// <summary>Per frame; hidden without a minefield under way.</summary>
        public void Refresh(GameMode mode, NetworkPlayer local)
        {
            var field = mode as MineRaceMode;
            Shown = field && field.ReadRadar(local, mines);
            style.display = Shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!Shown)
            {
                passedAt.Clear();
                ripple = 0f;
                return;
            }
            if (local.Car)
            {
                var size = local.Car.BodyBounds.size;
                if (size.x > 0.5f && size.z > 1f) car = new Vector2(size.x, size.z);
            }
            Turn(local.transform.position, local.transform.forward, mines, field.RadarRange, field.RadarSweep, Time.time, Time.deltaTime);
        }

        /// <summary>Runs the ripple on by <paramref name="delta"/> seconds and lights what it passes.</summary>
        public void Turn(Vector3 from, Vector3 forward, List<(int index, Vector3 at)> around, float range, float sweep, float now, float delta)
        {
            reach = Mathf.Max(1f, range);
            float before = ripple;
            ripple += delta / Mathf.Max(0.2f, sweep);
            float heading = Mathf.Atan2(forward.x, forward.z);
            dots.Clear();
            gone.Clear();
            foreach (int index in passedAt.Keys) gone.Add(index);
            foreach (var (index, at) in around)
            {
                Vector3 to = at - from;
                float share = new Vector2(to.x, to.z).magnitude / reach;
                if (share > 1f) continue;
                gone.Remove(index);
                if (share >= before && share < ripple || ripple >= 1f && share < ripple - 1f) passedAt[index] = now;
                if (!passedAt.TryGetValue(index, out float passed)) continue;
                float fresh = Mathf.Clamp01(1f - (now - passed) / Mathf.Max(0.2f, sweep));
                float a = Mathf.Atan2(to.x, to.z) - heading;
                // fades in at the edge
                float edge = Mathf.Clamp01((1f - share) / 0.2f);
                dots.Add((new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * share, Mathf.Lerp(Resting, 1f, fresh) * edge));
            }
            foreach (int index in gone) passedAt.Remove(index);
            ripple = Mathf.Repeat(ripple, 1f);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            var area = contentRect;
            float wide = area.width * 0.5f - 2f, radius = area.height * 0.5f;
            if (wide < 10f || radius < 10f) return;
            var middle = area.center;
            var painter = context.painter2D;
            painter.lineCap = LineCap.Butt;
            float metre = radius / reach;

            Hexagon(painter, middle, wide, 0.6f);
            Hexagon(painter, middle, wide * InnerHexagon, 1f);
            Dashes(painter, middle, Vector2.right, wide * 0.92f, 1.6f);
            Dashes(painter, middle, Vector2.up, radius * 0.72f, 1f);
            float slant = Mathf.Sqrt(0.5f);
            Dashes(painter, middle, new Vector2(slant, slant), wide * 0.62f, 1f);
            Dashes(painter, middle, new Vector2(slant, -slant), wide * 0.62f, 1f);

            foreach (var (at, light) in dots)
            {
                var spot = middle + at * radius;
                painter.fillColor = new Color(0f, 0f, 0f, 0.4f * light);
                Disc(painter, spot, DotMetres * metre + 1.5f);
                painter.Fill();
                painter.fillColor = Lit(light);
                Disc(painter, spot, DotMetres * metre);
                painter.Fill();
            }

            float w = car.x * metre, l = car.y * metre;
            painter.fillColor = new Color(0f, 0f, 0f, 0.35f);
            Box(painter, new Rect(middle.x - w * 0.5f - 1.5f, middle.y - l * 0.5f - 1.5f, w + 3f, l + 3f), w * 0.35f);
            painter.Fill();
            painter.fillColor = Car;
            Box(painter, new Rect(middle.x - w * 0.5f, middle.y - l * 0.5f, w, l), w * 0.3f);
            painter.Fill();
        }

        // flat top and bottom, its corners rounded
        static void Hexagon(Painter2D painter, Vector2 middle, float radius, float strength)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                painter.lineWidth = pass == 0 ? 3f : 1.4f;
                painter.strokeColor = pass == 0 ? new Color(0f, 0f, 0f, ShadowAlpha * strength) : new Color(1f, 1f, 1f, LineAlpha * strength);
                painter.BeginPath();
                painter.MoveTo((Corner(middle, radius, 5) + Corner(middle, radius, 0)) * 0.5f);
                for (int i = 0; i < 6; i++)
                    painter.ArcTo(Corner(middle, radius, i), (Corner(middle, radius, i) + Corner(middle, radius, i + 1)) * 0.5f, radius * 0.16f);
                painter.ClosePath();
                painter.Stroke();
            }
        }

        static Vector2 Corner(Vector2 middle, float radius, int index)
        {
            float a = index * Mathf.PI / 3f;
            return middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
        }

        // both ways out from the car, thinning out
        static void Dashes(Painter2D painter, Vector2 middle, Vector2 way, float length, float strength)
        {
            for (float from = DashGap; from < length; from += DashLong + DashGap)
            {
                float to = Mathf.Min(length, from + DashLong), fade = 1f - 0.75f * from / length;
                foreach (int side in new[] { -1, 1 })
                    for (int pass = 0; pass < 2; pass++)
                    {
                        painter.lineWidth = pass == 0 ? 3.2f : 1.6f;
                        painter.strokeColor = pass == 0 ? new Color(0f, 0f, 0f, ShadowAlpha * fade) : new Color(1f, 1f, 1f, Mathf.Min(0.75f, LineAlpha * strength * fade * 1.3f));
                        painter.BeginPath();
                        painter.MoveTo(middle + way * (from * side));
                        painter.LineTo(middle + way * (to * side));
                        painter.Stroke();
                    }
            }
        }

        static Color Lit(float alpha) => new(Green.r, Green.g, Green.b, alpha);

        static void Disc(Painter2D painter, Vector2 middle, float radius)
        {
            painter.BeginPath();
            painter.Arc(middle, radius, 0f, 360f);
            painter.ClosePath();
        }

        static void Box(Painter2D painter, Rect r, float c)
        {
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

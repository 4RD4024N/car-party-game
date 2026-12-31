using System.Collections.Generic;
using CarParty.Modes;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Hud
{
    /// <summary>The minefield's proximity display, at the top middle under the clock: the car from above, nose up and to scale, and the mines a few metres round it as green dots.
    /// A beam turns round the car, one turn per <see cref="MineRaceMode.RadarSweep"/>, and the green it leaves behind fades until it comes again: bright ground is freshly scanned.
    /// A mine shows from the time the beam first passes it, brightest right after. The beam turns against the ground, not the screen, so the trail stays true while the car steers.</summary>
    public sealed class MineRadar : VisualElement
    {
        static readonly Color Green = new(0.35f, 0.95f, 0.5f, 1f);
        static readonly Color Car = new(1f, 1f, 1f, 0.95f);
        // behind it all: keeps the dots readable against a pale sky
        static readonly Color Backing = new(0.05f, 0.08f, 0.12f, 0.66f);
        // deeper than the dots, which have to stand out on it
        static readonly Color Swept = new(0.1f, 0.6f, 0.32f, 1f);

        const float Resting = 0.7f, DotMetres = 0.55f;
        // the lines, and the breath of shadow under them
        const float LineAlpha = 0.42f, ShadowAlpha = 0.16f;
        const float InnerHexagon = 0.53f, DashLong = 6f, DashGap = 5f;
        const float TrailAlpha = 0.7f;
        const int TrailSteps = 72;
        const float Circle = Mathf.PI * 2f;

        readonly List<(int index, Vector3 at)> mines = new();
        // when each mine came into range, and those the beam has found since
        readonly Dictionary<int, float> cameAt = new();
        readonly HashSet<int> found = new();
        readonly List<(Vector2 at, float light, float fresh)> dots = new();
        readonly List<int> gone = new();
        // the beam against the ground, and on the display (radians clockwise from the top)
        float beam, beamShown;
        // how much of the first turn is done, 0..1: nothing is scanned ahead of the beam yet
        float scanned;
        float reach = 10f;
        Vector2 car = new(1.8f, 4.3f);

        public bool Shown { get; private set; }

        public MineRadar()
        {
            AddToClassList("mine-radar");
            pickingMode = PickingMode.Ignore;
            // the backing and the lines stand still and are drawn once; the trail runs between them, the beam and the dots on top
            Layer(DrawBacking);
            trail = Layer(DrawTrail);
            Layer(DrawLines);
            top = Layer(DrawTop);
            style.display = DisplayStyle.None;
        }

        readonly VisualElement trail, top;

        VisualElement Layer(System.Action<MeshGenerationContext> draw)
        {
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.top = layer.style.right = layer.style.bottom = 0f;
            layer.generateVisualContent += draw;
            Add(layer);
            return layer;
        }

        Redraw redraw;

        /// <summary>Per frame; hidden without a minefield under way.</summary>
        public void Refresh(GameMode mode, NetworkPlayer local)
        {
            var field = mode as MineRaceMode;
            Shown = field && field.ReadRadar(local, mines);
            style.display = Shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!Shown)
            {
                cameAt.Clear();
                found.Clear();
                scanned = 0f;
                return;
            }
            if (local.Car)
            {
                var size = local.Car.BodyBounds.size;
                if (size.x > 0.5f && size.z > 1f) car = new Vector2(size.x, size.z);
            }
            Turn(local.transform.position, local.transform.forward, mines, field.RadarRange, field.RadarSweep, Time.time, Time.deltaTime);
        }

        /// <summary>Turns the beam on by <paramref name="delta"/> seconds and lights what it passes.</summary>
        public void Turn(Vector3 from, Vector3 forward, List<(int index, Vector3 at)> around, float range, float sweep, float now, float delta)
        {
            reach = Mathf.Max(1f, range);
            sweep = Mathf.Max(0.2f, sweep);
            float heading = Mathf.Atan2(forward.x, forward.z);
            // the first turn starts at the car's nose
            if (scanned <= 0f) beam = heading;
            beam = Mathf.Repeat(beam + delta / sweep * Circle, Circle);
            scanned = Mathf.Min(1f, scanned + delta / sweep);
            beamShown = beam - heading;
            dots.Clear();
            gone.Clear();
            foreach (int index in cameAt.Keys) gone.Add(index);
            foreach (var (index, at) in around)
            {
                Vector3 to = at - from;
                float share = new Vector2(to.x, to.z).magnitude / reach;
                if (share > 1f) continue;
                gone.Remove(index);
                if (!cameAt.TryGetValue(index, out float came)) cameAt[index] = came = now - delta;
                float angle = Mathf.Atan2(to.x, to.z);
                // turns since the beam was there
                float behind = Mathf.Repeat(beam - angle, Circle) / Circle;
                if (behind * sweep <= now - came) found.Add(index);
                if (!found.Contains(index)) continue;
                float a = angle - heading, fresh = 1f - behind;
                // fades in at the edge
                float edge = Mathf.Clamp01((1f - share) / 0.2f);
                dots.Add((new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * share, Mathf.Lerp(Resting, 1f, fresh) * edge, fresh * fresh * fresh * edge));
            }
            foreach (int index in gone)
            {
                cameAt.Remove(index);
                found.Remove(index);
            }
            if (!redraw.Due()) return;
            trail.MarkDirtyRepaint();
            top.MarkDirtyRepaint();
        }

        static bool Measure(MeshGenerationContext context, out Vector2 middle, out float wide, out float radius)
        {
            var area = context.visualElement.contentRect;
            (middle, wide, radius) = (area.center, area.width * 0.5f - 2f, area.height * 0.5f);
            return wide >= 10f && radius >= 10f;
        }

        static void DrawBacking(MeshGenerationContext context)
        {
            if (!Measure(context, out var middle, out float wide, out _)) return;
            var painter = context.painter2D;
            HexagonPath(painter, middle, wide);
            painter.fillColor = Backing;
            painter.Fill();
        }

        void DrawTrail(MeshGenerationContext context)
        {
            if (Measure(context, out var middle, out float wide, out _)) Trail(context, middle, wide - 3f);
        }

        static void DrawLines(MeshGenerationContext context)
        {
            if (!Measure(context, out var middle, out float wide, out float radius)) return;
            var painter = context.painter2D;
            painter.lineCap = LineCap.Butt;
            Hexagon(painter, middle, wide, 1f);
            Hexagon(painter, middle, wide * InnerHexagon, 1f);
            Dashes(painter, middle, Vector2.right, wide * 0.92f, 1.6f);
            Dashes(painter, middle, Vector2.up, radius * 0.72f, 1f);
            float slant = Mathf.Sqrt(0.5f);
            Dashes(painter, middle, new Vector2(slant, slant), wide * 0.62f, 1f);
            Dashes(painter, middle, new Vector2(slant, -slant), wide * 0.62f, 1f);
        }

        void DrawTop(MeshGenerationContext context)
        {
            if (!Measure(context, out var middle, out float wide, out float radius)) return;
            var painter = context.painter2D;
            painter.lineCap = LineCap.Butt;
            float metre = radius / reach;
            var tip = middle + Way(beamShown) * EdgeAt(beamShown, wide - 3f);
            painter.lineWidth = 2.5f;
            painter.strokeColor = Lit(0.95f);
            painter.BeginPath();
            painter.MoveTo(middle);
            painter.LineTo(tip);
            painter.Stroke();

            foreach (var (at, light, fresh) in dots)
            {
                var spot = middle + at * radius;
                painter.fillColor = Lit(0.35f * fresh);
                Disc(painter, spot, DotMetres * metre + 5f);
                painter.Fill();
                painter.fillColor = new Color(0f, 0f, 0f, 0.7f * light);
                Disc(painter, spot, DotMetres * metre + 2f);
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

        // what the beam has gone over, fading with the time since: one fan with coloured corners, so that no seams show
        void Trail(MeshGenerationContext context, Vector2 middle, float wide)
        {
            int steps = Mathf.CeilToInt(TrailSteps * scanned);
            if (steps < 1) return;
            var mesh = context.Allocate((steps + 1) * 2, steps * 3);
            for (int i = 0; i <= steps; i++)
            {
                float behind = Mathf.Min(scanned, i / (float)TrailSteps), a = beamShown - behind * Circle;
                Color32 tint = new Color(Swept.r, Swept.g, Swept.b, TrailAlpha * Mathf.Pow(1f - behind, 1.7f));
                mesh.SetNextVertex(new Vertex { position = At(middle), tint = tint });
                mesh.SetNextVertex(new Vertex { position = At(middle + Way(a) * EdgeAt(a, wide)), tint = tint });
            }
            // the steps run anticlockwise: turned round, as only clockwise faces show
            for (int i = 0; i < steps; i++)
            {
                mesh.SetNextIndex((ushort)(i * 2));
                mesh.SetNextIndex((ushort)(i * 2 + 3));
                mesh.SetNextIndex((ushort)(i * 2 + 1));
            }
        }

        static Vector3 At(Vector2 p) => new(p.x, p.y, Vertex.nearZ);

        static Vector2 Way(float angle) => new(Mathf.Sin(angle), -Mathf.Cos(angle));

        // from the middle to the hexagon's side; flat sides lie at the top and every 60 degrees on
        static float EdgeAt(float angle, float radius)
        {
            const float Side = Mathf.PI / 3f;
            float off = Mathf.Repeat(angle + Side * 0.5f, Side) - Side * 0.5f;
            // short of the rounded corners
            return Mathf.Min(radius * 0.8660254f / Mathf.Cos(off), radius * 0.965f);
        }

        // flat top and bottom, its corners rounded
        static void HexagonPath(Painter2D painter, Vector2 middle, float radius)
        {
            painter.BeginPath();
            painter.MoveTo((Corner(middle, radius, 5) + Corner(middle, radius, 0)) * 0.5f);
            for (int i = 0; i < 6; i++)
                painter.ArcTo(Corner(middle, radius, i), (Corner(middle, radius, i) + Corner(middle, radius, i + 1)) * 0.5f, radius * 0.16f);
            painter.ClosePath();
        }

        static void Hexagon(Painter2D painter, Vector2 middle, float radius, float strength)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                painter.lineWidth = pass == 0 ? 3f : 1.4f;
                painter.strokeColor = pass == 0 ? new Color(0f, 0f, 0f, ShadowAlpha * strength) : new Color(1f, 1f, 1f, LineAlpha * strength);
                HexagonPath(painter, middle, radius);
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

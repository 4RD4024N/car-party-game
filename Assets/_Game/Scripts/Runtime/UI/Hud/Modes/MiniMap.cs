using System.Collections.Generic;
using CarParty.Modes;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Hud
{
    /// <summary>The city from above in the bottom left corner, nose up round the followed car: the streets (<see cref="StreetMap"/>) and what the mode marks on them (<see cref="GameMode.FillHudMap"/>).
    /// Its place and size are set here; the bottom middle keeps clear of it (<see cref="SideRoom"/>).</summary>
    public sealed class MiniMap : VisualElement
    {
        public const float Size = 264f, Edge = 24f;
        /// <summary>What the bottom middle leaves free on either side while the map is up.</summary>
        public const float SideRoom = Edge + Size + 16f;

        static readonly Color Backing = new(0.075f, 0.105f, 0.16f, 0.9f), Road = new(0.63f, 0.69f, 0.78f, 1f);
        static readonly Color Rim = new(1f, 1f, 1f, 0.85f), Dark = new(0.047f, 0.067f, 0.11f, 1f);
        static readonly Color Gold = new(1f, 0.8f, 0.16f), Green = new(0.2f, 0.92f, 0.46f), Red = new(1f, 0.25f, 0.22f);

        readonly HudMap map = new();
        readonly List<Vector2> clipped = new();
        IReadOnlyList<StreetMap.Street> streets;
        Vector2 at;
        float heading;
        bool settled;
        Redraw redraw;
        float turnedAt;

        public bool Shown { get; private set; }

        public MiniMap()
        {
            AddToClassList("mini-map");
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = Edge;
            style.bottom = Edge;
            style.width = Size;
            style.height = Size;
            generateVisualContent += Draw;
            style.display = DisplayStyle.None;
        }

        /// <summary>Per frame. The marks are what <paramref name="local"/>'s side knows; the middle is the car on screen.</summary>
        public void Refresh(GameMode mode, NetworkPlayer local, NetworkPlayer watched)
        {
            if (Shown && mode && local && !redraw.Due()) return;
            map.Clear();
            Shown = mode && local && mode.FillHudMap(local, map);
            style.display = Shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!Shown)
            {
                settled = false;
                return;
            }
            var car = watched ? watched : local;
            Vector3 nose = car.transform.forward;
            Turn(car.transform.position, Mathf.Atan2(nose.x, nose.z), map, StreetMap.Active ? StreetMap.Active.Streets : null, Time.time - turnedAt);
            turnedAt = Time.time;
        }

        /// <summary>Puts the map round a place, turning after the car's heading (radians from north, clockwise).</summary>
        public void Turn(Vector3 middle, float nose, HudMap marks, IReadOnlyList<StreetMap.Street> roads, float delta)
        {
            at = new Vector2(middle.x, middle.z);
            streets = roads;
            if (marks != map)
            {
                map.Clear();
                map.Range = marks.Range;
                map.Marks.AddRange(marks.Marks);
            }
            // a spin does not whip the whole map round
            heading = settled ? Mathf.LerpAngle(heading * Mathf.Rad2Deg, nose * Mathf.Rad2Deg, 1f - Mathf.Exp(-7f * delta)) * Mathf.Deg2Rad : nose;
            settled = true;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            var area = contentRect;
            float radius = Mathf.Min(area.width, area.height) * 0.5f - 3f;
            if (radius < 20f) return;
            var middle = area.center;
            var painter = context.painter2D;
            float scale = radius / Mathf.Max(20f, map.Range);
            float sin = Mathf.Sin(heading), cos = Mathf.Cos(heading);
            // metres from the car, turned nose up, y down
            Vector2 Turned(Vector2 world)
            {
                Vector2 d = world - at;
                return new Vector2(d.x * cos - d.y * sin, -(d.x * sin + d.y * cos)) * scale;
            }

            Disc(painter, middle, radius);
            painter.fillColor = Backing;
            painter.Fill();

            if (streets != null)
            {
                painter.lineCap = LineCap.Round;
                painter.lineJoin = LineJoin.Round;
                var view = new Rect(at.x - map.Range, at.y - map.Range, map.Range * 2f, map.Range * 2f);
                foreach (var street in streets)
                {
                    if (!street.Bounds.Overlaps(view)) continue;
                    float width = Mathf.Max(3f, street.Half * 2f * scale);
                    float inside = radius - width * 0.5f - 1f;
                    painter.strokeColor = Road;
                    painter.lineWidth = width;
                    clipped.Clear();
                    for (int i = 1; i < street.Line.Length; i++)
                    {
                        Vector2 a = Turned(street.Line[i - 1]), b = Turned(street.Line[i]);
                        if (!Clip(ref a, ref b, inside))
                        {
                            Stroke(painter, middle);
                            continue;
                        }
                        if (clipped.Count > 0 && (clipped[clipped.Count - 1] - a).sqrMagnitude > 0.01f) Stroke(painter, middle);
                        if (clipped.Count == 0) clipped.Add(a);
                        clipped.Add(b);
                    }
                    Stroke(painter, middle);
                }
            }

            // what matters most lies on top
            for (int layer = 0; layer < 3; layer++)
                foreach (var mark in map.Marks)
                    if (Layer(mark.Kind) == layer) Mark(painter, mark, middle, Turned(new Vector2(mark.Position.x, mark.Position.z)), radius);

            Arrow(painter, middle, 0f, 12f, Color.white, 1f);

            painter.lineWidth = 3f;
            painter.strokeColor = Rim;
            Disc(painter, middle, radius);
            painter.Stroke();
            // north
            var north = middle + new Vector2(-sin, -cos) * radius;
            Disc(painter, north, 6f);
            painter.fillColor = Dark;
            painter.Fill();
            Disc(painter, north, 3.5f);
            painter.fillColor = Color.white;
            painter.Fill();
        }

        static int Layer(HudMapKind kind) => kind switch
        {
            HudMapKind.MaybeGoal or HudMapKind.Money => 0,
            HudMapKind.Goal or HudMapKind.LastSeen or HudMapKind.Mate => 1,
            _ => 2,
        };

        void Mark(Painter2D painter, in HudMapMark mark, Vector2 middle, Vector2 offset, float radius)
        {
            float most = radius - 13f;
            bool off = offset.magnitude > most;
            if (off && !mark.Pinned) return;
            if (off) offset = offset.normalized * most;
            var spot = middle + offset;
            float turn = Mathf.Atan2(mark.Forward.x, mark.Forward.z) - heading, alpha = Mathf.Clamp01(mark.Strength);
            switch (mark.Kind)
            {
                case HudMapKind.Mate:
                    Arrow(painter, spot, turn, off ? 8f : 10f, mark.Tint, alpha);
                    break;
                case HudMapKind.Rival:
                    Disc(painter, spot, 15f);
                    painter.fillColor = Faded(Red, 0.3f * alpha);
                    painter.Fill();
                    Arrow(painter, spot, turn, off ? 9f : 11f, Red, alpha);
                    break;
                case HudMapKind.LastSeen:
                    painter.lineWidth = 3f;
                    painter.strokeColor = Faded(Red, 0.35f + 0.65f * alpha);
                    Disc(painter, spot, 8f + 7f * (1f - alpha));
                    painter.Stroke();
                    break;
                case HudMapKind.Money:
                    Dot(painter, spot, off ? 5f : 6.5f, Gold);
                    break;
                case HudMapKind.Goal:
                    Disc(painter, spot, 16f);
                    painter.fillColor = Faded(Green, 0.35f);
                    painter.Fill();
                    Dot(painter, spot, 10f, Green);
                    break;
                case HudMapKind.MaybeGoal:
                    Disc(painter, spot, off ? 7f : 10f);
                    painter.lineWidth = 6f;
                    painter.strokeColor = Dark;
                    painter.Stroke();
                    painter.lineWidth = 3f;
                    painter.strokeColor = Green;
                    painter.Stroke();
                    break;
            }
        }

        void Stroke(Painter2D painter, Vector2 middle)
        {
            if (clipped.Count > 1)
            {
                painter.BeginPath();
                painter.MoveTo(middle + clipped[0]);
                for (int i = 1; i < clipped.Count; i++) painter.LineTo(middle + clipped[i]);
                painter.Stroke();
            }
            clipped.Clear();
        }

        /// <summary>Cuts a line to the part inside a circle round the origin; false when none of it is.</summary>
        public static bool Clip(ref Vector2 a, ref Vector2 b, float radius)
        {
            Vector2 way = b - a;
            float length = way.sqrMagnitude;
            if (length < 1e-6f) return a.sqrMagnitude <= radius * radius;
            float half = Vector2.Dot(a, way) / length, rest = (a.sqrMagnitude - radius * radius) / length;
            float root = half * half - rest;
            if (root <= 0f) return false;
            root = Mathf.Sqrt(root);
            float from = Mathf.Max(0f, -half - root), to = Mathf.Min(1f, -half + root);
            if (from >= to) return false;
            Vector2 start = a;
            a = start + way * from;
            b = start + way * to;
            return true;
        }

        static Color Faded(Color colour, float alpha) => new(colour.r, colour.g, colour.b, alpha);

        static void Dot(Painter2D painter, Vector2 spot, float size, Color colour)
        {
            Disc(painter, spot, size + 2f);
            painter.fillColor = Dark;
            painter.Fill();
            Disc(painter, spot, size);
            painter.fillColor = colour;
            painter.Fill();
        }

        // a notched arrowhead pointing along the turn (radians clockwise from up)
        static void Arrow(Painter2D painter, Vector2 spot, float turn, float size, Color colour, float alpha)
        {
            Vector2 ahead = new(Mathf.Sin(turn), -Mathf.Cos(turn)), side = new(-ahead.y, ahead.x);
            painter.BeginPath();
            painter.MoveTo(spot + ahead * size);
            painter.LineTo(spot - ahead * size * 0.8f + side * size * 0.75f);
            painter.LineTo(spot - ahead * size * 0.4f);
            painter.LineTo(spot - ahead * size * 0.8f - side * size * 0.75f);
            painter.ClosePath();
            painter.lineJoin = LineJoin.Round;
            painter.lineWidth = 5f;
            painter.strokeColor = Faded(Dark, alpha);
            painter.Stroke();
            painter.fillColor = Faded(colour, alpha);
            painter.Fill();
        }

        static void Disc(Painter2D painter, Vector2 middle, float radius)
        {
            painter.BeginPath();
            painter.Arc(middle, radius, 0f, 360f);
            painter.ClosePath();
        }
    }
}

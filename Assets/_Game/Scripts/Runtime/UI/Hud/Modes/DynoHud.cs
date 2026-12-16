using CarParty.Localization;
using CarParty.Modes;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Rev counter and gear at the bottom right, where the speed is elsewhere; needle goes red when the shift is due.</summary>
    public sealed class DynoHud
    {
        readonly DynoDial dial;
        // where the needle starts its climb when a shift falls due
        const float ShiftFloor = 0.5f;
        readonly Label gear;
        float needle;
        int shownGear = -1;

        public VisualElement Tach { get; }

        public bool Shown { get; private set; }

        public DynoHud()
        {
            Tach = Make(new VisualElement(), "dyno-tach");
            dial = new DynoDial();
            gear = NewLabel("hud-text", "dyno-tach-gear");
            var caption = Loc.Bind(NewLabel("hud-text", "dyno-tach-caption"), "hud.dyno.tach");
            Tach.Add(dial);
            Tach.Add(gear);
            Tach.Add(caption);
            Show(Tach, false);
        }

        public void Refresh(GameMode mode)
        {
            DynoMode.DynoConsole v = default;
            Shown = mode is DynoMode dyno && dyno.HudConsole(out v) && v.Phase != DynoMode.DynoPhase.Ready;
            Show(Tach, Shown);
            if (!Shown) return;
            bool shifting = v.Phase == DynoMode.DynoPhase.Running && v.Keys != null && v.Keys.Count > 0 && v.Keys[0] == DynoMode.ShiftKeyIndex;
            float target = v.Phase switch
            {
                DynoMode.DynoPhase.Cooling => 0.04f,
                DynoMode.DynoPhase.Done => 0.1f,
                _ => shifting ? 0.94f + 0.03f * Mathf.Sin(Time.time * 40f) : 0.12f + 0.7f * v.GearShare,
            };
            if (v.SinceGood < 0.08f && !shifting) target += 0.04f;
            if (v.SinceShift < 0.25f) target = Mathf.Min(target, 0.25f);
            // a due shift: the needle climbs from ShiftFloor to the redline in step with the shift's time, past the green
            bool timed = shifting && v.ShiftAt >= 0f;
            if (timed) needle = Mathf.Lerp(ShiftFloor, 1f, v.ShiftAt);
            else needle = Mathf.MoveTowards(needle, target, Time.deltaTime * (target < needle ? 3.5f : 1.8f));
            dial.Value = needle;
            dial.Zone = timed
                ? new Vector2(Mathf.Lerp(ShiftFloor, 1f, DynoMode.ShiftGreenFrom), Mathf.Lerp(ShiftFloor, 1f, DynoMode.ShiftGreenTo))
                : new Vector2(-1f, -1f);
            Tach.EnableInClassList("dyno-tach--redline", timed && v.ShiftAt > DynoMode.ShiftGreenTo && Mathf.Repeat(Time.time * 6f, 1f) < 0.6f);
            Tach.EnableInClassList("dyno-tach--cooling", v.Phase == DynoMode.DynoPhase.Cooling);
            if (v.Gear != shownGear)
            {
                shownGear = v.Gear;
                Set(gear, v.Gear.ToString());
            }
        }
    }

    public sealed class DynoDial : VisualElement
    {
        const float From = 160f, Sweep = 220f, Red = 0.82f;
        static readonly Color Face = new(1f, 1f, 1f, 0.14f);
        static readonly Color RedZone = new(1f, 0.29f, 0.24f, 0.85f);
        static readonly Color Reading = new(1f, 0.78f, 0.17f, 1f);
        static readonly Color Needle = new(1f, 1f, 1f, 1f);
        static readonly Color GreenZone = new(0.35f, 1f, 0.45f, 0.95f);
        float value;
        Vector2 zone = new(-1f, -1f);

        /// <summary>The band to shift in (needle values), red after it; x below 0: none, the plain red line</summary>
        public Vector2 Zone
        {
            get => zone;
            set
            {
                if ((zone - value).sqrMagnitude < 1e-6f) return;
                zone = value;
                MarkDirtyRepaint();
            }
        }

        public DynoDial()
        {
            AddToClassList("dyno-dial");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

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
            var rect = contentRect;
            Vector2 middle = new(rect.center.x, rect.yMin + rect.height * 0.62f);
            float radius = Mathf.Min(rect.width * 0.5f, rect.height * 0.62f) - 10f;
            if (radius <= 4f) return;
            var painter = context.painter2D;
            painter.lineCap = LineCap.Butt;
            Arc(painter, middle, radius, 0f, 1f, 12f, Face);
            bool band = zone.x >= 0f;
            float red = band ? zone.y : Red;
            Arc(painter, middle, radius, red, 1f, 12f, RedZone);
            if (band) Arc(painter, middle, radius, zone.x, zone.y, 16f, GreenZone);
            bool inBand = band && value >= zone.x && value <= zone.y;
            if (value > 0.005f) Arc(painter, middle, radius, 0f, value, 6f, inBand ? GreenZone : value >= red ? RedZone : Reading);
            float angle = (From + Sweep * value) * Mathf.Deg2Rad;
            var tip = middle + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius - 4f);
            painter.lineWidth = 4f;
            painter.strokeColor = Needle;
            painter.BeginPath();
            painter.MoveTo(middle);
            painter.LineTo(tip);
            painter.Stroke();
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
}

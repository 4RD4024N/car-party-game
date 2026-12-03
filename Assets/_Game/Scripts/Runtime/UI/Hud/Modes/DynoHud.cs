using CarParty.Localization;
using CarParty.Modes;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// The dyno's piece of the screen's own HUD (task M-09; UI_HUD_PLAN 7, row 9): bottom right, where the speed is
    /// everywhere else (the car stands on rollers here), a rev counter and the gear - the needle climbing to the red
    /// with the keys pressed in this gear, in the red and the gear flashing when the shift is due. The keys themselves
    /// are on the hall's screen (<see cref="DynoScreen"/>). From this machine's own run.
    /// </summary>
    public sealed class DynoHud
    {
        readonly DynoDial dial;
        readonly Label gear;
        float needle;
        int shownGear = -1;

        /// <summary>The rev counter: goes where the speedometer is (it hides that while shown).</summary>
        public VisualElement Tach { get; }

        /// <summary>Showing now (the speedometer stays hidden).</summary>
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

        /// <summary>Every frame.</summary>
        /// <param name="mode">The mode being played (null outside a round).</param>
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
            // A flick up on every right key, a drop on a shift.
            if (v.SinceGood < 0.08f && !shifting) target += 0.04f;
            if (v.SinceShift < 0.25f) target = Mathf.Min(target, 0.25f);
            needle = Mathf.MoveTowards(needle, target, Time.deltaTime * (target < needle ? 3.5f : 1.8f));
            dial.Value = needle;
            Tach.EnableInClassList("dyno-tach--redline", shifting && Mathf.Repeat(Time.time * 4f, 1f) < 0.6f);
            Tach.EnableInClassList("dyno-tach--cooling", v.Phase == DynoMode.DynoPhase.Cooling);
            if (v.Gear != shownGear)
            {
                shownGear = v.Gear;
                Set(gear, v.Gear.ToString());
            }
        }
    }

    /// <summary>A rev counter's face drawn in code: the arc, its red end, the reading's arc and needle.</summary>
    public sealed class DynoDial : VisualElement
    {
        const float From = 160f, Sweep = 220f, Red = 0.82f;
        static readonly Color Face = new(1f, 1f, 1f, 0.14f);
        static readonly Color RedZone = new(1f, 0.29f, 0.24f, 0.85f);
        static readonly Color Reading = new(1f, 0.78f, 0.17f, 1f); // the accent
        static readonly Color Needle = new(1f, 1f, 1f, 1f);
        float value;

        public DynoDial()
        {
            AddToClassList("dyno-dial");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>0..1 of the way round.</summary>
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
            Arc(painter, middle, radius, Red, 1f, 12f, RedZone);
            if (value > 0.005f) Arc(painter, middle, radius, 0f, value, 6f, value >= Red ? RedZone : Reading);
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

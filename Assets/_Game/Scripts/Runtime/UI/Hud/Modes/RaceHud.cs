using CarParty.Localization;
using CarParty.Modes;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Medusa's eye at the top of the screen (shut, opening, open, and said in words), a frame round it all while she turns and looks, and grey over
    /// the picture when the player is turned to stone.</summary>
    public sealed class RaceHud
    {
        static readonly string[] Words = { null, "hud.redlight.green", "hud.redlight.amber", "hud.redlight.red" };
        static readonly string[] Tones = { null, "away", "turning", "looking" };
        static readonly Color[] Irises = { Color.clear, new(0.66f, 0.84f, 0.78f), new(0.84f, 0.72f, 1f), new(0.72f, 0.36f, 1f) };
        static readonly float[] Lids = { 0f, 0.05f, 0.45f, 1f };
        const float StoneSeconds = 1.1f;

        readonly GorgonEye eye;
        readonly Label word;
        readonly VisualElement left, leftFill, stone;
        float whole;
        int shown = -1;

        public VisualElement Lamp { get; }

        public VisualElement Frame { get; }

        public RaceHud()
        {
            Lamp = Make(new VisualElement(), "gaze");
            eye = Make(new GorgonEye(), "gaze-eye");
            word = NewLabel("hud-text", "gaze-word");
            Lamp.Add(eye);
            Lamp.Add(word);
            left = Make(new VisualElement(), "gaze-left");
            leftFill = Make(new VisualElement(), "gaze-left-fill");
            left.Add(leftFill);
            Lamp.Add(left);
            Frame = Make(new VisualElement(), "cp-layer", "gaze-edge");
            stone = Make(new VisualElement(), "cp-layer", "gaze-stone");
            Frame.Add(stone);
            Show(stone, false);
            Show(Lamp, false);
            Show(Frame, false);
            Loc.Changed += OnLanguage;
        }

        void OnLanguage() => shown = -1;

        /// <summary>The screen goes: the event would keep it in memory.</summary>
        public void Release() => Loc.Changed -= OnLanguage;

        public void Refresh(GameMode mode)
        {
            var medusa = mode as RedLightMode;
            int phase = medusa ? medusa.HudLight : RedLightMode.Idle;
            if (phase is < RedLightMode.Green or > RedLightMode.Red) phase = RedLightMode.Idle;
            Wait(phase);
            if (phase != RedLightMode.Idle) eye.Turn(Lids[phase], Irises[phase]);
            float grey = medusa && medusa.StonedAt >= 0f ? 1f - (Time.time - medusa.StonedAt) / StoneSeconds : 0f;
            Show(stone, grey > 0f);
            if (grey > 0f) stone.style.opacity = 0.9f * grey * grey;
            if (phase == shown) return;
            shown = phase;
            bool on = phase != RedLightMode.Idle;
            Show(Lamp, on);
            Show(Frame, on);
            for (int t = 1; t <= 3; t++)
            {
                Lamp.EnableInClassList("gaze--" + Tones[t], phase == t);
                Frame.EnableInClassList("gaze-edge--" + Tones[t], phase == t);
            }
            Set(word, on ? Loc.T(Words[phase]) : string.Empty);
        }

        // how much of her look is left to sit out; when she will turn is not told
        void Wait(int phase)
        {
            var net = PartyModeNet.Instance;
            bool looking = phase == RedLightMode.Red && net;
            if (phase != shown) whole = looking ? net.PhaseRemaining : 0f;
            Show(left, looking);
            if (!looking) return;
            whole = Mathf.Max(whole, net.PhaseRemaining);
            leftFill.style.width = Length.Percent(whole > 0f ? Mathf.Clamp01(net.PhaseRemaining / whole) * 100f : 0f);
        }
    }

    /// <summary>A snake's eye with lids: a shut line, or open on a slit pupil.</summary>
    public sealed class GorgonEye : VisualElement
    {
        float open;
        Color iris = Color.clear;

        public GorgonEye()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += c => Paint(c.painter2D, contentRect.center, contentRect.width * 0.36f, open, iris);
        }

        /// <summary>Every frame: how far open it is to be (0..1) and its colour.</summary>
        public void Turn(float want, Color colour)
        {
            float next = Mathf.MoveTowards(open, want, Time.unscaledDeltaTime * 5f);
            if (Mathf.Approximately(next, open) && colour == iris) return;
            open = next;
            iris = colour;
            MarkDirtyRepaint();
        }

        public static void Paint(Painter2D p, Vector2 at, float half, float open, Color colour)
        {
            float lid = half * 0.95f * open;
            Vector2 a = at - new Vector2(half, 0f), b = at + new Vector2(half, 0f);
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            if (open > 0.12f)
            {
                p.fillColor = new Color(0.08f, 0.06f, 0.12f);
                Almond(p, a, b, lid * 1.3f);
                p.Fill();
                float r = Mathf.Min(half * 0.52f, lid * 0.62f);
                p.fillColor = colour;
                p.BeginPath();
                p.Arc(at, r, 0f, 360f);
                p.ClosePath();
                p.Fill();
                p.fillColor = new Color(0.05f, 0.02f, 0.08f);
                Vector2 top = at - new Vector2(0f, r * 0.9f), foot = at + new Vector2(0f, r * 0.9f);
                float slit = half * 0.13f;
                p.BeginPath();
                p.MoveTo(top);
                p.QuadraticCurveTo(at + new Vector2(slit * 2f, 0f), foot);
                p.QuadraticCurveTo(at - new Vector2(slit * 2f, 0f), top);
                p.ClosePath();
                p.Fill();
            }
            p.strokeColor = colour;
            p.lineWidth = Mathf.Max(3f, half * 0.1f);
            Almond(p, a, b, lid * 1.3f + half * 0.12f * (1f - open), -lid * 1.3f + half * 0.35f * (1f - open));
            p.Stroke();
        }

        static void Almond(Painter2D p, Vector2 a, Vector2 b, float bend) => Almond(p, a, b, bend, -bend);

        static void Almond(Painter2D p, Vector2 a, Vector2 b, float down, float up)
        {
            Vector2 middle = (a + b) * 0.5f;
            p.BeginPath();
            p.MoveTo(a);
            p.QuadraticCurveTo(middle + new Vector2(0f, up), b);
            p.QuadraticCurveTo(middle + new Vector2(0f, down), a);
            p.ClosePath();
        }
    }
}

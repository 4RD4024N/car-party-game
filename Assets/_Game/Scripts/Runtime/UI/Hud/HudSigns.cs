using System.Collections.Generic;
using CarParty.Localization;
using CarParty.Modes.Hud;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>The filling rings of <see cref="HudSign"/> and the noise that runs out from the car over the ground.</summary>
    public sealed class HudSigns : VisualElement
    {
        /// <summary>A place in the world on the panel, and how many panel pixels a metre there takes; false: not in front of the camera.</summary>
        public delegate bool Eye(Vector3 world, out Vector2 at, out float metre);

        // a ring's middle line and its thickness, in panel pixels at full size
        const float Radius = 42f, Width = 12f, SeenFor = 75f;

        static readonly Color Under = new(0.03f, 0.03f, 0.04f, 0.72f), Track = new(1f, 1f, 1f, 0.2f);
        static readonly Color Gold = new(1f, 0.78f, 0.2f), Red = new(1f, 0.25f, 0.2f), Blue = new(0.35f, 0.65f, 1f), Warm = new(1f, 0.62f, 0.16f);
        static readonly Color Quiet = new(0.86f, 0.9f, 1f), Loud = new(1f, 0.55f, 0.2f);

        struct Ring
        {
            public Vector2 At;
            public float Radius, Width, Share, Alpha;
            public Color Colour;
            public bool Bare, Spark;
        }

        struct Wave
        {
            public Vector3 At;
            public float Born, Reach, Noise;
        }

        sealed class Face
        {
            public VisualElement Icon;
            public Label Words;
            public HudIcon Shown;
        }

        readonly List<Ring> rings = new();
        readonly List<Face> faces = new();
        readonly List<Wave> waves = new();
        readonly Dictionary<(HudIcon, bool, int), float> levels = new(), before = new();
        Eye eye;
        float nextWave;
        bool drew;

        public HudSigns()
        {
            AddToClassList("cp-layer");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>Through the game's camera.</summary>
        public Eye Through(Camera cam)
        {
            float height = panel?.visualTree.layout.height ?? 1080f;
            return (Vector3 world, out Vector2 at, out float metre) =>
            {
                at = default;
                metre = 0f;
                if (!cam || panel == null) return false;
                float depth = cam.WorldToViewportPoint(world).z;
                if (depth < 0.5f) return false;
                at = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, cam);
                metre = height * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / depth;
                return true;
            };
        }

        /// <summary>Per frame. <paramref name="home"/>: where the own car's signs stand, side by side.</summary>
        public void Refresh(List<HudSign> signs, Vector2 home, Eye through, float flicker)
        {
            eye = through;
            rings.Clear();
            before.Clear();
            foreach (var (key, level) in levels) before[key] = level;
            levels.Clear();
            int shown = 0, own = 0;
            for (int i = 0; signs != null && i < signs.Count; i++)
            {
                var sign = signs[i];
                float size = 1f, metre = 0f;
                Vector2 at;
                if (sign.Own) at = home + new Vector2(own++ * (Radius * 2f + 26f), 0f);
                else
                {
                    if (eye == null || !eye(sign.Position, out at, out metre)) continue;
                    // the size of a car's roof up close, still readable far off
                    size = Mathf.Clamp(metre / 60f, 0.7f, 1f);
                    if (metre < 900f / SeenFor) continue;
                }

                // the host tells in steps: runs up between them, drops at once
                var id = (sign.Icon, sign.Own, i);
                float want = Mathf.Clamp01(sign.Share);
                float level = before.TryGetValue(id, out float was) && want > was ? Mathf.MoveTowards(was, want, UiClock.Delta * 1.6f) : want;
                levels[id] = level;

                float beat = 0.5f + 0.5f * Mathf.Sin(UiClock.Now * Rate(sign.Look, level));
                var ring = new Ring { At = at, Radius = Radius * size, Width = Width * size, Share = level, Alpha = 1f, Colour = ColourOf(sign.Look, level) };
                bool calls = sign.Look == HudSignLook.Danger || sign.Look == HudSignLook.Seen && level >= 0.999f || sign.Look == HudSignLook.Fuse && level < 0.25f;
                if (calls)
                {
                    ring.Colour = Color.Lerp(ring.Colour, Color.white, 0.22f * beat * flicker);
                    ring.Radius *= 1f + 0.09f * beat;
                }
                if (sign.Around > 0f)
                {
                    ring.Bare = true;
                    ring.Spark = sign.Look == HudSignLook.Fuse;
                    ring.Radius = Mathf.Max(15f, metre * sign.Around);
                    ring.Width = Mathf.Clamp(ring.Radius * 0.16f, 5f, 12f);
                }
                rings.Add(ring);

                var face = FaceOf(shown++);
                bool pictured = !ring.Bare && sign.Icon > HudIcon.None;
                Show(face.Icon, pictured);
                if (pictured)
                {
                    Picture(face, sign.Icon);
                    Place(face.Icon, at);
                    float scale = ring.Radius / Radius;
                    face.Icon.style.scale = new Scale(new Vector3(scale, scale, 1f));
                }
                bool speaks = !string.IsNullOrEmpty(sign.Words) && HudTeach.Words(sign.Words);
                Show(face.Words, speaks);
                if (!speaks) continue;
                Set(face.Words, Loc.T(sign.Words));
                Place(face.Words, at + new Vector2(0f, -(ring.Radius + ring.Width + 24f)));
            }
            for (int i = shown; i < faces.Count; i++)
            {
                Show(faces[i].Icon, false);
                Show(faces[i].Words, false);
            }
            Repaint();
        }

        /// <summary>Per frame: how loud the own car is (0..1); a ring runs out over the ground from it, further, faster and warmer the louder.</summary>
        public void Hear(float noise, Vector3 car)
        {
            float now = UiClock.Now;
            for (int i = waves.Count - 1; i >= 0; i--)
                if (now - waves[i].Born > WaveFor || now < waves[i].Born) waves.RemoveAt(i);
            if (noise < 0.08f)
            {
                nextWave = 0f;
                return;
            }
            if (now < nextWave && nextWave - now < 2f) return;
            nextWave = now + Mathf.Lerp(0.95f, 0.38f, noise);
            waves.Add(new Wave { At = car, Born = now, Reach = Mathf.Lerp(3.6f, 9.5f, noise), Noise = noise });
        }

        const float WaveFor = 1.1f;

        public void Clear()
        {
            if (rings.Count == 0 && waves.Count == 0 && !drew) return;
            waves.Clear();
            Refresh(null, default, null, 1f);
        }

        void Repaint()
        {
            bool draws = rings.Count > 0 || waves.Count > 0;
            if (draws || drew) MarkDirtyRepaint();
            drew = draws;
        }

        static float Rate(HudSignLook look, float level) => look switch
        {
            HudSignLook.Fuse => Mathf.Lerp(22f, 8f, level / 0.25f),
            HudSignLook.Seen => 9f,
            _ => Mathf.Lerp(7f, 16f, level),
        };

        static Color ColourOf(HudSignLook look, float level) => look switch
        {
            HudSignLook.Danger => Red,
            HudSignLook.Theirs => Blue,
            HudSignLook.Seen => level >= 0.999f ? Red : Warm,
            HudSignLook.Fuse => level < 0.25f ? Red : Warm,
            _ => Gold,
        };

        Face FaceOf(int index)
        {
            while (faces.Count <= index)
            {
                var face = new Face { Icon = Make(new VisualElement(), "sign-icon"), Words = NewLabel("hud-text", "sign-words") };
                Add(face.Icon);
                Add(face.Words);
                faces.Add(face);
            }
            return faces[index];
        }

        static void Picture(Face face, HudIcon icon)
        {
            if (face.Shown == icon) return;
            if (face.Shown > HudIcon.None) face.Icon.RemoveFromClassList(HudSlots.IconClass(face.Shown));
            face.Shown = icon;
            face.Icon.AddToClassList(HudSlots.IconClass(icon));
        }

        static void Place(VisualElement e, Vector2 at)
        {
            e.style.left = at.x;
            e.style.top = at.y;
        }

        void Draw(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            painter.lineJoin = LineJoin.Round;
            foreach (var wave in waves) DrawWave(painter, wave);
            painter.lineCap = LineCap.Butt;
            foreach (var ring in rings) DrawRing(painter, ring);
        }

        static void DrawRing(Painter2D painter, in Ring ring)
        {
            if (!ring.Bare)
            {
                painter.fillColor = Under;
                painter.BeginPath();
                painter.Arc(ring.At, ring.Radius + ring.Width * 0.5f + 4f, 0f, 360f);
                painter.Fill();
            }
            else Arc(painter, ring, 1f, ring.Width + 7f, Under);
            Arc(painter, ring, 1f, ring.Width, Track);
            if (ring.Share <= 0.005f) return;
            Arc(painter, ring, ring.Share, ring.Width, ring.Colour);
            if (!ring.Spark || ring.Share >= 0.995f) return;
            float end = (360f * ring.Share - 90f) * Mathf.Deg2Rad;
            var tip = ring.At + new Vector2(Mathf.Cos(end), Mathf.Sin(end)) * ring.Radius;
            painter.fillColor = new Color(1f, 0.96f, 0.8f, 1f);
            painter.BeginPath();
            painter.Arc(tip, ring.Width * (0.85f + 0.25f * Mathf.Sin(UiClock.Now * 31f)), 0f, 360f);
            painter.Fill();
        }

        // clockwise from the top
        static void Arc(Painter2D painter, in Ring ring, float share, float width, Color colour)
        {
            painter.lineWidth = width;
            painter.strokeColor = colour;
            painter.BeginPath();
            painter.Arc(ring.At, ring.Radius, -90f, -90f + 360f * Mathf.Min(share, 0.9999f));
            painter.Stroke();
        }

        void DrawWave(Painter2D painter, in Wave wave)
        {
            if (eye == null) return;
            float age = Mathf.Clamp01((UiClock.Now - wave.Born) / WaveFor);
            float reach = Mathf.Lerp(2.6f, wave.Reach, 1f - (1f - age) * (1f - age));
            float alpha = (1f - age) * Mathf.Lerp(0.45f, 0.95f, wave.Noise);
            float width = Mathf.Lerp(3f, 7f, wave.Noise);
            var colour = Color.Lerp(Quiet, Loud, Mathf.InverseLerp(0.3f, 0.6f, wave.Noise));
            Circle(painter, wave.At, reach, width + 4f, new Color(Under.r, Under.g, Under.b, 0.5f * alpha));
            Circle(painter, wave.At, reach, width, new Color(colour.r, colour.g, colour.b, alpha));
        }

        // flat on the ground, as the camera sees it; what is behind the camera is left out
        void Circle(Painter2D painter, Vector3 middle, float radius, float width, Color colour)
        {
            const int Steps = 48;
            painter.lineWidth = width;
            painter.strokeColor = colour;
            painter.BeginPath();
            bool on = false;
            for (int i = 0; i <= Steps; i++)
            {
                float a = i * Mathf.PI * 2f / Steps;
                if (!eye(middle + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius), out var at, out _))
                {
                    on = false;
                    continue;
                }
                if (on) painter.LineTo(at);
                else painter.MoveTo(at);
                on = true;
            }
            painter.Stroke();
        }
    }

    /// <summary>A speed to let go at: a bar with the stretch that does it, the best of it and a needle with the speed now.</summary>
    public sealed class HudAimBar : VisualElement
    {
        static readonly Color Plate = new(0.047f, 0.05f, 0.06f, 0.86f), Bar = new(1f, 1f, 1f, 0.2f);
        static readonly Color Good = new(0.3f, 0.86f, 0.42f), Best = new(0.72f, 1f, 0.74f), Needle = Color.white, Edge = new(0.03f, 0.03f, 0.04f, 1f);

        readonly Label number;
        HudAim aim;

        public HudAimBar()
        {
            AddToClassList("aim-bar");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            number = NewLabel("hud-text", "aim-bar-number");
            Add(number);
            Show(this, false);
        }

        public void Refresh(bool on, in HudAim value)
        {
            Show(this, on);
            if (!on) return;
            aim = value;
            Set(number, Loc.T("hud.curling.speed", ("a", Mathf.RoundToInt(aim.Speed))));
            number.style.color = Hits ? Best : Needle;
            number.style.left = Length.Percent(100f * Share(aim.Speed));
            MarkDirtyRepaint();
        }

        bool Hits => aim.Speed >= aim.From && aim.Speed <= aim.To;

        float Share(float speed) => Mathf.InverseLerp(aim.Low, aim.High, speed);

        void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width <= 0f || r.height <= 0f) return;
            var painter = context.painter2D;
            float top = r.yMax - 26f, bottom = r.yMax;
            Box(painter, r.xMin - 6f, top - 6f, r.xMax + 6f, bottom + 6f, Plate);
            Box(painter, r.xMin, top, r.xMax, bottom, Bar);
            float X(float speed) => Mathf.Lerp(r.xMin, r.xMax, Share(speed));
            Box(painter, X(aim.From), top, X(aim.To), bottom, Good);
            Box(painter, X(aim.Best) - 4f, top, X(aim.Best) + 4f, bottom, Best);
            float at = X(aim.Speed);
            Box(painter, at - 6f, top - 12f, at + 6f, bottom + 8f, Edge);
            Box(painter, at - 3f, top - 9f, at + 3f, bottom + 5f, Needle);
        }

        static void Box(Painter2D painter, float left, float top, float right, float bottom, Color colour)
        {
            painter.fillColor = colour;
            painter.BeginPath();
            painter.MoveTo(new Vector2(left, top));
            painter.LineTo(new Vector2(right, top));
            painter.LineTo(new Vector2(right, bottom));
            painter.LineTo(new Vector2(left, bottom));
            painter.ClosePath();
            painter.Fill();
        }
    }
}

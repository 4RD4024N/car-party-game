using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// The nitro as a steel bottle beside the speedometer: valve and hand wheel on top, a sight glass down its front that
    /// shows what is left. The surface tips and rocks as the car turns, bobs as it speeds up and brakes, churns while the
    /// tank refills; while the nitro burns it boils, the valve hisses and the bottle trembles. Grey while the tank waits to
    /// refill, a white flash when it is full.
    /// </summary>
    public sealed class HudNitroBottle : VisualElement
    {
        static readonly Color Steel = new(0.05f, 0.24f, 0.62f, 1f), SteelLit = new(0.25f, 0.53f, 0.95f, 1f), SteelDark = new(0.02f, 0.1f, 0.31f, 1f);
        static readonly Color Bare = new(0.3f, 0.32f, 0.36f, 1f), BareLit = new(0.52f, 0.54f, 0.59f, 1f), BareDark = new(0.15f, 0.16f, 0.19f, 1f);
        static readonly Color Valve = new(0.72f, 0.75f, 0.8f, 1f), ValveDark = new(0.4f, 0.43f, 0.49f, 1f);
        static readonly Color Wheel = new(0.86f, 0.19f, 0.15f, 1f), WheelLit = new(1f, 0.42f, 0.34f, 1f);
        static readonly Color Strap = new(0.1f, 0.11f, 0.14f, 1f);
        static readonly Color GlassFill = new(0.02f, 0.03f, 0.05f, 1f);
        static readonly Color Edge = new(0f, 0f, 0f, 0.55f);
        static readonly Color Shine = new(1f, 1f, 1f, 0.3f);
        static readonly Color Tick = new(1f, 1f, 1f, 0.4f);
        static readonly Color Deep = new(0.08f, 0.33f, 0.78f, 1f);
        static readonly Color Nitro = new(0.3f, 0.72f, 1f, 1f);
        static readonly Color Out = new(0.43f, 0.45f, 0.5f, 1f);
        static readonly Color Foam = new(0.88f, 0.96f, 1f, 1f);
        static readonly Color White = new(1f, 1f, 1f, 1f);

        // the bottle inside its box (px): from the hand wheel down to where the shoulders start, the shoulders, the foot's corners
        const float Head = 24f, Shoulder = 17f, Foot = 8f;
        // the sight glass: half its width, and how far it stays from the shoulders' top and the foot
        const float Sight = 9.5f, SightTop = 21f, SightFoot = 15f;

        float tank, level, flashAt = -10f;
        bool burning, waiting;
        // the pour: how hard it is being filled now (eases in and out with the refill)
        float pour;
        // the surface: tip across the sight glass (a spring the turns drive), bob of the level (speeding up and braking), the
        // ripple left by the pour and the boil
        float tip, tipSpeed, bob, bobSpeed, ripple;
        Vector2 lastVelocity, accel;
        bool hasVelocity;

        static readonly float[] BubbleX = { 0.18f, 0.72f, 0.41f, 0.86f, 0.27f, 0.58f, 0.12f, 0.66f, 0.35f, 0.8f };
        static readonly float[] BubblePace = { 0.31f, 0.24f, 0.37f, 0.21f, 0.29f, 0.34f, 0.26f, 0.4f, 0.22f, 0.33f };
        static readonly float[] BubbleSeed = { 0.05f, 0.47f, 0.83f, 0.21f, 0.66f, 0.33f, 0.92f, 0.14f, 0.58f, 0.76f };

        public HudNitroBottle()
        {
            AddToClassList("nitro-bottle");
            pickingMode = PickingMode.Ignore;
            // what stands still (bottle, glass, marks) is drawn only when it changes, the liquid between them all the time
            back = Layer(DrawBack);
            liquid = Layer(DrawLive);
            front = Layer(DrawFront);
        }

        readonly VisualElement back, liquid, front;
        bool flashing;
        Redraw redraw;

        VisualElement Layer(System.Action<MeshGenerationContext> draw)
        {
            var layer = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.top = layer.style.right = layer.style.bottom = 0f;
            layer.generateVisualContent += draw;
            Add(layer);
            return layer;
        }

        /// <summary>Per frame: the tank 0..1 (the car's own, unstepped), burning now, empty and waiting to refill.</summary>
        public void Drive(float tank, bool burning, bool waiting)
        {
            float dt = Mathf.Min(UiClock.Delta, 0.05f);
            float before = this.tank;
            this.tank = Mathf.Clamp01(tank);
            bool flash = UiClock.Now - flashAt < 0.4f;
            if (waiting != this.waiting || flash || flashing)
            {
                back.MarkDirtyRepaint();
                front.MarkDirtyRepaint();
            }
            flashing = flash;
            if (burning || this.burning)
            {
                var tremble = new Translate(burning ? Mathf.Sin(UiClock.Now * 95f) * 0.5f : 0f, 0f);
                back.style.translate = liquid.style.translate = front.style.translate = tremble;
            }
            this.burning = burning;
            this.waiting = waiting;
            // the level chases the tank a moment behind, as a liquid settles
            level = Mathf.Lerp(level, this.tank, 1f - Mathf.Exp(-dt * (this.tank > level ? 6f : 14f)));
            bool filling = this.tank > before + 1e-5f && this.tank < 0.999f && !burning;
            pour = Mathf.MoveTowards(pour, filling ? 1f : 0f, dt * (filling ? 6f : 2.5f));

            // surface springs: a slow tip across (the slosh is about a second and a half) and a quicker bob
            float churn = burning ? (Mathf.PerlinNoise(UiClock.Now * 8f, 3.1f) - 0.5f) * 14f : 0f;
            tipSpeed += (-26f * tip - 1.6f * tipSpeed + accel.x * 0.9f + churn) * dt;
            tip = Mathf.Clamp(tip + tipSpeed * dt, -1f, 1f);
            bobSpeed += (-70f * bob - 5f * bobSpeed - accel.y * 0.6f) * dt;
            bob = Mathf.Clamp(bob + bobSpeed * dt, -1f, 1f);
            ripple = Mathf.MoveTowards(ripple, burning ? 1f : Mathf.Max(0.15f, pour * 0.6f), dt * 3f);
            if (redraw.Due()) liquid.MarkDirtyRepaint();
        }

        /// <summary>Per frame: the car's velocity in its own frame (x right, y forward, m/s).</summary>
        public void Feel(Vector2 localVelocity)
        {
            float dt = Mathf.Max(UiClock.Delta, 1e-3f);
            if (hasVelocity)
            {
                var now = (localVelocity - lastVelocity) / dt;
                // a cut or respawn is no push; frames step the physics unevenly, so the push is smoothed
                if (now.sqrMagnitude < 80f * 80f) accel = Vector2.Lerp(accel, now, 1f - Mathf.Exp(-dt * 12f));
            }
            lastVelocity = localVelocity;
            hasVelocity = true;
        }

        /// <summary>The tank just filled.</summary>
        public void Flash() => flashAt = UiClock.Now;

        float FlashNow => Mathf.Clamp01(1f - (UiClock.Now - flashAt) / 0.4f);

        // where everything stands in the box; false while it is too small to draw
        static bool Measure(MeshGenerationContext context, out Rect r, out float mid, out float glassTop, out float glassBottom)
        {
            r = context.visualElement.contentRect;
            mid = r.center.x;
            glassTop = r.yMin + Head + SightTop;
            glassBottom = r.yMax - 1f - SightFoot;
            return r.width >= 24f && r.height >= 90f;
        }

        void DrawBack(MeshGenerationContext context)
        {
            if (!Measure(context, out var r, out float mid, out float glassTop, out float glassBottom)) return;
            var painter = context.painter2D;
            DrawValve(painter, mid, r.yMin, r.yMin + Head);
            DrawSteel(painter, mid, r.width * 0.5f - 2f, r.yMin + Head, r.yMax - 1f, FlashNow);

            // the sight glass, a slot with round ends
            Slot(painter, mid, Sight + 2f, glassTop - 2f, glassBottom + 2f);
            painter.fillColor = Strap;
            painter.Fill();
            Slot(painter, mid, Sight, glassTop, glassBottom);
            painter.fillColor = GlassFill;
            painter.Fill();
        }

        void DrawLive(MeshGenerationContext context)
        {
            if (!Measure(context, out var r, out float mid, out float glassTop, out float glassBottom)) return;
            if (burning) DrawGas(context.painter2D, mid, r.yMin, UiClock.Now);
            DrawLiquid(context.painter2D, mid, glassTop, glassBottom, UiClock.Now, FlashNow);
        }

        void DrawFront(MeshGenerationContext context)
        {
            if (!Measure(context, out _, out float mid, out float glassTop, out float glassBottom)) return;
            var painter = context.painter2D;
            float flash = FlashNow;
            painter.lineWidth = 1f;
            painter.strokeColor = Tick;
            for (int i = 1; i <= 3; i++)
            {
                float y = Mathf.Lerp(glassBottom, glassTop, i / 4f);
                painter.BeginPath();
                painter.MoveTo(new Vector2(mid + Sight - 5f, y));
                painter.LineTo(new Vector2(mid + Sight - 1f, y));
                painter.Stroke();
            }
            painter.lineWidth = 1.5f;
            painter.strokeColor = Shine;
            painter.BeginPath();
            painter.MoveTo(new Vector2(mid - Sight + 3.5f, glassTop + 9f));
            painter.LineTo(new Vector2(mid - Sight + 3.5f, glassBottom - 9f));
            painter.Stroke();
            Slot(painter, mid, Sight, glassTop, glassBottom);
            painter.lineWidth = 1f + 1.5f * flash;
            painter.strokeColor = Color.Lerp(ValveDark, White, flash);
            painter.Stroke();
        }

        // hand wheel, stem, valve body with its outlet to the side, and the collar it screws into
        void DrawValve(Painter2D painter, float mid, float y, float shoulder)
        {
            // a dark rim behind it all, or the bare metal is lost against a bright sky
            Block(painter, mid - 10f, y, 20f, 7f, Strap);
            Block(painter, mid - 7f, y + 8f, 14f, 12f, Strap);
            Block(painter, mid + 6f, y + 10f, 7f, 6.5f, Strap);
            Block(painter, mid + 11f, y + 8.5f, 5f, 9.5f, Strap);
            Block(painter, mid - 9f, y + 17f, 18f, shoulder - y - 13f, Strap);
            Block(painter, mid - 2f, y + 4f, 4f, 6f, ValveDark);
            Block(painter, mid - 9f, y + 1f, 18f, 5f, waiting ? Bare : Wheel);
            Block(painter, mid - 7f, y + 2f, 11f, 1.2f, waiting ? BareLit : WheelLit);
            Block(painter, mid + 4f, y + 11f, 10f, 4.5f, ValveDark);
            Block(painter, mid + 12f, y + 9.5f, 3f, 7.5f, Valve);
            Block(painter, mid - 6f, y + 9f, 12f, 10f, Valve);
            Block(painter, mid + 2f, y + 9f, 4f, 10f, ValveDark);
            Block(painter, mid - 8f, y + 18f, 16f, shoulder - y - 14f, ValveDark);
            Block(painter, mid - 8f, y + 18f, 6f, shoulder - y - 14f, Valve);
        }

        // gas at the outlet
        static void DrawGas(Painter2D painter, float mid, float y, float now)
        {
            for (int i = 0; i < 4; i++)
            {
                float t = Mathf.Repeat(now * 3.4f + i * 0.25f, 1f);
                var at = new Vector2(mid + 16f + 9f * t, y + 13f - 4f * t * t + Mathf.Sin(now * 21f + i * 2f) * t);
                Dot(painter, at, 1.2f + 2.4f * t, new Color(0.82f, 0.94f, 1f, 0.6f * (1f - t)));
            }
        }

        // a painted steel cylinder: lit down the left, dark down the right, a strap above and below the sight glass
        void DrawSteel(Painter2D painter, float mid, float half, float top, float bottom, float flash)
        {
            var steel = waiting ? Bare : Steel;
            var lit = waiting ? BareLit : SteelLit;
            var dark = waiting ? BareDark : SteelDark;
            Body(painter, mid, -half, half, half, top, bottom);
            painter.fillColor = steel;
            painter.Fill();
            Body(painter, mid, half * 0.5f, half, half, top, bottom);
            painter.fillColor = Color.Lerp(steel, dark, 0.55f);
            painter.Fill();
            Body(painter, mid, half * 0.8f, half, half, top, bottom);
            painter.fillColor = dark;
            painter.Fill();
            Body(painter, mid, -half * 0.86f, -half * 0.48f, half, top, bottom);
            painter.fillColor = Color.Lerp(steel, lit, 0.6f);
            painter.Fill();
            Body(painter, mid, -half * 0.76f, -half * 0.62f, half, top, bottom);
            painter.fillColor = Color.Lerp(lit, White, 0.35f);
            painter.Fill();
            Block(painter, mid - half - 0.5f, top + Shoulder - 2f, half * 2f + 1f, 3f, Strap);
            Block(painter, mid - half - 0.5f, bottom - SightFoot + 4f, half * 2f + 1f, 3f, Strap);
            Body(painter, mid, -half, half, half, top, bottom);
            painter.lineWidth = 1.5f + 1.5f * flash;
            painter.strokeColor = Color.Lerp(Edge, White, flash);
            painter.Stroke();
        }

        void DrawLiquid(Painter2D painter, float mid, float glassTop, float glassBottom, float now, float flash)
        {
            if (level <= 0.003f) return;
            var tint = waiting ? Out : Nitro;
            var body = Color.Lerp(waiting ? Out * 0.7f : Deep, tint, 0.55f);
            body.a = 1f;
            // tipped and rippled; flat against the bottom when nearly empty
            float full = Mathf.Clamp01(level * 6f);
            var surface = new Surface
            {
                mid = mid, top = glassTop, bottom = glassBottom, now = now, pour = pour,
                level = glassBottom - (glassBottom - glassTop) * level + bob * 3f * full,
                tip = tip * Sight * 0.8f * full, ripple = (0.6f + 2.2f * ripple) * full,
            };
            Fill(painter, surface, -1f, 1e4f);
            painter.fillColor = body;
            painter.Fill();
            // the lit side, for depth
            Fill(painter, surface, 0.1f, 1e4f);
            painter.fillColor = Color.Lerp(tint, White, 0.15f + 0.45f * flash);
            painter.Fill();
            // foam on the surface, thicker while boiling or refilling
            Fill(painter, surface, -1f, 2f + 4f * ripple);
            var foam = Foam;
            foam.a = waiting ? 0.35f : 0.55f + 0.35f * ripple;
            painter.fillColor = foam;
            painter.Fill();

            // bubbles from the bottom to the surface: a slow fizz, a boil while burning
            float pace = 1f + 3f * ripple;
            for (int i = 0; i < BubbleX.Length; i++)
            {
                float u = Mathf.Repeat(BubbleSeed[i] + now * BubblePace[i] * pace, 1f);
                float x = mid + Mathf.Lerp(-Sight + 3f, Sight - 3f, BubbleX[i]) + Mathf.Sin(now * 3f + i) * 1.2f;
                float floor = surface.Floor(x) - 2f, ceiling = surface.At(x) + 2f;
                if (ceiling >= floor) continue;
                float a = (0.3f + 0.45f * ripple) * Mathf.Sin(u * Mathf.PI) * (waiting ? 0.4f : 1f);
                Dot(painter, new Vector2(x, Mathf.Lerp(floor, ceiling, u)), 0.9f + 1.1f * ripple * (i % 2), new Color(1f, 1f, 1f, a));
            }

            // refilling: bubbles driven down from the middle of the surface
            if (pour <= 0.01f) return;
            float from = surface.At(mid);
            float depth = Mathf.Min(glassBottom - 3f - from, (glassBottom - glassTop) * 0.45f);
            for (int k = 0; k < 6 && depth > 0f; k++)
            {
                float t = Mathf.Repeat(now * (1.7f + 0.23f * k) + k * 0.37f, 1f);
                float side = (k % 2 == 0 ? -1f : 1f) * (0.5f + 0.35f * k / 6f);
                var at = new Vector2(mid + side * (1f + 4f * t), from + 2f + depth * (1f - (1f - t) * (1f - t)));
                Dot(painter, at, 0.8f + 0.5f * (1f - t), new Color(1f, 1f, 1f, 0.55f * pour * (1f - t)));
            }
        }

        // the liquid's top edge inside the sight glass, and the glass's round ends at any x
        struct Surface
        {
            public float mid, top, bottom, level, tip, ripple, now, pour;

            float Round(float x)
            {
                float d = Mathf.Clamp(x - mid, -Sight, Sight);
                return Sight - Mathf.Sqrt(Sight * Sight - d * d);
            }

            public float Floor(float x) => bottom - Round(x);

            public float At(float x)
            {
                float c = (x - mid) / Sight, u = c * 0.5f + 0.5f;
                // where it is filled, the middle is pushed down and rings run out to the walls
                float churn = pour * (1.6f * Mathf.Exp(-c * c * 9f) + 0.9f * Mathf.Sin(Mathf.Abs(c) * 14f - now * 16f) * Mathf.Exp(-c * c * 2.5f));
                float y = level + tip * c + ripple * Mathf.Sin(u * 9f + now * 7f) * 0.6f + ripple * Mathf.Sin(u * 17f - now * 11f) * 0.4f + churn;
                return Mathf.Clamp(y, top + Round(x), Floor(x));
            }
        }

        // the liquid from its surface down `depth` px (or to the bottom), from a share (-1..1) of the glass to its right wall
        static void Fill(Painter2D painter, in Surface surface, float from, float depth)
        {
            const int Steps = 14;
            painter.BeginPath();
            for (int i = 0; i <= Steps * 2 + 1; i++)
            {
                bool under = i > Steps;
                // closer together at the walls, where the ends are roundest
                float share = -Mathf.Cos(Mathf.PI * (under ? Steps * 2 + 1 - i : i) / Steps);
                float x = surface.mid + Mathf.Max(from, share) * Sight;
                float y = surface.At(x);
                if (under) y = Mathf.Min(y + depth, surface.Floor(x));
                if (i == 0) painter.MoveTo(new Vector2(x, y)); else painter.LineTo(new Vector2(x, y));
            }
            painter.ClosePath();
        }

        // the bottle's outline between two x off its middle: round shoulders up to the collar, straight sides, a rounded foot
        static void Body(Painter2D painter, float mid, float from, float to, float half, float top, float bottom)
        {
            const int Steps = 18;
            painter.BeginPath();
            for (int i = 0; i <= Steps * 2 + 1; i++)
            {
                bool under = i > Steps;
                float s = -Mathf.Cos(Mathf.PI * (under ? Steps * 2 + 1 - i : i) / Steps);
                float x = Mathf.Lerp(from, to, s * 0.5f + 0.5f);
                float c = Mathf.Min(1f, Mathf.Abs(x) / half);
                float corner = Mathf.Max(0f, Mathf.Abs(x) - (half - Foot)) / Foot;
                float y = under ? bottom - Foot * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - corner * corner)))
                    : top + Shoulder * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - c * c)));
                if (i == 0) painter.MoveTo(new Vector2(mid + x, y)); else painter.LineTo(new Vector2(mid + x, y));
            }
            painter.ClosePath();
        }

        static void Slot(Painter2D painter, float mid, float half, float top, float bottom)
        {
            painter.BeginPath();
            painter.Arc(new Vector2(mid, top + half), half, new Angle(180f, AngleUnit.Degree), new Angle(360f, AngleUnit.Degree));
            painter.Arc(new Vector2(mid, bottom - half), half, new Angle(0f, AngleUnit.Degree), new Angle(180f, AngleUnit.Degree));
            painter.ClosePath();
        }

        static void Block(Painter2D painter, float x, float y, float width, float height, Color color)
        {
            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo(new Vector2(x, y));
            painter.LineTo(new Vector2(x + width, y));
            painter.LineTo(new Vector2(x + width, y + height));
            painter.LineTo(new Vector2(x, y + height));
            painter.ClosePath();
            painter.Fill();
        }

        static void Dot(Painter2D painter, Vector2 at, float radius, Color color)
        {
            painter.fillColor = color;
            painter.BeginPath();
            painter.Arc(at, radius, new Angle(0f, AngleUnit.Degree), new Angle(360f, AngleUnit.Degree));
            painter.Fill();
        }
    }
}

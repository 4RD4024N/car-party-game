using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// The nitro as a drink in a tall glass beside the speedometer. When the tank refills the level climbs as if poured
    /// into (no stream from above: the middle of the surface churns, drops jump off it and bubbles are pushed down); the
    /// surface tips and rocks as the car turns, bobs as it speeds up and brakes; bubbles rise through it, and while the
    /// nitro burns it boils and drains. Grey while the tank waits to refill, a white flash when it is full.
    /// </summary>
    public sealed class HudNitroGlass : VisualElement
    {
        static readonly Color GlassFill = new(0.04f, 0.047f, 0.063f, 0.72f);
        static readonly Color GlassEdge = new(1f, 1f, 1f, 0.32f);
        static readonly Color Shine = new(1f, 1f, 1f, 0.22f);
        static readonly Color Tick = new(1f, 1f, 1f, 0.18f);
        static readonly Color Deep = new(0.08f, 0.33f, 0.78f, 1f);
        static readonly Color Nitro = new(0.3f, 0.72f, 1f, 1f);
        static readonly Color Out = new(0.43f, 0.45f, 0.5f, 1f);
        static readonly Color Foam = new(0.88f, 0.96f, 1f, 1f);
        static readonly Color White = new(1f, 1f, 1f, 1f);

        // the glass inside its box (px): wall, rounded foot, the lip's margin at the top
        const float Wall = 3f, Foot = 7f, Lip = 6f;

        float tank, level, flashAt = -10f;
        bool burning, waiting;
        // the pour: how hard it is being filled now (eases in and out with the refill)
        float pour;
        // the surface: tip across the glass (a spring the turns drive), bob of the level (speeding up and braking), the
        // ripple left by the pour and the boil
        float tip, tipSpeed, bob, bobSpeed, ripple;
        Vector2 lastVelocity, accel;
        bool hasVelocity;

        static readonly float[] BubbleX = { 0.18f, 0.72f, 0.41f, 0.86f, 0.27f, 0.58f, 0.12f, 0.66f, 0.35f, 0.8f };
        static readonly float[] BubblePace = { 0.31f, 0.24f, 0.37f, 0.21f, 0.29f, 0.34f, 0.26f, 0.4f, 0.22f, 0.33f };
        static readonly float[] BubbleSeed = { 0.05f, 0.47f, 0.83f, 0.21f, 0.66f, 0.33f, 0.92f, 0.14f, 0.58f, 0.76f };

        public HudNitroGlass()
        {
            AddToClassList("nitro-glass");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>Per frame: the tank 0..1 (the car's own, unstepped), burning now, empty and waiting to refill.</summary>
        public void Drive(float tank, bool burning, bool waiting)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float before = this.tank;
            this.tank = Mathf.Clamp01(tank);
            this.burning = burning;
            this.waiting = waiting;
            // the level chases the tank a moment behind, as a poured drink settles
            level = Mathf.Lerp(level, this.tank, 1f - Mathf.Exp(-dt * (this.tank > level ? 6f : 14f)));
            bool filling = this.tank > before + 1e-5f && this.tank < 0.999f && !burning;
            pour = Mathf.MoveTowards(pour, filling ? 1f : 0f, dt * (filling ? 6f : 2.5f));

            // surface springs: a slow tip across (a glass's slosh is about a second and a half) and a quicker bob
            float churn = burning ? (Mathf.PerlinNoise(Time.unscaledTime * 8f, 3.1f) - 0.5f) * 14f : 0f;
            tipSpeed += (-26f * tip - 1.6f * tipSpeed + accel.x * 0.9f + churn) * dt;
            tip = Mathf.Clamp(tip + tipSpeed * dt, -1f, 1f);
            bobSpeed += (-70f * bob - 5f * bobSpeed - accel.y * 0.6f) * dt;
            bob = Mathf.Clamp(bob + bobSpeed * dt, -1f, 1f);
            ripple = Mathf.MoveTowards(ripple, burning ? 1f : Mathf.Max(0.15f, pour * 0.6f), dt * 3f);
            MarkDirtyRepaint();
        }

        /// <summary>Per frame: the car's velocity in its own frame (x right, y forward, m/s).</summary>
        public void Feel(Vector2 localVelocity)
        {
            float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-3f);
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
        public void Flash() => flashAt = Time.unscaledTime;

        void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width < 12f || r.height < 40f) return;
            var painter = context.painter2D;
            float now = Time.unscaledTime;
            float flash = Mathf.Clamp01(1f - (now - flashAt) / 0.4f);

            // the glass: a tall cup, slightly narrower at the foot
            float top = r.yMin + Lip, bottom = r.yMax - 1f;
            float leftTop = r.xMin + 1f, rightTop = r.xMax - 1f;
            float taper = r.width * 0.08f;
            Cup(painter, leftTop, rightTop, top, bottom, taper, Foot);
            painter.fillColor = GlassFill;
            painter.Fill();

            // inside it
            float inL = leftTop + Wall, inR = rightTop - Wall, inTop = top + 2f, inBottom = bottom - Wall;
            float inner = inBottom - inTop;
            if (level > 0.003f)
            {
                var tint = waiting ? Out : Nitro;
                var body = Color.Lerp(waiting ? Out * 0.7f : Deep, tint, 0.55f);
                body.a = 1f;
                float surface = inBottom - inner * level + bob * 3f;
                // tipped and rippled; flat against the bottom when nearly empty
                float full = Mathf.Clamp01(level * 6f);
                float tipPx = tip * (inR - inL) * 0.35f * full;
                float rippleAmp = (0.6f + 2.2f * ripple) * full;
                Surface(painter, inL, inR, inBottom, surface, tipPx, rippleAmp, now, taper, inTop, inBottom);
                painter.fillColor = body;
                painter.Fill();
                // the lit half toward the light (right), for depth
                Surface(painter, Mathf.Lerp(inL, inR, 0.55f), inR, inBottom, surface, tipPx, rippleAmp, now, taper, inTop, inBottom, 0.55f);
                painter.fillColor = Color.Lerp(tint, White, 0.15f + 0.45f * flash);
                painter.Fill();
                // a head of foam on the surface, thicker while boiling or poured into
                float head = 2f + 4f * ripple;
                FoamBand(painter, inL, inR, surface, tipPx, rippleAmp, now, head, taper, inTop, inBottom);
                var foam = Foam;
                foam.a = waiting ? 0.35f : 0.55f + 0.35f * ripple;
                painter.fillColor = foam;
                painter.Fill();

                // bubbles from the bottom to the surface: a slow fizz, a boil while burning, a cloud under the pour
                float pace = 1f + 3f * ripple;
                for (int i = 0; i < BubbleX.Length; i++)
                {
                    float u = Mathf.Repeat(BubbleSeed[i] + now * BubblePace[i] * pace, 1f);
                    float x = Mathf.Lerp(inL + 2f, inR - 2f, BubbleX[i]) + Mathf.Sin(now * 3f + i) * 1.2f;
                    float floor = inBottom - 2f;
                    float ceiling = SurfaceAt(x, inL, inR, surface, tipPx, rippleAmp, now) + 2f;
                    if (ceiling >= floor) continue;
                    float y = Mathf.Lerp(floor, ceiling, u);
                    float a = (0.3f + 0.45f * ripple) * Mathf.Sin(u * Mathf.PI) * (waiting ? 0.4f : 1f);
                    Dot(painter, new Vector2(x, y), 0.9f + 1.1f * ripple * (i % 2), new Color(1f, 1f, 1f, a));
                }
            }

            // being poured into, with nothing drawn above: bubbles driven down from the middle of the surface, and drops
            // jumping off it
            if (pour > 0.01f && level > 0.003f)
            {
                float mid = (inL + inR) * 0.5f;
                float surfaceY = SurfaceAt(mid, inL, inR, inBottom - inner * level + bob * 3f, tip * (inR - inL) * 0.35f * Mathf.Clamp01(level * 6f), 1f, now);
                float depth = Mathf.Min(inBottom - 3f - surfaceY, inner * 0.45f);
                for (int k = 0; k < 6; k++)
                {
                    float t = Mathf.Repeat(now * (1.7f + 0.23f * k) + k * 0.37f, 1f);
                    float down = 1f - (1f - t) * (1f - t);
                    float side = (k % 2 == 0 ? -1f : 1f) * (0.5f + 0.35f * k / 6f);
                    var at = new Vector2(mid + side * (1f + 5f * t), surfaceY + 2f + depth * down);
                    Dot(painter, at, 0.8f + 0.5f * (1f - t), new Color(1f, 1f, 1f, 0.55f * pour * (1f - t)));
                }
                for (int k = 0; k < 3; k++)
                {
                    float t = Mathf.Repeat(now * 2.6f + k / 3f, 1f);
                    Dot(painter, new Vector2(mid + (k - 1) * (2f + 4f * t), surfaceY - 3.5f * Mathf.Sin(t * Mathf.PI)), 1f, new Color(1f, 1f, 1f, 0.6f * pour * (1f - t)));
                }
            }

            // measuring marks, the glass's edge and a shine down its left side
            painter.lineWidth = 1f;
            painter.strokeColor = Tick;
            for (int i = 1; i <= 3; i++)
            {
                float y = inBottom - inner * i / 4f;
                float x = WallAt(y, inR, -taper, inTop, inBottom);
                painter.BeginPath();
                painter.MoveTo(new Vector2(x - 5f, y));
                painter.LineTo(new Vector2(x - 1f, y));
                painter.Stroke();
            }
            Cup(painter, leftTop, rightTop, top, bottom, taper, Foot);
            painter.lineWidth = 1.5f + 1.5f * flash;
            painter.strokeColor = Color.Lerp(GlassEdge, White, flash);
            painter.Stroke();
            painter.lineWidth = 1.5f;
            painter.strokeColor = Shine;
            painter.BeginPath();
            painter.MoveTo(new Vector2(leftTop + Wall + 2f, top + 6f));
            painter.LineTo(new Vector2(leftTop + Wall + 2f + taper * 0.6f, bottom - Foot - 6f));
            painter.Stroke();
        }

        // the cup's outline: straight sides tapering in to a rounded foot, open at the top
        static void Cup(Painter2D painter, float left, float right, float top, float bottom, float taper, float foot)
        {
            painter.BeginPath();
            painter.MoveTo(new Vector2(left, top));
            painter.LineTo(new Vector2(left + taper, bottom - foot));
            painter.ArcTo(new Vector2(left + taper, bottom), new Vector2(left + taper + foot, bottom), foot);
            painter.LineTo(new Vector2(right - taper - foot, bottom));
            painter.ArcTo(new Vector2(right - taper, bottom), new Vector2(right - taper, bottom - foot), foot);
            painter.LineTo(new Vector2(right, top));
            painter.ClosePath();
        }

        // where the inside wall is at a height (it tapers in toward the foot); side -taper for the right wall
        static float WallAt(float y, float x, float taper, float inTop, float inBottom) =>
            x + taper * Mathf.InverseLerp(inTop, inBottom, y);

        float SurfaceAt(float x, float inL, float inR, float surface, float tipPx, float ripple, float now)
        {
            float u = Mathf.InverseLerp(inL, inR, x);
            // where it is poured in, the middle is pushed down and rings run out to the walls
            float c = (u - 0.5f) * 2f;
            float churn = pour * (1.6f * Mathf.Exp(-c * c * 9f) + 0.9f * Mathf.Sin(Mathf.Abs(c) * 14f - now * 16f) * Mathf.Exp(-c * c * 2.5f));
            return surface + tipPx * (u - 0.5f) * 2f + ripple * Mathf.Sin(u * 9f + now * 7f) * 0.6f + ripple * Mathf.Sin(u * 17f - now * 11f) * 0.4f + churn;
        }

        // the liquid from the bottom up to its surface, between two x (from 0 at inL; fromShare to start part way in)
        void Surface(Painter2D painter, float x0, float x1, float inBottom, float surface, float tipPx, float ripple, float now,
            float taper, float inTop, float bottomEdge, float fromShare = 0f)
        {
            const int Steps = 14;
            float inL = fromShare > 0f ? x0 - (x1 - x0) * fromShare / (1f - fromShare) : x0;
            float inR = x1;
            painter.BeginPath();
            float yBottom = inBottom - 1f;
            float leftAtBottom = WallAt(yBottom, x0, fromShare > 0f ? 0f : taper, inTop, bottomEdge);
            float rightAtBottom = WallAt(yBottom, x1, -taper, inTop, bottomEdge);
            painter.MoveTo(new Vector2(leftAtBottom, yBottom));
            painter.LineTo(new Vector2(rightAtBottom, yBottom));
            for (int i = Steps; i >= 0; i--)
            {
                float x = Mathf.Lerp(x0, x1, i / (float)Steps);
                float y = Mathf.Min(SurfaceAt(x, inL, inR, surface, tipPx, ripple, now), yBottom);
                float wallL = WallAt(y, x0, fromShare > 0f ? 0f : taper, inTop, bottomEdge);
                float wallR = WallAt(y, x1, -taper, inTop, bottomEdge);
                painter.LineTo(new Vector2(Mathf.Clamp(x, wallL, wallR), y));
            }
            painter.ClosePath();
        }

        void FoamBand(Painter2D painter, float inL, float inR, float surface, float tipPx, float ripple, float now, float head,
            float taper, float inTop, float inBottom)
        {
            const int Steps = 14;
            painter.BeginPath();
            for (int i = 0; i <= Steps; i++)
            {
                float x = Mathf.Lerp(inL, inR, i / (float)Steps);
                float y = Mathf.Min(SurfaceAt(x, inL, inR, surface, tipPx, ripple, now), inBottom - 1f);
                var p = new Vector2(Mathf.Clamp(x, WallAt(y, inL, taper, inTop, inBottom), WallAt(y, inR, -taper, inTop, inBottom)), y);
                if (i == 0) painter.MoveTo(p); else painter.LineTo(p);
            }
            for (int i = Steps; i >= 0; i--)
            {
                float x = Mathf.Lerp(inL, inR, i / (float)Steps);
                float y = Mathf.Min(SurfaceAt(x, inL, inR, surface, tipPx, ripple, now) + head, inBottom - 1f);
                painter.LineTo(new Vector2(Mathf.Clamp(x, WallAt(y, inL, taper, inTop, inBottom), WallAt(y, inR, -taper, inTop, inBottom)), y));
            }
            painter.ClosePath();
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

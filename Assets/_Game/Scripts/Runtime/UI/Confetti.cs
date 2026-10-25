using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// Confetti over the whole screen: a burst of little paper strips from the top, tumbling and fluttering down in a
    /// few colours (the winner's first among them). Drawn in the UI, nothing in the world.
    /// </summary>
    public sealed class Confetti : VisualElement
    {
        struct Piece
        {
            public Vector2 position, velocity;
            public float angle, spin, flutter, phase, width, height, life;
            public Color color;
        }

        readonly List<Piece> pieces = new();
        float lastTime;

        public Confetti()
        {
            AddToClassList("cp-layer");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public bool IsPlaying => pieces.Count > 0;

        /// <summary>A burst of <paramref name="count"/> strips in <paramref name="colors"/>.</summary>
        public void Burst(IReadOnlyList<Color> colors, int count = 160)
        {
            var box = contentRect;
            float w = box.width > 1f ? box.width : 1920f;
            for (int i = 0; i < count; i++)
            {
                pieces.Add(new Piece
                {
                    position = new Vector2(Random.Range(0f, w), Random.Range(-140f, -10f)),
                    velocity = new Vector2(Random.Range(-90f, 90f), Random.Range(60f, 260f)),
                    angle = Random.Range(0f, 360f),
                    spin = Random.Range(-360f, 360f),
                    flutter = Random.Range(2f, 5f),
                    phase = Random.Range(0f, 6.3f),
                    width = Random.Range(10f, 18f),
                    height = Random.Range(5f, 9f),
                    life = Random.Range(3f, 4.5f),
                    color = colors[i % colors.Count],
                });
            }
            lastTime = Time.unscaledTime;
        }

        public void Stop() => pieces.Clear();

        /// <summary>Every frame: they fall (and are redrawn).</summary>
        public void Tick()
        {
            if (pieces.Count == 0) return;
            float dt = Mathf.Min(0.05f, Time.unscaledTime - lastTime);
            lastTime = Time.unscaledTime;
            float floor = contentRect.height > 1f ? contentRect.height + 40f : 1200f;
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var p = pieces[i];
                p.life -= dt;
                p.velocity.y = Mathf.Min(p.velocity.y + 220f * dt, 300f); // falls, held back by the air
                p.velocity.x *= 1f - 0.8f * dt;
                p.position += (p.velocity + new Vector2(Mathf.Sin(Time.unscaledTime * p.flutter + p.phase) * 60f, 0f)) * dt;
                p.angle += p.spin * dt;
                if (p.life <= 0f || p.position.y > floor) pieces.RemoveAt(i);
                else pieces[i] = p;
            }
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            foreach (var p in pieces)
            {
                // Seen edge-on now and then as it turns: its height swings with the flutter.
                float h = p.height * Mathf.Abs(Mathf.Cos(Time.unscaledTime * p.flutter * 1.3f + p.phase));
                float a = p.angle * Mathf.Deg2Rad;
                Vector2 x = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (p.width * 0.5f);
                Vector2 y = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * (Mathf.Max(1f, h) * 0.5f);
                var color = p.color;
                color.a = Mathf.Clamp01(p.life / 0.6f);
                painter.fillColor = color;
                painter.BeginPath();
                painter.MoveTo(p.position - x - y);
                painter.LineTo(p.position + x - y);
                painter.LineTo(p.position + x + y);
                painter.LineTo(p.position - x + y);
                painter.ClosePath();
                painter.Fill();
            }
        }
    }
}

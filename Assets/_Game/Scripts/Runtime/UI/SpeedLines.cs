using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// Boosting, felt at the corners of the eye: a few faint streaks slip past along the left and right edges of the
    /// screen, each its own length, speed and pause, so they never read as a pattern; the middle, top and bottom stay
    /// clear. More of them, and a touch brighter, the faster the car goes. Eased in and out, drawn in the UI.
    /// </summary>
    public sealed class SpeedLines : VisualElement
    {
        const int Count = 14;
        const float Inner = 0.74f, Outer = 1.12f; // of the half diagonal: where a streak starts and ends
        const float Spread = 0.75f;              // radians either side of the horizontal a streak may lie

        readonly float[] angle = new float[Count], progress = new float[Count], speed = new float[Count],
            width = new float[Count], length = new float[Count], brightness = new float[Count];
        float strength;
        float lastTime;

        public SpeedLines()
        {
            AddToClassList("cp-layer");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            for (int i = 0; i < Count; i++) Respawn(i, Random.Range(-1f, 1f));
        }

        // A new streak; <paramref name="at"/> below 0 is a pause before it shows (a random gap between streaks).
        void Respawn(int i, float at)
        {
            float side = Random.value < 0.5f ? 0f : Mathf.PI;
            angle[i] = side + Random.Range(-Spread, Spread);
            progress[i] = at;
            speed[i] = Random.Range(1.1f, 2.4f);
            width[i] = Random.Range(1f, 2.4f);
            length[i] = Random.Range(0.05f, 0.16f);
            brightness[i] = Random.Range(0.4f, 1f);
        }

        /// <summary>Every frame: <paramref name="target"/> 0 (none) .. 1 (flat out on the boost).</summary>
        public void Tick(float target)
        {
            float dt = Mathf.Min(0.05f, Time.unscaledTime - lastTime);
            lastTime = Time.unscaledTime;
            strength = Mathf.MoveTowards(strength, Mathf.Clamp01(target), dt * (target > strength ? 3f : 2f));
            style.display = strength > 0.01f ? DisplayStyle.Flex : DisplayStyle.None;
            if (strength <= 0.01f) return;
            for (int i = 0; i < Count; i++)
            {
                progress[i] += speed[i] * dt;
                if (progress[i] >= 1f) Respawn(i, -Random.Range(0.1f, 1.2f));
            }
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            var box = contentRect;
            if (box.width < 1f || strength <= 0.01f) return;
            var painter = context.painter2D;
            Vector2 centre = box.center;
            float half = box.size.magnitude * 0.5f;
            painter.lineCap = LineCap.Round;
            int shown = Mathf.RoundToInt(Count * Mathf.Lerp(0.35f, 1f, strength));
            for (int i = 0; i < shown; i++)
            {
                float t = progress[i];
                if (t <= 0f) continue; // pausing
                Vector2 dir = new Vector2(Mathf.Cos(angle[i]), Mathf.Sin(angle[i]));
                // Squashed to the screen's shape, so they reach every edge alike (1: the edge).
                dir = new Vector2(dir.x * box.width, dir.y * box.height) / box.size.magnitude;
                float r0 = Mathf.Lerp(Inner, Outer, t);
                float r1 = r0 + length[i] * (0.7f + 0.5f * strength);
                float alpha = Mathf.Sin(t * Mathf.PI) * 0.16f * brightness[i] * strength;
                painter.strokeColor = new Color(0.92f, 0.95f, 1f, alpha);
                painter.lineWidth = width[i] * Mathf.Lerp(0.7f, 1.2f, t);
                painter.BeginPath();
                painter.MoveTo(centre + dir * (r0 * half));
                painter.LineTo(centre + dir * (r1 * half));
                painter.Stroke();
            }
        }
    }
}

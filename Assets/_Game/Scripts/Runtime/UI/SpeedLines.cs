using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// Boosting, felt: thin white streaks rush out from around the middle of the screen to its edges, more and
    /// brighter the faster the car goes; the middle stays clear. Eased in and out, drawn in the UI.
    /// </summary>
    public sealed class SpeedLines : VisualElement
    {
        const int Count = 46;
        const float Inner = 0.42f, Outer = 1.15f; // of the half diagonal: where a streak starts and ends

        readonly float[] angle = new float[Count], progress = new float[Count], speed = new float[Count], width = new float[Count];
        float strength;
        float lastTime;

        public SpeedLines()
        {
            AddToClassList("cp-layer");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            for (int i = 0; i < Count; i++) Respawn(i, Random.value);
        }

        void Respawn(int i, float at)
        {
            angle[i] = Random.Range(0f, Mathf.PI * 2f);
            progress[i] = at;
            speed[i] = Random.Range(1.4f, 2.6f);
            width[i] = Random.Range(1.5f, 3.5f);
        }

        /// <summary>Every frame: <paramref name="target"/> 0 (none) .. 1 (flat out on the boost).</summary>
        public void Tick(float target)
        {
            float dt = Mathf.Min(0.05f, Time.unscaledTime - lastTime);
            lastTime = Time.unscaledTime;
            strength = Mathf.MoveTowards(strength, Mathf.Clamp01(target), dt * (target > strength ? 4f : 2.5f));
            style.display = strength > 0.01f ? DisplayStyle.Flex : DisplayStyle.None;
            if (strength <= 0.01f) return;
            for (int i = 0; i < Count; i++)
            {
                progress[i] += speed[i] * dt;
                if (progress[i] >= 1f) Respawn(i, 0f);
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
            int shown = Mathf.RoundToInt(Count * Mathf.Lerp(0.4f, 1f, strength));
            for (int i = 0; i < shown; i++)
            {
                float t = progress[i];
                Vector2 dir = new Vector2(Mathf.Cos(angle[i]), Mathf.Sin(angle[i]));
                // Squashed to the screen's shape, so they reach every edge alike (1: the edge).
                dir = new Vector2(dir.x * box.width, dir.y * box.height) / box.size.magnitude;
                float r0 = Mathf.Lerp(Inner, Outer, t);
                float r1 = r0 + Mathf.Lerp(0.04f, 0.18f, t) * (0.6f + strength);
                float alpha = Mathf.Sin(t * Mathf.PI) * 0.32f * strength;
                painter.strokeColor = new Color(1f, 1f, 1f, alpha);
                painter.lineWidth = width[i] * Mathf.Lerp(0.6f, 1.4f, t);
                painter.BeginPath();
                painter.MoveTo(centre + dir * (r0 * half));
                painter.LineTo(centre + dir * (r1 * half));
                painter.Stroke();
            }
        }
    }
}

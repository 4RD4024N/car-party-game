using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>How the broadcast plates move: rows slide in one after another, numbers roll, a colour bar wipes across a plate. Quick and without overshoot.</summary>
    public static class BroadcastMotion
    {
        public const float RowStagger = 0.035f, RowTime = 0.18f;
        public const float WipeCover = 0.1f, WipeClear = 0.12f;

        public static float Out(float t)
        {
            float u = 1f - Mathf.Clamp01(t);
            return 1f - u * u * u;
        }

        public static float InOut(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }

        /// <summary>Slides a row in from the side (negative: from the left), the index-th of a list.</summary>
        public static void SlideIn(VisualElement row, int index, float from = -32f, float delay = 0f)
        {
            float start = Time.unscaledTime + delay + index * RowStagger;
            row.style.opacity = 0f;
            row.style.translate = new Translate(from, 0f);
            row.schedule.Execute(() =>
            {
                float t = Out((Time.unscaledTime - start) / RowTime);
                row.style.opacity = t;
                row.style.translate = new Translate(from * (1f - t), 0f);
            }).Until(() =>
            {
                if (Time.unscaledTime - start < RowTime) return false;
                row.style.opacity = StyleKeyword.Null;
                row.style.translate = StyleKeyword.Null;
                return true;
            });
        }

        /// <summary>Rolls a number from one value to another.</summary>
        public static void Roll(Label label, int from, int to, float delay, float time, Func<int, string> format)
        {
            float start = Time.unscaledTime + delay;
            int shown = from;
            label.text = format(from);
            if (from == to) return;
            label.schedule.Execute(() =>
            {
                int now = Mathf.RoundToInt(Mathf.Lerp(from, to, Out((Time.unscaledTime - start) / time)));
                if (now == shown) return;
                shown = now;
                label.text = format(now);
            }).Until(() => shown == to);
        }

        /// <summary>
        /// A bar of colour that sweeps over a plate from the left and clears off to the right, <paramref name="age"/> s in.
        /// True once the bar covers the plate: show the plate's content from then on (or, wiping out, hide it).
        /// </summary>
        public static bool Wipe(VisualElement bar, float age)
        {
            if (age >= WipeCover + WipeClear || age < 0f)
            {
                bar.style.display = DisplayStyle.None;
                return age >= 0f;
            }
            bar.style.display = DisplayStyle.Flex;
            bool covered = age >= WipeCover;
            float x = covered ? 1f - InOut((age - WipeCover) / WipeClear) : Out(age / WipeCover);
            bar.style.transformOrigin = new TransformOrigin(Length.Percent(covered ? 100f : 0f), Length.Percent(50f));
            bar.style.scale = new Scale(new Vector3(Mathf.Max(0.0001f, x), 1f, 1f));
            return covered;
        }

        public static VisualElement WipeBar()
        {
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.AddToClassList("bc-wipe");
            bar.style.display = DisplayStyle.None;
            return bar;
        }
    }
}

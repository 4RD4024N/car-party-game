using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A mode's colour grade as offsets to the game's own look (<see cref="GameMode.Grade"/>).</summary>
    public struct ScreenGrade
    {
        public float Temperature, Tint, Saturation, Contrast, Exposure, Vignette;
        public Color Filter;

        public static ScreenGrade Neutral => new() { Filter = Color.white };

        /// <summary>Part of the way from <paramref name="a"/> to <paramref name="b"/>.</summary>
        public static ScreenGrade Lerp(ScreenGrade a, ScreenGrade b, float t) => new()
        {
            Temperature = Mathf.Lerp(a.Temperature, b.Temperature, t),
            Tint = Mathf.Lerp(a.Tint, b.Tint, t),
            Saturation = Mathf.Lerp(a.Saturation, b.Saturation, t),
            Contrast = Mathf.Lerp(a.Contrast, b.Contrast, t),
            Exposure = Mathf.Lerp(a.Exposure, b.Exposure, t),
            Vignette = Mathf.Lerp(a.Vignette, b.Vignette, t),
            Filter = Color.Lerp(a.Filter, b.Filter, t),
        };
    }
}

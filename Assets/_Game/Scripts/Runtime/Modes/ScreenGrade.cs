using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A mode's colour grade, as changes to the game's own look (<see cref="GameMode.Grade"/>): white balance
    /// (temperature: below 0 colder, above warmer; tint), saturation and contrast (-100..100, added), exposure (stops,
    /// added), a colour filter (multiplied) and how much darker the corners are.
    /// </summary>
    public struct ScreenGrade
    {
        public float Temperature, Tint, Saturation, Contrast, Exposure, Vignette;
        public Color Filter;

        public static ScreenGrade Neutral => new() { Filter = Color.white };

        /// <summary>Both grades at once (the map's shared look under a mode's own): summed, filters multiplied.</summary>
        public static ScreenGrade Add(ScreenGrade a, ScreenGrade b) => new()
        {
            Temperature = a.Temperature + b.Temperature,
            Tint = a.Tint + b.Tint,
            Saturation = a.Saturation + b.Saturation,
            Contrast = a.Contrast + b.Contrast,
            Exposure = a.Exposure + b.Exposure,
            Vignette = a.Vignette + b.Vignette,
            Filter = a.Filter * b.Filter,
        };

        /// <summary>Part of the way from <paramref name="a"/> to <paramref name="b"/> (eases one mode's look into the next).</summary>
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

namespace CarParty.Modes.Hud
{
    /// <summary>
    /// The local player's plate (zone G): one big value, a line under it, an arrow when the place just changed, and
    /// a hint that only shows when it helps (stuck, wrong way). Filled on every machine by
    /// <see cref="GameMode.HudPersonal"/>; the HUD clears it before asking.
    /// </summary>
    public sealed class HudPersonal
    {
        /// <summary>The big value ("4/8", "100", "5 LEFT").</summary>
        public HudText Main;
        public HudText Sub;
        /// <summary>+1 just moved up a place, -1 down, 0 neither (a short ▲/▼).</summary>
        public int Trend;
        /// <summary>A contextual hint, with input action placeholders ("{Reset}: back on track"); empty: none.</summary>
        public HudText Hint;
        /// <summary>The local player is through (over the line, out of the maze): the plate turns green.</summary>
        public bool Done;

        public void Clear()
        {
            Main = default;
            Sub = default;
            Trend = 0;
            Hint = default;
            Done = false;
        }
    }
}

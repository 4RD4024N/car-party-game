namespace CarParty.Modes.Hud
{
    /// <summary>The local player's plate: one big value, a line under it, a place-change arrow and a hint shown only when it helps</summary>
    public sealed class HudPersonal
    {
        public HudText Main;
        public HudText Sub;
        /// <summary>+1 just moved up a place, -1 down, 0 neither (a short ▲/▼).</summary>
        public int Trend;
        /// <summary>A contextual hint, with input action placeholders ("{Reset}: back on track"); empty: none.</summary>
        public HudText Hint;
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

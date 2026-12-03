using UnityEngine;

namespace CarParty.Modes.Hud
{
    /// <summary>Something to drive to or away from, pinned to the screen edge with its distance while off screen</summary>
    public struct HudArrow
    {
        public HudIcon Icon;
        public Vector3 Position;
        /// <summary>-1: neutral; 0 red, 1 blue (the flags, the kings).</summary>
        public int Team;
        public bool Primary;
        /// <summary>Shown on screen too, as a marker over the spot (not only at the edge).</summary>
        public bool OnScreen;
    }
}

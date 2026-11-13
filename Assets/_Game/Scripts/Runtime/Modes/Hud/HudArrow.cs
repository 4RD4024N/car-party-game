using UnityEngine;

namespace CarParty.Modes.Hud
{
    /// <summary>
    /// Something to drive to or away from (the next gate, the ball, a flag): pinned to the screen's edge with its
    /// distance while it is off screen. The HUD works out where on the edge and how far.
    /// </summary>
    public struct HudArrow
    {
        public HudIcon Icon;
        public Vector3 Position;
        /// <summary>-1: neutral; 0 red, 1 blue (the flags, the kings).</summary>
        public int Team;
        /// <summary>The one that matters now: yellow and bigger.</summary>
        public bool Primary;
        /// <summary>Shown on screen too, as a marker over the spot (not only at the edge).</summary>
        public bool OnScreen;
    }
}

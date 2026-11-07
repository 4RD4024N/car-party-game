using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The abandoned airfield's course (docs/MapPlan.md 3.6 #4), shared by the drift mode and the editor's builder of
    /// Map_Drift_Airfield: the widest course of the mode. Driven clockwise from the north-west: the long runway east,
    /// a big sweeper back onto the taxiway, a figure-8 round the control tower (the line crosses itself at right angles
    /// at (30, -22): the road is one surface there and the barriers stop for it), a tight hairpin through the open
    /// hangar (two lanes 26 m apart, turning inside its 50 m width), the long way home west under it all, and the second
    /// sweeper back to the runway.
    /// <para>
    /// The radii are set so the mode's five drift zones (the tightest bends, at least 60 m apart) land on the hangar's
    /// hairpin, the 8's two far bends and one bend at each runway end; the 44 m sweepers stay under the mode's 25 degrees.
    /// </para>
    /// </summary>
    public static class DriftAirCourse
    {
        public const string SceneName = "Map_Drift_Airfield";
        public const float Width = 20f;

        /// <summary>Where the line crosses itself (the map's own x, z).</summary>
        public static readonly Vector2 Crossing = new(30f, -22f);

        public static readonly DriftCourse Course = new(SceneName, Width, 260f, 10f, 1.5f, false, new Vector3[]
        {
            new(-280f, 170f, 44f), new(280f, 170f, 44f), new(280f, 40f, 34f), new(92f, 40f, 40f), new(-33f, -85f, 40f),
            new(-170f, -85f, 30f), new(-170f, 40f, 30f), new(-32f, 40f, 40f), new(108f, -100f, 40f), new(174f, -100f, 11.7f),
            new(174f, -126f, 11.7f), new(-280f, -126f, 34f),
        });
    }
}

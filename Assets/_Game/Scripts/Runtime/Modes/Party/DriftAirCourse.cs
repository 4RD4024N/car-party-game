using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Airfield course (docs/MapPlan.md 3.6 #4), shared by the drift mode and the Map_Drift_Airfield builder.
    /// Radii put the five drift zones (tightest bends, 60 m apart) on the hangar hairpin, the 8's far bends and the runway
    /// ends; the 44 m sweepers stay under the mode's 25 degrees.
    /// </summary>
    public static class DriftAirCourse
    {
        public const string SceneName = "Map_Drift_Airfield";
        public const float Width = 20f;

        // the figure-8 crossing: one road surface, barriers stop for it
        public static readonly Vector2 Crossing = new(30f, -22f);

        public static readonly DriftCourse Course = new(SceneName, Width, 260f, 10f, 1.5f, false, new Vector3[]
        {
            new(-280f, 170f, 44f), new(280f, 170f, 44f), new(280f, 40f, 34f), new(92f, 40f, 40f), new(-33f, -85f, 40f),
            new(-170f, -85f, 30f), new(-170f, 40f, 30f), new(-32f, 40f, 40f), new(108f, -100f, 40f), new(174f, -100f, 11.7f),
            new(174f, -126f, 11.7f), new(-280f, -126f, 34f),
        });
    }
}

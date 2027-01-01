using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Kaykay Parkı's numbers, those ArtSource/Maps/_build/PartyDerby.py draws it by (its ground: ArtSource/Maps/PartyPlans/derby_skate.ground.json).</summary>
    static class DerbySkateLayout
    {
        public const float HalfX = 78.0f, HalfZ = 54.0f, Chamfer = 16.0f, BigBowlDepth = 3.0f;
        public static readonly Vector2[] Spawns = { new(-30f, 40f), new(30f, -40f), new(-60f, 20f), new(60f, -20f), new(0f, 40f), new(0f, -40f), new(-45f, 30f), new(45f, -30f), new(-66f, -2f), new(66f, 2f), new(-16f, 45f), new(16f, -45f) };

        // Capsules no car is put back into: end a (x, z), end b (x, z), radius.
        public static readonly (Vector2 a, Vector2 b, float radius)[] KeepOut =
        {
            (new Vector2(-32.93f, 30.73f), new Vector2(-27.07f, 25.27f), 2.60f),
            (new Vector2(-46.37f, 38.31f), new Vector2(-53.63f, 41.69f), 2.60f),
            (new Vector2(-52.96f, 13.86f), new Vector2(-55.04f, 6.14f), 2.60f),
            (new Vector2(-2.00f, 47.00f), new Vector2(-10.00f, 47.00f), 2.60f),
            (new Vector2(27.07f, -25.27f), new Vector2(32.93f, -30.73f), 2.60f),
            (new Vector2(53.63f, -41.69f), new Vector2(46.37f, -38.31f), 2.60f),
            (new Vector2(55.04f, -6.14f), new Vector2(52.96f, -13.86f), 2.60f),
            (new Vector2(10.00f, -47.00f), new Vector2(2.00f, -47.00f), 2.60f),
            (new Vector2(-38.00f, 18.40f), new Vector2(-38.00f, 18.40f), 4.50f),
            (new Vector2(-68.00f, 34.00f), new Vector2(-68.00f, 34.00f), 4.50f),
            (new Vector2(-36.00f, 46.00f), new Vector2(-36.00f, 46.00f), 4.50f),
            (new Vector2(-68.00f, 6.00f), new Vector2(-68.00f, 6.00f), 4.50f),
            (new Vector2(38.00f, -18.40f), new Vector2(38.00f, -18.40f), 4.50f),
            (new Vector2(68.00f, -34.00f), new Vector2(68.00f, -34.00f), 4.50f),
            (new Vector2(36.00f, -46.00f), new Vector2(36.00f, -46.00f), 4.50f),
            (new Vector2(68.00f, -6.00f), new Vector2(68.00f, -6.00f), 4.50f),
            (new Vector2(30.05f, 26.80f), new Vector2(39.23f, 9.04f), 6.65f),
            (new Vector2(-39.23f, -9.04f), new Vector2(-30.05f, -26.80f), 6.65f),
        };
    }
}

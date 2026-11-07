// Written by ArtSource/Maps/_build/TrafficIstLayout.py (seed 1). Do not edit by hand.
namespace CarParty.Modes
{
    public static partial class TrafficIstLayout
    {
        /// <summary>Lattice lines, the ghost ring on the ground's edge included.</summary>
        public const int Lines = 9;
        public const float Border = 232.0f;
        public const int AvenueColumn = 4;

        // [j * Lines + i], metres from the city's centre.
        static readonly float[] LatticeX =
        {
            -232.00f, -207.95f, -141.46f, -69.97f, 7.00f, 62.84f, 133.57f, 206.04f, 232.00f,
            -232.00f, -207.95f, -141.46f, -69.97f, 7.00f, 62.84f, 133.57f, 206.04f, 232.00f,
            -232.00f, -211.22f, -148.28f, -73.60f, 5.01f, 69.85f, 137.92f, 208.40f, 232.00f,
            -232.00f, -215.00f, -149.03f, -73.30f, 0.33f, 75.67f, 142.08f, 214.58f, 232.00f,
            -232.00f, -210.97f, -140.68f, -66.84f, -4.52f, 80.05f, 149.46f, 212.63f, 232.00f,
            -232.00f, -205.00f, -130.52f, -65.57f, -6.95f, 73.10f, 138.12f, 206.02f, 232.00f,
            -232.00f, -205.00f, -137.32f, -70.03f, -5.65f, 67.23f, 129.87f, 205.00f, 232.00f,
            -232.00f, -206.98f, -144.62f, -72.32f, -1.32f, 62.86f, 136.58f, 205.00f, 232.00f,
            -232.00f, -206.98f, -144.62f, -72.32f, -1.32f, 62.86f, 136.58f, 205.00f, 232.00f,
        };
        static readonly float[] LatticeZ =
        {
            -232.00f, -232.00f, -232.00f, -232.00f, -232.00f, -232.00f, -232.00f, -232.00f, -232.00f,
            -205.18f, -205.18f, -202.77f, -202.04f, -203.55f, -206.16f, -207.89f, -207.43f, -207.43f,
            -135.84f, -135.84f, -131.45f, -126.55f, -134.38f, -146.17f, -144.95f, -132.29f, -132.29f,
            -67.38f, -67.38f, -66.04f, -54.24f, -59.59f, -65.63f, -70.79f, -63.20f, -63.20f,
            -6.83f, -6.83f, 1.77f, 11.92f, 9.43f, 3.14f, 0.99f, 1.73f, 1.73f,
            65.41f, 65.41f, 71.84f, 82.15f, 86.57f, 71.28f, 72.19f, 68.98f, 68.98f,
            134.49f, 134.49f, 144.19f, 147.14f, 155.54f, 145.37f, 135.67f, 142.37f, 142.37f,
            215.55f, 215.55f, 210.00f, 212.62f, 216.00f, 216.00f, 210.45f, 210.00f, 210.00f,
            232.00f, 232.00f, 232.00f, 232.00f, 232.00f, 232.00f, 232.00f, 232.00f, 232.00f,
        };
        static readonly float[] LatticeY =
        {
            1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f,
            1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f,
            6.22f, 6.22f, 6.11f, 3.44f, 4.60f, 7.00f, 7.00f, 4.43f, 4.43f,
            12.30f, 12.30f, 10.22f, 9.05f, 10.39f, 9.00f, 9.00f, 9.24f, 9.24f,
            17.83f, 17.83f, 14.90f, 14.19f, 16.54f, 15.00f, 15.00f, 14.10f, 14.10f,
            22.96f, 22.96f, 20.42f, 20.87f, 22.40f, 23.95f, 21.32f, 19.82f, 19.82f,
            25.74f, 25.74f, 25.57f, 27.30f, 27.40f, 30.00f, 30.50f, 25.86f, 25.86f,
            27.79f, 27.79f, 28.44f, 30.55f, 29.90f, 30.00f, 30.50f, 29.78f, 29.78f,
            27.79f, 27.79f, 28.44f, 30.55f, 29.90f, 30.00f, 30.50f, 29.78f, 29.78f,
        };

        static readonly (int i, int j)[] MissingAlongX = { (1, 5), (2, 3), (3, 6), (5, 3), (5, 5), (6, 2) };
        static readonly (int i, int j)[] MissingAlongZ = { (2, 1), (2, 5), (3, 3), (5, 4), (6, 2), (6, 5) };

        // By the cell's south-west node (i - 1, j - 1), the sea's row first: B houses, M square, S station, C mosque.
        static readonly string[] CellPlan =
        {
            "BBBBBB",
            "BMBBSB",
            "BBBBBB",
            "BBBBMB",
            "BMBBBB",
            "BBBBCB",
        };
    }
}

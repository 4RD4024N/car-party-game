namespace CarParty.CombatGen
{
    /// <summary>
    /// Every stage draws from its own random stream (the map's seed mixed with the stage's name), so changing or adding a
    /// stage never shifts what the others make. Never UnityEngine.Random: every machine builds the same map.
    /// </summary>
    public static class CombatSeed
    {
        public static int For(int seed, string stage)
        {
            unchecked
            {
                int hash = (int)2166136261;
                foreach (char c in stage) hash = (hash ^ c) * 16777619;
                return seed * 486187739 ^ hash;
            }
        }

        public static System.Random Random(int seed, string stage) => new(For(seed, stage));

        public static float Range(this System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);
    }
}

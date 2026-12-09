namespace CarParty.CombatGen
{
    /// <summary>Each stage draws from its own random stream (seed mixed with stage name), so adding a stage shifts nothing; never UnityEngine.Random.</summary>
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

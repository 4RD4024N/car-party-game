using System;
using System.Threading.Tasks;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Runs a loop's rows on every core. The result must not depend on the order: a row writes only its own cells and reads nothing
    /// another row writes. No Unity objects inside (Mathf, PerlinNoise and the vector types are fine).
    /// </summary>
    public static class Rows
    {
        public static void Each(int from, int to, Action<int> row) => Parallel.For(from, to, row);

        public static void Each(int count, Action<int> row) => Parallel.For(0, count, row);

        /// <summary>0..count in stretches, for loops that set something up per stretch.</summary>
        public static void Bands(int count, Action<int, int> band)
        {
            // more stretches than cores: some hold far more work than others
            int bands = Math.Min(count, Environment.ProcessorCount * 4);
            Parallel.For(0, bands, b => band((int)((long)count * b / bands), (int)((long)count * (b + 1) / bands)));
        }
    }
}

namespace CarParty.Cars
{
    /// <summary>The value a sorted array would have at a place, without sorting it (quickselect); the array is left shuffled.</summary>
    public static class OrderStat
    {
        public static float At(float[] values, int place)
        {
            int lo = 0, hi = values.Length - 1;
            while (lo < hi)
            {
                float pivot = values[lo + (hi - lo) / 2];
                int i = lo, j = hi;
                while (i <= j)
                {
                    while (values[i] < pivot) i++;
                    while (values[j] > pivot) j--;
                    if (i > j) break;
                    (values[i], values[j]) = (values[j], values[i]);
                    i++;
                    j--;
                }
                if (place <= j) hi = j;
                else if (place >= i) lo = i;
                else break;
            }
            return values[place];
        }
    }
}

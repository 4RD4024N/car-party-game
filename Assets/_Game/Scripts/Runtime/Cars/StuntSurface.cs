using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Marks a stunt track's surface (loops, wall rides, half-pipes, banked turns): a car on it is pulled toward it
    /// instead of straight down, so it rides walls and loops at speed (see <see cref="CarController"/>).
    /// </summary>
    public class StuntSurface : MonoBehaviour
    {
        /// <summary>How many are enabled: the cars skip their probe while there are none.</summary>
        public static int Count { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCount() => Count = 0;

        void OnEnable() => Count++;
        void OnDisable() => Count--;
    }
}

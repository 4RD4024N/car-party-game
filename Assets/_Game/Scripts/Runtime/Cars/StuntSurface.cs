using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Marks stunt track surfaces (loops, wall rides): a car on it is pulled toward it instead of down (see <see cref="CarController"/>).</summary>
    public class StuntSurface : MonoBehaviour
    {
        // cars skip their probe while none are enabled
        public static int Count { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCount() => Count = 0;

        void OnEnable() => Count++;
        void OnDisable() => Count--;
    }
}

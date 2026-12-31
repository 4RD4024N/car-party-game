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

        /// <summary>The contact is stunt road under the car's floor (on its wheels, whichever way up): not a rail, nor road under its roof or side.</summary>
        public static bool IsUnder(Transform car, Collider touched, Vector3 normal) =>
            Count > 0 && touched && Vector3.Dot(normal, car.up) > 0.7f && touched.GetComponentInParent<StuntSurface>();

        void OnEnable() => Count++;
        void OnDisable() => Count--;
    }
}

using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// A loose thing on the track (a cone, a tyre): a physics body that starts asleep where it was placed and can be put
    /// back there (the game's set-up does that at every round's countdown).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class TrackLooseProp : MonoBehaviour
    {
        [SerializeField] Vector3 homePosition;
        [SerializeField] Quaternion homeRotation = Quaternion.identity;

        public void SetHome(Vector3 localPosition, Quaternion localRotation)
        {
            homePosition = localPosition;
            homeRotation = localRotation;
        }

        void Awake()
        {
            if (TryGetComponent(out Rigidbody body)) MakeSwept(body);
        }

        /// <summary>
        /// A 3 kg cone checked once a physics step is met by a car at 40 m/s most of a metre deep: it is dug out of the
        /// hull a little at a time, the two shudder and the cone pops out somewhere else. Swept, it meets the bumper's
        /// face and flies off it; interpolated, it moves as smoothly as the car does between physics steps. Set here
        /// too, so tracks generated before this keep up without being built again.
        /// </summary>
        public static void MakeSwept(Rigidbody body)
        {
            if (!body || body.isKinematic) return;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        void Start()
        {
            if (TryGetComponent(out Rigidbody body)) body.Sleep();
        }

        /// <summary>Back where it was placed, still and asleep.</summary>
        public void ResetToHome()
        {
            transform.SetLocalPositionAndRotation(homePosition, homeRotation);
            if (!TryGetComponent(out Rigidbody body)) return;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.Sleep();
        }
    }
}

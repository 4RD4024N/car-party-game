using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>A loose cone or tyre: a physics body that starts asleep and can be put back at its home pose.</summary>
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
        /// Continuous detection: a discrete 3 kg cone met by a 40 m/s car lands a metre deep in the hull and pops out
        /// elsewhere. Also set in Awake so older generated tracks pick it up.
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

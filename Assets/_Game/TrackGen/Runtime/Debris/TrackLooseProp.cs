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

using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A kinematic obstacle turning about the vertical through its origin (an arena's sweeper, ROT_&lt;deg/s&gt;_ in the
    /// model). Its angle comes from the server's clock, so it stands the same on every machine without being synced,
    /// and it moves through its Rigidbody so it shoves the cars it sweeps.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Rotator : MonoBehaviour
    {
        [SerializeField] float degreesPerSecond = 35f;

        Rigidbody body;
        Quaternion rest;

        public float DegreesPerSecond
        {
            get => degreesPerSecond;
            set => degreesPerSecond = value;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            Fx.SurfaceLibrary.AttachToObject(gameObject); // its surfaces turn with it
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            rest = transform.rotation;
        }

        void FixedUpdate()
        {
            var network = NetworkManager.Singleton;
            double time = network && network.IsListening ? network.ServerTime.FixedTime : Time.fixedTimeAsDouble;
            float angle = (float)(time * degreesPerSecond % 360.0);
            body.MoveRotation(Quaternion.AngleAxis(angle, Vector3.up) * rest);
        }
    }
}

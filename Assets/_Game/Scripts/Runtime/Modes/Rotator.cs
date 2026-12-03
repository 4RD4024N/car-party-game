using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A kinematic obstacle turning about the vertical through its origin (ROT_&lt;deg/s&gt;_ in the model name), angle taken from the server clock.</summary>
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
            Fx.SurfaceLibrary.AttachToObject(gameObject);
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

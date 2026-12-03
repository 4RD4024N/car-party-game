using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Swim ring sliding rail to rail across the Aquapark road; position from the server clock like <see cref="Rotator"/>, moved through its Rigidbody so it shoves cars</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class StuntAquaBumper : MonoBehaviour
    {
        Rigidbody body;
        Vector3 middle, across;
        float reach, rate, phase;

        public void Configure(Vector3 centre, Vector3 sideways, float amplitude, float radiansPerSecond, float startPhase)
        {
            middle = centre;
            across = sideways;
            reach = amplitude;
            rate = radiansPerSecond;
            phase = startPhase;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            Fx.SurfaceLibrary.AttachToObject(gameObject);
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        void FixedUpdate()
        {
            var network = NetworkManager.Singleton;
            double time = network && network.IsListening ? network.ServerTime.FixedTime : Time.fixedTimeAsDouble;
            body.MovePosition(middle + across * (reach * Mathf.Sin((float)(time * rate % (2.0 * Mathf.PI)) + phase)));
        }
    }
}

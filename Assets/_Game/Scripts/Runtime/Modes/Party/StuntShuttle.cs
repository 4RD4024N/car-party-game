using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Kinematic block sliding to and fro across a stunt road, timed on the server clock and moved through its Rigidbody so it shoves cars (like <see cref="StuntClockSwing"/>).</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class StuntShuttle : MonoBehaviour
    {
        Rigidbody body;
        Vector3 rest, axis = Vector3.right;
        float reach = 3.5f, period = 3.2f, phase;

        /// <summary>Slides reach metres each way along across, a round trip every seconds, phase (0..1) of one out of step.</summary>
        public void Configure(Vector3 across, float reach, float seconds, float phase)
        {
            axis = across.normalized;
            this.reach = reach;
            period = Mathf.Max(0.5f, seconds);
            this.phase = phase;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            Fx.SurfaceLibrary.AttachToObject(gameObject);
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            rest = transform.position;
        }

        void FixedUpdate()
        {
            double turns = StuntClockDriver.Now / period + phase;
            // lingers at each rail a moment, quick across the middle
            float s = Mathf.Sin((float)(turns % 1.0) * 2f * Mathf.PI);
            float wave = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.6f);
            body.MovePosition(rest + axis * (reach * wave));
        }
    }
}

using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A pendulum on Saat Kulesi's road: a kinematic body swinging about its pivot from the server's clock, so it stands
    /// alike on every machine without being synced, moved through its Rigidbody so it shoves the cars it hits (as
    /// <see cref="Rotator"/> does for a sweeper).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class StuntClockSwing : MonoBehaviour
    {
        Rigidbody body;
        Quaternion rest;
        Vector3 axis = Vector3.forward;
        float amplitude = 24f, period = 4f, phase;

        /// <summary>Swings ±<paramref name="degrees"/> about <paramref name="around"/> (world), once in <paramref name="seconds"/>.</summary>
        public void Configure(Vector3 around, float degrees, float seconds, float phaseDegrees)
        {
            axis = around;
            amplitude = degrees;
            period = Mathf.Max(0.5f, seconds);
            phase = phaseDegrees;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            Fx.SurfaceLibrary.AttachToObject(gameObject); // its surfaces swing with it
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            rest = transform.rotation;
        }

        void FixedUpdate()
        {
            double turns = StuntClockDriver.Now / period + phase / 360.0;
            float wave = Mathf.Sin((float)(turns % 1.0) * 2f * Mathf.PI);
            body.MoveRotation(Quaternion.AngleAxis(amplitude * wave, axis) * rest);
        }
    }
}

using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// A brake caliper riding on a wheel node ("caliper...", added by RealCarPostprocessor, see ArtSource/RealCars/ARABA_MODELI_TEKNIK.md).
    /// Takes the wheel's frame without the spin (axle = node X, body up), after everything else moved the wheel.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class WheelFixedPart : MonoBehaviour
    {
        Transform wheel, body;
        Quaternion rest;

        void Awake()
        {
            wheel = transform.parent;
            body = wheel ? wheel.parent : null;
            if (!wheel || !body)
            {
                enabled = false;
                return;
            }
            rest = Quaternion.Inverse(Frame()) * transform.rotation;
        }

        Quaternion Frame()
        {
            Vector3 up = body.up;
            Vector3 forward = Vector3.Cross(wheel.right, up);
            return forward.sqrMagnitude < 1e-6f ? wheel.rotation : Quaternion.LookRotation(forward, up);
        }

        void LateUpdate() => transform.rotation = Frame() * rest;
    }
}

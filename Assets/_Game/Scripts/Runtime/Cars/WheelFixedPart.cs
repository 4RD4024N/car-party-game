using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// A part that rides on a wheel without turning with it: a brake caliper, modelled as a child of the wheel node
    /// named "caliper..." (ArtSource/RealCars/ARABA_MODELI_TEKNIK.md; RealCarPostprocessor puts this on it as the
    /// model imports). Whatever spins the wheel - the car's physics, the street traffic, the intro - turns the wheel
    /// node about its axle. This part keeps the wheel's place (it is its child), follows its steering, and stays
    /// upright with the body: it takes the wheel's frame without the spin, from the axle (the node's X) and the
    /// body's up, after everything else has moved the wheel this frame.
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
            // As modelled the wheel has not spun yet: where this part sits in the wheel's spin-free frame.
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

using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A butterfly circling above a flower, bobbing, its two wings flapping about their hinges. Only looks.</summary>
    public class StuntGardenButterfly : MonoBehaviour
    {
        Vector3 centre;
        float radius, speed, phase;
        Transform left, right;

        public void Configure(Vector3 around, float circle, float angularSpeed, float startPhase, Transform leftWing, Transform rightWing)
        {
            centre = around;
            radius = circle;
            speed = angularSpeed;
            phase = startPhase;
            left = leftWing;
            right = rightWing;
            Fx.SurfaceLibrary.AttachToObject(gameObject); // the wings' surface moves with them
        }

        void Update()
        {
            float a = Time.time * speed + phase;
            Vector3 at = centre + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a * 2.3f) * 2.5f, Mathf.Sin(a) * radius);
            // Going round: its nose along the circle's tangent.
            Vector3 along = new(-Mathf.Sin(a) * Mathf.Sign(speed), 0f, Mathf.Cos(a) * Mathf.Sign(speed));
            transform.SetPositionAndRotation(at, Quaternion.LookRotation(along));
            float flap = 12f + 48f * Mathf.Abs(Mathf.Sin(Time.time * 7f + phase));
            if (left) left.localRotation = Quaternion.Euler(0f, 0f, 180f - flap);
            if (right) right.localRotation = Quaternion.Euler(0f, 0f, flap);
        }
    }
}

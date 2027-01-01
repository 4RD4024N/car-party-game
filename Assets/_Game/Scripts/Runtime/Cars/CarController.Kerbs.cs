using UnityEngine;

namespace CarParty.Cars
{
    public partial class CarController
    {
        // a kerb, step, ledge lip or steep hillside hit at speed: the frictionless hull otherwise slides up the slanted normal (a launch at 30+ m/s)
        // an upright car struck by something static keeps at most kerbMaxLift upward speed (slightly more on steep banks) and no sudden pitch or roll
        void LimitKerbLaunch(Collision collision)
        {
            if (kerbMaxLift <= 0f || collision.contactCount == 0) return;
            if (collision.rigidbody && !collision.rigidbody.isKinematic) return; // loose props move out of the way
            if (collision.collider && collision.collider.GetComponentInParent<StuntSurface>()) return;
            if (Vector3.Dot(transform.up, Vector3.up) < 0.6f) return;

            float bottom = transform.position.y - 0.05f;
            foreach (var wheel in wheels)
                if (wheel.anchor) bottom = Mathf.Min(bottom, wheel.anchor.position.y - restLength - wheelRadius);
            bool kerb = false, slope = false;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                // a flat floor under the car is not a kerb or slope; slanted kerbs (~16°+) and mesh seams are
                if (contact.normal.y > 0.96f) continue;
                // steep hillside / valley bank hit by the hull (not a drivable ramp > 0.82, not a vertical wall < 0.15)
                if (contact.normal.y > 0.15f && contact.normal.y < 0.82f)
                {
                    // a kerb's own bevel is as steep as a bank: flat ground a step up behind it tells them apart
                    if (contact.point.y - bottom <= kerbContactHeight && LevelBehind(contact, bottom)) kerb = true;
                    else slope = true;
                    continue;
                }
                if (contact.point.y - bottom <= kerbContactHeight) kerb = true;
            }
            if (!kerb && !slope) return;

            Vector3 velocity = rb.linearVelocity;
            float liftCap = slope && !kerb ? Mathf.Max(kerbMaxLift, SteadyInAir ? 2.5f : 5.5f) : kerbMaxLift;
            // one kerb, one lift: its later contacts do not each add theirs
            if (kerb && Time.time - kerbLiftedAt > KerbLiftTime) (kerbLiftedAt, kerbLiftFrom) = (Time.time, Mathf.Max(lastVelocity.y, 0f));
            float allowed = (kerb ? kerbLiftFrom : Mathf.Max(lastVelocity.y, 0f)) + liftCap;
            if (velocity.y > allowed)
            {
                velocity.y = allowed;
                if (slope)
                {
                    velocity.x *= 0.96f;
                    velocity.z *= 0.96f;
                }
                rb.linearVelocity = velocity;
            }
            // no flip from it either: keep the yaw, hold pitch and roll rates near what they were
            Vector3 local = transform.InverseTransformDirection(rb.angularVelocity);
            Vector3 before = transform.InverseTransformDirection(lastAngularVelocity);
            local.x = Mathf.Clamp(local.x, -Mathf.Abs(before.x) - 0.5f, Mathf.Abs(before.x) + 0.5f);
            local.z = Mathf.Clamp(local.z, -Mathf.Abs(before.z) - 0.5f, Mathf.Abs(before.z) + 0.5f);
            rb.angularVelocity = transform.TransformDirection(local);
        }

        const float KerbLiftTime = 0.25f;
        float kerbLiftedAt = -10f, kerbLiftFrom;

        // past the slanted face the car touches: drivable and level, no more than a kerb's step above the wheels (a bank goes on climbing)
        bool LevelBehind(ContactPoint contact, float bottom)
        {
            var into = -new Vector3(contact.normal.x, 0f, contact.normal.z);
            if (into.sqrMagnitude < 0.001f) return false;
            Vector3 probe = contact.point + into.normalized;
            probe.y = bottom + kerbStepHeight + 0.3f;
            return Physics.Raycast(probe, Vector3.down, out RaycastHit top, kerbStepHeight + 0.6f, ~0, QueryTriggerInteraction.Ignore)
                && !top.rigidbody && top.normal.y > 0.9f && top.point.y - bottom <= kerbStepHeight;
        }

        // a kerb the body runs into instead of over: low fixed edge, drivable top within kerbStepHeight of the wheel bottoms, room above
        // set up onto it at once keeping the speed the edge took, instead of stopping like at a wall; map kerb ramps cover most
        void StepUpKerb(Collision collision)
        {
            if (kerbStepHeight <= 0f || collision.contactCount == 0 || Time.time - lastStepUp < 0.15f) return;
            if (collision.rigidbody && !collision.rigidbody.isKinematic) return; // loose props move out of the way
            // a stunt road is one smooth sweep: what the body brushes there (bend rail, crest) is never something to lift onto
            if (collision.collider && collision.collider.GetComponentInParent<StuntSurface>()) return;
            if (Vector3.Dot(transform.up, Vector3.up) < 0.8f || GroundedWheelCount < 2) return;
            Vector3 flatVelocity = new(lastVelocity.x, 0f, lastVelocity.z);
            float throttle = Throttle; // none while input is off (a countdown): a held key climbs nothing
            if (flatVelocity.magnitude < 1.5f && Mathf.Abs(throttle) < 0.2f) return;

            float bottom = float.MaxValue;
            foreach (var wheel in wheels)
                if (wheel.anchor) bottom = Mathf.Min(bottom, wheel.anchor.position.y - wheel.suspensionLength - wheelRadius);
            if (bottom == float.MaxValue) return;

            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                Vector3 normal = contact.normal;
                if (normal.y > 0.5f) continue;
                if (contact.point.y - bottom > kerbStepHeight) continue;
                Vector3 into = -new Vector3(normal.x, 0f, normal.z);
                if (into.sqrMagnitude < 0.01f) continue;
                into.Normalize();
                Vector3 drive = flatVelocity.sqrMagnitude > 0.25f ? flatVelocity.normalized : Vector3.ProjectOnPlane(transform.forward * Mathf.Sign(throttle), Vector3.up).normalized;
                if (Vector3.Dot(drive, into) < 0.35f) continue;

                // its top, a little past the edge: drivable, low enough, nothing over it
                Vector3 probe = contact.point + into * 0.3f;
                probe.y = bottom + kerbStepHeight + 0.3f;
                if (!Physics.Raycast(probe, Vector3.down, out RaycastHit top, kerbStepHeight + 0.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (top.rigidbody || top.normal.y < 0.8f) continue;
                float step = top.point.y - bottom;
                if (step < 0.03f || step > kerbStepHeight) continue;
                // a kerb has pavement behind it, same height a car's length in; a rail, low wall or border that is only an edge is not climbed
                Vector3 further = probe + into * 1.2f;
                if (!Physics.Raycast(further, Vector3.down, out RaycastHit beyond, kerbStepHeight + 0.5f, ~0, QueryTriggerInteraction.Ignore)
                    || beyond.rigidbody || beyond.normal.y < 0.8f || Mathf.Abs(beyond.point.y - top.point.y) > 0.1f) continue;
                if (Physics.Raycast(top.point + Vector3.up * 0.05f, Vector3.up, 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue;

                lastStepUp = Time.time;
                rb.position += Vector3.up * (step + 0.03f);
                // the speed the edge took, given back (most of it)
                Vector3 keep = flatVelocity * 0.9f;
                rb.linearVelocity = new Vector3(keep.x, Mathf.Max(rb.linearVelocity.y, 0f), keep.z);
                return;
            }
        }

        float lastStepUp = -10f;
    }
}

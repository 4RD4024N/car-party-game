using UnityEngine;

namespace CarParty.Cameras
{
    /// <summary>Screen shake shared by the cameras: Hit (sharp knock, harder shakes slower), Rumble (long low tremble), Push (shove with one overshoot). The shake setting scales all.</summary>
    public static class CameraShake
    {
        const float HitDecay = 1.6f;      // trauma per second
        const float MaxOffset = 0.75f;    // m at full trauma
        const float MaxPitch = 1.2f;      // degrees at full trauma
        const float MaxRoll = 2.2f;
        const float PushSpring = 70f;     // a stiff spring, little damping left: one overshoot
        const float PushDamping = 11f;

        static float trauma;
        static float rumble, rumbleUntil, rumbleSeconds;
        static Vector3 push, pushVelocity;
        static float phaseHit, phaseRumble;
        static int lastFrame = -1;
        static Vector3 offset, tilt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            trauma = rumble = rumbleUntil = 0f;
            push = pushVelocity = Vector3.zero;
            lastFrame = -1;
        }

        public static void Add(float amount) => Hit(amount);

        /// <summary>A sharp knock (0..1 trauma, summed, capped at 1).</summary>
        public static void Hit(float amount)
        {
            if (!float.IsFinite(amount)) return; // NaN would stick and break the camera
            trauma = Mathf.Clamp01(trauma + amount);
        }

        /// <summary>Long low tremble of amount (0..1) for seconds, easing out over the last third; never weakens a stronger one running.</summary>
        public static void Rumble(float amount, float seconds)
        {
            if (!float.IsFinite(amount) || !float.IsFinite(seconds) || seconds <= 0f) return;
            float now = Time.time;
            float left = Mathf.Max(0f, rumbleUntil - now);
            float current = left > 0f ? rumble * Mathf.Clamp01(left / Mathf.Max(0.01f, rumbleSeconds * 0.33f)) : 0f;
            if (amount < current && left > seconds) return;
            rumble = Mathf.Clamp01(Mathf.Max(amount, current));
            rumbleSeconds = Mathf.Max(seconds, left);
            rumbleUntil = now + rumbleSeconds;
        }

        /// <summary>Shoves the camera along direction (world, e.g. blast toward the viewer), amount 0..1, plus a small knock.</summary>
        public static void Push(Vector3 direction, float amount)
        {
            if (!float.IsFinite(amount) || !float.IsFinite(direction.x) || !float.IsFinite(direction.y) || !float.IsFinite(direction.z)) return;
            direction.y *= 0.4f; // mostly sideways: a camera thrown up and down reads as a cut
            if (direction.sqrMagnitude < 0.0001f) return;
            pushVelocity += direction.normalized * (Mathf.Clamp01(amount) * 9f);
            Hit(amount * 0.35f);
        }

        public static Vector3 Offset
        {
            get
            {
                Step();
                return offset;
            }
        }

        /// <summary>This frame's turn (Euler degrees), multiplied onto the camera rotation.</summary>
        public static Vector3 Tilt
        {
            get
            {
                Step();
                return tilt;
            }
        }

        static void Step()
        {
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float setting = Core.GraphicsOptions.Shake.Value;

            trauma = Mathf.Max(0f, trauma - HitDecay * dt);
            float hit = trauma * trauma;
            phaseHit += dt * Mathf.Lerp(26f, 11f, trauma);
            Vector3 n = Noise(phaseHit, 0f);
            Vector3 hitOffset = n * (hit * MaxOffset);
            Vector3 hitTilt = new Vector3(n.y * MaxPitch, 0f, n.x * MaxRoll) * hit;

            float rumbleLeft = rumbleUntil - Time.time;
            float r = rumbleLeft > 0f ? rumble * Mathf.Clamp01(rumbleLeft / Mathf.Max(0.01f, rumbleSeconds * 0.33f)) : 0f;
            phaseRumble += dt * 7.5f;
            Vector3 m = Noise(phaseRumble, 40f);
            Vector3 rumbleOffset = new Vector3(m.x, m.y * 0.6f, m.z) * (r * 0.22f);
            Vector3 rumbleTilt = new Vector3(m.y * 0.35f, 0f, m.x * 0.6f) * r;

            pushVelocity += (-push * PushSpring - pushVelocity * PushDamping) * dt;
            push += pushVelocity * dt;
            if (push.sqrMagnitude > 4f) push = push.normalized * 2f;

            offset = (hitOffset + rumbleOffset + push * 0.35f) * setting;
            tilt = (hitTilt + rumbleTilt) * setting;
            if (!float.IsFinite(offset.x + offset.y + offset.z)) offset = push = pushVelocity = Vector3.zero;
        }

        // three uncorrelated smooth values in -1..1, two octaves so it never reads as one clean wobble
        static Vector3 Noise(float t, float seed) => new(
            Octaves(t, seed + 0.3f), Octaves(t, seed + 17.9f), Octaves(t, seed + 51.2f));

        static float Octaves(float t, float row) =>
            (Mathf.PerlinNoise(t, row) - 0.5f) * 1.4f + (Mathf.PerlinNoise(t * 2.3f, row + 7.7f) - 0.5f) * 0.6f;
    }
}

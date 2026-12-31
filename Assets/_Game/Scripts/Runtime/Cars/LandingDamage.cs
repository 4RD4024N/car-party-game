using CarParty.Impact;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>What a landing on the nose, the tail or a side does to a car that is not over on its side: a dent there, the lighter the flatter it lands.
    /// Coming down on the wheels, however hard, does none.</summary>
    public static class LandingDamage
    {
        /// <summary>Tipped this far over the ground it lands on (degrees), the bumper or sill takes the blow.</summary>
        public const float FromTilt = 25f;
        /// <summary>From here on the ground is a wall like any other (CarController.Crash).</summary>
        public const float FullTilt = 60f;
        /// <summary>Into the ground at least this fast (m/s): a drop of about 1.3 m.</summary>
        public const float MinSpeed = 5f;
        /// <summary>Share of the speed that counts at <see cref="FromTilt"/>; the wheels take the rest.</summary>
        public const float LeastShare = 0.6f;
        // how far out towards its low end (share of the half length or width) the body has to touch
        const float OutAtTheEnd = 0.4f;

        /// <summary>A body touching the ground at <paramref name="offset"/> from its box's middle; <paramref name="ground"/> is the ground's normal. Both in the car's frame.</summary>
        public static bool Of(Vector3 offset, Vector3 half, Vector3 ground, float speed, out float equivalent, out ImpactZone zone)
        {
            equivalent = 0f;
            zone = ImpactZone.Under;
            if (!float.IsFinite(speed) || speed < MinSpeed || !(ground.sqrMagnitude > 1e-6f)) return false;
            float tilt = Vector3.Angle(Vector3.up, ground);
            if (tilt < FromTilt) return false;
            // the low end is the one the ground's normal leans away from
            bool sideways = Mathf.Abs(ground.x) > Mathf.Abs(ground.z);
            float low = sideways ? -Mathf.Sign(ground.x) : -Mathf.Sign(ground.z);
            float outAt = sideways ? offset.x / Mathf.Max(0.01f, half.x) : offset.z / Mathf.Max(0.01f, half.z);
            if (outAt * low < OutAtTheEnd) return false;
            zone = sideways ? low > 0f ? ImpactZone.Right : ImpactZone.Left : low > 0f ? ImpactZone.Front : ImpactZone.Rear;
            equivalent = speed * Mathf.Lerp(LeastShare, 1f, Mathf.InverseLerp(FromTilt, FullTilt, tilt));
            return true;
        }
    }
}

using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The small life of the comic page's scenery ("Çizgi Roman", <see cref="PaintComicArena"/>): the POW! turning and
    /// pulsing, the signs bobbing, clouds and the caped car going round. Looks only, nothing it moves has a collider, and
    /// every machine runs it on its own clock.
    /// </summary>
    public sealed class PaintComicMotion : MonoBehaviour
    {
        enum Kind { Spin, Bob, Orbit }

        Kind kind;
        float rate, amount, phase;
        Vector3 startPosition, startScale;
        Quaternion startRotation;

        /// <summary>Turns about the vertical, its size beating by <paramref name="pulse"/> (a part of it).</summary>
        public static void Spin(GameObject target, float degreesPerSecond, float pulse) =>
            Add(target, Kind.Spin, degreesPerSecond, pulse, 0f);

        /// <summary>Floats up and down by <paramref name="height"/> m, rocking by <paramref name="wobbleDegrees"/>.</summary>
        public static void Bob(GameObject target, float height, float wobbleDegrees, float phase) =>
            Add(target, Kind.Bob, height, wobbleDegrees, phase);

        /// <summary>A pivot going round, with everything under it (clockwise from above for a positive rate).</summary>
        public static void Orbit(GameObject target, float degreesPerSecond) =>
            Add(target, Kind.Orbit, degreesPerSecond, 0f, 0f);

        static void Add(GameObject target, Kind kind, float rate, float amount, float phase)
        {
            var motion = target.AddComponent<PaintComicMotion>();
            motion.kind = kind;
            motion.rate = rate;
            motion.amount = amount;
            motion.phase = phase;
            motion.startPosition = target.transform.position;
            motion.startRotation = target.transform.rotation;
            motion.startScale = target.transform.localScale;
        }

        void Update()
        {
            float t = Time.time;
            switch (kind)
            {
                case Kind.Spin:
                    transform.rotation = Quaternion.Euler(0f, t * rate, 0f) * startRotation;
                    transform.localScale = startScale * (1f + amount * Mathf.Sin(t * 5f));
                    break;
                case Kind.Bob:
                    transform.SetPositionAndRotation(startPosition + Vector3.up * (rate * Mathf.Sin(t * 1.3f + phase)),
                        startRotation * Quaternion.Euler(0f, 0f, amount * Mathf.Sin(t * 0.9f + phase)));
                    break;
                default:
                    transform.rotation = Quaternion.Euler(0f, t * rate, 0f) * startRotation;
                    break;
            }
        }
    }
}

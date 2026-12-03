using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The scenery's looks-only motion for "Çizgi Roman" (<see cref="PaintComicArena"/>); each machine runs it on its own clock.</summary>
    public sealed class PaintComicMotion : MonoBehaviour
    {
        enum Kind { Spin, Bob, Orbit }

        Kind kind;
        float rate, amount, phase;
        Vector3 startPosition, startScale;
        Quaternion startRotation;

        public static void Spin(GameObject target, float degreesPerSecond, float pulse) =>
            Add(target, Kind.Spin, degreesPerSecond, pulse, 0f);

        public static void Bob(GameObject target, float height, float wobbleDegrees, float phase) =>
            Add(target, Kind.Bob, height, wobbleDegrees, phase);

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

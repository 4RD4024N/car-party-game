using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// A container truck going round a drift port yard: round a rounded rectangle of road (this object's parent's
    /// space, centred on it), slowing to a stop each time round at the middle of its first side as if to be loaded,
    /// then pulling away again.
    /// </summary>
    public class PortHaul : MonoBehaviour
    {
        [SerializeField] float halfX = 24f, halfZ = 12f, radius = 7f, speed = 5f, offset;

        public void Configure(float halfX, float halfZ, float radius, float speed, float offset)
        {
            this.halfX = halfX;
            this.halfZ = halfZ;
            this.radius = radius;
            this.speed = speed;
            this.offset = offset;
        }

        void Update() => Show(PortClock.Now + offset);

        public void Show(float time)
        {
            float length = Length(halfX, halfZ, radius);
            float lap = length / speed * 1.25f + 3f; // eased away from the stop and into it, three seconds stood there
            float u = Mathf.Repeat(time, lap);
            float stop = halfX - radius; // the middle of the first side
            float s = stop + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 3f) / (lap - 3f))) * length;
            Along(halfX, halfZ, radius, s, out Vector3 at, out Vector3 heading);
            transform.SetLocalPositionAndRotation(at, Quaternion.LookRotation(heading));
        }

        public static float Length(float halfX, float halfZ, float radius) =>
            4f * (halfX - radius) + 4f * (halfZ - radius) + 2f * Mathf.PI * radius;

        /// <summary>
        /// The point <paramref name="s"/> metres round the rounded rectangle (anticlockwise from above, from the start of
        /// the side at -z), and the way along it.
        /// </summary>
        public static void Along(float halfX, float halfZ, float radius, float s, out Vector3 at, out Vector3 heading)
        {
            s = Mathf.Repeat(s, Length(halfX, halfZ, radius));
            float sx = 2f * (halfX - radius), sz = 2f * (halfZ - radius), arc = Mathf.PI * 0.5f * radius;
            // Four sides, each followed by a quarter turn: (start, direction, corner centre, start angle).
            var sides = new[]
            {
                (new Vector3(-halfX + radius, 0f, -halfZ), Vector3.right, new Vector3(halfX - radius, 0f, -halfZ + radius), -90f, sx),
                (new Vector3(halfX, 0f, -halfZ + radius), Vector3.forward, new Vector3(halfX - radius, 0f, halfZ - radius), 0f, sz),
                (new Vector3(halfX - radius, 0f, halfZ), Vector3.left, new Vector3(-halfX + radius, 0f, halfZ - radius), 90f, sx),
                (new Vector3(-halfX, 0f, halfZ - radius), Vector3.back, new Vector3(-halfX + radius, 0f, -halfZ + radius), 180f, sz),
            };
            foreach (var (start, direction, centre, from, straight) in sides)
            {
                if (s < straight)
                {
                    at = start + direction * s;
                    heading = direction;
                    return;
                }
                s -= straight;
                if (s < arc)
                {
                    float a = (from + s / radius * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    at = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                    heading = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                    return;
                }
                s -= arc;
            }
            at = new Vector3(-halfX + radius, 0f, -halfZ);
            heading = Vector3.right;
        }
    }
}

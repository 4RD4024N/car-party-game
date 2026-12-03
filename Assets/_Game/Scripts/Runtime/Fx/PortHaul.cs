using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Container truck circling a rounded-rectangle road in the yard, stopping each lap mid first side as if loading.</summary>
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
            float lap = length / speed * 1.25f + 3f; // 3 s standing at the stop
            float u = Mathf.Repeat(time, lap);
            float stop = halfX - radius;
            float s = stop + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 3f) / (lap - 3f))) * length;
            Along(halfX, halfZ, radius, s, out Vector3 at, out Vector3 heading);
            transform.SetLocalPositionAndRotation(at, Quaternion.LookRotation(heading));
        }

        public static float Length(float halfX, float halfZ, float radius) =>
            4f * (halfX - radius) + 4f * (halfZ - radius) + 2f * Mathf.PI * radius;

        /// <summary>Point s metres round the rectangle (anticlockwise from above, from the start of the -z side), and its direction.</summary>
        public static void Along(float halfX, float halfZ, float radius, float s, out Vector3 at, out Vector3 heading)
        {
            s = Mathf.Repeat(s, Length(halfX, halfZ, radius));
            float sx = 2f * (halfX - radius), sz = 2f * (halfZ - radius), arc = Mathf.PI * 0.5f * radius;
            // four sides, each followed by a quarter turn: (start, direction, corner centre, start angle)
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

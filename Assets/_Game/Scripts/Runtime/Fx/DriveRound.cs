using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>A service vehicle going round a closed run of points (from its parent), cutting the corners as it steers. By the shared clock.</summary>
    public class DriveRound : MonoBehaviour
    {
        [SerializeField] Vector3[] points = System.Array.Empty<Vector3>();
        [SerializeField] float speed = 6f, corner = 7f, offset;

        float length;
        float[] along;

        public void Configure(Vector3[] points, float speed, float corner, float offset)
        {
            this.points = points;
            this.speed = speed;
            this.corner = corner;
            this.offset = offset;
            along = null;
        }

        void Update() => Show(PortClock.Now);

        public void Show(float time)
        {
            if (points.Length < 3) return;
            if (along == null || along.Length != points.Length)
            {
                along = new float[points.Length];
                length = 0f;
                for (int i = 0; i < points.Length; i++)
                {
                    along[i] = length;
                    length += Vector3.Distance(points[i], points[(i + 1) % points.Length]);
                }
            }
            float at = Mathf.Repeat(time * speed + offset, length);
            // between two spots on the sharp path the middle runs round the corner
            Vector3 back = On(at - corner * 0.5f), front = On(at + corner * 0.5f), ahead = front - back;
            if (ahead.sqrMagnitude < 1e-4f) return;
            transform.SetLocalPositionAndRotation((back + front) * 0.5f, Quaternion.LookRotation(ahead, Vector3.up));
        }

        Vector3 On(float at)
        {
            at = Mathf.Repeat(at, length);
            int i = 0;
            while (i < points.Length - 1 && along[i + 1] <= at) i++;
            Vector3 a = points[i], b = points[(i + 1) % points.Length];
            return Vector3.MoveTowards(a, b, at - along[i]);
        }
    }
}

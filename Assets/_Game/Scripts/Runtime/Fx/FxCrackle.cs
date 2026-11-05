using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Little bolts jumping across a body for a while (<see cref="FxEmitters.Crackle"/>).</summary>
    public sealed class FxCrackle : MonoBehaviour
    {
        Bounds bounds;
        Color color;
        Material beam;
        float until, next;

        public void Begin(Bounds bounds, Color color, Material beam, float seconds)
        {
            this.bounds = bounds;
            this.color = color;
            this.beam = beam;
            until = Time.time + seconds;
        }

        void Update()
        {
            if (Time.time >= until)
            {
                FxEmitters.Release(gameObject, 0.6f);
                return;
            }
            if (Time.time < next) return;
            next = Time.time + Random.Range(0.03f, 0.08f);
            var parent = transform.parent ? transform.parent : transform;
            Vector3 a = parent.TransformPoint(Point()), b = parent.TransformPoint(Point());
            FxBolt.Strike(a, b, Random.Range(0.3f, 0.5f), color, beam, Random.Range(0.08f, 0.14f));
        }

        // A point on the body's outside: on one of its box's faces.
        Vector3 Point()
        {
            var p = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.2f, 1f), Random.Range(-1f, 1f));
            int axis = Random.Range(0, 3);
            if (axis == 1) p.y = 1f;
            else p[axis] = Mathf.Sign(p[axis]);
            return bounds.center + Vector3.Scale(p, bounds.extents);
        }
    }
}

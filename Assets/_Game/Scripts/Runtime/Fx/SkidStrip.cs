using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// A stretch of one tyre's mark on the ground, built point by point (a TrailRenderer can only vary its width along
    /// its whole length): each point keeps the width, the tread and the darkness the tyre left there (<see cref="Add"/>,
    /// worked out by <see cref="CarFx"/> from how the tyre met the road). Points fade with age as the old trail did,
    /// and a finished stretch fades out on its own and goes. A long mark is a chain of stretches of at most
    /// <see cref="MaxPoints"/> points, each joined to the last, so only the newest is rebuilt every frame; the older
    /// ones only refresh their fade a few times a second.
    /// </summary>
    public class SkidStrip : MonoBehaviour
    {
        /// <summary>A point of the mark: where, its width (half, m), the tread's place along it, how dark.</summary>
        public struct Point
        {
            public Vector3 position, normal, side;
            public float half, u, alpha, born;
        }

        public const int MaxPoints = 48;
        const float Spacing = 0.35f;        // a point every 35 cm: still a smooth arc
        const float FadeRefresh = 0.25f;    // a finished stretch's fade, refreshed (its ~6 s fade is slow)

        float lifetime;
        Color colour;
        readonly List<Point> points = new();
        Point head;
        bool hasHead, emitting = true, dirty;
        float refreshAt;
        Mesh mesh;
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uvs = new();
        readonly List<Color> colours = new();
        readonly List<int> triangles = new();

        public bool Full => points.Count >= MaxPoints;
        /// <summary>The newest point (the tyre's), to start the next stretch from; false when there is none.</summary>
        public bool TryGetLast(out Point last)
        {
            if (hasHead) last = head;
            else if (points.Count > 0) last = points[^1];
            else last = default;
            return hasHead || points.Count > 0;
        }

        public static SkidStrip Create(Material material, Color colour, float lifetime)
        {
            var go = new GameObject("SkidMark");
            var strip = go.AddComponent<SkidStrip>();
            strip.colour = colour;
            strip.lifetime = lifetime;
            strip.mesh = new Mesh { name = "SkidMark" };
            strip.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = strip.mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return strip;
        }

        /// <summary>Begins this stretch where the last one ended (the same point: no gap, no jump in the tread).</summary>
        public void Seed(Point from)
        {
            from.born = Time.time;
            points.Add(from);
            dirty = true;
        }

        /// <summary>
        /// The tyre at <paramref name="position"/> now: <paramref name="half"/> the mark's half width there,
        /// <paramref name="treadPerMetre"/> how fast the tread runs along it (fast smears it into a streak),
        /// <paramref name="alpha"/> how dark. A point is laid every 35 cm; between, the newest end follows the tyre.
        /// </summary>
        public void Add(Vector3 position, Vector3 normal, float half, float treadPerMetre, float alpha)
        {
            var point = new Point { position = position, normal = normal, half = half, alpha = alpha, born = Time.time };
            if (points.Count == 0)
            {
                point.side = Vector3.zero; // set by the next point
                points.Add(point);
                dirty = true;
                return;
            }
            var last = points[^1];
            Vector3 step = position - last.position;
            float distance = step.magnitude;
            if (distance < 0.02f) return;
            point.side = Vector3.Cross(normal, step / distance).normalized;
            point.u = last.u + distance * treadPerMetre;
            if (last.side == Vector3.zero) last.side = point.side;
            if (distance >= Spacing)
            {
                // Laid: the corner between the two segments mitred (half way between their sides).
                if (points.Count > 1) last.side = (last.side + point.side).normalized;
                points[^1] = last;
                points.Add(point);
                hasHead = false;
            }
            else
            {
                points[^1] = last;
                head = point;
                hasHead = true;
            }
            dirty = true;
        }

        /// <summary>The tyre has left this stretch: it fades out on its own and goes.</summary>
        public void Finish()
        {
            if (hasHead)
            {
                points.Add(head);
                hasHead = false;
            }
            emitting = false;
            dirty = true;
        }

        void Update()
        {
            float now = Time.time;
            // Points older than the lifetime are gone (fully faded by then).
            int expired = 0;
            while (expired < points.Count - 1 && now - points[expired + 1].born > lifetime) expired++;
            if (expired > 0)
            {
                points.RemoveRange(0, expired);
                dirty = true;
            }
            bool allGone = points.Count == 0 || (points.Count == 1 && !hasHead && now - points[0].born > lifetime);
            if (!emitting && allGone)
            {
                Destroy(gameObject);
                return;
            }
            if (dirty || now >= refreshAt)
            {
                Rebuild(now);
                dirty = false;
                refreshAt = now + FadeRefresh;
            }
        }

        // Fading as the trail's gradient did: full, to 73% at 70% of its life, to nothing at the end.
        float Fade(float age)
        {
            float t = Mathf.Clamp01(age / lifetime);
            return t < 0.7f ? Mathf.Lerp(1f, 0.73f, t / 0.7f) : Mathf.Lerp(0.73f, 0f, (t - 0.7f) / 0.3f);
        }

        void Rebuild(float now)
        {
            vertices.Clear();
            uvs.Clear();
            colours.Clear();
            triangles.Clear();
            int count = points.Count + (hasHead ? 1 : 0);
            for (int i = 0; i < count; i++)
            {
                var p = i < points.Count ? points[i] : head;
                Vector3 side = p.side;
                if (side == Vector3.zero) side = i + 1 < count ? (i + 1 < points.Count ? points[i + 1] : head).side : Vector3.zero;
                Vector3 across = side * p.half;
                vertices.Add(p.position - across);
                vertices.Add(p.position + across);
                uvs.Add(new Vector2(p.u, 0f));
                uvs.Add(new Vector2(p.u, 1f));
                var c = colour;
                c.a = Mathf.Clamp01(p.alpha * Fade(now - p.born));
                colours.Add(c);
                colours.Add(c);
                if (i == 0) continue;
                int b = (i - 1) * 2;
                triangles.Add(b); triangles.Add(b + 2); triangles.Add(b + 1);
                triangles.Add(b + 1); triangles.Add(b + 2); triangles.Add(b + 3);
            }
            mesh.Clear();
            if (count < 2) return;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
        }
    }
}

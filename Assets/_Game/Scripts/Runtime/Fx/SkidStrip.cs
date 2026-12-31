using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>One tyre's mark built point by point (a TrailRenderer can't vary width along its length); long marks are chained stretches of at most MaxPoints, only the newest rebuilt per frame.</summary>
    public class SkidStrip : MonoBehaviour
    {
        /// <summary>Mark point: position, half width (m), tread position along it, darkness, how smeared (0 printed sharp, 1 dragged).</summary>
        public struct Point
        {
            public Vector3 position, normal, side;
            public float half, u, alpha, born, smear;
        }

        public const int MaxPoints = 48;
        const float Spacing = 0.35f;
        const float FadeRefresh = 0.25f;    // finished stretch's ~6 s fade is slow, refresh sparsely

        float lifetime;
        // 0 rubber on a hard road, 1 a rut in loose ground (the Skid Mark shader's uv1.x)
        float loose;
        Color colour;
        // strips come and go all the time in a race: their lists are handed on, grown as they are
        static readonly Stack<List<Point>> Spare = new();
        List<Point> points;
        Point head;
        bool hasHead, emitting = true, dirty;
        float refreshAt;
        Mesh mesh;
        // filled and handed to the mesh within one Rebuild
        static readonly List<Vector3> vertices = new();
        static readonly List<Vector3> normals = new();
        static readonly List<Vector2> uvs = new();
        static readonly List<Vector2> kinds = new();
        static readonly List<Color> colours = new();
        static readonly List<int> triangles = new();

        void Awake() => points = Spare.Count > 0 ? Spare.Pop() : new List<Point>(MaxPoints + 1);

        public bool Full => points.Count >= MaxPoints;
        /// <summary>Newest point, to start the next stretch from; false when there is none.</summary>
        public bool TryGetLast(out Point last)
        {
            if (hasHead) last = head;
            else if (points.Count > 0) last = points[^1];
            else last = default;
            return hasHead || points.Count > 0;
        }

        public static SkidStrip Create(Material material, Color colour, float lifetime, float loose = 0f)
        {
            var go = new GameObject("SkidMark");
            var strip = go.AddComponent<SkidStrip>();
            strip.colour = colour;
            strip.lifetime = lifetime;
            strip.loose = Mathf.Clamp01(loose);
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

        /// <summary>Begins where the last stretch ended (same point: no gap, no tread jump).</summary>
        public void Seed(Point from)
        {
            from.born = Time.time;
            points.Add(from);
            dirty = true;
        }

        /// <summary>Tyre at position now: half is the half width, treadPerMetre how fast the tread runs (fast smears a streak), alpha the darkness. Points are laid every 35 cm, the newest end follows the tyre.</summary>
        public void Add(Vector3 position, Vector3 normal, float half, float treadPerMetre, float alpha, float smear = 0f)
        {
            var point = new Point { position = position, normal = normal, half = half, alpha = alpha, born = Time.time, smear = smear };
            if (points.Count == 0)
            {
                point.side = Vector3.zero;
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

        /// <summary>Tyre has left this stretch: it fades out and goes.</summary>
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
            if (!dirty && now < refreshAt) return;
            // points past their life are already invisible: they go with the next rebuild, not in one of their own
            int expired = 0;
            while (expired < points.Count - 1 && now - points[expired + 1].born > lifetime) expired++;
            if (expired > 0) points.RemoveRange(0, expired);
            bool allGone = points.Count == 0 || (points.Count == 1 && !hasHead && now - points[0].born > lifetime);
            if (!emitting && allGone)
            {
                Destroy(gameObject);
                return;
            }
            Rebuild(now);
            dirty = false;
            refreshAt = now + FadeRefresh;
        }

        // fades like the old trail gradient: full, 73% at 70% of life, nothing at the end
        float Fade(float age)
        {
            float t = Mathf.Clamp01(age / lifetime);
            return t < 0.7f ? Mathf.Lerp(1f, 0.73f, t / 0.7f) : Mathf.Lerp(0.73f, 0f, (t - 0.7f) / 0.3f);
        }

        void Rebuild(float now)
        {
            vertices.Clear();
            normals.Clear();
            uvs.Clear();
            kinds.Clear();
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
                normals.Add(p.normal);
                normals.Add(p.normal);
                var kind = new Vector2(loose, p.smear);
                kinds.Add(kind);
                kinds.Add(kind);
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
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, kinds);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            points.Clear();
            Spare.Push(points);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace CarParty.UI
{
    /// <summary>The menu garage's camera moves: from wherever the camera is to a shot (which may itself drift or follow
    /// something), along a Catmull-Rom curve through via points (round the lift, an arc rather than a straight cut), eased in
    /// and out, the turn leading the travel a little, the field of view blended. A new move starts from the pose shown, with
    /// the curve leaving along the way the camera was already going, so nothing jumps. A light follow on top settles it.</summary>
    public sealed class GarageCameraRig
    {
        public delegate void Shot(out Vector3 position, out Quaternion rotation, out float fov);

        public const float MinTime = 0.6f, MaxTime = 1.2f;

        Shot shot;
        readonly List<Vector3> path = new();
        Vector3 lead;
        Quaternion fromRotation;
        float fromFov, start, duration;
        bool hasPose;

        Vector3 position, velocity, pathPosition;
        Quaternion rotation = Quaternion.identity;
        float fov = 55f;

        public Vector3 Position => position;
        public Quaternion Rotation => rotation;
        public float Fov => fov;
        public float Duration => duration;
        public float StartedAt => start;
        public bool HasShot => shot != null;

        /// <summary>0 to 1 through the current move (1 when holding a shot).</summary>
        public float Progress(float now) => duration <= 0f ? 1f : Mathf.Clamp01((now - start) / duration);

        public bool Moving(float now) => Progress(now) < 1f;

        /// <summary>Done moving and the follow has caught up (the pose is the shot's).</summary>
        public bool Settled(float now) => !Moving(now) && velocity.sqrMagnitude < 0.0004f;

        /// <summary>Straight onto a shot, no move (out of a cut or the intro's black).</summary>
        public void Cut(Shot next)
        {
            shot = next;
            next(out position, out rotation, out fov);
            pathPosition = position;
            velocity = Vector3.zero;
            path.Clear();
            duration = 0f;
            hasPose = true;
        }

        /// <summary>Takes over from a camera pose (another camera had it).</summary>
        public void From(Vector3 at, Quaternion facing, float fieldOfView)
        {
            position = pathPosition = at;
            rotation = facing;
            fov = fieldOfView;
            velocity = Vector3.zero;
            hasPose = true;
        }

        /// <summary>A move to the shot through the via points (world), timed by its length and turn unless given.</summary>
        public void MoveTo(Shot next, IReadOnlyList<Vector3> vias, float now, float time = -1f)
        {
            if (!hasPose)
            {
                Cut(next);
                return;
            }
            shot = next;
            next(out var end, out var endRotation, out _);
            path.Clear();
            path.Add(position);
            if (vias != null) path.AddRange(vias);
            path.Add(end);
            // the curve leaves the way the camera is already moving
            // (a short pull only: a long one swings the new curve out sideways)
            Vector3 back = velocity * 0.35f;
            float cap = 0.2f * Vector3.Distance(path[0], path[1]);
            if (back.magnitude > cap) back = back.normalized * cap;
            lead = back.sqrMagnitude > 0.0001f ? position - back : Vector3.zero;
            fromRotation = rotation;
            fromFov = fov;
            start = now;
            if (time > 0f) duration = time;
            else
            {
                float length = 0f;
                for (int i = 1; i < path.Count; i++) length += Vector3.Distance(path[i - 1], path[i]);
                float turn = Quaternion.Angle(rotation, endRotation);
                duration = Mathf.Clamp(0.5f + length * 0.05f + turn / 180f * 0.18f, MinTime, MaxTime);
            }
        }

        /// <summary>Changes what is being looked at without a new path (the shot itself eases there).</summary>
        public void Hold(Shot next)
        {
            shot = next;
        }

        public void Tick(float now, float dt)
        {
            if (shot == null) return;
            shot(out var endPosition, out var endRotation, out float endFov);
            float k = Progress(now);
            Vector3 wanted;
            Quaternion facing;
            float lens;
            if (k >= 1f || path.Count < 2)
            {
                wanted = endPosition;
                facing = endRotation;
                lens = endFov;
            }
            else
            {
                path[^1] = endPosition;
                float e = Ease(k);
                wanted = Along(e);
                // the head turns a little ahead of the feet
                float r = Ease(Mathf.Clamp01(k * 1.12f));
                // one steady turn from the old view to the new, never towards anything else on the way
                facing = Quaternion.Slerp(fromRotation, endRotation, r);
                lens = Mathf.Lerp(fromFov, endFov, e);
            }
            pathPosition = wanted;
            if (dt <= 0f)
            {
                position = wanted;
                rotation = facing;
                fov = lens;
                return;
            }
            // a short follow: picks up a retarget without a kink, and settles at the end
            position = Vector3.SmoothDamp(position, wanted, ref velocity, k >= 1f ? 0.16f : 0.08f, Mathf.Infinity, dt);
            rotation = Quaternion.Slerp(rotation, facing, 1f - Mathf.Exp(-dt / 0.06f));
            fov = Mathf.Lerp(fov, lens, 1f - Mathf.Exp(-dt / 0.06f));
        }

        // gentle at both ends with a lower peak than a smootherstep: a long swing does not whip through its middle
        static float Ease(float k) => 0.5f - 0.5f * Mathf.Cos(Mathf.PI * k);

        // by the share of the chord length, Catmull-Rom between the points
        Vector3 Along(float s)
        {
            int n = path.Count;
            if (n == 2 && lead == Vector3.zero) return Vector3.Lerp(path[0], path[1], s);
            float total = 0f;
            for (int i = 1; i < n; i++) total += Mathf.Max(0.001f, Vector3.Distance(path[i - 1], path[i]));
            float want = s * total;
            for (int i = 1; i < n; i++)
            {
                float piece = Mathf.Max(0.001f, Vector3.Distance(path[i - 1], path[i]));
                if (want > piece && i < n - 1)
                {
                    want -= piece;
                    continue;
                }
                float t = Mathf.Clamp01(want / piece);
                Vector3 p1 = path[i - 1], p2 = path[i];
                Vector3 p0 = i >= 2 ? path[i - 2] : lead != Vector3.zero ? lead : p1 + (p1 - p2);
                Vector3 p3 = i + 1 < n ? path[i + 1] : p2 + (p2 - p1);
                return CatmullRom(p0, p1, p2, p3, t);
            }
            return path[^1];
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Start spots for more cars than an arena or a track has marks (an eight-player room on arenas drawn for four).
    /// The marks come first; every further spot is found near one of them: turned about the arena's middle onto the
    /// same ring (half-way to the next mark) when there is a middle, else behind the mark (a grid's next row), in
    /// front of it or beside it. A spot counts only with solid ground under it, nothing built in the way, and room
    /// from every mark and spot before it.
    /// </summary>
    public static class SpawnSpots
    {
        const float MinGap = 3.6f;                 // m between two cars' starts
        const float RowSpacing = 7f;               // m between grid rows
        const float SideSpacing = 4.5f;            // m between cars side by side
        static readonly Vector3 CarHalfSize = new(1.1f, 0.55f, 2.3f);
        static readonly Collider[] Overlaps = new Collider[16];
        static readonly RaycastHit[] Hits = new RaycastHit[8];

        /// <summary>
        /// Start spot <paramref name="index"/> among <paramref name="marks"/>, <paramref name="lift"/> over the ground,
        /// facing along its mark (flat). <paramref name="middle"/>: the arena's middle the marks are around, if any.
        /// </summary>
        public static Pose Among(IReadOnlyList<Transform> marks, int index, float lift, Vector3? middle = null)
        {
            index = Mathf.Abs(index);
            int n = marks.Count;
            if (n == 0) return new Pose(Vector3.up * 2f, Quaternion.identity);
            if (index < n) return OnMark(marks[index], lift);

            var taken = new List<Vector3>(index + 1);
            foreach (var m in marks) if (m) taken.Add(m.position);
            Pose spot = default;
            for (int i = n; i <= index; i++)
            {
                spot = Extra(marks[i % n], i / n, n, lift, middle, taken);
                taken.Add(spot.position);
            }
            return spot;
        }

        static Pose OnMark(Transform mark, float lift) =>
            mark ? new Pose(mark.position + Vector3.up * lift, Flat(mark.forward)) : new Pose(Vector3.up * 2f, Quaternion.identity);

        static Pose Extra(Transform mark, int layer, int marks, float lift, Vector3? middle, List<Vector3> taken)
        {
            if (!mark) return new Pose(Vector3.up * 2f, Quaternion.identity);
            Vector3 origin = mark.position;
            Quaternion facing = Flat(mark.forward);
            Pose first = default;
            bool any = false;
            foreach (var (position, rotation) in Candidates(origin, facing, layer, marks, middle))
            {
                var pose = new Pose(position + Vector3.up * lift, rotation);
                if (!any)
                {
                    first = pose;
                    any = true;
                }
                if (!Roomy(position, taken)) continue;
                if (!Grounded(position, origin.y, out float ground) || Blocked(position, rotation, ground)) continue;
                return new Pose(new Vector3(position.x, ground + lift, position.z), rotation);
            }
            return first;
        }

        static IEnumerable<(Vector3, Quaternion)> Candidates(Vector3 origin, Quaternion facing, int layer, int marks, Vector3? middle)
        {
            if (middle.HasValue)
            {
                // On the marks' ring, between this mark and the next; then the same, a little nearer the middle.
                Vector3 centre = middle.Value;
                Quaternion turn = Quaternion.AngleAxis(180f / marks * layer, Vector3.up);
                foreach (float pull in new[] { 1f, 0.8f, 0.6f })
                {
                    Vector3 position = centre + turn * (origin - centre) * pull;
                    position.y = origin.y;
                    yield return (position, turn * facing);
                }
            }
            Vector3 forward = facing * Vector3.forward, right = facing * Vector3.right;
            for (int row = 1; row <= 3; row++)
            {
                float back = RowSpacing * (row + (layer - 1) * 3);
                yield return (origin - forward * back, facing);
                yield return (origin - forward * back + right * SideSpacing, facing);
                yield return (origin - forward * back - right * SideSpacing, facing);
            }
            yield return (origin + forward * RowSpacing * layer, facing);
            yield return (origin + right * SideSpacing * layer, facing);
            yield return (origin - right * SideSpacing * layer, facing);
        }

        static bool Roomy(Vector3 position, List<Vector3> taken)
        {
            foreach (var t in taken)
            {
                Vector3 d = t - position;
                d.y = 0f;
                if (d.sqrMagnitude < MinGap * MinGap) return false;
            }
            return true;
        }

        // Solid ground (nothing with a body) under the spot, near the mark's height.
        static bool Grounded(Vector3 position, float markY, out float ground)
        {
            ground = markY;
            int count = Physics.RaycastNonAlloc(position + Vector3.up * 4f, Vector3.down, Hits, 9f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (hit.collider.attachedRigidbody) continue;
                if (Mathf.Abs(hit.point.y - markY) > 2f) continue;
                if (hit.distance < best)
                {
                    best = hit.distance;
                    ground = hit.point.y;
                }
            }
            return best < float.MaxValue;
        }

        // Anything built where the car would stand (walls, buildings, a lamp post); cars and props move away.
        static bool Blocked(Vector3 position, Quaternion rotation, float ground)
        {
            Vector3 centre = new(position.x, ground + CarHalfSize.y + 0.35f, position.z);
            int count = Physics.OverlapBoxNonAlloc(centre, CarHalfSize, Overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!Overlaps[i].attachedRigidbody) return true;
            return false;
        }

        static Quaternion Flat(Vector3 forward)
        {
            forward = Vector3.ProjectOnPlane(forward, Vector3.up);
            return forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity;
        }
    }
}

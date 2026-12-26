using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    public enum DressingPlace : byte { Anywhere, Straight, CornerOutside, StartStraight }

    [Serializable]
    public class DressingRule
    {
        public string name = "";
        [Tooltip("One of these each time, in turn. Foot at the origin, +z looks at the road.")]
        public GameObject[] prefabs = Array.Empty<GameObject>();
        public DressingPlace place;
        [Tooltip("One about every this many metres of road.")]
        [Min(10f)] public float every = 200f;
        [Tooltip("From the barrier (or the verge, on a road without one) to the thing's near side (m), least and most.")]
        public Vector2 gap = new(2f, 4f);
        [Tooltip("At most this many (0: as many as fit).")]
        [Min(0)] public int most;
        [Tooltip("The ground under it may rise and fall by this much (m); it stands on the lowest and sinks into the rest.")]
        public float unevenness = 0.9f;
        [Tooltip("Turned by up to this from facing the road (degrees).")]
        public float turn = 6f;
    }

    /// <summary>What stands beside a track: tents, campers, barns, watchtowers. Placed before the trees, which keep off.</summary>
    [CreateAssetMenu(menuName = "Car Party/Track Generator/Dressing", fileName = "Dressing")]
    public class TrackDressing : ScriptableObject
    {
        [Tooltip("In this order: the big and particular things first.")]
        public List<DressingRule> rules = new();
    }

    public static class DressingPlanner
    {
        public struct Placed
        {
            public GameObject prefab;
            public Pose pose;
        }

        public static List<Placed> Plan(TrackLine line, TrackAnalysis analysis, CrossSection[] sections, TrackTerrainBuilder land,
            TrackDressing dressing, float gravelDepth, int seed, Occupancy occupancy, Func<Vector2, bool> blocked = null)
        {
            var placed = new List<Placed>();
            if (!dressing || analysis == null || sections == null || land == null) return placed;
            for (int r = 0; r < dressing.rules.Count; r++)
            {
                var rule = dressing.rules[r];
                if (rule.prefabs == null || rule.prefabs.Length == 0) continue;
                var random = new System.Random(seed * 397 ^ (r + 1) * 7919);
                float Next(float a, float b) => a + (b - a) * (float)random.NextDouble();
                int made = 0, slots = Mathf.Max(1, Mathf.RoundToInt(line.length / rule.every));
                for (int slot = 0; slot < slots && (rule.most == 0 || made < rule.most); slot++)
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    var prefab = rule.prefabs[made % rule.prefabs.Length];
                    if (!prefab) break;
                    var bounds = Bounds(prefab);
                    int at = TracksidePlanner.SampleAtDistance(line, (slot + Next(0f, 1f)) * line.length / slots);
                    bool right = random.NextDouble() < 0.5;
                    if (!Suits(rule.place, line, analysis, ref at, ref right, random)) continue;
                    float gap = Next(rule.gap.x, rule.gap.y);
                    var pose = TracksidePlanner.Beside(line, sections, at, right, gap + bounds.extents.z, gravelDepth, faceRoad: true);
                    pose.rotation *= Quaternion.Euler(0f, Next(-rule.turn, rule.turn), 0f);
                    if (!Fits(line, land, occupancy, at, pose, bounds, rule, blocked, out float ground)) continue;
                    pose.position.y = ground;
                    placed.Add(new Placed { prefab = prefab, pose = pose });
                    foreach (var p in Footprint(pose, bounds, 2.5f)) occupancy.Add(p, 2.5f);
                    made++;
                    break;
                }
            }
            return placed;
        }

        static bool Suits(DressingPlace place, TrackLine line, TrackAnalysis analysis, ref int at, ref bool right, System.Random random)
        {
            switch (place)
            {
                case DressingPlace.StartStraight:
                    at = TracksidePlanner.SampleAtDistance(line, Mathf.Repeat(-60f + 160f * (float)random.NextDouble(), line.length));
                    return true;
                case DressingPlace.CornerOutside:
                    if (analysis.corners.Count == 0) return false;
                    var corner = analysis.corners[random.Next(analysis.corners.Count)];
                    if (corner.turnDegrees < 35f) return false;
                    at = corner.apex;
                    right = corner.direction < 0;
                    return true;
                case DressingPlace.Straight:
                    return Mathf.Abs(line.samples[at].curvature) < 1f / 220f;
                default:
                    return true;
            }
        }

        static bool Fits(TrackLine line, TrackTerrainBuilder land, Occupancy occupancy, int at, Pose pose, Bounds bounds, DressingRule rule,
            Func<Vector2, bool> blocked, out float ground)
        {
            ground = float.MaxValue;
            float top = float.MinValue;
            foreach (var p in Footprint(pose, bounds, 3f))
            {
                if (!TracksidePlanner.FreeGround(line, land.field, at, p, Mathf.Min(1f, rule.gap.x * 0.6f)) || land.InFlatZone(p, 2f)
                    || !occupancy.Free(p, 1f) || (blocked != null && blocked(p))) return false;
                float y = land.GroundAt(p.x, p.y);
                ground = Mathf.Min(ground, y);
                top = Mathf.Max(top, y);
            }
            if (top - ground > rule.unevenness) return false;
            // between the lowest and the middle: a foot sunk on one side shows less than one in the air on the other
            ground += (top - ground) * 0.15f;
            return true;
        }

        static IEnumerable<Vector2> Footprint(Pose pose, Bounds bounds, float step)
        {
            int nx = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / step)), nz = Mathf.Max(1, Mathf.CeilToInt(bounds.size.z / step));
            for (int i = 0; i <= nx; i++)
            for (int k = 0; k <= nz; k++)
            {
                var p = pose.position + pose.rotation * new Vector3(bounds.min.x + bounds.size.x * i / nx, 0f, bounds.min.z + bounds.size.z * k / nz);
                yield return new Vector2(p.x, p.z);
            }
        }

        static Bounds Bounds(GameObject prefab)
        {
            var filter = prefab.GetComponentInChildren<MeshFilter>(true);
            if (!filter || !filter.sharedMesh) return new Bounds(Vector3.zero, Vector3.one * 2f);
            var b = filter.sharedMesh.bounds;
            var scale = filter.transform.lossyScale;
            // a body turned half round has its middle on the other side
            return new Bounds(filter.transform.rotation * Vector3.Scale(b.center, scale), Vector3.Scale(b.size, scale));
        }

        public static void Build(Transform parent, List<Placed> placed)
        {
            foreach (var p in placed)
            {
                var go = UnityEngine.Object.Instantiate(p.prefab, parent);
                go.name = p.prefab.name;
                go.transform.SetLocalPositionAndRotation(p.pose.position, p.pose.rotation);
            }
        }
    }
}

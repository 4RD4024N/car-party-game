using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    public enum TracksideKind : byte { Grandstand, BrakeBoard, MarshalPost }

    /// <summary>A thing beside the track: its foot (local), facing the road, and its size where that varies.</summary>
    public struct TracksideProp
    {
        public TracksideKind kind;
        public Pose pose;      // foot on the ground at the front; forward faces the road (boards: face the oncoming cars)
        public float length;   // grandstands: along the track (m)
        public int count;      // grandstands: rows; brake boards: stripes (3, 2, 1)
        public int sample;
        public int corner;     // brake boards and corner grandstands: the corner (index into the analysis' corners), else -1
    }

    [Serializable]
    public class TracksideSettings
    {
        public bool enabled = true;

        [Header("Grandstands")]
        [Tooltip("One along the start straight, and one outside every corner taken slower than this (m/s).")]
        [Range(0f, 60f)] public float grandstandBelowSpeed = 22f;
        [Range(10f, 120f)] public float startGrandstandLength = 70f;
        [Range(10f, 80f)] public float cornerGrandstandLength = 40f;
        [Range(2, 20)] public int grandstandRows = 8;
        [Tooltip("Between the barrier and the stand (m).")]
        [Range(1f, 20f)] public float grandstandGap = 4f;

        [Header("Brake boards")]
        [Tooltip("Boards before corners where the car sheds at least this much speed (m/s).")]
        [Range(0f, 40f)] public float brakeBoardMinDrop = 8f;

        [Header("Marshal posts")]
        [Range(80f, 1000f)] public float marshalSpacing = 300f;
    }

    /// <summary>
    /// Where the grandstands, brake boards and marshal posts go: a stand along the start straight and outside the slow
    /// corners (the outside of a bend curves away from a straight stand, so it never cuts the barrier), three-two-one boards
    /// before every real braking zone on the outside of the corner, a marshal post every few hundred metres. Nothing goes
    /// where another stretch of road runs, and each claims its ground in the occupancy so the trees keep off it.
    /// </summary>
    public static class TracksidePlanner
    {
        const float StandDepthPerRow = 0.85f;

        public static List<TracksideProp> Plan(TrackLine line, TrackAnalysis analysis, CrossSection[] sections,
            TrackTerrainBuilder land, TracksideSettings settings, float gravelDepth, Occupancy occupancy)
        {
            var props = new List<TracksideProp>();
            if (!settings.enabled || analysis == null || sections == null) return props;
            var samples = line.samples;

            // ---- Grandstands ----
            float standDepth = settings.grandstandRows * StandDepthPerRow;
            TryStand(0, true, settings.startGrandstandLength, -1);
            TryStand(0, false, settings.startGrandstandLength, -1);
            for (int c = 0; c < analysis.corners.Count; c++)
            {
                var corner = analysis.corners[c];
                if (corner.apexSpeed < settings.grandstandBelowSpeed && corner.turnDegrees >= 45f)
                    TryStand(corner.apex, corner.direction < 0, settings.cornerGrandstandLength, c); // outside of the bend
            }

            void TryStand(int sample, bool right, float length, int corner)
            {
                var pose = Beside(line, sections, sample, right, settings.grandstandGap, gravelDepth, faceRoad: true);
                Vector3 along = pose.rotation * Vector3.right, back = pose.rotation * Vector3.back;
                // Its footprint: points along the front and the back must be free ground of this stretch.
                var footprint = new List<Vector2>();
                for (float a = -length * 0.5f; a <= length * 0.5f; a += 4f)
                for (float d = 0f; d <= standDepth; d += standDepth * 0.5f)
                {
                    var p = pose.position + along * a + back * d;
                    footprint.Add(new Vector2(p.x, p.z));
                }
                foreach (var p in footprint)
                    if (!FreeGround(line, land.field, sample, p, 1f) || !occupancy.Free(p, 2f)) return;
                foreach (var p in footprint) occupancy.Add(p, 3f);
                props.Add(new TracksideProp { kind = TracksideKind.Grandstand, pose = Grounded(pose, land), length = length,
                    count = settings.grandstandRows, sample = sample, corner = corner });
            }

            // ---- Brake boards ----
            foreach (var zone in analysis.brakeZones)
            {
                if (zone.corner < 0 || zone.startSpeed - zone.endSpeed < settings.brakeBoardMinDrop) continue;
                var corner = analysis.corners[zone.corner];
                bool right = corner.direction < 0; // the outside of the corner
                float spacing = Mathf.Clamp(zone.length / 3f, 20f, 80f);
                for (int k = 1; k <= 3; k++)
                {
                    int at = SampleBefore(line, corner.entry, k * spacing);
                    var pose = Beside(line, sections, at, right, 1.5f, gravelDepth, faceRoad: false);
                    var p = new Vector2(pose.position.x, pose.position.z);
                    if (!FreeGround(line, land.field, at, p, 0.5f) || !occupancy.Free(p, 0.8f)) continue;
                    occupancy.Add(p, 1.2f);
                    props.Add(new TracksideProp { kind = TracksideKind.BrakeBoard, pose = Grounded(pose, land), count = k, sample = at,
                        corner = zone.corner });
                }
            }

            // ---- Marshal posts ----
            bool side = false;
            for (float d = settings.marshalSpacing * 0.5f; d < line.length - 40f; d += settings.marshalSpacing)
            {
                int at = SampleAtDistance(line, d);
                side = !side;
                foreach (bool right in new[] { side, !side })
                {
                    var pose = Beside(line, sections, at, right, 3f, gravelDepth, faceRoad: true);
                    var p = new Vector2(pose.position.x, pose.position.z);
                    if (!FreeGround(line, land.field, at, p, 1f) || !occupancy.Free(p, 2f)) continue;
                    occupancy.Add(p, 2.5f);
                    props.Add(new TracksideProp { kind = TracksideKind.MarshalPost, pose = Grounded(pose, land), sample = at, corner = -1 });
                    break;
                }
            }
            return props;
        }

        /// <summary>
        /// A pose past a side's barrier by <paramref name="gap"/>: facing the road (stands, posts) or facing the oncoming
        /// cars (boards).
        /// </summary>
        static Pose Beside(TrackLine line, CrossSection[] sections, int sample, bool right, float gap, float gravelDepth, bool faceRoad)
        {
            var s = line.samples[sample];
            var foot = BarrierPlanner.FootAt(s, sections[sample], right, gravelDepth);
            var outward = Vector3.ProjectOnPlane(right ? s.right : -s.right, Vector3.up).normalized;
            var forward = Vector3.ProjectOnPlane(s.tangent, Vector3.up).normalized;
            var face = faceRoad ? -outward : -forward;
            return new Pose(foot + outward * gap, Quaternion.LookRotation(face, Vector3.up));
        }

        static Pose Grounded(Pose pose, TrackTerrainBuilder land)
        {
            var p = pose.position;
            p.y = land.GroundAt(p.x, p.z);
            return new Pose(p, pose.rotation);
        }

        // Ground past the barriers of this stretch, not inside another stretch's barriers.
        static bool FreeGround(TrackLine line, TrackDistanceField field, int self, Vector2 p, float clearance)
        {
            int res = field.resolution;
            int x = Mathf.RoundToInt((p.x - field.origin.x) / field.size.x * (res - 1));
            int z = Mathf.RoundToInt((p.y - field.origin.y) / field.size.y * (res - 1));
            if (x < 1 || z < 1 || x >= res - 1 || z >= res - 1) return false;
            var cell = field.At(x, z);
            if (cell.segment < 0) return true;
            return cell.beyond >= clearance;
        }

        static int SampleBefore(TrackLine line, int from, float metres)
        {
            int i = from;
            for (float d = 0f; d < metres; )
            {
                int prev = line.Wrap(i - 1);
                if (prev == i) break;
                d += line.Gap(prev);
                i = prev;
            }
            return i;
        }

        static int SampleAtDistance(TrackLine line, float distance)
        {
            int best = 0;
            for (int i = 1; i < line.Count; i++)
                if (Mathf.Abs(line.samples[i].distance - distance) < Mathf.Abs(line.samples[best].distance - distance)) best = i;
            return best;
        }
    }

    /// <summary>
    /// The trackside things' meshes, in local space around their foot: +z is the way they face (the road for stands and
    /// posts, the oncoming cars for boards), y up.
    /// </summary>
    public static class TracksideMeshBuilder
    {
        // Submeshes: 0 concrete / structure, 1 colour (seats, board face, booth).
        public static Mesh Grandstand(float length, int rows, string name)
        {
            const float depth = 0.85f, rise = 0.45f, below = 4f, roofGap = 3.2f;
            var m = new MeshData();
            float half = length * 0.5f;
            Vector3 x = Vector3.right, forward = Vector3.forward; // +z faces the road; the stand climbs towards -z
            float back = rows * depth, top = 0.6f + rows * rise;

            // Steps: a tread (seats) and a riser (concrete) per row.
            for (int r = 0; r < rows; r++)
            {
                float y = 0.6f + (r + 1) * rise;
                float z0 = -r * depth, z1 = -(r + 1) * depth;
                m.Submesh(1);
                Quad(m, new Vector3(-half, y, z0), new Vector3(half, y, z0), new Vector3(half, y, z1), new Vector3(-half, y, z1), Vector3.up);
                m.Submesh(0);
                Quad(m, new Vector3(-half, y - rise, z0), new Vector3(half, y - rise, z0), new Vector3(half, y, z0), new Vector3(-half, y, z0), forward);
            }
            m.Submesh(0);
            // Front wall into the ground, back wall up to the roof, the two ends, the roof.
            Quad(m, new Vector3(-half, -below, 0f), new Vector3(half, -below, 0f), new Vector3(half, 0.6f, 0f), new Vector3(-half, 0.6f, 0f), forward);
            Quad(m, new Vector3(-half, -below, -back), new Vector3(half, -below, -back), new Vector3(half, top + roofGap, -back), new Vector3(-half, top + roofGap, -back), -forward);
            foreach (float side in new[] { -1f, 1f })
                Quad(m, new Vector3(side * half, -below, 0f), new Vector3(side * half, -below, -back), new Vector3(side * half, top + roofGap, -back),
                    new Vector3(side * half, 0.6f + rise, 0f), x * side); // the end wall follows the rake of the steps
            m.Box(new Vector3(0f, top + roofGap, -back * 0.5f + 0.5f), x, forward, new Vector3(length + 1f, 0.25f, back + 2f), bottom: true);
            return m.ToMesh(name);
        }

        /// <summary>A board on a post facing +z (the oncoming cars), with <paramref name="stripes"/> dark bars: three, two, one.</summary>
        public static Mesh BrakeBoard(int stripes, string name)
        {
            var m = new MeshData();
            m.Submesh(0);
            m.Box(Vector3.zero, Vector3.right, Vector3.forward, new Vector3(0.15f, 1.2f, 0.15f));
            m.Box(new Vector3(0f, 1.2f, 0f), Vector3.right, Vector3.forward, new Vector3(1.3f, 1.7f, 0.08f));
            m.Submesh(1);
            for (int k = 0; k < stripes; k++)
            {
                float y = 1.45f + k * 0.45f;
                m.Box(new Vector3(0f, y, 0.05f), Vector3.right, Vector3.forward, new Vector3(1.1f, 0.22f, 0.02f));
            }
            return m.ToMesh(name);
        }

        public static Mesh MarshalPost(string name)
        {
            var m = new MeshData();
            m.Submesh(1);
            m.Box(new Vector3(0f, 0f, -1f), Vector3.right, Vector3.forward, new Vector3(2.2f, 2.4f, 2f));
            m.Submesh(0);
            m.Box(new Vector3(0f, 2.4f, -1f), Vector3.right, Vector3.forward, new Vector3(2.8f, 0.2f, 2.6f), bottom: true);
            return m.ToMesh(name);
        }

        static void Quad(MeshData m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int i = m.vertices.Count;
            m.Add(a, normal, new Vector2(0, 0));
            m.Add(b, normal, new Vector2(1, 0));
            m.Add(c, normal, new Vector2(1, 1));
            m.Add(d, normal, new Vector2(0, 1));
            m.Quad(i, i + 1, i + 2, i + 3);
        }
    }
}

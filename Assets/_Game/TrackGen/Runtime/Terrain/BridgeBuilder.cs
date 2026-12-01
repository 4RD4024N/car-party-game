using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Where the road runs well above the ground (over another stretch of track, across a dip the land does not fill), it is
    /// a bridge: a deck under it from barrier to barrier, with fascias down its sides, and piers to the ground just outside
    /// its barriers. A pier that would land on another stretch of road is left out, so a car on the road below never meets one.
    /// </summary>
    public static class BridgeBuilder
    {
        public struct Bridge
        {
            public Mesh mesh;
            public int fromSample, toSample;
        }

        const float DeckThickness = 0.8f;
        const float PierSize = 1.2f;

        public static List<Bridge> Build(TrackLine line, CrossSection[] sections, TrackTerrainBuilder terrain,
            TrackTerrainSettings settings, float gravelDepth)
        {
            var bridges = new List<Bridge>();
            int n = line.Count;
            var samples = line.samples;
            var raised = new bool[n];
            for (int i = 0; i < n; i++)
            {
                var p = samples[i].position;
                raised[i] = p.y - terrain.GroundAt(p.x, p.z) > settings.bridgeAbove;
            }

            // Runs of raised samples, with a sample of margin either end so the deck reaches into the ground.
            int start = -1;
            int origin = 0;
            if (line.closed)
                for (int i = 0; i < n; i++)
                    if (!raised[i])
                    {
                        origin = i;
                        break;
                    }
            for (int k = 0; k <= n; k++)
            {
                int i = line.closed ? (origin + k) % n : Mathf.Min(k, n - 1);
                bool on = k < n && raised[i];
                if (on && start < 0) start = i;
                else if (!on && start >= 0)
                {
                    int from = line.Wrap(start - 1), to = line.closed ? i : Mathf.Min(i, n - 1);
                    var mesh = BuildOne(line, sections, terrain, settings, gravelDepth, from, to, $"Bridge_{bridges.Count:00}");
                    if (mesh) bridges.Add(new Bridge { mesh = mesh, fromSample = from, toSample = to });
                    start = -1;
                }
                if (!line.closed && k >= n - 1 && start < 0) break;
            }
            return bridges;
        }

        static Mesh BuildOne(TrackLine line, CrossSection[] sections, TrackTerrainBuilder terrain, TrackTerrainSettings settings,
            float gravelDepth, int from, int to, string name)
        {
            var indices = new List<int>();
            for (int i = from, guard = 0; guard <= line.Count; guard++)
            {
                indices.Add(i);
                if (i == to) break;
                i = line.Wrap(i + 1);
            }
            if (indices.Count < 2) return null;

            var m = new MeshData();
            var left = new Vector3[indices.Count];
            var right = new Vector3[indices.Count];
            for (int k = 0; k < indices.Count; k++)
            {
                var s = line.samples[indices[k]];
                left[k] = BarrierPlanner.FootAt(s, sections[indices[k]], false, gravelDepth);
                right[k] = BarrierPlanner.FootAt(s, sections[indices[k]], true, gravelDepth);
            }

            // Underside (facing down) and the two fascias (facing out), DeckThickness below the surface.
            Vector3 down = Vector3.down * DeckThickness;
            Strip(m, left, right, down, down, Vector3.down);
            Strip(m, left, left, Vector3.zero, down, null, outwardOf: right);
            Strip(m, right, right, Vector3.zero, down, null, outwardOf: left);

            // Piers just outside the barriers, every few metres, down to the ground.
            float along = 0f, next = settings.pierSpacing * 0.5f;
            for (int k = 1; k < indices.Count; k++)
            {
                var s = line.samples[indices[k]];
                along += Vector3.Distance(line.samples[indices[k - 1]].position, s.position);
                if (along < next) continue;
                next += settings.pierSpacing;
                Vector3 forward = Vector3.ProjectOnPlane(s.tangent, Vector3.up).normalized;
                foreach (var (edge, sign) in new[] { (left[k], -1f), (right[k], 1f) })
                {
                    Vector3 across = Vector3.ProjectOnPlane(s.right, Vector3.up).normalized * sign;
                    Vector3 top = edge + across * (PierSize * 0.5f + 0.6f) + down;
                    float ground = terrain.GroundAt(top.x, top.z);
                    if (top.y - ground < 1f) continue;
                    if (OnOtherRoad(line, terrain.field, indices[k], top)) continue;
                    m.Box(new Vector3(top.x, ground - 0.5f, top.z), across, forward, new Vector3(PierSize, top.y - ground + 0.5f, PierSize));
                }
            }
            return m.Empty ? null : m.ToMesh(name);
        }

        // A strip between two rows of points (offset by a and b), facing `normal`, or outward away from `outwardOf`.
        static void Strip(MeshData m, Vector3[] rowA, Vector3[] rowB, Vector3 offsetA, Vector3 offsetB, Vector3? normal,
            Vector3[] outwardOf = null)
        {
            int baseIndex = m.vertices.Count;
            for (int k = 0; k < rowA.Length; k++)
            {
                Vector3 nrm = normal ?? Vector3.ProjectOnPlane(rowA[k] - outwardOf[k], Vector3.up).normalized;
                m.Add(rowA[k] + offsetA, nrm, new Vector2(k, 0f));
                m.Add(rowB[k] + offsetB, nrm, new Vector2(k, 1f));
            }
            for (int k = 0; k < rowA.Length - 1; k++)
            {
                int i0 = baseIndex + 2 * k;
                m.Quad(i0, i0 + 1, i0 + 3, i0 + 2);
            }
        }

        static bool OnOtherRoad(TrackLine line, TrackDistanceField field, int self, Vector3 point)
        {
            int res = field.resolution;
            int x = Mathf.RoundToInt((point.x - field.origin.x) / field.size.x * (res - 1));
            int z = Mathf.RoundToInt((point.z - field.origin.y) / field.size.y * (res - 1));
            if (x < 0 || z < 0 || x >= res || z >= res) return false;
            var cell = field.At(x, z);
            return cell.segment >= 0 && cell.beyond <= 1.5f && line.Separation(cell.segment, self) > 30f;
        }
    }
}

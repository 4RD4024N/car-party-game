using System;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The modelled race tracks (Assets/_Game/Art/Tracks, made in Blender): each one's gates in driving order (the first
    /// is start / finish), their banners, the starting grid, the height below which a car has fallen off, and the centre
    /// line the bots follow. The race picks one per round, never the same twice in a row.
    /// </summary>
    public class RaceTrackSet : MonoBehaviour
    {
        [Serializable]
        public class Track
        {
            public string name;
            public Transform[] gates = Array.Empty<Transform>();
            [Tooltip("For each gate, how far its pillars stand from the centre (it counts anywhere between them).")]
            public float[] gateHalfWidths = Array.Empty<float>();
            public Renderer[] banners = Array.Empty<Renderer>();
            public Transform[] spawns = Array.Empty<Transform>();
            public float fallY = -5f;
            [Tooltip("The road's centre line in driving order, closed (the last point leads back to the first).")]
            public Vector3[] path = Array.Empty<Vector3>();
            [Tooltip("For each gate, the closest point of the path.")]
            public int[] gatePathIndex = Array.Empty<int>();

            public Pose SpawnPose(int slot, float lift)
            {
                // More cars than grid spots: the next rows behind them (see SpawnSpots).
                if (spawns.Length > 0) return SpawnSpots.Among(spawns, slot, lift);
                var spawn = gates[0];
                var forward = Vector3.ProjectOnPlane(spawn.forward, Vector3.up);
                return new Pose(spawn.position + Vector3.up * lift,
                    forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity);
            }

            /// <summary>Between gate <paramref name="index"/>'s pillars, within a few metres of its line.</summary>
            public bool IsThroughGate(int index, Vector3 position)
            {
                Vector3 local = gates[index].InverseTransformPoint(position);
                float halfWidth = index < gateHalfWidths.Length ? gateHalfWidths[index] : 9f;
                return Mathf.Abs(local.z) < 5f && Mathf.Abs(local.x) < halfWidth + 0.5f && local.y > -3f && local.y < 8f;
            }

            /// <summary>Squared distance from <paramref name="position"/> to the closest gate.</summary>
            public float SqrDistanceTo(Vector3 position)
            {
                float best = float.MaxValue;
                foreach (var gate in gates)
                    if (gate) best = Mathf.Min(best, (gate.position - position).sqrMagnitude);
                return best;
            }
        }

        [SerializeField] Track[] tracks = Array.Empty<Track>();

        Track lastPicked;

        public int Count => tracks.Length;
        public System.Collections.Generic.IReadOnlyList<Track> Tracks => tracks;

        /// <summary>A random track, not the one picked last time if there's another.</summary>
        public Track Pick()
        {
            var candidates = Array.FindAll(tracks, t => t.gates.Length > 0);
            if (candidates.Length == 0) return null;
            var pool = candidates.Length > 1 ? Array.FindAll(candidates, t => t != lastPicked) : candidates;
            lastPicked = pool[UnityEngine.Random.Range(0, pool.Length)];
            return lastPicked;
        }

        /// <summary>The track whose gates are closest to <paramref name="position"/> (clients: the one they're racing on).</summary>
        public Track Nearest(Vector3 position)
        {
            Track best = null;
            float bestDistance = float.MaxValue;
            foreach (var track in tracks)
            {
                float d = track.SqrDistanceTo(position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = track;
                }
            }
            return best;
        }
    }
}

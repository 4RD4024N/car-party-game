using System;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A map's race tracks (generated, or a combat map's modelled course); the race picks one per round.</summary>
    public class RaceTrackSet : MonoBehaviour
    {
        [Serializable]
        public class Track
        {
            public string name;
            public Transform[] gates = Array.Empty<Transform>();
            [Tooltip("For each gate, how far the road is open either side of the centre (it counts between its arch's legs: GateOpening).")]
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
                if (spawns.Length > 0) return SpawnSpots.Among(spawns, slot, lift);
                var spawn = gates[0];
                var forward = Vector3.ProjectOnPlane(spawn.forward, Vector3.up);
                return new Pose(spawn.position + Vector3.up * lift,
                    forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity);
            }

            /// <summary>A point on the gate's line lies between its legs and under its beam (no arch over it: within its half width).</summary>
            public bool IsThroughGate(int index, Vector3 position)
            {
                Vector3 local = gates[index].InverseTransformPoint(position);
                return Mathf.Abs(local.z) < 5f && InOpening(index, local);
            }

            /// <summary>The car drove through the gate between two looks at it: over its line, between the legs, under the beam. Beside it or over the top never counts.</summary>
            public bool WentThroughGate(int index, Vector3 from, Vector3 to) =>
                GateOpening.Meets(gates[index], from, to, out var at, out _) && InOpening(index, at);

            /// <summary>The loose count (combat race, or as the room set it): within 5 m of the gate's line, or over it, so far past the road's sides, at any height a jump reaches.</summary>
            public bool CameByGate(int index, Vector3 from, Vector3 to, float extraWidth)
            {
                float half = (index < gateHalfWidths.Length ? gateHalfWidths[index] : 9f) + 0.5f + extraWidth;
                bool Near(Vector3 local) => Mathf.Abs(local.z) < 5f && Mathf.Abs(local.x) < half && local.y > -6f && local.y < 35f;
                return Near(gates[index].InverseTransformPoint(to)) || GateOpening.Meets(gates[index], from, to, out var at, out _) && Near(at);
            }

            bool InOpening(int index, Vector3 local)
            {
                if (openings == null || openings.Length != gates.Length) openings = new GateOpening[gates.Length];
                if (!openings[index]) gates[index].TryGetComponent(out openings[index]);
                if (openings[index]) return openings[index].Holds(local);
                float half = index < gateHalfWidths.Length ? gateHalfWidths[index] : 9f;
                return Mathf.Abs(local.x) < half && local.y > -3f && local.y < 8f;
            }
            [NonSerialized] GateOpening[] openings;

            /// <summary>Metres between two points of the path, on average.</summary>
            public float PathStep
            {
                get
                {
                    if (pathStep > 0f || path.Length < 2) return pathStep;
                    float length = 0f;
                    for (int i = 0; i < path.Length; i++) length += Vector3.Distance(path[i], path[(i + 1) % path.Length]);
                    return pathStep = length / path.Length;
                }
            }
            [NonSerialized] float pathStep;

            /// <summary>Closest path point between the last gate passed and the next (before the start: the grid's stretch).</summary>
            public int ClosestOnLeg(int passed, Vector3 position)
            {
                int n = path.Length, gateCount = gates.Length;
                int start = gatePathIndex[(passed - 1 + gateCount) % gateCount];
                int end = gatePathIndex[passed % gateCount];
                int length = (end - start + n) % n;
                int best = start;
                float bestDistance = float.MaxValue;
                for (int i = 0; i <= length; i++)
                {
                    int k = (start + i) % n;
                    Vector3 off = path[k] - position;
                    float d = off.x * off.x + off.z * off.z;
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = k;
                    }
                }
                return best;
            }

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

        const float PillarClearance = 0.4f;

        // colliders of the map may not exist yet in Awake
        void Start()
        {
            Physics.SyncTransforms();
            foreach (var track in tracks)
            {
                FitGates(track);
                if (track.gates.Length > 0) LabelStart(track.gates[0]);
            }
        }

        /// <summary>Localizes the start / finish arch's "Label" TextMeshes (the scene is baked in one language).</summary>
        public static void LabelStart(Transform gate)
        {
            if (!gate) return;
            foreach (Transform part in gate)
            {
                if (part.name != "Label" || !part.GetComponent<TextMesh>()) continue;
                var loc = part.GetComponent<Localization.LocTextMesh>();
                if (!loc) loc = part.gameObject.AddComponent<Localization.LocTextMesh>();
                loc.Key = "sign.race.startfinish";
            }
        }

        // widens each gate past the road's edge and strips pillar colliders, so wide stretches don't put pillars on the road
        static void FitGates(Track track)
        {
            if (track.gateHalfWidths.Length < track.gates.Length) Array.Resize(ref track.gateHalfWidths, track.gates.Length);
            for (int i = 0; i < track.gates.Length; i++)
            {
                var gate = track.gates[i];
                if (!gate) continue;
                float road = RoadHalfWidth(gate);
                float half = road > 0f ? road + PillarClearance : track.gateHalfWidths[i];
                if (half <= 0f) half = 9f;
                track.gateHalfWidths[i] = half;
                foreach (Transform part in gate)
                {
                    if (part.name == "Pillar")
                    {
                        var at = part.localPosition;
                        part.localPosition = new Vector3(Mathf.Sign(at.x) * half, at.y, at.z);
                        foreach (var collider in part.GetComponentsInChildren<Collider>()) Destroy(collider);
                    }
                    else if (part.name == "Banner")
                    {
                        var size = part.localScale;
                        part.localScale = new Vector3(half * 2f + 0.5f, size.y, size.z);
                    }
                }
            }
        }

        /// <summary>Wider side's reach of the ROAD_ surfaces from the gate centre; 0 if no road is under it.</summary>
        public static float RoadHalfWidth(Transform gate)
        {
            Vector3 right = Vector3.ProjectOnPlane(gate.right, Vector3.up).normalized;
            Vector3 along = Vector3.ProjectOnPlane(gate.forward, Vector3.up).normalized;
            float widest = 0f;
            foreach (float side in new[] { -1f, 1f })
            {
                // a seam between road pieces lets one ray slip through, so the edge is 1.5 m of misses
                float edge = 0f;
                int misses = 0;
                for (float d = 0.5f; d <= 30f && misses < 3; d += 0.5f)
                {
                    Vector3 p = gate.position + right * (side * d);
                    float y = gate.position.y;
                    if (OnRoad(p, y) || OnRoad(p + along * 0.6f, y) || OnRoad(p - along * 0.6f, y))
                    {
                        edge = d;
                        misses = 0;
                    }
                    else misses++;
                }
                if (edge > 0f)
                    for (float d = edge + 0.1f; d < edge + 0.5f; d += 0.1f)
                    {
                        Vector3 p = gate.position + right * (side * d);
                        if (OnRoad(p, gate.position.y) || OnRoad(p + along * 0.6f, gate.position.y) || OnRoad(p - along * 0.6f, gate.position.y))
                            edge = d;
                    }
                widest = Mathf.Max(widest, edge);
            }
            return widest;
        }

        static readonly RaycastHit[] Hits = new RaycastHit[16];

        static bool OnRoad(Vector3 point, float roadY)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up * 3f, Vector3.down, Hits, 6f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (Hits[i].collider.name.StartsWith("ROAD_") && Mathf.Abs(Hits[i].point.y - roadY) < 2.5f) return true;
            return false;
        }

        public int Count => tracks.Length;

        public void SetTracks(params Track[] value) => tracks = value ?? Array.Empty<Track>();
        public System.Collections.Generic.IReadOnlyList<Track> Tracks => tracks;

        /// <summary>Random track, not the last pick if there is another.</summary>
        public Track Pick()
        {
            var candidates = Array.FindAll(tracks, t => t.gates.Length > 0);
            if (candidates.Length == 0) return null;
            var pool = candidates.Length > 1 ? Array.FindAll(candidates, t => t != lastPicked) : candidates;
            lastPicked = pool[UnityEngine.Random.Range(0, pool.Length)];
            return lastPicked;
        }

        /// <summary>The track whose gates are closest to the position (what clients race on).</summary>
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

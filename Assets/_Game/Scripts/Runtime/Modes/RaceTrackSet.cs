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

        const float PillarClearance = 0.4f; // the pillar's centre past the road's edge (it is 0.6 m across)

        // Every collider is in the world by now (in Awake the map's may not be yet).
        void Start()
        {
            Physics.SyncTransforms();
            foreach (var track in tracks)
            {
                FitGates(track);
                if (track.gates.Length > 0) LabelStart(track.gates[0]);
            }
        }

        /// <summary>
        /// The start / finish arch's lettering (its "Label" TextMeshes) in this machine's language, kept so when the
        /// language changes: the scene was baked with one language's text.
        /// </summary>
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

        /// <summary>
        /// The gates' pillars stand off the road, never on it, and nothing in them stops a car: each gate is widened
        /// to the road's edge (its widest side, measured on the road's surface), its banner with it, and the pillars
        /// lose their colliders. On a wide stretch (the start straight, a run-off) they used to stand in the road.
        /// </summary>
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
                        part.localScale = new Vector3(half * 2f + 0.5f, size.y, size.z); // its ends inside the pillars, not flush with their sides
                    }
                }
            }
        }

        /// <summary>
        /// How far the road (the track model's ROAD_ surfaces, shoulders included) reaches either side of a gate's
        /// centre, the wider side; 0 where no road is found under it.
        /// </summary>
        public static float RoadHalfWidth(Transform gate)
        {
            Vector3 right = Vector3.ProjectOnPlane(gate.right, Vector3.up).normalized;
            Vector3 along = Vector3.ProjectOnPlane(gate.forward, Vector3.up).normalized;
            float widest = 0f;
            foreach (float side in new[] { -1f, 1f })
            {
                // Out from the middle until the road has stopped for a metre and a half (a seam between the road's
                // pieces, where one ray slips through, is not its edge); a little ahead and behind the line too, as
                // wide as a pillar stands.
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
                // The last half metre to a tenth.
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

        /// <summary>The tracks, replaced (the procedural track generator fills a set this way).</summary>
        public void SetTracks(params Track[] value) => tracks = value ?? Array.Empty<Track>();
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

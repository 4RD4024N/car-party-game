using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Helpers for the combat race's modelled courses: gate widths and centre lines from ArtSource/Tracks.</summary>
    public static partial class PrototypeBuilder
    {
        const float TrackRoundTime = 240f;
        const int TrackLaps = 1;
        const float TrackCameraRange = 1500f;

        // pillars just inside the walls, 6-11 m from the centre
        static float GateHalfWidth(Pose gate, Transform track)
        {
            Vector3 origin = gate.position + Vector3.up * 1f;
            Vector3 right = gate.rotation * Vector3.right;
            float nearest = float.MaxValue;
            foreach (float side in new[] { -1f, 1f })
                foreach (var hit in Physics.RaycastAll(origin, right * side, 20f, ~0, QueryTriggerInteraction.Ignore))
                    if (!hit.rigidbody && hit.transform.IsChildOf(track) && hit.normal.y < 0.5f)
                        nearest = Mathf.Min(nearest, hit.distance);
            return nearest < float.MaxValue ? Mathf.Clamp(nearest - 0.7f, 6f, 11f) : 9f;
        }

        [System.Serializable]
        class TrackPathFile
        {
            public float[] gates;
            public float[] path;
        }

        // path.json is in Blender coordinates; mapped into the scene by matching gate points to the markers
        static Vector3[] LoadTrackPath(string model, Vector3[] gateMarkers)
        {
            string file = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", "Tracks", model + ".path.json"));
            if (!File.Exists(file))
            {
                Debug.LogWarning($"[CarParty] No centre line for {model} ({file}); bots drive gate to gate.");
                return System.Array.Empty<Vector3>();
            }
            var data = JsonUtility.FromJson<TrackPathFile>(File.ReadAllText(file));
            var gates = Triples(data.gates);
            var path = Triples(data.path);
            if (gates.Length != gateMarkers.Length)
            {
                Debug.LogWarning($"[CarParty] {model}.path.json has {gates.Length} gates, the model {gateMarkers.Length}; re-export it.");
                return System.Array.Empty<Vector3>();
            }

            // the import flips the ground plane some way: try every flip, keep the one that lands gates on markers
            System.Func<Vector3, Vector3> best = null;
            float bestError = float.MaxValue;
            foreach (bool swap in new[] { false, true })
                foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        Vector3 Map(Vector3 b) => swap ? new Vector3(sx * b.y, b.z, sz * b.x) : new Vector3(sx * b.x, b.z, sz * b.y);
                        Vector3 offset = Vector3.zero;
                        for (int i = 0; i < gates.Length; i++) offset += gateMarkers[i] - Map(gates[i]);
                        offset /= gates.Length;
                        float error = 0f;
                        for (int i = 0; i < gates.Length; i++) error = Mathf.Max(error, Vector3.Distance(gateMarkers[i], Map(gates[i]) + offset));
                        if (error < bestError)
                        {
                            bestError = error;
                            var o = offset;
                            best = b => Map(b) + o;
                        }
                    }
            if (bestError > 1f)
            {
                Debug.LogWarning($"[CarParty] {model}'s centre line doesn't fit its gates ({bestError:0.0} m off); bots drive gate to gate.");
                return System.Array.Empty<Vector3>();
            }
            return path.Select(best).ToArray();
        }

        static Vector3[] Triples(float[] values)
        {
            var points = new Vector3[(values?.Length ?? 0) / 3];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector3(values[3 * i], values[3 * i + 1], values[3 * i + 2]);
            return points;
        }

        static int ClosestIndex(Vector3[] path, Vector3 point)
        {
            int best = 0;
            for (int i = 1; i < path.Length; i++)
                if ((path[i] - point).sqrMagnitude < (path[best] - point).sqrMagnitude) best = i;
            return best;
        }
    }
}

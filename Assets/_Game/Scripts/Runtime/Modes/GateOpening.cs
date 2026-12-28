using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The hole in a gate that cars drive through, as its arch was built (RaceGateKit): a gate counts only through here, not beside or over it.</summary>
    public class GateOpening : MonoBehaviour
    {
        // a car's middle dips under the road's height on a crest or a bank
        const float Under = 3f;

        /// <summary>From the gate's middle to the insides of its legs, and up to the underside of its beam (m).</summary>
        public float left, right, top;

        /// <summary>A point on the gate's plane (gate space) lies in the opening.</summary>
        public bool Holds(Vector3 local) => local.x > -left && local.x < right && local.y > -Under && local.y < top;

        /// <summary>Drove through between two looks, either way; <paramref name="forward"/>: only the way the gate faces.</summary>
        public bool Crossed(Vector3 from, Vector3 to, bool forward = false) =>
            Meets(transform, from, to, out var at, out bool ahead) && (ahead || !forward) && Holds(at);

        /// <summary>Where the way between two looks meets the gate's plane (gate space), if it does.</summary>
        public static bool Meets(Transform gate, Vector3 from, Vector3 to, out Vector3 at, out bool ahead)
        {
            Vector3 a = gate.InverseTransformPoint(from), b = gate.InverseTransformPoint(to);
            ahead = b.z >= 0f;
            at = default;
            if (a.z >= 0f == ahead) return false;
            at = Vector3.Lerp(a, b, a.z / (a.z - b.z));
            return true;
        }
    }
}

using System;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What a generated combat map tells the combat race beyond its <see cref="RaceTrackSet"/> (on the same object): where
    /// the power-up boxes go, the boost pads, and the road's corridor for the off-course check. All in world space.
    /// Maps without it play as before (boxes in rows along the path, no pads, no corridor).
    /// </summary>
    [DisallowMultipleComponent]
    public class CombatTrackData : MonoBehaviour
    {
        public enum SpotKind : byte
        {
            Row = 0,     // one of a row across the road
            Reward = 1,  // alone, somewhere that costs: before a squeeze, over a crest
        }

        [Serializable]
        public struct Spot
        {
            public Vector3 position;
            public SpotKind kind;
            [Tooltip("Hangs where it is (over a crest) instead of standing on the ground.")]
            public bool airborne;
        }

        [Serializable]
        public struct Pad
        {
            public Vector3 position;
            public Vector3 forward;
            public float halfLength, halfWidth;
        }

        /// <summary>A box a car has fallen into (under a bridge): it goes back to its last gate, as a fall below the map would.</summary>
        [Serializable]
        public struct FallBox
        {
            public Vector3 centre;
            public Vector3 halfSize;  // across, up, along
            public Vector3 forward;
        }

        [SerializeField] Spot[] spots = Array.Empty<Spot>();
        [SerializeField] FallBox[] falls = Array.Empty<FallBox>();
        [SerializeField] Pad[] pads = Array.Empty<Pad>();
        [Tooltip("The road's middle every few metres, with the half width out to its shoulder there.")]
        [SerializeField] Vector3[] corridor = Array.Empty<Vector3>();
        [SerializeField] float[] corridorHalfWidth = Array.Empty<float>();

        public Spot[] Spots => spots;
        public Pad[] Pads => pads;

        public void Set(Spot[] boxSpots, Pad[] boostPads, Vector3[] middle, float[] halfWidths, FallBox[] fallBoxes = null)
        {
            falls = fallBoxes ?? Array.Empty<FallBox>();
            spots = boxSpots ?? Array.Empty<Spot>();
            pads = boostPads ?? Array.Empty<Pad>();
            corridor = middle ?? Array.Empty<Vector3>();
            corridorHalfWidth = halfWidths ?? Array.Empty<float>();
        }

        public bool HasCorridor => corridor.Length > 1 && corridorHalfWidth.Length == corridor.Length;

        /// <summary>How far past the road's edge a point is (m, flat; negative on the road). Infinity without a corridor.</summary>
        public float PastRoad(Vector3 point)
        {
            if (!HasCorridor) return float.PositiveInfinity;
            float best = float.PositiveInfinity;
            for (int i = 0; i < corridor.Length; i++)
            {
                float dx = point.x - corridor[i].x, dz = point.z - corridor[i].z;
                float d = Mathf.Sqrt(dx * dx + dz * dz) - corridorHalfWidth[i];
                if (d < best) best = d;
            }
            return best;
        }

        public bool HasFalls => falls.Length > 0;

        /// <summary>Whether a point is inside a fall box.</summary>
        public bool Fallen(Vector3 point)
        {
            foreach (var box in falls)
            {
                var local = point - box.centre;
                var forward = box.forward.sqrMagnitude > 1e-4f ? box.forward.normalized : Vector3.forward;
                var right = Vector3.Cross(Vector3.up, forward).normalized;
                if (Mathf.Abs(local.y) <= box.halfSize.y && Mathf.Abs(Vector3.Dot(local, right)) <= box.halfSize.x
                    && Mathf.Abs(Vector3.Dot(local, forward)) <= box.halfSize.z)
                    return true;
            }
            return false;
        }

        /// <summary>The pad a point is on, or -1.</summary>
        public int PadAt(Vector3 point)
        {
            for (int i = 0; i < pads.Length; i++)
            {
                var pad = pads[i];
                var local = point - pad.position;
                if (Mathf.Abs(local.y) > 2.5f) continue;
                var right = Vector3.Cross(Vector3.up, pad.forward).normalized;
                if (Mathf.Abs(Vector3.Dot(local, pad.forward)) <= pad.halfLength && Mathf.Abs(Vector3.Dot(local, right)) <= pad.halfWidth)
                    return i;
            }
            return -1;
        }
    }
}

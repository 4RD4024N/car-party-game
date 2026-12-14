using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The race tracks' chequered arch (RaceGateKit) over a party route's start or finish line: one gate for every mode. Looks only.</summary>
    public static class PartyGate
    {
        /// <summary>
        /// Arch across the route at <paramref name="middle"/> (the ground's height there), its legs <paramref name="half"/> metres either side,
        /// <paramref name="facing"/> the way to drive. False without the kit's look: the caller then builds its own gate.
        /// </summary>
        public static bool Chequered(Transform root, string name, Vector3 middle, Quaternion facing, float half)
        {
            var look = RaceGateLook.Instance;
            if (!look || !look.sign) return false;
            var gate = new GameObject(name).transform;
            gate.SetParent(root, false);
            gate.SetPositionAndRotation(middle, facing);
            // the kit feels for the ground under each leg
            Physics.SyncTransforms();
            RaceGateKit.Arch(gate, 0, half, half);
            return true;
        }
    }
}

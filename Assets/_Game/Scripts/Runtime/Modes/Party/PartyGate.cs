using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The race tracks' chequered arch (RaceGateKit) over a party route's start or finish line: one gate for every mode. Looks only.</summary>
    public static class PartyGate
    {
        /// <summary>Arch across the route at middle, legs half metres either side, facing the way to drive; false without the kit's look</summary>
        public static bool Chequered(Transform root, string name, Vector3 middle, Quaternion facing, float half)
        {
            var look = RaceGateLook.Instance;
            if (!look || !look.sign) return false;
            var gate = new GameObject(name).transform;
            gate.SetParent(root, false);
            gate.SetPositionAndRotation(middle, facing);
            Physics.SyncTransforms();
            RaceGateKit.Arch(gate, 0, half, half);
            return true;
        }
    }
}

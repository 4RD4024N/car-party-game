using System;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>A box a car has fallen into (local to the generator): its middle, half sizes and heading.</summary>
    [Serializable]
    public struct FallZone
    {
        public Vector3 centre;
        public Vector3 halfSize;   // across, up, along
        public Vector3 forward;
    }
}

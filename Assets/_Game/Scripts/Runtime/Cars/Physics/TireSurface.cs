using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Explicit grip for raycast tyres. Put on a road collider or its parent;
    /// chassis PhysicsMaterials do not describe tyre grip. Untagged roads use 1.</summary>
    public sealed class TireSurface : MonoBehaviour
    {
        [Range(.05f, 2f)] public float grip = 1f;
        public float Grip => float.IsFinite(grip) ? Mathf.Clamp(grip, .05f, 2f) : 1f;
    }
}

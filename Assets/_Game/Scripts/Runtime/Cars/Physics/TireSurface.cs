using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Grip for raycast tyres, on a road collider or its parent (PhysicsMaterials don't describe tyre grip). Untagged: 1.</summary>
    public sealed class TireSurface : MonoBehaviour
    {
        [Range(.05f, 2f)] public float grip = 1f;
        public float Grip => float.IsFinite(grip) ? Mathf.Clamp(grip, .05f, 2f) : 1f;
    }
}

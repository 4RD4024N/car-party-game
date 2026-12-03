using UnityEngine;

namespace CarParty.Surfaces
{
    /// <summary>Optional per-scene override of ground handling; 0 makes every floor drive alike (sound and look stay).</summary>
    [DisallowMultipleComponent]
    public class DriveSurfaceScene : MonoBehaviour
    {
        [Tooltip("How much the grounds change the handling in this scene (0: not at all; 1: fully).")]
        [Range(0f, 1f)] [SerializeField] float physicsStrength = 1f;

        static DriveSurfaceScene active;

        public static float PhysicsStrength => active ? active.physicsStrength : DriveSurfaceRegistry.Instance.physicsStrength;

        void OnEnable() => active = this;

        void OnDisable()
        {
            if (active == this) active = null;
        }
    }
}

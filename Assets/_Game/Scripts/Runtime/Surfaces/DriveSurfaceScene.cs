using UnityEngine;

namespace CarParty.Surfaces
{
    /// <summary>
    /// A scene's own say over the grounds (one per scene, optional): how much they change the handling here. A party
    /// arena whose balance needs every floor to drive alike turns it down to 0; its grounds still look and sound
    /// themselves.
    /// </summary>
    [DisallowMultipleComponent]
    public class DriveSurfaceScene : MonoBehaviour
    {
        [Tooltip("How much the grounds change the handling in this scene (0: not at all; 1: fully).")]
        [Range(0f, 1f)] [SerializeField] float physicsStrength = 1f;

        static DriveSurfaceScene active;

        /// <summary>The handling strength in force now: the scene's, else the registry's.</summary>
        public static float PhysicsStrength => active ? active.physicsStrength : DriveSurfaceRegistry.Instance.physicsStrength;

        void OnEnable() => active = this;

        void OnDisable()
        {
            if (active == this) active = null;
        }
    }
}

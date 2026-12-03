using UnityEngine;

namespace CarParty.Surfaces
{
    /// <summary>Marks a collider's ground for <see cref="DriveSurfaces"/>, beating name and colour guesses; covers children.</summary>
    [DisallowMultipleComponent]
    public class DriveSurfaceTag : MonoBehaviour
    {
        [SerializeField] DriveSurface surface;

        public DriveSurface Surface
        {
            get => surface;
            set
            {
                surface = value;
                DriveSurfaces.Forget();
            }
        }

        public static DriveSurfaceTag Set(GameObject go, DriveSurface surface)
        {
            if (!go.TryGetComponent(out DriveSurfaceTag tag)) tag = go.AddComponent<DriveSurfaceTag>();
            tag.Surface = surface;
            return tag;
        }
    }

    /// <summary>For colliders whose ground varies by spot (painted terrain); asked per contact. Put it next to the collider.</summary>
    public interface IDriveSurfaceProvider
    {
        /// <summary>Null falls back to the usual guess.</summary>
        DriveSurface SurfaceAt(Vector3 point);
    }
}

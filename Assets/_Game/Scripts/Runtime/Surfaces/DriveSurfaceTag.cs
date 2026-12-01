using UnityEngine;

namespace CarParty.Surfaces
{
    /// <summary>
    /// Says which ground a collider is for the tyres (<see cref="DriveSurfaces"/>): beats every name and colour guess.
    /// On a parent it covers every collider below. Map builders and hand-made maps put it on special ground.
    /// </summary>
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

        /// <summary>Tags <paramref name="go"/> (adding the tag if it has none) and returns the tag.</summary>
        public static DriveSurfaceTag Set(GameObject go, DriveSurface surface)
        {
            if (!go.TryGetComponent(out DriveSurfaceTag tag)) tag = go.AddComponent<DriveSurfaceTag>();
            tag.Surface = surface;
            return tag;
        }
    }

    /// <summary>
    /// A collider whose ground changes from spot to spot (a terrain painted with sand and grass, a track with a painted
    /// mask): asked at every contact instead of once per collider. Put a component implementing it next to the collider.
    /// </summary>
    public interface IDriveSurfaceProvider
    {
        /// <summary>The ground at <paramref name="point"/> (world), or null to fall back to the usual guess.</summary>
        DriveSurface SurfaceAt(Vector3 point);
    }
}

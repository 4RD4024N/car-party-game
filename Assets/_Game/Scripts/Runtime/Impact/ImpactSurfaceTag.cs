using UnityEngine;

namespace CarParty.Impact
{
    /// <summary>
    /// Says what an object is made of, for the hits on it (<see cref="ImpactSurfaces"/>): beats every guess. The map
    /// builders put it on props and special pieces; on a parent it covers every collider below.
    /// </summary>
    [DisallowMultipleComponent]
    public class ImpactSurfaceTag : MonoBehaviour
    {
        [SerializeField] ImpactSurface surface = ImpactSurface.Concrete;

        public ImpactSurface Surface
        {
            get => surface;
            set => surface = value;
        }

        /// <summary>Tags <paramref name="go"/> (adding the tag if it has none) and returns the tag.</summary>
        public static ImpactSurfaceTag Set(GameObject go, ImpactSurface surface)
        {
            if (!go.TryGetComponent(out ImpactSurfaceTag tag)) tag = go.AddComponent<ImpactSurfaceTag>();
            tag.surface = surface;
            return tag;
        }
    }
}

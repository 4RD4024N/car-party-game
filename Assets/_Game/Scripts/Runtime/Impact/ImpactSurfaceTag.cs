using UnityEngine;

namespace CarParty.Impact
{
    /// <summary>Says what an object is made of for hits on it (beats every guess); map builders put it on props, on a parent it covers all colliders below.</summary>
    [DisallowMultipleComponent]
    public class ImpactSurfaceTag : MonoBehaviour
    {
        [SerializeField] ImpactSurface surface = ImpactSurface.Concrete;

        public ImpactSurface Surface
        {
            get => surface;
            set => surface = value;
        }

        /// <summary>Tags go (adding the tag if none) and returns it.</summary>
        public static ImpactSurfaceTag Set(GameObject go, ImpactSurface surface)
        {
            if (!go.TryGetComponent(out ImpactSurfaceTag tag)) tag = go.AddComponent<ImpactSurfaceTag>();
            tag.surface = surface;
            return tag;
        }
    }
}

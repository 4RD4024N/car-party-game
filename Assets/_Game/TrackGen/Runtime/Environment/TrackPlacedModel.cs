using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Marks a modelled prefab the generator placed (a venue's stands, garages, masts): its meshes are assets, shared by
    /// every copy, so clearing the track destroys the object but never the meshes.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class TrackPlacedModel : MonoBehaviour
    {
        public static bool Owns(Component c) => c.GetComponentInParent<TrackPlacedModel>(true);
    }
}

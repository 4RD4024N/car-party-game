using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>Sits next to a road chunk's collider; the ground at a contact point is the band the surface map finds.</summary>
    [DisallowMultipleComponent]
    public class TrackDriveSurfaceProvider : MonoBehaviour, IDriveSurfaceProvider
    {
        [SerializeField] TrackSurfaceMap map;
        [SerializeField] TrackDriveSurfaces surfaces;

        public void Set(TrackSurfaceMap surfaceMap, TrackDriveSurfaces owner)
        {
            map = surfaceMap;
            surfaces = owner;
        }

        public DriveSurface SurfaceAt(Vector3 point)
        {
            if (!map || !surfaces) return null;
            return map.TryGetBand(point, out var band, out _, out _) ? surfaces.SurfaceFor(band) : null;
        }
    }
}

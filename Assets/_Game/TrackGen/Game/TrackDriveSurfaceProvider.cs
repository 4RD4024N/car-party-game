using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>
    /// On a road chunk (next to its collider, where <see cref="DriveSurfaces"/> looks): the ground at a contact point is the
    /// band the track's surface map finds there.
    /// </summary>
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

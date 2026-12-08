using CarParty.Surfaces;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen.Game
{
    /// <summary>Sits next to a road chunk's collider: the band under a contact point, and for the road its sample's surface.</summary>
    [DisallowMultipleComponent]
    public class CombatDriveSurfaceProvider : MonoBehaviour, IDriveSurfaceProvider
    {
        [SerializeField] TrackSurfaceMap map;
        [SerializeField] CombatRoadSurfaces surfaces;
        [SerializeField] CombatDriveSurfaces owner;

        public void Set(TrackSurfaceMap surfaceMap, CombatRoadSurfaces roadSurfaces, CombatDriveSurfaces drive)
        {
            map = surfaceMap;
            surfaces = roadSurfaces;
            owner = drive;
        }

        public DriveSurface SurfaceAt(Vector3 point)
        {
            if (!map || !owner) return null;
            if (!map.TryGetBand(point, out var band, out _, out int sample)) return null;
            switch (band)
            {
                case BandType.Gravel: return owner.Shoulder;
                case BandType.Grass: return owner.Land;
                default: return owner.Road(surfaces ? surfaces.At(sample) : RoadSurface.Asphalt);
            }
        }
    }
}

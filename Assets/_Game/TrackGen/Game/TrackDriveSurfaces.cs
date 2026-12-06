using System.Collections.Generic;
using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>Maps track bands to the game's drive surfaces; the only place the generator meets the game.</summary>
    [DisallowMultipleComponent]
    public class TrackDriveSurfaces : MonoBehaviour, ITrackBuildStep
    {
        [Tooltip("Empty: the registry's ground of the usual name (Asphalt, Kerb, Grass, Gravel).")]
        [SerializeField] DriveSurface asphalt, edgeLine, kerb, grass, gravel, runoff;

        public void OnTrackBuilt(TrackGenerator generator, TrackBuildResult result, IReadOnlyList<GameObject> roadChunks)
        {
            var map = generator.GetComponentInChildren<TrackSurfaceMap>(true);
            foreach (var chunk in roadChunks)
            {
                if (!chunk.TryGetComponent(out TrackDriveSurfaceProvider provider))
                    provider = chunk.AddComponent<TrackDriveSurfaceProvider>();
                provider.Set(map, this);
            }
            // land past the barriers drives like grass even where painted rock or dirt
            if (result.terrain) DriveSurfaceTag.Set(result.terrain.gameObject, SurfaceFor(BandType.Grass));
            var pitLane = generator.transform.Find($"{TrackGenerator.GeneratedRootName}/{TrackGenerator.RoadRootName}/{TrackGenerator.PitLaneName}");
            if (pitLane) DriveSurfaceTag.Set(pitLane.gameObject, SurfaceFor(BandType.Asphalt));
            TrackVenueAtmosphere.Apply(generator);
            DriveSurfaces.Forget(); // cached grounds of the old colliders are stale
        }

        public DriveSurface SurfaceFor(BandType band)
        {
            switch (band)
            {
                case BandType.Asphalt: return Pick(asphalt, "Asphalt");
                case BandType.EdgeLine: return edgeLine ? edgeLine : Pick(asphalt, "Asphalt");
                case BandType.Kerb: return Pick(kerb, "Kerb");
                case BandType.Grass: return Pick(grass, "Grass");
                case BandType.Gravel: return Pick(gravel, "Gravel");
                case BandType.Runoff: return runoff ? runoff : Pick(asphalt, "Asphalt");
                default: return null;
            }
        }

        static DriveSurface Pick(DriveSurface chosen, string name) =>
            chosen ? chosen : DriveSurfaceRegistry.Instance ? DriveSurfaceRegistry.Instance.Find(name) : null;
    }
}

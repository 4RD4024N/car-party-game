using System.Collections.Generic;
using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>
    /// Ties a generated track to the game's surface physics (<see cref="DriveSurfaces"/>): which ground each band is, and a
    /// provider on every road chunk so each tyre gets the band under it (asphalt, kerb, grass, gravel) rather than one ground
    /// for the whole mesh. Put it on the generator's GameObject; it runs after every build.
    /// <para>
    /// This is the only place the generator meets the game: the generator's own assembly knows nothing of
    /// <see cref="DriveSurface"/>, so it stays usable on its own.
    /// </para>
    /// </summary>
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
            // The land past the barriers drives like grass (where its paint is rock or dirt too: it is off the track).
            if (result.terrain) DriveSurfaceTag.Set(result.terrain.gameObject, SurfaceFor(BandType.Grass));
            DriveSurfaces.Forget(); // the grounds learned for the old chunks' colliders are stale
        }

        /// <summary>The game's ground for a band (null off the track: the caller falls back to its usual guess).</summary>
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

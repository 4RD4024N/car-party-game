using CarParty.Surfaces;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen.Game
{
    /// <summary>Gives the built road and land the game's drive surfaces: asphalt or dirt road, gravel shoulder, grass land.</summary>
    [DisallowMultipleComponent]
    public class CombatDriveSurfaces : MonoBehaviour, ICombatBuildStep
    {
        [Tooltip("Empty: the registry's ground of the usual name (Asphalt, Dirt, Gravel, Grass).")]
        [SerializeField] DriveSurface asphalt, dirt, shoulder, land;

        public void OnCombatBuilt(CombatBuild build)
        {
            var map = build.root.GetComponent<TrackSurfaceMap>();
            var surfaces = build.root.GetComponent<CombatRoadSurfaces>();
            foreach (var chunk in build.roadChunks)
            {
                if (!chunk.TryGetComponent(out CombatDriveSurfaceProvider provider))
                    provider = chunk.AddComponent<CombatDriveSurfaceProvider>();
                provider.Set(map, surfaces, this);
            }
            if (build.terrain) DriveSurfaceTag.Set(build.terrain.gameObject, Land);
            DriveSurfaces.Forget(); // cached grounds of the old colliders are stale
        }

        public DriveSurface Road(RoadSurface surface) => surface == RoadSurface.Dirt ? Pick(dirt, "Dirt") : Pick(asphalt, "Asphalt");
        public DriveSurface Shoulder => Pick(shoulder, "Gravel");
        public DriveSurface Land => Pick(land, "Grass");

        static DriveSurface Pick(DriveSurface chosen, string name) =>
            chosen ? chosen : DriveSurfaceRegistry.Instance ? DriveSurfaceRegistry.Instance.Find(name) : null;
    }
}

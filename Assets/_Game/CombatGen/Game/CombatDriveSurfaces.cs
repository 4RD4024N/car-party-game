using CarParty.Surfaces;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen.Game
{
    /// <summary>
    /// Gives the built road and land the game's drive surfaces: asphalt or dirt road, the road style's shoulder ground
    /// (gravel unless it says sand, dirt...), and the land by the layer painted where the tyre is (<see cref="CombatTerrainSurfaces"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public class CombatDriveSurfaces : MonoBehaviour, ICombatBuildStep
    {
        [Tooltip("Empty: the registry's ground of the usual name (Asphalt, Dirt, Gravel, Grass).")]
        [SerializeField] DriveSurface asphalt, dirt, shoulder, land;

        string shoulderGround;

        public void OnCombatBuilt(CombatBuild build)
        {
            var style = build.plan?.definition ? build.plan.definition.roadStyle : null;
            shoulderGround = style && !string.IsNullOrEmpty(style.shoulderGround) ? style.shoulderGround : null;
            var map = build.root.GetComponent<TrackSurfaceMap>();
            var surfaces = build.root.GetComponent<CombatRoadSurfaces>();
            foreach (var chunk in build.roadChunks)
            {
                if (!chunk.TryGetComponent(out CombatDriveSurfaceProvider provider))
                    provider = chunk.AddComponent<CombatDriveSurfaceProvider>();
                provider.Set(map, surfaces, this);
            }
            if (build.terrain)
            {
                // a fixed tag would beat the per-spot answer: the painted layers decide, the land's surface where they don't
                if (build.terrain.TryGetComponent(out DriveSurfaceTag tag)) DestroyImmediate(tag);
                if (!build.terrain.TryGetComponent(out CombatTerrainSurfaces painted))
                    painted = build.terrain.gameObject.AddComponent<CombatTerrainSurfaces>();
                painted.Set(build.terrain, Land);
            }
            DriveSurfaces.Forget(); // cached grounds of the old colliders are stale
        }

        public DriveSurface Road(RoadSurface surface) => surface == RoadSurface.Dirt ? Pick(dirt, "Dirt") : Pick(asphalt, "Asphalt");
        public DriveSurface Shoulder => Pick(shoulder, shoulderGround ?? "Gravel");
        public DriveSurface Land => Pick(land, "Grass");

        static DriveSurface Pick(DriveSurface chosen, string name) =>
            chosen ? chosen : DriveSurfaceRegistry.Instance ? DriveSurfaceRegistry.Instance.Find(name) : null;
    }
}

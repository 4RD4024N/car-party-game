using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>What a build made in the scene, for pieces, build steps and the editor's report.</summary>
    public class CombatBuild
    {
        public CombatPlan plan;
        public CombatTrackGenerator generator;
        public Transform root;
        public readonly List<GameObject> roadChunks = new();
        public TrackTerrainBuilder land;
        public Terrain terrain;
        /// <summary>The sea along one side, where the map has one (known once the land is).</summary>
        public CombatSea sea;
        public Occupancy occupancy = new();
        public readonly List<(GameObject thing, string role)> props = new();
        /// <summary>Meshes and the like that pieces and steps made, so the generator destroys them with the build.</summary>
        public readonly List<Object> made = new();
        public int edgeTrees;
        /// <summary>Colliders given to the biome's own trees and rocks near the road.</summary>
        public int scatterColliders;
        /// <summary>Per sample: 80 m ahead in view (the sight-line rule fills it); the share of the lap and the longest open run (s).</summary>
        public bool[] sightOpen;
        public float sightShare, sightLongestOpen;
        /// <summary>Ways across the land that beat the road, found and blocked with rocks.</summary>
        public List<(Vector3 from, Vector3 to)> cornerCuts = new();
        public int scatterCount;
        public int vertexCount, triangleCount;
        public readonly List<(string stage, double ms)> stageTimes = new();
        public double milliseconds;
    }

    /// <summary>Runs after each build when put on the generator's GameObject: how the game hooks in (surfaces, race data).</summary>
    public interface ICombatBuildStep
    {
        void OnCombatBuilt(CombatBuild build);
    }
}

using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>Everything a combat map is made from: the seed and the settings of each stage. The map itself is never saved.</summary>
    [CreateAssetMenu(menuName = "Car Party/Combat Generator/Track", fileName = "CombatTrack")]
    public class CombatTrackDefinition : ScriptableObject
    {
        [Tooltip("Same seed, same map, on every machine.")]
        public int seed = 1;

        public SkeletonSettings skeleton = new();
        public RoadWidthSettings widths = new();
        public ShoulderSettings shoulder = new();
        public RoadSurfaceSettings surface = new();
        public EdgeSettings edges = new();

        [Tooltip("Set pieces wished for, in lap order; placed where the lap suits them.")]
        public CombatRecipe recipe;
        [Tooltip("Pieces placed by hand instead of the recipe (when not empty).")]
        public List<PieceSpan> pieces = new();
        [Tooltip("What bridges cross: a valley, a lake, or either (a lake only where no other road comes near).")]
        public BridgeLook bridgeLook = BridgeLook.Auto;
        [Tooltip("Scales every jump's crest: tuned against the real cars once they are driven.")]
        [Range(0.3f, 2f)] public float jumpTuning = 1f;

        [Header("TrackGen stages")]
        public TrackSamplingSettings sampling = new() { spacing = 3f, maxAngleStep = 3f };
        public TrackAnalysisSettings analysis = new();
        public TrackValidationLimits validation = new() { maxGrade = 0.13f, maxBank = 8f };
        public TrackTerrainSettings terrain = new()
        {
            resolution = HeightmapResolution._1025,
            margin = 140f,
            platform = 1f,
            blend = 70f,
            maxSlope = 0.8f,
            amplitude = 22f,
            scale = 520f,
            heightOffset = 4f,
            erosion = 0.35f,
            dirtAroundBarrier = 2.4f,
        };
        public RoadMeshSettings road = new();
        [Tooltip("Gates, grid, fall height and the bots' path (TrackGen's race layout).")]
        public RaceLayoutSettings race = new();

        [Header("Look")]
        [Tooltip("Sun, fog, ambient and sky round the map (off: the Playground's light).")]
        public CombatAtmosphere atmosphere = new();
        [Tooltip("Bridge railings are not drawn from further than this (m), where they are thinner than a pixel; 0: always drawn.")]
        public float railingsGone;
        [Tooltip("Lakes' water for this map (empty: the generator's).")]
        public Material water;
        [Tooltip("A sea along one side (its surface). Where the land falls to it is the terrain's coast settings. Empty: no sea.")]
        public Material sea;
        [Tooltip("The sea lies this far under the lap's lowest road (m).")]
        [Range(1f, 20f)] public float seaBelowRoad = 4f;
        [Tooltip("Boats riding at anchor off the shore, and how many.")]
        public GameObject seaBoat;
        [Range(0, 40)] public int seaBoats;
        [Tooltip("Big scenery from the skin's landmarks, out past the corridor.")]
        [Range(0, 40)] public int landmarks;
        [Tooltip("The road's look and edges (surfaces, shoulder, paint, verge). Empty: the settings above and the generator's materials.")]
        public CombatRoadStyle roadStyle;
        [Tooltip("What grows where and the land's paint (a TrackGen biome).")]
        public TrackBiome biome;
        [Tooltip("How pieces look (null: their own plain fallbacks).")]
        public CombatSkin skin;

        [Tooltip("Trees and rocks come no nearer the shoulder than this (m): the camera needs room, the verge stays open.")]
        [Range(2f, 30f)] public float scatterClearance = 7f;
        [Tooltip("Stones only on ground gentler than this (degrees): they cannot tilt with a slope, so on a steep face they look about to fall.")]
        [Range(5f, 45f)] public float stoneMaxSlope = 22f;
    }
}

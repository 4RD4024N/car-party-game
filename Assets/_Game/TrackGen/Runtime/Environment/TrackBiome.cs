using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    [Serializable]
    public class ScatterRule
    {
        public string name = "Tree";
        [Tooltip("A prefab with a LODGroup (or a plain mesh renderer): it is drawn by the terrain's tree system, instanced.")]
        public GameObject prefab;

        [Tooltip("Size range, in the prefab's own units (a 1 m tall prefab at 10 is a 10 m tree).")]
        public Vector2 scale = new(8f, 14f);

        [Tooltip("Nothing of this kind within this distance of another of anything (m).")]
        [Range(0.5f, 40f)] public float spacing = 6f;

        [Tooltip("Share of the free spots it takes (0..1).")]
        [Range(0f, 1f)] public float density = 0.8f;

        [Tooltip("Not nearer the barrier than this (m), and not further than the max (0: anywhere).")]
        [Range(0f, 100f)] public float minBeyondBarrier = 10f;
        [Range(0f, 1000f)] public float maxBeyondBarrier;

        [Tooltip("Not on ground steeper than this (degrees); thinning out over the steepest third of it.")]
        [Range(0f, 80f)] public float maxSlope = 30f;

        [Tooltip("The most rock the land's paint may show under it or right by it (0..1): low for trees, which never grow " +
                 "out of a bare rock face; 1 for boulders, which belong there.")]
        [Range(0f, 1f)] public float maxRock = 0.2f;

        [Tooltip("Grows in patches: only where a large-scale noise is above this (0: everywhere).")]
        [Range(0f, 0.9f)] public float patchiness = 0.45f;
        [Range(20f, 600f)] public float patchScale = 140f;

        [Tooltip("Tall things stay out of the inside of corners, so drivers can see the exit.")]
        public bool keepOutOfSightlines = true;

        [Tooltip("Sunk into the ground by this share of its height, and on a slope by as much as its uphill edge stands " +
                 "proud (a terrain tree only turns about the vertical, so a rock cannot lean with the slope). For rocks; 0 for trees.")]
        [Range(0f, 0.6f)] public float bury;

        [Tooltip("How much more it likes sloping ground: 0 anywhere alike, 1 mostly on hillsides (rocky outcrops).")]
        [Range(0f, 1f)] public float slopeAffinity;

        [Tooltip("Each one stretched upwards by up to this (1: as modelled). For stones: chunky blocks among flat slabs, and " +
                 "tall enough to still show when a slope buries them.")]
        [Range(1f, 3f)] public float heightVariation = 1f;
    }

    /// <summary>A track's look beyond the barriers: what grows where, the land's paint, the grass.</summary>
    [CreateAssetMenu(menuName = "Car Party/Track Generator/Biome", fileName = "Biome")]
    public class TrackBiome : ScriptableObject
    {
        [Tooltip("Placed largest spacing first, so trees claim room before rocks and bushes fill between.")]
        public List<ScatterRule> scatter = new();

        [Tooltip("Grass, dirt, rock (in that order) for the land's paint. Empty: the track definition's.")]
        public TerrainLayer[] terrainLayers = Array.Empty<TerrainLayer>();

        [Header("Grass")]
        public Texture2D grassTexture;
        public Color grassHealthy = new(0.42f, 0.6f, 0.26f);
        public Color grassDry = new(0.62f, 0.6f, 0.34f);
        [Range(0, 16)] public int grassDensity = 6;
        [Tooltip("Grass where the noise is above this (0: everywhere on grass).")]
        [Range(0f, 0.9f)] public float grassPatchiness = 0.3f;

        [Tooltip("A built venue round the track (lights, pit lane, modelled stands, water, air). Off for plain countryside.")]
        public TrackVenue venue = new();

        public TrackVenue Venue => venue != null && venue.enabled ? venue : null;
    }
}

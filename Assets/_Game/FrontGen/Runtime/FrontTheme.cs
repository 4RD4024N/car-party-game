using System;
using System.Collections.Generic;
using CarParty.Surfaces;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.FrontGen
{
    /// <summary>What closes the strip in, stretch by stretch.</summary>
    public enum BorderKind { Sandbags, Wire, Logs, Trench, Hedgehogs, Rocks }

    /// <summary>A front's country: the shape and paint of its land, what grows on it, what the line is built of and its light. A new country is a new asset, no code.</summary>
    [CreateAssetMenu(menuName = "Car Party/Front Generator/Theme", fileName = "Theme")]
    public class FrontTheme : ScriptableObject
    {
        [Serializable]
        public class Country
        {
            [Tooltip("How high the hills round the strip rise (m), and how far out they are at full height (m).")]
            public float hillHeight = 60f, hillRun = 210f;
            [Tooltip("Size of one hill (m).")]
            public float hillScale = 190f;
            [Tooltip("0 round and soft (dunes) .. 1 sharp ridges.")]
            [Range(0f, 1f)] public float ridges = 0.7f;
            [Tooltip("Flat-topped rocks far out: their height (m; 0 none).")]
            public float mesas;
            [Range(0f, 1.5f)] public float erosion = 0.6f;
            [Tooltip("The strip's own ups and downs: how much it climbs from start to finish, its long swells and its small bumps (m).")]
            public float climb = 8f, swell = 2.2f, bumps = 0.9f;
            [Tooltip("Ground steeper than this shows rock (degrees).")]
            public float rockSlope = 34f;
            [Tooltip("Share of the strip that is bare earth, and how far out past its edge the ground is still trodden (m).")]
            [Range(0f, 1f)] public float bareStrip = 0.85f;
            public float trodden = 9f;
        }

        [Serializable]
        public class Border
        {
            public BorderKind kind;
            [Tooltip("How often it comes up against the others.")]
            public float weight = 1f;
            [Tooltip("Length of one stretch (m).")]
            public Vector2 length = new(24f, 44f);
        }

        [Serializable]
        public class Landmark
        {
            public GameObject prefab;
            [Min(0)] public int count = 1;
            [Tooltip("How far past the edge of the strip (m).")]
            public Vector2 beyond = new(14f, 40f);
            [Tooltip("Room it needs, levelled for it (m, radius).")]
            public float room = 8f;
            public float scale = 1f;
            [Tooltip("Its front to the strip; otherwise any way round.")]
            public bool facesStrip = true;
            [Tooltip("Share of its height sunk into the ground.")]
            [Range(0f, 0.6f)] public float bury;
        }

        [Serializable]
        public class Light
        {
            public Vector3 sunAngles = new(48f, -38f, 0f);
            public Color sunColour = Color.white;
            public float sunIntensity = 1.6f;
            public Color fogColour = new(0.78f, 0.86f, 0.92f);
            public float fogDensity = 0.0011f;
            public Color skyColour = new(0.55f, 0.74f, 0.95f);
            public Color ambientSky = new(0.6f, 0.75f, 1f), ambientEquator = new(0.9f, 0.88f, 0.8f), ambientGround = new(0.4f, 0.4f, 0.38f);
            [Tooltip("The game's SkyStyle: 1 Day, 2 GoldenHour, 3 Dusk, 4 Night, 5 Overcast.")]
            public int skyStyle = 1;
        }

        public Country country = new();
        public List<Border> borders = new();
        public List<Landmark> landmarks = new();
        [Tooltip("Small things in heaps just behind the line: crates, barrels, logs.")]
        public List<GameObject> stores = new();
        [Range(0, 60)] public int storeHeaps = 26;
        [Tooltip("Old shell holes in the land past the line.")]
        [Range(0, 300)] public int shellHoles = 90;
        [Tooltip("Fallen-in trenches the strip runs through, as shallow dips.")]
        [Range(0, 8)] public int oldTrenches = 3;

        [Header("Growth (scatter rules and grass; distances are from the line)")]
        public TrackBiome biome;

        [Header("Materials")]
        public Material land;
        public Material sandbag, sandbagAlt, timber, timberDark, steel, wire;
        [Tooltip("The rocks of a Rocks stretch.")]
        public List<GameObject> rocks = new();

        [Header("Driving")]
        [Tooltip("What the strip drives as.")]
        public DriveSurface surface;
        public Color trail = new(0.2f, 0.14f, 0.09f, 1f), dust = new(0.76f, 0.6f, 0.4f, 1f);

        public Light light = new();
    }
}

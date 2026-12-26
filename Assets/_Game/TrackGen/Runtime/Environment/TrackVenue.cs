using System;
using UnityEngine;

namespace CarParty.TrackGen
{
    public enum VenueSky : byte { Auto, Day, GoldenHour, Dusk, Night }

    /// <summary>Materials a venue paints the track's bands with instead of the generator's own.</summary>
    [Serializable]
    public class VenueBandLook
    {
        [Tooltip("The road's and the pit lane's asphalt. Empty: the generator's.")]
        public Material asphalt;
        public Material kerb, runoff, gravel, grass, edgeLine;
        [Tooltip("The concrete walls (start straight, pit wall). Empty: the generator's.")]
        public Material concreteWall;
    }

    [Serializable]
    public class VenueFloodlights
    {
        public bool enabled = true;
        [Tooltip("A mast, foot at its origin, its lamps facing +z.")]
        public GameObject mast;
        [Range(25f, 200f)] public float spacing = 60f;
        [Tooltip("Past the barrier (m).")]
        [Range(1f, 20f)] public float gap = 5f;
        [Tooltip("Masts on both sides, staggered; off: one side only, alternating where the other is blocked.")]
        public bool bothSides = true;

        [Header("Real lights")]
        [Tooltip("Spot lights from the lamp heads, no shadows. Only this many, spread evenly round the lap (0: lamps only glow).")]
        [Range(0, 64)] public int realLights = 18;
        [Tooltip("Where the lamps are on the mast (m, local: up and towards the road).")]
        public Vector2 lampAt = new(26f, 0.9f);
        public Color colour = new(1f, 0.94f, 0.82f);
        [Tooltip("From 26 m up it takes hundreds to reach the road.")]
        [Range(0f, 6000f)] public float intensity = 900f;
        [Range(20f, 250f)] public float range = 90f;
        [Range(20f, 160f)] public float spotAngle = 95f;
    }

    /// <summary>A venue's pit buildings; where the pit lane runs is the track's own (<see cref="TrackPitSettings"/>).</summary>
    [Serializable]
    public class VenuePit
    {
        [Tooltip("One bay, front at its origin facing +z (the pit lane), BayWidth wide along x.")]
        public GameObject garage;
        [Tooltip("Closes the row's -x end: its wall at x 0, the row on its +x side; mirrored for the other end.")]
        public GameObject garageEnd;
        [Tooltip("Engineers' stands along the pit wall, facing the track.")]
        public GameObject wallStand;
        [Tooltip("Painted on the working lane in front of each bay (its GV_Team slot takes the bay's colour).")]
        public GameObject pitBox;
        [Tooltip("Over the lane at the start and the end of the row of bays; spans x, faces +z down the lane.")]
        public GameObject gantry;
        [Tooltip("The bay's width along the row (m).")]
        [Range(4f, 30f)] public float bayWidth = 12f;
        [Tooltip("Bays in the row, as many as the lobby has rooms: the lane's full-width stretch is kept long enough for them.")]
        [Range(1, 16)] public int bays = 8;
        [Tooltip("From the bay's front to its back (m).")]
        [Range(4f, 40f)] public float garageDepth = 20f;
        [Tooltip("Team colours: each bay's GV_Team slot takes the next one.")]
        public Material[] teamColours = Array.Empty<Material>();
        [Range(10f, 80f)] public float wallStandSpacing = 24f;
        [Tooltip("Lettering of the team names written over the bays (PitSigns); none: the panels stay bare.")]
        public Font signFont;
        public Material signMaterial;
    }

    [Serializable]
    public class VenueStands
    {
        [Tooltip("How it is built: concrete under a white tent, timber under a pitched roof, desert masonry under shade sails, or a " +
                 "scaffold with printed sheets. Its materials below go with it (Car Party/Maps/Apply Track Kit).")]
        public StandStyle style = StandStyle.Stadium;

        [Tooltip("Stands built along the barrier's curve, round the outside of each slow corner and down the start straight. " +
                 "Off: straight stands of the modules below.")]
        public bool curved = true;

        [Header("Curved")]
        [Tooltip("Most stands round the lap: the start straight's first, then the slowest corners (0: none).")]
        [Range(0, 40)] public int maxCount = 40;
        [Range(4, 24)] public int rows = 12;
        [Range(0.6f, 1.2f)] public float rowDepth = 0.85f;
        [Range(0.25f, 0.8f)] public float rowRise = 0.5f;
        [Tooltip("The front wall, below the first row (m).")]
        [Range(0.5f, 4f)] public float frontHeight = 1.6f;
        [Tooltip("Between the barrier and the stand's front (m).")]
        [Range(1f, 20f)] public float gap = 4f;
        [Tooltip("The stand runs on this far before the corner and after it (m).")]
        [Range(0f, 80f)] public float lead = 20f;
        [Range(10f, 100f)] public float minLength = 30f;
        [Range(40f, 600f)] public float maxLength = 260f;
        [Tooltip("A gap in the seats with steps every this far (m).")]
        [Range(6f, 40f)] public float aisleSpacing = 16f;
        [Range(0f, 1f)] public float crowd = 0.75f;
        [Tooltip("A tent roof of peaked bays over the seats.")]
        public bool roof = true;
        [Range(4f, 16f)] public float bayWidth = 7f;

        [Header("Curved: materials")]
        public Material structure;
        public Material seat, skin, membrane, steel, fascia;
        [Tooltip("Boarded walls and the painted edges of steps; none: the structure's.")]
        public Material walls;
        [Tooltip("The fans' clothes, picked at random.")]
        public Material[] crowdColours = Array.Empty<Material>();
        [Tooltip("CarParty/Race Crowd: the fans, a card each turned to the camera, in the clothes above. None: empty seats.")]
        public Material crowdCards;

        [Header("Modules (when not curved)")]
        [Tooltip("One section of grandstand: front at its origin facing +z, ModuleWidth wide, climbing towards -z.")]
        public GameObject module;
        [Tooltip("The stand's -x end wall at x 0, the stand on its +x side; mirrored for the other end.")]
        public GameObject end;
        [Range(4f, 30f)] public float moduleWidth = 12f;
    }

    /// <summary>A town round the circuit: low buildings near it, blocks further out, towers furthest.</summary>
    [Serializable]
    public class VenueCity
    {
        public bool enabled = true;
        [Tooltip("Villas, shops: the nearest ring.")]
        public GameObject[] low = Array.Empty<GameObject>();
        [Tooltip("Apartments, offices, hotels.")]
        public GameObject[] mid = Array.Empty<GameObject>();
        [Tooltip("Towers: the furthest ring.")]
        public GameObject[] high = Array.Empty<GameObject>();
        [Tooltip("No building nearer the track's centre line than this (m).")]
        [Range(20f, 300f)] public float clearance = 70f;
        [Range(50f, 800f)] public float midFrom = 170f;
        [Range(100f, 1200f)] public float highFrom = 330f;
        [Tooltip("The street grid's spacing (m).")]
        [Range(20f, 120f)] public float lot = 48f;
        [Range(0f, 1f)] public float density = 0.75f;
        [Tooltip("Built-up in districts where a large noise is above this (0: everywhere).")]
        [Range(0f, 0.9f)] public float patchiness = 0.3f;
        [Range(60f, 1000f)] public float patchScale = 280f;
        [Range(0, 600)] public int max = 260;
    }

    /// <summary>How the curved grandstands are built.</summary>
    public enum StandStyle : byte { Stadium, Timber, Desert, Scaffold }

    /// <summary>Catch fences on top of the concrete walls and the armco.</summary>
    [Serializable]
    public class VenueFences
    {
        public bool enabled = true;
        [Range(1f, 6f)] public float height = 3.2f;
        [Range(2f, 10f)] public float postSpacing = 4f;
        [Tooltip("Cut-out mesh; seen from both sides.")]
        public Material mesh;
        public Material posts;
    }

    [Serializable]
    public class VenueSurroundings
    {
        [Tooltip("Water this far below the track's lowest point (m): land lower than it is under water.")]
        public bool water = true;
        [Range(-20f, 0f)] public float waterLevel = -1.5f;
        public Material waterMaterial;
        [Tooltip("Off: the map brings its own water surface; things still keep out of it.")]
        public bool waterSurface = true;

        [Tooltip("Towers round the land's edge, lit at night.")]
        public GameObject[] skyline = Array.Empty<GameObject>();
        [Range(0, 60)] public int skylineCount = 18;
        [Tooltip("Moored in the water near the track.")]
        public GameObject yacht;
        [Range(0, 60)] public int yachtCount = 14;
    }

    /// <summary>The air over the venue: the game's map atmosphere is made from this when the track is built.</summary>
    [Serializable]
    public class VenueAtmosphere
    {
        public bool enabled = true;
        public VenueSky sky = VenueSky.Dusk;
        public Vector3 sunAngles = new(6f, -60f, 0f);
        public Color sunColour = new(1f, 0.55f, 0.32f);
        [Range(0f, 3f)] public float sunIntensity = 0.55f;
        public Color fogColour = new(0.62f, 0.42f, 0.4f);
        [Range(0f, 0.01f)] public float fogDensity = 0.0011f;
        public Color skyColour = new(0.42f, 0.32f, 0.42f);
        public Color ambientSky = new(0.42f, 0.38f, 0.55f);
        public Color ambientEquator = new(0.75f, 0.5f, 0.42f);
        public Color ambientGround = new(0.24f, 0.2f, 0.22f);
        [Range(0f, 2f)] public float ambientIntensity = 1f;
        [Tooltip("Lamps bloom this much over the everyday measure: a floodlit night.")]
        [Range(0f, 1f)] public float glow;
    }

    /// <summary>
    /// A built venue round the track, on top of what grows there: floodlights, a pit lane with its garages, modelled
    /// grandstands, painted run-off, water, a skyline and the air. Off: the track is as plain as the generator makes it.
    /// </summary>
    [Serializable]
    public class TrackVenue
    {
        public bool enabled;
        public VenueBandLook bands = new();
        public VenueFloodlights floodlights = new();
        public VenuePit pit = new();
        public VenueStands stands = new();
        public VenueCity city = new();
        public VenueFences fences = new();
        public VenueSurroundings surroundings = new();
        public VenueAtmosphere atmosphere = new();
    }
}

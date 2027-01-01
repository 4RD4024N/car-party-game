using System.Collections.Generic;
using CarParty.Audio;
using UnityEngine;

namespace CarParty.Surfaces
{
    /// <summary>Lookup order: keywords, colour guess, <see cref="fallback"/>. With no asset the defaults are built in memory.</summary>
    [CreateAssetMenu(menuName = "Car Party/Drive Surface Registry", order = 41)]
    public class DriveSurfaceRegistry : ScriptableObject
    {
        public const string ResourcePath = "DriveSurfaces/DriveSurfaceRegistry";

        [Tooltip("Tried in order: the first whose keyword a collider's or material's name contains is its ground.")]
        public List<DriveSurface> surfaces = new();
        [Tooltip("Any ground nothing else matched: plain asphalt.")]
        public DriveSurface fallback;
        [Tooltip("A textured or tinted ground that looks green (no name to go by).")]
        public DriveSurface greenGuess;
        [Tooltip("A textured or tinted ground that looks brown or sandy (no name to go by).")]
        public DriveSurface brownGuess;
        [Tooltip("How much the grounds change the handling everywhere (0: only their looks and sounds). A scene can override it (DriveSurfaceScene).")]
        [Range(0f, 1f)] public float physicsStrength = 1f;

        static DriveSurfaceRegistry instance;
        static bool looked;

        public static DriveSurfaceRegistry Instance
        {
            get
            {
                if (instance) return instance;
                if (!looked)
                {
                    looked = true;
                    instance = Resources.Load<DriveSurfaceRegistry>(ResourcePath);
                }
                if (!instance) instance = CreateDefault(true);
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            instance = null;
            looked = false;
        }

        // Object.name makes a new string on every read, and Find runs per wheel per frame: names are read once
        readonly Dictionary<string, DriveSurface> byName = new();
        // the editor carries a loaded asset's private numbers through a recompile but not its dictionaries: without this the count
        // said "read" over an empty table, and every ground went unfound until the editor was restarted
        [System.NonSerialized] int byNameCount = -1;

        public DriveSurface Find(string name)
        {
            if (name == null) return null;
            if (byNameCount != surfaces.Count)
            {
                byName.Clear();
                foreach (var s in surfaces)
                    if (s) byName.TryAdd(s.name, s);
                if (fallback) byName.TryAdd(fallback.name, fallback);
                byNameCount = surfaces.Count;
            }
            if (byName.TryGetValue(name, out var found) && found) return found;
            return null;
        }

        /// <summary><paramref name="runtimeOnly"/> keeps the objects out of the scene and never saved.</summary>
        public static DriveSurfaceRegistry CreateDefault(bool runtimeOnly)
        {
            var registry = CreateInstance<DriveSurfaceRegistry>();
            registry.name = "DriveSurfaceRegistry";
            var flags = runtimeOnly ? HideFlags.HideAndDontSave : HideFlags.None;
            registry.hideFlags = flags;

            DriveSurface Make(string name, System.Action<DriveSurface> set)
            {
                var s = CreateInstance<DriveSurface>();
                s.name = name;
                s.hideFlags = flags;
                set(s);
                return s;
            }

            // racing kerbs only, a city's kerb ramps are plain concrete
            var kerb = Make("Kerb", s =>
            {
                s.keywords = new[] { "circuitkerb", "trackcurb", "trackkerb", "racekerb", "rumblestrip", "rumble_strip" };
                s.grip = 0.92f;
                s.bumpHeight = 0.014f;
                s.bumpSpacing = 0.4f;
                s.skidColor = new Color(0.07f, 0.07f, 0.07f, 0.45f);
                s.tireSqueal = 1.05f;
                s.rollSound = SurfaceRollSound.Rumble;
                s.rollVolume = 0.85f;
                s.landingSound = ImpactSound.Concrete;
                s.vibration = 0.55f;
                s.debrisShapeA = DebrisShape.Chip;
                s.debrisColorA = new Color(0.85f, 0.83f, 0.8f);
                s.debrisShapeB = DebrisShape.Chip;
                s.debrisColorB = new Color(0.72f, 0.14f, 0.12f);
                s.chips = 0.8f;
            });
            var gravel = Make("Gravel", s =>
            {
                s.keywords = new[] { "gravel", "pebble", "shingle", "scree" };
                s.grip = 0.62f;
                s.slipAngleScale = 1.8f;
                s.rollingDrag = 0.09f;
                s.bumpHeight = 0.007f;
                s.bumpSpacing = 0.3f;
                s.smokeColor = new Color(0.66f, 0.61f, 0.53f, 0.6f);
                s.smokeAmount = 1.4f;
                s.drivingDust = 1f;
                s.debrisShapeA = DebrisShape.Pebble;
                s.debrisShapeB = DebrisShape.Grain;
                s.debrisColorA = new Color(0.56f, 0.54f, 0.5f);
                s.debrisColorB = new Color(0.5f, 0.47f, 0.42f);
                s.debrisAmount = 1.2f;
                s.skidColor = new Color(0.27f, 0.23f, 0.18f, 0.55f);
                s.skidWidth = 1.35f;
                s.rollingMarks = 0.22f;
                s.tireSqueal = 0.12f;
                s.rollSound = SurfaceRollSound.Gravel;
                s.rollVolume = 0.8f;
                s.slideVolume = 1.2f;
                s.landingSound = ImpactSound.Gravel;
                s.vibration = 0.15f;
                s.sink = 0.03f;
            });
            var sand = Make("Sand", s =>
            {
                s.keywords = new[] { "sand" };
                s.grip = 0.55f;
                s.slipAngleScale = 2f;
                s.rollingDrag = 0.16f;
                s.bumpHeight = 0.004f;
                s.bumpSpacing = 0.6f;
                s.smokeColor = new Color(0.86f, 0.76f, 0.58f, 0.65f);
                s.smokeAmount = 1.8f;
                s.drivingDust = 1.3f;
                s.debrisShapeA = DebrisShape.Grain;
                s.debrisShapeB = DebrisShape.Grain;
                s.debrisColorA = new Color(0.84f, 0.74f, 0.55f);
                s.debrisColorB = new Color(0.72f, 0.6f, 0.42f);
                s.debrisAmount = 1.4f;
                s.skidColor = new Color(0.5f, 0.4f, 0.27f, 0.5f);
                s.skidWidth = 1.5f;
                s.rollingMarks = 0.45f;
                s.tireSqueal = 0.05f;
                s.rollSound = SurfaceRollSound.Sand;
                s.rollVolume = 0.6f;
                s.slideVolume = 1.1f;
                s.landingSound = ImpactSound.Soft;
                s.vibration = 0.05f;
                s.sink = 0.06f;
            });
            var dirt = Make("Dirt", s =>
            {
                s.keywords = new[] { "dirt", "mud", "soil", "earth" };
                s.grip = 0.7f;
                s.slipAngleScale = 1.6f;
                s.rollingDrag = 0.06f;
                s.bumpHeight = 0.01f;
                s.bumpSpacing = 0.8f;
                s.smokeColor = new Color(0.74f, 0.62f, 0.46f, 0.6f);
                s.smokeAmount = 1.4f;
                s.drivingDust = 0.9f;
                s.debrisShapeA = DebrisShape.Clod;
                s.debrisShapeB = DebrisShape.Grain;
                s.debrisColorA = new Color(0.45f, 0.34f, 0.22f);
                s.debrisColorB = new Color(0.36f, 0.27f, 0.18f);
                s.debrisAmount = 1f;
                s.skidColor = new Color(0.22f, 0.16f, 0.1f, 0.6f);
                s.skidWidth = 1.25f;
                s.rollingMarks = 0.06f;
                s.tireSqueal = 0.2f;
                s.rollSound = SurfaceRollSound.Dirt;
                s.rollVolume = 0.6f;
                s.slideVolume = 1f;
                s.landingSound = ImpactSound.Soft;
                s.vibration = 0.1f;
                s.sink = 0.04f;
            });
            // looks and sounds like grass but drives like the arena (mode balance)
            var pitch = Make("Pitch", s =>
            {
                s.keywords = new[] { "grasspitch", "footballpitch" };
                s.smokeColor = new Color(0.66f, 0.7f, 0.52f, 0.35f);
                s.smokeAmount = 0.7f;
                s.debrisShapeA = DebrisShape.Blade;
                s.debrisShapeB = DebrisShape.Clod;
                s.debrisColorA = new Color(0.3f, 0.55f, 0.18f);
                s.debrisColorB = new Color(0.3f, 0.22f, 0.13f);
                s.debrisAmount = 0.6f;
                s.skidColor = new Color(0.14f, 0.22f, 0.08f, 0.4f);
                s.tireSqueal = 0.6f;
                s.rollSound = SurfaceRollSound.Grass;
                s.rollVolume = 0.25f;
                s.slideVolume = 0.6f;
                s.landingSound = ImpactSound.Soft;
                s.sink = 0.022f;
            });
            var grass = Make("Grass", s =>
            {
                s.keywords = new[] { "grass", "lawn", "turf", "meadow" };
                s.grip = 0.6f;
                s.slipAngleScale = 1.7f;
                s.rollingDrag = 0.07f;
                s.bumpHeight = 0.012f;
                s.bumpSpacing = 1.4f;
                s.smokeColor = new Color(0.62f, 0.58f, 0.44f, 0.4f);
                s.smokeAmount = 0.8f;
                s.drivingDust = 0.35f;
                s.debrisShapeA = DebrisShape.Blade;
                s.debrisShapeB = DebrisShape.Clod;
                s.debrisColorA = new Color(0.3f, 0.55f, 0.18f);
                s.debrisColorB = new Color(0.38f, 0.28f, 0.17f);
                s.debrisAmount = 1f;
                s.skidColor = new Color(0.16f, 0.2f, 0.08f, 0.55f);
                s.skidWidth = 1.2f;
                s.rollingMarks = 0f;
                s.tireSqueal = 0.08f;
                s.rollSound = SurfaceRollSound.Grass;
                s.rollVolume = 0.5f;
                s.slideVolume = 0.9f;
                s.landingSound = ImpactSound.Soft;
                s.vibration = 0.08f;
                s.sink = 0.03f;
            });
            var concrete = Make("Concrete", s =>
            {
                s.keywords = new[] { "concrete", "paving", "paver", "showroomtile" };
                s.grip = 0.97f;
                s.skidColor = new Color(0.08f, 0.08f, 0.08f, 0.5f);
                s.rollSound = SurfaceRollSound.Concrete;
                s.rollVolume = 0.3f;
                s.debrisShapeA = DebrisShape.Chip;
                s.debrisColorA = new Color(0.74f, 0.73f, 0.7f);
                s.debrisShapeB = DebrisShape.Chip;
                s.debrisColorB = new Color(0.55f, 0.54f, 0.52f);
                s.chips = 0.7f;
            });
            var asphalt = Make("Asphalt", s =>
            {
                s.keywords = new[] { "asphalt", "tarmac" };
                s.rollSound = SurfaceRollSound.Road;
                s.rollVolume = 0.35f;
                s.debrisShapeA = DebrisShape.Chip;
                s.debrisColorA = new Color(0.2f, 0.2f, 0.22f);
                s.debrisShapeB = DebrisShape.Pebble;
                s.debrisColorB = new Color(0.33f, 0.33f, 0.35f);
                s.chips = 0.55f;
            });

            // the hard grounds below drive as asphalt (grip 1, no drag, no bumps): they change only sound, marks and dust
            var wood = Make("Wood", s =>
            {
                s.keywords = new[] { "plank", "timber", "boardwalk", "shipdeck", "piratemap_deck", "marketbarge", "pallet" };
                s.smokeColor = new Color(0.82f, 0.78f, 0.72f, 0.45f);
                s.skidColor = new Color(0.1f, 0.08f, 0.06f, 0.45f);
                s.tireSqueal = 0.85f;
                s.rollSound = SurfaceRollSound.Wood;
                s.rollVolume = 0.55f;
                s.slideVolume = 0.35f;
                s.landingSound = ImpactSound.Wood;
                s.vibration = 0.12f;
                s.debrisShapeA = DebrisShape.Splinter;
                s.debrisColorA = new Color(0.72f, 0.53f, 0.33f);
                s.debrisShapeB = DebrisShape.Splinter;
                s.debrisColorB = new Color(0.5f, 0.35f, 0.2f);
                s.chips = 0.9f;
            });
            var metal = Make("Metal", s =>
            {
                s.keywords = new[] { "metal", "steel", "grating", "plating", "checkerplate", "ferry_deck", "hull" };
                s.skidColor = new Color(0.07f, 0.07f, 0.08f, 0.4f);
                s.tireSqueal = 1.1f;
                s.rollSound = SurfaceRollSound.Metal;
                s.rollVolume = 0.5f;
                s.slideVolume = 0.3f;
                s.landingSound = ImpactSound.Metal;
                s.vibration = 0.1f;
                s.debrisShapeA = DebrisShape.Chip;
                s.debrisColorA = new Color(0.52f, 0.3f, 0.17f);
                s.debrisShapeB = DebrisShape.Chip;
                s.debrisColorB = new Color(0.42f, 0.44f, 0.47f);
                s.chips = 0.35f;
            });
            var stone = Make("Stone", s =>
            {
                s.keywords = new[] { "stone", "cobble", "marble", "granite", "brick", "temple", "ruin" };
                s.smokeColor = new Color(0.8f, 0.78f, 0.74f, 0.5f);
                s.skidColor = new Color(0.09f, 0.08f, 0.07f, 0.5f);
                s.tireSqueal = 0.95f;
                s.rollSound = SurfaceRollSound.Stone;
                s.rollVolume = 0.5f;
                s.slideVolume = 0.4f;
                s.landingSound = ImpactSound.Concrete;
                s.vibration = 0.15f;
                s.debrisShapeA = DebrisShape.Pebble;
                s.debrisColorA = new Color(0.58f, 0.55f, 0.5f);
                s.debrisShapeB = DebrisShape.Chip;
                s.debrisColorB = new Color(0.44f, 0.41f, 0.38f);
                s.chips = 0.9f;
            });
            var snow = Make("Snow", s =>
            {
                s.keywords = new[] { "snow" };
                s.smokeColor = new Color(0.95f, 0.97f, 1f, 0.6f);
                s.smokeAmount = 1.3f;
                s.drivingDust = 0.7f;
                s.debrisShapeA = DebrisShape.Flake;
                s.debrisShapeB = DebrisShape.Grain;
                s.debrisColorA = new Color(0.95f, 0.96f, 1f);
                s.debrisColorB = new Color(0.84f, 0.88f, 0.95f);
                s.debrisAmount = 1.3f;
                s.skidColor = new Color(0.55f, 0.58f, 0.65f, 0.35f);
                s.skidWidth = 1.2f;
                s.rollingMarks = 0.3f;
                s.tireSqueal = 0.15f;
                s.rollSound = SurfaceRollSound.Snow;
                s.rollVolume = 0.6f;
                s.slideVolume = 0.9f;
                s.landingSound = ImpactSound.Soft;
                s.vibration = 0.05f;
                s.sink = 0.07f;
            });
            var ice = Make("Ice", s =>
            {
                s.keywords = new[] { "_ice_", "parkski_ice", "icelake", "icerink", "iceroad", "frozen" };
                s.smokeColor = new Color(0.9f, 0.95f, 1f, 0.35f);
                s.smokeAmount = 0.6f;
                s.skidColor = new Color(0.6f, 0.7f, 0.8f, 0.25f);
                s.tireSqueal = 0.5f;
                s.rollSound = SurfaceRollSound.Ice;
                s.rollVolume = 0.35f;
                s.slideVolume = 0.45f;
                s.landingSound = ImpactSound.Concrete;
                s.debrisShapeA = DebrisShape.Shard;
                s.debrisColorA = new Color(0.84f, 0.94f, 1f);
                s.debrisShapeB = DebrisShape.Flake;
                s.debrisColorB = new Color(0.94f, 0.97f, 1f);
                s.chips = 1.3f;
            });

            // clear lake ice under a party floor: the back steps out, but it can still be driven to a number in time
            var lakeIce = Make("LakeIce", s =>
            {
                s.keywords = new[] { "lakeice" };
                s.grip = 0.78f;
                s.slipAngleScale = 1.45f;
                s.smokeColor = new Color(0.9f, 0.95f, 1f, 0.35f);
                s.smokeAmount = 0.6f;
                s.skidColor = new Color(0.8f, 0.9f, 0.96f, 0.4f);
                s.tireSqueal = 0.2f;
                s.rollSound = SurfaceRollSound.Ice;
                s.rollVolume = 0.45f;
                s.slideVolume = 0.65f;
                s.landingSound = ImpactSound.Concrete;
                s.debrisShapeA = DebrisShape.Shard;
                s.debrisColorA = new Color(0.84f, 0.94f, 1f);
                s.debrisShapeB = DebrisShape.Flake;
                s.debrisColorB = new Color(0.94f, 0.97f, 1f);
                s.chips = 1.3f;
            });

            // sweet floors (party arenas): hard enough to race on, soft enough to feel
            var chocolate = Make("Chocolate", s =>
            {
                s.keywords = new[] { "chocolate", "cocoa" };
                s.grip = 0.9f;
                s.slipAngleScale = 1.3f;
                s.rollingDrag = 0.02f;
                s.bumpHeight = 0.004f;
                s.bumpSpacing = 0.9f;
                s.smokeColor = new Color(0.42f, 0.27f, 0.17f, 0.45f);
                s.smokeAmount = 0.7f;
                s.debrisShapeA = DebrisShape.Clod;
                s.debrisShapeB = DebrisShape.Pebble;
                s.debrisColorA = new Color(0.27f, 0.14f, 0.07f);
                s.debrisColorB = new Color(0.4f, 0.22f, 0.11f);
                s.debrisAmount = 0.9f;
                s.skidColor = new Color(0.12f, 0.055f, 0.025f, 0.75f);
                s.skidWidth = 1.25f;
                s.rollingMarks = 0.3f;
                s.tireSqueal = 0.25f;
                s.rollSound = SurfaceRollSound.Chocolate;
                s.rollVolume = 0.6f;
                s.slideVolume = 0.8f;
                s.landingSound = ImpactSound.Soft;
                s.vibration = 0.06f;
                s.sink = 0.03f;
            });
            var honey = Make("Honey", s =>
            {
                s.keywords = new[] { "honey", "beeswax" };
                s.grip = 0.95f;
                s.slipAngleScale = 1.4f;
                s.rollingDrag = 0.035f;
                s.smokeColor = new Color(1f, 0.74f, 0.3f, 0.3f);
                s.smokeAmount = 0.35f;
                s.debrisShapeA = DebrisShape.Clod;
                s.debrisShapeB = DebrisShape.Clod;
                s.debrisColorA = new Color(1f, 0.62f, 0.12f);
                s.debrisColorB = new Color(0.94f, 0.76f, 0.4f);
                s.debrisAmount = 0.7f;
                s.skidColor = new Color(0.98f, 0.66f, 0.2f, 0.5f);
                s.skidWidth = 1.2f;
                s.rollingMarks = 0.22f;
                s.tireSqueal = 0.15f;
                s.rollSound = SurfaceRollSound.Honey;
                s.rollVolume = 0.6f;
                s.slideVolume = 0.7f;
                s.landingSound = ImpactSound.Soft;
                s.vibration = 0.04f;
            });

            registry.surfaces.AddRange(new[] { chocolate, honey, lakeIce, kerb, ice, snow, gravel, sand, dirt, pitch, grass, wood, metal, stone, concrete, asphalt });
            registry.fallback = asphalt;
            registry.greenGuess = grass;
            registry.brownGuess = dirt;
            return registry;
        }
    }
}

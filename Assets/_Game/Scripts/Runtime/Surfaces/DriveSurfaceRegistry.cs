using System.Collections.Generic;
using CarParty.Audio;
using UnityEngine;

namespace CarParty.Surfaces
{
    /// <summary>
    /// Every ground the game knows (Resources/DriveSurfaces/DriveSurfaceRegistry): tried in order by their keywords, then
    /// a colour guess, then <see cref="fallback"/> (asphalt). A new kind of ground: a <see cref="DriveSurface"/> asset
    /// added to <see cref="surfaces"/> (before any whose keywords would also match it). Without the asset (a fresh
    /// checkout before "Car Party/Surfaces/Create Drive Surface Assets" ran) the same defaults are built in memory.
    /// </summary>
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

        /// <summary>The registry asset, or the built-in defaults when there is none. Never null.</summary>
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

        /// <summary>The ground called <paramref name="name"/> (an asset's name), or null.</summary>
        public DriveSurface Find(string name)
        {
            foreach (var s in surfaces)
                if (s && s.name == name) return s;
            return fallback && fallback.name == name ? fallback : null;
        }

        // ================= The defaults =================

        /// <summary>
        /// The game's grounds, in priority order: a racing kerb, gravel, sand, dirt, a pitch, grass, concrete, and asphalt as the
        /// fallback. <paramref name="runtimeOnly"/>: kept out of the scene and never saved (the in-memory stand-in).
        /// </summary>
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

            // Only the racing kerbs (striped, on a circuit's edge): a city's kerb ramps are plain concrete.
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
                s.debrisShapeB = DebrisShape.Pebble;
                s.debrisColorA = new Color(0.56f, 0.54f, 0.5f);
                s.debrisColorB = new Color(0.4f, 0.37f, 0.33f);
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
                s.rollingMarks = 0.2f;
                s.tireSqueal = 0.2f;
                s.rollSound = SurfaceRollSound.Dirt;
                s.rollVolume = 0.6f;
                s.slideVolume = 1f;
                s.landingSound = ImpactSound.Soft;
                s.vibration = 0.1f;
            });
            // A football pitch: grass to look at and hear, but it drives like the arena it is (the mode's balance).
            var pitch = Make("Pitch", s =>
            {
                s.keywords = new[] { "grasspitch", "footballpitch" };
                s.smokeColor = new Color(0.66f, 0.7f, 0.52f, 0.35f);
                s.smokeAmount = 0.7f;
                s.debrisShapeA = DebrisShape.Blade;
                s.debrisShapeB = DebrisShape.Blade;
                s.debrisColorA = new Color(0.3f, 0.55f, 0.18f);
                s.debrisColorB = new Color(0.26f, 0.46f, 0.15f);
                s.debrisAmount = 0.4f;
                s.skidColor = new Color(0.14f, 0.22f, 0.08f, 0.4f);
                s.tireSqueal = 0.6f;
                s.rollSound = SurfaceRollSound.Grass;
                s.rollVolume = 0.25f;
                s.slideVolume = 0.6f;
                s.landingSound = ImpactSound.Soft;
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
                s.rollingMarks = 0.12f;
                s.tireSqueal = 0.08f;
                s.rollSound = SurfaceRollSound.Grass;
                s.rollVolume = 0.5f;
                s.slideVolume = 0.9f;
                s.landingSound = ImpactSound.Soft;
                s.vibration = 0.08f;
            });
            var concrete = Make("Concrete", s =>
            {
                s.keywords = new[] { "concrete", "paving", "paver", "showroomtile" };
                s.grip = 0.97f;
                s.skidColor = new Color(0.08f, 0.08f, 0.08f, 0.5f);
            });
            var asphalt = Make("Asphalt", s => s.keywords = new[] { "asphalt", "tarmac" });

            registry.surfaces.AddRange(new[] { kerb, gravel, sand, dirt, pitch, grass, concrete, asphalt });
            registry.fallback = asphalt;
            registry.greenGuess = grass;
            registry.brownGuess = dirt;
            return registry;
        }
    }
}

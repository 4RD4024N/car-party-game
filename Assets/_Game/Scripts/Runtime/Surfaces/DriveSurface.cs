using CarParty.Audio;
using UnityEngine;

namespace CarParty.Surfaces
{
    /// <summary>The loop a tyre makes rolling over a ground (synthesised when the surface has no clip of its own).</summary>
    public enum SurfaceRollSound
    {
        /// <summary>Nothing beyond the engine and the tyres' squeal (asphalt, concrete).</summary>
        None,
        /// <summary>Stones crunching and popping under the tread.</summary>
        Gravel,
        /// <summary>A soft, hissing swish.</summary>
        Grass,
        /// <summary>A low, gritty rumble.</summary>
        Dirt,
        /// <summary>A soft, dry hiss.</summary>
        Sand,
        /// <summary>A racing kerb's stripes drumming under the tyre: a buzz whose pitch follows the speed.</summary>
        Rumble,
    }

    /// <summary>What a bit of the ground flung up by a tyre looks like (a row of the debris atlas, Art/Surfaces/Debris).</summary>
    public enum DebrisShape
    {
        /// <summary>A stone: heavy, bounces.</summary>
        Pebble,
        /// <summary>A torn blade of grass (or a few): light, flutters down.</summary>
        Blade,
        /// <summary>A clod of earth with crumbs: heavy, lands dead.</summary>
        Clod,
        /// <summary>A pinch of sand grains: a fine spray.</summary>
        Grain,
    }

    /// <summary>
    /// One kind of ground a car drives on (asphalt, a kerb, gravel, grass, sand...): how the tyres grip on it, how much
    /// it holds the car back, its small bumps, and what it throws up, leaves behind and sounds like. Everything about a
    /// ground in one asset, so a new map's ground (sand, snow, mud) is a new asset in the registry
    /// (<see cref="DriveSurfaceRegistry"/>) and nothing else. Which ground a collider is: <see cref="DriveSurfaces"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Car Party/Drive Surface", order = 40)]
    public class DriveSurface : ScriptableObject
    {
        [Header("Recognised by")]
        [Tooltip("Lower-case words: a collider whose object (or its parent's) or material name contains one is this ground. "
                 + "The registry tries its surfaces in order, so the more specific ones go first. A DriveSurfaceTag beats this.")]
        public string[] keywords = System.Array.Empty<string>();

        [Header("Grip & drag (simulating machine only)")]
        [Tooltip("Times the tyre's grip (1: asphalt). Loose ground ~0.6, ice ~0.15.")]
        [Range(0.05f, 2f)] public float grip = 1f;
        [Tooltip("Times the slip angle where the tyre peaks: above 1 the car slides further before it bites (loose ground lets go gradually).")]
        [Range(0.5f, 3f)] public float slipAngleScale = 1f;
        [Tooltip("Extra slowing while rolling (1/s): deceleration = this × speed. Grass and sand hold the car back.")]
        [Range(0f, 0.5f)] public float rollingDrag;
        [Tooltip("Height (m) of the ground's small bumps under the tyres: a kerb's rumble, rough gravel. 0: smooth.")]
        [Range(0f, 0.05f)] public float bumpHeight;
        [Tooltip("Metres between those bumps.")]
        [Range(0.1f, 5f)] public float bumpSpacing = 1f;

        [Header("Smoke & dust")]
        [Tooltip("The colour of a sliding tyre's smoke (or dust) off this ground; alpha: how thick.")]
        public Color smokeColor = new(0.9f, 0.9f, 0.9f, 0.5f);
        [Tooltip("Times the smoke a slide makes.")]
        [Range(0f, 3f)] public float smokeAmount = 1f;
        [Tooltip("A dust trail just driving over it (0: none).")]
        [Range(0f, 2f)] public float drivingDust;

        [Header("Debris")]
        [Tooltip("The bits a tyre flings up: two kinds, each a shape and a colour (grass: green blades and brown clods), A more often.")]
        public DebrisShape debrisShapeA = DebrisShape.Clod;
        public Color debrisColorA = new(0.45f, 0.34f, 0.22f);
        public DebrisShape debrisShapeB = DebrisShape.Clod;
        public Color debrisColorB = new(0.38f, 0.28f, 0.17f);
        [Tooltip("How many (0: none).")]
        [Range(0f, 3f)] public float debrisAmount;

        [Header("Tyre marks")]
        [Tooltip("A sliding tyre's mark; alpha: how dark.")]
        public Color skidColor = new(0.08f, 0.08f, 0.08f, 0.55f);
        [Tooltip("Times the mark's width (a loose ground is dug up wider).")]
        [Range(0.3f, 2.5f)] public float skidWidth = 1f;
        [Tooltip("Tracks left just rolling over it (ruts in sand, flattened grass): their opacity. 0: only slides mark.")]
        [Range(0f, 1f)] public float rollingMarks;

        [Header("Sound")]
        [Tooltip("Times the tyres' squeal: loose ground barely squeals, it crunches.")]
        [Range(0f, 1.5f)] public float tireSqueal = 1f;
        public SurfaceRollSound rollSound = SurfaceRollSound.None;
        [Tooltip("A recorded loop to use instead of the synthesised roll sound (optional).")]
        public AudioClip rollClip;
        [Tooltip("The roll sound's level at speed.")]
        [Range(0f, 1.5f)] public float rollVolume;
        [Tooltip("How much a slide adds to the roll sound (a gravel slide roars).")]
        [Range(0f, 2f)] public float slideVolume;
        [Tooltip("What a car landing on it sounds like, over the suspension's thump.")]
        public ImpactSound landingSound = ImpactSound.Concrete;

        [Header("Feel (the driver's camera and pad)")]
        [Tooltip("Vibration while the tyres are on it at speed: a kerb shakes, gravel chatters.")]
        [Range(0f, 1f)] public float vibration;

        /// <summary>Has a roll sound at all.</summary>
        public bool HasRollSound => (rollClip || rollSound != SurfaceRollSound.None) && (rollVolume > 0f || slideVolume > 0f);

        /// <summary>One of the two debris colours.</summary>
        public Color DebrisColor() => Random.value < 0.6f ? debrisColorA : debrisColorB;

        /// <summary>One bit of debris: kind A (60%) or B, its shape and colour.</summary>
        public DebrisShape PickDebris(out Color color)
        {
            bool a = Random.value < 0.6f;
            color = a ? debrisColorA : debrisColorB;
            return a ? debrisShapeA : debrisShapeB;
        }

        /// <summary>
        /// The ground's bumps at a point (m, 0..<see cref="bumpHeight"/>): the same at the same spot every time, so a car
        /// crossing a kerb feels its stripes go by and two cars feel the same gravel.
        /// </summary>
        public float BumpAt(Vector3 point)
        {
            if (bumpHeight <= 0f) return 0f;
            float s = 1f / Mathf.Max(0.1f, bumpSpacing);
            return bumpHeight * Mathf.PerlinNoise(point.x * s + 17.3f, point.z * s + 4.1f);
        }
    }
}

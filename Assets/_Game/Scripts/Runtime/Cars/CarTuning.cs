using System;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Synthesised engine character (see Audio.EngineSynth).</summary>
    public enum EngineSound
    {
        Standard,
        Sport,    // smoother, higher straight-six
        Buzzy,    // small rasping four
        V10,
        Electric,
        V8,
        Diesel,
    }

    /// <summary>Which turbo the engine carries, after the real car's (EngineSynth.Turbo): lag, whistle and blow-off differ.</summary>
    public enum TurboVoice
    {
        Generic,
        BigSingle,    // one large old-school turbo: late, loud whistle, sharp dump (Delta Integrale, Garrett T3)
        SmallSingle,  // small quick turbo with a loud aftermarket valve (S13, SR20DET's T25)
        TwinModern,   // two variable-geometry turbos, valve vents back inside: barely any lag, quiet (992)
        SmallModern,  // small modern turbo, recirculating diverter: early, faint, soft flutter on lift (Golf Mk5, K03)
        Rally,        // big rally turbo on a boxer four: deep loud whistle, big long dump (Poyraz)
        Open,         // the garage's big turbo, on any engine: loud whistle, open valve, flutter on lift
    }

    /// <summary>Per-model scales and offsets on the base <see cref="SimCarProfile"/>, plus engine sound.</summary>
    [Serializable]
    public class CarTuning
    {
        [Tooltip("A note for the editor. The garage shows the language tables' \"car.<slug>.summary\", never this.")]
        public string summary = "";

        public bool IsUnset => string.IsNullOrWhiteSpace(summary) && massScale == 1f && powerScale == 1f && gripScale == 1f
                               && steerScale == 1f && topSpeedScale == 1f;

        [Header("Handling (relative to the base car)")]
        public float massScale = 1f;
        [Tooltip("Peak power at the wheels.")]
        public float powerScale = 1f;
        // kept so older CarModelLibrary assets still deserialize; launch force follows power-to-mass now
        [HideInInspector]
        public float launchScale = 1f;
        [Tooltip("Pull off the line against what power per mass gives: below 1 a softer start the tyres can carry, above 1 a harder one.")]
        public float launchPull = 1f;
        public float gripScale = 1f;
        [Tooltip("Grip of the driven tyres along their roll under power (wide slicks): launch traction, not cornering.")]
        public float driveGrip = 1f;
        [Tooltip("How hard it turns in at speed.")]
        public float steerScale = 1f;
        [Tooltip("Ride frequency: above 1 stiffer, below softer.")]
        public float suspensionScale = 1f;
        [Tooltip("Centre of mass raised (+) or lowered (-), metres.")]
        public float centerOfMassOffset;
        [Tooltip("Share of the drive to the front axle (0 rear-wheel drive, 1 front-wheel drive).")]
        [Range(0f, 1f)] public float frontDriveShare = 0.4f;
        public float topSpeedScale = 1f;
        [Tooltip("Air drag on top of what the top speed scale sets: above 1 a blunter body that runs out of breath sooner.")]
        public float dragScale = 1f;
        public float boostScale = 1f;
        [Tooltip("Handbrake strength: higher locks the rear quicker, a bigger slide.")]
        public float handbrakeScale = 1f;
        public float downforceScale = 1f;
        [Tooltip("Anti-roll bars: above 1 the body stays flatter in bends, below 1 it leans more.")]
        public float antiRollScale = 1f;

        [Header("Character: the driving helps, relative to the base car's; (not in the drift setups). What slides is up to the tyres: power, weight and the bend against their grip")]
        [Tooltip("How much the driven tyres may spin before the traction control steps in: 1 hardly, 3 smokes off the line.")]
        public float wheelspin = 1f;
        [Tooltip("The help that turns the car with its steering and holds it there: below 1 the tyres decide more, it slides and has to be caught.")]
        public float turnHelp = 1f;
        [Tooltip("How fast it turns for a given steering (above 1 mostly in slow bends; steerScale: at speed only).")]
        public float turnRate = 1f;
        [Tooltip("How quickly it answers the steering: below 1 lazy, above 1 nervous.")]
        public float steerQuickness = 1f;
        [Tooltip("How much the rear lets go on the throttle out of a slow bend.")]
        public float throttleSlide = 1f;
        [Tooltip("Grip of the rear tyres against the front's (wider rears, an engine over them): above 1 the tail holds longer before it goes.")]
        public float rearTyres = 1f;
        [Tooltip("Seconds the gas takes to come in fully (0: the base car's, at once): a strong car's tail moves out instead of snapping.")]
        public float throttleSoftness;
        [Tooltip("Dampers: below 1 the body bobs on after a bump or a bend, above 1 it sits at once.")]
        public float suspensionBounce = 1f;
        [Tooltip("Service brake: below 1 it needs a longer road to stop. Above about 1 the tyres are the limit.")]
        public float brakeScale = 1f;
        [Tooltip("How hard it slows when the gas is let go: high for big engines, diesels and an electric's regeneration.")]
        public float liftBrake = 1f;
        [Tooltip("Slip angle the tyres need for their full grip: above 1 soft, vague, slow to let go; below 1 direct, and gone sooner.")]
        public float tyreSlack = 1f;

        [Header("Road character: on top of the planted setup (not in the drift setups, nor football)")]
        public RoadCharacter road = new();

        [Header("Body lean (visual, on top of the springs)")]
        [Tooltip("Degrees the body leans out of a bend per g of cornering.")]
        public float bodyRollPerG = 2.5f;
        [Tooltip("Degrees the nose dives under braking (and squats under power) per g.")]
        public float bodyPitchPerG = 1.2f;
        [Tooltip("The body sways its full lean even where a tyre then shows through its arch. Off: the lean is cut to the arch's room.")]
        public bool freeBodyLean;

        [Header("Gearbox")]
        [Tooltip("Forward gears (1: a single-speed electric).")]
        public int gearCount = 5;
        [Tooltip("Seconds a gear change takes (the drive dips meanwhile).")]
        public float shiftTime = 0.25f;

        [Header("Measured (CarBalanceMeasure bench, flat dry ground)")]
        [Tooltip("0-100 km/h, seconds. 0: not measured.")]
        public float zeroToHundred;
        public float topSpeedKmh;
        [Tooltip("Fastest steady speed round a 30 m circle, km/h.")]
        public float skidpadKmh;

        [Header("Sound")]
        public EngineSound engineSound = EngineSound.Standard;
        [Tooltip("The engine has a turbo: the boost spools it up with a whistle and lets it go with a blow-off.")]
        public bool turbo;
        [Tooltip("Which kind of turbo it is, after the real engine's (lag, whistle, blow-off).")]
        public TurboVoice turboVoice;
        [Tooltip("Engine pitch range; maxPitch against the engine type's usual one scales how high it revs (CarAudio).")]
        public float idlePitch = 0.75f;
        public float maxPitch = 2.3f;
        public float engineVolume = 1f;
        [Tooltip("How deep this car's engine sounds against its type: below 1 bigger and lower (more thump), above 1 higher.")]
        public float engineDepth = 1f;
        [Tooltip("This car's own engine recording: folder under Resources/EngineRec. Empty or missing: its engine type's recording.")]
        public string engineRecording = "";

        /// <param name="character">Off: without the character scales (the drift setups).</param>
        public SimCarProfile Apply(SimCarProfile baseProfile, bool character = true)
        {
            var p = baseProfile.Clone();
            p.mass *= massScale;
            p.power *= powerScale;
            // launch pull follows power per mass; power takes over as speed rises
            p.maxDrivePerKg *= powerScale / Mathf.Max(0.1f, massScale) * launchPull;
            p.driveGrip *= driveGrip;
            p.tireFriction *= gripScale;
            p.steerLateralAccel *= steerScale;
            p.suspensionFrequency *= suspensionScale;
            p.centerOfMassAboveAxles += centerOfMassOffset;
            p.frontDriveShare = frontDriveShare;
            p.handbrakePerKg *= handbrakeScale;
            p.downforceArea *= downforceScale;
            p.antiRollStiffness *= antiRollScale;
            float speedScale = Mathf.Max(0.5f, topSpeedScale);
            p.dragArea *= dragScale / (speedScale * speedScale);
            if (character)
            {
                p.wheelspin = wheelspin;
                p.turnHelp = turnHelp;
                p.yawRateLowSpeed *= turnRate;
                // a nimble car is nimble in the tight bends: at speed more turn than the tyres hold is only a slide
                p.yawRateHighSpeed *= turnRate > 1f ? 1f + (turnRate - 1f) * 0.35f : turnRate;
                p.steerRateRise *= steerQuickness;
                p.steerResponse *= steerQuickness;
                // the turning help hides the car's weight: a lazy car is turned lazily, a nervous one at once
                p.turnInHelp = Mathf.Clamp(Mathf.Lerp(1f, steerQuickness, 0.5f), 0.7f, 1.2f);
                p.suspensionDamping = Mathf.Clamp(p.suspensionDamping * suspensionBounce, 0.3f, 1f);
                p.brakePerKg *= brakeScale;
                p.engineBrakePerKg *= liftBrake;
                p.peakSlipAngleDeg *= tyreSlack;
                p.relaxationLength *= tyreSlack;
                p.throttleOversteer = Mathf.Min(0.65f, p.throttleOversteer * throttleSlide);
                p.throttleSoftness = throttleSoftness;
                p.rearGrip = rearTyres;
                p.road = road ?? new RoadCharacter();
            }
            return p;
        }

        // the garage bars read the bench numbers when a car has them: the scales above no longer say on their own how quick it is
        public int SpeedRating => topSpeedKmh > 0f ? Rate(topSpeedKmh, 150f, 172f) : Rate(topSpeedScale, 0.85f, 1.15f);
        public int AccelerationRating => zeroToHundred > 0f ? Rate(1f / zeroToHundred, 1f / 5.45f, 1f / 4.5f)
            : Rate(powerScale / Mathf.Max(0.1f, massScale), 0.65f, 1.55f);
        public int HandlingRating => skidpadKmh > 0f ? Rate(skidpadKmh, 83.5f, 97f)
            : Rate((gripScale + steerScale) * 0.5f + downforceScale * 0.02f - centerOfMassOffset, 0.85f, 1.2f);
        public int WeightRating => Rate(massScale, 0.75f, 1.55f);

        static int Rate(float value, float low, float high) => 1 + Mathf.RoundToInt(Mathf.Clamp01(Mathf.InverseLerp(low, high, value)) * 4f);
    }
}

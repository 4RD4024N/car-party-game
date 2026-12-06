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

        [Header("Body lean (visual, on top of the springs)")]
        [Tooltip("Degrees the body leans out of a bend per g of cornering.")]
        public float bodyRollPerG = 2.5f;
        [Tooltip("Degrees the nose dives under braking (and squats under power) per g.")]
        public float bodyPitchPerG = 1.2f;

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
        [Tooltip("Engine pitch range; maxPitch against the engine type's usual one scales how high it revs (CarAudio).")]
        public float idlePitch = 0.75f;
        public float maxPitch = 2.3f;
        public float engineVolume = 1f;
        [Tooltip("How deep this car's engine sounds against its type: below 1 bigger and lower (more thump), above 1 higher.")]
        public float engineDepth = 1f;

        public SimCarProfile Apply(SimCarProfile baseProfile)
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
            return p;
        }

        // the garage bars read the bench numbers when a car has them: the scales above no longer say on their own how quick it is
        public int SpeedRating => topSpeedKmh > 0f ? Rate(topSpeedKmh, 150f, 172f) : Rate(topSpeedScale, 0.85f, 1.15f);
        public int AccelerationRating => zeroToHundred > 0f ? Rate(1f / zeroToHundred, 1f / 5.45f, 1f / 4.5f)
            : Rate(powerScale / Mathf.Max(0.1f, massScale), 0.65f, 1.55f);
        public int HandlingRating => skidpadKmh > 0f ? Rate(skidpadKmh, 85.5f, 97.5f)
            : Rate((gripScale + steerScale) * 0.5f + downforceScale * 0.02f - centerOfMassOffset, 0.85f, 1.2f);
        public int WeightRating => Rate(massScale, 0.75f, 1.55f);

        static int Rate(float value, float low, float high) => 1 + Mathf.RoundToInt(Mathf.Clamp01(Mathf.InverseLerp(low, high, value)) * 4f);
    }
}

using System;
using UnityEngine;

namespace CarParty.Cars
{
    public enum DrivingVersion { V1 = 0, V2 = 1 }

    /// <summary>chillDrift's steering assistance, independent of the tyre solver and V1 handling.</summary>
    [Serializable]
    public class DriftV2Settings
    {
        public float normalLock = 40f;
        public float driftLock = 65f;
        public float steerSmoothness = 8f;
        public float assistSmoothness = 10f;
        [Range(0f, 1f)] public float assistStrength = 0.4f;
        public float minAssistSpeedKmh = 15f;
        [Range(0f, 1f)] public float assistedInputShare = 1f;
        public float handbrakeResponseTime = 0.1f;
        [Range(0f, 1f)] public float handbrakeRearGrip = 1f;
        /// <summary>A push along the nose on the throttle, on top of the engine (m/s²; 1 in the source). None: the car sits heavier in a slide.</summary>
        public float forwardAcceleration = 0f;
    }

    public sealed class DriftHandlingV2
    {
        // flat tangents at each key, as in the source prefab
        static readonly AnimationCurve Assist = new(
            new Keyframe(0f, 0f), new Keyframe(15f, 0.3f), new Keyframe(30f, 0.8f),
            new Keyframe(45f, 1f), new Keyframe(90f, 1f));
        // RoadGeneration scene's saved curve, not the script defaults
        static readonly AnimationCurve SpeedSteer = new(
            new Keyframe(-0.054347992f, 1.0006676f, -0.0032175581f, -0.0032175581f),
            new Keyframe(100f, 0.4f, -0.0067316685f, -0.0067316685f));

        float playerAngle;
        public float AssistAngle { get; private set; }
        public float Handbrake { get; private set; }
        public float SlipAngle { get; private set; }

        public void Reset()
        {
            playerAngle = AssistAngle = Handbrake = SlipAngle = 0f;
        }

        public float Step(DriftV2Settings settings, Vector3 localVelocity, float input,
            bool handbrake, bool supported, float dt)
        {
            float speed = new Vector2(localVelocity.x, localVelocity.z).magnitude;
            // road-plane projection: jumping and reversing must not trigger opposite lock
            bool forward = supported && localVelocity.z > 0.5f;
            SlipAngle = forward && speed > 1f
                ? Mathf.Atan2(localVelocity.x, localVelocity.z) * Mathf.Rad2Deg : 0f;
            float slip = Mathf.Abs(SlipAngle);
            float lockAngle = slip > 15f ? settings.driftLock : settings.normalLock;
            float assist = forward && speed * 3.6f > settings.minAssistSpeedKmh && slip >= 5f
                ? Mathf.Sign(SlipAngle) * Assist.Evaluate(slip) * settings.assistStrength * lockAngle : 0f;
            float inputShare = Mathf.Abs(assist) > 0.01f ? settings.assistedInputShare : 1f;
            float target = Mathf.Clamp(input, -1f, 1f) * lockAngle
                * Mathf.Clamp01(SpeedSteer.Evaluate(speed * 3.6f)) * inputShare;
            playerAngle = Mathf.Lerp(playerAngle, target, dt * settings.steerSmoothness);
            AssistAngle = forward ? Mathf.Lerp(AssistAngle, assist, dt * settings.assistSmoothness) : 0f;
            Handbrake = Mathf.MoveTowards(Handbrake, handbrake ? 1f : 0f,
                dt / Mathf.Max(0.01f, settings.handbrakeResponseTime));
            return Mathf.Clamp(playerAngle + AssistAngle, -lockAngle, lockAngle);
        }
    }
}

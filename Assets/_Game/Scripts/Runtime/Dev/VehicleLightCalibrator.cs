using System;
using UnityEngine;

namespace CarParty.Dev
{
    /// <summary>
    /// Interactive tuning rig for vehicle headlights, taillights, and brake lights.
    /// Sliders in the Inspector update the vehicle's lights in real-time in both Edit Mode and Play Mode.
    /// </summary>
    [ExecuteAlways]
    public class VehicleLightCalibrator : MonoBehaviour
    {
        [Header("Current Vehicle")]
        public GameObject currentVehicleInstance;
        public Vector3 spawnRotation = new Vector3(0f, -90f, 0f);

        [Header("Environment Darkness")]
        [Tooltip("Background ambient brightness (0 = pitch black night, 0.04 = dark night, 0.5 = twilight)")]
        [Range(0f, 1f)] public float ambientBrightness = 0.04f;

        [Header("Front Headlights")]
        [Tooltip("Brightness of the front headlights.")]
        [Range(0f, 60f)] public float frontIntensity = 10f;
        [Tooltip("Reach in meters.")]
        [Range(5f, 80f)] public float frontRange = 22f;
        [Tooltip("Beam outer cone angle in degrees.")]
        [Range(15f, 120f)] public float frontSpotAngle = 110f;
        [Tooltip("Beam inner focus angle in degrees (bright center).")]
        [Range(5f, 90f)] public float frontInnerAngle = 69.6f;
        [Tooltip("Downward pitch angle in degrees (higher = points more down onto the road).")]
        [Range(-10f, 30f)] public float frontPitchAngle = 5.3f;
        public Color frontColor = new(1f, 0.92f, 0.8f);
        public LightShadows frontShadows = LightShadows.Soft;

        [Header("Rear Brake & Tail Lights")]
        [Tooltip("Physical red light intensity when headlights are ON (park / running lights).")]
        [Range(0f, 10f)] public float tailRunningLightIntensity = 0.25f;
        [Tooltip("Physical red light intensity when braking.")]
        [Range(0f, 20f)] public float brakeLightIntensity = 1.0f;
        [Tooltip("Lens material emission when headlights are ON.")]
        [Range(0f, 5f)] public float tailRunningLensEmission = 0.84f;
        [Tooltip("Lens material emission when braking.")]
        [Range(0f, 10f)] public float brakeLensEmission = 2.6f;
        [Tooltip("Reach in meters (rear lights should stay compact).")]
        [Range(0.5f, 10f)] public float rearRange = 2.07f;
        [Tooltip("Cone angle in degrees.")]
        [Range(15f, 120f)] public float rearSpotAngle = 120f;
        [Tooltip("Inner cone angle in degrees.")]
        [Range(5f, 90f)] public float rearInnerAngle = 84.7f;
        [Tooltip("Downward pitch angle in degrees (higher = directly hits ground behind bumper).")]
        [Range(0f, 75f)] public float rearPitchAngle = 17f;
        public Color rearColor = new(1f, 0.05f, 0.02f);
        public LightShadows rearShadows = LightShadows.None;

        [Header("Halogen Stop Effect")]
        [Tooltip("Rise time (seconds) for halogen stop light filament to heat up to full brightness.")]
        [Range(0f, 0.5f)] public float halogenWarmUp = 0.10f;
        [Tooltip("Cool-down time (seconds) for halogen stop light filament to fade out.")]
        [Range(0f, 0.8f)] public float halogenCoolDown = 0.22f;

        [Header("Reverse Light")]
        [Range(0f, 5f)] public float reverseEmission = 1.41f;

        [Header("Live Test Switches")]
        public bool headlightsOn = true;
        public bool brakeOn = false;
        public bool reverseOn = false;

        void OnValidate()
        {
            ApplyToInstance();
        }

        void Update()
        {
            ApplyToInstance();
        }

        public void ApplyToInstance()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.15f, 0.18f, 0.25f) * ambientBrightness;

            if (!currentVehicleInstance) return;
            currentVehicleInstance.transform.rotation = Quaternion.Euler(spawnRotation);

            var lampMasks = currentVehicleInstance.transform.Find("LampMasks")
                ?? currentVehicleInstance.transform.Find("Body/LampRig")
                ?? currentVehicleInstance.transform.Find("LampRig");
            if (!lampMasks)
            {
                var anyLight = currentVehicleInstance.GetComponentInChildren<Light>(true);
                if (anyLight) lampMasks = anyLight.transform.parent;
            }

            if (lampMasks)
            {
                // 1. Front Headlights
                var frontDir = new Vector3(-1f, 0f, -Mathf.Tan(frontPitchAngle * Mathf.Deg2Rad)).normalized;
                var frontRot = Quaternion.LookRotation(frontDir);

                foreach (Transform child in lampMasks)
                {
                    if (child.name == "HeadlightBeam")
                    {
                        var light = child.GetComponent<Light>();
                        if (light)
                        {
                            light.enabled = headlightsOn;
                            light.intensity = frontIntensity;
                            light.range = frontRange;
                            light.spotAngle = frontSpotAngle;
                            light.innerSpotAngle = Mathf.Min(frontInnerAngle, frontSpotAngle - 1f);
                            light.color = frontColor;
                            light.shadows = frontShadows;
                            child.localRotation = frontRot;
                        }
                    }
                }

                // 2. Rear BrakeBeams
                bool tailActive = brakeOn || headlightsOn;
                float currentRearLightIntensity = brakeOn ? brakeLightIntensity : tailRunningLightIntensity;
                var rearDir = new Vector3(1f, 0f, -Mathf.Tan(rearPitchAngle * Mathf.Deg2Rad)).normalized;
                var rearRot = Quaternion.LookRotation(rearDir);

                foreach (Transform child in lampMasks)
                {
                    if (child.name == "BrakeBeam")
                    {
                        var light = child.GetComponent<Light>();
                        if (light)
                        {
                            light.enabled = tailActive;
                            light.intensity = currentRearLightIntensity;
                            light.range = rearRange;
                            light.spotAngle = rearSpotAngle;
                            light.innerSpotAngle = Mathf.Min(rearInnerAngle, rearSpotAngle - 1f);
                            light.color = rearColor;
                            light.shadows = rearShadows;
                            child.localRotation = rearRot;
                        }
                    }
                }
            }

            // 3. Emissive lenses and lights via ImportedLampTest
            var lampTest = currentVehicleInstance.GetComponentInChildren<Cars.ImportedLampTest>(true);
            if (lampTest)
            {
                lampTest.Apply(headlightsOn, brakeOn, reverseOn, true,
                    tailRunningLightIntensity, brakeLightIntensity,
                    tailRunningLensEmission, brakeLensEmission,
                    reverseEmission,
                    halogenWarmUp, halogenCoolDown,
                    frontIntensity);
            }

            // 4. Cars using CarLights
            var carLights = currentVehicleInstance.GetComponent<Cars.CarLights>();
            if (carLights)
            {
                Cars.CarLights.Beam = new Cars.CarLights.BeamStyle
                {
                    intensity = frontIntensity,
                    range = frontRange,
                    spread = frontSpotAngle,
                    innerSpread = frontInnerAngle,
                    pitch = frontPitchAngle,
                    shadows = frontShadows != LightShadows.None
                };
                var state = new Cars.CarInputState(
                    throttle: brakeOn ? -1f : (reverseOn ? -1f : 0f),
                    steer: 0f,
                    handbrake: brakeOn,
                    boost: false,
                    horn: false,
                    headlights: headlightsOn,
                    signal: Cars.CarTurnSignal.Off
                ).WithBurnout(brakeOn);
                carLights.ApplyState(state);
            }
        }
    }
}

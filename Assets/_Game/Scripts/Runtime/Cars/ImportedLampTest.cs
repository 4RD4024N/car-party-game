using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Cars
{
    /// <summary>Temporary controls for checking imported lamp surfaces in the showroom.</summary>
    public sealed class ImportedLampTest : MonoBehaviour
    {
        [SerializeField] Renderer front;
        [SerializeField] Renderer rear;
        [SerializeField] Renderer reverse;
        [SerializeField] Light[] beams;
        [SerializeField] Light[] rearBeams;
        [SerializeField] float tailRunningLight = 0.25f;
        [SerializeField] float brakeLight = 1.0f;
        [SerializeField] float tailEmission = 0.84f;
        [SerializeField] float brakeEmission = 2.6f;
        [SerializeField] float reverseEmission = 1.41f;
        static bool headlamps;
        static int lastFrame = -1;
        MaterialPropertyBlock properties;
        SkinnedMeshRenderer paletteBody;
        Material brakePalette;
        int paletteIndex = -1;
        Transform[] extraWheels, rearWheels;
        Quaternion[] extraWheelRest, rearWheelRest;
        Vector3[] extraWheelPosition, rearWheelPosition;

        void Awake()
        {
            EnsureBrakePalette();
            BindExtraWheels();
        }

        // The six-wheel truck shares the rear axle's animation with its additional wheel pair.
        void BindExtraWheels()
        {
            var skin = GetComponentInChildren<SkinnedMeshRenderer>();
            if (!skin) return;
            Transform FindBone(string boneName)
            {
                foreach (var bone in skin.bones) if (bone && bone.name == boneName) return bone;
                return null;
            }
            var middleLeft = FindBone("wheelML"); var middleRight = FindBone("wheelMR");
            var backLeft = FindBone("wheelRL"); var backRight = FindBone("wheelRR");
            if (!middleLeft || !middleRight || !backLeft || !backRight ||
                middleLeft.parent != backLeft.parent || middleRight.parent != backRight.parent) return;
            extraWheels = new[] { middleLeft, middleRight };
            rearWheels = new[] { backLeft, backRight };
            extraWheelRest = new[] { middleLeft.localRotation, middleRight.localRotation };
            rearWheelRest = new[] { backLeft.localRotation, backRight.localRotation };
            extraWheelPosition = new[] { middleLeft.localPosition, middleRight.localPosition };
            rearWheelPosition = new[] { backLeft.localPosition, backRight.localPosition };
        }

        void LateUpdate()
        {
            if (extraWheels == null || !GetComponentInParent<CarController>()) return;
            for (int i = 0; i < extraWheels.Length; i++)
            {
                if (!extraWheels[i] || !rearWheels[i]) continue;
                extraWheels[i].localRotation = rearWheels[i].localRotation * Quaternion.Inverse(rearWheelRest[i]) * extraWheelRest[i];
                extraWheels[i].localPosition = extraWheelPosition[i] + rearWheels[i].localPosition - rearWheelPosition[i];
            }
        }

        void EnsureBrakePalette()
        {
            if (brakePalette && paletteBody && paletteIndex >= 0) return;
            paletteBody = GetComponentInChildren<SkinnedMeshRenderer>();
            string modelName = paletteBody && paletteBody.sharedMesh ? paletteBody.sharedMesh.name : name;
            if (modelName != "SK_veh_Pickup_01" && modelName != "SK_veh_SUV_01" &&
                modelName != "SK_veh_PoliceCarSUV_01" && modelName != "SK_veh_Offroad_01") return;
            var mask = Resources.Load<Texture2D>("PickupBrakeEmission");
            if (!paletteBody || !mask) return;
            var materials = paletteBody.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (!materials[i] || (materials[i].name != "MI_ColorPalette" &&
                    materials[i].name != name + " Brake Palette (runtime)")) continue;
                paletteIndex = i;
                brakePalette = new Material(materials[i]) { name = name + " Brake Palette (runtime)" };
                brakePalette.EnableKeyword("_EMISSION");
                brakePalette.SetTexture("_EmissionMap", mask);
                brakePalette.SetColor("_EmissionColor", Color.black);
                materials[i] = brakePalette;
                paletteBody.sharedMaterials = materials;
                break;
            }
        }

        void OnDestroy()
        {
            if (brakePalette) Destroy(brakePalette);
        }

        public void Configure(Renderer frontLens, Renderer rearLens, Renderer reverseLens, Light[] frontBeams, Light[] backBeams = null)
        { front = frontLens; rear = rearLens; reverse = reverseLens; beams = frontBeams; rearBeams = backBeams; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() { headlamps = false; lastFrame = -1; }

        void Update()
        {
            // A playable car supplies the networked input via CarLights, not the local showroom keys.
            if (GetComponentInParent<CarController>()) return;
            var keys = Keyboard.current;
            if (keys == null) return;
            if (lastFrame != Time.frameCount)
            {
                lastFrame = Time.frameCount;
                if (keys.hKey.wasPressedThisFrame) headlamps = !headlamps;
            }
            Apply(headlamps, keys.bKey.isPressed, keys.rKey.isPressed);
        }

        public void Apply(bool headlightsOn, bool braking, bool reverseOn, bool tailLightsEnabled = true,
            float? customTailRunningLight = null, float? customBrakeLight = null,
            float? customTailEmission = null, float? customBrakeEmission = null,
            float? customReverseEmission = null)
        {
            EnsureBrakePalette();
            Set(front, headlightsOn, new Color(1f, .9f, .72f), 2.5f);
            bool tailActive = tailLightsEnabled && (braking || headlightsOn);

            float tailEm = customTailEmission ?? tailEmission;
            float brakeEm = customBrakeEmission ?? brakeEmission;
            float emissionIntensity = braking ? brakeEm : (headlightsOn && tailLightsEnabled ? tailEm : 0f);

            if (paletteIndex >= 0 && paletteBody)
            {
                // Illuminate the red texels on the original material, including the wrapped side lens.
                // Keep the copied rear-lens overlay off for this model.
                if (rear) rear.enabled = false;
                properties ??= new MaterialPropertyBlock();
                paletteBody.GetPropertyBlock(properties, paletteIndex);
                properties.SetColor("_EmissionColor", new Color(1f, .025f, .01f) * emissionIntensity);
                paletteBody.SetPropertyBlock(properties, paletteIndex);
            }
            else Set(rear, tailActive, new Color(1f, .025f, .01f), emissionIntensity);

            float revEm = customReverseEmission ?? reverseEmission;
            Set(reverse, reverseOn, new Color(0.95f, 0.95f, 0.92f), revEm);

            if (beams != null) foreach (var light in beams) if (light) light.enabled = headlightsOn;
            if (rearBeams != null)
            {
                float tailLightVal = customTailRunningLight ?? tailRunningLight;
                float brakeLightVal = customBrakeLight ?? brakeLight;
                float lightIntensity = braking ? brakeLightVal : tailLightVal;
                foreach (var light in rearBeams)
                {
                    if (!light) continue;
                    light.enabled = tailActive;
                    if (tailActive) light.intensity = lightIntensity;
                }
            }
        }

        void Set(Renderer lamp, bool on, Color color, float intensity)
        {
            if (!lamp) return;
            properties ??= new MaterialPropertyBlock();
            properties.SetTexture("_BaseMap", Texture2D.whiteTexture);
            properties.SetColor("_BaseColor", color * intensity);
            lamp.enabled = on;
            if (on) lamp.SetPropertyBlock(properties);
        }
    }
}

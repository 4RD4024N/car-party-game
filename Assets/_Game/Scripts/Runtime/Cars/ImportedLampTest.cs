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
        [SerializeField] float frontLight = 10.0f;
        [SerializeField] float frontEmission = 2.5f;
        [SerializeField] float tailRunningLight = 0.25f;
        [SerializeField] float brakeLight = 1.0f;
        [SerializeField] float tailEmission = 0.84f;
        [SerializeField] float brakeEmission = 2.6f;
        [SerializeField] float reverseEmission = 1.41f;
        [Header("Halogen Stop & Headlight Effect")]
        [Tooltip("Rise time (seconds) for halogen stop light and headlight filaments to heat up to full brightness.")]
        [SerializeField] float halogenWarmUp = 0.10f;
        [Tooltip("Cool-down time (seconds) for halogen filaments to fade out.")]
        [SerializeField] float halogenCoolDown = 0.22f;
        float currentBrakeGlow;
        float currentHeadlightGlow;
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

        public Renderer FrontLens => front;
        public Renderer RearLens => rear;
        public Light[] FrontBeams => beams;
        public Light[] BackBeams => rearBeams;

        // Which lamps still work (CarLights: smashed in a crash, or flickering in a dent): front left, front right, rear
        // left, rear right. One lens covers both sides on these models: it goes dark only when both its lamps are out;
        // each side's light goes with its own lamp.
        readonly bool[] working = { true, true, true, true };

        /// <summary>Whether lamp <paramref name="index"/> (0 front left, 1 front right, 2 rear left, 3 rear right) lights.</summary>
        public void SetWorking(int index, bool on)
        {
            if (index >= 0 && index < working.Length) working[index] = on;
        }

        // A light's side: 0 the car's left, 1 its right (by where it is on the body, not by its name).
        int SideOf(Transform t) => transform.InverseTransformPoint(t.position).x < 0f ? 0 : 1;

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
            float? customReverseEmission = null,
            float? customHalogenWarmUp = null, float? customHalogenCoolDown = null,
            float? customFrontLight = null, float? customFrontEmission = null)
        {
            EnsureBrakePalette();

            float warmUp = customHalogenWarmUp ?? halogenWarmUp;
            float coolDown = customHalogenCoolDown ?? halogenCoolDown;

            // 1. Headlight halogen thermal response (warm-up / cool-down)
            float targetHeadlight = headlightsOn ? 1f : 0f;
            if (Application.isPlaying)
            {
                if (warmUp <= 0f && targetHeadlight > currentHeadlightGlow)
                {
                    currentHeadlightGlow = targetHeadlight;
                }
                else if (coolDown <= 0f && targetHeadlight < currentHeadlightGlow)
                {
                    currentHeadlightGlow = targetHeadlight;
                }
                else
                {
                    float dt = Mathf.Min(Time.deltaTime, 0.1f);
                    float speed = targetHeadlight > currentHeadlightGlow
                        ? (2.2f / Mathf.Max(0.01f, warmUp))
                        : (2.2f / Mathf.Max(0.01f, coolDown));
                    currentHeadlightGlow = Mathf.Lerp(currentHeadlightGlow, targetHeadlight, 1f - Mathf.Exp(-speed * dt));
                    if (Mathf.Abs(currentHeadlightGlow - targetHeadlight) < 0.002f)
                        currentHeadlightGlow = targetHeadlight;
                }
            }
            else
            {
                currentHeadlightGlow = targetHeadlight;
            }

            bool headlightsActive = currentHeadlightGlow > 0.005f;
            float frontEm = customFrontEmission ?? frontEmission;
            Set(front, headlightsActive && (working[0] || working[1]), new Color(1f, .9f, .72f), frontEm * currentHeadlightGlow);

            // 2. Brake halogen thermal response (warm-up / cool-down)
            float targetBrake = braking ? 1f : 0f;
            if (Application.isPlaying)
            {
                if (warmUp <= 0f && targetBrake > currentBrakeGlow)
                {
                    currentBrakeGlow = targetBrake;
                }
                else if (coolDown <= 0f && targetBrake < currentBrakeGlow)
                {
                    currentBrakeGlow = targetBrake;
                }
                else
                {
                    float dt = Mathf.Min(Time.deltaTime, 0.1f);
                    float speed = targetBrake > currentBrakeGlow
                        ? (2.2f / Mathf.Max(0.01f, warmUp))
                        : (2.2f / Mathf.Max(0.01f, coolDown));
                    currentBrakeGlow = Mathf.Lerp(currentBrakeGlow, targetBrake, 1f - Mathf.Exp(-speed * dt));
                    if (Mathf.Abs(currentBrakeGlow - targetBrake) < 0.002f)
                        currentBrakeGlow = targetBrake;
                }
            }
            else
            {
                currentBrakeGlow = targetBrake;
            }

            bool runningLightActive = tailLightsEnabled && headlightsActive;
            bool rearWorks = working[2] || working[3];
            bool tailActive = tailLightsEnabled && rearWorks && (runningLightActive || currentBrakeGlow > 0.005f);

            float tailEm = customTailEmission ?? tailEmission;
            float brakeEm = customBrakeEmission ?? brakeEmission;
            float baseEm = tailLightsEnabled ? (tailEm * currentHeadlightGlow) : 0f;
            float emissionIntensity = Mathf.Lerp(baseEm, brakeEm, currentBrakeGlow);

            if (paletteIndex >= 0 && paletteBody)
            {
                // Illuminate the red texels on the original material, including the wrapped side lens.
                // Keep the copied rear-lens overlay off for this model.
                if (rear) rear.enabled = false;
                properties ??= new MaterialPropertyBlock();
                paletteBody.GetPropertyBlock(properties, paletteIndex);
                properties.SetColor("_EmissionColor", new Color(1f, .025f, .01f) * (tailLightsEnabled && rearWorks ? emissionIntensity : 0f));
                paletteBody.SetPropertyBlock(properties, paletteIndex);
            }
            else Set(rear, tailActive, new Color(1f, .025f, .01f), emissionIntensity);

            float revEm = customReverseEmission ?? reverseEmission;
            Set(reverse, reverseOn && rearWorks, new Color(0.95f, 0.95f, 0.92f), revEm);

            if (beams != null)
            {
                float frontLightVal = customFrontLight ?? frontLight;
                foreach (var light in beams)
                {
                    if (!light) continue;
                    light.enabled = headlightsActive && working[SideOf(light.transform)];
                    if (headlightsActive) light.intensity = frontLightVal * currentHeadlightGlow;
                }
            }

            if (rearBeams != null)
            {
                float tailLightVal = customTailRunningLight ?? tailRunningLight;
                float brakeLightVal = customBrakeLight ?? brakeLight;
                float baseLightVal = tailLightsEnabled ? (tailLightVal * currentHeadlightGlow) : 0f;
                float lightIntensity = Mathf.Lerp(baseLightVal, brakeLightVal, currentBrakeGlow);
                foreach (var light in rearBeams)
                {
                    if (!light) continue;
                    light.enabled = tailActive && working[2 + SideOf(light.transform)];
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

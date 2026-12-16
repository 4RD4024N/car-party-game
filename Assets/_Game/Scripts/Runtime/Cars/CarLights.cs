using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Fx;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Cars
{
    /// <summary>Drives the car's lamps; rear lamps are copies of the body's red lens faces.</summary>
    [RequireComponent(typeof(CarController), typeof(CarVisuals))]
    public sealed class CarLights : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int LensId = Shader.PropertyToID("_Lens"), HubId = Shader.PropertyToID("_Hub"), BrokenId = Shader.PropertyToID("_Broken");
        static Material lampMaterial;

        // the Car Lamp shader draws bulb, reflector and prisms; without it, the flat glow
        static Material LampMaterial(Material glow)
        {
            if (!lampMaterial)
            {
                var shader = Shader.Find("CarParty/Car Lamp");
                if (shader) lampMaterial = new Material(shader) { name = "CarLamp (shared)" };
            }
            return lampMaterial ? lampMaterial : glow;
        }

        // each lamp shell's middle and reach in its own space (the shader's hot spot)
        readonly Dictionary<Renderer, Vector4> lampHubs = new();

        Vector4 HubOf(Renderer lamp)
        {
            if (lampHubs.TryGetValue(lamp, out var hub)) return hub;
            hub = Vector4.zero;
            if (lamp.TryGetComponent(out MeshFilter filter) && filter.sharedMesh)
            {
                var box = filter.sharedMesh.bounds;
                hub = new Vector4(box.center.x, box.center.y, box.center.z, box.extents.magnitude);
            }
            lampHubs[lamp] = hub;
            return hub;
        }
        static readonly Color White = new(1f, 0.92f, 0.8f);

        /// <summary>Headlight beams of every car here; the night hunt swaps in a torch-like style.</summary>
        public static BeamStyle Beam { get; set; } = BeamStyle.Default;

        /// <summary>Off in the traffic hunt, where cars must look like street traffic with dead lamps.</summary>
        public static bool TailLights { get; set; } = true;

        [System.Serializable]
        public struct BeamStyle
        {
            [Tooltip("Brightness of each beam.")] public float intensity;
            [Tooltip("Reach (m).")] public float range;
            [Tooltip("The cone (degrees).")] public float spread;
            [Tooltip("The bright middle of the cone (degrees): the rest fades to its edge.")] public float innerSpread;
            [Tooltip("Degrees the beams tip down, onto the road ahead.")] public float pitch;
            [Tooltip("0-1: how far the beams now and then dip and stutter.")] public float flicker;
            [Tooltip("A torch's uneven pool (hot middle, a reflector ring) rather than a flat disc.")] public bool torch;
            [Tooltip("The beams cast shadows: nothing lit behind a wall, long shadows off what they hit.")] public bool shadows;

            public static BeamStyle Default => new()
            {
                intensity = 10f,
                range = 22f,
                spread = 110f,
                innerSpread = 69.6f,
                pitch = 5.3f,
                shadows = true
            };
        }
        static readonly Color Red = new(1f, 0.05f, 0.02f);
        static readonly Color Amber = new(1f, 0.48f, 0.025f);

        const string LensName = "RearLens";
        // keyed by model, not body mesh: a dented body is its own copy and would pile up entries
        static readonly Dictionary<(CarModelLibrary, int), Mesh[]> LensMeshes = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => LensMeshes.Clear();

        CarController car;
        CarFx fx;
        CarDamage damage;
        AudioSource hornSource;
        bool hornHeld, hornTune;
        float hornSince, hornLevel;

        /// <summary>The horn picked in the garage (SoundBank.HornOf); -1 is the car's own.</summary>
        public int HornStyle { get; set; } = -1;
        const float HornVolume = 0.6f, HornShortest = 0.16f, HornAttack = 0.012f, HornRelease = 0.07f;
        MaterialPropertyBlock block;
        Transform rig;
        Renderer[] headlights, frontSignals;
        LampFlares flares;
        Renderer[] rearBrake, rearSignal, reverseLights;
        Light[] beams, rearBeams;
        Quaternion[] beamAims;
        CarInputState state;

        [Header("Halogen Stop & Headlight Effect")]
        [Tooltip("Rise time (seconds) for halogen stop light and headlight filaments to heat up to full brightness.")]
        [SerializeField] float halogenWarmUp = 0.10f;
        [Tooltip("Cool-down time (seconds) for halogen filaments to fade out.")]
        [SerializeField] float halogenCoolDown = 0.22f;
        float brakeGlow;
        float headlightGlow;

        void Awake()
        {
            car = GetComponent<CarController>();
            fx = GetComponent<CarFx>();
            block = new MaterialPropertyBlock();
            hornSource = gameObject.AddComponent<AudioSource>();
            SoundBank.Configure3D(hornSource);
            hornSource.dopplerLevel = 0f;
        }

        void OnEnable()
        {
            if (!car) car = GetComponent<CarController>();
            if (!fx) fx = GetComponent<CarFx>();
            block ??= new MaterialPropertyBlock();
        }

        /// <summary>The driver is on the service brake (as the brake lights show it), on every machine</summary>
        public bool ServiceBraking => car && CarController.IsServiceBraking(state.Throttle, car.ForwardSpeed);

        public void ApplyState(CarInputState value)
        {
            if (value.Horn && !state.Horn && hornSource && car && car.IsInWorld && car.InputEnabled)
            {
                var clip = SoundBank.HornOf(HornStyle, car.BodyBounds.size.z);
                if (SoundBank.HornIsTune(HornStyle))
                {
                    // a tune plays through once per press; pressing again starts it over
                    hornTune = true;
                    hornSource.Stop();
                    hornSource.clip = clip;
                    hornSource.loop = false;
                    hornSource.pitch = 1f;
                    hornLevel = 1f;
                    hornSource.volume = HornVolume * VolumeScale();
                    hornSource.Play();
                }
                else
                {
                    if (hornTune || hornSource.clip != clip) hornSource.Stop();
                    hornTune = false;
                    hornSource.clip = clip;
                    hornSource.loop = true;
                    if (!hornSource.isPlaying) { hornSource.pitch = Random.Range(0.97f, 1.03f); hornLevel = 0f; hornSource.volume = 0f; hornSource.Play(); }
                }
                hornHeld = true;
                hornSince = Time.time;
            }
            else if (!value.Horn) hornHeld = false;
            state = value;
        }

        void UpdateHorn()
        {
            if (!hornSource || !hornSource.isPlaying) return;
            if (hornTune)
            {
                if (!car || !car.IsInWorld) hornSource.Stop();
                else hornSource.volume = HornVolume * VolumeScale();
                return;
            }
            bool on = (hornHeld || Time.time - hornSince < HornShortest) && car && car.IsInWorld;
            if (!on) hornHeld = false;
            float step = Time.deltaTime / (on ? HornAttack : HornRelease);
            hornLevel = Mathf.MoveTowards(hornLevel, on ? 1f : 0f, step);
            hornSource.volume = hornLevel * HornVolume * VolumeScale();
            if (!on && hornLevel <= 0f) hornSource.Stop();
        }

        float VolumeScale() => TryGetComponent(out CarAudio carAudio) ? carAudio.VolumeScale : 1f;

        void LateUpdate()
        {
            UpdateHorn();
            var body = transform.Find("Body");
            var imported = body ? body.GetComponent<ImportedLampTest>() : null;
            if (imported)
            {
                UpdateImportedDamage(imported);
                bool importedVisible = car.IsInWorld;
                bool importedBraking = state.Burnout || CarController.IsServiceBraking(state.Throttle, car.ForwardSpeed);
                bool importedReversing = car.ForwardSpeed < -0.5f ||
                    (car.InputEnabled && state.Throttle < -0.05f && car.ForwardSpeed <= 0.5f);
                imported.Apply(importedVisible && state.Headlights, importedVisible && importedBraking, importedVisible && importedReversing, importedVisible && TailLights);
                return;
            }
            boundImported = null;
            var currentRig = transform.Find("Body/LampRig");
            if (rig != currentRig || (rig && headlights == null)) Bind(currentRig);
            if (!rig) return;

            bool visible = car.IsInWorld;
            rig.gameObject.SetActive(visible);
            if (!visible)
            {
                brakeGlow = 0f;
                headlightGlow = 0f;
                for (int side = 0; side < 2; side++)
                {
                    Set(rearBrake[side], Red, false, 0f);
                    Set(reverseLights[side], White, false, 0f);
                }
                return;
            }

            float targetHeadlight = state.Headlights ? 1f : 0f;
            if (Application.isPlaying)
            {
                if (halogenWarmUp <= 0f && targetHeadlight > headlightGlow)
                {
                    headlightGlow = targetHeadlight;
                }
                else if (halogenCoolDown <= 0f && targetHeadlight < headlightGlow)
                {
                    headlightGlow = targetHeadlight;
                }
                else
                {
                    float dt = Mathf.Min(Time.deltaTime, 0.1f);
                    float speed = targetHeadlight > headlightGlow
                        ? (2.2f / Mathf.Max(0.01f, halogenWarmUp))
                        : (2.2f / Mathf.Max(0.01f, halogenCoolDown));
                    headlightGlow = Mathf.Lerp(headlightGlow, targetHeadlight, 1f - Mathf.Exp(-speed * dt));
                    if (Mathf.Abs(headlightGlow - targetHeadlight) < 0.002f)
                        headlightGlow = targetHeadlight;
                }
            }
            else
            {
                headlightGlow = targetHeadlight;
            }

            bool braking = state.Burnout || CarController.IsServiceBraking(state.Throttle, car.ForwardSpeed);
            float targetGlow = braking ? 1f : 0f;
            if (Application.isPlaying)
            {
                if (halogenWarmUp <= 0f && targetGlow > brakeGlow)
                {
                    brakeGlow = targetGlow;
                }
                else if (halogenCoolDown <= 0f && targetGlow < brakeGlow)
                {
                    brakeGlow = targetGlow;
                }
                else
                {
                    float dt = Mathf.Min(Time.deltaTime, 0.1f);
                    float speed = targetGlow > brakeGlow
                        ? (2.2f / Mathf.Max(0.01f, halogenWarmUp))
                        : (2.2f / Mathf.Max(0.01f, halogenCoolDown));
                    brakeGlow = Mathf.Lerp(brakeGlow, targetGlow, 1f - Mathf.Exp(-speed * dt));
                    if (Mathf.Abs(brakeGlow - targetGlow) < 0.002f)
                        brakeGlow = targetGlow;
                }
            }
            else
            {
                brakeGlow = targetGlow;
            }

            bool headlightsActive = headlightGlow > 0.005f;
            bool runningLightActive = TailLights && headlightsActive;
            bool tailActive = TailLights && (runningLightActive || brakeGlow > 0.005f);
            float baseTailIntensity = (TailLights ? 0.84f : 0f) * headlightGlow;
            float tailIntensity = Mathf.Lerp(baseTailIntensity, 2.6f, brakeGlow);

            bool flash = Mathf.Repeat(Time.time * 1.7f, 1f) < 0.5f;
            bool left = flash && (state.Signal == CarTurnSignal.Left || state.Signal == CarTurnSignal.Hazards);
            bool right = flash && (state.Signal == CarTurnSignal.Right || state.Signal == CarTurnSignal.Hazards);
            bool reversing = car.ForwardSpeed < -0.5f ||
                (car.InputEnabled && state.Throttle < -0.05f && car.ForwardSpeed <= 0.5f);

            Set(headlights[0], White, headlightsActive, 2.5f * headlightGlow);
            Set(headlights[1], White, headlightsActive, 2.5f * headlightGlow);
            Set(frontSignals[0], Amber, left, 2.6f);
            Set(frontSignals[1], Amber, right, 2.6f);
            for (int side = 0; side < 2; side++)
            {
                Set(reverseLights[side], White, reversing, 1.41f);
                bool signal = side == 0 ? left : right;
                if (rearSignal[side] == rearBrake[side])
                {
                    if (signal) Set(rearBrake[side], Amber, true, 2.6f);
                    else Set(rearBrake[side], Red, tailActive, tailIntensity);
                }
                else
                {
                    Set(rearBrake[side], Red, tailActive, tailIntensity);
                    Set(rearSignal[side], Amber, signal, 2.6f);
                }
            }
            if (beams != null)
            {
                var style = Beam;
                float glow = Flicker(style.flicker) * headlightGlow;
                float level = style.intensity * glow;
                for (int i = 0; i < beams.Length; i++)
                {
                    if (!beams[i]) continue;
                    beams[i].enabled = headlightsActive && Working(headlights[i]);
                    flares?.Drive(i, beams[i].enabled, glow);
                    if (beams[i].enabled)
                    {
                        beams[i].range = style.range;
                        beams[i].intensity = level;
                        beams[i].spotAngle = style.spread;
                        beams[i].innerSpotAngle = Mathf.Min(style.innerSpread, style.spread);
                        beams[i].cookie = style.torch ? TorchCookie : null;
                        beams[i].shadows = style.shadows ? LightShadows.Soft : LightShadows.None;
                        beams[i].transform.localRotation = beamAims[i] * Quaternion.Euler(style.pitch, 0f, 0f);
                    }
                }
            }
            if (rearBeams != null)
            {
                float baseRearLevel = (TailLights ? 0.25f : 0f) * headlightGlow;
                float rearLevel = Mathf.Lerp(baseRearLevel, 1.0f, brakeGlow);
                for (int i = 0; i < rearBeams.Length; i++)
                {
                    if (!rearBeams[i]) continue;
                    rearBeams[i].enabled = tailActive;
                    if (tailActive)
                    {
                        rearBeams[i].intensity = rearLevel;
                        rearBeams[i].range = 2.07f;
                        rearBeams[i].spotAngle = 120f;
                        rearBeams[i].innerSpotAngle = 84.7f;
                    }
                }
            }
        }

        // mostly steady with a short stutter now and then, from time and car id only (visual only)
        float Flicker(float amount)
        {
            if (amount <= 0f) return 1f;
            float seed = (GetEntityId().GetHashCode() & 1023) * 0.61f;
            float spell = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 0.85f, Mathf.PerlinNoise(Time.time * 0.45f, seed)));
            float stutter = Mathf.PerlinNoise(Time.time * 22f, seed + 7f);
            return 1f - amount * spell * stutter;
        }

        static Texture2D torchCookie;

        // hot middle, reflector ring, streaks; border must be black for a spot cookie
        static Texture2D TorchCookie
        {
            get
            {
                if (torchCookie) return torchCookie;
                const int size = 128;
                torchCookie = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
                {
                    name = "TorchCookie", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                        float r = Mathf.Sqrt(u * u + v * v);
                        float hot = Mathf.Exp(-(r / 0.26f) * (r / 0.26f));
                        float ring = Mathf.Exp(-((r - 0.63f) / 0.05f) * ((r - 0.63f) / 0.05f));
                        float streaks = Mathf.PerlinNoise(Mathf.Atan2(v, u) * 2.3f + 10f, r * 3f) * 0.3f + 0.75f;
                        float rim = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 0.97f, r));
                        float value = (0.32f + 0.68f * hot + 0.18f * ring) * streaks * rim;
                        if (x == 0 || y == 0 || x == size - 1 || y == size - 1) value = 0f;
                        byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
                        pixels[y * size + x] = new Color32(b, b, b, b);
                    }
                torchCookie.SetPixels32(pixels);
                torchCookie.Apply(false, true);
                return torchCookie;
            }
        }

        void Bind(Transform currentRig)
        {
            rig = currentRig;
            brokenLamps.Clear();
            lampHubs.Clear();
            if (!rig) return;
            Renderer Find(string name, bool optional = false)
            {
                foreach (var renderer in rig.GetComponentsInChildren<Renderer>(true))
                    if (renderer.name == name) return renderer;
                if (!optional) Debug.LogError($"[CarParty] Missing {name} on {rig.name}", rig);
                return null;
            }
            headlights = new[] { Find("Headlight_L"), Find("Headlight_R") };
            // sorted by position, not name: an import may mirror the rig
            frontSignals = BySide(Find("TurnFront_L"), Find("TurnFront_R"));
            rearBrake = BySide(Find("Brake_L"), Find("Brake_R"));
            reverseLights = BySide(Find("Reverse_L", optional: true), Find("Reverse_R", optional: true));
            // no rear indicators: blink amber in the tail lamps
            rearSignal = BySide(Find("TurnRear_L", optional: true), Find("TurnRear_R", optional: true));
            for (int side = 0; side < 2; side++)
                if (!rearSignal[side]) rearSignal[side] = rearBrake[side];

            Material glow = LampMaterial(fx ? fx.GlowMaterial : null);
            foreach (var renderer in rig.GetComponentsInChildren<Renderer>(true))
                PrepareLamp(renderer, glow);

            var lenses = BodyRearLenses(rig.parent, glow);
            for (int side = 0; side < 2; side++)
            {
                if (!lenses[side]) continue;
                rearBrake[side] = rearSignal[side] = lenses[side];
            }

            foreach (Transform child in rig)
                if (child.name == "HeadlightBeam" || child.name == "BrakeBeam") Destroy(child.gameObject);
            beams = new Light[2];
            beamAims = new Quaternion[2];
            for (int i = 0; i < beams.Length; i++)
            {
                if (!headlights[i]) continue;
                var holder = new GameObject("HeadlightBeam");
                holder.transform.SetParent(rig);
                var mesh = headlights[i].GetComponent<MeshFilter>().sharedMesh;
                holder.transform.position = headlights[i].transform.TransformPoint(mesh.bounds.center)
                    + transform.forward * 0.04f;
                holder.transform.rotation = transform.rotation;
                beamAims[i] = holder.transform.localRotation;
                var beam = holder.AddComponent<Light>();
                beam.type = LightType.Spot;
                beam.color = White;
                beam.intensity = Beam.intensity;
                beam.range = Beam.range;
                beam.spotAngle = Beam.spread;
                beam.innerSpotAngle = Mathf.Min(Beam.innerSpread, Beam.spread - 1f);
                beam.shadows = Beam.shadows ? LightShadows.Soft : LightShadows.None;
                beam.shadowNearPlane = 0.3f;
                beam.enabled = false;
                holder.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                beams[i] = beam;
            }

            flares?.Destroy();
            flares = LampFlares.Make(transform, rig, headlights);

            rearBeams = new Light[2];
            for (int i = 0; i < rearBeams.Length; i++)
            {
                if (!rearBrake[i]) continue;
                var holder = new GameObject("BrakeBeam");
                holder.transform.SetParent(rig);
                var filter = rearBrake[i].GetComponent<MeshFilter>();
                Vector3 center = filter && filter.sharedMesh ? rearBrake[i].transform.TransformPoint(filter.sharedMesh.bounds.center) : rearBrake[i].transform.position;
                holder.transform.position = center - transform.forward * 0.02f;
                var rearDir = (-transform.forward + Vector3.down * Mathf.Tan(17f * Mathf.Deg2Rad)).normalized;
                holder.transform.rotation = Quaternion.LookRotation(rearDir);
                var beam = holder.AddComponent<Light>();
                beam.type = LightType.Spot;
                beam.color = Red;
                beam.intensity = 0.25f;
                beam.range = 2.07f;
                beam.spotAngle = 120f;
                beam.innerSpotAngle = 84.7f;
                beam.shadows = LightShadows.None;
                beam.shadowNearPlane = 0.2f;
                beam.enabled = false;
                holder.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                rearBeams[i] = beam;
            }
        }

        Renderer[] BySide(Renderer a, Renderer b)
        {
            if (a && b && SideOf(a) > SideOf(b)) return new[] { b, a };
            return new[] { a, b };
        }

        float SideOf(Renderer lamp)
        {
            var filter = lamp.GetComponent<MeshFilter>();
            Vector3 center = filter && filter.sharedMesh ? lamp.transform.TransformPoint(filter.sharedMesh.bounds.center) : lamp.transform.position;
            return transform.InverseTransformPoint(center).x;
        }

        static void PrepareLamp(Renderer renderer, Material glow)
        {
            renderer.sharedMaterial = glow;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
        }

        readonly HashSet<Renderer> brokenLamps = new();
        bool listening;

        // flicker from time and lamp only, breaks from replayed dents: identical on every machine
        bool Working(Renderer lamp)
        {
            if (!lamp) return false;
            if (!damage && !TryGetComponent(out damage)) return true;
            Listen();
            if (brokenLamps.Contains(lamp)) return false;
            var filter = lamp.GetComponent<MeshFilter>();
            Vector3 centre = filter && filter.sharedMesh ? lamp.transform.TransformPoint(filter.sharedMesh.bounds.center) : lamp.transform.position;
            float dent = damage.DentAt(centre);
            if (dent < BrokenFrom * 0.5f) return true;
            if (dent >= BrokenFrom)
            {
                brokenLamps.Add(lamp);
                Break(centre);
                return false;
            }
            float flicker = Mathf.PerlinNoise(Time.time * 9f, (lamp.name.GetHashCode() & 1023) * 0.37f);
            return flicker > Mathf.InverseLerp(BrokenFrom * 0.5f, BrokenFrom, dent) * 0.8f;
        }

        const float LampBreakSpeed = 13f;
        const float LampBreakReach = 1.3f;

        // a hard hit smashes nearby lamps even when the dent sits mid-bumper; replayed, so same everywhere
        void OnHit(in Impact.ImpactEvent e)
        {
            if (e.equivalent < LampBreakSpeed) return;
            if (boundImported)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (importedBroken[i]) continue;
                    Vector3 at = transform.TransformPoint(importedLamps[i]);
                    if ((at - e.point).sqrMagnitude > LampBreakReach * LampBreakReach) continue;
                    importedBroken[i] = true;
                    Break(at);
                }
                return;
            }
            BreakNear(headlights, e.point);
            BreakNear(frontSignals, e.point);
            BreakNear(rearBrake, e.point);
            BreakNear(rearSignal, e.point);
            BreakNear(reverseLights, e.point);
        }

        void BreakNear(Renderer[] lamps, Vector3 point)
        {
            if (lamps == null) return;
            foreach (var lamp in lamps)
            {
                if (!lamp || brokenLamps.Contains(lamp)) continue;
                var filter = lamp.GetComponent<MeshFilter>();
                Vector3 centre = filter && filter.sharedMesh ? lamp.transform.TransformPoint(filter.sharedMesh.bounds.center) : lamp.transform.position;
                if ((centre - point).sqrMagnitude > LampBreakReach * LampBreakReach) continue;
                brokenLamps.Add(lamp);
                Break(centre);
            }
        }

        // four lamp points in car space (front L/R, rear L/R): lights, else lenses, else body corners
        ImportedLampTest boundImported;
        readonly Vector3[] importedLamps = new Vector3[4];
        readonly bool[] importedBroken = new bool[4];

        void UpdateImportedDamage(ImportedLampTest imported)
        {
            if (!damage && !TryGetComponent(out damage)) return;
            Listen();
            if (boundImported != imported) BindImported(imported);
            for (int i = 0; i < 4; i++)
            {
                bool on = true;
                if (importedBroken[i]) on = false;
                else
                {
                    Vector3 at = transform.TransformPoint(importedLamps[i]);
                    float dent = damage.DentAt(at);
                    if (dent >= BrokenFrom)
                    {
                        importedBroken[i] = true;
                        Break(at);
                        on = false;
                    }
                    else if (dent >= BrokenFrom * 0.5f)
                        on = Mathf.PerlinNoise(Time.time * 9f, i * 1.7f + 0.3f) > Mathf.InverseLerp(BrokenFrom * 0.5f, BrokenFrom, dent) * 0.8f;
                }
                imported.SetWorking(i, on);
            }
        }

        void BindImported(ImportedLampTest imported)
        {
            boundImported = imported;
            System.Array.Clear(importedBroken, 0, importedBroken.Length);
            var (centre, half, rotation) = car.BodyBox();
            Vector3 Corner(float x, float z) => transform.InverseTransformPoint(centre + rotation * new Vector3(x * half.x * 0.7f, 0f, z * half.z));
            Pair(imported.FrontBeams, imported.FrontLens, 0, Corner(-1f, 1f), Corner(1f, 1f));
            Pair(imported.BackBeams, imported.RearLens, 2, Corner(-1f, -1f), Corner(1f, -1f));
        }

        void Pair(Light[] lights, Renderer lens, int first, Vector3 left, Vector3 right)
        {
            var found = new List<Vector3>();
            if (lights != null)
                foreach (var light in lights)
                    if (light) found.Add(transform.InverseTransformPoint(light.transform.position));
            if (found.Count >= 2)
            {
                found.Sort((a, b) => a.x.CompareTo(b.x));
                left = found[0];
                right = found[found.Count - 1];
            }
            else if (lens)
            {
                var b = lens.bounds;
                Vector3 c = transform.InverseTransformPoint(b.center);
                float spread = Mathf.Max(0.2f, Vector3.Dot(b.extents, new Vector3(Mathf.Abs(transform.right.x), Mathf.Abs(transform.right.y), Mathf.Abs(transform.right.z))) * 0.7f);
                left = c + Vector3.left * spread;
                right = c + Vector3.right * spread;
            }
            importedLamps[first] = left;
            importedLamps[first + 1] = right;
        }

        void Listen()
        {
            if (listening || !damage) return;
            damage.Repaired += () =>
            {
                brokenLamps.Clear();
                System.Array.Clear(importedBroken, 0, importedBroken.Length);
            };
            damage.HitTaken += OnHit;
            listening = true;
        }

        public int ImportedBrokenCount
        {
            get
            {
                int n = 0;
                foreach (bool b in importedBroken) if (b) n++;
                return n;
            }
        }

        public bool IsBroken(Renderer lamp) => lamp && brokenLamps.Contains(lamp);

        public int BrokenCount => brokenLamps.Count + ImportedBrokenCount;

        void Break(Vector3 centre)
        {
            Vector3 outward = centre - transform.position;
            outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : transform.forward;
            var shards = new Impact.ImpactEvent
            {
                point = centre, normal = outward, speed = 10f, equivalent = 6f,
                surface = Impact.ImpactSurface.Glass, other = Impact.ImpactOther.World,
            };
            FxBursts.Impact(shards, Color.white, Vector3.zero);
            FxBursts.Scrape(centre, outward, Vector3.zero, Impact.ImpactSurface.MetalBarrier, false, 0.5f, 0.05f, Color.white, ref sparkDebt);
            OneShotPool.Play(SoundBank.ImpactClip(ImpactSound.Glass, Random.Range(0, SoundBank.ImpactVariants)), centre,
                0.65f, Random.Range(1.05f, 1.3f), true, 0, 60f);
            if (damage) damage.Soot(centre, 0.22f, 0.9f);
        }

        FxBursts.ScrapeDebt sparkDebt;

        const float BrokenFrom = 0.12f;

        void Set(Renderer renderer, Color color, bool enabled, float intensity)
        {
            if (!renderer) return;
            enabled &= Working(renderer);
            // a smashed lamp stays drawn, dark and cracked, for as long as the car is in the world
            bool broken = brokenLamps.Contains(renderer) && car.IsInWorld && renderer.sharedMaterial == lampMaterial;
            block ??= new MaterialPropertyBlock();
            // lamp meshes have no UVs: the radial glow sprite would sample its transparent corner
            block.SetTexture(BaseMapId, Texture2D.whiteTexture);
            block.SetColor(BaseColorId, broken ? Color.black : color * intensity);
            block.SetFloat(LensId, color == White ? 0f : 1f);
            block.SetFloat(BrokenId, broken ? 1f : 0f);
            block.SetVector(HubId, HubOf(renderer));
            renderer.enabled = enabled || broken;
            if (renderer.enabled) renderer.SetPropertyBlock(block);
        }

        Renderer[] BodyRearLenses(Transform body, Material glow)
        {
            var lenses = new Renderer[2];
            var visuals = GetComponent<CarVisuals>();
            if (!body || !visuals || !visuals.Library || !visuals.Library.Colormap) return lenses;
            if (visuals.Library[visuals.Model].ownMaterials) return lenses;
            MeshFilter bodyMesh = null;
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh || filter.transform.IsChildOf(rig) || filter.name.StartsWith(LensName)) continue;
                if (filter.name.StartsWith("body", System.StringComparison.OrdinalIgnoreCase)) { bodyMesh = filter; break; }
                if (!bodyMesh || filter.sharedMesh.vertexCount > bodyMesh.sharedMesh.vertexCount) bodyMesh = filter;
            }
            if (!bodyMesh) return lenses;

            foreach (Transform child in bodyMesh.transform)
                if (child.name.StartsWith(LensName)) Destroy(child.gameObject);
            var key = (visuals.Library, visuals.Model);
            if (!LensMeshes.TryGetValue(key, out var meshes) || (!meshes[0] && !meshes[1]))
                LensMeshes[key] = meshes = BuildRearLensMeshes(bodyMesh, visuals.Library, visuals.Model, transform);
            for (int side = 0; side < 2; side++)
            {
                if (!meshes[side]) continue;
                var lens = new GameObject(side == 0 ? LensName + "_L" : LensName + "_R");
                lens.transform.SetParent(bodyMesh.transform, false);
                lens.AddComponent<MeshFilter>().sharedMesh = meshes[side];
                var renderer = lens.AddComponent<MeshRenderer>();
                PrepareLamp(renderer, glow);
                lenses[side] = renderer;
            }
            return lenses;
        }

        // red colormap triangles (not a paintable strip) facing back in the rear third, split by side
        static Mesh[] BuildRearLensMeshes(MeshFilter bodyMesh, CarModelLibrary library, int model, Transform car)
        {
            var result = new Mesh[2];
            var mesh = bodyMesh.sharedMesh;
            if (!mesh.isReadable) return result;
            var vertices = mesh.vertices;
            var uvs = mesh.uv;
            var triangles = mesh.triangles;
            if (uvs.Length != vertices.Length) return result;

            var colormap = library.Colormap;
            var paintable = new HashSet<int>(library[model].bodyStrips);
            Matrix4x4 toCar = car.worldToLocalMatrix * bodyMesh.transform.localToWorldMatrix;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var v in vertices)
            {
                float z = toCar.MultiplyPoint3x4(v).z;
                minZ = Mathf.Min(minZ, z);
                maxZ = Mathf.Max(maxZ, z);
            }
            float rearLimit = minZ + (maxZ - minZ) * 0.33f;
            // 8 mm proud so it doesn't z-fight with the paint
            float meshUnit = toCar.MultiplyVector(Vector3.right).magnitude;
            float nudge = 0.008f / Mathf.Max(0.0001f, meshUnit);

            var sides = new[] { new List<Vector3>(), new List<Vector3>() };
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                Vector2 uv = (uvs[a] + uvs[b] + uvs[c]) / 3f;
                int row = Mathf.Clamp((int)(Mathf.Repeat(uv.y, 1f) * CarModelLibrary.StripRows), 0, CarModelLibrary.StripRows - 1);
                int column = Mathf.Clamp((int)(Mathf.Repeat(uv.x, 1f) * CarModelLibrary.StripColumns), 0, CarModelLibrary.StripColumns - 1);
                if (paintable.Contains(row * CarModelLibrary.StripColumns + column)) continue;
                Color color = colormap.GetPixelBilinear(uv.x, uv.y);
                if (color.r < 0.55f || color.g > 0.3f || color.b > 0.3f) continue;

                Vector3 pa = toCar.MultiplyPoint3x4(vertices[a]), pb = toCar.MultiplyPoint3x4(vertices[b]), pc = toCar.MultiplyPoint3x4(vertices[c]);
                Vector3 normal = Vector3.Cross(pb - pa, pc - pa);
                if (normal.sqrMagnitude < 1e-12f) continue;
                normal.Normalize();
                Vector3 center = (pa + pb + pc) / 3f;
                if (normal.z > -0.35f || center.z > rearLimit) continue;

                Vector3 offset = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).normalized * nudge;
                // a lens across the middle (light bar) is cut in two, one half per side
                var corners = new[] { vertices[a] + offset, vertices[b] + offset, vertices[c] + offset };
                var across = new[] { pa.x, pb.x, pc.x };
                AddClipped(sides[0], corners, across, keepLeft: true);
                AddClipped(sides[1], corners, across, keepLeft: false);
            }

            for (int side = 0; side < 2; side++)
            {
                if (sides[side].Count == 0) continue;
                var lens = new Mesh { name = $"{mesh.name}_RearLens_{(side == 0 ? "L" : "R")}" };
                lens.SetVertices(sides[side]);
                var indices = new int[sides[side].Count];
                for (int i = 0; i < indices.Length; i++) indices[i] = i;
                lens.SetTriangles(indices, 0);
                lens.RecalculateNormals();
                lens.RecalculateBounds();
                result[side] = lens;
            }
            return result;
        }

        static void AddClipped(List<Vector3> list, Vector3[] corners, float[] across, bool keepLeft)
        {
            var polygon = new List<Vector3>(4);
            for (int i = 0; i < 3; i++)
            {
                int j = (i + 1) % 3;
                float xi = keepLeft ? -across[i] : across[i], xj = keepLeft ? -across[j] : across[j];
                bool inI = xi >= 0f, inJ = xj >= 0f;
                if (inI) polygon.Add(corners[i]);
                if (inI != inJ) polygon.Add(Vector3.Lerp(corners[i], corners[j], xi / (xi - xj)));
            }
            for (int i = 1; i + 1 < polygon.Count; i++)
            {
                list.Add(polygon[0]);
                list.Add(polygon[i]);
                list.Add(polygon[i + 1]);
            }
        }

        void OnDisable()
        {
            if (hornSource) hornSource.Stop();
            hornHeld = false;
            hornLevel = 0f;
        }
    }
}

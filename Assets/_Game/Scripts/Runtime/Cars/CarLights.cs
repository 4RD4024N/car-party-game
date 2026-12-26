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
        internal static readonly Color White = new(1f, 0.92f, 0.8f);

        /// <summary>Headlight beams of every car here; the night hunt swaps in a torch-like style.</summary>
        public static BeamStyle Beam { get; set; } = BeamStyle.Default;

        /// <summary>Off in the traffic hunt, where cars must look like street traffic with dead lamps.</summary>
        public static bool TailLights { get; set; } = true;

        [System.Serializable]
        public struct BeamStyle
        {
            [Tooltip("Brightness of the pair's brightest spot.")] public float intensity;
            [Tooltip("Reach (m).")] public float range;
            [Tooltip("The cone (degrees).")] public float spread;
            [Tooltip("The bright middle of the cone (degrees): the rest fades to its edge.")] public float innerSpread;
            [Tooltip("Degrees the beams tip down, onto the road ahead.")] public float pitch;
            [Tooltip("0-1: how far the beams now and then dip and stutter.")] public float flicker;
            [Tooltip("A torch's uneven pool (hot middle, a reflector ring) rather than a flat disc.")] public bool torch;
            [Tooltip("The beams cast shadows: nothing lit behind a wall, long shadows off what they hit.")] public bool shadows;

            public static BeamStyle Default => new()
            {
                // dipped headlights: HeadlightCookie shapes them
                intensity = 3600f,
                range = 60f,
                spread = HeadlightCookie.Spread,
                innerSpread = HeadlightCookie.Full,
                pitch = 0.6f,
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
        Renderer[] headlights, frontSignals, sideSignals; // sideSignals: repeaters on the wings, not on every car
        Renderer[] rearBrake, rearSignal, reverseLights;
        CarBeams beams;
        readonly CarPopups popups = new();
        readonly Vector3[] lampPoints = new Vector3[4];
        readonly bool[] lampKnown = new bool[4];

        /// <summary>Lamp i (0, 1 the headlights left and right; 2, 3 the tail lamps) in the world; false where the car has none
        /// or it is broken.</summary>
        public bool LampAt(int i, out Vector3 world)
        {
            world = default;
            if (i < 0 || i > 3 || !lampKnown[i] || headlights == null || rearBrake == null) return false;
            if (!Working(i < 2 ? headlights[i] : rearBrake[i - 2])) return false;
            world = transform.TransformPoint(lampPoints[i]);
            return true;
        }

        /// <summary>Its lamps are on: it wants a share of the real lights (<see cref="CarLightBudget"/>).</summary>
        internal bool WantsLight => isActiveAndEnabled && car && car.IsInWorld && (HeadlightsOn || state.Burnout || ServiceBraking);

        /// <summary>Headlights as the driver has them; a bot's come on by themselves in the dark.</summary>
        bool HeadlightsOn => state.Headlights || AutoHeadlights && CarLightBudget.LampsDue;
        public bool AutoHeadlights { get; set; }
        CarInputState state;

        [Header("Halogen Stop & Headlight Effect")]
        [Tooltip("Rise time (seconds) for halogen stop light and headlight filaments to heat up to full brightness.")]
        [SerializeField] float halogenWarmUp = 0.10f;
        [Tooltip("Cool-down time (seconds) for halogen filaments to fade out.")]
        [SerializeField] float halogenCoolDown = 0.22f;
        float brakeGlow;
        float headlightGlow, reverseGlow;
        readonly float[] signalGlow = new float[2];
        bool led;

        // a lamp on its way to lit or dark: an LED is there at once, a bulb's filament heats up and cools down
        void Filament(ref float glow, bool on)
        {
            float target = on ? 1f : 0f;
            float seconds = on ? halogenWarmUp : halogenCoolDown;
            if (led || seconds <= 0f || !Application.isPlaying)
            {
                glow = target;
                return;
            }
            glow = Mathf.Lerp(glow, target, 1f - Mathf.Exp(-2.2f / Mathf.Max(0.01f, seconds) * Mathf.Min(Time.deltaTime, 0.1f)));
            if (Mathf.Abs(glow - target) < 0.002f) glow = target;
        }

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
            CarLightBudget.Join(this);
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
                beams?.Hide();
                return;
            }
            boundImported = null;
            var currentRig = transform.Find("Body/LampRig");
            if (rig != currentRig || (rig && headlights == null)) Bind(currentRig);
            if (!rig)
            {
                beams?.Hide();
                return;
            }

            bool visible = car.IsInWorld;
            rig.gameObject.SetActive(visible);
            if (!visible)
            {
                brakeGlow = 0f;
                headlightGlow = reverseGlow = signalGlow[0] = signalGlow[1] = 0f;
                beams?.Hide();
                for (int side = 0; side < 2; side++)
                {
                    Set(rearBrake[side], Red, false, 0f);
                    Set(reverseLights[side], White, false, 0f);
                }
                return;
            }

            popups.Step(HeadlightsOn || headlightGlow > 0.02f, Time.deltaTime);
            Filament(ref headlightGlow, HeadlightsOn && popups.Clear);
            Filament(ref brakeGlow, state.Burnout || CarController.IsServiceBraking(state.Throttle, car.ForwardSpeed));

            bool headlightsActive = headlightGlow > 0.005f;
            bool runningLightActive = TailLights && headlightsActive;
            bool tailActive = TailLights && (runningLightActive || brakeGlow > 0.005f);
            float baseTailIntensity = (TailLights ? 0.84f : 0f) * headlightGlow;
            // lenses shine out of the dark: the same strength by day would be a red card, at night it looks dead
            float lens = Mathf.Lerp(1f, NightLens, CarLightBudget.Darkness);
            float tailIntensity = Mathf.Lerp(baseTailIntensity * Mathf.Lerp(1f, NightTail, CarLightBudget.Darkness), 2.6f * lens, brakeGlow);

            bool flash = Mathf.Repeat(Time.time * 1.7f, 1f) < 0.5f;
            Filament(ref signalGlow[0], flash && state.Signal is (CarTurnSignal.Left or CarTurnSignal.Hazards));
            Filament(ref signalGlow[1], flash && state.Signal is (CarTurnSignal.Right or CarTurnSignal.Hazards));
            bool reversing = car.ForwardSpeed < -0.5f ||
                (car.InputEnabled && state.Throttle < -0.05f && car.ForwardSpeed <= 0.5f);
            Filament(ref reverseGlow, reversing);

            Set(headlights[0], White, headlightsActive, 2.5f * lens * headlightGlow);
            Set(headlights[1], White, headlightsActive, 2.5f * lens * headlightGlow);
            Set(frontSignals[0], Amber, signalGlow[0] > 0.01f, 2.6f * signalGlow[0]);
            Set(frontSignals[1], Amber, signalGlow[1] > 0.01f, 2.6f * signalGlow[1]);
            Set(sideSignals[0], Amber, signalGlow[0] > 0.01f, 2.6f * signalGlow[0]);
            Set(sideSignals[1], Amber, signalGlow[1] > 0.01f, 2.6f * signalGlow[1]);
            for (int side = 0; side < 2; side++)
            {
                Set(reverseLights[side], White, reverseGlow > 0.01f, 1.41f * reverseGlow);
                float signal = signalGlow[side];
                if (rearSignal[side] == rearBrake[side])
                {
                    if (signal > 0.01f) Set(rearBrake[side], Amber, true, 2.6f * signal);
                    else Set(rearBrake[side], Red, tailActive, tailIntensity);
                }
                else
                {
                    Set(rearBrake[side], Red, tailActive, tailIntensity);
                    Set(rearSignal[side], Amber, signal > 0.01f, 2.6f * signal);
                }
            }
            PointAt(headlights[0], 0);
            PointAt(headlights[1], 1);
            PointAt(rearBrake[0], 2);
            PointAt(rearBrake[1], 3);
            Throw(Working(headlights[0]), Working(headlights[1]), Working(rearBrake[0]), Working(rearBrake[1]), headlightGlow, brakeGlow);
        }

        // the tail lamps stay a deep red so that the brakes, which bloom, read at once
        const float NightLens = 2.2f, NightTail = 0.6f;

        // what the lit lamps throw on the world round the car
        void Throw(bool frontLeft, bool frontRight, bool rearLeft, bool rearRight, float head, float brake)
        {
            beams ??= new CarBeams(transform);
            beams.Drive(new CarBeams.Frame
            {
                lamps = lampPoints, frontLeft = frontLeft, frontRight = frontRight, rearLeft = rearLeft && TailLights, rearRight = rearRight && TailLights,
                head = head, tail = head, brake = brake, darkness = CarLightBudget.Darkness, grant = CarLightBudget.Of(this),
                style = Beam, flicker = Flicker(Beam.flicker),
            }, Mathf.Min(Time.deltaTime, 0.1f));
        }

        void PointAt(Renderer lamp, int index)
        {
            lampKnown[index] = lamp;
            if (!lamp) return;
            var filter = lamp.GetComponent<MeshFilter>();
            lampPoints[index] = transform.InverseTransformPoint(filter && filter.sharedMesh
                ? lamp.transform.TransformPoint(filter.sharedMesh.bounds.center) : lamp.transform.position);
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
        internal static Texture2D TorchCookie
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
            goneLamps.Clear();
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
            sideSignals = BySide(Find("TurnSide_L", optional: true), Find("TurnSide_R", optional: true));
            rearBrake = BySide(Find("Brake_L"), Find("Brake_R"));
            reverseLights = BySide(Find("Reverse_L", optional: true), Find("Reverse_R", optional: true));
            // no rear indicators: blink amber in the tail lamps
            rearSignal = BySide(Find("TurnRear_L", optional: true), Find("TurnRear_R", optional: true));
            for (int side = 0; side < 2; side++)
                if (!rearSignal[side]) rearSignal[side] = rearBrake[side];

            var visuals = GetComponent<CarVisuals>();
            var entry = visuals && visuals.Library ? visuals.Library[visuals.Model] : null;
            led = entry != null && entry.ledLamps;
            popups.Bind(rig.parent, entry, visuals ? visuals.Parts : default, HeadlightsOn);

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
        // shells of a headlamp unit that has come off the car (CarDamage.PieceLost): not drawn till the car is mended
        readonly HashSet<Renderer> goneLamps = new();
        bool listening;

        // flicker from time and lamp only, breaks from replayed dents: identical on every machine
        bool Working(Renderer lamp)
        {
            if (!lamp) return false;
            if (!damage && !TryGetComponent(out damage)) return true;
            Listen();
            if (brokenLamps.Contains(lamp) || goneLamps.Contains(lamp)) return false;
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
            BreakNear(sideSignals, e.point);
            BreakNear(rearBrake, e.point);
            BreakNear(rearSignal, e.point);
            BreakNear(reverseLights, e.point);
        }

        void BreakNear(Renderer[] lamps, Vector3 point)
        {
            if (lamps == null) return;
            foreach (var lamp in lamps)
            {
                if (!lamp || brokenLamps.Contains(lamp) || goneLamps.Contains(lamp)) continue;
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
                goneLamps.Clear();
                System.Array.Clear(importedBroken, 0, importedBroken.Length);
            };
            damage.HitTaken += OnHit;
            damage.PieceLost += OnPieceLost;
            listening = true;
        }

        // a headlamp unit gone: that side's headlight and front indicator go with it. Any other piece of a split model takes
        // the lamps it carries (a boot lid's tail lamps, a tailgate's third brake light): their shells lie a few mm off its lenses
        void OnPieceLost(CarPiece piece, Vector3 fromMiddle)
        {
            if (piece is CarPiece.HeadlampLeft or CarPiece.HeadlampRight)
            {
                foreach (var lamps in new[] { headlights, frontSignals })
                {
                    if (lamps == null) continue;
                    foreach (var lamp in lamps)
                        if (lamp && SideOf(lamp) < 0f == fromMiddle.x < 0f) goneLamps.Add(lamp);
                }
                return;
            }
            var nodes = damage ? damage.PieceNodes(piece) : null;
            if (nodes == null) return;
            // only the panel's points round a lamp are of use, and most panels have no lamp near
            var close = new List<(Renderer lamp, Bounds box)>();
            foreach (var lamps in new[] { headlights, frontSignals, sideSignals, rearBrake, rearSignal, reverseLights })
            {
                if (lamps == null) continue;
                foreach (var lamp in lamps)
                    if (lamp && !goneLamps.Contains(lamp) && lamp.TryGetComponent(out MeshFilter filter) && filter.sharedMesh)
                        close.Add((lamp, WorldBox(filter)));
            }
            var near = PanelPoints(nodes, close);
            if (near.Count == 0) return;
            foreach (var (lamp, _) in close)
                if (OnPanel(lamp, near)) goneLamps.Add(lamp);
        }

        // m: a shell lies 4-5 mm off its lens; with the cells either side a point within about 3 cm counts, a lamp beside the panel does not
        const float LampOnPanel = 0.015f;

        // a mesh's box in world space with the cells OnPanel looks into round it; right for a hidden node too
        static Bounds WorldBox(MeshFilter filter)
        {
            var b = filter.sharedMesh.bounds;
            var m = filter.transform.localToWorldMatrix;
            var box = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
            for (int k = 0; k < 8; k++)
                box.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
            box.Expand(LampOnPanel * 4f);
            return box;
        }

        // the panel's points near the lamps in world space, hashed into cells of LampOnPanel
        static HashSet<Vector3Int> PanelPoints(IReadOnlyList<Transform> nodes, List<(Renderer lamp, Bounds box)> lamps)
        {
            var cells = new HashSet<Vector3Int>();
            foreach (var node in nodes)
            {
                if (!node) continue;
                foreach (var filter in node.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh = filter.sharedMesh;
                    if (!mesh || !mesh.isReadable) continue;
                    var own = WorldBox(filter);
                    var reach = new Bounds();
                    bool any = false;
                    foreach (var (_, box) in lamps)
                    {
                        if (!box.Intersects(own)) continue;
                        if (!any) reach = box; else reach.Encapsulate(box);
                        any = true;
                    }
                    if (!any) continue;
                    var m = filter.transform.localToWorldMatrix;
                    foreach (var v in mesh.vertices)
                    {
                        var p = m.MultiplyPoint3x4(v);
                        if (reach.Contains(p)) cells.Add(Cell(p));
                    }
                }
            }
            return cells;
        }

        static Vector3Int Cell(Vector3 p) => Vector3Int.FloorToInt(p / LampOnPanel);

        // most of the shell's points have a panel point within a cell or so of them
        static bool OnPanel(Renderer lamp, HashSet<Vector3Int> near)
        {
            if (!lamp.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh || !filter.sharedMesh.isReadable) return false;
            var m = lamp.transform.localToWorldMatrix;
            var points = filter.sharedMesh.vertices;
            int step = Mathf.Max(1, points.Length / 64), tested = 0, hits = 0;
            for (int i = 0; i < points.Length; i += step)
            {
                var c = Cell(m.MultiplyPoint3x4(points[i]));
                tested++;
                bool hit = false;
                for (int x = -1; x <= 1 && !hit; x++)
                for (int y = -1; y <= 1 && !hit; y++)
                for (int z = -1; z <= 1 && !hit; z++)
                    hit = near.Contains(c + new Vector3Int(x, y, z));
                if (hit) hits++;
            }
            return tested > 0 && hits * 2 > tested;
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
            if (goneLamps.Contains(renderer))
            {
                renderer.enabled = false;
                return;
            }
            enabled &= Working(renderer);
            // a smashed lamp stays drawn, dark and cracked, for as long as the car is in the world
            bool broken = brokenLamps.Contains(renderer) && car.IsInWorld && renderer.sharedMaterial == lampMaterial;
            // dark and already off: its look is set when it next lights
            if (!enabled && !broken && !renderer.enabled) return;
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
                if (filter.name.StartsWith(CarDamage.PanelPrefix, System.StringComparison.OrdinalIgnoreCase)) continue;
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

        void OnDestroy() => beams?.Destroy();

        void OnDisable()
        {
            CarLightBudget.Leave(this);
            beams?.Hide();
            if (hornSource) hornSource.Stop();
            hornHeld = false;
            hornLevel = 0f;
        }
    }
}

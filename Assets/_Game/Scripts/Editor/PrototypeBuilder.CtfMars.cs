using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Capture the flag's <b>Mars Üssü</b> (Map_Ctf_Mars): a research base in a red canyon basin, CtfMarsMap.fbx (CtfMarsMap.py), built round the mode's centre.
    /// The model is the whole field: the ground the cars drive on (SOLID_), the cliffs' wall and the obstacles (COL_), the base pads on their mesas, the loose props (BRK_).
    /// The scene adds the light (<see cref="DriftAtmosphere"/>, a low sun from the south in dusty air), drifting dust, the lander's vapour, turning radar dishes, blinking lamps,
    /// and the <see cref="MapLinks"/> giving CaptureTheFlagMode its two base markers and each team's starts.
    /// Built again when the model changes (<see cref="BuildCtfMarsIfOutOfDate"/>); <see cref="RegisterCtfScenes"/> names it among the mode's map scenes and puts it in the build.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int CtfMarsVersion = 3;
        public const string CtfMarsScene = "Map_Ctf_Mars";
        const string CtfMarsModelPath = Root + "/Art/Arenas/CtfMarsMap.fbx";
        const string CtfMarsStampPrefix = "CtfMars #";
        // half the field, as the model's outline has it (CtfMarsMap.py HX, HY)
        static readonly Vector2 CtfMarsHalf = new(70f, 38f);

        // the light comes low from the south, 31 degrees up (CtfMarsMap.py SUN_EL, SUN_AZ)
        static readonly Vector3 CtfMarsSun = new(31f, 156f, 0f);

        static string CtfMarsPath => $"{MapsFolder}/{CtfMarsScene}.unity";

        // kg, a rolling shape or a box, what a hit sounds like: by loose prop type (BRK_<type>_nn)
        static readonly Dictionary<string, (float mass, bool round, Impact.ImpactSurface surface)> CtfMarsProps = new()
        {
            ["crate"] = (28f, false, Impact.ImpactSurface.Plastic),
            ["barrel"] = (36f, true, Impact.ImpactSurface.MetalBarrier),
            ["canister"] = (22f, true, Impact.ImpactSurface.MetalBarrier),
            ["cone"] = (4f, false, Impact.ImpactSurface.Plastic),
            ["panel"] = (24f, false, Impact.ImpactSurface.MetalBarrier),
            ["antenna"] = (16f, false, Impact.ImpactSurface.MetalBarrier),
            ["case"] = (12f, false, Impact.ImpactSurface.Plastic),
        };

        /// <summary>CaptureTheFlagMode's centre as the Playground has it: the modelled fields are built round it</summary>
        static Vector3 CtfMarsPirateCentre()
        {
            var fallback = new Vector3(0f, 300f, 1000f);
            if (!File.Exists(PlaygroundScenePath)) return fallback;
            var match = Regex.Match(File.ReadAllText(PlaygroundScenePath).Replace("\r\n", "\n"),
                @"m_EditorClassIdentifier: CarParty\.Runtime::CarParty\.Modes\.CaptureTheFlagMode\n(?:  (?!center:).*\n)*?  center: \{x: ([-\d.eE+]+), y: ([-\d.eE+]+), z: ([-\d.eE+]+)\}");
            if (!match.Success) return fallback;
            float Value(int group) => float.Parse(match.Groups[group].Value, System.Globalization.CultureInfo.InvariantCulture);
            return new Vector3(Value(1), Value(2), Value(3));
        }

        static string CtfMarsPirateStamp(string modelPath, int version)
        {
            var bytes = File.Exists(modelPath) ? File.ReadAllBytes(modelPath) : new byte[0];
            return Hash128.Compute(System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes))
                                   + "|" + CtfMarsPirateCentre().ToString("F2") + "|v" + version).ToString().Substring(0, 10);
        }

        /// <summary>Model present, scene missing or built from another model / centre / version</summary>
        public static bool CtfMarsOutOfDate()
        {
            if (!File.Exists(CtfMarsModelPath)) return false;
            return !File.Exists(CtfMarsPath)
                   || !File.ReadAllText(CtfMarsPath).Contains("m_Name: " + CtfMarsStampPrefix + CtfMarsPirateStamp(CtfMarsModelPath, CtfMarsVersion));
        }

        public static void BuildCtfMarsIfOutOfDate()
        {
            if (!CtfMarsOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildCtfMarsScene();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>The upkeep's step: the scene when stale, then the mode's map list and the build (no-ops when they hold)</summary>
        public static void UpdateCtfMars()
        {
            BuildCtfMarsIfOutOfDate();
            RegisterCtfScenes();
        }

        [MenuItem("Car Party/Maps/Ctf/Rebuild Mars Üssü")]
        public static void BuildCtfMars()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildCtfMarsScene();
                RegisterCtfScenes();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (!Application.isBatchMode && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>From the command line: builds, registers and checks the scene (<c>-executeMethod CarParty.EditorTools.PrototypeBuilder.BuildAndCheckCtfMars</c>)</summary>
        public static void BuildAndCheckCtfMars()
        {
            BuildCtfMarsScene();
            RegisterCtfScenes();
            bool ok = CheckCtfMars();
            Debug.Log($"[CarParty] Ctf Mars check: {(ok ? "PASS" : "FAIL")}");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        static void BuildCtfMarsScene()
        {
            Vector3 origin = CtfMarsPirateCentre();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(CtfMarsModelPath, "CtfMars", origin);
            new GameObject(CtfMarsStampPrefix + CtfMarsPirateStamp(CtfMarsModelPath, CtfMarsVersion));

            CtfMarsLook(root.transform);
            int props = CtfMarsPirateLooseProps(root.transform, CtfMarsProps);
            int air = CtfMarsAir(root.transform, origin);
            int moving = CtfMarsRig(root.transform);
            var links = CtfMarsPirateLinks(root.transform);

            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            int colliders = root.GetComponentsInChildren<Collider>(true).Length, renderers = root.GetComponentsInChildren<Renderer>(true).Length;
            SaveWithNetworkIds(scene, CtfMarsPath);
            Debug.Log($"[CarParty] {CtfMarsScene} built from {CtfMarsModelPath} at {origin}: {renderers} renderers, {colliders} colliders, {props} loose props, " +
                      $"{air} emitters and lamps, {moving} dishes, {links} starts linked.");
        }

        // the palette's variants: lit windows and lamps, glass and foil; the land beyond the rim throws no shadow
        static void CtfMarsLook(Transform root)
        {
            var glow = MapGlowMaterial("Palette_CtfMars_Glow", 2.1f);
            glow.SetFloat("_FarBoost", 1.2f);
            glow.SetFloat("_FogPierce", 0.8f);
            var gloss = CtfMarsPirateMaterial("CtfMars", "Gloss", 0.82f, 0f);
            var ground = CtfMarsGroundMaterial();
            var rock = CtfMarsRockMaterial();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.Contains("_glow_"))
                {
                    r.sharedMaterial = glow;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (n.Contains("_gloss_")) r.sharedMaterial = gloss;
                else if (n.EndsWith("_ground") || n.EndsWith("_terrain")) r.sharedMaterial = ground;
                else if (n.EndsWith("_cliff") || n.Contains("_rocks")) r.sharedMaterial = rock;
                if (n.Contains("_terrain")) r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // the basin's floor, the mesas' tops and the land beyond: the palette's rust shades (which stand for planks, brick and plaster on other maps) drawn as one regolith,
        // dust a tone darker, the pale caps a tone lighter, the lander's scorch in its own colours; wind ripples from the west, a pebble here and there
        static Material CtfMarsGroundMaterial()
        {
            var m = MapGroundMaterial("CtfMars_Ground", 0,
                ("C66A3D C46A45 B5553C AD5233", GroundSand, "BF6340"),
                ("9C4F32 9E402E A6402F 8F4230 9A5A3C 7A3E30", GroundSand, "AD5639"),
                ("C48D55 B07A45", GroundSand, "C46D45"),
                ("4A4034 3B322C 5A4332 6E4330", GroundSand, null));
            m.SetFloat("_Soften", 0.4f);
            m.SetFloat("_MacroSize", 24f);
            m.SetColor("_MacroColor", new Color(0.9f, 0.8f, 0.76f));
            m.SetFloat("_MacroAmount", 0.7f);
            m.SetFloat("_Grain", 0.45f);
            m.SetFloat("_RippleLength", 0.85f);
            m.SetFloat("_Ripples", 0.5f);
            m.SetFloat("_WindAngle", 20f);
            m.SetFloat("_Speckle", 0.5f);
            m.SetFloat("_Cracks", 0.35f);
            m.SetFloat("_Blotches", 0.4f);
            m.SetFloat("_Weathering", 0.6f);
            return m;
        }

        // the canyon's wall and the loose rock: every cell bare rock in its own colour
        static Material CtfMarsRockMaterial()
        {
            var m = MapGroundMaterial("CtfMars_Rock", GroundRock, ("C48D55", GroundRock, "BE7C4C"));
            m.SetFloat("_Soften", 0f);
            m.SetFloat("_MacroSize", 30f);
            m.SetColor("_MacroColor", new Color(0.9f, 0.84f, 0.8f));
            m.SetFloat("_MacroAmount", 0.5f);
            m.SetFloat("_Grain", 0.4f);
            m.SetFloat("_Cracks", 0.4f);
            m.SetFloat("_CrackSize", 3f);
            m.SetFloat("_Blotches", 0.45f);
            m.SetFloat("_Weathering", 0.8f);
            return m;
        }

        static Material CtfMarsPirateMaterial(string field, string name, float smoothness, float emission, Color? tint = null)
        {
            string path = $"{Root}/Art/Arenas/Palette_{field}_{name}.mat";
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", palette);
            m.SetColor("_BaseColor", tint ?? Color.white);
            m.SetFloat("_Smoothness", smoothness);
            if (emission > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", palette);
                m.SetColor("_EmissionColor", Color.white * emission);
                // URP keeps _EMISSION only on materials flagged as emissive
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The loose props (BRK_, each a body and a network id from SetupPrefixedObjects): the type's own mass and sound, and for round ones a rolling shape over a flat foot
        /// (a capsule alone would not stand, a box would not roll).
        /// </summary>
        static int CtfMarsPirateLooseProps(Transform root, Dictionary<string, (float mass, bool round, Impact.ImpactSurface surface)> types)
        {
            int count = 0;
            foreach (var body in root.GetComponentsInChildren<Rigidbody>(true))
            {
                if (!body.name.StartsWith("BRK_")) continue;
                count++;
                if (!types.TryGetValue(BreakableType(body.name), out var type)) continue;
                body.mass = type.mass;
                Impact.ImpactSurfaceTag.Set(body.gameObject, type.surface);
                var fitted = body.GetComponent<BoxCollider>();
                if (!type.round || !fitted) continue;
                Vector3 size = fitted.size, centre = fitted.center;
                Object.DestroyImmediate(fitted);
                float radius = Mathf.Max(size.x, size.z) * 0.5f, foot = Mathf.Min(0.25f, size.y * 0.25f);
                var capsule = body.gameObject.AddComponent<CapsuleCollider>();
                capsule.direction = 1;
                capsule.radius = radius;
                capsule.height = Mathf.Max(size.y - foot * 0.5f, radius * 2f);
                capsule.center = new Vector3(centre.x, centre.y + size.y * 0.5f - capsule.height * 0.5f, centre.z);
                var flat = body.gameObject.AddComponent<BoxCollider>();
                flat.size = new Vector3(radius * 1.38f, foot, radius * 1.38f);
                flat.center = new Vector3(centre.x, centre.y - size.y * 0.5f + foot * 0.5f, centre.z);
            }
            return count;
        }

        /// <summary>The mode's markers out of the model's MK_ empties: each base on the ground where its flag stands, each team's starts facing the way to drive off</summary>
        static int CtfMarsPirateLinks(Transform root)
        {
            var marks = new GameObject("FlagMarkers").transform;
            marks.SetParent(root, false);
            Transform Base(string team)
            {
                var mark = FindPrefixed(root, $"MK_{team}_BASE");
                return mark ? Marker($"{team} base", marks, mark.position, Quaternion.identity) : null;
            }
            Object[] Starts(string team) => FindAllPrefixed(root, $"MK_{team}_SPAWN_").Select((m, i) => (Object)SpawnAbove(m, marks, $"{team} start {i + 1}", 0f)).ToArray();
            Transform red = Base("RED"), blue = Base("BLUE");
            Object[] redStarts = Starts("RED"), blueStarts = Starts("BLUE");

            string component = $"{typeof(CaptureTheFlagMode).FullName}, {typeof(CaptureTheFlagMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "redBase", array = false, values = new Object[] { red } },
                new() { target = "GameSystems", component = component, field = "blueBase", array = false, values = new Object[] { blue } },
                new() { target = "GameSystems", component = component, field = "redSpawns", array = true, values = redStarts },
                new() { target = "GameSystems", component = component, field = "blueSpawns", array = true, values = blueStarts },
            });
            EditorUtility.SetDirty(links);
            return redStarts.Length + blueStarts.Length;
        }

        // dusty late light; dust drifting low over the field (MK_DUST_), the lander's vapour (MK_VENT_), red lamps blinking on the masts (MK_BLINK_)
        static int CtfMarsAir(Transform root, Vector3 origin)
        {
            var air = new GameObject("Air").transform;
            air.SetParent(root, false);
            var soft = SoftParticleTexture();
            int count = 0;

            var haze = CreateFxMaterial("CtfMarsDust", additive: false, soft);
            haze.SetColor("_BaseColor", new Color(0.86f, 0.55f, 0.36f, 0.16f));
            EditorUtility.SetDirty(haze);
            foreach (var mark in FindAllPrefixed(root, "MK_DUST_"))
            {
                var dust = CtfMarsPirateParticles(air, "Dust " + mark.name, mark.position + Vector3.up * 0.6f, haze, 26);
                var main = dust.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(5f, 9f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var emission = dust.emission;
                emission.rateOverTime = 1.6f;
                var shape = dust.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(26f, 0.6f, 20f);
                var drift = dust.velocityOverLifetime;
                drift.enabled = true;
                drift.space = ParticleSystemSimulationSpace.World;
                drift.x = new ParticleSystem.MinMaxCurve(0.6f, 1.5f);
                drift.y = new ParticleSystem.MinMaxCurve(0.02f, 0.14f);
                drift.z = new ParticleSystem.MinMaxCurve(-0.5f, -0.1f);
                var grow = dust.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.5f));
                CtfMarsPirateFade(dust, 0.3f, 0.6f);
                dust.Play(true);
                count++;
            }

            var puff = CreateFxMaterial("CtfMarsVapour", additive: false, soft);
            puff.SetColor("_BaseColor", new Color(0.95f, 0.93f, 0.9f, 0.3f));
            EditorUtility.SetDirty(puff);
            foreach (var mark in FindAllPrefixed(root, "MK_VENT_"))
            {
                var vent = CtfMarsPirateParticles(air, "Vapour " + mark.name, mark.position, puff, 40);
                vent.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                var main = vent.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var emission = vent.emission;
                emission.rateOverTime = 5f;
                var shape = vent.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 55f;
                shape.radius = 0.9f;
                var grow = vent.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
                CtfMarsPirateFade(vent, 0.15f, 0.4f);
                vent.Play(true);
                count++;
            }

            var lamp = MapGlowMaterial("CtfMars_Beacon", 5f, 0f, new Color(1f, 0.16f, 0.1f));
            lamp.SetFloat("_Rich", 0f);
            lamp.SetFloat("_FogPierce", 0.9f);
            int k = 0;
            foreach (var mark in FindAllPrefixed(root, "MK_BLINK_"))
            {
                var bulb = CreateVisual(PrimitiveType.Sphere, "Beacon " + mark.name, air, Vector3.zero, Quaternion.identity, Vector3.one * (mark.name.Contains("lander") ? 0.35f : 0.9f), lamp);
                bulb.transform.position = mark.position;
                bulb.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                bulb.AddComponent<SumoRoofBlink>().Configure(1.8f, 0.5f, k++ * 0.55f, null);
                count++;
            }

            root.gameObject.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky().Configure(CtfMarsSun, new Color(1f, 0.84f, 0.66f), 1.4f,
                new Color(0.8f, 0.53f, 0.37f), 0.0027f, new Color(0.78f, 0.52f, 0.38f),
                new Color(0.82f, 0.58f, 0.46f), new Color(0.88f, 0.58f, 0.42f), new Color(0.5f, 0.27f, 0.18f), 1.12f);
            return count;
        }

        static ParticleSystem CtfMarsPirateParticles(Transform parent, string name, Vector3 at, Material material, int most)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.startColor = Color.white;
            main.maxParticles = most;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        static void CtfMarsPirateFade(ParticleSystem ps, float full, float hold)
        {
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, full), new GradientAlphaKey(1f, hold), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
        }

        // the radar dishes on the rim turn about their masts (each dish its own object, its origin on the mast's top)
        static int CtfMarsRig(Transform root)
        {
            var dishes = FindAllPrefixed(root, "DECO_CtfMarsMap_dish_");
            for (int i = 0; i < dishes.Length; i++)
            {
                GameObjectUtility.SetStaticEditorFlags(dishes[i].gameObject, 0);
                dishes[i].gameObject.AddComponent<DriftSpin>().Configure(Vector3.up, i % 2 == 0 ? 16f : -12f, i * 7f);
            }
            return dishes.Length;
        }

        /// <summary>
        /// Checks a built capture-the-flag scene against the mode's contract, by the scene's own colliders: the map links (two bases, 4 to 8 starts a side),
        /// every marker on the ground and red's at -X, the starts clear, apart and facing the field, the wall closed all round (rays out from the whole floor),
        /// a way between the bases over the bots' grid, the ground a dropped flag or a reset car lands on being the ground under it, and the loose props standing free.
        /// </summary>
        static bool CtfMarsPirateCheck(string tag, string scenePath, string sceneName, Vector2 half, int leastProps, System.Func<GameObject[], Vector3, System.Action<string>, string> extra = null)
        {
            bool ok = true;
            void Fail(string what)
            {
                ok = false;
                Debug.LogError($"[{tag}] FAIL " + what);
            }

            Vector3 origin = CtfMarsPirateCentre();
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            Physics.SyncTransforms();

            // the highest standing ground under a point, loose props aside
            var hits = new RaycastHit[32];
            float Ground(Vector3 at, float from)
            {
                int n = Physics.RaycastNonAlloc(new Vector3(at.x, from, at.z), Vector3.down, hits, from - origin.y + 30f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.NegativeInfinity;
                for (int i = 0; i < n; i++)
                    if (!hits[i].collider.attachedRigidbody && hits[i].point.y > best) best = hits[i].point.y;
                return best;
            }
            var links = roots.SelectMany(r => r.GetComponentsInChildren<MapLinks>(true)).FirstOrDefault();
            Transform[] Linked(string field) => links ? links.Links.Where(l => l.field == field && l.target == "GameSystems").SelectMany(l => l.values).OfType<Transform>().ToArray()
                : new Transform[0];
            var redBase = Linked("redBase").FirstOrDefault();
            var blueBase = Linked("blueBase").FirstOrDefault();
            Transform[] redStarts = Linked("redSpawns"), blueStarts = Linked("blueSpawns");
            if (!redBase || !blueBase) Fail("the map links give no base markers");
            if (redStarts.Length < 4 || redStarts.Length > 8 || blueStarts.Length != redStarts.Length) Fail($"starts: {redStarts.Length} red, {blueStarts.Length} blue (4 to 8 each)");

            var props = roots.SelectMany(r => r.GetComponentsInChildren<Rigidbody>(true)).Where(b => b.name.StartsWith("BRK_")).ToArray();
            if (redBase && blueBase)
            {
                // markers on the ground, red at -X; the starts clear, apart, inside and facing the field
                float worst = 0f, tight = float.MaxValue, apart = float.MaxValue, turned = 1f;
                int blocked = 0, outside = 0;
                foreach (var (team, home, starts) in new[] { ("red", redBase, redStarts), ("blue", blueBase, blueStarts) })
                {
                    float side = team == "red" ? -1f : 1f;
                    if ((home.position.x - origin.x) * side < 20f) Fail($"{team}'s base is at x {home.position.x - origin.x:F1}");
                    worst = Mathf.Max(worst, Mathf.Abs(Ground(home.position, home.position.y + 4f) - home.position.y));
                    for (int i = 0; i < starts.Length; i++)
                    {
                        var s = starts[i];
                        Vector3 local = s.position - origin;
                        worst = Mathf.Max(worst, Mathf.Abs(Ground(s.position, s.position.y + 4f) - s.position.y));
                        if (Mathf.Abs(local.x) > half.x - 2f || Mathf.Abs(local.z) > half.y - 2f) outside++;
                        if (Physics.OverlapBox(s.position + Vector3.up * 1.1f, new Vector3(1.3f, 0.7f, 2.6f), s.rotation, ~0, QueryTriggerInteraction.Ignore).Length > 0) blocked++;
                        turned = Mathf.Min(turned, Vector3.Dot(s.forward, new Vector3(-side, 0f, 0f)));
                        for (int j = i + 1; j < starts.Length; j++) apart = Mathf.Min(apart, Vector3.Distance(s.position, starts[j].position));
                        foreach (var p in props) tight = Mathf.Min(tight, Vector3.Distance(p.position, s.position));
                        // the row a second lap of cars starts on, 7 m behind
                        if (float.IsNegativeInfinity(Ground(s.position - s.forward * 7f, s.position.y + 4f))) outside++;
                    }
                }
                float padRoom = props.Length == 0 ? 99f : props.Min(p => Mathf.Min(Vector3.Distance(p.position, redBase.position), Vector3.Distance(p.position, blueBase.position)));
                Debug.Log($"[{tag}] Marker check: bases at x {redBase.position.x - origin.x:F1} / {blueBase.position.x - origin.x:F1}, height {redBase.position.y - origin.y:F2} / {blueBase.position.y - origin.y:F2}; " +
                          $"{redStarts.Length} + {blueStarts.Length} starts, farthest off the ground {worst:F2} m, nearest two {apart:F1} m apart, blocked {blocked}, outside {outside}, " +
                          $"least turned to the field {turned:F2}; nearest loose prop {tight:F1} m from a start, {padRoom:F1} m from a base");
                if (worst > 0.15f) Fail($"a marker is {worst:F2} m off the ground");
                if (apart < 6f) Fail($"two starts are {apart:F1} m apart");
                if (blocked > 0 || outside > 0) Fail("a start is blocked or outside the field");
                if (turned < 0.3f) Fail("a start faces away from the field");
                if (tight < 3f || padRoom < 8.5f) Fail("a loose prop stands on a start or a pad");
                if (Mathf.Abs(redBase.position.y - blueBase.position.y) > 0.05f || Mathf.Abs(redBase.position.x + blueBase.position.x - 2f * origin.x) > 0.1f) Fail("the bases are not mirrored");
            }

            // the floor: every place a car can come to stand, 3 m apart: room over it, not inside an obstacle, and reached from a base (down any drop, up no step)
            var above = new RaycastHit[32];
            var tops = new List<RaycastHit>();
            int across = Mathf.FloorToInt(half.x * 2f / 3f) + 1, deep = Mathf.FloorToInt(half.y * 2f / 3f) + 1;
            var columns = new List<Vector3>[across, deep];
            int standing = 0;
            for (int iz = 0; iz < deep; iz++)
            for (int ix = 0; ix < across; ix++)
            {
                var column = columns[ix, iz] = new List<Vector3>();
                int n = Physics.RaycastNonAlloc(origin + new Vector3(-half.x + ix * 3f, 19f, -half.y + iz * 3f), Vector3.down, hits, 40f, ~0, QueryTriggerInteraction.Ignore);
                tops.Clear();
                for (int i = 0; i < n; i++)
                    if (!hits[i].collider.attachedRigidbody) tops.Add(hits[i]);
                tops.Sort((p, q) => p.point.y.CompareTo(q.point.y));
                for (int i = 0; i < tops.Count; i++)
                {
                    Vector3 at = tops[i].point;
                    if (tops[i].normal.y < 0.7f) continue;
                    // over it: an underside first is a roof, the next top first means this ground lies inside a solid
                    float nextTop = float.PositiveInfinity, roof = float.PositiveInfinity;
                    for (int j = i + 1; j < tops.Count; j++)
                        if (tops[j].point.y > at.y + 0.05f) { nextTop = tops[j].point.y; break; }
                    int m = Physics.RaycastNonAlloc(at + Vector3.up * 0.05f, Vector3.up, above, 40f, ~0, QueryTriggerInteraction.Ignore);
                    for (int j = 0; j < m; j++)
                        if (!above[j].collider.attachedRigidbody) roof = Mathf.Min(roof, above[j].point.y);
                    // a ray gives one hit to a collider: asked again from under the roof, anything over this ground buries it
                    float from = Mathf.Min(roof, at.y + 19f) - 0.02f;
                    bool buried = false;
                    m = Physics.RaycastNonAlloc(new Vector3(at.x, from, at.z), Vector3.down, above, from - at.y - 0.05f, ~0, QueryTriggerInteraction.Ignore);
                    for (int j = 0; j < m; j++)
                        if (!above[j].collider.attachedRigidbody) buried = true;
                    if (nextTop < roof || buried || roof - at.y < 2f) continue;
                    column.Add(at);
                    standing++;
                }
            }
            var floor = new List<Vector3>();
            if (redBase && blueBase)
            {
                var reached = new HashSet<(int, int, int)>();
                var open = new Queue<(int, int, int)>();
                foreach (var home in new[] { redBase, blueBase })
                {
                    int ix = Mathf.Clamp(Mathf.RoundToInt((home.position.x - origin.x + half.x) / 3f), 0, across - 1);
                    int iz = Mathf.Clamp(Mathf.RoundToInt((home.position.z - origin.z + half.y) / 3f), 0, deep - 1);
                    for (int k = 0; k < columns[ix, iz].Count; k++)
                        if (Mathf.Abs(columns[ix, iz][k].y - home.position.y) < 1.5f && reached.Add((ix, iz, k))) open.Enqueue((ix, iz, k));
                }
                while (open.Count > 0)
                {
                    var (ix, iz, k) = open.Dequeue();
                    Vector3 here = columns[ix, iz][k];
                    floor.Add(here);
                    foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int jx = ix + dx, jz = iz + dz;
                        if (jx < 0 || jz < 0 || jx >= across || jz >= deep) continue;
                        for (int j = 0; j < columns[jx, jz].Count; j++)
                            if (columns[jx, jz][j].y - here.y <= 1.4f && reached.Add((jx, jz, j))) open.Enqueue((jx, jz, j));
                    }
                }
            }

            // a car cannot leave: rays out from the floor meet a collider inside the field, at bumper, roof and jump height
            int gaps = 0, casts = 0;
            string firstGaps = "";
            float lowest = float.MaxValue, highest = float.MinValue;
            foreach (var at in floor)
            {
                lowest = Mathf.Min(lowest, at.y - origin.y);
                highest = Mathf.Max(highest, at.y - origin.y);
                for (int k = 0; k < 16; k++)
                foreach (float up in new[] { 0.6f, 3f, 9f })
                {
                    var direction = Quaternion.Euler(0f, k * 22.5f + 7f, 0f) * Vector3.forward;
                    casts++;
                    int n = Physics.RaycastNonAlloc(at + Vector3.up * up, direction, hits, 260f, ~0, QueryTriggerInteraction.Ignore);
                    float nearest = float.MaxValue;
                    Vector3 where = default;
                    for (int i = 0; i < n; i++)
                        if (!hits[i].collider.attachedRigidbody && hits[i].distance < nearest) { nearest = hits[i].distance; where = hits[i].point - origin; }
                    if (nearest != float.MaxValue && Mathf.Abs(where.x) <= half.x + 0.3f && Mathf.Abs(where.z) <= half.y + 0.3f) continue;
                    gaps++;
                    if (gaps <= 3) firstGaps += $" [from {at - origin:F1} +{up:0.#} towards {direction.x:F2},{direction.z:F2}: {(nearest == float.MaxValue ? "nothing" : where.ToString("F1"))}]";
                }
            }
            Debug.Log($"[{tag}] Wall check: {floor.Count} of {standing} places to stand are reached from the bases ({lowest:F1}..{highest:F1} m about the centre), {casts} rays out, gaps {gaps}{firstGaps}");
            if (gaps > 0 || floor.Count < 400) Fail("the wall leaves gaps");
            if (lowest < -7f) Fail($"ground {lowest:F1} m under the centre: a car there is taken for fallen (8 m)");

            // what the mode reads under a car (CaptureTheFlagMode.ModelledGroundY: the first standing collider under 4 m above it) is the ground it stands on
            int wrong = 0;
            string sample = "";
            foreach (var at in floor)
            {
                float read = Ground(at + Vector3.up * 0.5f, at.y + 4.5f);
                if (Mathf.Abs(read - at.y) < 0.3f) continue;
                wrong++;
                if (wrong <= 4) sample += $" (at {at - origin:F1}: {read - origin.y:F1})";
            }
            Debug.Log($"[{tag}] Drop check: a flag dropped or a car reset anywhere on the floor lands off its own ground at {wrong} of {floor.Count} places{sample}");
            if (wrong > 0) Fail("something hangs low enough over the floor to catch a dropped flag");

            // the bots' own grid (the mode's BotArea for a modelled field): the bases and the starts are on it and joined
            if (redBase && blueBase)
            {
                var grid = new BotGrid(new Bounds(origin, new Vector3(half.x * 2f + 30f, 40f, half.y * 2f + 30f)));
                int offGrid = redStarts.Concat(blueStarts).Append(redBase).Append(blueBase).Count(t => !grid.IsOpen(t.position));
                bool Joined(Vector3 a, Vector3 b)
                {
                    var path = grid.Path(a, b);
                    return path.Count > 0 && (path[path.Count - 1] - b).sqrMagnitude < 0.01f;
                }
                bool there = Joined(redStarts[0].position, blueBase.position), back = Joined(blueBase.position, redBase.position), other = Joined(blueStarts[0].position, redBase.position);
                float route = 0f;
                var way = grid.Path(redBase.position, blueBase.position);
                Vector3 last = redBase.position;
                foreach (var p in way) { route += Vector3.Distance(last, p); last = p; }
                Debug.Log($"[{tag}] Route check: bots' grid {grid.Width} x {grid.Depth} cells, {grid.OpenCount} drivable; markers off it {offGrid}; " +
                          $"red start to blue base {there}, blue base to red base {back}, blue start to red base {other}; base to base {route:F0} m by {way.Count} legs");
                if (offGrid > 0) Fail("a base or a start is not on the bots' grid");
                if (!there || !back || !other) Fail("no way between the bases");
            }

            // the loose props: a body, a collider and a network id each, standing on the ground inside the field
            int bare = 0, floating = 0;
            foreach (var p in props)
            {
                if (!p.GetComponent<Collider>() || !p.GetComponent<NetworkObject>()) bare++;
                float under = Ground(p.position, p.position.y + 1f);
                if (float.IsNegativeInfinity(under) || p.position.y - under > 0.25f || p.position.y - under < -0.1f) floating++;
            }
            Debug.Log($"[{tag}] Prop check: {props.Length} loose props [{string.Join(", ", props.GroupBy(p => BreakableType(p.name)).Select(g => $"{g.Key} x{g.Count()} {g.First().mass:0} kg"))}], " +
                      $"without a collider or a network id {bare}, off the ground {floating}");
            if (props.Length < leastProps || bare > 0 || floating > 0) Fail("the loose props are not as they should be");

            string more = extra?.Invoke(roots, origin, Fail);
            if (!string.IsNullOrEmpty(more)) Debug.Log($"[{tag}] {more}");

            bool inBuild = EditorBuildSettings.scenes.Any(b => b.path == scenePath && b.enabled);
            var listed = File.Exists(PlaygroundScenePath) ? CtfMapScenesInFile(File.ReadAllText(PlaygroundScenePath)) : null;
            Debug.Log($"[{tag}] Registered: in the build {inBuild}, CaptureTheFlagMode.mapScenes [{(listed == null ? "?" : string.Join(", ", listed))}], centre {origin}");
            if (!inBuild || listed == null || !listed.Contains(sceneName)) Fail("the scene is not registered with the mode");
            return ok;
        }

        public static bool CheckCtfMars() => CtfMarsPirateCheck("CtfMars", CtfMarsPath, CtfMarsScene, CtfMarsHalf, 20, (roots, origin, fail) =>
        {
            int dishes = roots.SelectMany(r => r.GetComponentsInChildren<DriftSpin>(true)).Count();
            int lamps = roots.SelectMany(r => r.GetComponentsInChildren<SumoRoofBlink>(true)).Count();
            var air = roots.SelectMany(r => r.GetComponentsInChildren<DriftAtmosphere>(true)).FirstOrDefault();
            if (dishes < 4 || lamps < 3 || !air) fail("the dishes, the lamps or the air are missing");
            return $"Rig check: {dishes} turning dishes, {lamps} blinking lamps, atmosphere {(air ? "set" : "MISSING")}";
        });
    }
}

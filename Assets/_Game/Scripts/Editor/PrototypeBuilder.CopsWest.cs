using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Hırsız Polis's "Altına Hücum Kasabası" (MapPlan 3.20.3): its own map scene, Map_Cops_West, from the whole-scene
    /// model Art/Arenas/CopsWest.fbx (ArtSource/Maps/_build/CopsWest.py) - a Wild West gold-rush town on a dusty afternoon.
    /// <list type="bullet">
    /// <item>The cops start at the sheriff's office on the main street, the robbers at the barn on the far side of the
    /// river (the hideout). A river ford with deep pools each side and two mine-cart tunnels through the mesa are the only
    /// ways between the halves.</item>
    /// <item>The deep pools are WATER_ meshes, so the mode's Soaked takes them as it takes the city's water; the ford's
    /// water is a look (DECO_).</item>
    /// <item>Every field of the mode the map fills goes through <see cref="MapLinks"/> as on the city. The ground lies at
    /// y = 0, at the city's place, so the mode's fall height (-5) stands: nothing here is under -2.5.</item>
    /// <item>A dusty afternoon: <see cref="DriftAtmosphere"/>; <see cref="CopsWestRig"/> moves the carts and the small life.</item>
    /// </list>
    /// Built again by <see cref="BuildCopsWestIfOutOfDate"/> when the model changes (a stamp in the scene).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int CopsWestVersion = 1;
        public const string CopsWestScene = "Map_Cops_West";
        const string CopsWestModel = Root + "/Art/Arenas/CopsWest.fbx";
        const string CopsWestStampPrefix = "CopsWest #";
        // The city's place (only one of them is ever loaded): nothing of the Playground's is near it.
        static readonly Vector3 CopsWestOrigin = new(700f, 0f, 0f);

        static string CopsWestScenePath => $"{MapsFolder}/{CopsWestScene}.unity";

        static string CopsWestStamp()
        {
            var bytes = File.Exists(CopsWestModel) ? File.ReadAllBytes(CopsWestModel) : new byte[0];
            using var md5 = System.Security.Cryptography.MD5.Create();
            return Hash128.Compute(System.Convert.ToBase64String(md5.ComputeHash(bytes)) + "|v" + CopsWestVersion).ToString().Substring(0, 10);
        }

        /// <summary>The model is there and the scene is missing or was built from another version of it.</summary>
        public static bool CopsWestMapOutOfDate()
        {
            if (!File.Exists(CopsWestModel)) return false;
            return !File.Exists(CopsWestScenePath)
                   || !File.ReadAllText(CopsWestScenePath).Contains("m_Name: " + CopsWestStampPrefix + CopsWestStamp());
        }

        /// <summary>The upkeep: Map_Cops_West built again if its model changed, and the mode told about it (the open scenes kept).</summary>
        public static void BuildCopsWestIfOutOfDate()
        {
            bool build = CopsWestMapOutOfDate();
            bool register = File.Exists(CopsWestModel) && !CopsWestRegistered();
            if (!build && !register) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                if (build) BuildCopsWestMap();
                RegisterCopsWest();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Hırsız Polis/Rebuild Altına Hücum Kasabası (Map_Cops_West)")]
        public static void BuildCopsWestMap()
        {
            if (!File.Exists(CopsWestModel))
            {
                Debug.LogError($"[CarParty] {CopsWestModel} is missing: run ArtSource/Maps/_build/CopsWest.py in Blender first.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var root = InstantiatePrefixedModel(CopsWestModel, "CopsWest", CopsWestOrigin);
            new GameObject(CopsWestStampPrefix + CopsWestStamp());
            var top = root.transform;

            // ---- the markers
            var cops = FindAllPrefixed(top, "MK_SPAWN_COP_");
            var robbers = FindAllPrefixed(top, "MK_SPAWN_ROBBER_");
            var lootPoints = FindAllPrefixed(top, "MK_LOOT_");
            var respawns = FindAllPrefixed(top, "MK_RESPAWN_");

            // ---- the gold bags and the drop-off zones, as on the city (see AddCopsAndRobbers)
            var lootBeam = CreateFxMaterial("LootBeam", additive: true, SoftParticleTexture());
            lootBeam.SetColor("_BaseColor", new Color(1f, 0.75f, 0.2f, 0.35f));
            var zoneGlow = CreateFxMaterial("DropZoneGlow", additive: true, SoftParticleTexture());
            zoneGlow.SetColor("_BaseColor", new Color(0.2f, 1f, 0.35f, 0.3f));
            EditorUtility.SetDirty(lootBeam);
            EditorUtility.SetDirty(zoneGlow);

            var modeObjects = new GameObject("CopsAndRobbers").transform;
            var bags = new List<Object>();
            for (int i = 0; i < lootPoints.Length; i++)
            {
                var bag = new GameObject($"Loot_{i + 1:00}");
                bag.transform.SetParent(modeObjects, false);
                bag.transform.position = lootPoints[i].position;
                DressLootBag(bag);
                CreateVisual(PrimitiveType.Cylinder, "Beam", bag.transform, new Vector3(0f, 14f, 0f), Quaternion.identity,
                    new Vector3(0.8f, 14f, 0.8f), lootBeam);
                bag.SetActive(false);
                bags.Add(bag);
            }

            // A zone's radius is its marker's scale (CopsAndRobbersMode.DropRadius): scale * 0.5 + 1. The radii are where
            // the model's MK_RADIUS_ empties stand, so the numbers live in one place (CopsWest.py).
            var zoneMarkers = new List<Object>();
            var zoneLooks = new List<Object>();
            void AddZone(string marker, string radiusMarker)
            {
                var at = FindPrefixed(top, marker);
                var edge = FindPrefixed(top, radiusMarker);
                if (!at || !edge)
                {
                    Debug.LogError($"[CarParty] {CopsWestModel} has no {marker} / {radiusMarker}.");
                    return;
                }
                Vector3 flat = edge.position - at.position;
                flat.y = 0f;
                float radius = flat.magnitude;
                var zone = Marker("Zone_" + marker, modeObjects, at.position, Quaternion.identity);
                zone.localScale = Vector3.one * Mathf.Max(1.6f, (radius - 1f) * 2f);
                zoneMarkers.Add(zone);

                var look = new GameObject($"DropZone_{marker}");
                look.transform.SetParent(modeObjects, false);
                look.transform.position = at.position;
                CreateVisual(PrimitiveType.Cylinder, "Ring", look.transform, new Vector3(0f, 0.08f, 0f), Quaternion.identity,
                    new Vector3(radius * 2f, 0.04f, radius * 2f), zoneGlow);
                CreateVisual(PrimitiveType.Cylinder, "Column", look.transform, new Vector3(0f, 3f, 0f), Quaternion.identity,
                    new Vector3(radius * 2f, 3f, radius * 2f), zoneGlow);
                look.SetActive(false);
                zoneLooks.Add(look);
            }
            AddZone("MK_HIDEOUT", "MK_RADIUS_HIDEOUT"); // the robbers' base: the mode finds it by its nearness to their spawns
            foreach (var escape in FindAllPrefixed(top, "MK_ESCAPE_"))
                AddZone(escape.name, "MK_RADIUS_ESCAPE_" + escape.name.Substring("MK_ESCAPE_".Length));

            // ---- the see-through water
            var water = CopsWestSeeThrough("Water", new Color(0.82f, 1f, 0.92f, 0.72f), 0.9f);
            var fordWater = CopsWestSeeThrough("FordWater", new Color(0.9f, 1f, 0.95f, 0.45f), 0.9f);
            foreach (var r in top.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("WATER_CopsWest"))
                {
                    r.sharedMaterial = water;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (r.name.StartsWith("DECO_CopsWestFordWater"))
                {
                    r.sharedMaterial = fordWater;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (r.name.StartsWith("DECO_CopsWestFarDesert") || r.name.StartsWith("DECO_CopsWestFarButtes") || r.name.StartsWith("MOV_CopsWestFoam")
                         || r.name.StartsWith("MOV_CopsWestFall") || r.name.StartsWith("DECO_CopsWestFalls") || r.name.StartsWith("MOV_CopsWestFlame"))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            // ---- the lamps: real lights in the dark of the tunnels, and the camp fire
            var lights = new List<Light>();
            foreach (var mark in FindAllPrefixed(top, "MK_LAMP_"))
                lights.Add(CopsWestLight(mark, new Color(1f, 0.74f, 0.4f), 3.2f, 15f));
            var fireMark = FindPrefixed(top, "MK_LIGHT_Fire");
            if (fireMark) lights.Add(CopsWestLight(fireMark, new Color(1f, 0.55f, 0.2f), 2.2f, 11f));

            // ---- what moves
            var rig = root.AddComponent<CopsWestRig>();
            var carts = new List<CopsWestRig.Cart>();
            foreach (var cart in FindAllPrefixed(top, "MOV_CopsWestCart_"))
            {
                string key = cart.name.Substring("MOV_CopsWestCart_".Length);
                var a = FindPrefixed(top, $"MK_CART_{key}_A");
                var b = FindPrefixed(top, $"MK_CART_{key}_B");
                if (!a || !b)
                {
                    Debug.LogError($"[CarParty] {CopsWestModel}: no run for {cart.name}.");
                    continue;
                }
                cart.gameObject.AddComponent<BoxCollider>(); // sized to the mesh
                var body = cart.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                carts.Add(new CopsWestRig.Cart { cart = cart, a = a.position, b = b.position });
            }
            // Cart 1 in tunnel A, half a run off the coupled pair (2, 3) in tunnel B.
            float[] phases = carts.Select((_, i) => i == 0 ? 0.5f : 0f).ToArray();

            var spinners = new List<CopsWestRig.Spinner>();
            void Spin(string part, string axisKey, float speed, float swing = 0f, float rate = 0f, float phase = 0f)
            {
                var t = FindPrefixed(top, part);
                var a = FindPrefixed(top, $"MK_AXIS_{axisKey}_A");
                var b = FindPrefixed(top, $"MK_AXIS_{axisKey}_B");
                if (!t || !a || !b)
                {
                    Debug.LogWarning($"[CarParty] {CopsWestModel}: no {part} or axis {axisKey}.");
                    return;
                }
                spinners.Add(new CopsWestRig.Spinner { part = t, axis = (b.position - a.position).normalized, speed = speed, swing = swing, swingRate = rate, phase = phase });
            }
            Spin("MOV_CopsWestWaterWheel", "WaterWheel", 26f);
            Spin("MOV_CopsWestWindWheel", "Wind", 62f);
            Spin("MOV_CopsWestSheave", "Sheave", 48f);
            Spin("MOV_CopsWestSaloonSign", "SaloonSign", 0f, 9f, 0.38f);
            Spin("MOV_CopsWestDoor_L", "Door", 0f, 13f, 0.3f);
            Spin("MOV_CopsWestDoor_R", "Door", 0f, -13f, 0.3f);
            Spin("MOV_CopsWestFlag", "Flag", 0f, 16f, 0.42f);

            var drifts = new List<CopsWestRig.Drift>();
            void Slide(Transform part, string a, string b, float seconds, float phase, float roll)
            {
                var from = FindPrefixed(top, a);
                var to = FindPrefixed(top, b);
                if (from && to) drifts.Add(new CopsWestRig.Drift { part = part, a = from.position, b = to.position, seconds = seconds, phase = phase, roll = roll });
            }
            var foam = FindAllPrefixed(top, "MOV_CopsWestFoam_");
            for (int i = 0; i < foam.Length; i++)
            {
                string key = foam[i].name.Substring("MOV_CopsWestFoam_".Length);
                Slide(foam[i], $"MK_FOAM_{key}_A", $"MK_FOAM_{key}_B", 34f, i * 0.37f % 1f, 0f);
            }
            var falls = FindAllPrefixed(top, "MOV_CopsWestFall_");
            for (int i = 0; i < falls.Length; i++)
            {
                string key = falls[i].name.Substring("MOV_CopsWestFall_".Length);
                Slide(falls[i], $"MK_FALL_{key}_A", $"MK_FALL_{key}_B", 1.6f, i * 0.29f % 1f, 0f);
            }
            var weeds = FindAllPrefixed(top, "MOV_CopsWestTumble_");
            for (int i = 0; i < weeds.Length; i++)
            {
                string key = weeds[i].name.Substring("MOV_CopsWestTumble_".Length);
                Slide(weeds[i], $"MK_TUMBLE_{key}_A", $"MK_TUMBLE_{key}_B", 26f + i * 5f, i * 0.23f, 0.6f);
            }
            rig.Configure(carts.ToArray(), phases, spinners.ToArray(), drifts.ToArray(), lights.ToArray(), FindAllPrefixed(top, "MOV_CopsWestFlame"));
            EditorUtility.SetDirty(rig);

            // ---- the street's dust, the smoke of the forge and the engine
            var dust = CreateFxMaterial("CopsWestDust", additive: false, SoftParticleTexture());
            dust.SetColor("_BaseColor", new Color(0.9f, 0.76f, 0.56f, 0.22f));
            var smoke = CreateFxMaterial("CopsWestSmoke", additive: false, SoftParticleTexture());
            smoke.SetColor("_BaseColor", new Color(0.32f, 0.3f, 0.28f, 0.42f));
            EditorUtility.SetDirty(dust);
            EditorUtility.SetDirty(smoke);
            CopsWestDust(FindPrefixed(top, "MK_DUST_Street"), new Vector3(170f, 2f, 16f), dust);
            CopsWestDust(FindPrefixed(top, "MK_DUST_North"), new Vector3(190f, 2f, 50f), dust);
            foreach (var mark in FindAllPrefixed(top, "MK_SMOKE_")) CopsWestSmoke(mark, smoke);

            // ---- the invisible shell round the canyon walls, and a lid (no ramp here, but a car can be shoved)
            CopsWestShell();

            // ---- a dusty afternoon: a low warm sun from the west, tan haze, a pale gold sky
            root.AddComponent<DriftAtmosphere>().Within(600f).ClearToSky().Configure(new Vector3(29f, 118f, 0f), new Color(1f, 0.82f, 0.58f), 1.65f,
                new Color(0.86f, 0.71f, 0.52f), 0.0031f, new Color(0.84f, 0.74f, 0.58f),
                new Color(0.82f, 0.74f, 0.62f), new Color(0.98f, 0.8f, 0.58f), new Color(0.52f, 0.38f, 0.24f), 1.05f);

            // ---- the map's links into the Playground's mode, as Map_City has them
            var mixed = new List<Object>();
            for (int i = 0; i < 4; i++)
            {
                if (i < cops.Length) mixed.Add(cops[i]);
                if (i < robbers.Length) mixed.Add(robbers[i]);
            }
            string modeType = $"{typeof(CopsAndRobbersMode).FullName}, {typeof(CopsAndRobbersMode).Assembly.GetName().Name}";
            string lootType = $"{typeof(LootState).FullName}, {typeof(LootState).Assembly.GetName().Name}";
            MapLinks.Link Link(string component, string field, IEnumerable<Object> values) =>
                new() { target = "GameSystems", component = component, field = field, array = true, values = values.ToArray() };
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                Link(lootType, "loot", bags),
                Link(lootType, "dropZones", zoneLooks),
                Link(modeType, "spawnPoints", mixed),
                Link(modeType, "copSpawns", cops),
                Link(modeType, "robberSpawns", robbers),
                Link(modeType, "lootPoints", lootPoints),
                Link(modeType, "dropZones", zoneMarkers),
                Link(modeType, "respawnPoints", respawns),
            });
            EditorUtility.SetDirty(links);

            SaveWithNetworkIds(scene, CopsWestScenePath);
            Debug.Log($"[CarParty] {CopsWestScene} built from {CopsWestModel}: {cops.Length} cop / {robbers.Length} robber starts, {lootPoints.Length} bags, " +
                      $"{zoneMarkers.Count} drop-offs, {respawns.Length} put-back points, {carts.Count} carts, {spinners.Count} turning parts, {lights.Count} lamps.");
        }

        static Light CopsWestLight(Transform mark, Color color, float intensity, float range)
        {
            var go = new GameObject("Lamp_" + mark.name);
            go.transform.SetParent(mark, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        // Soft motes hanging in the air, drifting with the wind.
        static void CopsWestDust(Transform at, Vector3 size, Material material)
        {
            if (!at) return;
            var go = new GameObject("Dust");
            go.transform.SetPositionAndRotation(at.position, Quaternion.identity);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 6f);
            main.startColor = Color.white;
            main.maxParticles = 70;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 6f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = size;
            shape.randomDirectionAmount = 1f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play(true);
        }

        static void CopsWestSmoke(Transform mark, Material material)
        {
            var go = new GameObject("Smoke");
            go.transform.SetParent(mark, false);
            go.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.maxParticles = 30;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 4f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.25f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 3.2f));
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play(true);
        }

        // Box colliders just outside the canyon's foot (its rock is the wall a car meets): 30 m tall, and a lid at +25 m.
        static void CopsWestShell()
        {
            var shell = new GameObject("Shell").transform;
            shell.position = CopsWestOrigin;
            void Side(string name, Vector3 centre, Vector3 size)
            {
                var go = new GameObject(name);
                go.transform.SetParent(shell, false);
                go.transform.localPosition = centre;
                go.AddComponent<BoxCollider>().size = size;
            }
            const float halfX = 127f, halfZ = 99f, thick = 6f;
            Side("East", new Vector3(halfX + thick / 2f, 13f, 0f), new Vector3(thick, 30f, 2f * (halfZ + thick)));
            Side("West", new Vector3(-halfX - thick / 2f, 13f, 0f), new Vector3(thick, 30f, 2f * (halfZ + thick)));
            Side("North", new Vector3(0f, 13f, halfZ + thick / 2f), new Vector3(2f * halfX, 30f, thick));
            Side("South", new Vector3(0f, 13f, -halfZ - thick / 2f), new Vector3(2f * halfX, 30f, thick));
            Side("Lid", new Vector3(0f, 28f, 0f), new Vector3(2f * halfX, 6f, 2f * halfZ));
        }

        /// <summary>The palette, see-through (URP Lit, alpha blended): the river.</summary>
        static Material CopsWestSeeThrough(string name, Color tint, float smoothness)
        {
            string path = $"{Root}/Art/Arenas/CopsWest_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static bool CopsWestRegistered() =>
            EditorBuildSettings.scenes.Any(b => b.path == CopsWestScenePath && b.enabled)
            && (!File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + CopsWestScene));

        /// <summary>
        /// The mode plays the town too: the map goes on CopsAndRobbersMode's mapScenes (its single mapScene, the city,
        /// first in the list) and into the build. Whatever other maps the list has stay.
        /// </summary>
        public static void RegisterCopsWest()
        {
            if (!File.Exists(CopsWestScenePath) || CopsWestRegistered()) return;
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == CopsWestScenePath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(CopsWestScenePath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();

            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var sceneRoot in playground.GetRootGameObjects())
            foreach (var mode in sceneRoot.GetComponentsInChildren<CopsAndRobbersMode>(true))
            {
                var so = new SerializedObject(mode);
                var single = so.FindProperty("mapScene");
                var scenes = so.FindProperty("mapScenes");
                var names = Enumerable.Range(0, scenes.arraySize).Select(i => scenes.GetArrayElementAtIndex(i).stringValue).ToList();
                if (names.Count == 0 && !string.IsNullOrEmpty(single.stringValue)) names.Add(single.stringValue);
                if (!names.Contains(CopsWestScene)) names.Add(CopsWestScene);
                scenes.arraySize = names.Count;
                for (int i = 0; i < names.Count; i++) scenes.GetArrayElementAtIndex(i).stringValue = names[i];
                single.stringValue = string.Empty;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log($"[CarParty] Hırsız Polis plays {CopsWestScene} too.");
        }
    }
}

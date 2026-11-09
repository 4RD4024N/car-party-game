using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Cameras;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// HIRSIZ POLİS "Kapadokya" (docs/MapPlan.md 3.20 #2): Map_Cops_Capp, from ArtSource/Maps/_build/CopsCapp.py's whole-scene
    /// model (Art/Arenas/CopsCapp.fbx). Twisting valleys between fairy chimneys at sunrise, a central basin, cave houses,
    /// hot-air balloons overhead. The robbers' hideout is a cave church you drive into; the police post stands at the opposite
    /// corner; the escapes are the balloon field, the caravanserai and the dovecotes. Gold lies in the niches of 16 chimneys.
    /// A tunnel 3.6 m wide (one car) cuts ~150 m off the way round.
    /// <para>
    /// Floors are all at y >= 0, so the mode's world-space fallHeight (-5, the city's) suits; every edge is the COL_ wall (32 m,
    /// with an invisible ceiling); a KillVolume trigger 45 m down marks the world's floor as on the other scene maps.
    /// The mode's markers come through this scene's <see cref="MapLinks"/>, like the city's.
    /// </para>
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int CopsCappVersion = 1;
        const string CopsCappSceneName = "Map_Cops_Capp";
        const string CopsCappStampPrefix = "CopsCapp #";
        // Where the city sits too: well clear of what the Playground keeps at its origin (the two never load together).
        static readonly Vector3 CopsCappOrigin = new(700f, 0f, 0f);

        static string CopsCappModelPath => $"{Root}/Art/Arenas/CopsCapp.fbx";
        static string CopsCappScenePath => $"{MapsFolder}/{CopsCappSceneName}.unity";

        static string CopsCappStamp()
        {
            var bytes = File.Exists(CopsCappModelPath) ? File.ReadAllBytes(CopsCappModelPath) : new byte[0];
            return Hash128.Compute(System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes)) + "|v" + CopsCappVersion)
                .ToString().Substring(0, 10);
        }

        static bool CopsCappOutOfDate() =>
            File.Exists(CopsCappModelPath)
            && (!File.Exists(CopsCappScenePath) || !File.ReadAllText(CopsCappScenePath).Contains("m_Name: " + CopsCappStampPrefix + CopsCappStamp()));

        static bool CopsCappRegistered()
        {
            if (!EditorBuildSettings.scenes.Any(b => b.path == CopsCappScenePath && b.enabled)) return false;
            return !File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + CopsCappSceneName);
        }

        /// <summary>The upkeep: Kapadokya built again when its model changed, and put on the cops mode's map list.</summary>
        public static void BuildCopsCappIfOutOfDate()
        {
            bool due = CopsCappOutOfDate();
            bool unregistered = File.Exists(CopsCappModelPath) && !CopsCappRegistered();
            if (!due && !unregistered) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                if (due) BuildCopsCappScene();
                RegisterCopsCapp();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Cops/Rebuild Kapadokya")]
        public static void BuildCopsCapp()
        {
            BuildCopsCappScene();
            RegisterCopsCapp();
        }

        // The scene into the build, and onto the Playground cops mode's map list (the single map it had kept as the first).
        static void RegisterCopsCapp()
        {
            if (!File.Exists(CopsCappScenePath)) return;
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == CopsCappScenePath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(CopsCappScenePath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();
            if (!File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + CopsCappSceneName)) return;
            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<CopsAndRobbersMode>(true))
                {
                    var so = new SerializedObject(mode);
                    var single = so.FindProperty("mapScene");
                    var list = so.FindProperty("mapScenes");
                    if (!string.IsNullOrEmpty(single.stringValue))
                    {
                        if (list.arraySize == 0)
                        {
                            list.arraySize = 1;
                            list.GetArrayElementAtIndex(0).stringValue = single.stringValue;
                        }
                        single.stringValue = string.Empty;
                    }
                    bool has = false;
                    for (int i = 0; i < list.arraySize; i++) has |= list.GetArrayElementAtIndex(i).stringValue == CopsCappSceneName;
                    if (!has)
                    {
                        list.arraySize++;
                        list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = CopsCappSceneName;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log("[CarParty] Cops and robbers plays in Kapadokya too.");
        }

        static void BuildCopsCappScene()
        {
            if (!File.Exists(CopsCappModelPath))
            {
                Debug.LogWarning($"[CarParty] {CopsCappModelPath} is missing: run ArtSource/Maps/_build/CopsCapp.py first.");
                return;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(CopsCappModelPath, "CopsCapp", CopsCappOrigin).transform;
            new GameObject(CopsCappStampPrefix + CopsCappStamp());

            CopsCappMaterials(root);
            var (candles, beaconLight) = CopsCappLights(root);
            CopsCappLife(root, candles, beaconLight);

            // Nobody sees the ceiling: it stops cars, not the chase camera.
            var ceiling = FindPrefixed(root, "COL_CopsCappCeiling");
            if (ceiling) ceiling.gameObject.AddComponent<CameraPassThrough>();

            // The floor of the world: a big trigger far under the valleys, as on the other scene maps.
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(root, false);
            kill.transform.position = root.position + Vector3.down * 45f;
            kill.layer = 2; // Ignore Raycast
            var box = kill.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(700f, 10f, 700f);

            // A clear sunrise: a low warm sun in the mountain's direction (the model's sun disc is there too), the rock's own
            // pink in the haze, and enough soft sky light that the valleys' shade stays readable.
            root.gameObject.AddComponent<DriftAtmosphere>().ClearToSky().Configure(new Vector3(26f, 40.4f, 0f), new Color(1f, 0.8f, 0.6f), 1.55f,
                new Color(0.96f, 0.79f, 0.66f), 0.0012f, new Color(0.96f, 0.79f, 0.66f),
                new Color(0.66f, 0.72f, 0.9f), new Color(1f, 0.82f, 0.68f), new Color(0.72f, 0.56f, 0.44f), 1.2f);
            root.gameObject.AddComponent<CopsCappMapReset>();

            // The mode's parts, as the city has them.
            var all = root.GetComponentsInChildren<Transform>(true);
            Transform[] Markers(string prefix) => all.Where(t => t.name.StartsWith(prefix)).OrderBy(t => t.name).ToArray();
            var copMarks = Markers("MK_SPAWN_COP_");
            var robberMarks = Markers("MK_SPAWN_ROBBER_");
            var lootMarks = Markers("MK_LOOT_");
            var respawnMarks = Markers("MK_RESPAWN_");
            var zones = new List<Transform>();
            var hideout = all.FirstOrDefault(t => t.name == "MK_HIDEOUT");
            if (hideout) zones.Add(hideout);
            zones.AddRange(Markers("MK_ESCAPE_"));

            var lootBeam = CreateFxMaterial("LootBeam", additive: true, SoftParticleTexture());
            lootBeam.SetColor("_BaseColor", new Color(1f, 0.75f, 0.2f, 0.35f));
            var zoneGlow = CreateFxMaterial("DropZoneGlow", additive: true, SoftParticleTexture());
            zoneGlow.SetColor("_BaseColor", new Color(0.2f, 1f, 0.35f, 0.3f));
            EditorUtility.SetDirty(lootBeam);
            EditorUtility.SetDirty(zoneGlow);

            var modeObjects = new GameObject("CopsAndRobbers").transform;
            modeObjects.SetParent(root, false);
            var lootObjects = new Object[lootMarks.Length];
            for (int i = 0; i < lootMarks.Length; i++)
            {
                var bag = new GameObject($"Loot_{i + 1:00}");
                bag.transform.SetParent(modeObjects, false);
                bag.transform.position = lootMarks[i].position;
                DressLootBag(bag);
                CreateVisual(PrimitiveType.Cylinder, "Beam", bag.transform, new Vector3(0f, 14f, 0f), Quaternion.identity,
                    new Vector3(0.8f, 14f, 0.8f), lootBeam);
                bag.SetActive(false);
                lootObjects[i] = bag;
            }
            var zoneObjects = new Object[zones.Count];
            for (int i = 0; i < zones.Count; i++)
            {
                float scale = Mathf.Max(zones[i].lossyScale.x, zones[i].lossyScale.z);
                float radius = scale > 1.5f ? scale * 0.5f + 1f : 9f; // as CopsAndRobbersMode.DropRadius
                var zone = new GameObject($"DropZone_{zones[i].name}");
                zone.transform.SetParent(modeObjects, false);
                zone.transform.position = zones[i].position;
                CreateVisual(PrimitiveType.Cylinder, "Ring", zone.transform, new Vector3(0f, 0.08f, 0f), Quaternion.identity,
                    new Vector3(radius * 2f, 0.04f, radius * 2f), zoneGlow);
                CreateVisual(PrimitiveType.Cylinder, "Column", zone.transform, new Vector3(0f, 3f, 0f), Quaternion.identity,
                    new Vector3(radius * 2f, 3f, radius * 2f), zoneGlow);
                zone.SetActive(false);
                zoneObjects[i] = zone;
            }

            // Round spawns by slot (before the mode sorts the teams): alternately a cop and a robber spot, as the city's.
            var mixed = new List<Object>();
            for (int i = 0; i < 4; i++)
            {
                if (i < copMarks.Length) mixed.Add(copMarks[i]);
                if (i < robberMarks.Length) mixed.Add(robberMarks[i]);
            }

            // The map's links into the Playground's mode and its loot state.
            string modeType = $"{typeof(CopsAndRobbersMode).FullName}, {typeof(CopsAndRobbersMode).Assembly.GetName().Name}";
            string lootType = $"{typeof(LootState).FullName}, {typeof(LootState).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = lootType, field = "loot", array = true, values = lootObjects },
                new() { target = "GameSystems", component = lootType, field = "dropZones", array = true, values = zoneObjects },
                new() { target = "GameSystems", component = modeType, field = "spawnPoints", array = true, values = mixed.ToArray() },
                new() { target = "GameSystems", component = modeType, field = "copSpawns", array = true, values = copMarks.Cast<Object>().ToArray() },
                new() { target = "GameSystems", component = modeType, field = "robberSpawns", array = true, values = robberMarks.Cast<Object>().ToArray() },
                new() { target = "GameSystems", component = modeType, field = "lootPoints", array = true, values = lootMarks.Cast<Object>().ToArray() },
                new() { target = "GameSystems", component = modeType, field = "dropZones", array = true, values = zones.Cast<Object>().ToArray() },
                new() { target = "GameSystems", component = modeType, field = "respawnPoints", array = true, values = respawnMarks.Cast<Object>().ToArray() },
            });
            EditorUtility.SetDirty(links);
            string report = $"{copMarks.Length} cop / {robberMarks.Length} robber starts, {lootMarks.Length} loot, {zones.Count} drop-offs, {respawnMarks.Length} respawns";
            SaveWithNetworkIds(scene, CopsCappScenePath);
            Debug.Log($"[CarParty] {CopsCappSceneName} built (Kapadokya): {report}.");
        }

        // ================= Materials =================

        static void CopsCappMaterials(Transform root)
        {
            var glow = CopsCappGlowMaterial();
            var sky = CopsCappSkyMaterial();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.StartsWith("DECO_CopsCappGlow") || n.StartsWith("DECO_CopsCappFlame"))
                {
                    r.sharedMaterial = glow;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else if (n.StartsWith("DECO_CopsCappSky"))
                {
                    r.sharedMaterial = sky;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                else if (n.StartsWith("DECO_CopsCappHorizon") || n.StartsWith("DECO_CopsCappBalloon_") || n.StartsWith("DECO_CopsCappPigeons")
                         || n.StartsWith("DECO_CopsCappChimneySky"))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // Lamps, lit windows, candles, burners: the palette lit by itself.
        static Material CopsCappGlowMaterial()
        {
            string path = $"{Root}/Art/Arenas/CopsCapp_Glow.mat";
            var paletteTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", paletteTexture);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.2f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", paletteTexture);
            m.SetColor("_EmissionColor", Color.white * 2f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        // The dome's bands, the sun's disc, the far clouds: the palette as it is, whatever the light does.
        static Material CopsCappSkyMaterial()
        {
            string path = $"{Root}/Art/Arenas/CopsCapp_Sky.mat";
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================= Lights =================

        static (Light[] candles, Light beacon) CopsCappLights(Transform root)
        {
            var holder = new GameObject("Lights").transform;
            holder.SetParent(root, false);
            Light Point(Vector3 at, float range, float intensity, Color colour)
            {
                var light = new GameObject("Light").AddComponent<Light>();
                light.transform.SetParent(holder, true);
                light.transform.position = at;
                light.type = LightType.Point;
                light.range = range;
                light.intensity = intensity;
                light.color = colour;
                light.shadows = LightShadows.None;
                return light;
            }
            // The tunnel's lamps: enough to see the walls coming; the ones nearest the portals don't reach out over the valley.
            foreach (var marker in FindAllPrefixed(root, "MK_LIGHT_TUNNEL_"))
                Point(marker.position, 16f, 40f, new Color(1f, 0.78f, 0.5f));
            var candles = FindAllPrefixed(root, "MK_LIGHT_CHURCH_").Select((m, i) => Point(m.position, i == 0 ? 14f : 26f, i == 0 ? 60f : 110f, new Color(1f, 0.74f, 0.42f))).ToArray();
            var beaconMark = FindPrefixed(root, "MK_LIGHT_BEACON");
            var beacon = beaconMark ? Point(beaconMark.position, 22f, 60f, new Color(0.25f, 0.45f, 1f)) : null;
            return (candles, beacon);
        }

        // ================= Life =================

        static void CopsCappLife(Transform root, Light[] candles, Light beaconLight)
        {
            void Moving(Transform t)
            {
                if (!t) return;
                foreach (var c in t.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(c.gameObject, 0);
            }
            var balloons = FindAllPrefixed(root, "DECO_CopsCappBalloon_");
            var flames = FindAllPrefixed(root, "DECO_CopsCappFlame_");
            var tether = FindPrefixed(root, "DECO_CopsCappBalloonTether");
            var tetherFlame = FindPrefixed(root, "DECO_CopsCappFlameTether");
            var beacon = FindPrefixed(root, "DECO_CopsCappBeacon");
            var pigeons = FindAllPrefixed(root, "DECO_CopsCappPigeons_");
            // Each flame rides its balloon.
            for (int i = 0; i < flames.Length && i < balloons.Length; i++) flames[i].SetParent(balloons[i], true);
            if (tetherFlame && tether) tetherFlame.SetParent(tether, true);
            foreach (var t in balloons) Moving(t);
            foreach (var t in pigeons) Moving(t);
            Moving(tether);
            Moving(beacon);
            root.gameObject.AddComponent<CopsCappAmbience>().Configure(balloons, flames, tether, tetherFlame, beacon, beaconLight,
                pigeons, candles, FindAllPrefixed(root, "MK_SMOKE_"));
        }
    }
}

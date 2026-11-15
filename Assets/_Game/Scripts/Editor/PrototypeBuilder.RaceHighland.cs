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
using UnityEngine.SceneManagement;

namespace CarParty.EditorTools
{
    /// <summary>
    /// YARIŞ "İskoç Yaylaları" (docs/MapPlan.md 3.4 #4): Map_Race_Highland, a whole-scene model (ArtSource/Maps/_build/RaceHighland.py,
    /// Art/Arenas/RaceHighland.fbx) set up as a race track of its own, for the race alone (not the combat race).
    /// <para>
    /// The layout is Suzuka's, scaled to ~4.5 km and dressed as the highlands: the lochside start straight, Turn 1-2, the esses
    /// (the first S through the ruined castle's gatehouse and courtyard), Dunlop, Degner 1 and 2, under the crossing, the
    /// hairpin, the 200R, the Spoon, the back straight over the crossing, 130R, the Casio triangle and the final corner.
    /// </para>
    /// <para>
    /// The road is a figure-8: it passes the model's origin twice, under the viaduct's main arch and over its deck 11 m higher.
    /// RaceMode looks a car up on the centre line only on the leg between its last gate and its next, and puts it back at the
    /// last gate; the 21 gates stand at least 100 m from the crossing and each pass of it lies inside one leg, so neither the
    /// lookup nor a reset can change level there.
    /// </para>
    /// <para>
    /// Stone walls 1.2 m with invisible rails to 3 m, parapets 1.4 m with rails to 4 m on the viaduct, all in the model. The
    /// ground is only a look: whoever still gets out falls to MK_FALL_Y, 10 m under the lowest road, and is put back at the last
    /// gate. A kill volume lies far under that.
    /// </para>
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const string RaceHighlandScene = "Map_Race_Highland";
        const string RaceHighlandName = "İskoç Yaylaları";
        const int RaceHighlandVersion = 2;
        const string RaceHighlandStampPrefix = "Race Highland #";
        const string RaceHighlandModel = Root + "/Art/Arenas/RaceHighland.fbx";
        // LoadTrackPath looks in ArtSource/Tracks/<model>.path.json; this one's centre line is written next to its script.
        const string RaceHighlandPathKey = "../Maps/_build/RaceHighland";
        static readonly Vector3 RaceHighlandCenter = new(3600f, 0f, 3600f);

        static string RaceHighlandScenePath => $"{MapsFolder}/{RaceHighlandScene}.unity";

        static string RaceHighlandPathFile => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", "Maps", "_build", "RaceHighland.path.json"));

        static string RaceHighlandStamp()
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            var text = new System.Text.StringBuilder("v" + RaceHighlandVersion);
            if (File.Exists(RaceHighlandModel)) text.Append(System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(RaceHighlandModel))));
            if (File.Exists(RaceHighlandPathFile)) text.Append(System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(RaceHighlandPathFile))));
            return Hash128.Compute(text.ToString()).ToString().Substring(0, 10);
        }

        static bool RaceHighlandOutOfDate() =>
            File.Exists(RaceHighlandModel)
            && (!File.Exists(RaceHighlandScenePath) || !File.ReadAllText(RaceHighlandScenePath).Contains("m_Name: " + RaceHighlandStampPrefix + RaceHighlandStamp()));

        static bool RaceHighlandRegistered()
        {
            if (!EditorBuildSettings.scenes.Any(b => b.path == RaceHighlandScenePath && b.enabled)) return false;
            return !File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + RaceHighlandScene);
        }

        /// <summary>The upkeep: the map built again when its model or centre line changed, and put on the race's map list.</summary>
        public static void BuildRaceHighlandIfOutOfDate()
        {
            bool due = RaceHighlandOutOfDate();
            bool unregistered = File.Exists(RaceHighlandModel) && !RaceHighlandRegistered();
            if (!due && !unregistered) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                if (due) BuildRaceHighlandScene();
                RegisterRaceHighland();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Race/Rebuild Highlands")]
        public static void BuildRaceHighland()
        {
            BuildRaceHighlandScene();
            RegisterRaceHighland();
        }

        // Into the build list and on the race's list of maps; the combat race (a RaceMode too, its own list) stays as it is.
        static void RegisterRaceHighland()
        {
            if (!File.Exists(RaceHighlandScenePath)) return;
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == RaceHighlandScenePath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(RaceHighlandScenePath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();
            if (!File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + RaceHighlandScene)) return;
            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<RaceMode>(true))
                {
                    if (mode.GetType() != typeof(RaceMode)) continue;
                    var so = new SerializedObject(mode);
                    so.FindProperty("mapScene").stringValue = string.Empty;
                    var list = so.FindProperty("mapScenes");
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = RaceHighlandScene;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log("[CarParty] The race plays on the Highlands too.");
        }

        static void BuildRaceHighlandScene()
        {
            if (!File.Exists(RaceHighlandModel))
            {
                Debug.LogWarning("[CarParty] Art/Arenas/RaceHighland.fbx is missing: run ArtSource/Maps/_build/RaceHighland.py first.");
                return;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var rootObject = new GameObject("RaceTracks");
            rootObject.transform.position = RaceHighlandCenter;
            var set = rootObject.AddComponent<RaceTrackSet>();
            var stamp = new GameObject(RaceHighlandStampPrefix + RaceHighlandStamp());
            stamp.transform.SetParent(rootObject.transform, false);

            var model = InstantiatePrefixedModel(RaceHighlandModel, "RaceHighland", RaceHighlandCenter).transform;
            model.SetParent(rootObject.transform, true);
            RaceHighlandMaterials(model);
            Physics.SyncTransforms();

            // The track's data, as BuildRaceTrack makes it for Art/Tracks' models.
            var markers = FindAllPrefixed(model, "MK_GATE_");
            var poses = markers.Select(m =>
            {
                var forward = Vector3.ProjectOnPlane(m.forward, Vector3.up);
                return new Pose(m.position, forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity);
            }).ToArray();
            var halfWidths = poses.Select(p => GateHalfWidth(p, model)).ToArray();
            var arches = BuildRaceGates("RaceGates_RaceHighland", poses, halfWidths);
            arches.gates[0].parent.SetParent(model, true);
            var spawns = FindAllPrefixed(model, "MK_SPAWN_");
            var fall = FindPrefixed(model, "MK_FALL_Y");
            float fallY = fall ? fall.position.y : arches.gates.Min(g => g.position.y) - 15f;
            var path = LoadTrackPath(RaceHighlandPathKey, markers.Select(m => m.position).ToArray());
            var gatePathIndex = arches.gates.Select(g => ClosestIndex(path, g.position)).ToArray();

            var so = new SerializedObject(set);
            var list = so.FindProperty("tracks");
            list.arraySize = 1;
            var element = list.GetArrayElementAtIndex(0);
            element.FindPropertyRelative("name").stringValue = RaceHighlandName;
            AssignArray(element.FindPropertyRelative("gates"), arches.gates);
            var widths = element.FindPropertyRelative("gateHalfWidths");
            widths.arraySize = halfWidths.Length;
            for (int i = 0; i < halfWidths.Length; i++) widths.GetArrayElementAtIndex(i).floatValue = halfWidths[i];
            AssignArray(element.FindPropertyRelative("banners"), arches.banners);
            AssignArray(element.FindPropertyRelative("spawns"), spawns);
            element.FindPropertyRelative("fallY").floatValue = fallY;
            var pathProperty = element.FindPropertyRelative("path");
            pathProperty.arraySize = path.Length;
            for (int i = 0; i < path.Length; i++) pathProperty.GetArrayElementAtIndex(i).vector3Value = path[i];
            var indexProperty = element.FindPropertyRelative("gatePathIndex");
            indexProperty.arraySize = gatePathIndex.Length;
            for (int i = 0; i < gatePathIndex.Length; i++) indexProperty.GetArrayElementAtIndex(i).intValue = gatePathIndex[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            // The mist and the map's life.
            var rig = rootObject.AddComponent<RaceHighlandRig>();
            RaceHighlandMist(rootObject.transform, model, rig);
            rig.Collect();
            EditorUtility.SetDirty(rig);

            // Far under everything: the mode's fall check has already caught whatever could get there.
            var killVolume = new GameObject("KillVolume");
            killVolume.transform.SetParent(rootObject.transform, false);
            killVolume.transform.localPosition = Vector3.down * 45f;
            killVolume.layer = 2; // Ignore Raycast
            var killBox = killVolume.AddComponent<BoxCollider>();
            killBox.isTrigger = true;
            killBox.size = new Vector3(2400f, 10f, 2400f);

            // A misty early morning: the sun barely up, thin and pale gold, the air grey-blue. The far hills go into the fog
            // and the sky is the fog's colour, so they have no edge.
            var fog = new Color(0.71f, 0.76f, 0.79f);
            const float fogDensity = 0.0018f;
            var ambientSky = new Color(0.6f, 0.67f, 0.78f);
            var ambientEquator = new Color(0.74f, 0.73f, 0.68f);
            var ambientGround = new Color(0.3f, 0.3f, 0.27f);
            rootObject.AddComponent<DriftAtmosphere>()
                .Within(1400f)
                .ClearToSky()
                .Configure(new Vector3(14f, 118f, 0f), new Color(1f, 0.84f, 0.66f), 1.15f, fog, fogDensity, fog, ambientSky, ambientEquator, ambientGround, 1f);

            // Links into the always-loaded Playground: only the race takes this track.
            var linksObject = new GameObject("MapLinks");
            var links = linksObject.AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new()
                {
                    target = "GameSystems",
                    component = $"{typeof(RaceMode).FullName}, {typeof(RaceMode).Assembly.GetName().Name}",
                    index = 0,
                    field = "tracks",
                    array = false,
                    values = new Object[] { set },
                },
            });
            EditorUtility.SetDirty(links);

            // The scene's own lighting settings (seen while editing it alone; in play the DriftAtmosphere sets them).
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.skybox = null;

            EditorSceneManager.MarkSceneDirty(scene);
            SaveWithNetworkIds(scene, RaceHighlandScenePath);
            Debug.Log($"[CarParty] {RaceHighlandScene} built ({RaceHighlandName}): {arches.gates.Length} gates {halfWidths.Min() * 2f:0}-{halfWidths.Max() * 2f:0} m wide, " +
                      $"{spawns.Length} starts, {path.Length} path points, falls below {fallY:0.0}.");
        }

        // The crofts' windows light themselves in the half-dark; the loch is a little glossy; what moves high up casts nothing.
        static void RaceHighlandMaterials(Transform model)
        {
            var glow = RaceHighlandPalette("Palette_Glow_Highland");
            glow.SetColor("_BaseColor", Color.white);
            glow.SetFloat("_Smoothness", 0.3f);
            glow.EnableKeyword("_EMISSION");
            glow.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            glow.SetColor("_EmissionColor", Color.white * 1.8f);
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(glow);

            var loch = RaceHighlandPalette("Palette_Loch_Highland");
            loch.SetColor("_BaseColor", Color.white);
            loch.SetFloat("_Smoothness", 0.78f);
            EditorUtility.SetDirty(loch);

            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("GLOW_"))
                {
                    r.sharedMaterial = glow;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (r.name.StartsWith("WATER_"))
                {
                    r.sharedMaterial = loch;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (r.name == "MOV_RaceHighlandCrows") r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static Material RaceHighlandPalette(string file)
        {
            string path = $"{Root}/Art/Arenas/{file}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            const string shader = "Universal Render Pipeline/Lit";
            if (!m)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = Shader.Find(shader);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            return m;
        }

        // Soft cards where the model's MK_MIST_ markers stand, two at each (RaceHighlandRig drifts them, turns them to the
        // camera, fades them and gives their material its texture). No collider, no depth written: nothing to fight with.
        static void RaceHighlandMist(Transform root, Transform model, RaceHighlandRig rig)
        {
            string path = $"{Root}/Art/Arenas/RaceHighlandMist.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetColor("_BaseColor", new Color(0.88f, 0.9f, 0.91f, 0.36f));
            EditorUtility.SetDirty(material);
            rig.SetMistMaterial(material);

            var parent = new GameObject("RaceHighlandMist").transform;
            parent.SetParent(root, false);
            var random = new System.Random(1746);
            int number = 0;
            foreach (var marker in FindAllPrefixed(model, "MK_MIST_"))
                for (int k = 0; k < 2; k++)
                {
                    var card = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(card.GetComponent<Collider>());
                    card.name = $"RaceHighlandMistCard_{number++:00}";
                    card.transform.SetParent(parent, true);
                    float side = (float)(random.NextDouble() * 60.0 - 30.0);
                    card.transform.position = marker.position + new Vector3(side, 1.5f * k, -side * 0.6f + 22f * k);
                    card.transform.localScale = new Vector3(70f + (float)random.NextDouble() * 50f, 11f + (float)random.NextDouble() * 6f, 1f);
                    var renderer = card.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
        }
    }
}

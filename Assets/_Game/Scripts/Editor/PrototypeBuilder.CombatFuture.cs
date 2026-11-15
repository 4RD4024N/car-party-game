using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Cameras;
using CarParty.Cars;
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
    /// SAVAŞ YARIŞI "Gelecek Şehri" (docs/MapPlan.md 3.5 #4): Map_Combat_Future, a white and teal future city on a bright day,
    /// from the whole-scene model of ArtSource/Maps/_build/CombatFuture.py (Art/Arenas/CombatFuture.fbx) and its centre line
    /// (ArtSource/Tracks/CombatFuture.path.json).
    /// <list type="bullet">
    /// <item>The track: a figure-8 of about 5.4 km (v2, longer and curvier): start straight, S-bends between the south
    /// towers, the climb over the crossing, the elevated ring round the park, the descent under the crossing, downtown with
    /// its chicane and hairpin, sweepers back west, the split (glass tube or garden road), the far west sweeper. Gates
    /// stand 100 m either side of each pass of the crossing, so each leg holds one pass, and about 240 m apart elsewhere
    /// (none between the fork and the rejoin).</item>
    /// <item>The scene carries its own <see cref="RaceTrackSet"/> of one track, handed to the Playground's
    /// <see cref="CombatRaceMode"/> by <see cref="MapLinks"/> (its "tracks" field), as the race's own track scenes do; no change
    /// in the mode. Gates, grid and fall height come from the model's MK_ markers.</item>
    /// <item>The route (the bots, and so the pickup rows, which follow it) takes the garden road: nothing ever lays a box in
    /// the glass tube. No gate stands between the fork and the rejoin, so both ways count.</item>
    /// <item>The tube (ROAD_CombatFutureTube_, COL_CombatFutureTubeGlass_) is a <see cref="StuntSurface"/>: a car at speed rides
    /// its wall. The glass is a see-through mesh over the invisible collider; the other invisible walls (over the rails) are on
    /// Ignore Raycast, so shots pass them, with <see cref="CameraPassThrough"/>.</item>
    /// <item>Nothing but the road, rails and tube has a collider: the race's own check (MK_FALL_Y, 10 m under the lowest road)
    /// puts back anything that got out, with a KillVolume trigger 30 m down.</item>
    /// <item><see cref="CombatFutureRig"/> moves the maglev, the hoops, the halo and the air taxis, and gives the tube's pull.</item>
    /// </list>
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int CombatFutureVersion = 2;
        public const string CombatFutureSceneName = "Map_Combat_Future";
        const string CombatFutureModel = "CombatFuture";
        const string CombatFutureStampPrefix = "Combat Future #";
        const string CombatFutureShownName = "Gelecek Şehri";
        static readonly Vector3 CombatFutureOrigin = new(1800f, 300f, 2600f);

        static string CombatFutureModelPath => $"{Root}/Art/Arenas/{CombatFutureModel}.fbx";
        static string CombatFutureScenePath => $"{MapsFolder}/{CombatFutureSceneName}.unity";
        static string CombatFuturePathFile => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", "Tracks", CombatFutureModel + ".path.json"));

        static string CombatFutureStamp()
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            var text = new System.Text.StringBuilder("v" + CombatFutureVersion);
            if (File.Exists(CombatFutureModelPath)) text.Append(System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(CombatFutureModelPath))));
            if (File.Exists(CombatFuturePathFile)) text.Append(System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(CombatFuturePathFile))));
            return Hash128.Compute(text.ToString()).ToString().Substring(0, 10);
        }

        static bool CombatFutureOutOfDate() =>
            File.Exists(CombatFutureModelPath)
            && (!File.Exists(CombatFutureScenePath) || !File.ReadAllText(CombatFutureScenePath).Contains("m_Name: " + CombatFutureStampPrefix + CombatFutureStamp()));

        static bool CombatFutureRegistered()
        {
            if (!EditorBuildSettings.scenes.Any(b => b.path == CombatFutureScenePath && b.enabled)) return false;
            return !File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + CombatFutureSceneName);
        }

        /// <summary>The upkeep (PrototypeBuilder.Auto): built again when its model changed, and put on the combat race's map list.</summary>
        public static void BuildCombatFutureIfOutOfDate()
        {
            bool due = CombatFutureOutOfDate();
            bool unregistered = File.Exists(CombatFutureModelPath) && !CombatFutureRegistered();
            if (!due && !unregistered) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                if (due) BuildCombatFutureScene();
                RegisterCombatFuture();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Combat/Rebuild Future City")]
        public static void BuildCombatFuture()
        {
            BuildCombatFutureScene();
            RegisterCombatFuture();
        }

        /// <summary>In the build, and one of the combat race's map scenes.</summary>
        static void RegisterCombatFuture()
        {
            if (!File.Exists(CombatFutureScenePath)) return;
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == CombatFutureScenePath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(CombatFutureScenePath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();
            if (!File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + CombatFutureSceneName)) return;
            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<CombatRaceMode>(true))
                {
                    var so = new SerializedObject(mode);
                    so.FindProperty("mapScene").stringValue = string.Empty;
                    var list = so.FindProperty("mapScenes");
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = CombatFutureSceneName;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log("[CarParty] The combat race plays in the future city too.");
        }

        static void BuildCombatFutureScene()
        {
            if (!File.Exists(CombatFutureModelPath))
            {
                Debug.LogWarning("[CarParty] Art/Arenas/CombatFuture.fbx is missing: run ArtSource/Maps/_build/CombatFuture.py first.");
                return;
            }
            AssetDatabase.ImportAsset(CombatFutureModelPath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string stampedName = CombatFutureStampPrefix + CombatFutureStamp();
            var rootObject = InstantiatePrefixedModel(CombatFutureModelPath, stampedName, CombatFutureOrigin);
            var root = rootObject.transform;
            Physics.SyncTransforms();

            CombatFutureMaterials(root);

            // The invisible walls over the rails: shots and the camera pass, cars do not.
            foreach (var wall in FindAllPrefixed(root, "COL_CombatFutureWall_"))
            {
                wall.gameObject.layer = 2; // Ignore Raycast
                wall.gameObject.AddComponent<CameraPassThrough>();
            }
            // The tube: a fast car rides its wall.
            foreach (var part in FindAllPrefixed(root, "ROAD_CombatFutureTube_").Concat(FindAllPrefixed(root, "COL_CombatFutureTubeGlass_")))
                part.gameObject.AddComponent<StuntSurface>();

            var set = CombatFutureTrack(root);

            var mode = $"{typeof(CombatRaceMode).FullName}, {typeof(CombatRaceMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = mode, field = "tracks", values = new Object[] { set } },
            });
            EditorUtility.SetDirty(links);

            CombatFutureRigUp(root);

            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(root, false);
            kill.transform.localPosition = Vector3.down * 30f;
            kill.layer = 2;
            var killBox = kill.AddComponent<BoxCollider>();
            killBox.isTrigger = true;
            killBox.size = new Vector3(3200f, 10f, 3200f);

            // A bright clear day: a high sun, soft pale teal air, plenty of light from all round for the white city.
            var fog = new Color(0.82f, 0.94f, 0.97f);
            var ambientSky = new Color(0.66f, 0.82f, 1f);
            var ambientEquator = new Color(0.92f, 0.97f, 0.97f);
            var ambientGround = new Color(0.62f, 0.68f, 0.66f);
            var atmosphere = rootObject.AddComponent<DriftAtmosphere>();
            atmosphere.Configure(new Vector3(58f, -35f, 0f), new Color(1f, 0.97f, 0.9f), 1.55f, fog, 0.00035f, new Color(0.62f, 0.82f, 0.96f),
                ambientSky, ambientEquator, ambientGround, 1.1f);
            atmosphere.ClearToSky().Within(2600f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = 0.00035f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.skybox = null;

            SaveWithNetworkIds(scene, CombatFutureScenePath);
            Debug.Log($"[CarParty] {CombatFutureSceneName} built ({CombatFutureShownName}).");
        }

        /// <summary>The scene's own track set, of the one track: as <see cref="BuildRaceTrack"/> does for the race's.</summary>
        static RaceTrackSet CombatFutureTrack(Transform root)
        {
            var markers = FindAllPrefixed(root, "MK_GATE_");
            var poses = markers.Select(m =>
            {
                var forward = Vector3.ProjectOnPlane(m.forward, Vector3.up);
                return new Pose(m.position, forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity);
            }).ToArray();
            var halfWidths = poses.Select(p => GateHalfWidth(p, root)).ToArray();
            var arches = BuildRaceGates("RaceGates_CombatFuture", poses, halfWidths);
            arches.gates[0].parent.SetParent(root, true);

            var spawns = FindAllPrefixed(root, "MK_SPAWN_");
            var fall = FindPrefixed(root, "MK_FALL_Y");
            float fallY = fall ? fall.position.y : CombatFutureOrigin.y - 10f;
            var path = LoadTrackPath(CombatFutureModel, markers.Select(m => m.position).ToArray());
            var gatePathIndex = arches.gates.Select(g => ClosestIndex(path, g.position)).ToArray();

            var setObject = new GameObject("RaceTracks");
            setObject.transform.SetParent(root, false);
            var set = setObject.AddComponent<RaceTrackSet>();
            var so = new SerializedObject(set);
            var list = so.FindProperty("tracks");
            list.arraySize = 1;
            var element = list.GetArrayElementAtIndex(0);
            element.FindPropertyRelative("name").stringValue = CombatFutureShownName;
            AssignArray(element.FindPropertyRelative("gates"), arches.gates);
            var widths = element.FindPropertyRelative("gateHalfWidths");
            widths.arraySize = halfWidths.Length;
            for (int i = 0; i < halfWidths.Length; i++) widths.GetArrayElementAtIndex(i).floatValue = halfWidths[i];
            AssignArray(element.FindPropertyRelative("banners"), arches.banners);
            AssignArray(element.FindPropertyRelative("spawns"), spawns);
            element.FindPropertyRelative("fallY").floatValue = fallY;
            var line = element.FindPropertyRelative("path");
            line.arraySize = path.Length;
            for (int i = 0; i < path.Length; i++) line.GetArrayElementAtIndex(i).vector3Value = path[i];
            var indices = element.FindPropertyRelative("gatePathIndex");
            indices.arraySize = gatePathIndex.Length;
            for (int i = 0; i < gatePathIndex.Length; i++) indices.GetArrayElementAtIndex(i).intValue = gatePathIndex[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            if (path.Length == 0) Debug.LogError("[CarParty] Combat Future: the centre line did not load; the map has no pickups and its bots drive gate to gate.");
            Debug.Log($"[CarParty] {CombatFutureShownName}: {arches.gates.Length} gates, {spawns.Length} starts, {path.Length} path points, falls below {fallY:0.0}");
            return set;
        }

        static void CombatFutureRigUp(Transform root)
        {
            // Each moving part's long axis is along its model's local y: what the import made of it in the world, for the
            // rig to turn it along its way whatever the import's rotation was.
            static Quaternion TurnOf(Transform t)
            {
                var size = t.GetComponent<Renderer>().bounds.size;
                Vector3 axis = size.x > size.z ? Vector3.right : Vector3.forward;
                return Quaternion.Inverse(Quaternion.LookRotation(axis, Vector3.up)) * t.rotation;
            }

            var carriages = FindAllPrefixed(root, "MOV_CombatFutureMaglev_");
            var pods = FindAllPrefixed(root, "MOV_CombatFuturePod_");
            var hoops = FindAllPrefixed(root, "MOV_CombatFutureGlowHoop_");
            var line = FindAllPrefixed(root, "MK_MAGLEV_").Select(m => m.position).ToArray();
            var a = FindPrefixed(root, "MK_TUBE_A");
            var b = FindPrefixed(root, "MK_TUBE_B");
            var centre = FindPrefixed(root, "MK_PODS_CENTRE");
            float[] radii = { 180f, 260f, 340f, 420f, 480f, 640f };
            var rig = root.gameObject.AddComponent<CombatFutureRig>();
            rig.Configure(a ? a.position : Vector3.zero, b ? b.position : Vector3.zero, hoops, line,
                carriages, carriages.Select(TurnOf).ToArray(), 3,
                FindPrefixed(root, "MOV_CombatFutureHalo"), pods, pods.Select(TurnOf).ToArray(), centre ? centre.position : root.position, radii);
            EditorUtility.SetDirty(rig);
        }

        static void CombatFutureMaterials(Transform root)
        {
            var glass = CombatFutureGlassMaterial();
            var glow = CombatFutureGlowMaterial();
            var sky = CombatFutureSkyMaterial();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.StartsWith("DECO_CombatFutureSky") && !n.Contains("Bridge") && !n.Contains("line"))
                {
                    r.sharedMaterial = sky;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                else if (n.StartsWith("DECO_") && n.Contains("Glass"))
                {
                    r.sharedMaterial = glass;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (n.Contains("Glow"))
                {
                    r.sharedMaterial = glow;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (n.StartsWith("DECO_CombatFutureClouds") || n.StartsWith("DECO_CombatFutureSkyline") || n.StartsWith("DECO_CombatFutureGround")
                         || n.StartsWith("DECO_CombatFutureSkirt"))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        static Material CombatFutureGlassMaterial()
        {
            string path = $"{Root}/Art/Arenas/CombatFuture_Glass.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", new Color(0.72f, 0.95f, 0.97f, 0.2f));
            m.SetFloat("_Smoothness", 0.93f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_Cull", 0f); // seen from in the tube and from outside it
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material CombatFutureGlowMaterial()
        {
            string path = $"{Root}/Art/Arenas/CombatFuture_Glow.mat";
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
            m.SetColor("_EmissionColor", Color.white * 1.6f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        // The sky dome: the palette as it is, unlit.
        static Material CombatFutureSkyMaterial()
        {
            string path = $"{Root}/Art/Arenas/CombatFuture_Sky.mat";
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
    }
}

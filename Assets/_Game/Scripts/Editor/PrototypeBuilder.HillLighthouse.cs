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
    /// Taç Kapma's "Deniz Feneri Kayası" (MapPlan 3.3.4): its own map scene, Map_Hill_04, from the whole-scene model
    /// Art/Arenas/HillLighthouse.fbx (ArtSource/Maps/_build/HillLighthouse.py) - a rocky islet on a calm sunny morning,
    /// the red-and-white lighthouse at its west end, the ring on a rock plateau 2 m up in the middle with a causeway up
    /// to it from each end, low tide-pool shelves round it, a beach at the east end.
    /// <list type="bullet">
    /// <item>The islet is one arena in the <see cref="SumoArenaSet"/> format (its ARENA_ root: MK_ARENA_CENTER at the
    /// shelves' height, MK_HILL scaled to the ring, MK_SPAWN_1..8), linked into the Playground's King of the Hill
    /// (<see cref="MapLinks"/>: KingOfTheHillMode.arenas), so the mode needs nothing new to play on it. The edge is a
    /// drop: past the lip is the sea, and the mode's fall height (3 m under the shelves) sends a car back.</item>
    /// <item><see cref="HillLighthouseTide"/> runs the wave over the shelves every 18 s, the rolling buoys, the lamp,
    /// the gulls and the boat; the glass, the wave and the tide pools' water get see-through materials.</item>
    /// <item>A calm morning: <see cref="DriftAtmosphere"/> with a low warm sun, pale blue sky and haze.</item>
    /// </list>
    /// Built again by <see cref="BuildHillLighthouseIfOutOfDate"/> when the model changes (a stamp in the scene).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int HillLighthouseVersion = 1;
        public const string HillLighthouseScene = "Map_Hill_04";
        const string HillLighthouseModel = Root + "/Art/Arenas/HillLighthouse.fbx";
        const string HillLighthouseStampPrefix = "HillLighthouse #";
        // Where the islet's centre goes (the sumo islands' place: nothing of the Playground's is near it).
        static readonly Vector3 HillLighthouseOrigin = new(0f, 8f, 115f);

        static string HillLighthouseScenePath => $"{MapsFolder}/{HillLighthouseScene}.unity";

        static string HillLighthouseStamp()
        {
            var bytes = File.Exists(HillLighthouseModel) ? File.ReadAllBytes(HillLighthouseModel) : new byte[0];
            using var md5 = System.Security.Cryptography.MD5.Create();
            return Hash128.Compute(System.Convert.ToBase64String(md5.ComputeHash(bytes)) + "|v" + HillLighthouseVersion).ToString().Substring(0, 10);
        }

        /// <summary>The model is there and the scene is missing or was built from another version of it.</summary>
        public static bool HillLighthouseMapOutOfDate()
        {
            if (!File.Exists(HillLighthouseModel)) return false;
            return !File.Exists(HillLighthouseScenePath)
                   || !File.ReadAllText(HillLighthouseScenePath).Contains("m_Name: " + HillLighthouseStampPrefix + HillLighthouseStamp());
        }

        /// <summary>The upkeep: Map_Hill_04 built again if its model changed (the open scenes kept).</summary>
        public static void BuildHillLighthouseIfOutOfDate()
        {
            if (!HillLighthouseMapOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildHillLighthouseMap();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Taç Kapma/Rebuild Deniz Feneri Kayası (Map_Hill_04)")]
        public static void BuildHillLighthouseMap()
        {
            if (!File.Exists(HillLighthouseModel))
            {
                Debug.LogError($"[CarParty] {HillLighthouseModel} is missing: run ArtSource/Maps/_build/HillLighthouse.py in Blender first.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            PreserveHillHierarchy(HillLighthouseModel);
            var root = InstantiatePrefixedModel(HillLighthouseModel, "HillLighthouse", HillLighthouseOrigin);
            var arena = root.transform.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("ARENA_"));
            if (!arena)
            {
                Debug.LogError($"[CarParty] {HillLighthouseModel} has no ARENA_ root.");
                return;
            }
            new GameObject(HillLighthouseStampPrefix + HillLighthouseStamp());

            // ---- the arena, as the sumo islands' set has them
            var set = root.AddComponent<SumoArenaSet>();
            var so = new SerializedObject(set);
            var list = so.FindProperty("arenas");
            list.arraySize = 1;
            var element = list.GetArrayElementAtIndex(0);
            var centre = FindPrefixed(arena, "MK_ARENA_CENTER");
            var hill = FindPrefixed(arena, "MK_HILL");
            var spawns = FindAllPrefixed(arena, "MK_SPAWN_");
            element.FindPropertyRelative("name").stringValue = arena.name;
            element.FindPropertyRelative("center").objectReferenceValue = centre ? centre : arena;
            AssignArray(element.FindPropertyRelative("spawns"), spawns);
            element.FindPropertyRelative("hill").objectReferenceValue = hill;
            element.FindPropertyRelative("hillRadius").floatValue = hill ? Mathf.Abs(hill.lossyScale.x) : 6f;
            so.ApplyModifiedPropertiesWithoutUndo();

            // ---- the moving parts and the see-through ones
            var buoys = FindAllPrefixed(arena, "MOV_HillLighthouseBuoy");
            foreach (var buoy in buoys)
            {
                var body = buoy.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                var ball = buoy.gameObject.AddComponent<SphereCollider>();
                ball.center = Vector3.zero;
                ball.radius = 1.25f / Mathf.Max(0.001f, Mathf.Abs(buoy.lossyScale.x));
            }
            SetHillLighthouseMaterial(arena, "DECO_HillLighthouseGlass", HillLighthouseSeeThrough("Glass", new Color(0.8f, 0.92f, 1f, 0.32f), 0.9f));
            SetHillLighthouseMaterial(arena, "MOV_HillLighthouseWave", HillLighthouseSeeThrough("Wave", new Color(1f, 1f, 1f, 0.62f), 0.85f));
            SetHillLighthouseMaterial(arena, "WATER_HillLighthousePoolWater", HillLighthouseSeeThrough("PoolWater", new Color(0.85f, 1f, 0.95f, 0.55f), 0.9f));
            foreach (var r in arena.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("MOV_HillLighthouseWave") || r.name.StartsWith("DECO_HillLighthouseGlass") || r.name.Contains("cloud") || r.name.Contains("Clouds"))
                    r.shadowCastingMode = ShadowCastingMode.Off;

            Vector3 c = centre ? centre.position : arena.position;
            var west = FindPrefixed(arena, "MK_TIDE_W");
            var east = FindPrefixed(arena, "MK_TIDE_E");
            var north = FindPrefixed(arena, "MK_TIDE_N");
            Vector3 along = east && west ? Vector3.ProjectOnPlane(east.position - west.position, Vector3.up) : Vector3.right;
            Vector3 across = north ? Vector3.ProjectOnPlane(north.position - c, Vector3.up) : Vector3.forward;
            float halfLength = along.magnitude * 0.5f;
            float sweep = across.magnitude;
            along.Normalize();
            across.Normalize();
            var lanes = new List<float>();
            var shelves = new List<Vector2>();
            for (int k = 1; k <= buoys.Length; k++)
            {
                var lane = FindHillLighthouseNamed(arena, $"MK_LANE_{k}");
                var laneN = FindHillLighthouseNamed(arena, $"MK_LANE_{k}_N");
                var laneS = FindHillLighthouseNamed(arena, $"MK_LANE_{k}_S");
                lanes.Add(lane ? Vector3.Dot(lane.position - c, along) : 0f);
                shelves.Add(laneN && laneS
                    ? new Vector2(Vector3.Dot(laneS.position - c, across), Vector3.Dot(laneN.position - c, across))
                    : new Vector2(-sweep + 9f, sweep - 9f));
            }
            var sea = FindPrefixed(arena, "WATER_HillLighthouseSea");
            float seaLevel = sea && sea.GetComponent<Renderer>() ? sea.GetComponent<Renderer>().bounds.center.y - c.y : -1f;
            var tide = root.AddComponent<HillLighthouseTide>();
            tide.Configure(c, along, across, halfLength, sweep, seaLevel, FindPrefixed(arena, "MOV_HillLighthouseWave"), buoys, lanes.ToArray(),
                shelves.ToArray(), FindPrefixed(arena, "MOV_HillLighthouseLamp"), FindAllPrefixed(arena, "MOV_HillLighthouseGulls"),
                FindPrefixed(arena, "MOV_HillLighthouseBoat"));
            EditorUtility.SetDirty(tide);

            // ---- a calm sunny morning: a low warm sun, a pale blue sky, light sea haze
            root.AddComponent<DriftAtmosphere>().Within(600f).ClearToSky().Configure(new Vector3(27f, -62f, 0f), new Color(1f, 0.93f, 0.8f), 1.6f,
                new Color(0.78f, 0.88f, 0.96f), 0.0017f, new Color(0.62f, 0.8f, 0.97f),
                new Color(0.62f, 0.78f, 1f), new Color(0.96f, 0.92f, 0.84f), new Color(0.38f, 0.5f, 0.62f), 1.05f);

            // ---- the map's link into the Playground's King of the Hill
            string component = $"{typeof(KingOfTheHillMode).FullName}, {typeof(KingOfTheHillMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "arenas", values = new Object[] { set } },
            });
            EditorUtility.SetDirty(links);

            SaveWithNetworkIds(scene, HillLighthouseScenePath);
            Debug.Log($"[CarParty] {HillLighthouseScene} built from {HillLighthouseModel}: {spawns.Length} starts, ring {(hill ? Mathf.Abs(hill.lossyScale.x) : 0f):0.0} m, " +
                      $"{buoys.Length} buoys, islet {halfLength * 2f:0} m long.");
        }

        static Transform FindHillLighthouseNamed(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        static void SetHillLighthouseMaterial(Transform arena, string name, Material material)
        {
            foreach (var r in arena.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith(name)) r.sharedMaterial = material;
        }

        /// <summary>The palette, see-through (URP Lit, alpha blended): the lantern's glass, the wave, the pools.</summary>
        static Material HillLighthouseSeeThrough(string name, Color tint, float smoothness)
        {
            string path = $"{Root}/Art/Arenas/HillLighthouse_{name}.mat";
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
    }
}

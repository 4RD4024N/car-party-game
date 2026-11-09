using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// <b>Dev Langırt</b> (Map_Sumo_Pinball), the sumo's hexagon dressed as a giant pinball table in a dim neon arcade:
    /// the same hexagon floor, low hill, lip and eight starts as the old 02 hexagon (so <see cref="SumoArenaSet"/> and
    /// the mode work as before), its six bumpers pop bumpers, two flippers flicking in turn, a backglass scoreboard
    /// behind, the steel ball outside, the arcade's carpet and other machines 30 m below.
    /// <para>
    /// The model is <c>Art/Arenas/SumoPinball.fbx</c> (ArtSource/Maps/_build/SumoPinball.py). This builds its scene
    /// afresh: the model, the arena set, the table's moving parts and lights (<see cref="SumoPinballTable"/>), the
    /// arcade's light and air, and the <see cref="MapLinks"/> pointing the Playground's sumo at it. The upkeep calls
    /// <see cref="BuildSumoPinballIfOutOfDate"/>; the scene carries a stamp of the model it was built from.
    /// </para>
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>The scene's name, for the sumo's list of map scenes.</summary>
        public const string SumoPinballScene = "Map_Sumo_Pinball";
        const string SumoPinballModel = Root + "/Art/Arenas/SumoPinball.fbx";
        const int SumoPinballVersion = 1;
        const string SumoPinballStampPrefix = "SumoPinball #";
        // Where the old hexagon stood in the world (SumoArenas at PlaygroundArenaTop, its second island 150 m along).
        static readonly Vector3 SumoPinballCentre = new(-150f, 8f, 115f);

        static string SumoPinballPath => $"{MapsFolder}/{SumoPinballScene}.unity";

        static string SumoPinballStamp()
        {
            var bytes = File.Exists(SumoPinballModel) ? File.ReadAllBytes(SumoPinballModel) : new byte[0];
            string hash = System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes));
            return Hash128.Compute(hash + "|v" + SumoPinballVersion).ToString().Substring(0, 10);
        }

        /// <summary>The model is there and the scene is missing or was built from another model / version.</summary>
        public static bool SumoPinballOutOfDate()
        {
            if (!File.Exists(SumoPinballModel)) return false;
            return !File.Exists(SumoPinballPath) || !File.ReadAllText(SumoPinballPath).Contains("m_Name: " + SumoPinballStampPrefix + SumoPinballStamp());
        }

        /// <summary>The upkeep: the scene built again when its model changed (the open scenes put back after).</summary>
        public static void BuildSumoPinballIfOutOfDate()
        {
            if (!SumoPinballOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildSumoPinball();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Sumo/Rebuild Dev Langirt (Pinball)")]
        public static void BuildSumoPinball()
        {
            if (!File.Exists(SumoPinballModel))
            {
                Debug.LogError($"[CarParty] {SumoPinballModel} is missing: run ArtSource/Maps/_build/SumoPinball.py first.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(SumoPinballModel, "SumoPinball", SumoPinballCentre);
            new GameObject(SumoPinballStampPrefix + SumoPinballStamp());

            var set = SumoPinballArenaSet(root);
            var glow = SumoPinballGlowMaterial();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.Contains("neon") || n.StartsWith("CAP_") || n.StartsWith("BULB_") || n.StartsWith("DMD_") || n.StartsWith("FLIPGLOW_"))
                    r.sharedMaterial = glow;
            }
            var lights = new GameObject("Lights").transform;
            lights.SetParent(root.transform, false);
            SumoPinballTableSetup(root, lights);
            SumoPinballLighting(root, lights);

            // The map's link into the Playground's sumo: its arena set.
            string component = $"{typeof(SumoMode).FullName}, {typeof(SumoMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "arenas", values = new Object[] { set } },
            });
            EditorUtility.SetDirty(links);
            SaveWithNetworkIds(scene, SumoPinballPath);

            // In the build (the sumo's list of map scenes is the integration's to change, see SumoPinballScene).
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == SumoPinballPath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(SumoPinballPath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();
            Debug.Log($"[CarParty] {SumoPinballScene} built from {SumoPinballModel}.");
        }

        // One arena: the hexagon's centre, starts and ring, read from the markers as BuildSumoArenas does.
        static SumoArenaSet SumoPinballArenaSet(GameObject root)
        {
            var arena = FindPrefixed(root.transform, "ARENA_") ?? root.transform;
            var set = root.AddComponent<SumoArenaSet>();
            var so = new SerializedObject(set);
            var list = so.FindProperty("arenas");
            list.arraySize = 1;
            var element = list.GetArrayElementAtIndex(0);
            var hill = FindPrefixed(arena, "MK_HILL");
            var starts = FindAllPrefixed(arena, "MK_SPAWN_");
            element.FindPropertyRelative("name").stringValue = arena.name;
            element.FindPropertyRelative("center").objectReferenceValue = FindPrefixed(arena, "MK_ARENA_CENTER") ?? arena;
            AssignArray(element.FindPropertyRelative("spawns"), starts);
            element.FindPropertyRelative("hill").objectReferenceValue = hill;
            element.FindPropertyRelative("hillRadius").floatValue = hill ? Mathf.Abs(hill.lossyScale.x) : 6f;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (starts.Length != 8) Debug.LogWarning($"[CarParty] {SumoPinballScene}: {starts.Length} starts (8 expected).");
            return set;
        }

        // The palette lit by itself (the neon, the inserts, the caps, the bulbs, the DMD): its own material.
        static Material SumoPinballGlowMaterial()
        {
            string path = $"{Root}/Art/Arenas/Palette_Glow_Pinball.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            m.SetTexture("_BaseMap", palette);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.35f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", palette);
            m.SetColor("_EmissionColor", Color.white * 2f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        // The table's moving parts: flippers (kinematic, convex), bumper caps and their flash lights, bulbs, DMD pages.
        static void SumoPinballTableSetup(GameObject root, Transform lights)
        {
            var table = root.AddComponent<SumoPinballTable>();
            var so = new SerializedObject(table);
            Color[] capColours = { new(1f, 0.25f, 0.2f), new(1f, 0.85f, 0.2f), new(0.25f, 0.45f, 1f) };

            var bodies = FindAllPrefixed(root.transform, "SOLID_SumoPinballBumper_");
            var bumpers = so.FindProperty("bumpers");
            bumpers.arraySize = bodies.Length;
            for (int i = 0; i < bodies.Length; i++)
            {
                string k = bodies[i].name.Substring("SOLID_SumoPinballBumper_".Length);
                var cap = FindPrefixed(root.transform, "CAP_SumoPinballBumperCap_" + k);
                var flash = new GameObject("Bumper flash " + k).AddComponent<Light>();
                flash.transform.SetParent(lights, false);
                flash.transform.position = bodies[i].position + Vector3.up * 2.8f;
                flash.type = LightType.Point;
                flash.range = 9f;
                flash.intensity = 0f;
                flash.color = capColours[i % capColours.Length];
                flash.shadows = LightShadows.None;
                flash.enabled = false;
                var element = bumpers.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("body").objectReferenceValue = bodies[i];
                element.FindPropertyRelative("cap").objectReferenceValue = cap ? cap.GetComponent<Renderer>() : null;
                element.FindPropertyRelative("flash").objectReferenceValue = flash;
            }

            var arms = FindAllPrefixed(root.transform, "FLIP_SumoPinballFlipper_");
            var flippers = so.FindProperty("flippers");
            flippers.arraySize = arms.Length;
            for (int i = 0; i < arms.Length; i++)
            {
                var arm = arms[i];
                string k = arm.name.Substring("FLIP_SumoPinballFlipper_".Length);
                var collider = arm.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = arm.GetComponent<MeshFilter>().sharedMesh;
                collider.convex = true;
                var body = arm.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                GameObjectUtility.SetStaticEditorFlags(arm.gameObject, 0);
                var glowStrip = FindPrefixed(root.transform, "FLIPGLOW_SumoPinballFlipper_" + k);
                if (glowStrip) glowStrip.SetParent(arm, true);

                // Rest and flick from the markers at the arm's tip: the turn between them, and the arm in its own space.
                var restTip = FindPrefixed(root.transform, "MK_FLIPREST_" + k);
                var flickTip = FindPrefixed(root.transform, "MK_FLIPTIP_" + k);
                Vector3 rest = restTip ? Vector3.ProjectOnPlane(restTip.position - arm.position, Vector3.up) : arm.forward;
                Vector3 flick = flickTip ? Vector3.ProjectOnPlane(flickTip.position - arm.position, Vector3.up) : rest;
                float swing = Vector3.SignedAngle(rest, flick, Vector3.up);
                var element = flippers.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("body").objectReferenceValue = body;
                element.FindPropertyRelative("glow").objectReferenceValue = glowStrip ? glowStrip.GetComponent<Renderer>() : null;
                element.FindPropertyRelative("armLocal").vector3Value = arm.InverseTransformDirection(rest.normalized);
                element.FindPropertyRelative("swing").floatValue = swing;
                element.FindPropertyRelative("offset").floatValue = i * SumoPinballTable.FlipPeriod / Mathf.Max(1, arms.Length);
                element.FindPropertyRelative("length").floatValue = 8f;
            }

            Renderer[] Renderers(string prefix) =>
                FindAllPrefixed(root.transform, prefix).Select(t => t.GetComponent<Renderer>()).Where(r => r).ToArray();
            void AssignRenderers(string field, Renderer[] values)
            {
                var property = so.FindProperty(field);
                property.arraySize = values.Length;
                for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
            AssignRenderers("bulbsA", Renderers("BULB_SumoPinball_a"));
            AssignRenderers("bulbsB", Renderers("BULB_SumoPinball_b"));
            var dmdA = FindPrefixed(root.transform, "DMD_SumoPinball_a");
            var dmdB = FindPrefixed(root.transform, "DMD_SumoPinball_b");
            so.FindProperty("dmdA").objectReferenceValue = dmdA ? dmdA.gameObject : null;
            so.FindProperty("dmdB").objectReferenceValue = dmdB ? dmdB.gameObject : null;
            if (dmdB) dmdB.gameObject.SetActive(false);
            var inserts = FindPrefixed(root.transform, "DECO_SumoPinball_neon_inserts");
            so.FindProperty("jackpot").objectReferenceValue = inserts ? inserts.GetComponent<Renderer>() : null;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (bodies.Length != 6 || arms.Length != 2)
                Debug.LogWarning($"[CarParty] {SumoPinballScene}: {bodies.Length} bumpers, {arms.Length} flippers (6 and 2 expected).");
        }

        // A dim arcade: a faint violet key from above, the dark hall's fog and sky, the table lit by two ceiling spots,
        // neon pink and cyan glowing at the table's corners, the backglass throwing its colour forward.
        static void SumoPinballLighting(GameObject root, Transform lights)
        {
            var centre = FindPrefixed(root.transform, "MK_ARENA_CENTER");
            Vector3 c = centre ? centre.position : root.transform.position;
            var atmosphere = root.AddComponent<DriftAtmosphere>().ClearToSky();
            atmosphere.Configure(new Vector3(62f, 25f, 0f), new Color(0.62f, 0.55f, 1f), 0.45f,
                new Color(0.07f, 0.035f, 0.11f), 0.0042f, new Color(0.04f, 0.02f, 0.07f),
                new Color(0.32f, 0.24f, 0.6f), new Color(0.38f, 0.2f, 0.42f), new Color(0.1f, 0.07f, 0.14f), 1f);

            Light Add(string name, LightType type, Vector3 position, Color colour, float intensity, float range)
            {
                var light = new GameObject(name).AddComponent<Light>();
                light.transform.SetParent(lights, false);
                light.transform.position = position;
                light.type = type;
                light.color = colour;
                light.intensity = intensity;
                light.range = range;
                light.shadows = LightShadows.None;
                return light;
            }
            // Ceiling spots over the table, aimed down at the playfield.
            foreach (float x in new[] { -11f, 11f })
            {
                var spot = Add("Ceiling spot", LightType.Spot, c + new Vector3(x, 34f, 0f), new Color(1f, 0.93f, 0.85f), 520f, 80f);
                spot.transform.rotation = Quaternion.LookRotation(c - spot.transform.position + Vector3.down * 4f);
                spot.spotAngle = 70f;
                spot.innerSpotAngle = 40f;
                spot.shadows = LightShadows.Soft;
            }
            // Neon at the six corners, pink and cyan in turn.
            for (int k = 0; k < 6; k++)
            {
                float a = k * 60f * Mathf.Deg2Rad;
                var p = c + new Vector3(Mathf.Cos(a) * 27.5f, 3.5f, Mathf.Sin(a) * 27.5f);
                Add("Neon glow", LightType.Point, p, k % 2 == 0 ? new Color(1f, 0.2f, 0.85f) : new Color(0.15f, 0.9f, 1f), 40f, 20f);
            }
            // The backglass's light thrown forward over the table.
            var backglass = FindPrefixed(root.transform, "DECO_SumoPinballBackglass");
            if (backglass && backglass.TryGetComponent(out Renderer glass))
            {
                Vector3 b = glass.bounds.center;
                Vector3 toward = Vector3.ProjectOnPlane(c - b, Vector3.up).normalized;
                Add("Backglass glow", LightType.Point, b + toward * 6f, new Color(0.85f, 0.35f, 1f), 90f, 34f);
            }
            // The steel ball catching a light.
            var ball = FindPrefixed(root.transform, "DECO_SumoPinballBall");
            if (ball && ball.TryGetComponent(out Renderer ballRenderer))
                Add("Ball light", LightType.Point, ballRenderer.bounds.center + Vector3.up * 7f, new Color(0.7f, 0.85f, 1f), 30f, 14f);
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The modelled arenas (Assets/_Game/Art/Arenas, made in Blender, see ArtSource/Arenas): the football stadium and the
    /// sumo arena set, set up by the same name prefixes as the city and placed in the Playground where the old
    /// primitive pitch and platform were.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>
        /// Puts the football stadium and the sumo arenas into the existing Playground scene (keeping everything else):
        /// replaces the old pitch and platform, keeps the networked ball, and points the modes at the new arenas.
        /// </summary>
        public static void AddArenasToPlayground()
        {
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);

            // The ball is a networked scene object: kept (and its id), the old pitch around it goes.
            var ballObject = GameObject.Find("Ball");
            if (ballObject) ballObject.transform.SetParent(null, true);
            foreach (var root in scene.GetRootGameObjects().Where(r => r.name is "FootballField" or "FootballStadium"
                         or "FootballSpawnPoints" or "SumoArena" or "SumoArenas" or "ArenaSpawnPoints").ToList())
                Object.DestroyImmediate(root);
            var ball = ballObject ? ballObject.GetComponent<Rigidbody>() : CreateFootballBall(FootballFieldCenter + Vector3.up * 2f);
            DressBall(ball.gameObject);

            var football = BuildFootballStadium(FootballFieldCenter, ball);
            var arenas = BuildSumoArenas(PlaygroundArenaTop);

            var footballMode = Object.FindFirstObjectByType<FootballMode>();
            if (footballMode) Configure(footballMode, football.spawns, ("field", football.frame), ("ball", ball),
                ("goalLine", football.goalLine), ("goalHalfWidth", football.goalHalfWidth), ("goalHeight", football.goalHeight));
            var sumo = Object.FindFirstObjectByType<SumoMode>();
            if (sumo) Configure(sumo, System.Array.Empty<Transform>(), ("arenas", arenas));
            var hill = Object.FindFirstObjectByType<KingOfTheHillMode>();
            if (hill) Configure(hill, System.Array.Empty<Transform>(), ("arenas", arenas));

            SaveWithNetworkIds(scene, PlaygroundScenePath);
            Debug.Log($"[CarParty] Arenas added: football goal line {football.goalLine:0.0} m, mouth {football.goalHalfWidth * 2f:0.0} × {football.goalHeight:0.0} m; {arenas.Count} sumo arenas");
        }

        /// <summary>Spawn points and serialized settings on an existing mode (as AddMode does for a new one).</summary>
        static void Configure(GameMode mode, Transform[] spawns, params (string name, object value)[] settings)
        {
            var so = new SerializedObject(mode);
            AssignArray(so.FindProperty("spawnPoints"), spawns);
            foreach (var (name, value) in settings)
            {
                var property = so.FindProperty(name);
                switch (value)
                {
                    case float f: property.floatValue = f; break;
                    case int i: property.intValue = i; break;
                    case Object o: property.objectReferenceValue = o; break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material PaletteMaterial()
        {
            var material = CreateMaterial("CityPalette", Color.white, 0.15f);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            EditorUtility.SetDirty(material);
            return material;
        }

        static GameObject InstantiatePrefixedModel(string path, string name, Vector3 position)
        {
            ConfigurePrefixedImport(path);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = name;
            root.transform.position = position;
            SetupPrefixedObjects(root, PaletteMaterial());
            return root;
        }

        static Transform FindPrefixed(Transform root, string prefix) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith(prefix));

        static Transform[] FindAllPrefixed(Transform root, string prefix) =>
            root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(prefix)).OrderBy(t => t.name).ToArray();

        /// <summary>A start spot above a marker, level, facing where the marker faces.</summary>
        static Transform SpawnAbove(Transform marker, Transform parent, string name, float lift)
        {
            var forward = Vector3.ProjectOnPlane(marker.forward, Vector3.up);
            return Marker(name, parent, marker.position + Vector3.up * lift,
                forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity);
        }

        // ================= Football =================

        /// <summary>
        /// The stadium with the pitch's centre at <paramref name="center"/>. Returns the pitch frame FootballMode works in
        /// (+X toward Mavi's goal), the goal sizes read from the goal markers, and the starts (1, 3 Kırmızı; 2, 4 Mavi).
        /// </summary>
        static (Transform frame, Transform[] spawns, float goalLine, float goalHalfWidth, float goalHeight)
            BuildFootballStadium(Vector3 center, Rigidbody ball)
        {
            var root = InstantiatePrefixedModel(FootballModelPath, "FootballStadium", center).transform;
            var fieldCenter = FindPrefixed(root, "MK_FIELD_CENTER");
            var red = FindPrefixed(root, "MK_GOAL_RED");
            var blue = FindPrefixed(root, "MK_GOAL_BLUE");
            var ballSpawn = FindPrefixed(root, "MK_BALL_SPAWN");

            Vector3 c = fieldCenter ? fieldCenter.position : center;
            Vector3 toBlue = blue.position - c;
            toBlue.y = 0f;
            var frame = new GameObject("FootballField").transform;
            frame.SetParent(root, false);
            frame.SetPositionAndRotation(c, Quaternion.LookRotation(Vector3.Cross(toBlue.normalized, Vector3.up), Vector3.up));

            float goalLine = toBlue.magnitude;
            Vector3 mouth = blue.lossyScale;
            float goalHalfWidth = Mathf.Abs(mouth.x) * 0.5f;
            float goalHeight = Mathf.Abs(mouth.y);
            if (red && Mathf.Abs((red.position - c).magnitude - goalLine) > 0.5f)
                Debug.LogWarning("[CarParty] The football goals aren't the same distance from the centre.");

            if (ball)
            {
                ball.transform.SetParent(root, true);
                ball.transform.position = ballSpawn ? ballSpawn.position : c + Vector3.up * 2f;
            }

            var spawnRoot = new GameObject("FootballSpawnPoints").transform;
            var markers = FindAllPrefixed(root, "MK_SPAWN_");
            var spawns = markers.Select((m, i) => SpawnAbove(m, spawnRoot, $"Spawn_{i + 1}", 0.3f)).ToArray();
            return (frame, spawns, goalLine, goalHalfWidth, goalHeight);
        }

        /// <summary>Big, light and bouncy, simulated by the host.</summary>
        static Rigidbody CreateFootballBall(Vector3 position)
        {
            var ballMaterial = CreateMaterial("Ball", new Color(1f, 0.95f, 0.85f), 0.5f);
            var ballObject = Solid(PrimitiveType.Sphere, "Ball", null, position, Vector3.zero, Vector3.one * 3f, ballMaterial);
            ballObject.GetComponent<SphereCollider>().sharedMaterial = GetBallPhysicsMaterial();
            AddBody(ballObject, 40f);
            var ball = ballObject.GetComponent<Rigidbody>();
            ball.linearDamping = 0.15f;
            ball.angularDamping = 0.3f;
            ball.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            MakeNetworked(ballObject);
            DressBall(ballObject);
            return ball;
        }

        // ================= Sumo =================

        /// <summary>The sumo arenas, the first (the classic ring) at <paramref name="origin"/>, the rest along the set.</summary>
        static SumoArenaSet BuildSumoArenas(Vector3 origin)
        {
            var root = InstantiatePrefixedModel(SumoModelPath, "SumoArenas", origin);
            var set = root.AddComponent<SumoArenaSet>();
            var so = new SerializedObject(set);
            var list = so.FindProperty("arenas");
            var arenaRoots = root.transform.Cast<Transform>().Where(t => t.name.StartsWith("ARENA_")).OrderBy(t => t.name).ToList();
            list.arraySize = arenaRoots.Count;
            var report = new List<string>();
            for (int i = 0; i < arenaRoots.Count; i++)
            {
                var arena = arenaRoots[i];
                var element = list.GetArrayElementAtIndex(i);
                var hill = FindPrefixed(arena, "MK_HILL");
                var markers = FindAllPrefixed(arena, "MK_SPAWN_");
                element.FindPropertyRelative("name").stringValue = arena.name;
                element.FindPropertyRelative("center").objectReferenceValue = FindPrefixed(arena, "MK_ARENA_CENTER") ?? arena;
                AssignArray(element.FindPropertyRelative("spawns"), markers);
                element.FindPropertyRelative("hill").objectReferenceValue = hill;
                element.FindPropertyRelative("hillRadius").floatValue = hill ? Mathf.Abs(hill.lossyScale.x) : 4.5f;
                report.Add($"{arena.name} ({markers.Length} starts{(hill ? ", ring" : "")})");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[CarParty] Sumo arenas: " + string.Join(", ", report));
            return set;
        }

        /// <summary>
        /// The sumo islands made again from the model (a new SumoArenas.fbx: islands redrawn, more starts, a bigger
        /// ring): built into the Playground as at first and the modes pointed at them, then split off into their scenes
        /// again (each island's scene made afresh). The project upkeep runs it when the model and the scenes disagree
        /// (<see cref="SumoMapsOutOfDate"/>).
        /// </summary>
        [MenuItem("Car Party/Rebuild Sumo Islands From Model", priority = 4)]
        public static void RebuildSumoMaps()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var old in scene.GetRootGameObjects().Where(r => r.name == "SumoArenas").ToList())
                Object.DestroyImmediate(old);
            var arenas = BuildSumoArenas(PlaygroundArenaTop);
            var sumo = Object.FindFirstObjectByType<SumoMode>();
            if (sumo) Configure(sumo, System.Array.Empty<Transform>(), ("arenas", arenas));
            var hill = Object.FindFirstObjectByType<KingOfTheHillMode>();
            if (hill) Configure(hill, System.Array.Empty<Transform>(), ("arenas", arenas));
            SaveWithNetworkIds(scene, PlaygroundScenePath);
            SplitMapsIntoScenes();
        }

        /// <summary>
        /// The model's islands differ from their scenes: an island with no scene, or one whose number of starts
        /// (MK_SPAWN_) or ring size (MK_HILL's scale) is not what its scene holds.
        /// </summary>
        static bool SumoMapsOutOfDate()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(SumoModelPath);
            if (!model) return false;
            foreach (Transform arena in model.transform)
            {
                if (!arena.name.StartsWith("ARENA_")) continue;
                string path = $"{MapsFolder}/Map_Sumo_{PartName(arena.name)}.unity";
                if (!System.IO.File.Exists(path)) return true;
                string text = System.IO.File.ReadAllText(path);
                int starts = System.Text.RegularExpressions.Regex.Matches(text, @"
  m_Name: MK_SPAWN_").Count;
                if (starts != FindAllPrefixed(arena, "MK_SPAWN_").Length) return true;
                var ring = FindPrefixed(arena, "MK_HILL");
                var radius = System.Text.RegularExpressions.Regex.Match(text, @"hillRadius: ([-0-9.eE]+)");
                if (ring && radius.Success
                    && Mathf.Abs(float.Parse(radius.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)
                                 - Mathf.Abs(ring.lossyScale.x)) > 0.05f)
                    return true;
            }
            return false;
        }
    }
}

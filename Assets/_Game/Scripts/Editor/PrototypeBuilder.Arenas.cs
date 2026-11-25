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

            // The balls are networked scene objects: kept (and their ids), the old pitch around them goes. (The second
            // ball, the last minute's, is made by BuildFootballStadium when the scene has none.)
            var ballObject = GameObject.Find("Ball");
            if (ballObject) ballObject.transform.SetParent(null, true);
            var ball2Object = GameObject.Find(SecondBallName);
            if (ball2Object) ball2Object.transform.SetParent(null, true);
            foreach (var root in scene.GetRootGameObjects().Where(r => r.name is "FootballField" or "FootballStadium"
                         or "FootballSpawnPoints" or "SumoArena" or "SumoArenas" or "ArenaSpawnPoints").ToList())
                Object.DestroyImmediate(root);
            var ball = ballObject ? ballObject.GetComponent<Rigidbody>() : CreateFootballBall(FootballFieldCenter + Vector3.up * 2f);
            DressBall(ball.gameObject);

            var football = BuildFootballStadium(FootballFieldCenter, ball);
            var arenas = BuildSumoArenas(PlaygroundArenaTop);

            var footballMode = Object.FindFirstObjectByType<FootballMode>();
            if (footballMode) Configure(footballMode, football.spawns, ("field", football.frame), ("ball", ball), ("ball2", football.ball2),
                ("goalLine", football.goalLine), ("goalHalfWidth", football.goalHalfWidth), ("goalHeight", football.goalHeight));
            var sumo = Object.FindFirstObjectByType<SumoMode>();
            if (sumo) Configure(sumo, System.Array.Empty<Transform>(), ("arenas", arenas));
            // King of the Hill's ring comes with its own maps (PrototypeBuilder.HillMaps, through their MapLinks).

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

        /// <summary>The second ball (FootballMode.ball2), parked under the pitch until the last minute.</summary>
        const string SecondBallName = "Ball2";
        // How far under the pitch's centre the second ball waits out of play (FootballMode parks it there again).
        const float SecondBallParkDepth = 30f;
        // The sliding goal posts FootballMode moves inward as the goals narrow: one each side of each mouth, under the
        // pitch frame, found by these names (FootballMode.GoalPostNames).
        static readonly (string name, float side, float z)[] GoalPosts =
        {
            ("GoalPostRedLeft", -1f, -1f), ("GoalPostRedRight", -1f, 1f),
            ("GoalPostBlueLeft", 1f, -1f), ("GoalPostBlueRight", 1f, 1f),
        };
        const float GoalPostRadius = 0.35f;

        /// <summary>
        /// The stadium with the pitch's centre at <paramref name="center"/>. Returns the pitch frame FootballMode works in
        /// (+X toward Mavi's goal), the goal sizes read from the goal markers, the starts (1, 3 Kırmızı; 2, 4 Mavi) and
        /// the second ball (the scene's, or a new one), parked under the pitch.
        /// </summary>
        static (Transform frame, Transform[] spawns, float goalLine, float goalHalfWidth, float goalHeight, Rigidbody ball2)
            BuildFootballStadium(Vector3 center, Rigidbody ball, string modelPath = FootballModelPath)
        {
            var root = InstantiatePrefixedModel(modelPath, "FootballStadium", center).transform;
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

            // The second ball: the scene's (its network id kept) or a new one, parked under the pitch out of play,
            // with the stadium so it goes into the football map's scene with it.
            var ball2Object = GameObject.Find(SecondBallName);
            var ball2 = ball2Object ? ball2Object.GetComponent<Rigidbody>() : CreateFootballBall(c + Vector3.down * SecondBallParkDepth);
            if (ball2Object) DressBall(ball2Object);
            ball2.name = SecondBallName;
            ball2.transform.SetParent(root, true);
            ball2.transform.position = c + Vector3.down * SecondBallParkDepth;
            ball2.useGravity = false; // waits in the air under the pitch until the mode brings it up
            ball2.isKinematic = true;

            // The sliding goal posts (no colliders: the modelled frame keeps the ball in): thin pillars at the mouth's
            // edges, in the pitch frame's own space, so FootballMode slides them inward along Z as the goals narrow.
            foreach (var (name, side, z) in GoalPosts)
            {
                var material = CreateMaterial(side < 0f ? "GoalPostRed" : "GoalPostBlue",
                    side < 0f ? new Color(0.95f, 0.2f, 0.15f) : new Color(0.2f, 0.45f, 0.95f), 0.4f);
                var post = Solid(PrimitiveType.Cylinder, name, frame, new Vector3(side * goalLine, goalHeight * 0.5f, z * goalHalfWidth),
                    Vector3.zero, new Vector3(GoalPostRadius * 2f, goalHeight * 0.5f, GoalPostRadius * 2f), material);
                var collider = post.GetComponent<Collider>();
                if (collider) Object.DestroyImmediate(collider);
            }

            var spawnRoot = new GameObject("FootballSpawnPoints").transform;
            var markers = FindAllPrefixed(root, "MK_SPAWN_");
            var spawns = markers.Select((m, i) => SpawnAbove(m, spawnRoot, $"Spawn_{i + 1}", 0.3f)).ToArray();
            return (frame, spawns, goalLine, goalHalfWidth, goalHeight, ball2);
        }

        /// <summary>
        /// The football map's scene (or the Playground, before it was split off) lacks the last minute's second ball or
        /// the sliding goal posts: <see cref="AddArenasToPlayground"/> builds them in (for the project upkeep to call).
        /// </summary>
        public static bool FootballMapOutOfDate()
        {
            foreach (string path in new[] { $"{MapsFolder}/Map_Football.unity", PlaygroundScenePath })
            {
                if (!System.IO.File.Exists(path)) continue;
                string text = System.IO.File.ReadAllText(path);
                if (!text.Contains("m_Name: FootballStadium")) continue;
                return !text.Contains($"m_Name: {SecondBallName}") || GoalPosts.Any(p => !text.Contains($"m_Name: {p.name}"));
            }
            return false;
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
            // Islands that are a map of their own now (the old station) are no part of the set, whatever the model holds.
            foreach (var retired in root.transform.Cast<Transform>().Where(t => SumoRetiredArenas.Contains(t.name)).ToList())
                Object.DestroyImmediate(retired.gameObject);
            // The themed arenas' own models and dressing (MapPlan 3.2, PrototypeBuilder.SumoMaps): Kıyamet Stadyumu swapped
            // in for the tiers, Dev Pikap's turntable dressed, before the list is read; the set stamped for the upkeep.
            DressSumoRuin(root.transform);
            SumoPikapIntoSet(root.transform);
            StampSumoSet(root.transform);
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
        public static void RebuildSumoMaps()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var old in scene.GetRootGameObjects().Where(r => r.name == "SumoArenas").ToList())
                Object.DestroyImmediate(old);
            var arenas = BuildSumoArenas(PlaygroundArenaTop);
            var sumo = Object.FindFirstObjectByType<SumoMode>();
            if (sumo) Configure(sumo, System.Array.Empty<Transform>(), ("arenas", arenas));
            SaveWithNetworkIds(scene, PlaygroundScenePath);
            SplitMapsIntoScenes();
            // The split lists only the set's parts: the sumo's own-scene maps back on its list.
            RegisterSumoMaps();
        }

        /// <summary>
        /// The model's islands differ from their scenes: an island with no scene, or one built from other models or an
        /// older dressing than today's (its stamp).
        /// </summary>
        static bool SumoMapsOutOfDate()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(SumoModelPath);
            if (!model) return false;
            if (SumoRuinOutOfDate() || SumoPikapOutOfDate()) return true;
            foreach (Transform arena in model.transform)
            {
                if (!arena.name.StartsWith("ARENA_") || SumoRetiredArenas.Contains(arena.name)) continue;
                string path = $"{MapsFolder}/Map_Sumo_{PartName(arena.name)}.unity";
                if (!System.IO.File.Exists(path)) return true;
                // The stamp holds the models' hashes. Starts and ring are not compared with this model: Dev Pikap and the
                // tiers are swapped for their own models in the build, so those never match it and the maps rebuilt every run.
                if (SumoSetSceneStale(System.IO.File.ReadAllText(path))) return true;
            }
            return false;
        }
    }
}

using System.IO;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Modes;
using CarParty.Networking;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// "Playground" scene: drive offline right away (chase camera, ramps, knock-over crates and cones,
    /// parked cars to ram, trees, walls), or press Esc to open a room and free-roam with friends.
    /// Matches are played on a sumo platform floating beyond the north wall.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const string PlaygroundScenePath = Root + "/Scenes/Playground.unity";
        const float GroundSize = 160f;
        const float WallDistance = 75f;
        static readonly Vector3 PlaygroundArenaTop = new(0f, 8f, 115f);
        static readonly Vector3 FootballFieldCenter = new(0f, 8f, -125f);

        /// <summary>Where the playground's own race gates stood (the race now runs on the modelled tracks); kept clear of trees.</summary>
        static readonly Vector3[] RaceGatePositions =
        {
            new(0f, 0f, -12f), new(0f, 0f, 44f), new(44f, 0f, 40f), new(52f, 0f, -15f),
            new(22f, 0f, -55f), new(-20f, 0f, -52f), new(-20f, 0f, 2f),
        };

        public static void BuildPlaygroundOnly()
        {
            var networkRoot = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkRootPath);
            if (!networkRoot)
            {
                Debug.LogError("[CarParty] NetworkRoot prefab is missing; run Car Party > Rebuild Everything From Scratch first.");
                return;
            }
            BuildPlaygroundScene(CreateMaterials(), networkRoot);
            AssetDatabase.SaveAssets();
        }

        static void BuildPlaygroundScene(Materials m, GameObject networkRoot)
        {
            var grass = CreateMaterial("Grass", new Color(0.42f, 0.66f, 0.33f), 0.1f);
            var asphalt = CreateMaterial("Asphalt", new Color(0.24f, 0.25f, 0.28f), 0.25f);
            var marking = CreateMaterial("Marking", new Color(0.95f, 0.95f, 0.92f), 0.2f);
            var wall = CreateMaterial("Wall", new Color(0.92f, 0.9f, 0.86f), 0.2f);
            var ramp = CreateMaterial("Ramp", new Color(1f, 0.55f, 0.15f), 0.35f);
            var crate = CreateMaterial("Crate", new Color(0.72f, 0.5f, 0.28f), 0.15f);
            var cone = CreateMaterial("Cone", new Color(1f, 0.4f, 0.1f), 0.4f);
            var trunk = CreateMaterial("TreeTrunk", new Color(0.4f, 0.27f, 0.17f), 0.1f);
            var leaves = CreateMaterial("TreeLeaves", new Color(0.2f, 0.5f, 0.22f), 0.1f);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            CreateBootstrap(networkRoot);

            var light = Object.FindFirstObjectByType<Light>();
            light.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            light.shadows = LightShadows.Soft;

            // ---------- Ground (top surface at y = 0) ----------
            var environment = new GameObject("Environment").transform;
            Solid(PrimitiveType.Cube, "Ground", environment, new Vector3(0f, -0.5f, 0f), Vector3.zero,
                new Vector3(GroundSize, 1f, GroundSize), grass);
            CreateVisual(PrimitiveType.Cube, "AsphaltPad", environment, new Vector3(0f, 0f, 0f), Quaternion.identity,
                new Vector3(70f, 0.02f, 70f), asphalt);
            CreateVisual(PrimitiveType.Cube, "StartLine", environment, new Vector3(0f, 0.015f, -15f), Quaternion.identity,
                new Vector3(8f, 0.02f, 0.6f), marking);
            for (int i = -3; i <= 3; i++)
                CreateVisual(PrimitiveType.Cube, "LaneDash", environment, new Vector3(0f, 0.015f, i * 8f + 4f),
                    Quaternion.identity, new Vector3(0.4f, 0.02f, 3f), marking);

            // ---------- Boundary walls ----------
            var walls = new GameObject("Walls").transform;
            for (int i = 0; i < 4; i++)
            {
                float yaw = i * 90f;
                var direction = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Solid(PrimitiveType.Cube, $"Wall_{i}", walls, direction * WallDistance + Vector3.up * 1f,
                    new Vector3(0f, yaw, 0f), new Vector3(WallDistance * 2f + (i % 2 == 0 ? 1f : -1f), 2f, 1f), wall); // the side walls between the end walls: no shared faces at the corners
            }

            // ---------- Ramps ----------
            var ramps = new GameObject("Ramps").transform;
            // Small kicker straight ahead of the start line.
            Solid(PrimitiveType.Cube, "Ramp_Small", ramps, new Vector3(0f, 0.85f, 22f), new Vector3(-12f, 0f, 0f),
                new Vector3(8f, 0.4f, 10f), ramp);
            // Big jump to the right, launching towards +X.
            Solid(PrimitiveType.Cube, "Ramp_Big", ramps, new Vector3(28f, 1.97f, 0f), new Vector3(-18f, 90f, 0f),
                new Vector3(8f, 0.4f, 14f), ramp);
            // Side-by-side pair behind the start for wheelie fun.
            Solid(PrimitiveType.Cube, "Ramp_Left", ramps, new Vector3(-8f, 0.6f, -35f), new Vector3(-10f, 180f, 0f),
                new Vector3(5f, 0.4f, 8f), ramp);
            Solid(PrimitiveType.Cube, "Ramp_Right", ramps, new Vector3(8f, 0.6f, -35f), new Vector3(-10f, 180f, 0f),
                new Vector3(5f, 0.4f, 8f), ramp);

            // ---------- Crate pyramid ----------
            var crates = new GameObject("Crates").transform;
            const float crateSize = 1.2f;
            for (int row = 0; row < 4; row++)
            {
                int count = 4 - row;
                for (int i = 0; i < count; i++)
                {
                    float x = -22f + (i - (count - 1) * 0.5f) * (crateSize + 0.02f);
                    var box = Solid(PrimitiveType.Cube, "Crate", crates,
                        new Vector3(x, crateSize * 0.5f + row * crateSize, 18f), Vector3.zero, Vector3.one * crateSize, crate);
                    AddBody(box, 25f);
                    MakeNetworked(box);
                    DressCrate(box);
                }
            }

            // ---------- Cone slalom ----------
            var cones = new GameObject("Cones").transform;
            for (int i = 0; i < 7; i++)
            {
                var c = Solid(PrimitiveType.Cylinder, "Cone", cones,
                    new Vector3(-20f + (i % 2 == 0 ? -1.5f : 1.5f), 0.4f, -40f + i * 6f), Vector3.zero,
                    new Vector3(0.5f, 0.4f, 0.5f), cone);
                AddBody(c, 3f);
                MakeNetworked(c);
                DressCone(c);
            }

            // ---------- Trees ----------
            var trees = new GameObject("Trees").transform;
            var random = new System.Random(7);
            for (int i = 0; i < 20; i++)
            {
                float angle = i / 20f * Mathf.PI * 2f + (float)random.NextDouble() * 0.2f;
                float radius = 50f + (float)random.NextDouble() * 18f;
                var position = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (Mathf.Abs(position.x) > WallDistance - 3f || Mathf.Abs(position.z) > WallDistance - 3f) continue;
                if (System.Array.Exists(RaceGatePositions, g => Vector3.Distance(g, position) < 12f)) continue;

                float scale = 0.8f + (float)random.NextDouble() * 0.6f;
                var tree = new GameObject("Tree").transform;
                tree.SetParent(trees, false);
                tree.localPosition = position;
                Solid(PrimitiveType.Cylinder, "Trunk", tree, new Vector3(0f, 1.5f * scale, 0f), Vector3.zero,
                    new Vector3(0.6f, 1.5f, 0.6f) * scale, trunk);
                CreateVisual(PrimitiveType.Sphere, "Leaves", tree, new Vector3(0f, 4.2f * scale, 0f), Quaternion.identity,
                    Vector3.one * 4f * scale, leaves);
                DressTree(tree.gameObject, i);
            }

            // ---------- Cars ----------
            var parkedBlue = CreateCarObject("ParkedCar_Blue", m, model: 7, new Color(0.13f, 0.59f, 0.95f));
            parkedBlue.transform.SetPositionAndRotation(new Vector3(12f, 0.6f, -6f), Quaternion.Euler(0f, 30f, 0f));
            var parkedYellow = CreateCarObject("ParkedCar_Yellow", m, model: 6, new Color(1f, 0.8f, 0.1f));
            parkedYellow.transform.SetPositionAndRotation(new Vector3(16f, 0.6f, -11f), Quaternion.Euler(0f, 65f, 0f));
            MakeNetworked(parkedBlue);
            MakeNetworked(parkedYellow);
            Impact.ImpactSurfaceTag.Set(parkedBlue, Impact.ImpactSurface.MetalCar);
            Impact.ImpactSurfaceTag.Set(parkedYellow, Impact.ImpactSurface.MetalCar);

            // Offline car; replaced by the networked player car once a room is opened or joined.
            var player = CreateCarObject("Player", m, model: 0, new Color(0.95f, 0.26f, 0.21f));
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.6f, -20f), Quaternion.identity);
            AssignInputActions(player.AddComponent<CarInput>());
            player.AddComponent<LocalCarDriver>();
            player.AddComponent<OfflineOnly>();
            player.AddComponent<CarParty.Audio.CarAudio>();
            var playerFx = new SerializedObject(player.GetComponent<CarParty.Fx.CarFx>());
            playerFx.FindProperty("shakeCameraOnHit").boolValue = true;
            playerFx.ApplyModifiedPropertiesWithoutUndo();

            // ---------- Online: room free-roam in the lobby park; mini-games ----------
            var lobby = BuildLobby();
            // Sumo and King of the Hill on the modelled arena set floating beyond the north wall (the classic ring first).
            var sumoArenas = BuildSumoArenas(PlaygroundArenaTop);
            // Football in the modelled stadium floating beyond the south wall.
            var ball = CreateFootballBall(FootballFieldCenter + Vector3.up * 2f);
            var football = BuildFootballStadium(FootballFieldCenter, ball);
            // Race on the modelled tracks around the playground; bomb tag in the middle of it.
            var raceTracks = BuildRaceTracks();
            var bombSpawns = CreateSpawnRing("BombSpawnPoints", new Vector3(0f, 0f, 10f), 12f);

            var systems = NewGameSystems();
            var copsAndRobbers = AddCopsAndRobbers(systems);
            FinishGameSystems(systems, lobby.spawns,
                AddMode<SumoMode>(systems, System.Array.Empty<Transform>(), ("arenas", sumoArenas)),
                AddMode<KingOfTheHillMode>(systems, System.Array.Empty<Transform>(), ("arenas", sumoArenas)),
                AddMode<FootballMode>(systems, football.spawns, ("field", football.frame), ("ball", ball),
                    ("goalLine", football.goalLine), ("goalHalfWidth", football.goalHalfWidth), ("goalHeight", football.goalHeight)),
                AddMode<RaceMode>(systems, System.Array.Empty<Transform>(), ("tracks", raceTracks), ("laps", TrackLaps),
                    ("roundTimeLimit", TrackRoundTime)),
                AddMode<BombMode>(systems, bombSpawns),
                copsAndRobbers);
            ConfigureLobby(systems.GetComponent<CarParty.Core.GameManager>(), lobby.spawns, lobby.fallY);
            CreateUI(openMenuWithEscape: true);

            // ---------- Camera ----------
            var camera = Object.FindFirstObjectByType<Camera>();
            camera.fieldOfView = 60f;
            camera.farClipPlane = TrackCameraRange;
            camera.transform.position = player.transform.position + new Vector3(0f, 4f, -9f);
            camera.transform.LookAt(player.transform.position + Vector3.up);
            var chase = camera.gameObject.AddComponent<ChaseCamera>();
            chase.Target = player.transform;

            SaveWithNetworkIds(scene, PlaygroundScenePath);
        }

        static GameObject Solid(PrimitiveType type, string name, Transform parent,
            Vector3 position, Vector3 euler, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>Host-simulated prop that clients see through NetworkTransform.</summary>
        static void MakeNetworked(GameObject go)
        {
            go.AddComponent<NetworkObject>();
            var networkTransform = go.AddComponent<PropNetworkTransform>();
            networkTransform.SyncScaleX = networkTransform.SyncScaleY = networkTransform.SyncScaleZ = false;
            networkTransform.Interpolate = true;
            // Positions stream: a lost update is replaced by the next, never waited for (see CarNetworkTransform).
            networkTransform.UseUnreliableDeltas = true;
            go.AddComponent<NetworkProp>();
        }

        static void AddBody(GameObject go, float mass)
        {
            var body = go.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            // Its own knocks and landings (crates, cones, the ball, the city's loose things).
            go.AddComponent<Impact.PropImpact>();
        }

        // ---------- Preview (used to eyeball the layout from batch mode) ----------

        /// <summary>Renders the playground's game camera and a top-down view to PNGs: -previewDir &lt;folder&gt;.</summary>
        public static void CapturePlaygroundPreview()
        {
            var args = System.Environment.GetCommandLineArgs();
            int index = System.Array.IndexOf(args, "-previewDir");
            string folder = index >= 0 && index + 1 < args.Length ? args[index + 1] : "Temp";
            Directory.CreateDirectory(folder);

            EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            var camera = Object.FindFirstObjectByType<Camera>();
            Render(camera, Path.Combine(folder, "playground_chase.png"));

            camera.transform.SetPositionAndRotation(new Vector3(0f, 95f, -70f), Quaternion.Euler(55f, 0f, 0f));
            Render(camera, Path.Combine(folder, "playground_overview.png"));

            camera.transform.SetPositionAndRotation(new Vector3(0f, 230f, -5f), Quaternion.Euler(90f, 0f, 0f));
            Render(camera, Path.Combine(folder, "playground_topdown.png"));

            camera.transform.SetPositionAndRotation(FootballFieldCenter + new Vector3(0f, 30f, -38f), Quaternion.Euler(38f, 0f, 0f));
            Render(camera, Path.Combine(folder, "playground_football.png"));

            camera.farClipPlane = 1200f;
            camera.transform.SetPositionAndRotation(PlaygroundArenaTop + new Vector3(-20f, 30f, -45f), Quaternion.Euler(32f, 25f, 0f));
            Render(camera, Path.Combine(folder, "playground_sumo.png"));
            camera.transform.SetPositionAndRotation(PlaygroundArenaTop + new Vector3(-300f, 35f, -55f), Quaternion.Euler(30f, 0f, 0f));
            Render(camera, Path.Combine(folder, "playground_sumo_cross.png"));
        }

        static void Render(Camera camera, string path)
        {
            var target = new RenderTexture(1600, 900, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
            Debug.Log("[CarParty] Preview written to " + path);
        }
    }
}

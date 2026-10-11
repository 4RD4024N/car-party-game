using System.Collections.Generic;
using System.IO;
using CarParty.Audio;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using CarParty.UI;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Generates the networked car prefab, the persistent NetworkRoot prefab, the Sumo arena and the Playground.
    /// Re-running overwrites them, so tweak values here rather than by hand while prototyping.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const string Root = "Assets/_Game";
        const string InputPath = Root + "/Input/CarControls.inputactions";
        const string CarPrefabPath = Root + "/Prefabs/Cars/Car.prefab";
        const string NetworkRootPath = Root + "/Prefabs/Network/NetworkRoot.prefab";
        const string NetworkPrefabsPath = Root + "/Prefabs/Network/NetworkPrefabs.asset";
        const string ScenePath = Root + "/Scenes/Arenas/SumoArena.unity";
        const string PhysicsMaterialPath = Root + "/Materials/CarBody.physicMaterial";

        const float WheelRadius = 0.35f;
        const float SuspensionRest = 0.45f;

        struct Materials
        {
            public Material carBody, carCabin, carWheel, platform, platformRing;
            public Material fxGlow, fxSmoke, fxSkid;
        }

        [MenuItem("Car Party/Build Prototype (Car + Network + Sumo Arena)")]
        public static void BuildAll()
        {
            EnsureFolder(Root + "/Prefabs/Network");
            var materials = CreateMaterials();
            var carPrefab = BuildCarPrefab(materials);
            var prefabList = BuildNetworkPrefabList(carPrefab);
            var networkRoot = BuildNetworkRoot(carPrefab, prefabList);
            BuildSumoScene(materials, networkRoot);
            BuildPlaygroundScene(materials, networkRoot);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(PlaygroundScenePath, true), // first = the scene a build opens
                new EditorBuildSettingsScene(ScenePath, true),
            };
            AssetDatabase.SaveAssets();
            Debug.Log("[CarParty] Prototype built: " + CarPrefabPath + ", " + NetworkRootPath + ", " + ScenePath);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        // ================= Materials =================

        static Materials CreateMaterials() => new()
        {
            carBody = CreateMaterial("CarBody", Color.white, 0.65f),
            carCabin = CreateMaterial("CarCabin", new Color(0.12f, 0.15f, 0.2f), 0.85f),
            carWheel = CreateMaterial("CarWheel", new Color(0.08f, 0.08f, 0.08f), 0.2f),
            platform = CreateMaterial("Platform", new Color(0.86f, 0.83f, 0.76f), 0.3f),
            platformRing = CreateMaterial("PlatformRing", new Color(1f, 0.55f, 0.2f), 0.3f),
            fxGlow = CreateFxMaterial("FxGlow", additive: true, SoftParticleTexture()),
            fxSmoke = CreateFxMaterial("FxSmoke", additive: false, SoftParticleTexture()),
            fxSkid = CreateFxMaterial("FxSkid", additive: false, null),
        };

        const string SoftTexturePath = Root + "/Materials/FxSoft.png";

        /// <summary>Round soft-edged sprite for particles, written once as a PNG asset.</summary>
        static Texture2D SoftParticleTexture()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(SoftTexturePath);
            if (texture) return texture;

            const int size = 64;
            var image = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * (size * 0.5f)) / (size * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                image.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
            }
            File.WriteAllBytes(SoftTexturePath, image.EncodeToPNG());
            Object.DestroyImmediate(image);
            AssetDatabase.ImportAsset(SoftTexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(SoftTexturePath);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(SoftTexturePath);
        }

        /// <summary>Transparent URP particle material; vertex colours tint it.</summary>
        static Material CreateFxMaterial(string name, bool additive, Texture texture)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetTexture("_BaseMap", texture ? texture : Texture2D.whiteTexture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off); // flat skid trails face either way
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material CreateMaterial(string name, Color color, float smoothness)
        {
            string path = $"{Root}/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        static PhysicsMaterial GetCarPhysicsMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(PhysicsMaterialPath);
            if (!material)
            {
                material = new PhysicsMaterial("CarBody");
                AssetDatabase.CreateAsset(material, PhysicsMaterialPath);
            }
            material.dynamicFriction = 0.2f;
            material.staticFriction = 0.2f;
            material.bounciness = 0.1f;
            material.frictionCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(material);
            return material;
        }

        // ================= Car =================

        static GameObject BuildCarPrefab(Materials m)
        {
            var root = CreateCarObject("Car", m, m.carBody);

            var input = root.AddComponent<CarInput>();
            AssignInputActions(input);
            input.enabled = false; // NetworkPlayer enables it for the owner only.

            // Networking: the owner simulates its car, NetworkTransform replicates it (owner authority).
            // NetworkRigidbody moves proxies through the Rigidbody so their pushes carry velocity;
            // CarController decides kinematic state itself.
            root.AddComponent<NetworkObject>();
            var networkTransform = root.AddComponent<NetworkTransform>();
            networkTransform.SyncScaleX = networkTransform.SyncScaleY = networkTransform.SyncScaleZ = false;
            networkTransform.Interpolate = true;
            networkTransform.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            var networkBody = root.AddComponent<NetworkRigidbody>();
            networkBody.UseRigidBodyForMotion = true;
            networkBody.AutoUpdateKinematicState = false;
            networkBody.AutoSetKinematicOnDespawn = false;
            root.AddComponent<NetworkPlayer>();
            root.AddComponent<NameTag>();
            root.AddComponent<CarAudio>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, CarPrefabPath);
            Object.DestroyImmediate(root);
            RefreshNetworkObjectHash(prefab.GetComponent<NetworkObject>());
            return prefab;
        }

        static void AssignInputActions(CarInput input)
        {
            var so = new SerializedObject(input);
            so.FindProperty("actions").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Physics body, visuals and CarController; no input or networking.</summary>
        static GameObject CreateCarObject(string name, Materials m, Material bodyMaterial)
        {
            var root = new GameObject(name);

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 800f;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 1.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.65f, 0f);
            collider.size = new Vector3(1.8f, 0.7f, 3.6f);
            collider.sharedMaterial = GetCarPhysicsMaterial();

            var body = CreateVisual(PrimitiveType.Cube, "Body", root.transform,
                new Vector3(0f, 0.65f, 0f), Quaternion.identity, new Vector3(1.8f, 0.6f, 3.6f), bodyMaterial);
            CreateVisual(PrimitiveType.Cube, "Cabin", root.transform,
                new Vector3(0f, 1.15f, -0.25f), Quaternion.identity, new Vector3(1.5f, 0.5f, 1.8f), m.carCabin);

            var wheelSetup = new (string name, Vector3 position, bool front)[]
            {
                ("Wheel_FL", new Vector3(-0.85f, 0.45f, 1.25f), true),
                ("Wheel_FR", new Vector3(0.85f, 0.45f, 1.25f), true),
                ("Wheel_RL", new Vector3(-0.85f, 0.45f, -1.2f), false),
                ("Wheel_RR", new Vector3(0.85f, 0.45f, -1.2f), false),
            };

            var anchors = new Transform[wheelSetup.Length];
            var visuals = new Transform[wheelSetup.Length];
            for (int i = 0; i < wheelSetup.Length; i++)
            {
                var anchor = new GameObject(wheelSetup[i].name).transform;
                anchor.SetParent(root.transform, false);
                anchor.localPosition = wheelSetup[i].position;

                var visual = new GameObject("Visual").transform;
                visual.SetParent(anchor, false);
                visual.localPosition = Vector3.down * SuspensionRest;

                CreateVisual(PrimitiveType.Cylinder, "Mesh", visual, Vector3.zero, Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(WheelRadius * 2f, 0.15f, WheelRadius * 2f), m.carWheel);

                anchors[i] = anchor;
                visuals[i] = visual;
            }

            var car = root.AddComponent<CarController>();
            var so = new SerializedObject(car);
            var wheels = so.FindProperty("wheels");
            wheels.arraySize = wheelSetup.Length;
            for (int i = 0; i < wheelSetup.Length; i++)
            {
                var element = wheels.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("anchor").objectReferenceValue = anchors[i];
                element.FindPropertyRelative("visual").objectReferenceValue = visuals[i];
                element.FindPropertyRelative("steers").boolValue = wheelSetup[i].front;
                element.FindPropertyRelative("driven").boolValue = true;
            }
            so.FindProperty("wheelRadius").floatValue = WheelRadius;
            so.FindProperty("restLength").floatValue = SuspensionRest;
            // Wheels never stand on prop proxies a client drives through (NetworkProp.PropLayer).
            so.FindProperty("groundMask").intValue = ~(1 << NetworkProp.PropLayer);
            var tint = so.FindProperty("tintRenderers");
            tint.arraySize = 1;
            tint.GetArrayElementAtIndex(0).objectReferenceValue = body.GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();

            var fx = new SerializedObject(root.AddComponent<CarFx>());
            fx.FindProperty("glowMaterial").objectReferenceValue = m.fxGlow;
            fx.FindProperty("smokeMaterial").objectReferenceValue = m.fxSmoke;
            fx.FindProperty("skidMaterial").objectReferenceValue = m.fxSkid;
            fx.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        /// <summary>
        /// NetworkObject computes its GlobalObjectIdHash in OnValidate, which only produces a valid id once
        /// the asset exists on disk. Run it again on the saved prefab so clients can spawn it.
        /// </summary>
        static void RefreshNetworkObjectHash(NetworkObject networkObject)
        {
            typeof(NetworkObject)
                .GetMethod("OnValidate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.Invoke(networkObject, null);
            EditorUtility.SetDirty(networkObject);
            AssetDatabase.SaveAssetIfDirty(networkObject.gameObject);
            if (networkObject.PrefabIdHash == 0)
                Debug.LogError($"[CarParty] {networkObject.name} has no GlobalObjectIdHash; it cannot be network-spawned.");
        }

        // ================= Network =================

        static NetworkPrefabsList BuildNetworkPrefabList(GameObject carPrefab)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            if (!list)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, NetworkPrefabsPath);
            }
            if (!list.Contains(carPrefab)) list.Add(new NetworkPrefab { Prefab = carPrefab });
            EditorUtility.SetDirty(list);
            return list;
        }

        static GameObject BuildNetworkRoot(GameObject carPrefab, NetworkPrefabsList prefabList)
        {
            var root = new GameObject("NetworkRoot");
            root.AddComponent<SteamBootstrap>();
            var lobbies = root.AddComponent<SteamLobbyService>();
            var steamTransport = root.AddComponent<SteamNetworkingTransport>();
            var localTransport = root.AddComponent<UnityTransport>();

            var network = root.AddComponent<NetworkManager>();
            network.NetworkConfig ??= new NetworkConfig();
            network.NetworkConfig.NetworkTransport = steamTransport;
            network.NetworkConfig.PlayerPrefab = carPrefab;
            network.NetworkConfig.ConnectionApproval = true;
            network.NetworkConfig.TickRate = 50;
            network.NetworkConfig.Prefabs.NetworkPrefabsLists = new List<NetworkPrefabsList> { prefabList };

            var session = root.AddComponent<SessionManager>();
            var so = new SerializedObject(session);
            so.FindProperty("steamTransport").objectReferenceValue = steamTransport;
            so.FindProperty("localTransport").objectReferenceValue = localTransport;
            so.FindProperty("lobbies").objectReferenceValue = lobbies;
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, NetworkRootPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ================= Scene =================

        static void BuildSumoScene(Materials m, GameObject networkRoot)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            CreateBootstrap(networkRoot);

            var camera = Object.FindFirstObjectByType<Camera>();
            camera.fieldOfView = 45f;
            camera.farClipPlane = 500f;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 34f, -29f), Quaternion.Euler(50f, 0f, 0f));
            camera.gameObject.AddComponent<SharedCamera>();

            var light = Object.FindFirstObjectByType<Light>();
            light.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            light.shadows = LightShadows.Soft;

            // Arena: a round platform floating in the sky. Its top surface sits at y = 0.
            CreateSumoPlatform(m, Vector3.zero);
            var spawns = CreateSpawnRing("SpawnPoints", Vector3.zero, 10f);
            CreateGameSystems(spawns, System.Array.Empty<Transform>(), eliminationHeight: -3f);
            CreateUI(openMenuWithEscape: false);

            SaveWithNetworkIds(scene, ScenePath);
        }

        // ================= Shared scene pieces =================

        static void CreateBootstrap(GameObject networkRoot)
        {
            var bootstrap = new GameObject("NetworkBootstrap").AddComponent<NetworkBootstrapper>();
            var so = new SerializedObject(bootstrap);
            so.FindProperty("networkRootPrefab").objectReferenceValue = networkRoot;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Round sumo platform whose top surface is at <paramref name="top"/>.</summary>
        static Transform CreateSumoPlatform(Materials m, Vector3 top)
        {
            var arena = new GameObject("Arena").transform;
            arena.position = top;
            var platform = CreateVisual(PrimitiveType.Cylinder, "Platform", arena,
                new Vector3(0f, -0.5f, 0f), Quaternion.identity, new Vector3(36f, 0.5f, 36f), m.platform);
            platform.AddComponent<MeshCollider>().sharedMesh = platform.GetComponent<MeshFilter>().sharedMesh;
            CreateVisual(PrimitiveType.Cylinder, "CenterRing", arena,
                new Vector3(0f, 0.01f, 0f), Quaternion.identity, new Vector3(8f, 0.01f, 8f), m.platformRing);
            return arena;
        }

        /// <summary>Four spawns on a circle around <paramref name="center"/>, facing inwards.</summary>
        static Transform[] CreateSpawnRing(string name, Vector3 center, float radius)
        {
            var root = new GameObject(name).transform;
            var spawns = new Transform[4];
            for (int i = 0; i < spawns.Length; i++)
            {
                float angle = (45f + 90f * i) * Mathf.Deg2Rad;
                var offset = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
                var spawn = new GameObject($"Spawn_{i + 1}").transform;
                spawn.SetParent(root, false);
                spawn.SetPositionAndRotation(center + offset + Vector3.up * 0.6f,
                    Quaternion.LookRotation(-offset.normalized, Vector3.up));
                spawns[i] = spawn;
            }
            return spawns;
        }

        static void CreateGameSystems(Transform[] arenaSpawns, Transform[] lobbySpawns, float eliminationHeight)
        {
            var systems = new GameObject("GameSystems");
            systems.AddComponent<NetworkObject>();
            var mode = systems.AddComponent<SumoMode>();
            var gameManager = systems.AddComponent<GameManager>();

            var modeSo = new SerializedObject(mode);
            modeSo.FindProperty("eliminationHeight").floatValue = eliminationHeight;
            modeSo.ApplyModifiedPropertiesWithoutUndo();

            var gmSo = new SerializedObject(gameManager);
            gmSo.FindProperty("gameMode").objectReferenceValue = mode;
            AssignArray(gmSo.FindProperty("spawnPoints"), arenaSpawns);
            AssignArray(gmSo.FindProperty("lobbySpawnPoints"), lobbySpawns);
            gmSo.ApplyModifiedPropertiesWithoutUndo();
        }

        static void AssignArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        static void CreateUI(bool openMenuWithEscape)
        {
            var ui = new GameObject("UI");
            var menu = ui.AddComponent<MenuUI>();
            ui.AddComponent<GameHud>();
            ui.AddComponent<MatchAudio>();
            var so = new SerializedObject(menu);
            so.FindProperty("openMenuWithEscape").boolValue = openMenuWithEscape;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// In-scene NetworkObjects get their GlobalObjectIdHash in OnValidate, which needs the saved
        /// scene asset; reopening runs it, then save again to persist the hashes.
        /// </summary>
        static void SaveWithNetworkIds(UnityEngine.SceneManagement.Scene scene, string path)
        {
            EditorSceneManager.SaveScene(scene, path);
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static GameObject CreateVisual(PrimitiveType type, string name, Transform parent,
            Vector3 localPosition, Quaternion localRotation, Vector3 localScale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }
    }
}

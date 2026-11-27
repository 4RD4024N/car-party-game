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
        const string InputPath = Root + "/Resources/Input/CarControls.inputactions";
        const string CarPrefabPath = Root + "/Prefabs/Cars/Car.prefab";
        const string NetworkRootPath = Root + "/Prefabs/Network/NetworkRoot.prefab";
        const string NetworkPrefabsPath = Root + "/Prefabs/Network/NetworkPrefabs.asset";
        const string ScenePath = Root + "/Scenes/Arenas/SumoArena.unity";
        const string PhysicsMaterialPath = Root + "/Materials/CarBody.physicMaterial";

        const float WheelRadius = 0.35f;
        const float SuspensionRest = 0.45f;

        struct Materials
        {
            public Material platform, platformRing;
            public CarModelLibrary cars;
            public Material fxGlow, fxSmoke, fxSkid;
        }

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
            cars = BuildCarModelLibrary(),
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
            var root = CreateCarObject("Car", m, model: 0, Color.white);

            var input = root.AddComponent<CarInput>();
            AssignInputActions(input);
            input.enabled = false; // NetworkPlayer enables it for the owner only.

            // Networking: the owner simulates its car, NetworkTransform replicates it (owner authority).
            // NetworkRigidbody moves proxies through the Rigidbody so their pushes carry velocity;
            // CarController decides kinematic state itself.
            root.AddComponent<NetworkObject>();
            var networkTransform = root.AddComponent<CarNetworkTransform>();
            networkTransform.SyncScaleX = networkTransform.SyncScaleY = networkTransform.SyncScaleZ = false;
            networkTransform.Interpolate = true;
            // A lost position update is replaced by the next instead of holding up the ones behind it.
            networkTransform.UseUnreliableDeltas = true;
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

        static readonly (string name, Vector3 position, bool front)[] WheelSetup =
        {
            ("Wheel_FL", new Vector3(-0.85f, 0.45f, 1.25f), true),
            ("Wheel_FR", new Vector3(0.85f, 0.45f, 1.25f), true),
            ("Wheel_RL", new Vector3(-0.85f, 0.45f, -1.2f), false),
            ("Wheel_RR", new Vector3(0.85f, 0.45f, -1.2f), false),
        };

        /// <summary>Physics body, CarController, a Kenney body (<see cref="CarVisuals"/>) and effects; no input or networking.</summary>
        static GameObject CreateCarObject(string name, Materials m, int model, Color color)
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

            var anchors = new Transform[WheelSetup.Length];
            for (int i = 0; i < WheelSetup.Length; i++)
            {
                anchors[i] = new GameObject(WheelSetup[i].name).transform;
                anchors[i].SetParent(root.transform, false);
                anchors[i].localPosition = WheelSetup[i].position;
            }

            var car = root.AddComponent<CarController>();
            var so = new SerializedObject(car);
            so.FindProperty("drivingVersion").enumValueIndex = (int)DrivingVersion.V2;
            var wheels = so.FindProperty("wheels");
            wheels.arraySize = WheelSetup.Length;
            for (int i = 0; i < WheelSetup.Length; i++)
            {
                var element = wheels.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("anchor").objectReferenceValue = anchors[i];
                element.FindPropertyRelative("steers").boolValue = WheelSetup[i].front;
                element.FindPropertyRelative("driven").boolValue = true;
            }
            so.FindProperty("wheelRadius").floatValue = WheelRadius;
            so.FindProperty("restLength").floatValue = SuspensionRest;
            // Wheels never stand on prop proxies a client drives through (NetworkProp.PropLayer).
            so.FindProperty("groundMask").intValue = ~(1 << NetworkProp.PropLayer);
            so.ApplyModifiedPropertiesWithoutUndo();

            // Bake the body now so prefabs and scenes show it; CarVisuals swaps and paints it at runtime.
            var visuals = root.AddComponent<CarVisuals>();
            var visualsSo = new SerializedObject(visuals);
            visualsSo.FindProperty("library").objectReferenceValue = m.cars;
            visualsSo.FindProperty("model").intValue = model;
            visualsSo.FindProperty("color").colorValue = color;
            visualsSo.ApplyModifiedPropertiesWithoutUndo();
            visuals.Build();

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
            var arena = CreateSumoPlatform(m, Vector3.zero);
            var spawns = CreateSpawnRing("SpawnPoints", Vector3.zero, 10f);
            var systems = NewGameSystems();
            FinishGameSystems(systems, System.Array.Empty<Transform>(),
                AddMode<SumoMode>(systems, spawns, ("eliminationHeight", -3f)),
                AddMode<KingOfTheHillMode>(systems, spawns, ("hill", arena), ("fallHeight", -3f)));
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

        static void AssignArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        const string UiPath = Root + "/UI";

        static void CreateUI(bool openMenuWithEscape)
        {
            var ui = new GameObject("UI");
            var document = ui.AddComponent<UnityEngine.UIElements.UIDocument>();
            document.panelSettings = GetPanelSettings();
            var gameUI = ui.AddComponent<GameUI>();
            ui.AddComponent<MatchAudio>();
            var so = new SerializedObject(gameUI);
            so.FindProperty("openMenuWithEscape").boolValue = openMenuWithEscape;
            so.FindProperty("styleSheet").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.StyleSheet>(UiPath + "/CarParty.uss");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>1920x1080 reference, scaled with the screen height, default runtime theme.</summary>
        static UnityEngine.UIElements.PanelSettings GetPanelSettings()
        {
            const string path = UiPath + "/CarPartyPanel.asset";
            var settings = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(path);
            if (!settings)
            {
                settings = ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>();
                AssetDatabase.CreateAsset(settings, path);
            }
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.ThemeStyleSheet>(UiPath + "/CarPartyTheme.tss");
            settings.scaleMode = UnityEngine.UIElements.PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = UnityEngine.UIElements.PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 1f;
            EditorUtility.SetDirty(settings);
            return settings;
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

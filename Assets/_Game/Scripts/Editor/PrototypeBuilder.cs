using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Players;
using CarParty.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Generates the prototype car prefab and the Sumo arena scene.
    /// Re-running overwrites them, so tweak values here rather than by hand while prototyping.
    /// </summary>
    public static class PrototypeBuilder
    {
        const string Root = "Assets/_Game";
        const string InputPath = Root + "/Input/CarControls.inputactions";
        const string CarPrefabPath = Root + "/Prefabs/Cars/Car.prefab";
        const string ScenePath = Root + "/Scenes/Arenas/SumoArena.unity";
        const string PhysicsMaterialPath = Root + "/Materials/CarBody.physicMaterial";

        const float WheelRadius = 0.35f;
        const float SuspensionRest = 0.45f;

        struct Materials
        {
            public Material carBody, carCabin, carWheel, platform, platformRing;
        }

        [MenuItem("Car Party/Build Prototype (Car + Sumo Arena)")]
        public static void BuildAll()
        {
            var materials = CreateMaterials();
            var carPrefab = BuildCarPrefab(materials);
            BuildSumoScene(materials, carPrefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[CarParty] Prototype built: " + CarPrefabPath + ", " + ScenePath);
        }

        static Materials CreateMaterials() => new()
        {
            carBody = CreateMaterial("CarBody", Color.white, 0.65f),
            carCabin = CreateMaterial("CarCabin", new Color(0.12f, 0.15f, 0.2f), 0.85f),
            carWheel = CreateMaterial("CarWheel", new Color(0.08f, 0.08f, 0.08f), 0.2f),
            platform = CreateMaterial("Platform", new Color(0.86f, 0.83f, 0.76f), 0.3f),
            platformRing = CreateMaterial("PlatformRing", new Color(1f, 0.55f, 0.2f), 0.3f),
        };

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

        static GameObject BuildCarPrefab(Materials m)
        {
            var root = new GameObject("Car");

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
                new Vector3(0f, 0.65f, 0f), Quaternion.identity, new Vector3(1.8f, 0.6f, 3.6f), m.carBody);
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
            var tint = so.FindProperty("tintRenderers");
            tint.arraySize = 1;
            tint.GetArrayElementAtIndex(0).objectReferenceValue = body.GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();

            var playerInput = root.AddComponent<PlayerInput>();
            playerInput.actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            playerInput.defaultActionMap = "Car";
            playerInput.neverAutoSwitchControlSchemes = true;
            playerInput.notificationBehavior = PlayerNotifications.InvokeCSharpEvents;

            root.AddComponent<CarInput>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, CarPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void BuildSumoScene(Materials m, GameObject carPrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var camera = Object.FindFirstObjectByType<Camera>();
            camera.fieldOfView = 45f;
            camera.farClipPlane = 500f;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 34f, -29f), Quaternion.Euler(50f, 0f, 0f));
            camera.gameObject.AddComponent<SharedCamera>();

            var light = Object.FindFirstObjectByType<Light>();
            light.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            light.shadows = LightShadows.Soft;

            // Arena: a round platform floating in the sky. Its top surface sits at y = 0.
            var arena = new GameObject("Arena").transform;
            var platform = CreateVisual(PrimitiveType.Cylinder, "Platform", arena,
                new Vector3(0f, -0.5f, 0f), Quaternion.identity, new Vector3(36f, 0.5f, 36f), m.platform);
            platform.AddComponent<MeshCollider>().sharedMesh = platform.GetComponent<MeshFilter>().sharedMesh;
            CreateVisual(PrimitiveType.Cylinder, "CenterRing", arena,
                new Vector3(0f, 0.01f, 0f), Quaternion.identity, new Vector3(8f, 0.01f, 8f), m.platformRing);

            var spawnRoot = new GameObject("SpawnPoints").transform;
            var spawns = new Transform[4];
            for (int i = 0; i < spawns.Length; i++)
            {
                float angle = (45f + 90f * i) * Mathf.Deg2Rad;
                var position = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 10f;
                var spawn = new GameObject($"Spawn_{i + 1}").transform;
                spawn.SetParent(spawnRoot, false);
                spawn.SetPositionAndRotation(position + Vector3.up * 0.6f,
                    Quaternion.LookRotation(-position.normalized, Vector3.up));
                spawns[i] = spawn;
            }

            var systems = new GameObject("GameSystems");
            var joinManager = systems.AddComponent<PlayerJoinManager>();
            var mode = systems.AddComponent<SumoMode>();
            var gameManager = systems.AddComponent<GameManager>();
            systems.AddComponent<DebugHud>();

            var joinSo = new SerializedObject(joinManager);
            joinSo.FindProperty("carPrefab").objectReferenceValue = carPrefab;
            joinSo.ApplyModifiedPropertiesWithoutUndo();

            var gmSo = new SerializedObject(gameManager);
            gmSo.FindProperty("joinManager").objectReferenceValue = joinManager;
            gmSo.FindProperty("gameMode").objectReferenceValue = mode;
            var spawnProp = gmSo.FindProperty("spawnPoints");
            spawnProp.arraySize = spawns.Length;
            for (int i = 0; i < spawns.Length; i++)
                spawnProp.GetArrayElementAtIndex(i).objectReferenceValue = spawns[i];
            gmSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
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

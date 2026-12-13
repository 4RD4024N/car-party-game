using System;
using System.IO;
using CarParty.Cars;
using CarParty.Dev;
using CarParty.Impact;
using CarParty.Surfaces;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace CarParty.TrackGen.Game.EditorTools
{
    /// <summary>
    /// The drive lab: the network demo's circuit without its rooms, modes and menu, the paddock inside it laid out for trying
    /// a car (tight circle, slalom, loose ground, ramp, wall, a car to hit), and <see cref="DriveLab"/>'s panel over it.
    /// </summary>
    public static class DriveLabBuilder
    {
        const string Menu = "Car Party/Drive Lab/";
        const string DemoPath = "Assets/_Game/Scenes/Dev/NetDemo.unity";
        const string ScenePath = "Assets/_Game/Scenes/Dev/DriveLab.unity";
        const string PanelPath = "Assets/_Game/UI/CarPartyPanel.asset";

        [MenuItem(Menu + "1. Open Drive Lab", priority = 52)]
        static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
            else BuildScene();
        }

        [MenuItem(Menu + "2. Build And Run (this computer)", priority = 53)]
        static void BuildAndRun() => Build(NetDemoBuilder.ThisComputer, run: true);

        [MenuItem(Menu + "Build Windows", priority = 64)]
        static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, run: false);

        [MenuItem(Menu + "Build Mac", priority = 65)]
        static void BuildMac() => Build(BuildTarget.StandaloneOSX, run: false);

        [MenuItem(Menu + "Rebuild Drive Lab Scene", priority = 76)]
        static void Rebuild()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildScene();
        }

        /// <summary>A build of the lab alone, in Builds/DriveLab.</summary>
        public static BuildResult Build(BuildTarget target, bool run)
        {
            if (!File.Exists(ScenePath)) BuildScene();
            string file = target == BuildTarget.StandaloneOSX ? "Mac/CarPartyDriveLab.app" : "Windows/CarPartyDriveLab.exe";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/DriveLab/" + file,
                target = target,
                options = BuildOptions.CompressWithLz4 | (run ? BuildOptions.AutoRunPlayer : BuildOptions.ShowBuiltPlayer),
            });
            Debug.Log($"[DriveLab] Build {report.summary.result}: {report.summary.outputPath}");
            return report.summary.result;
        }

        public static void BuildScene()
        {
            if (!File.Exists(DemoPath)) NetDemoBuilder.BuildScene();
            AssetDatabase.DeleteAsset(ScenePath);
            if (!AssetDatabase.CopyAsset(DemoPath, ScenePath)) throw new InvalidOperationException("Could not copy " + DemoPath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            foreach (string name in new[] { "GameSystems", "NetworkBootstrap", "UI" }) Remove(GameObject.Find(name));
            var park = GameObject.Find("NetDemo").transform;
            park.name = "DriveLabPark";
            var infield = park.Find("Infield");
            foreach (string name in new[] { "SumoRing", "Props", "SpawnPoints" })
            {
                var old = infield.Find(name);
                if (old) Remove(old.gameObject);
            }

            var course = new GameObject("Course").transform;
            course.SetParent(infield, false);
            BuildCourse(course);

            var player = GameObject.Find("Player");
            var parked = Object.Instantiate(player, course);
            parked.name = "ParkedCar";
            foreach (var type in new[] { typeof(LocalCarDriver), typeof(CarInput), typeof(Networking.OfflineOnly), typeof(Audio.CarAudio) })
                if (parked.TryGetComponent(type, out var part)) Object.DestroyImmediate(part);
            parked.transform.localPosition = new Vector3(44f, 0.5f, 66f);
            parked.transform.localRotation = Quaternion.identity;

            var lab = new GameObject("DriveLab");
            var document = lab.AddComponent<UIDocument>();
            document.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            var so = new SerializedObject(lab.AddComponent<DriveLab>());
            so.FindProperty("driver").objectReferenceValue = player.GetComponent<LocalCarDriver>();
            Spots(so.FindProperty("spots"), course,
                ("Kalkış", new Vector3(-104f, 0.5f, 0f), 90f, 0f),
                ("Dar daire", new Vector3(-8f, 0.5f, 46f), 0f, 0f),
                ("90'la viraj", new Vector3(40f, 0.5f, 0f), 90f, 25f),
                ("Slalom", new Vector3(-54f, 0.5f, 95f), 90f, 10f),
                ("Toprak-çakıl", new Vector3(-43f, 0.5f, 10f), 0f, 8f),
                ("Rampa", new Vector3(-28f, 0.5f, 82f), 90f, 12f),
                ("Duvar", new Vector3(16f, 0.5f, 24f), 90f, 14f),
                ("Arabaya çarp", new Vector3(12f, 0.5f, 66f), 90f, 12f));
            so.ApplyModifiedPropertiesWithoutUndo();

            var start = course.Find("Spot_1");
            player.transform.SetPositionAndRotation(start.position, start.rotation);
            GameObject.Find("Main Camera").transform.position = start.position - start.forward * 9f + Vector3.up * 4f;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[DriveLab] Built " + ScenePath);
        }

        static void Remove(GameObject go)
        {
            if (go) Object.DestroyImmediate(go);
        }

        static void Spots(SerializedProperty list, Transform parent, params (string name, Vector3 at, float yaw, float speed)[] spots)
        {
            list.arraySize = spots.Length;
            for (int i = 0; i < spots.Length; i++)
            {
                var at = new GameObject($"Spot_{i + 1}").transform;
                at.SetParent(parent, false);
                at.SetLocalPositionAndRotation(spots[i].at, Quaternion.Euler(0f, spots[i].yaw, 0f));
                var item = list.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("name").stringValue = spots[i].name;
                item.FindPropertyRelative("at").objectReferenceValue = at;
                item.FindPropertyRelative("speed").floatValue = spots[i].speed;
            }
        }

        // the paddock: x -58..58, z 7.5..104.5, the circuit round it
        static void BuildCourse(Transform parent)
        {
            // a slow bend held: round the cones and back
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                NetDemoBuilder.Place(parent, "TrafficCone", new Vector3(4f + Mathf.Sin(a) * 9f, 0f, 46f + Mathf.Cos(a) * 9f), 0f, loose: true);
            }
            for (int i = 0; i < 8; i++) NetDemoBuilder.Place(parent, "TrafficCone", new Vector3(-38f + i * 12f, 0f, 95f), 0f, loose: true);

            // loose ground in three lanes, level with the paddock
            Strip(parent, "Dirt", -52f);
            Strip(parent, "Gravel", -43f);
            Strip(parent, "Grass", -34f);

            var ramp = Block(parent, "Ramp", new Vector3(0f, 0.35f, 82f), new Vector3(9f, 0.4f, 7f), NetDemoBuilder.Paint("Yellow"), "Asphalt");
            ramp.transform.localRotation = Quaternion.Euler(0f, 0f, 9f);
            var wall = Block(parent, "Wall", new Vector3(54f, 1f, 24f), new Vector3(1.2f, 2f, 20f), NetDemoBuilder.Lobby("LobbyGround_Concrete"), "Concrete");
            ImpactSurfaceTag.Set(wall, ImpactSurface.Concrete);
        }

        static void Strip(Transform parent, string ground, float x) =>
            Block(parent, ground, new Vector3(x, -0.115f, 44f), new Vector3(8f, 0.25f, 56f), NetDemoBuilder.Lobby("LobbyGround_" + ground), ground);

        static GameObject Block(Transform parent, string name, Vector3 at, Vector3 size, Material material, string ground)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.isStatic = true;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            var surface = DriveSurfaceRegistry.Instance ? DriveSurfaceRegistry.Instance.Find(ground) : null;
            if (surface) DriveSurfaceTag.Set(go, surface);
            else Debug.LogWarning("[DriveLab] No drive surface " + ground);
            return go;
        }
    }
}

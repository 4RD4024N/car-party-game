using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Impact;
using CarParty.Networking;
using CarParty.Surfaces;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CarParty.TrackGen.Game.EditorTools
{
    /// <summary>
    /// One scene to try the cars over the network in, and a build of only that scene: the Playground's own systems (menu,
    /// rooms, cars) with a small circuit and a sumo ring inside it. Everyone drives freely in the room; the one mode left
    /// (Derby) needs no map scene of its own.
    /// </summary>
    public static class NetDemoBuilder
    {
        const string Menu = "Car Party/Network Demo/";
        const string PlaygroundPath = "Assets/_Game/Scenes/Playground.unity";
        const string ScenePath = "Assets/_Game/Scenes/Dev/" + SessionManager.DemoScene + ".unity";
        const string MeshesPath = "Assets/_Game/Scenes/Dev/NetDemo_Meshes.asset";
        const string DefinitionPath = "Assets/_Game/TrackGen/Tracks/NetDemo_Track.asset";
        const string MeadowBiomePath = "Assets/_Game/TrackGen/Biomes/Biome_Meadow.asset";
        const string TrackMaterials = "Assets/_Game/TrackGen/Materials/";
        const string LobbyArt = "Assets/_Game/Art/Lobby/";
        const string Props = "Assets/_Game/Art/Drift/Prefabs/Individual/";

        // where the room's park stands in the game, clear of the modes' arenas
        static readonly Vector3 Origin = new(0f, 0f, -600f);
        const float HalfWidth = 7.5f;
        const float PitGap = 58f;           // m either side of the start line with no barrier: the way to the ring
        static readonly Vector3 Ring = new(0f, 0f, 66f);
        const float RingRadius = 22f, RingHeight = 2f;
        const float RampWidth = 12f, RampLength = 15f;

        [MenuItem(Menu + "1. Open Demo Scene", priority = 50)]
        static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
            else BuildScene();
        }

        [MenuItem(Menu + "2. Build And Run (this computer)", priority = 51)]
        static void BuildAndRun() => Build(ThisComputer, run: true);

        [MenuItem(Menu + "Build Windows", priority = 62)]
        static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, run: false);

        [MenuItem(Menu + "Build Mac", priority = 63)]
        static void BuildMac() => Build(BuildTarget.StandaloneOSX, run: false);

        [MenuItem(Menu + "Rebuild Demo Scene", priority = 74)]
        static void Rebuild()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildScene();
        }

        internal static BuildTarget ThisComputer => Application.platform == RuntimePlatform.WindowsEditor
            ? BuildTarget.StandaloneWindows64 : BuildTarget.StandaloneOSX;

        /// <summary>A development build of the demo scene alone (F3's network overlay needs one), in Builds/NetDemo.</summary>
        public static BuildResult Build(BuildTarget target, bool run)
        {
            if (!File.Exists(ScenePath)) BuildScene();
            string file = target == BuildTarget.StandaloneOSX ? "Mac/CarPartyNetDemo.app" : "Windows/CarPartyNetDemo.exe";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/NetDemo/" + file,
                target = target,
                options = BuildOptions.Development | BuildOptions.CompressWithLz4 | (run ? BuildOptions.AutoRunPlayer : BuildOptions.ShowBuiltPlayer),
            });
            Debug.Log($"[NetDemo] Build {report.summary.result} in {report.summary.totalTime.TotalMinutes:0.0} min, " +
                      $"{report.summary.totalSize / 1048576f:0} MB: {report.summary.outputPath}");
            return report.summary.result;
        }

        public static string BuildScene()
        {
            AssetDatabase.DeleteAsset(ScenePath);
            if (!AssetDatabase.CopyAsset(PlaygroundPath, ScenePath)) throw new InvalidOperationException("Could not copy " + PlaygroundPath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var root = new GameObject("NetDemo").transform;
            root.position = Origin;
            var definition = Definition();
            var generator = root.gameObject.AddComponent<TrackGenerator>();
            generator.Definition = definition;
            generator.BuildOnLoad = true; // as the game's race maps: the scene keeps the generator, the track is built as it loads
            root.gameObject.AddComponent<TrackDriveSurfaces>();
            generator.SetBandMaterial(BandType.Asphalt, AssetDatabase.LoadAssetAtPath<Material>(TrackMaterials + "M_TrackGen_Asphalt.mat"));
            TrackGenMenu.FillMissingMaterials(generator);
            float lap = generator.Analyse().length;
            definition.barriers.gaps = new List<BarrierGap> { new() { right = false, startDistance = lap - PitGap, endDistance = PitGap } };
            EditorUtility.SetDirty(definition);

            AssetDatabase.DeleteAsset(MeshesPath);
            var infield = new GameObject("Infield").transform;
            infield.SetParent(root, false);
            BuildGround(infield);
            BuildRing(infield);
            BuildProps(infield);
            var spawns = BuildSpawns(infield);
            ConfigureGame(spawns);

            AssetDatabase.SaveAssets();
            var result = generator.Generate();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            string report = $"[NetDemo] {ScenePath}: lap {result.length:0} m" + string.Concat(result.issues.Select(i => $"\n  {i.severity}: {i.message}"));
            Debug.Log(report);
            return report;
        }

        // the start straight, two sweepers, and a chicane on the far side; counter-clockwise, the ring on the left
        static TrackDefinition Definition()
        {
            var definition = AssetDatabase.LoadAssetAtPath<TrackDefinition>(DefinitionPath);
            if (!definition)
            {
                definition = ScriptableObject.CreateInstance<TrackDefinition>();
                AssetDatabase.CreateAsset(definition, DefinitionPath);
            }
            // the chicane's three arcs swing out and back onto the same line: out by as much as they come back
            const float chicaneRadius = 32f, chicaneTurn = 40f;
            float chicane = 4f * chicaneRadius * Mathf.Sin(chicaneTurn * Mathf.Deg2Rad);
            const float straight = 220f, side = 50f, corner = 42f;
            definition.closed = true;
            definition.controlPoints = new TrackSketch(Vector3.zero, heading: 90f, halfWidth: HalfWidth)
                .Straight(straight * 0.5f)
                .Arc(corner, -90f).Straight(side).Arc(corner, -90f)
                .Straight((straight - chicane) * 0.5f)
                .Arc(chicaneRadius, chicaneTurn).Arc(chicaneRadius, -2f * chicaneTurn).Arc(chicaneRadius, chicaneTurn)
                .Straight((straight - chicane) * 0.5f)
                .Arc(corner, -90f).Straight(side).Arc(corner, -90f)
                .Straight(straight * 0.5f)
                .Build(closed: true);

            definition.bands = new TrackBandSettings { grassWidth = 2.5f, runoffMin = 5f, runoffMax = 12f };
            definition.barriers = new TrackBarrierSettings { concreteAroundStart = 90f };
            definition.terrain = new TrackTerrainSettings
            {
                margin = 160f,
                seed = 7,
                amplitude = 10f,
                heightOffset = 4f,
                flatZones = new List<TerrainFlatZone>
                {
                    new() { center = new Vector2(0f, 58f), size = new Vector2(130f, 101f), height = 0f, blend = 8f, sink = 0.08f },
                },
            };
            definition.trackside = new TracksideSettings { startGrandstandLength = 60f, cornerGrandstandLength = 30f };
            definition.debris = new TrackDebrisSettings { intensity = 0.6f };
            definition.biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(MeadowBiomePath);
            EditorUtility.SetDirty(definition);
            return definition;
        }

        static void BuildGround(Transform parent)
        {
            // level with the road's edge, as the park's paddock
            var pad = Piece(parent, "Apron", new Vector3(0f, 0f, 56f), Quad(116f, 2f * (56f - HalfWidth)), Lobby("LobbyGround_Concrete"), "Asphalt");
            var box = pad.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -0.125f, 0f);
            box.size = new Vector3(116f, 0.25f, 2f * (56f - HalfWidth));
        }

        // a raised ring: pushed off the edge a car drops to the ground and drives back up either ramp
        static void BuildRing(Transform parent)
        {
            var ring = new GameObject("SumoRing").transform;
            ring.SetParent(parent, false);
            ring.localPosition = Ring;
            var top = Piece(ring, "Top", Vector3.up * RingHeight, Disc(0f, RingRadius), Lobby("LobbyGround_AsphaltWorn"), "Asphalt");
            var wall = Piece(ring, "Wall", Vector3.zero, Wall(RingRadius, RingHeight), Lobby("LobbyGround_Concrete"), "Concrete");
            foreach (var piece in new[] { top, wall })
            {
                piece.AddComponent<MeshCollider>().sharedMesh = piece.GetComponent<MeshFilter>().sharedMesh;
                ImpactSurfaceTag.Set(piece, ImpactSurface.Concrete);
            }
            // the line: cars outside the white are nearly off
            Piece(ring, "EdgeRed", Vector3.up * (RingHeight + 0.015f), Disc(RingRadius - 0.9f, RingRadius - 0.05f), Paint("Red"), null);
            Piece(ring, "EdgeWhite", Vector3.up * (RingHeight + 0.015f), Disc(RingRadius - 1.5f, RingRadius - 0.9f), Paint("White"), null);
            foreach (float z in new[] { -2.5f, 2.5f })
                Piece(ring, "StartLine", new Vector3(0f, RingHeight + 0.015f, z), Quad(6f, 0.35f), Paint("White"), null);

            foreach (float yaw in new[] { 0f, 180f })
            {
                var ramp = Piece(ring, "Ramp", Vector3.zero, Ramp(), Lobby("LobbyGround_Concrete"), "Asphalt");
                ramp.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                ramp.AddComponent<MeshCollider>().sharedMesh = ramp.GetComponent<MeshFilter>().sharedMesh;
                foreach (float x in new[] { -RampWidth * 0.5f + 0.25f, RampWidth * 0.5f - 0.25f })
                {
                    var line = Piece(ramp.transform, "RampLine", Vector3.zero, RampStrip(x, 0.3f), Paint("Yellow"), null);
                    line.transform.localRotation = Quaternion.identity;
                }
            }
        }

        static void BuildProps(Transform parent)
        {
            var props = new GameObject("Props").transform;
            props.SetParent(parent, false);
            // a slalom on the apron's west side: cones fly (LightProp)
            for (int i = 0; i < 7; i++) Place(props, "TrafficCone", new Vector3(-42f, 0f, 28f + i * 10f), 0f, loose: true);
            // something to push a car against on the east side
            for (int i = 0; i < 5; i++) Place(props, "TireBarrier", new Vector3(48f, 0f, 40f + i * 12f), 90f, loose: false);
            for (int i = 0; i < 4; i++)
            {
                float angle = (45f + i * 90f) * Mathf.Deg2Rad;
                Place(props, "FlagBanner", Ring + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (RingRadius + 4f), 45f + i * 90f, loose: false);
            }
        }

        internal static void Place(Transform parent, string prefabName, Vector3 at, float yaw, bool loose)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Props + prefabName + ".prefab");
            if (!prefab)
            {
                Debug.LogWarning("[NetDemo] No prefab " + prefabName);
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (!loose) return;
            if (!go.TryGetComponent(out Rigidbody body)) body = go.AddComponent<Rigidbody>();
            body.mass = 4f;
            TrackLooseProp.MakeSwept(body);
            if (!go.TryGetComponent(out TrackLooseProp prop)) prop = go.AddComponent<TrackLooseProp>();
            prop.SetHome(at, go.transform.localRotation);
            ImpactSurfaceTag.Set(go, ImpactSurface.Plastic);
            if (!go.GetComponent<LightProp>()) go.AddComponent<LightProp>();
        }

        // two rows of four side by side at the foot of the ring's ramp, the track right behind them
        static Transform[] BuildSpawns(Transform parent)
        {
            var group = new GameObject("SpawnPoints").transform;
            group.SetParent(parent, false);
            return Enumerable.Range(0, 8).Select(i =>
            {
                var spawn = new GameObject($"Spawn_{i + 1}").transform;
                spawn.SetParent(group, false);
                spawn.localPosition = new Vector3(-9f + i % 4 * 6f, 0.5f, i < 4 ? 20f : 13f);
                return spawn;
            }).ToArray();
        }

        static void ConfigureGame(Transform[] spawns)
        {
            var systems = GameObject.Find("GameSystems");
            var manager = new SerializedObject(systems.GetComponent("GameManager"));
            manager.FindProperty("lobbyScene").stringValue = string.Empty; // the room is this scene
            var points = manager.FindProperty("lobbySpawnPoints");
            points.arraySize = spawns.Length;
            for (int i = 0; i < spawns.Length; i++) points.GetArrayElementAtIndex(i).objectReferenceValue = spawns[i];
            // the other modes' map scenes are not in this build; Derby builds its arena itself
            var modes = manager.FindProperty("modes");
            modes.arraySize = 1;
            modes.GetArrayElementAtIndex(0).objectReferenceValue = systems.GetComponent("DerbyMode");
            manager.ApplyModifiedPropertiesWithoutUndo();

            // the menu's car stands here too
            var car = GameObject.Find("Player").transform;
            car.SetPositionAndRotation(spawns[1].position, spawns[1].rotation);
            var camera = GameObject.Find("Main Camera").transform;
            camera.position = car.position + new Vector3(0f, 4f, -9f);
        }

        internal static Material Lobby(string name) => AssetDatabase.LoadAssetAtPath<Material>(LobbyArt + name + ".mat");
        internal static Material Paint(string colour) => AssetDatabase.LoadAssetAtPath<Material>(TrackMaterials + "M_LobbyPaint_" + colour + ".mat");

        static GameObject Piece(Transform parent, string name, Vector3 at, Mesh mesh, Material material, string ground)
        {
            mesh.name = name;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (File.Exists(MeshesPath)) AssetDatabase.AddObjectToAsset(mesh, MeshesPath);
            else AssetDatabase.CreateAsset(mesh, MeshesPath);

            var go = new GameObject(name) { isStatic = true };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!material) Debug.LogWarning("[NetDemo] No material for " + name);
            if (ground == null) renderer.shadowCastingMode = ShadowCastingMode.Off;
            else
            {
                var surface = DriveSurfaceRegistry.Instance ? DriveSurfaceRegistry.Instance.Find(ground) : null;
                if (surface) DriveSurfaceTag.Set(go, surface);
            }
            return go;
        }

        // UVs in metres throughout: the materials scale them
        static Mesh Quad(float width, float depth)
        {
            float x = width * 0.5f, z = depth * 0.5f;
            return new Mesh
            {
                vertices = new[] { new Vector3(-x, 0f, -z), new Vector3(-x, 0f, z), new Vector3(x, 0f, z), new Vector3(x, 0f, -z) },
                uv = new[] { Vector2.zero, new Vector2(0f, depth), new Vector2(width, depth), new Vector2(width, 0f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
        }

        const int Sides = 96;

        static Vector3 OnCircle(int i, float radius)
        {
            float angle = i * 2f * Mathf.PI / Sides;
            return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
        }

        static Mesh Disc(float inner, float outer)
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i <= Sides; i++)
            {
                points.Add(OnCircle(i, inner));
                points.Add(OnCircle(i, outer));
                if (i == Sides) break;
                int k = i * 2;
                if (inner > 0f) triangles.AddRange(new[] { k, k + 1, k + 2 });
                triangles.AddRange(new[] { k + 2, k + 1, k + 3 });
            }
            return new Mesh
            {
                vertices = points.ToArray(),
                uv = points.Select(p => new Vector2(p.x, p.z)).ToArray(),
                triangles = triangles.ToArray(),
            };
        }

        static Mesh Wall(float radius, float height)
        {
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            for (int i = 0; i <= Sides; i++)
            {
                float along = i * 2f * Mathf.PI * radius / Sides;
                points.Add(OnCircle(i, radius));
                points.Add(OnCircle(i, radius) + Vector3.up * height);
                uv.Add(new Vector2(along, 0f));
                uv.Add(new Vector2(along, height));
                if (i == Sides) break;
                int k = i * 2;
                triangles.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
            }
            return new Mesh { vertices = points.ToArray(), uv = uv.ToArray(), triangles = triangles.ToArray() };
        }

        // towards -z from the ring's edge; its top reaches in under the ring's round edge so no notch is left between them
        static Mesh Ramp()
        {
            float x = RampWidth * 0.5f;
            float edge = -Mathf.Sqrt(RingRadius * RingRadius - x * x), foot = -RingRadius - RampLength;
            float h = RingHeight;
            float rim = -RingRadius;
            var points = new[]
            {
                // slope, then the flat bit between the straight rim and the round edge
                new Vector3(-x, 0f, foot), new Vector3(-x, h, rim), new Vector3(x, h, rim), new Vector3(x, 0f, foot),
                new Vector3(-x, h - 0.004f, rim), new Vector3(-x, h - 0.004f, edge), new Vector3(x, h - 0.004f, edge), new Vector3(x, h - 0.004f, rim),
                // sides
                new Vector3(-x, 0f, foot), new Vector3(-x, 0f, edge), new Vector3(-x, h, edge), new Vector3(-x, h, rim),
                new Vector3(x, 0f, foot), new Vector3(x, 0f, edge), new Vector3(x, h, edge), new Vector3(x, h, rim),
            };
            return new Mesh
            {
                vertices = points,
                uv = points.Select((p, i) => i < 8 ? new Vector2(p.x, p.z) : new Vector2(p.z, p.y)).ToArray(),
                triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7, 8, 9, 10, 8, 10, 11, 12, 14, 13, 12, 15, 14 },
            };
        }

        static Mesh RampStrip(float x, float width)
        {
            float foot = -RingRadius - RampLength, rim = -RingRadius, w = width * 0.5f;
            const float lift = 0.015f;
            return new Mesh
            {
                vertices = new[]
                {
                    new Vector3(x - w, lift, foot), new Vector3(x - w, RingHeight + lift, rim),
                    new Vector3(x + w, RingHeight + lift, rim), new Vector3(x + w, lift, foot),
                },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
        }
    }
}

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
    /// <summary>The five football maps. Each is one model on the shared pitch (ArtSource/Arenas/_build/football_shell.py, same size everywhere) and a theme's light, sky and life over it.</summary>
    public static partial class PrototypeBuilder
    {
        const int FootballMapsVersion = 5;
        const string FootballStampPrefix = "FootballMap ";
        // FootballMode's serialized goal line, half mouth and mouth height; the shared pitch is modelled to them
        const float FootballGoalLine = 35f, FootballGoalHalfWidth = 7f, FootballGoalHeight = 6f;

        sealed class FootballPitch
        {
            public Transform root, frame;
            public Rigidbody ball, ball2;
            public Transform[] spawns;
        }

        /// <summary>In the mode's map list order.</summary>
        static readonly (string theme, string scene, System.Action<FootballPitch> dress)[] FootballMaps =
        {
            ("Stadium", "Map_Football", DressFootballStadium),
            ("Beach", "Map_Football_Beach", DressFootballBeach),
            ("Street", "Map_Football_Street", DressFootballStreet),
            ("Volcano", "Map_Football_Volcano", DressFootballVolcano),
            ("Fjord", "Map_Football_Fjord", DressFootballFjord),
        };

        static string FootballMapModel(string theme) => $"{Root}/Art/Arenas/Football_{theme}.fbx";
        static string FootballMapPath(string scene) => $"{MapsFolder}/{scene}.unity";

        static string FootballMapStamp(string theme)
        {
            string model = FootballMapModel(theme);
            var bytes = File.Exists(model) ? File.ReadAllBytes(model) : new byte[0];
            using var md5 = System.Security.Cryptography.MD5.Create();
            return Hash128.Compute(System.Convert.ToBase64String(md5.ComputeHash(bytes)) + "|v" + FootballMapsVersion).ToString().Substring(0, 10);
        }

        static bool FootballMapOutOfDate(string theme, string scene)
        {
            if (!File.Exists(FootballMapModel(theme))) return false;
            string path = FootballMapPath(scene);
            return !File.Exists(path) || !File.ReadAllText(path).Contains("m_Name: " + FootballStampPrefix + theme + " #" + FootballMapStamp(theme));
        }

        static string[] BuiltFootballScenes => FootballMaps.Select(m => m.scene).Where(s => File.Exists(FootballMapPath(s))).ToArray();

        /// <summary>Upkeep: rebuilds the maps whose model or builder version changed, then lists every built one for the mode.</summary>
        public static void BuildFootballMapsIfOutOfDate()
        {
            var due = FootballMaps.Where(m => FootballMapOutOfDate(m.theme, m.scene)).ToList();
            if (due.Count == 0 && FootballMapsRegistered()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (var (theme, scene, dress) in due) BuildFootballMap(theme, scene, dress);
                RegisterFootballMaps();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Football/Rebuild All Pitches")]
        public static void BuildFootballMaps()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var (theme, scene, dress) in FootballMaps)
            {
                if (File.Exists(FootballMapModel(theme))) BuildFootballMap(theme, scene, dress);
                else Debug.LogWarning($"[CarParty] {FootballMapModel(theme)} is missing: run ArtSource/Arenas/_build/build_football_maps.py.");
            }
            RegisterFootballMaps();
        }

        static bool FootballMapsRegistered()
        {
            var builds = EditorBuildSettings.scenes;
            var scenes = BuiltFootballScenes;
            if (scenes.Any(s => builds.All(b => b.path != FootballMapPath(s) || !b.enabled))) return false;
            return !File.Exists(PlaygroundScenePath) || PlaygroundFootballScenes().SequenceEqual(scenes);
        }

        // the mode's mapScenes as the Playground file lists them
        static List<string> PlaygroundFootballScenes()
        {
            var lines = File.ReadAllLines(PlaygroundScenePath);
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim() != "mapScenes:") continue;
                var list = new List<string>();
                for (int j = i + 1; j < lines.Length && lines[j].TrimStart().StartsWith("- "); j++) list.Add(lines[j].Trim().Substring(2).Trim());
                if (list.Contains("Map_Football")) return list;
            }
            return new List<string>();
        }

        static void RegisterFootballMaps()
        {
            var scenes = BuiltFootballScenes;
            var builds = EditorBuildSettings.scenes.ToList();
            foreach (string scene in scenes)
            {
                var entry = builds.FirstOrDefault(b => b.path == FootballMapPath(scene));
                if (entry == null) builds.Add(new EditorBuildSettingsScene(FootballMapPath(scene), true));
                else entry.enabled = true;
            }
            EditorBuildSettings.scenes = builds.ToArray();
            if (!File.Exists(PlaygroundScenePath) || PlaygroundFootballScenes().SequenceEqual(scenes)) return;
            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            SetMapScenes(playground, typeof(FootballMode), scenes);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<FootballMode>(true))
                {
                    var so = new SerializedObject(mode);
                    so.FindProperty("mapScene").stringValue = string.Empty;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log("[CarParty] Football plays on: " + string.Join(", ", scenes) + ".");
        }

        static void BuildFootballMap(string theme, string sceneName, System.Action<FootballPitch> dress)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var pitch = BuildFootballPitch(FootballMapModel(theme));
            new GameObject(FootballStampPrefix + theme + " #" + FootballMapStamp(theme));
            dress(pitch);
            FootballKillVolume(pitch.root, pitch.frame.position);

            string component = $"{typeof(FootballMode).FullName}, {typeof(FootballMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "spawnPoints", array = true, values = pitch.spawns.Cast<Object>().ToArray() },
                new() { target = "GameSystems", component = component, field = "field", values = new Object[] { pitch.frame } },
                new() { target = "GameSystems", component = component, field = "ball", values = new Object[] { pitch.ball } },
                new() { target = "GameSystems", component = component, field = "ball2", values = new Object[] { pitch.ball2 } },
            });
            EditorUtility.SetDirty(links);
            int starts = pitch.spawns.Length;
            SaveWithNetworkIds(scene, FootballMapPath(sceneName));
            Debug.Log($"[CarParty] {sceneName} built ({theme}): {starts} starts.");
        }

        // the part every map shares: model, pitch frame (+X toward the blue goal), both balls, sliding posts, starts
        static FootballPitch BuildFootballPitch(string modelPath)
        {
            var root = InstantiatePrefixedModel(modelPath, "FootballArena", FootballFieldCenter).transform;
            var blue = FindPrefixed(root, "MK_GOAL_BLUE");
            var ballSpawn = FindPrefixed(root, "MK_BALL_SPAWN");
            Vector3 c = FindPrefixed(root, "MK_FIELD_CENTER").position;
            Vector3 toBlue = blue.position - c;
            toBlue.y = 0f;
            var frame = new GameObject("FootballField").transform;
            frame.SetParent(root, false);
            frame.SetPositionAndRotation(c, Quaternion.LookRotation(Vector3.Cross(toBlue.normalized, Vector3.up), Vector3.up));

            Vector3 mouth = blue.lossyScale;
            if (Mathf.Abs(toBlue.magnitude - FootballGoalLine) > 0.05f || Mathf.Abs(Mathf.Abs(mouth.x) * 0.5f - FootballGoalHalfWidth) > 0.05f
                                                                     || Mathf.Abs(Mathf.Abs(mouth.y) - FootballGoalHeight) > 0.05f)
                Debug.LogWarning($"[CarParty] {modelPath}: its goals aren't where FootballMode looks for them.");

            var ball = CreateFootballBall(ballSpawn ? ballSpawn.position : c + Vector3.up * 2f);
            ball.transform.SetParent(root, true);
            // second ball waits under the pitch
            var ball2 = CreateFootballBall(c + Vector3.down * SecondBallParkDepth);
            ball2.name = SecondBallName;
            ball2.transform.SetParent(root, true);
            ball2.useGravity = false;
            ball2.isKinematic = true;

            // posts have no colliders (the modelled frame keeps the ball in); they glow a little so the mouth reads at night too
            foreach (var (name, side, z) in GoalPosts)
            {
                var colour = side < 0f ? new Color(0.95f, 0.2f, 0.15f) : new Color(0.2f, 0.45f, 0.95f);
                var material = CreateMaterial(side < 0f ? "GoalPostRed" : "GoalPostBlue", colour, 0.4f);
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", colour * 0.7f);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                var post = Solid(PrimitiveType.Cylinder, name, frame, new Vector3(side * FootballGoalLine, FootballGoalHeight * 0.5f, z * FootballGoalHalfWidth),
                    Vector3.zero, new Vector3(GoalPostRadius * 2f, FootballGoalHeight * 0.5f, GoalPostRadius * 2f), material);
                var collider = post.GetComponent<Collider>();
                if (collider) Object.DestroyImmediate(collider);
            }

            var spawnRoot = new GameObject("FootballSpawnPoints").transform;
            var spawns = FindAllPrefixed(root, "MK_SPAWN_").Select((m, i) => SpawnAbove(m, spawnRoot, $"Spawn_{i + 1}", 0.3f)).ToArray();
            return new FootballPitch { root = root, frame = frame, ball = ball, ball2 = ball2, spawns = spawns };
        }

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

        // world floor: a big trigger far under the pitch (the second ball waits at -30)
        static void FootballKillVolume(Transform root, Vector3 centre)
        {
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(root, false);
            kill.transform.position = centre + Vector3.down * 45f;
            kill.layer = 2; // Ignore Raycast
            var box = kill.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(700f, 10f, 700f);
        }

        // a shadowless spot at every MK_LIGHT_ marker, aimed a share of the way back from the centre toward its own corner
        static void FootballFloodlights(FootballPitch pitch, float angle, float inner, float range, float intensity, float aimOut, float aimDrop)
        {
            var lights = new GameObject("Lights").transform;
            lights.SetParent(pitch.root, false);
            Vector3 c = pitch.frame.position;
            foreach (var marker in FindAllPrefixed(pitch.root, "MK_LIGHT_"))
            {
                var spot = new GameObject("Floodlight").AddComponent<Light>();
                spot.transform.SetParent(lights, true);
                spot.transform.position = marker.position;
                Vector3 aim = c + Vector3.Scale(marker.position - c, new Vector3(aimOut, 0f, aimOut)) + Vector3.down * aimDrop;
                spot.transform.rotation = Quaternion.LookRotation(aim - marker.position);
                spot.type = LightType.Spot;
                spot.spotAngle = angle;
                spot.innerSpotAngle = inner;
                spot.range = range;
                spot.intensity = intensity;
                spot.color = new Color(1f, 0.95f, 0.86f);
                spot.shadows = LightShadows.None;
            }
        }

        static void FootballMoving(Transform t)
        {
            if (!t) return;
            foreach (var c in t.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(c.gameObject, 0);
        }

        static void NoShadow(Renderer r) => r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // plain lit material: the palette's own shader has one emission colour, not a map
        static Material PaletteGlow(string name, float strength)
        {
            string matPath = $"{Root}/Art/Arenas/Palette_Glow_{name}.mat";
            var paletteTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, matPath);
            }
            m.SetTexture("_BaseMap", paletteTexture);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.2f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", paletteTexture);
            m.SetColor("_EmissionColor", Color.white * strength);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        // dusk sky, but the key light is the lamp banks: a steep white light with short shadows under the cars (the bowl casts none)
        static void DressFootballStadium(FootballPitch pitch)
        {
            pitch.root.gameObject.AddComponent<DriftAtmosphere>().Sky(SkyStyle.Dusk).OwnSun().Configure(new Vector3(64f, -30f, 0f), new Color(1f, 0.96f, 0.9f), 0.62f,
                new Color(0.42f, 0.36f, 0.46f), 0.0013f, new Color(0.13f, 0.19f, 0.42f),
                new Color(0.34f, 0.4f, 0.62f), new Color(0.56f, 0.46f, 0.46f), new Color(0.2f, 0.18f, 0.2f), 1.1f);
            FootballFloodlights(pitch, 84f, 52f, 150f, 1300f, 0.22f, 0f);
            var grass = FootballPitchMaterial("Stadium", "Grass", 2f, 1f, 1.2f);
            FootballSkin(pitch,
                ("ROAD_pitch", grass, true), ("ROAD_goal_", grass, true),
                ("DECO_boards_glass", FootballGlassMaterial("Clear", new Color(0.75f, 0.88f, 0.95f, 0.1f)), false),
                ("DECO_ads_", FootballAdsMaterial("Led", 1.1f), false),
                ("DECO_beams_pools", FootballBeamMaterial("StadiumPools", new Color(1f, 0.8f, 0.5f) * 0.35f, "Pool"), false),
                ("DECO_beams", FootballBeamMaterial("Stadium", new Color(1f, 0.95f, 0.85f) * 0.1f), false),
                ("DECO_bowl", null, false), ("DECO_roof", null, false), ("DECO_steel", null, false), ("DECO_crowd", null, false),
                ("DECO_glow_", PaletteGlow("Stadium", 2.2f), false),
                ("BLD_facade", FootballFacadeMaterial("Dusk", new Color(0.8f, 0.78f, 0.85f), 1.3f), false),
                ("DECO_skyline", FootballSkylineMaterial("Dusk", new Color(1f, 0.85f, 0.95f)), false),
                ("DECO_ground_Paving", FootballGroundMaterial("Paving", 1f), true),
                ("DECO_ground_Lawn", FootballGroundMaterial("Lawn", 1f), true));
            FootballGrade(pitch, "Stadium", 0.75f, 1f, 0.1f, 12f, 10f, new Color(1f, 0.97f, 0.94f), 6f, 0.24f);
            FootballReflections(pitch);
            FootballLife(pitch);
        }

        // night on a roof: cool moon, four cage lamps, neon and billboards, wet ground that mirrors them
        static void DressFootballStreet(FootballPitch pitch)
        {
            pitch.root.gameObject.AddComponent<DriftAtmosphere>().Sky(SkyStyle.Night).Configure(new Vector3(44f, 55f, 0f), new Color(0.6f, 0.7f, 1f), 0.75f,
                new Color(0.2f, 0.13f, 0.3f), 0.0022f, new Color(0.05f, 0.06f, 0.14f),
                new Color(0.3f, 0.32f, 0.56f), new Color(0.42f, 0.27f, 0.46f), new Color(0.14f, 0.13f, 0.18f), 1.25f);
            FootballFloodlights(pitch, 95f, 60f, 80f, 900f, 0f, 2f);
            var lights = pitch.root.Find("Lights");
            foreach (var (z, colour) in new[] { (1f, new Color(1f, 0.25f, 0.85f)), (-1f, new Color(0.15f, 0.9f, 1f)) })
                foreach (float x in new[] { -24f, 24f })
                    FootballPointLight(lights, pitch.frame.TransformPoint(new Vector3(x, 7f, z * 34f)), colour, 22f, 60f);
            var court = FootballPitchMaterial("Street", "Asphalt", 1.5f, 1f, 0.8f);
            var roof = FootballGroundMaterial("Paving", 0.72f, 1f, 0f, new Color(0.5f, 0.5f, 0.56f), "Wet");
            roof.SetFloat("_SmoothnessTextureChannel", 0f);
            roof.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            FootballSkin(pitch,
                ("ROAD_pitch", court, true), ("ROAD_goal_", court, true),
                ("DECO_boards_fence", FootballCutoutMaterial("Fence", new Color(0.75f, 0.78f, 0.82f), 0.5f, 0.4f, "Steel"), false),
                ("DECO_ads_", FootballAdsMaterial("Neon", 1.3f), false),
                ("DECO_beams", FootballBeamMaterial("Street", new Color(0.85f, 0.9f, 1f) * 0.1f), false),
                ("DECO_neon", PaletteGlow("Neon", 2.2f), false),
                ("BLD_facade", FootballFacadeMaterial("Night", new Color(1.1f, 1.1f, 1.35f), 1.6f), false),
                ("DECO_skyline", FootballSkylineMaterial("Night", new Color(0.75f, 0.8f, 1.1f)), false),
                ("DECO_ground_Paving_street", FootballGroundMaterial("Paving", 0.6f, 1f, 0f, new Color(0.22f, 0.22f, 0.28f), "Street"), false),
                ("DECO_ground_Paving", roof, true));
            pitch.root.gameObject.AddComponent<FootballSmoke>().Configure(FindAllPrefixed(pitch.root, "MK_STEAM_"), 1.3f);
            FootballGrade(pitch, "Street", 0.9f, 1f, 0.35f, 12f, 16f, new Color(0.95f, 0.96f, 1.06f), -8f, 0.3f);
            FootballReflections(pitch, 1.15f);
            FootballLife(pitch, 0.05f);
        }
    }
}

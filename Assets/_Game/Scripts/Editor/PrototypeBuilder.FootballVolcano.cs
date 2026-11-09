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
    /// Football's <b>Volkan Kalderası</b> (docs/MapPlan.md 3.1 #4), its own map scene <c>Map_Football_Volcano</c>: a black
    /// basalt pitch inside an active caldera at dusk. An octagonal bowl 112 x 73 m whose whole edge is a half-pipe (4 m
    /// up, r 6 m), a raised basalt plateau round the centre circle, two lava vents on the halfway line that glow and puff
    /// cars and the ball up (<see cref="FootballVolcanoVent"/>), obsidian goals with glowing seams and team crystals, a
    /// glass wall from the lip to 12 m and an invisible shell and ceiling to 20 m; outside, a lava sea, the caldera's
    /// cliffs with lava falls, smoking cones (<see cref="FootballVolcanoAmbience"/>).
    /// <para>
    /// Models: ArtSource/Maps/_build/FootballVolcano.py builds the six FBX (Assets/_Game/Art/Arenas/FootballVolcano*.fbx),
    /// set up by the prefix rules; this assembles them on their markers. The pitch's goal lines are 49 m out where the
    /// Playground's football mode (shared by every football map) is serialized for 35 m: the pitch frame the mode works
    /// in is stretched along its X by 49 / 35, so the mode's goal line, its bots' aim and the sliding posts land on this
    /// pitch's goals while the mouth (14 x 6 m along Z and Y) stays the mode's.
    /// </para>
    /// Built again by the upkeep (<see cref="BuildFootballVolcanoIfOutOfDate"/>) when a model changes.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int FootballVolcanoVersion = 1;
        const string FootballVolcanoScene = "Map_Football_Volcano";
        const string FootballVolcanoStampPrefix = "FootballVolcano #";
        // The Playground's FootballMode settings every football map shares (its serialized goalLine / goalHalfWidth).
        const float FootballSharedGoalLine = 35f;
        const float FootballSharedGoalHalfWidth = 7f;
        static readonly string[] FootballVolcanoParts = { "Pitch", "Goal", "Post", "Vent", "Rim", "LavaFall" };
        // The lava falls are drawn 6 x 20 m and stood 1.4 x wider, 1.6 x taller on the cliffs (Unity axes: x, y up, z).
        static readonly Vector3 FootballVolcanoFallScale = new(1.4f, 1.6f, 1.4f);
        static readonly Color VolcanoUnderLight = new(1f, 0.42f, 0.12f);

        static string FootballVolcanoModel(string part) => $"{Root}/Art/Arenas/FootballVolcano{part}.fbx";
        static string FootballVolcanoPath => $"{MapsFolder}/{FootballVolcanoScene}.unity";

        static string FootballVolcanoStamp()
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            var all = new List<byte>();
            foreach (var part in FootballVolcanoParts)
            {
                string model = FootballVolcanoModel(part);
                if (File.Exists(model)) all.AddRange(md5.ComputeHash(File.ReadAllBytes(model)));
            }
            return Hash128.Compute(System.Convert.ToBase64String(all.ToArray()) + "|v" + FootballVolcanoVersion).ToString().Substring(0, 10);
        }

        static bool FootballVolcanoModelsPresent() => FootballVolcanoParts.All(p => File.Exists(FootballVolcanoModel(p)));

        static bool FootballVolcanoOutOfDate() =>
            FootballVolcanoModelsPresent() && (!File.Exists(FootballVolcanoPath)
                                               || !File.ReadAllText(FootballVolcanoPath).Contains("m_Name: " + FootballVolcanoStampPrefix + FootballVolcanoStamp()));

        /// <summary>The upkeep: the volcano pitch built again if a model changed; the scene in the build and the mode's list.</summary>
        public static void BuildFootballVolcanoIfOutOfDate()
        {
            bool due = FootballVolcanoOutOfDate();
            bool unregistered = FootballVolcanoModelsPresent() && !FootballVolcanoRegistered();
            if (!due && !unregistered) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                if (due) BuildFootballVolcanoScene();
                RegisterFootballVolcano();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Football/Rebuild Volcano Caldera")]
        public static void BuildFootballVolcano()
        {
            if (!FootballVolcanoModelsPresent())
            {
                Debug.LogWarning("[CarParty] The volcano pitch's models are missing: run ArtSource/Maps/_build/FootballVolcano.py.");
                return;
            }
            BuildFootballVolcanoScene();
            RegisterFootballVolcano();
        }

        static bool FootballVolcanoRegistered()
        {
            if (!EditorBuildSettings.scenes.Any(b => b.path == FootballVolcanoPath && b.enabled)) return false;
            return !File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + FootballVolcanoScene);
        }

        // The scene into the build, and onto the Playground football mode's map list (added to it, the others kept).
        static void RegisterFootballVolcano()
        {
            if (!File.Exists(FootballVolcanoPath)) return;
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == FootballVolcanoPath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(FootballVolcanoPath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();
            if (!File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + FootballVolcanoScene)) return;
            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<FootballMode>(true))
                {
                    var so = new SerializedObject(mode);
                    so.FindProperty("mapScene").stringValue = string.Empty;
                    var list = so.FindProperty("mapScenes");
                    bool has = false;
                    for (int i = 0; i < list.arraySize; i++) has |= list.GetArrayElementAtIndex(i).stringValue == FootballVolcanoScene;
                    if (!has)
                    {
                        list.arraySize++;
                        list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = FootballVolcanoScene;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log("[CarParty] Football plays on the volcano caldera too.");
        }

        static void BuildFootballVolcanoScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(FootballVolcanoModel("Pitch"), "FootballVolcano", FootballFieldCenter).transform;
            var rim = InstantiatePrefixedModel(FootballVolcanoModel("Rim"), "Caldera", FootballFieldCenter).transform;
            rim.SetParent(root, true);

            var fieldCenter = FindPrefixed(root, "MK_FIELD_CENTER");
            var red = FindPrefixed(root, "MK_GOAL_RED");
            var blue = FindPrefixed(root, "MK_GOAL_BLUE");
            var ballSpawn = FindPrefixed(root, "MK_BALL_SPAWN");
            Vector3 c = fieldCenter.position;
            Vector3 toBlue = blue.position - c;
            toBlue.y = 0f;

            // The pitch frame FootballMode works in (+X toward Mavi's goal), stretched so the mode's 35 m reach these
            // goals (and only along X: the mouth stays 14 x 6).
            float stretch = toBlue.magnitude / FootballSharedGoalLine;
            var frame = new GameObject("FootballField").transform;
            frame.SetParent(root, false);
            frame.SetPositionAndRotation(c, Quaternion.LookRotation(Vector3.Cross(toBlue.normalized, Vector3.up), Vector3.up));
            frame.localScale = new Vector3(stretch, 1f, 1f);

            // The balls: one on the spot over the plateau, the second parked in the sealed cavity under it.
            var ball = CreateFootballBall(ballSpawn ? ballSpawn.position : c + Vector3.up * 2.5f);
            ball.transform.SetParent(root, true);
            var ball2 = CreateFootballBall(c + Vector3.down * SecondBallParkDepth);
            ball2.name = SecondBallName;
            ball2.transform.SetParent(root, true);
            ball2.useGravity = false;
            ball2.isKinematic = true;

            var glow = VolcanoGlowMaterial();
            var lava = VolcanoLavaMaterial();
            var glass = VolcanoGlassMaterial();

            // The goals: an obsidian gate on each goal line, turned to open onto the pitch, its own team's crystals.
            foreach (var (marker, team) in new[] { (red, "red"), (blue, "blue") })
            {
                var goal = InstantiatePrefixedModel(FootballVolcanoModel("Goal"), $"Goal_{team}", marker.position).transform;
                goal.SetParent(root, true);
                AimVolcanoPart(goal, "MK_GOAL_BACK", marker.position - c);
                KeepTeam(goal, team);
            }

            // The sliding posts FootballMode moves in as the goals narrow: in the frame's space at the mouth's edges,
            // undoing the frame's stretch so the obsidian posts keep their shape.
            float floorLocal = red.position.y - c.y - 0.01f;
            foreach (var (name, side, z) in GoalPosts)
            {
                var holder = new GameObject(name).transform;
                holder.SetParent(frame, false);
                holder.localPosition = new Vector3(side * FootballSharedGoalLine, floorLocal, z * FootballSharedGoalHalfWidth);
                holder.localRotation = Quaternion.identity;
                holder.localScale = new Vector3(1f / stretch, 1f, 1f);
                var post = InstantiatePrefixedModel(FootballVolcanoModel("Post"), "Post", holder.position).transform;
                post.SetParent(holder, false);
                post.localPosition = Vector3.zero;
                post.localRotation = Quaternion.identity;
                post.localScale = Vector3.one;
                KeepTeam(post, side < 0f ? "red" : "blue");
                foreach (var t in post.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, (StaticEditorFlags)0);   // they move
            }

            // The lava falls on the caldera's cliffs, facing in.
            var fallMarkers = FindAllPrefixed(rim, "MK_FALL_");
            foreach (var marker in fallMarkers)
            {
                var fall = InstantiatePrefixedModel(FootballVolcanoModel("LavaFall"), "LavaFall", marker.position).transform;
                fall.SetParent(rim, true);
                AimVolcanoPart(fall, "MK_FALL_BACK", marker.position - c);
                fall.localScale = FootballVolcanoFallScale;
            }

            // Glow, lava and glass materials by the parts' names (before the vents look for their glow).
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.Contains("lavaflow"))
                {
                    r.sharedMaterial = lava;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else if (n.Contains("_glow"))
                {
                    r.sharedMaterial = glow;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else if (n == "DECO_glass")
                {
                    r.sharedMaterial = glass;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            // The vents on the halfway line, taking turns ten seconds apart.
            var vents = FindAllPrefixed(root, "MK_VENT_").Where(t => t.name != "MK_VENT_OUT").ToArray();
            for (int i = 0; i < vents.Length; i++)
            {
                var marker = vents[i];
                var vent = InstantiatePrefixedModel(FootballVolcanoModel("Vent"), $"Vent_{i + 1}", marker.position).transform;
                vent.SetParent(root, true);
                AimVolcanoPart(vent, "MK_VENT_OUT", marker.position - c);
                foreach (var r in vent.GetComponentsInChildren<Renderer>(true))
                    if (r.name.Contains("_glow"))
                    {
                        r.sharedMaterial = glow;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                var light = new GameObject("VentLight").AddComponent<Light>();
                light.transform.SetParent(vent, false);
                light.transform.localPosition = Vector3.up * 1.6f;
                light.type = LightType.Point;
                light.color = VolcanoUnderLight;
                light.range = 14f;
                light.intensity = 18f;
                light.shadows = LightShadows.None;
                vent.gameObject.AddComponent<FootballVolcanoVent>().Configure(i * FootballVolcanoVent.Period * 0.5f, new[] { ball, ball2 },
                    vent.GetComponentsInChildren<Renderer>(true).Where(r => r.name.Contains("_glow")).ToArray(), light, fieldCenter);
            }

            // Dusk in the caldera: a low red sun, red-brown haze, the ground's light orange (the lava under everything).
            root.gameObject.AddComponent<DriftAtmosphere>().ClearToSky().Configure(new Vector3(9f, -62f, 0f), new Color(1f, 0.5f, 0.28f), 0.85f,
                new Color(0.36f, 0.16f, 0.1f), 0.0042f, new Color(0.32f, 0.13f, 0.08f),
                new Color(0.42f, 0.22f, 0.18f), new Color(0.62f, 0.3f, 0.16f), new Color(1f, 0.42f, 0.14f), 1.05f);
            // Orange light from below: lamps down by the lava round the bowl, shining up through it (no shadows).
            var lightsRoot = new GameObject("UnderLights").transform;
            lightsRoot.SetParent(root, false);
            var under = new List<Light>();
            foreach (var marker in FindAllPrefixed(root, "MK_LIGHT_"))
            {
                var l = new GameObject("UnderLight").AddComponent<Light>();
                l.transform.SetParent(lightsRoot, true);
                l.transform.position = marker.position;
                l.type = LightType.Point;
                l.color = VolcanoUnderLight;
                l.range = 44f;
                l.intensity = 110f;
                l.shadows = LightShadows.None;
                under.Add(l);
            }

            // The play space for the host's escape check: the shell's colliders and a margin, in the root's space.
            // (from the meshes: a collider made this moment has no bounds yet in the editor)
            var shellBounds = new Bounds(c, Vector3.one);
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true).Where(k => k.name.StartsWith("COL_shell") && k.sharedMesh))
            {
                var b = filter.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                    shellBounds.Encapsulate(filter.transform.TransformPoint(new Vector3(
                        (k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z)));
            }
            shellBounds.Expand(new Vector3(4f, 0f, 4f));
            shellBounds.Encapsulate(c + Vector3.down * 14f);
            var localShell = new Bounds(root.InverseTransformPoint(shellBounds.center), shellBounds.size);
            root.gameObject.AddComponent<FootballVolcanoAmbience>().Configure(
                rim.GetComponentsInChildren<Renderer>(true).Where(r => r.name.Contains("lavaflow_fall")).ToArray(),
                rim.GetComponentsInChildren<Renderer>(true).Where(r => r.name.Contains("lavaflow_sea")).ToArray(),
                FindAllPrefixed(rim, "MK_SMOKE_"), under.ToArray(), localShell);

            var spawnRoot = new GameObject("FootballSpawnPoints").transform;
            var spawns = FindAllPrefixed(root, "MK_SPAWN_").Select((m, i) => SpawnAbove(m, spawnRoot, $"Spawn_{i + 1}", 0.3f)).ToArray();
            new GameObject(FootballVolcanoStampPrefix + FootballVolcanoStamp());

            string component = $"{typeof(FootballMode).FullName}, {typeof(FootballMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "spawnPoints", array = true, values = spawns.Cast<Object>().ToArray() },
                new() { target = "GameSystems", component = component, field = "field", values = new Object[] { frame } },
                new() { target = "GameSystems", component = component, field = "ball", values = new Object[] { ball } },
                new() { target = "GameSystems", component = component, field = "ball2", values = new Object[] { ball2 } },
            });
            EditorUtility.SetDirty(links);
            SaveWithNetworkIds(scene, FootballVolcanoPath);
            Debug.Log($"[CarParty] {FootballVolcanoScene} built: goal lines {toBlue.magnitude:0.0} m (frame x{stretch:0.00}), {spawns.Length} starts, " +
                      $"{vents.Length} vents, {fallMarkers.Length} lava falls.");
        }

        // Turns a part about the vertical so its marker (a point on its "back" or "out" side) lies along dir from it.
        static void AimVolcanoPart(Transform part, string markerName, Vector3 dir)
        {
            var marker = FindPrefixed(part, markerName);
            if (!marker) return;
            Vector3 now = marker.position - part.position;
            now.y = 0f;
            dir.y = 0f;
            if (now.sqrMagnitude < 1e-6f || dir.sqrMagnitude < 1e-6f) return;
            part.Rotate(Vector3.up, Vector3.SignedAngle(now, dir, Vector3.up), Space.World);
        }

        // A goal's / post's other team's crystals away.
        static void KeepTeam(Transform part, string team)
        {
            string other = team == "red" ? "team_blue" : "team_red";
            foreach (var t in part.GetComponentsInChildren<Transform>(true).Where(t => t && t.name.Contains(other)).ToList())
                Object.DestroyImmediate(t.gameObject);
        }

        // The palette lit by itself: lines, cracks, seams, crystals (as the street cage's neon).
        static Material VolcanoGlowMaterial()
        {
            string path = $"{Root}/Art/Arenas/Palette_Glow_Volcano.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            m.SetTexture("_BaseMap", palette);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", palette);
            m.SetColor("_EmissionColor", Color.white * 2.4f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        // Molten rock: a tiling texture of hot streaks over dark crust (made here, once), lit by itself.
        static Material VolcanoLavaMaterial()
        {
            string texPath = $"{Root}/Art/Arenas/FootballVolcanoLava.png";
            if (!File.Exists(texPath))
            {
                const int W = 64, H = 256;
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                var crust = new Color(0.22f, 0.03f, 0.01f);
                var hot = new Color(1f, 0.32f, 0.04f);
                var white = new Color(1f, 0.82f, 0.36f);
                const float Tau = Mathf.PI * 2f;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float u = x / (float)W, v = y / (float)H;
                        // Integer frequencies only: the pattern tiles both ways.
                        float w = 0.5f + 0.24f * Mathf.Sin(Tau * (3f * u + 0.35f * Mathf.Sin(Tau * 2f * v)))
                                       + 0.16f * Mathf.Sin(Tau * (7f * u + 2f * v + 0.3f))
                                       + 0.1f * Mathf.Sin(Tau * (13f * u - 3f * v))
                                       + 0.08f * Mathf.Sin(Tau * (5f * v + 2f * u));
                        w = Mathf.Clamp01(w);
                        var col = w < 0.55f ? Color.Lerp(crust, hot, w / 0.55f) : Color.Lerp(hot, white, (w - 0.55f) / 0.45f);
                        tex.SetPixel(x, y, col);
                    }
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
                if (AssetImporter.GetAtPath(texPath) is TextureImporter importer)
                {
                    importer.wrapMode = TextureWrapMode.Repeat;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.mipmapEnabled = true;
                    importer.SaveAndReimport();
                }
            }
            string path = $"{Root}/Art/Arenas/FootballVolcanoLava.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            var lavaTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            m.SetTexture("_BaseMap", lavaTex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.55f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", lavaTex);
            m.SetColor("_EmissionColor", Color.white * 2.2f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        // Clear glass with a warm tint, both sides drawn.
        static Material VolcanoGlassMaterial()
        {
            string path = $"{Root}/Art/Arenas/FootballVolcanoGlass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", new Color(0.85f, 0.6f, 0.45f, 0.14f));
            m.SetFloat("_Smoothness", 0.92f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

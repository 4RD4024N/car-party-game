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
    /// FUTBOL "Plaj Kupası" (docs/MapPlan.md 3.1 #2): Map_Football_Beach, rebuilt on its own layout from
    /// ArtSource/Maps/_build/FootballBeach.py's models (Art/Arenas/FootballBeach*.fbx):
    /// <list type="bullet">
    /// <item>a sand pitch 10% wider and shorter than the stadium's (goal line 31.5 m, the same 14 x 6 m mouths and
    /// 6.5 m boxes), palm-log boards 2.4 m high, invisible walls to the 18 m ceiling all round;</item>
    /// <item>four sand-dune quarter-pipe banks in the corners (FootballBeachDune at MK_DUNE_1..4), a 3.5 m wall and a
    /// net to 12 m behind each; a lifeguard tower behind each goal (FootballBeachLifeguard at MK_LIFEGUARD_1..2);</item>
    /// <item>a beach-bar stand with bleachers on one long side, the turquoise sea beyond the other (Unity -Z), jungle
    /// hills behind, islets and a sailboat on the bay;</item>
    /// <item>life (<see cref="FootballBeachAmbience"/>, <see cref="DriftWave"/>): palms sway, gulls circle, beach balls
    /// bob in the sea, and in the last minute, as the goals narrow, the tide comes in up the shore.</item>
    /// </list>
    /// The mode's goal line is the Playground's (the stadium's 35 m): the pitch frame here is scaled along X by
    /// 31.5 / that, so FootballMode's goal and bot checks (all in the frame's space) land on this pitch's lines, and the
    /// sliding posts are put back on the mouths at their true size. The second ball waits in a sealed cavity 30 m under
    /// the spot. Cars that ever get out fall to FootballMode's own check (frame y below 2 x ballOutHeight: back to their
    /// kick-off spot); a KillVolume trigger 45 m down marks the floor of the world for the shared fall guard.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int FootballBeachVersion = 2;
        const string FootballBeachSceneName = "Map_Football_Beach";
        const string FootballBeachStampPrefix = "FootballBeach #";
        static readonly string[] FootballBeachModels = { "FootballBeach", "FootballBeachDune", "FootballBeachLifeguard", "FootballBeachGull" };
        // Must match FootballBeach.py: the tide's rise (m) and the shore's grade (the foam line runs rise / grade inland).
        const float FootballBeachTideRise = 0.65f, FootballBeachShoreGrade = 0.05f;

        static string FootballBeachModel(string key) => $"{Root}/Art/Arenas/{key}.fbx";

        static string FootballBeachStamp()
        {
            var md5 = System.Security.Cryptography.MD5.Create();
            string sums = string.Join("|", FootballBeachModels.Select(k =>
            {
                string p = FootballBeachModel(k);
                return File.Exists(p) ? System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(p))) : "-";
            }));
            return Hash128.Compute(sums + "|v" + FootballBeachVersion).ToString().Substring(0, 10);
        }

        /// <summary>The beach map's scene is missing or older than its models (or this builder).</summary>
        public static bool FootballBeachOutOfDate()
        {
            if (FootballBeachModels.Any(k => !File.Exists(FootballBeachModel(k)))) return false;
            string path = $"{MapsFolder}/{FootballBeachSceneName}.unity";
            return !File.Exists(path) || !File.ReadAllText(path).Contains("m_Name: " + FootballBeachStampPrefix + FootballBeachStamp());
        }

        /// <summary>The upkeep: the beach rebuilt when its models changed; the open scenes put back.</summary>
        public static void BuildFootballBeachIfOutOfDate()
        {
            if (!FootballBeachOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildFootballBeach();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Football/Rebuild Plaj Kupasi (Beach)")]
        public static void BuildFootballBeach()
        {
            foreach (var key in FootballBeachModels) ConfigurePrefixedImport(FootballBeachModel(key));
            string path = $"{MapsFolder}/{FootballBeachSceneName}.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ball = CreateFootballBall(FootballFieldCenter + Vector3.up * 2f);
            var football = BuildFootballStadium(FootballFieldCenter, ball, FootballBeachModel("FootballBeach"));
            var root = football.frame.parent;
            new GameObject(FootballBeachStampPrefix + FootballBeachStamp());

            FootballBeachFitFrame(football.frame, football.goalLine);
            FootballBeachParts(root);
            FootballBeachLife(root, football.frame);

            // The floor of the world: a big trigger far under the beach (the second ball's cavity is at -30).
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(root, false);
            kill.transform.position = football.frame.position + Vector3.down * 45f;
            kill.layer = 2; // Ignore Raycast
            var box = kill.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(600f, 10f, 600f);

            // The shared daylight (docs/MapRevision/ART_BIBLE.md §1): the sun kept where it was for the beach's composition
            // (across the pitch from the bar side), the horizon and haze leaning a little to the bay's turquoise.
            root.gameObject.AddComponent<DriftAtmosphere>().UsePreset(MapLookPreset.Day, new MapLookTweak
            {
                OverrideSunYaw = true, SunYaw = -150f, Tint = new Color(0.45f, 0.82f, 0.86f), TintAmount = 0.1f,
            });

            // The map's links into the Playground's football mode: the pitch frame, the balls, the starts.
            string component = $"{typeof(FootballMode).FullName}, {typeof(FootballMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "spawnPoints", array = true, values = football.spawns.Cast<Object>().ToArray() },
                new() { target = "GameSystems", component = component, field = "field", values = new Object[] { football.frame } },
                new() { target = "GameSystems", component = component, field = "ball", values = new Object[] { ball } },
                new() { target = "GameSystems", component = component, field = "ball2", values = new Object[] { football.ball2 } },
            });
            EditorUtility.SetDirty(links);
            float frameScaleX = football.frame.localScale.x; // the scene is reopened by the save: read it first
            SaveWithNetworkIds(scene, path);

            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == path);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(path, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();
            Debug.Log($"[CarParty] {FootballBeachSceneName} built (Plaj Kupası): goal line {football.goalLine:0.0} m, frame X x{frameScaleX:0.000}.");
        }

        // The mode's goal line, as the Playground's football mode has it (the stadium's), or 35.
        static float FootballBeachModeGoalLine()
        {
            if (File.Exists(PlaygroundScenePath))
                foreach (var line in File.ReadLines(PlaygroundScenePath))
                {
                    string t = line.Trim();
                    if (t.StartsWith("goalLine: ") && float.TryParse(t.Substring(10), System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out float v) && v > 1f)
                        return v;
                }
            return 35f;
        }

        // This pitch's goal line is shorter than the mode's: the frame is stretched so the mode's numbers land on it,
        // and the posts (under the frame) put back on the mouths at their own size.
        static void FootballBeachFitFrame(Transform frame, float goalLine)
        {
            float modeLine = FootballBeachModeGoalLine();
            float sx = goalLine / modeLine;
            frame.localScale = new Vector3(sx, 1f, 1f);
            foreach (var (name, side, _) in GoalPosts)
            {
                var post = frame.Find(name);
                if (!post) continue;
                var p = post.localPosition;
                p.x = side * modeLine;
                post.localPosition = p;
                var s = post.localScale;
                s.x /= sx;
                post.localScale = s;
            }
        }

        // The dunes in the corners and the lifeguard towers behind the goals, at the model's markers.
        static void FootballBeachParts(Transform root)
        {
            void Place(string key, Transform marker)
            {
                var part = InstantiatePrefixedModel(FootballBeachModel(key), key, marker.position).transform;
                part.rotation = marker.rotation;
                part.SetParent(root, true);
            }
            foreach (var marker in FindAllPrefixed(root, "MK_DUNE_")) Place("FootballBeachDune", marker);
            foreach (var marker in FindAllPrefixed(root, "MK_LIFEGUARD_")) Place("FootballBeachLifeguard", marker);
        }

        static void FootballBeachMoving(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        }

        // Palms sway, gulls circle, balls and buoys bob, the tide's sea, foam line and wet sand.
        static void FootballBeachLife(Transform root, Transform frame)
        {
            var life = root.gameObject.AddComponent<FootballBeachAmbience>();
            life.SetTide(FootballBeachTideRise);

            int i = 0;
            foreach (var palm in FindAllPrefixed(root, "DECO_palm_"))
            {
                FootballBeachMoving(palm.gameObject);
                var axis = Quaternion.Euler(0f, i * 47f, 0f) * Vector3.right;
                palm.gameObject.AddComponent<DriftWave>().Configure(axis, 2.2f + (i % 3) * 0.5f, 3.6f + (i % 4) * 0.45f, i * 1.37f);
                i++;
            }

            i = 0;
            foreach (var b in FindAllPrefixed(root, "DECO_beachball_"))
            {
                FootballBeachMoving(b.gameObject);
                life.AddFloater(b, 0.16f, 22f + i * 9f, 10f, i * 1.9f);
                i++;
            }
            foreach (var name in new[] { "DECO_buoys", "DECO_sailboat" })
            {
                var t = FindPrefixed(root, name);
                if (!t) continue;
                FootballBeachMoving(t.gameObject);
                life.AddFloater(t, name == "DECO_buoys" ? 0.07f : 0.12f, 0f, name == "DECO_buoys" ? 0f : 2.5f, name.Length);
            }

            // The sea rises; the foam and the wet sand ride up the shore with it, toward the pitch.
            var sea = FindPrefixed(root, "WATER_sea");
            if (sea)
            {
                FootballBeachMoving(sea.gameObject);
                life.AddTideMover(sea, Vector3.zero);
            }
            foreach (var name in new[] { "DECO_tide_foam", "DECO_tide_wet" })
            {
                var t = FindPrefixed(root, name);
                if (!t) continue;
                FootballBeachMoving(t.gameObject);
                Vector3 inland = Vector3.ProjectOnPlane(frame.position - t.position, Vector3.up);
                // Straight up the shore: across the pitch's long axis, not toward its centre.
                inland = Vector3.Project(inland, Vector3.Cross(frame.right, Vector3.up)).normalized;
                life.AddTideMover(t, inland * (FootballBeachTideRise / FootballBeachShoreGrade));
            }

            // Gulls: four circling over the bay, two over the pitch.
            var gullRoot = new GameObject("Gulls").transform;
            gullRoot.SetParent(root, false);
            gullRoot.position = frame.position;
            Vector3 seaward = sea ? Vector3.Project(Vector3.ProjectOnPlane(sea.position - frame.position, Vector3.up), Vector3.Cross(frame.right, Vector3.up)) : Vector3.zero;
            Vector3 overBay = gullRoot.InverseTransformPoint(frame.position + (seaward.sqrMagnitude > 1f ? seaward.normalized : Vector3.back) * 42f);
            var flights = new (Vector3 centre, float radius, float height, float speed)[]
            {
                (overBay, 18f, 11f, 6.5f), (overBay, 26f, 14f, -7f), (overBay + new Vector3(14f, 0f, -6f), 12f, 9.5f, 5.5f),
                (overBay + new Vector3(-16f, 0f, 4f), 20f, 16f, -6f), (Vector3.zero, 22f, 15.5f, 7f), (Vector3.zero, 30f, 13f, -6.5f),
            };
            for (int g = 0; g < flights.Length; g++)
            {
                var gull = InstantiatePrefixedModel(FootballBeachModel("FootballBeachGull"), $"Gull_{g + 1}", gullRoot.position).transform;
                gull.SetParent(gullRoot, true);
                gull.localScale = Vector3.one * 2.2f;
                FootballBeachMoving(gull.gameObject);
                foreach (var shadow in gull.GetComponentsInChildren<Renderer>(true))
                    shadow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var left = FindPrefixed(gull, "DECO_gull_wing_L");
                var right = FindPrefixed(gull, "DECO_gull_wing_R");
                float period = 0.5f + g * 0.03f;
                if (left) left.gameObject.AddComponent<DriftWave>().Configure(Vector3.forward, 28f, period, g * 0.37f, 0f, 0.6f);
                if (right) right.gameObject.AddComponent<DriftWave>().Configure(Vector3.forward, 28f, period, g * 0.37f + period * 0.5f, 0f, 0.6f);
                var f = flights[g];
                life.AddGull(gull, f.centre, f.radius, f.height, f.speed, g * 1.7f);
            }
            EditorUtility.SetDirty(life);
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The football's street pitch, its own map scene beside Map_Football - the same pitch, walls and goals
    /// (ArtSource/Arenas/_build/build_football_themes.py builds it to build_football.py's measures, so the mode's goal
    /// line and mouth hold), dressed differently (the beach, volcano and fjord have their own builders, see
    /// <see cref="FootballScenes"/>):
    /// <list type="bullet">
    /// <item><b>Map_Football_Street</b> - a rooftop cage in the city at night: an asphalt court, chain-link round it,
    /// floodlights at its corners, neon, the towers' lit windows all round.</item>
    /// </list>
    /// Each scene has its stadium, its two networked balls (the second parked under the pitch), its starts, and its
    /// <see cref="MapLinks"/> pointing the Playground's football mode at them; the mode plays a different one of its
    /// pitches each time it comes up. Built again by the upkeep when a model changes.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int FootballThemesVersion = 2;
        const string FootballThemePrefix = "FootballTheme ";

        static readonly (string theme, string scene)[] FootballThemes =
        {
            ("Street", "Map_Football_Street"),
        };

        static string FootballThemeModel(string theme) => $"{Root}/Art/Arenas/FootballField_{theme}.fbx";

        static string FootballThemeStamp(string theme)
        {
            string model = FootballThemeModel(theme);
            var bytes = File.Exists(model) ? File.ReadAllBytes(model) : new byte[0];
            return Hash128.Compute(System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes)) + "|v" + FootballThemesVersion)
                .ToString().Substring(0, 10);
        }

        static bool FootballThemeOutOfDate(string theme, string scene)
        {
            string path = $"{MapsFolder}/{scene}.unity";
            if (!File.Exists(FootballThemeModel(theme))) return false;
            return !File.Exists(path) || !File.ReadAllText(path).Contains("m_Name: " + FootballThemePrefix + theme + " #" + FootballThemeStamp(theme));
        }

        /// <summary>The upkeep: the street pitch built again if its model changed; the mode told of every built pitch.</summary>
        public static void BuildFootballThemesIfOutOfDate()
        {
            var due = FootballThemes.Where(t => FootballThemeOutOfDate(t.theme, t.scene)).ToList();
            bool unregistered = !FootballThemesRegistered();
            if (due.Count == 0 && !unregistered) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (var (theme, scene) in due) BuildFootballTheme(theme, scene);
                RegisterFootballThemes();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Football/Rebuild Street Pitch")]
        public static void BuildFootballThemes()
        {
            foreach (var (theme, scene) in FootballThemes) BuildFootballTheme(theme, scene);
            RegisterFootballThemes();
        }

        /// <summary>
        /// Every football pitch, in the order of the mode's map list (FootballMode.onlyMap names one of them): the
        /// stadium, the beach cup (PrototypeBuilder.FootballBeach), the street cage, the volcano caldera
        /// (PrototypeBuilder.FootballVolcano) and the ice fjord (PrototypeBuilder.FootballIce). Only those built are
        /// listed.
        /// </summary>
        static string[] FootballScenes => new[] { "Map_Football", FootballBeachSceneName }
            .Concat(FootballThemes.Select(t => t.scene))
            .Append(FootballVolcanoScene).Append(FootballIceSceneName).ToArray();

        static string[] BuiltFootballScenes => FootballScenes.Where(s => File.Exists($"{MapsFolder}/{s}.unity")).ToArray();

        static bool FootballThemesRegistered()
        {
            var builds = EditorBuildSettings.scenes;
            var scenes = BuiltFootballScenes;
            if (scenes.Any(s => builds.All(b => b.path != $"{MapsFolder}/{s}.unity" || !b.enabled))) return false;
            return !File.Exists(PlaygroundScenePath) || PlaygroundFootballScenes().SequenceEqual(scenes);
        }

        // The Playground football mode's map list as saved (its scene file read as text; empty if it has none).
        static List<string> PlaygroundFootballScenes()
        {
            var found = new List<string>();
            var lines = File.ReadAllLines(PlaygroundScenePath);
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim() != "mapScenes:") continue;
                var list = new List<string>();
                for (int j = i + 1; j < lines.Length && lines[j].TrimStart().StartsWith("- "); j++) list.Add(lines[j].Trim().Substring(2).Trim());
                if (list.Contains("Map_Football")) return list;
            }
            return found;
        }

        /// <summary>
        /// The football maps' upkeep, all in one: each pitch built again if its models changed (the stadium by
        /// UpdatePlayground), then every built one in the build and on the mode's list in <see cref="FootballScenes"/>' order.
        /// </summary>
        public static void BuildFootballMapsIfOutOfDate()
        {
            BuildFootballBeachIfOutOfDate();
            BuildFootballVolcanoIfOutOfDate();
            BuildFootballIceIfOutOfDate();
            BuildFootballThemesIfOutOfDate();
        }

        static void RegisterFootballThemes()
        {
            var builds = EditorBuildSettings.scenes.ToList();
            foreach (var scene in BuiltFootballScenes)
            {
                string path = $"{MapsFolder}/{scene}.unity";
                if (!File.Exists(path)) continue;
                var entry = builds.FirstOrDefault(b => b.path == path);
                if (entry == null) builds.Add(new EditorBuildSettingsScene(path, true));
                else entry.enabled = true;
            }
            EditorBuildSettings.scenes = builds.ToArray();
            if (!File.Exists(PlaygroundScenePath) || PlaygroundFootballScenes().SequenceEqual(BuiltFootballScenes)) return;
            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            SetMapScenes(playground, typeof(FootballMode), BuiltFootballScenes);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<FootballMode>(true))
                {
                    var so = new SerializedObject(mode);
                    so.FindProperty("mapScene").stringValue = string.Empty;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log("[CarParty] Football plays on: " + string.Join(", ", BuiltFootballScenes) + ".");
        }

        static void BuildFootballTheme(string theme, string sceneName)
        {
            string path = $"{MapsFolder}/{sceneName}.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ball = CreateFootballBall(FootballFieldCenter + Vector3.up * 2f);
            var football = BuildFootballStadium(FootballFieldCenter, ball, FootballThemeModel(theme));
            var stadium = football.frame.root;
            new GameObject(FootballThemePrefix + theme + " #" + FootballThemeStamp(theme));

            if (theme == "Beach")
                stadium.gameObject.AddComponent<DriftAtmosphere>().Configure(new Vector3(13f, -118f, 0f), new Color(1f, 0.72f, 0.5f), 1.65f,
                    new Color(0.96f, 0.76f, 0.62f), 0.0016f, new Color(0.6f, 0.68f, 0.88f),
                    new Color(0.62f, 0.66f, 0.9f), new Color(1f, 0.78f, 0.6f), new Color(0.75f, 0.62f, 0.48f), 1.05f);
            else NightCage(stadium, football.frame);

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
            SaveWithNetworkIds(scene, path);
            Debug.Log($"[CarParty] {sceneName} built from {FootballThemeModel(theme)}.");
        }

        // The street cage by night: a moonlit dark city, floodlights at the cage's corners aimed into the middle, neon
        // glowing pink and cyan along the long sides, the towers' windows lit.
        static void NightCage(Transform stadium, Transform frame)
        {
            stadium.gameObject.AddComponent<DriftAtmosphere>().Configure(new Vector3(38f, 55f, 0f), new Color(0.55f, 0.65f, 0.95f), 0.4f,
                new Color(0.04f, 0.05f, 0.1f), 0.0035f, new Color(0.03f, 0.04f, 0.09f),
                new Color(0.16f, 0.18f, 0.32f), new Color(0.2f, 0.14f, 0.24f), new Color(0.06f, 0.06f, 0.08f), 0.9f);
            var lights = new GameObject("Lights").transform;
            lights.SetParent(stadium, false);
            foreach (var marker in FindAllPrefixed(stadium, "MK_LIGHT_"))
            {
                var spot = new GameObject("Floodlight").AddComponent<Light>();
                spot.transform.SetParent(lights, true);
                spot.transform.position = marker.position;
                spot.transform.rotation = Quaternion.LookRotation(frame.position - marker.position + Vector3.down * 2f);
                spot.type = LightType.Spot;
                spot.spotAngle = 95f;
                spot.innerSpotAngle = 60f;
                spot.range = 80f;
                spot.intensity = 700f;
                spot.color = new Color(1f, 0.95f, 0.85f);
                spot.shadows = LightShadows.None;
            }
            foreach (var (z, colour) in new[] { (1f, new Color(1f, 0.25f, 0.85f)), (-1f, new Color(0.15f, 0.9f, 1f)) })
                for (int k = -1; k <= 1; k++)
                {
                    var neon = new GameObject("Neon glow").AddComponent<Light>();
                    neon.transform.SetParent(lights, false);
                    neon.transform.position = frame.TransformPoint(new Vector3(k * 16f, 9.5f, z * 24.5f));
                    neon.type = LightType.Point;
                    neon.range = 16f;
                    neon.intensity = 45f;
                    neon.color = colour;
                    neon.shadows = LightShadows.None;
                }

            // The neon and the city's windows glow: the palette lit by itself on them (a plain lit material: the
            // palette's own shader has one emission colour, not a map).
            var paletteTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            Material Glowing(string name, float strength)
            {
                string matPath = $"{Root}/Art/Arenas/Palette_Glow_{name}.mat";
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
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                EditorUtility.SetDirty(m);
                return m;
            }
            foreach (var r in stadium.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("DECO_neon")) r.sharedMaterial = Glowing("Neon", 3.5f);
                else if (r.name.StartsWith("BLD_city")) r.sharedMaterial = Glowing("City", 1.4f);
            }
        }
    }
}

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
    /// <summary>Map_Football_Fjord, built from the whole-scene model FootballIce.py (Art/Arenas/FootballIce.fbx).</summary>
    public static partial class PrototypeBuilder
    {
        const int FootballIceVersion = 1;
        const string FootballIceSceneName = "Map_Football_Fjord";
        const string FootballIceStampPrefix = "FootballIce #";
        // ball centre behind a goal is past 55 on X (box back at 53.7); inside the goal it cannot pass 52
        const float FootballIceGoalDepth = 3.5f;
        const float FootballIceBehindFrom = 53.4f;
        // penguin path in model space: half length, half width, corner radius, height
        static readonly Vector4 FootballIcePenguinPath = new(61.05f, 36.05f, 19.05f, -0.61f);

        static string FootballIceModelPath => $"{Root}/Art/Arenas/FootballIce.fbx";
        static string FootballIceScenePath => $"{MapsFolder}/{FootballIceSceneName}.unity";

        static string FootballIceStamp()
        {
            var bytes = File.Exists(FootballIceModelPath) ? File.ReadAllBytes(FootballIceModelPath) : new byte[0];
            return Hash128.Compute(System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes)) + "|v" + FootballIceVersion)
                .ToString().Substring(0, 10);
        }

        static bool FootballIceOutOfDate() =>
            File.Exists(FootballIceModelPath)
            && (!File.Exists(FootballIceScenePath) || !File.ReadAllText(FootballIceScenePath).Contains("m_Name: " + FootballIceStampPrefix + FootballIceStamp()));

        static bool FootballIceRegistered()
        {
            if (!EditorBuildSettings.scenes.Any(b => b.path == FootballIceScenePath && b.enabled)) return false;
            return !File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + FootballIceSceneName);
        }

        /// <summary>Rebuilds the fjord when its model changed and lists it for football mode.</summary>
        public static void BuildFootballIceIfOutOfDate()
        {
            bool due = FootballIceOutOfDate();
            bool unregistered = File.Exists(FootballIceModelPath) && !FootballIceRegistered();
            if (!due && !unregistered) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                if (due) BuildFootballIceScene();
                RegisterFootballIce();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Football/Rebuild Ice Fjord")]
        public static void BuildFootballIce()
        {
            BuildFootballIceScene();
            RegisterFootballIce();
        }

        static void RegisterFootballIce()
        {
            if (!File.Exists(FootballIceScenePath)) return;
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == FootballIceScenePath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(FootballIceScenePath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();
            if (!File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + FootballIceSceneName)) return;
            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<FootballMode>(true))
                {
                    var so = new SerializedObject(mode);
                    so.FindProperty("mapScene").stringValue = string.Empty;
                    var list = so.FindProperty("mapScenes");
                    bool has = false;
                    for (int i = 0; i < list.arraySize; i++) has |= list.GetArrayElementAtIndex(i).stringValue == FootballIceSceneName;
                    if (!has)
                    {
                        list.arraySize++;
                        list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = FootballIceSceneName;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log("[CarParty] Football plays on the ice fjord too.");
        }

        static void BuildFootballIceScene()
        {
            if (!File.Exists(FootballIceModelPath))
            {
                Debug.LogWarning($"[CarParty] {FootballIceModelPath} is missing: run ArtSource/Maps/_build/FootballIce.py first.");
                return;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ball = CreateFootballBall(FootballFieldCenter + Vector3.up * 2f);
            var football = BuildFootballStadium(FootballFieldCenter, ball, FootballIceModelPath);
            var root = football.frame.parent;
            new GameObject(FootballIceStampPrefix + FootballIceStamp());

            FootballIceFitFrame(football.frame, football.goalLine);
            FootballIceMaterials(root);
            FootballIceProps(root);
            FootballIceLights(root, football.frame);
            FootballIceLife(root);
            root.gameObject.AddComponent<FootballIceRink>().Configure(football.frame, new[] { ball, football.ball2 },
                football.goalLine, FootballIceGoalDepth, FootballIceBehindFrom);

            // world floor: big trigger far under the fjord (second ball's cavity is at -30)
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(root, false);
            kill.transform.position = football.frame.position + Vector3.down * 45f;
            kill.layer = 2; // Ignore Raycast
            var box = kill.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(700f, 10f, 700f);

            // blue hour of an arctic morning: sun just under the horizon (low cold faint light), blue-grey haze, snow-bounced ambient
            root.gameObject.AddComponent<DriftAtmosphere>().Configure(new Vector3(9f, -58f, 0f), new Color(0.6f, 0.7f, 1f), 0.6f,
                new Color(0.42f, 0.5f, 0.68f), 0.0011f, new Color(0.3f, 0.4f, 0.62f),
                new Color(0.44f, 0.54f, 0.84f), new Color(0.66f, 0.58f, 0.74f), new Color(0.56f, 0.64f, 0.8f), 1.1f);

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
            float frameScaleX = football.frame.localScale.x; // read before the save reopens the scene
            SaveWithNetworkIds(scene, FootballIceScenePath);
            Debug.Log($"[CarParty] {FootballIceSceneName} built (Buz Fiyordu): goal line {football.goalLine:0.0} m, frame X x{frameScaleX:0.000}.");
        }

        static float FootballIceModeGoalLine()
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

        // rink goal line is further out than the mode's: frame stretched so the mode's numbers land on it, posts put back at true size
        static void FootballIceFitFrame(Transform frame, float goalLine)
        {
            float modeLine = FootballIceModeGoalLine();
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

        static void FootballIceMaterials(Transform root)
        {
            var glass = FootballIceGlassMaterial();
            var glow = FootballIceGlowMaterial();
            var aurora = FootballIceAuroraMaterial();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.StartsWith("SOLID_FootballIceGlass"))
                {
                    r.sharedMaterial = glass;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else if (n.StartsWith("DECO_FootballIceLamps") || n.StartsWith("DECO_FootballIceWindows") || n.StartsWith("DECO_FootballIceSearchlightLens"))
                {
                    r.sharedMaterial = glow;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else if (n.StartsWith("DECO_FootballIceAurora"))
                {
                    r.sharedMaterial = aurora;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                else if (n.StartsWith("DECO_FootballIceCliffs") || n.StartsWith("WATER_") || n.StartsWith("DECO_FootballIceFjord"))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static Material FootballIceGlassMaterial()
        {
            string path = $"{Root}/Art/Arenas/FootballIce_Glass.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", new Color(0.8f, 0.93f, 1f, 0.16f));
            m.SetFloat("_Smoothness", 0.93f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material FootballIceGlowMaterial()
        {
            string path = $"{Root}/Art/Arenas/FootballIce_Glow.mat";
            var paletteTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", paletteTexture);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.2f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", paletteTexture);
            m.SetColor("_EmissionColor", Color.white * 2.4f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        // aurora: curtains carry UVs along and up; texture is green low turning violet high, soft at the foot, gone at the top
        static Material FootballIceAuroraMaterial()
        {
            string texPath = $"{Root}/Art/Arenas/FootballIce_Aurora.png";
            if (!File.Exists(texPath))
            {
                const int w = 64, h = 128;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var low = new Color(0.3f, 1f, 0.55f);
                var mid = new Color(0.25f, 0.9f, 0.85f);
                var high = new Color(0.62f, 0.35f, 1f);
                for (int y = 0; y < h; y++)
                {
                    float v = y / (h - 1f);
                    Color c = v < 0.45f ? Color.Lerp(low, mid, v / 0.45f) : Color.Lerp(mid, high, (v - 0.45f) / 0.55f);
                    float a = Mathf.SmoothStep(0f, 1f, v / 0.08f) * (1f - Mathf.SmoothStep(0f, 1f, (v - 0.35f) / 0.65f));
                    for (int x = 0; x < w; x++)
                    {
                        float u = x / (float)w;
                        float rays = 0.55f + 0.25f * Mathf.Sin(u * Mathf.PI * 2f * 3f) + 0.2f * Mathf.Sin(u * Mathf.PI * 2f * 7f + 1.3f);
                        var px = c;
                        px.a = Mathf.Clamp01(a * rays);
                        tex.SetPixel(x, y, px);
                    }
                }
                tex.Apply();
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
                if (AssetImporter.GetAtPath(texPath) is TextureImporter importer)
                {
                    importer.alphaIsTransparency = true;
                    importer.wrapModeU = TextureWrapMode.Repeat;
                    importer.wrapModeV = TextureWrapMode.Clamp;
                    importer.mipmapEnabled = true;
                    importer.SaveAndReimport();
                }
            }
            string path = $"{Root}/Art/Arenas/FootballIce_Aurora.mat";
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.5f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 50;
            EditorUtility.SetDirty(m);
            return m;
        }

        // reused King/Spleef pieces (Art/Party) at model markers, turned and scaled as the marker, a few cm sunk
        static void FootballIceProps(Transform root)
        {
            var palette = PaletteMaterial();
            var holder = new GameObject("Backdrop").transform;
            holder.SetParent(root, false);
            foreach (var (prefix, key) in new[]
                     {
                         ("MK_IGLOO_", "KingIceIgloo"), ("MK_SNOWMAN_", "KingIceSnowman"), ("MK_PINE_", "KingIcePine"), ("MK_BERG_", "SpleefIceberg"),
                     })
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{PartyArtFolder}/{key}.fbx");
                if (!asset)
                {
                    Debug.LogWarning($"[CarParty] Buz Fiyordu: Art/Resources/Party/{key}.fbx is missing; its places stay empty.");
                    continue;
                }
                foreach (var marker in FindAllPrefixed(root, prefix))
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                    PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    go.name = key;
                    go.transform.SetParent(holder, true);
                    go.transform.SetPositionAndRotation(marker.position, marker.rotation * go.transform.rotation);
                    go.transform.localScale = Vector3.Scale(go.transform.localScale, marker.lossyScale);
                    foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    var renderers = go.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in renderers) r.sharedMaterial = palette;
                    if (renderers.Length > 0)
                    {
                        var bounds = renderers[0].bounds;
                        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                        go.transform.position += Vector3.up * (marker.position.y - 0.05f - bounds.min.y);
                    }
                    foreach (var t in go.GetComponentsInChildren<Transform>(true)) MakeStatic(t.gameObject);
                }
            }
        }

        static void FootballIceLights(Transform root, Transform frame)
        {
            var lights = new GameObject("Lights").transform;
            lights.SetParent(root, false);
            foreach (var marker in FindAllPrefixed(root, "MK_LIGHT_"))
            {
                var spot = new GameObject("Floodlight").AddComponent<Light>();
                spot.transform.SetParent(lights, true);
                spot.transform.position = marker.position;
                Vector3 aim = frame.position + Vector3.Scale(marker.position - frame.position, new Vector3(0.25f, 0f, 0.25f)) + Vector3.down * 2f;
                spot.transform.rotation = Quaternion.LookRotation(aim - marker.position);
                spot.type = LightType.Spot;
                spot.spotAngle = 100f;
                spot.innerSpotAngle = 60f;
                spot.range = 95f;
                spot.intensity = 520f;
                spot.color = new Color(1f, 0.95f, 0.86f);
                spot.shadows = LightShadows.None;
            }
            var lamp = FindPrefixed(root, "DECO_FootballIceSearchlight");
            var lens = FindPrefixed(root, "DECO_FootballIceSearchlightLens");
            if (lamp)
            {
                Vector3 from = lens ? lens.GetComponent<Renderer>().bounds.center : lamp.position + Vector3.up * 1.25f;
                var beam = new GameObject("Searchlight").AddComponent<Light>();
                beam.transform.SetParent(lamp, true);
                beam.transform.position = from;
                beam.transform.rotation = Quaternion.LookRotation(frame.position + Vector3.down * 1f - from);
                beam.type = LightType.Spot;
                beam.spotAngle = 13f;
                beam.innerSpotAngle = 7f;
                beam.range = 190f;
                beam.intensity = 3200f;
                beam.color = new Color(1f, 0.97f, 0.88f);
                beam.shadows = LightShadows.None;
            }
            foreach (var marker in FindAllPrefixed(root, "MK_HUT_SMOKE_"))
            {
                var glow = new GameObject("Village glow").AddComponent<Light>();
                glow.transform.SetParent(lights, true);
                glow.transform.position = marker.position + Vector3.down * 3.5f + Vector3.forward * 0f;
                glow.type = LightType.Point;
                glow.range = 16f;
                glow.intensity = 30f;
                glow.color = new Color(1f, 0.78f, 0.45f);
                glow.shadows = LightShadows.None;
            }
            var smoke = FindPrefixed(root, "MK_SHIP_SMOKE");
            if (smoke)
                foreach (var offset in new[] { new Vector3(12f, -12f, 0f), new Vector3(-14f, -12f, 0f) })
                {
                    var deck = new GameObject("Deck light").AddComponent<Light>();
                    deck.transform.SetParent(lights, true);
                    deck.transform.position = smoke.position + offset;
                    deck.type = LightType.Point;
                    deck.range = 22f;
                    deck.intensity = 40f;
                    deck.color = new Color(1f, 0.85f, 0.6f);
                    deck.shadows = LightShadows.None;
                }
        }

        static void FootballIceLife(Transform root)
        {
            void Moving(Transform t)
            {
                if (!t) return;
                foreach (var c in t.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(c.gameObject, 0);
            }
            var searchlight = FindPrefixed(root, "DECO_FootballIceSearchlight");
            // the lens is a child of the lamp and FindPrefixed may find the lamp first, so look it up exactly
            searchlight = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "DECO_FootballIceSearchlight") ?? searchlight;
            var radar = FindPrefixed(root, "DECO_FootballIceRadar");
            var penguins = FindAllPrefixed(root, "DECO_FootballIcePenguin_");
            Moving(searchlight);
            Moving(radar);
            foreach (var p in penguins) Moving(p);
            var aurora = FindAllPrefixed(root, "DECO_FootballIceAurora").Select(t => t.GetComponent<Renderer>()).Where(r => r).ToArray();
            foreach (var r in aurora) Moving(r.transform);
            root.gameObject.AddComponent<FootballIceAmbience>().Configure(searchlight, radar, FindPrefixed(root, "MK_SHIP_SMOKE"),
                FindAllPrefixed(root, "MK_HUT_SMOKE_"), penguins, FootballIcePenguinPath, aurora);
        }
    }
}

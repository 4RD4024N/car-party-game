using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Cameras;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// SAVAŞ YARIŞI "Pamukkale Travertenleri" (docs/MapPlan.md 3.5 #2): Map_Combat_Travertine, white travertine terraces and
    /// turquoise pools on a golden afternoon, the whole track in one model (ArtSource/Maps/_build/CombatTravertine.py).
    /// One lap of about 4.6 km: the start straight, sweepers and an ess out along the lowest terraces to the east hairpin,
    /// esses back west up the terraces to the west hairpin, contour sweepers east, up the east flank onto the top, down
    /// onto leg 3 with the causeway split and the ancient arch at the crest, then the long cliff descent above the lake.
    /// 20 gates about 240 m apart (none inside the split).
    /// <list type="bullet">
    /// <item>The model by its prefixes: ROAD_/SOLID_ collide, COL_ the invisible walls (8 m over the road) and the pools'
    /// beds, on Ignore Raycast so weapons and the ground probes never meet them; terraces and land have no colliders.</item>
    /// <item>A <see cref="RaceTrackSet"/> with this one track, handed to the Playground's <see cref="CombatRaceMode"/>
    /// through <see cref="MapLinks"/>: gates on MK_GATE_, grid on MK_SPAWN_, MK_FALL_Y 10 m under the lowest road, the bots'
    /// line from ArtSource/Tracks/CombatTravertine.path.json.</item>
    /// <item><see cref="CombatTravertineShow"/>: the pools (MK_POOL_gg_kk) put a car back at its last gate; steam, glints,
    /// gliders, splashes. The causeway (MK_ROUTE_) counts as on the route, though the bots keep to the main road.</item>
    /// </list>
    /// Model coordinates in Unity are (-x, z, -y) of Blender's, so the sun comes from Blender's south-west: onto the
    /// terraces, which face south, from the cliff road's side.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int CombatTravertineVersion = 2;
        const string CombatTravertineSceneName = "Map_Combat_Travertine";
        const string CombatTravertineTrackName = "Pamukkale Travertenleri";
        const string CombatTravertineStampPrefix = "Combat Travertine #";
        const string CombatTravertineKey = "CombatTravertine";
        const string CombatTravertineFolder = Root + "/Art/Arenas/CombatTravertineGenerated";
        static readonly Vector3 CombatTravertineAt = new(4200f, 0f, -4200f);
        // The track's middle in Unity's axes, off the root (Blender's -170, -150).
        static readonly Vector3 CombatTravertineMiddle = new(170f, 0f, 150f);
        static readonly Vector3 CombatTravertineSunAngles = new(26f, 215f, 0f);
        const float CombatTravertineSkyRadius = 1450f;
        const float CombatTravertineFogDensity = 0.00045f;
        const string CombatTravertineModelPath = Root + "/Art/Arenas/" + CombatTravertineKey + ".fbx";
        static string CombatTravertineScenePath => $"{MapsFolder}/{CombatTravertineSceneName}.unity";
        static string CombatTravertinePathFile => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", "Tracks", CombatTravertineKey + ".path.json"));

        static string CombatTravertineStamp()
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            var text = new System.Text.StringBuilder("v" + CombatTravertineVersion + "|");
            if (File.Exists(CombatTravertineModelPath)) text.Append(System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(CombatTravertineModelPath))));
            if (File.Exists(CombatTravertinePathFile)) text.Append(System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(CombatTravertinePathFile))));
            return Hash128.Compute(text.ToString()).ToString().Substring(0, 10);
        }

        static bool CombatTravertineOutOfDate() =>
            File.Exists(CombatTravertineModelPath)
            && (!File.Exists(CombatTravertineScenePath) || !File.ReadAllText(CombatTravertineScenePath).Contains("m_Name: " + CombatTravertineStampPrefix + CombatTravertineStamp()));

        static bool CombatTravertineRegistered()
        {
            if (!EditorBuildSettings.scenes.Any(b => b.path == CombatTravertineScenePath && b.enabled)) return false;
            return !File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + CombatTravertineSceneName);
        }

        /// <summary>The upkeep: the map built again when its model changed, and put on the combat race's map list.</summary>
        public static void BuildCombatTravertineIfOutOfDate()
        {
            bool due = CombatTravertineOutOfDate();
            bool unregistered = File.Exists(CombatTravertineModelPath) && !CombatTravertineRegistered();
            if (!due && !unregistered) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                if (due) BuildCombatTravertineScene();
                RegisterCombatTravertine();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Combat/Rebuild Pamukkale")]
        public static void BuildCombatTravertine()
        {
            BuildCombatTravertineScene();
            RegisterCombatTravertine();
        }

        static void RegisterCombatTravertine()
        {
            if (!File.Exists(CombatTravertineScenePath)) return;
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == CombatTravertineScenePath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(CombatTravertineScenePath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();
            if (!File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + CombatTravertineSceneName)) return;
            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<CombatRaceMode>(true))
                {
                    var so = new SerializedObject(mode);
                    so.FindProperty("mapScene").stringValue = string.Empty;
                    var list = so.FindProperty("mapScenes");
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = CombatTravertineSceneName;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log($"[CarParty] The combat race plays on {CombatTravertineTrackName} too.");
        }

        static void BuildCombatTravertineScene()
        {
            if (!File.Exists(CombatTravertineModelPath))
            {
                Debug.LogWarning("[CarParty] Art/Arenas/CombatTravertine.fbx is missing: run ArtSource/Maps/_build/CombatTravertine.py first.");
                return;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CombatTravertineEnsureFolder(CombatTravertineFolder);

            var top = new GameObject(CombatTravertineStampPrefix + CombatTravertineStamp());
            var model = InstantiatePrefixedModel(CombatTravertineModelPath, CombatTravertineKey, CombatTravertineAt).transform;
            model.SetParent(top.transform, true);
            CombatTravertineDress(model);
            Physics.SyncTransforms();

            // The track: as a race track's, from this model's markers.
            var markers = FindAllPrefixed(model, "MK_GATE_");
            var poses = markers.Select(m =>
            {
                var forward = Vector3.ProjectOnPlane(m.forward, Vector3.up);
                return new Pose(m.position, forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity);
            }).ToArray();
            var halfWidths = poses.Select(p => GateHalfWidth(p, model)).ToArray();
            var arches = BuildRaceGates("RaceGates_" + CombatTravertineKey, poses, halfWidths);
            arches.gates[0].parent.SetParent(top.transform, true);
            var spawns = FindAllPrefixed(model, "MK_SPAWN_");
            var fall = FindPrefixed(model, "MK_FALL_Y");
            float fallY = fall ? fall.position.y : -10f;
            var path = LoadTrackPath(CombatTravertineKey, markers.Select(m => m.position).ToArray());
            var gatePathIndex = arches.gates.Select(g => ClosestIndex(path, g.position)).ToArray();

            var set = top.AddComponent<RaceTrackSet>();
            var so = new SerializedObject(set);
            var list = so.FindProperty("tracks");
            list.arraySize = 1;
            var element = list.GetArrayElementAtIndex(0);
            element.FindPropertyRelative("name").stringValue = CombatTravertineTrackName;
            AssignArray(element.FindPropertyRelative("gates"), arches.gates);
            var widths = element.FindPropertyRelative("gateHalfWidths");
            widths.arraySize = halfWidths.Length;
            for (int i = 0; i < halfWidths.Length; i++) widths.GetArrayElementAtIndex(i).floatValue = halfWidths[i];
            AssignArray(element.FindPropertyRelative("banners"), arches.banners);
            AssignArray(element.FindPropertyRelative("spawns"), spawns);
            element.FindPropertyRelative("fallY").floatValue = fallY;
            var line = element.FindPropertyRelative("path");
            line.arraySize = path.Length;
            for (int i = 0; i < path.Length; i++) line.GetArrayElementAtIndex(i).vector3Value = path[i];
            var gateIndex = element.FindPropertyRelative("gatePathIndex");
            gateIndex.arraySize = gatePathIndex.Length;
            for (int i = 0; i < gatePathIndex.Length; i++) gateIndex.GetArrayElementAtIndex(i).intValue = gatePathIndex[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            var causeway = FindAllPrefixed(model, "MK_ROUTE_").Select(m => m.position);
            var sky = CombatTravertineSky(top.transform);
            CombatTravertineShowOn(top, model, path.Concat(causeway).ToArray(), sky);

            // Far under everything: the show and the race's fall height (10 m under the lowest road) have caught whatever could get there.
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(top.transform, false);
            kill.transform.position = CombatTravertineAt + Vector3.down * 45f + CombatTravertineMiddle;
            kill.layer = 2; // Ignore Raycast
            var killBox = kill.AddComponent<BoxCollider>();
            killBox.isTrigger = true;
            killBox.size = new Vector3(3200f, 10f, 3200f);

            // Golden afternoon: the sun 26 degrees up, long warm shadows across white stone, a thin honey haze.
            var fog = new Color(0.96f, 0.84f, 0.66f);
            var ambientSky = new Color(0.62f, 0.72f, 0.92f);
            var ambientEquator = new Color(1f, 0.86f, 0.68f);
            var ambientGround = new Color(0.56f, 0.5f, 0.42f);
            var airHolder = new GameObject("Atmosphere");
            airHolder.transform.SetParent(top.transform, false);
            airHolder.transform.position = CombatTravertineAt + CombatTravertineMiddle;
            var atmosphere = airHolder.AddComponent<DriftAtmosphere>();
            atmosphere.Configure(CombatTravertineSunAngles, new Color(1f, 0.82f, 0.56f), 1.9f, fog, CombatTravertineFogDensity, new Color(0.62f, 0.74f, 0.9f),
                ambientSky, ambientEquator, ambientGround, 1f);
            atmosphere.Within(1500f).ClearToSky();

            // The scene's own lighting settings (seen while editing it alone; in play the DriftAtmosphere sets them).
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = CombatTravertineFogDensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.skybox = null;

            string modeType = $"{typeof(CombatRaceMode).FullName}, {typeof(CombatRaceMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = modeType, field = "tracks", values = new Object[] { set } },
            });
            EditorUtility.SetDirty(links);

            CombatTravertineCheck(spawns, path, arches.gates, gatePathIndex, fallY);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, CombatTravertineScenePath);
            Debug.Log($"[CarParty] {CombatTravertineSceneName} built ({CombatTravertineTrackName}): {arches.gates.Length} gates, {spawns.Length} starts, " +
                      $"{path.Length} path points, falls below {fallY:0.0}.");
        }

        /// <summary>
        /// Past the prefixes: the invisible walls and beds out of the way of rays, what moves off the static batch, nothing
        /// far away or see-through casting shadows, the water glossy.
        /// </summary>
        static void CombatTravertineDress(Transform model)
        {
            var water = CreateMaterial("CombatTravertineWater", Color.white, 0.82f);
            water.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            EditorUtility.SetDirty(water);

            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                string name = t.name;
                var renderer = t.GetComponent<Renderer>();
                if (name.StartsWith("COL_"))
                {
                    t.gameObject.layer = 2; // Ignore Raycast: the wheels' mask has it (all layers), rockets' and mines' probes do not
                    t.gameObject.AddComponent<CameraPassThrough>();
                }
                else if (name.StartsWith("WATER_"))
                {
                    if (renderer)
                    {
                        renderer.sharedMaterial = water;
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
                else if (name.StartsWith("DECO_CombatTravertineSteam") || name.StartsWith("DECO_CombatTravertineGlint")
                         || name.StartsWith("DECO_CombatTravertineSplash") || name.StartsWith("DECO_CombatTravertineGlider"))
                {
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                    if (renderer && !name.Contains("Glider"))
                    {
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        renderer.receiveShadows = false;
                    }
                }
                else if (renderer && (name.StartsWith("BLD_CombatTravertineFarHills") || name.StartsWith("BLD_CombatTravertineLand")))
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        static void CombatTravertineShowOn(GameObject top, Transform model, Vector3[] route, Transform sky)
        {
            // The outlines: MK_POOL_gg_kk, by name: pool gg's point kk, at its water's height.
            var points = new List<Vector3>();
            var starts = new List<int>();
            var surfaces = new List<float>();
            string current = null;
            foreach (var marker in FindAllPrefixed(model, "MK_POOL_"))
            {
                string pool = marker.name.Substring("MK_POOL_".Length, 2);
                if (pool != current)
                {
                    current = pool;
                    starts.Add(points.Count);
                    surfaces.Add(marker.position.y);
                }
                points.Add(marker.position);
            }
            Transform[] Part(string prefix) => FindAllPrefixed(model, prefix);
            top.AddComponent<CombatTravertineShow>().Configure(points.ToArray(), starts.ToArray(), surfaces.ToArray(), route,
                Part("DECO_CombatTravertineSteam"), Part("DECO_CombatTravertineGlint"), Part("DECO_CombatTravertineSplash"), Part("DECO_CombatTravertineGlider"), sky);
        }

        static string CombatTravertineSkyPath => $"{CombatTravertineFolder}/Sky.png";

        /// <summary>The dome's picture, Sky.png: warm at the horizon, blue overhead, the sun's glow, thin high streaks.</summary>
        internal static void CombatTravertineSkyTexture()
        {
            Vector3 sun = (Quaternion.Euler(CombatTravertineSunAngles) * Vector3.back).normalized;
            float sunAz = Mathf.Atan2(sun.z, sun.x) * Mathf.Rad2Deg, sunV = Mathf.Asin(sun.y) / (Mathf.PI * 0.5f);

            const int w = 2048, h = 1024; // the dome all round: 512 wide was a blur
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            Color[] stops = { new(1f, 0.82f, 0.56f), new(1f, 0.88f, 0.68f), new(0.86f, 0.87f, 0.8f), new(0.52f, 0.7f, 0.88f), new(0.3f, 0.5f, 0.8f) };
            float[] at = { 0f, 0.07f, 0.2f, 0.45f, 1f };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w, v = y / (float)(h - 1);
                    int s = 0;
                    while (s < at.Length - 2 && v > at[s + 1]) s++;
                    Color c = Color.Lerp(stops[s], stops[s + 1], Mathf.InverseLerp(at[s], at[s + 1], v));
                    float off = Mathf.Abs(Mathf.DeltaAngle(u * 360f, sunAz)) * Mathf.Deg2Rad;
                    float dv = v - sunV;
                    c += new Color(1f, 0.7f, 0.36f) * (0.5f * Mathf.Exp(-(off * off + dv * dv * 6f) / 0.16f));
                    // Thin high streaks, tiling round the horizon.
                    float noise = Mathf.PerlinNoise(Mathf.Cos(u * Mathf.PI * 2f) * 3f + 5f + v * 2f, Mathf.Sin(u * Mathf.PI * 2f) * 3f + v * 26f);
                    float cloud = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 0.76f, noise)) * Mathf.InverseLerp(0.05f, 0.14f, v) * (1f - Mathf.InverseLerp(0.4f, 0.7f, v));
                    c = Color.Lerp(c, new Color(1f, 0.93f, 0.8f), cloud * 0.6f);
                    c += Dither(x, y);
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            string texPath = CombatTravertineSkyPath;
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(texPath) is TextureImporter importer)
            {
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
        }

        /// <summary>A dome the show keeps round the camera: warm at the horizon, blue overhead, the sun's glow and disc.</summary>
        static Transform CombatTravertineSky(Transform parent)
        {
            Vector3 sun = (Quaternion.Euler(CombatTravertineSunAngles) * Vector3.back).normalized;
            CombatTravertineSkyTexture();
            string texPath = CombatTravertineSkyPath;

            Material Unlit(string name, Color colour, Texture2D map = null)
            {
                string path = $"{CombatTravertineFolder}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m)
                {
                    m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                    AssetDatabase.CreateAsset(m, path);
                }
                m.SetColor("_BaseColor", colour);
                if (map) m.SetTexture("_BaseMap", map);
                m.SetFloat("_Cull", (float)CullMode.Off);
                EditorUtility.SetDirty(m);
                return m;
            }

            const int around = 48, up = 10;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            void Add(Vector3 v, Vector2 uv)
            {
                vertices.Add(v);
                uvs.Add(uv);
            }
            Vector3 Point(int k, int e)
            {
                float az = k * Mathf.PI * 2f / around, el = e * (Mathf.PI * 0.5f) / up;
                return new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Sin(az)) * CombatTravertineSkyRadius;
            }
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 t0, Vector2 t1, Vector2 t2, Vector2 t3)
            {
                int b = vertices.Count;
                Add(p0, t0);
                Add(p1, t1);
                Add(p2, t2);
                Add(p3, t3);
                triangles.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            for (int k = 0; k < around; k++)
            {
                float u0 = k / (float)around, u1 = (k + 1) / (float)around;
                // A skirt down past the hills' feet.
                Quad(Point(k, 0) + Vector3.down * 120f, Point(k + 1, 0) + Vector3.down * 120f, Point(k + 1, 0), Point(k, 0),
                    new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 0f), new Vector2(u0, 0f));
                for (int e = 0; e < up; e++)
                {
                    float v0 = e / (float)up, v1 = (e + 1) / (float)up;
                    Quad(Point(k, e), Point(k + 1, e), Point(k + 1, e + 1), Point(k, e + 1),
                        new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
                }
            }
            var dome = CombatTravertineMesh("Sky", vertices, uvs, triangles);

            vertices.Clear();
            uvs.Clear();
            triangles.Clear();
            Vector3 centre = sun * (CombatTravertineSkyRadius - 25f);
            Vector3 side = Vector3.Cross(Vector3.up, sun).normalized, top = Vector3.Cross(sun, side).normalized;
            Add(centre, Vector2.zero);
            for (int k = 0; k <= 20; k++)
            {
                float a = k * Mathf.PI * 2f / 20f;
                Add(centre + (side * Mathf.Cos(a) + top * Mathf.Sin(a)) * 52f, Vector2.zero);
                if (k > 0) triangles.AddRange(new[] { 0, k, k + 1 });
            }
            var disc = CombatTravertineMesh("SunDisc", vertices, uvs, triangles);

            var sky = CombatTravertineRenderer("Sky", parent, dome, Unlit("Sky", Color.white, AssetDatabase.LoadAssetAtPath<Texture2D>(texPath)));
            sky.position = CombatTravertineAt + CombatTravertineMiddle;
            CombatTravertineRenderer("Sun", sky, disc, Unlit("SunDisc", new Color(1f, 0.9f, 0.66f)));
            return sky;
        }

        static Transform CombatTravertineRenderer(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        static Mesh CombatTravertineMesh(string name, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
        {
            string path = $"{CombatTravertineFolder}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>The numbers that must hold, checked once there is physics to ask (no playtest behind this map).</summary>
        static void CombatTravertineCheck(Transform[] spawns, Vector3[] path, Transform[] gates, int[] gatePathIndex, float fallY)
        {
            Physics.SyncTransforms();
            var problems = new List<string>();
            bool OnRoad(Vector3 p)
            {
                foreach (var hit in Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.collider.name.StartsWith("ROAD_")) return true;
                return false;
            }
            if (spawns.Length < 8) problems.Add($"{spawns.Length} starts");
            foreach (var spawn in spawns)
                if (!OnRoad(spawn.position)) problems.Add($"{spawn.name} not on the road");
            if (path.Length == 0) problems.Add("no centre line");
            int off = path.Count(p => !OnRoad(p));
            if (off > 0) problems.Add($"{off} of {path.Length} centre line points not on the road");
            if (gates.Length == 0 || gatePathIndex.Length != gates.Length) problems.Add("gates and path do not match");
            // Against the line itself, not its nearest point: the points are up to 9 m apart, so a gate on the line can be 4.5 m from one.
            for (int i = 0; i < gatePathIndex.Length && path.Length > 1; i++)
            {
                int at = gatePathIndex[i];
                Vector3 gate = gates[i].position, here = path[at];
                float Off(Vector3 next)
                {
                    Vector3 along = next - here;
                    float t = along.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(gate - here, along) / along.sqrMagnitude) : 0f;
                    return Vector3.Distance(gate, here + along * t);
                }
                if (Mathf.Min(Off(path[(at + 1) % path.Length]), Off(path[(at + path.Length - 1) % path.Length])) > 3f) problems.Add($"gate {i} off the line");
            }
            if (path.Length > 0 && fallY >= path.Min(p => p.y)) problems.Add("the fall height is over the road");
            if (problems.Count > 0) Debug.LogError($"[CarParty] {CombatTravertineSceneName}: " + string.Join("; ", problems));
        }

        static void CombatTravertineEnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            CombatTravertineEnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
    }
}

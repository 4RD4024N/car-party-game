using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = System.Random;
using Track = CarParty.EditorTools.DriftPortBuilder.Track;
using MeshBuilder = CarParty.EditorTools.DriftPortBuilder.MeshBuilder;
using Kit = CarParty.EditorTools.DriftPortBuilder.Kit;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Builds the drift mode's canyon (its Pass theme is no longer listed: Map_Drift_Pass is now DriftTeaBuilder's) round its course (<see cref="DriftCourses"/>), as the port's builder
    /// does its harbour:
    /// <list type="bullet">
    /// <item><b>Map_Drift_Pass</b> - a mountain pass at golden hour: the road on a high meadow, steel guardrails either
    /// side, pines up the slopes, rock and snow on the peaks round it, an alpine lake with a jetty and cabins, the
    /// paddock and grandstands by the start.</item>
    /// <item><b>Map_Drift_Canyon</b> - a red canyon in the afternoon heat: the course on a dry lakebed walled in by
    /// terraced red cliffs and buttes, jersey barriers with tyre walls at the corners, scrub, cacti and boulders, dust
    /// devils turning out on the flats, a water tower and the event's camp.</item>
    /// </list>
    /// The land is a Unity terrain (its height, its painted layers - grass, rock, gravel, snow; sand, red rock, dirt -
    /// and its trees and boulders) shaped round the same line the mode scores on, so the two always agree. Kept up by the
    /// project's upkeep: each scene's root is named after its course and this builder (<see cref="Stamp"/>); when
    /// either changes, that map is built again by itself, and the drift mode is told of both maps.
    /// </summary>
    public static class DriftMapBuilder
    {
        /// <summary>Raise when the builder makes the maps differently: they are built again.</summary>
        const int Version = 3;
        static readonly Vector3 Center = new(-1400f, 300f, -2600f);
        const string ScenesFolder = "Assets/_Game/Scenes/Maps";
        const string Art = "Assets/_Game/Art/Drift";
        const string Surfaces = "Assets/_Game/Art/Surfaces";
        const string PlaygroundPath = "Assets/_Game/Scenes/Playground.unity";

        enum Theme { Pass, Canyon }

        sealed class Spec
        {
            public DriftCourse course;
            public Theme theme;
            public string title;
            public string ScenePath => $"{ScenesFolder}/{course.Scene}.unity";
            public string Folder => $"{Art}/{theme}Generated";
            public string RootPrefix => title + " #";
            public string Stamp => Hash128.Compute(course.Signature + "|" + theme + "|v" + Version).ToString().Substring(0, 10);
        }

        static readonly Spec[] Specs =
        {
            // Map_Drift_Pass is DriftTeaBuilder's now (Rize's tea gardens): listed here, this one would build over it.
            new() { course = DriftCourses.Canyon, theme = Theme.Canyon, title = "Drift Canyon" },
        };

        // ================= Upkeep =================

        static bool OutOfDate(Spec spec) =>
            !File.Exists(spec.ScenePath) || !File.ReadAllText(spec.ScenePath).Contains("m_Name: " + spec.RootPrefix + spec.Stamp);

        /// <summary>The upkeep: each map built again if out of date (the scenes open before put back after), both registered.</summary>
        public static void BuildIfOutOfDate()
        {
            var due = Specs.Where(OutOfDate).ToList();
            bool unregistered = !Registered();
            if (due.Count == 0 && !unregistered) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (var spec in due)
                {
                    Build(spec);
                    Debug.Log($"[CarParty] {spec.course.Scene} built round its drift course.");
                }
                Register();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Drift/Rebuild Canyon Map", priority = 41)]
        public static void BuildAll()
        {
            foreach (var spec in Specs) Build(spec);
            Register();
        }

        /// <summary>From the command line: both maps built and pictured into DRIFT_SHOTS (or Recordings/DriftMaps).</summary>
        public static void BuildAndCapture()
        {
            BuildAll();
            string folder = Environment.GetEnvironmentVariable("DRIFT_SHOTS");
            if (string.IsNullOrEmpty(folder)) folder = "Recordings/DriftMaps";
            foreach (var spec in Specs)
            {
                EditorSceneManager.OpenScene(spec.ScenePath, OpenSceneMode.Single);
                Capture(spec, Path.Combine(folder, spec.theme.ToString()));
            }
        }

        static string[] DriftScenes => DriftCourses.All.Select(c => c.Scene).ToArray();

        static bool Registered()
        {
            var builds = EditorBuildSettings.scenes;
            if (Specs.Any(s => builds.All(b => b.path != s.ScenePath || !b.enabled))) return false;
            if (!File.Exists(PlaygroundPath)) return true;
            string text = File.ReadAllText(PlaygroundPath);
            return Specs.All(s => text.Contains("- " + s.course.Scene));
        }

        /// <summary>The maps in the build, and in the Playground's drift mode (its map one of the three).</summary>
        static void Register()
        {
            var builds = EditorBuildSettings.scenes.ToList();
            foreach (var spec in Specs)
            {
                var entry = builds.FirstOrDefault(b => b.path == spec.ScenePath);
                if (entry == null) builds.Add(new EditorBuildSettingsScene(spec.ScenePath, true));
                else entry.enabled = true;
            }
            EditorBuildSettings.scenes = builds.ToArray();

            if (!File.Exists(PlaygroundPath) || Specs.All(s => File.ReadAllText(PlaygroundPath).Contains("- " + s.course.Scene))) return;
            var scene = EditorSceneManager.OpenScene(PlaygroundPath, OpenSceneMode.Single);
            var mode = Object.FindFirstObjectByType<DriftMode>(FindObjectsInactive.Include);
            if (!mode) return;
            var so = new SerializedObject(mode);
            var scenes = so.FindProperty("mapScenes");
            var names = DriftScenes;
            scenes.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++) scenes.GetArrayElementAtIndex(i).stringValue = names[i];
            so.FindProperty("mapScene").stringValue = string.Empty;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[CarParty] The drift mode now plays on the port, the pass and the canyon.");
        }

        // ================= The build =================

        // The road across, metres out from the middle line: tarmac to the barrier, a verge behind it.
        sealed class Road
        {
            public readonly float half, edge, verge;
            public Road(DriftCourse course)
            {
                half = course.Width * 0.5f;
                edge = half + 0.6f;
                verge = edge + 4.5f;
            }
        }

        static void Build(Spec spec)
        {
            Scene scene = File.Exists(spec.ScenePath)
                ? EditorSceneManager.OpenScene(spec.ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects())
                if (go.name != "MapLinks") Object.DestroyImmediate(go);
            EnsureFolder(spec.Folder);
            EnsureFolder(spec.Folder + "/Vegetation");

            var root = new GameObject(spec.RootPrefix + spec.Stamp).transform;
            root.position = Center;
            var kit = new Kit();
            var look = new Look(spec);
            var track = new Track(spec.course.Line3(3f));
            var road = new Road(spec.course);
            var land = new Land(spec, track, road);
            if (spec.course.HasElevation)
            {
                float steepest = 0f, low = float.MaxValue, high = float.MinValue;
                for (int i = 0; i < track.Count; i++)
                {
                    int j = (i + 5) % track.Count;
                    float run = Vector2.Distance(new Vector2(track.p[i].x, track.p[i].z), new Vector2(track.p[j].x, track.p[j].z));
                    steepest = Mathf.Max(steepest, Mathf.Abs(track.p[j].y - track.p[i].y) / Mathf.Max(run, 0.1f));
                    low = Mathf.Min(low, track.p[i].y);
                    high = Mathf.Max(high, track.p[i].y);
                }
                Debug.Log($"[CarParty] {spec.course.Scene}: the road from {low:0.0} to {high:0.0} m, steepest {steepest * 100f:0.0}%.");
            }

            Tarmac(root, track, road, kit, look);
            if (spec.theme == Theme.Pass) Guardrails(root, track, road, kit, look);
            else JerseyWalls(root, track, road, kit);
            Markings(root, track, road, spec.course, kit);
            // The paddock and the crowds' banks first: they tell the land where to stay flat.
            Paddock(root, spec, track, road, land, kit, look);
            Trackside(root, spec, track, road, land, kit, look);
            BuildTerrain(root, spec, land, look);
            Horizon(root, spec, kit, look);
            if (spec.theme == Theme.Pass)
            {
                Lakeside(root, land, kit, look);
                PassLife(root, spec, track, road, land, kit, look);
            }
            else CanyonLife(root, spec, land, kit, look);
            Marshals(root, spec, track, road);
            Atmosphere(root, spec);

            MarkStatic(root);
            kit.Save(spec.Folder + "/Meshes.asset");
            ApplySceneLook(spec);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, spec.ScenePath);
        }

        // Everything that never moves batched together (static batching): all but the moving things (and what they
        // carry), the particles and the terrain.
        static void MarkStatic(Transform root)
        {
            var moving = new HashSet<Transform>();
            foreach (var b in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (b is PortGulls or PortSway or PortCheer or DriftSpin or DriftWave or DriftPumpjack or DriftCableway or DriftTumbleweeds
                    or DriftWander or DriftOrbit)
                    moving.Add(b.transform);
            int marked = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == root || t.GetComponent<ParticleSystem>() || t.GetComponent<Terrain>()) continue;
                bool under = false;
                for (var x = t; x && x != root; x = x.parent)
                    if (moving.Contains(x)) { under = true; break; }
                if (under) continue;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                marked++;
            }
            Debug.Log($"[CarParty] {root.name}: {marked} still objects batched.");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        // ================= Materials =================

        /// <summary>The map's own materials (into its Generated folder): verge, steel, the vegetation's, the rocks', water.</summary>
        sealed class Look
        {
            readonly string folder;
            public readonly Material Verge, Steel, Post, Bark, Needles, NeedlesDark, Rock, Scrub, Cactus, Wood, Roof, Timber, Tyre, Horizon, Water, Slab, Tank;

            public Look(Spec spec)
            {
                folder = spec.Folder;
                bool pass = spec.theme == Theme.Pass;
                Verge = Surface("Verge", pass ? "Gravel" : "Dirt", pass ? new Color(0.78f, 0.76f, 0.72f) : new Color(0.86f, 0.7f, 0.56f), 0.12f);
                Steel = Paint("Guardrail_Steel", new Color(0.72f, 0.74f, 0.76f), 0.6f, 0.75f);
                Post = Paint("Guardrail_Post", new Color(0.32f, 0.33f, 0.35f), 0.4f, 0.5f);
                Bark = Paint("Bark", new Color(0.3f, 0.21f, 0.14f), 0.1f);
                Needles = Paint("Needles", new Color(0.12f, 0.3f, 0.16f), 0.15f);
                NeedlesDark = Paint("Needles_Dark", new Color(0.08f, 0.22f, 0.14f), 0.15f);
                Rock = Surface("Rock", "RockCliff", pass ? new Color(0.62f, 0.62f, 0.64f) : new Color(0.78f, 0.42f, 0.28f), 0.1f, 0.25f);
                Scrub = Paint("Scrub", new Color(0.42f, 0.36f, 0.22f), 0.1f);
                Cactus = Paint("Cactus", new Color(0.24f, 0.42f, 0.24f), 0.25f);
                Wood = Surface("Wood", "WoodPlanks", new Color(0.72f, 0.58f, 0.44f), 0.15f, 0.5f);
                Roof = Paint("Roof", new Color(0.36f, 0.16f, 0.12f), 0.3f);
                Timber = Paint("Timber", new Color(0.46f, 0.32f, 0.2f), 0.15f);
                Tyre = Paint("Tyre", new Color(0.06f, 0.06f, 0.07f), 0.2f);
                Horizon = Paint("Horizon", pass ? new Color(0.36f, 0.42f, 0.46f) : new Color(0.62f, 0.36f, 0.24f), 0.05f);
                Slab = Surface("Paddock", "Concrete", new Color(0.7f, 0.69f, 0.66f), 0.2f);
                Tank = Paint("Tank", new Color(0.78f, 0.78f, 0.74f), 0.4f, 0.4f);
                if (pass)
                {
                    // The port's sea, still and clear: an alpine lake.
                    var sea = AssetDatabase.LoadAssetAtPath<Material>($"{Art}/PortGenerated/DriftWater.mat");
                    string path = $"{folder}/LakeWater.mat";
                    Water = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (!Water && sea)
                    {
                        Water = new Material(sea);
                        AssetDatabase.CreateAsset(Water, path);
                    }
                    if (Water)
                    {
                        Water.SetColor("_DeepColor", new Color(0.02f, 0.12f, 0.16f));
                        Water.SetColor("_ShallowColor", new Color(0.08f, 0.32f, 0.34f));
                        Water.SetColor("_SkyZenith", new Color(0.5f, 0.62f, 0.8f));
                        Water.SetFloat("_WaveHeight", 0.04f);
                        Water.SetFloat("_WaveLength", 8f);
                        Water.SetFloat("_RippleStrength", 0.35f);
                        Water.SetFloat("_ShoreFoam", 0.2f);
                        Water.SetFloat("_CrestFoam", 0f);
                        EditorUtility.SetDirty(Water);
                    }
                }
            }

            public Material Paint(string name, Color color, float smoothness, float metallic = 0f)
            {
                string path = $"{folder}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m)
                {
                    m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(m, path);
                }
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Smoothness", smoothness);
                m.SetFloat("_Metallic", metallic);
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                return m;
            }

            // A lit material with one of Art/Surfaces' textures (its colour and normal), tinted, tiling every 1/scale m.
            Material Surface(string name, string surface, Color tint, float smoothness, float scale = 0.33f)
            {
                var m = Paint(name, tint, smoothness);
                var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Surfaces}/{surface}/{surface}_BaseColor.png");
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Surfaces}/{surface}/{surface}_Normal.png");
                if (albedo) m.SetTexture("_BaseMap", albedo);
                if (normal)
                {
                    m.SetTexture("_BumpMap", normal);
                    m.EnableKeyword("_NORMALMAP");
                }
                m.SetTextureScale("_BaseMap", Vector2.one * scale * 3f);
                EditorUtility.SetDirty(m);
                return m;
            }
        }

        // ================= The road =================

        static void Tarmac(Transform root, Track t, Road r, Kit kit, Look look)
        {
            var tarmac = new MeshBuilder();
            DriftPortBuilder.Strip(tarmac, t, -r.edge, r.edge, 0f, 0f, 8f, _ => Vector3.up);
            var mesh = kit.Mesh(tarmac, "Road");
            var go = DriftPortBuilder.Renderer(root, "Course tarmac", mesh, kit.Asphalt, ShadowCastingMode.Off);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;

            // Behind each barrier a verge, sloping down to the land a little below the road.
            var verge = new MeshBuilder();
            foreach (float side in new[] { -1f, 1f })
                DriftPortBuilder.Strip(verge, t, side * r.edge, side * r.verge, -0.02f, -0.32f, 3f, _ => Vector3.up);
            var vergeMesh = kit.Mesh(verge, "Verge");
            DriftPortBuilder.Renderer(root, "Verges", vergeMesh, look.Verge, ShadowCastingMode.Off).AddComponent<MeshCollider>().sharedMesh = vergeMesh;
        }

        // The wall the cars hit (both maps): a box along each barrier line, invisible.
        static void BarrierCollider(Transform parent, Track t, Road r, Kit kit)
        {
            var collider = new MeshBuilder();
            foreach (float side in new[] { -1f, 1f })
            {
                float inner = side * r.edge, outer = side * (r.edge + 0.7f);
                const float height = 1.5f;
                DriftPortBuilder.Strip(collider, t, inner, inner, 0f, height, 1f, i => -t.right[i] * side);
                DriftPortBuilder.Strip(collider, t, inner, outer, height, height, 1f, _ => Vector3.up);
                DriftPortBuilder.Strip(collider, t, outer, outer, height, 0f, 1f, i => t.right[i] * side);
            }
            var walls = new GameObject("Barrier collider");
            walls.transform.SetParent(parent, false);
            walls.AddComponent<MeshCollider>().sharedMesh = kit.Mesh(collider, "BarrierCollider");
        }

        // The pass: a steel W-beam guardrail on posts either side, its reflectors red and white through the bends.
        static void Guardrails(Transform root, Track t, Road r, Kit kit, Look look)
        {
            var parent = DriftPortBuilder.Group(root, "Guardrails");
            var rail = new MeshBuilder();
            var posts = new MeshBuilder();
            var red = new MeshBuilder();
            var white = new MeshBuilder();
            // The beam's section (out from the course side, up): two ridges and a groove.
            Vector2[] beam = { new(0f, 0.46f), new(0.07f, 0.52f), new(0.03f, 0.6f), new(0.07f, 0.68f), new(0f, 0.74f) };
            foreach (float side in new[] { -1f, 1f })
            {
                float s0 = side * (r.edge + 0.05f);
                for (int i = 0; i < t.Count; i++)
                {
                    int j = (i + 1) % t.Count;
                    for (int k = 0; k < beam.Length - 1; k++)
                    {
                        Vector2 a = beam[k], b = beam[k + 1];
                        float sa = s0 + side * a.x, sb = s0 + side * b.x;
                        rail.Quad(t.At(i, sa, a.y), t.At(j, sa, a.y), t.At(j, sb, b.y), t.At(i, sb, b.y),
                            new Vector2(0f, t.along[i]), new Vector2(0f, t.AlongEnd(i)), new Vector2(1f, t.AlongEnd(i)), new Vector2(1f, t.along[i]),
                            -t.right[i] * side + Vector3.up * (k < 2 ? -0.3f : 0.3f));
                    }
                    // Its back, flat.
                    float back = s0 + side * 0.1f;
                    rail.Quad(t.At(i, back, 0.46f), t.At(j, back, 0.46f), t.At(j, back, 0.74f), t.At(i, back, 0.74f),
                        Vector2.zero, Vector2.up, Vector2.one, Vector2.right, t.right[i] * side);
                }
                // A post every four metres, a reflector on every other post through the bends.
                float next = 0f;
                for (int i = 0; i < t.Count; i++)
                {
                    if (t.along[i] < next) continue;
                    next = t.along[i] + 4f;
                    Vector3 foot = t.At(i, side * (r.edge + 0.2f), -0.3f);
                    Box(posts, foot, t.Dir(i), 0.12f, 0.14f, 1.12f);
                    bool bend = t.Bend(i);
                    if (bend)
                    {
                        Vector3 face = t.At(i, side * (r.edge - 0.02f), 0.8f);
                        var mb = (int)(t.along[i] / 4f) % 2 == 0 ? red : white;
                        Box(mb, face, t.Dir(i), 0.2f, 0.03f, 0.22f);
                    }
                }
            }
            DriftPortBuilder.Renderer(parent, "Rail", kit.Mesh(rail, "Guardrail"), look.Steel, ShadowCastingMode.On);
            DriftPortBuilder.Renderer(parent, "Posts", kit.Mesh(posts, "GuardrailPosts"), look.Post, ShadowCastingMode.On);
            DriftPortBuilder.Renderer(parent, "Reflectors red", kit.Mesh(red, "ReflectorRed"), kit.Red, ShadowCastingMode.Off);
            DriftPortBuilder.Renderer(parent, "Reflectors white", kit.Mesh(white, "ReflectorWhite"), kit.White, ShadowCastingMode.Off);
            BarrierCollider(parent, t, r, kit);
        }

        // The canyon: concrete jersey walls either side, red and white on their course side through the bends, and walls
        // of stacked tyres in front of them on the outside of every tight bend.
        static void JerseyWalls(Transform root, Track t, Road r, Kit kit)
        {
            var parent = DriftPortBuilder.Group(root, "Barriers");
            var concrete = new MeshBuilder();
            var red = new MeshBuilder();
            var white = new MeshBuilder();
            const float height = 1.05f;
            Vector2[] profile = { new(0f, 0f), new(0.06f, 0.08f), new(0.2f, 0.32f), new(0.26f, height), new(0.54f, height), new(0.6f, 0.32f), new(0.74f, 0.08f), new(0.8f, 0f) };
            int faces = profile.Length - 1;
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < t.Count; i++)
                {
                    int j = (i + 1) % t.Count;
                    float v0 = t.along[i] / 2f, v1 = t.AlongEnd(i) / 2f;
                    bool painted = t.Bend(i) || t.Bend(j);
                    for (int k = 0; k < faces; k++)
                    {
                        Vector2 a = profile[k], b = profile[k + 1];
                        var mb = painted && k < 3 ? (i / 2 % 2 == 0 ? red : white) : concrete;
                        Vector3 facing = k < 3 ? -t.right[i] * side + Vector3.up * 0.2f : k == 3 ? Vector3.up : t.right[i] * side;
                        float sa = side * (r.edge + a.x), sb = side * (r.edge + b.x);
                        mb.Quad(t.At(i, sa, a.y), t.At(j, sa, a.y), t.At(j, sb, b.y), t.At(i, sb, b.y),
                            new Vector2(k * 0.15f, v0), new Vector2(k * 0.15f, v1), new Vector2((k + 1) * 0.15f, v1), new Vector2((k + 1) * 0.15f, v0), facing);
                    }
                }
            DriftPortBuilder.Renderer(parent, "Barrier concrete", kit.Mesh(concrete, "Barrier"), kit.Barrier, ShadowCastingMode.On);
            DriftPortBuilder.Renderer(parent, "Barrier red", kit.Mesh(red, "BarrierRed"), kit.Red, ShadowCastingMode.On);
            DriftPortBuilder.Renderer(parent, "Barrier white", kit.Mesh(white, "BarrierWhite"), kit.White, ShadowCastingMode.On);

            // Tyre walls: stacks of three, two rows deep, along the outside of the tight bends, a painted tyre on top
            // of every other stack.
            var tyres = new MeshBuilder();
            var tops = new MeshBuilder();
            for (int i = 0; i < t.Count; i++)
            {
                if (Mathf.Abs(t.turn[i]) < 30f) continue;
                float outside = -Mathf.Sign(t.turn[i]);
                for (int row = 0; row < 2; row++)
                {
                    Vector3 at = t.At(i, outside * (r.edge - 0.38f - row * 0.62f));
                    // A stack every ~0.7 m along the samples (3 m apart): four per sample.
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 p = at + t.Dir(i) * (k * 0.74f + row * 0.37f);
                        for (int level = 0; level < 3; level++)
                            Tyre(level == 2 && (i + k) % 2 == 0 ? tops : tyres, p + Vector3.up * (level * 0.24f));
                    }
                }
            }
            DriftPortBuilder.Renderer(parent, "Tyre walls", kit.Mesh(tyres, "TyreWalls"), kit.Black, ShadowCastingMode.On);
            DriftPortBuilder.Renderer(parent, "Tyre wall tops", kit.Mesh(tops, "TyreWallTops"), kit.Red, ShadowCastingMode.On);
            BarrierCollider(parent, t, r, kit);
        }

        static void Tyre(MeshBuilder mb, Vector3 bottom)
        {
            DriftPortBuilder.Cylinder(mb, bottom, 0.34f, 0.34f, 0.23f, 10);
        }

        // A box standing on foot (its long side along forward), sizes across, along and up.
        static void Box(MeshBuilder mb, Vector3 foot, Vector3 forward, float across, float along, float height)
        {
            forward.y = 0f;
            forward.Normalize();
            Vector3 right = new(forward.z, 0f, -forward.x);
            Vector3 x = right * (across * 0.5f), z = forward * (along * 0.5f), y = Vector3.up * height;
            Vector3[] c = { foot - x - z, foot + x - z, foot + x + z, foot - x + z };
            for (int k = 0; k < 4; k++)
            {
                Vector3 a = c[k], b = c[(k + 1) % 4];
                Vector3 outward = ((a + b) * 0.5f - foot).normalized;
                mb.Quad(a, b, b + y, a + y, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, outward);
            }
            mb.Quad(c[0] + y, c[1] + y, c[2] + y, c[3] + y, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.up);
        }

        // The edge lines, kerbs on the inside of every bend, the chequered start line and the grid's slots
        // (DriftMode.GetSpawnPose).
        static void Markings(Transform root, Track t, Road r, DriftCourse course, Kit kit)
        {
            var white = new MeshBuilder();
            var red = new MeshBuilder();
            var black = new MeshBuilder();
            foreach (float side in new[] { -1f, 1f })
            {
                DriftPortBuilder.Strip(white, t, side * (r.half - 0.55f), side * (r.half - 0.3f), 0.012f, 0.012f, 1f, _ => Vector3.up);
                for (int i = 0; i < t.Count; i++)
                {
                    if (!t.Bend(i) || Mathf.Sign(t.turn[i]) != side) continue;
                    int i0 = i;
                    DriftPortBuilder.Strip(i % 2 == 0 ? red : white, t, side * (r.half - 0.3f), side * (r.edge - 0.05f), 0.02f, 0.02f, 1f,
                        _ => Vector3.up, k => k == i0);
                }
            }
            int start = t.SampleAt(course.StartDistance);
            Vector3 forward = t.Dir(start), across = t.right[start];
            const int columns = 12;
            float cell = course.Width / columns;
            for (int c = 0; c < columns; c++)
                for (int row = 0; row < 2; row++)
                {
                    Vector3 corner = t.p[start] + across * (c * cell - r.half) + forward * (row * 1.2f) + Vector3.up * 0.022f;
                    DriftPortBuilder.Flat((c + row) % 2 == 0 ? white : black, corner, across * cell, forward * 1.2f);
                }
            for (int slot = 0; slot < 8; slot++)
            {
                int s = t.SampleAt(course.StartDistance - (6f + slot / 2 * 9f) * course.GridSpacing + 2.8f);
                Vector3 middle = t.p[s] + t.right[s] * ((slot % 2 == 0 ? -1f : 1f) * course.Width * 0.22f) + Vector3.up * 0.022f;
                DriftPortBuilder.Flat(white, middle - t.right[s] * 1.3f, t.right[s] * 2.6f, t.Dir(s) * 0.3f);
            }
            var parent = DriftPortBuilder.Group(root, "Markings");
            DriftPortBuilder.Renderer(parent, "Lines", kit.Mesh(white, "MarksWhite"), kit.White, ShadowCastingMode.Off);
            DriftPortBuilder.Renderer(parent, "Kerbs", kit.Mesh(red, "MarksRed"), kit.Red, ShadowCastingMode.Off);
            DriftPortBuilder.Renderer(parent, "Start", kit.Mesh(black, "MarksBlack"), kit.Black, ShadowCastingMode.Off);
        }

        // ================= The land =================

        /// <summary>
        /// The land's shape and what grows on it, as functions of a point (the map's own metres): flat under the road,
        /// the paddock and the crowds' banks, rising into the theme's country away from it.
        /// </summary>
        sealed class Land
        {
            public readonly float size, bottom, range; // the terrain: its side, its lowest height, its height range
            public readonly Theme theme;
            readonly Track track;
            readonly Road road;
            readonly Vector2 middle;
            // Places kept flat (the paddock, the crowds' banks): centre, half sizes, turn.
            public readonly List<(Vector2 centre, Vector2 half, float yaw)> flats = new();
            public Vector2 lake = new(300f, 40f);
            public const float LakeRadius = 78f, LakeLevel = -2.2f;
            public readonly List<(Vector2 centre, float radius, float height)> buttes = new();
            // The road's samples in cells, for quick distances.
            readonly Dictionary<(int, int), List<int>> cells = new();
            const float Cell = 30f;
            public readonly List<Vector2> TrackPoints = new();

            public Land(Spec spec, Track track, Road road)
            {
                theme = spec.theme;
                this.track = track;
                this.road = road;
                size = theme == Theme.Pass ? 1500f : 1500f;
                bottom = theme == Theme.Pass ? -24f : -6f;
                range = theme == Theme.Pass ? 460f : 220f;
                middle = Vector2.zero;
                foreach (var p in track.p) middle += new Vector2(p.x, p.z);
                middle /= track.Count;
                for (int i = 0; i < track.Count; i++)
                {
                    TrackPoints.Add(new Vector2(track.p[i].x, track.p[i].z));
                    var key = Key(new Vector2(track.p[i].x, track.p[i].z));
                    if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<int>();
                    list.Add(i);
                }
                if (theme == Theme.Canyon)
                {
                    // Buttes out on the flats, where they clear the course.
                    var candidates = new (Vector2, float, float)[]
                    {
                        (new Vector2(20f, 25f), 26f, 58f), (new Vector2(-95f, 60f), 18f, 40f), (new Vector2(95f, -55f), 16f, 34f),
                        (new Vector2(-300f, 190f), 40f, 90f), (new Vector2(300f, -230f), 46f, 100f), (new Vector2(330f, 120f), 30f, 70f),
                        (new Vector2(-320f, -170f), 34f, 80f), (new Vector2(-40f, 280f), 36f, 76f), (new Vector2(60f, -290f), 32f, 64f),
                    };
                    foreach (var (c, radius, height) in candidates)
                        if (DistanceToRoad(c) > radius * 1.3f + road.verge + 18f) buttes.Add((c, radius, height));
                }
            }

            static (int, int) Key(Vector2 p) => (Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell));

            /// <summary>How far a point is from the middle line (capped at 150 m: further is far).</summary>
            public float DistanceToRoad(Vector2 point) => DistanceToRoad(point, out _);

            /// <summary>How far a point is from the middle line, and the road's height there (0 when far).</summary>
            public float DistanceToRoad(Vector2 point, out float roadHeight)
            {
                roadHeight = 0f;
                var (cx, cz) = Key(point);
                float best = 150f * 150f;
                int n = track.Count;
                for (int dx = -5; dx <= 5; dx++)
                    for (int dz = -5; dz <= 5; dz++)
                    {
                        if (!cells.TryGetValue((cx + dx, cz + dz), out var list)) continue;
                        foreach (int i in list)
                        {
                            Vector2 a = new(track.p[i].x, track.p[i].z), b = new(track.p[(i + 1) % n].x, track.p[(i + 1) % n].z);
                            Vector2 ab = b - a;
                            float tt = Mathf.Clamp01(Vector2.Dot(point - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                            float d2 = (a + ab * tt - point).sqrMagnitude;
                            if (d2 >= best) continue;
                            best = d2;
                            roadHeight = Mathf.Lerp(track.p[i].y, track.p[(i + 1) % n].y, tt);
                        }
                    }
                return Mathf.Sqrt(best);
            }

            /// <summary>How far into the kept-flat places a point is (0 out, 1 well in).</summary>
            float Flatness(Vector2 p)
            {
                float best = 0f;
                foreach (var (c, half, yaw) in flats)
                {
                    Vector2 d = Rotate(p - c, -yaw);
                    float outX = Mathf.Abs(d.x) - half.x, outZ = Mathf.Abs(d.y) - half.y;
                    float outside = Mathf.Max(outX, outZ);
                    best = Mathf.Max(best, 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(outside / 18f)));
                }
                return best;
            }

            static Vector2 Rotate(Vector2 v, float degrees)
            {
                float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
            }

            /// <summary>The land's height at a point (the road is at 0).</summary>
            public float Height(Vector2 p)
            {
                float d = DistanceToRoad(p, out float roadHeight);
                // Where the road climbs the land climbs with it, the lift fading out away from the road.
                float lift = roadHeight * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(25f, 150f, d)));
                float wild = (theme == Theme.Pass ? PassHeight(p) : CanyonHeight(p)) + lift;
                // Under the road and its verges a little below it; easing out to the country beyond.
                float bed = roadHeight - 0.4f;
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(road.verge + 1f, road.verge + (theme == Theme.Pass ? 46f : 30f), d));
                float h = Mathf.Lerp(bed, wild, rise);
                h = Mathf.Lerp(h, bed, Flatness(p));
                if (theme == Theme.Pass)
                {
                    // The lake last, so nothing lifts its bed over its water.
                    float toLake = (p - lake).magnitude;
                    float bowl = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LakeRadius * 0.55f, LakeRadius * 1.25f, toLake));
                    h = Mathf.Lerp(h, -9f, bowl);
                }
                return h;
            }

            float PassHeight(Vector2 p)
            {
                float r = (p - middle).magnitude;
                // The meadow: low rolling ground; the hills; the mountains round it all, ridged, highest far out.
                float meadow = (Fbm(p * (1f / 110f), 3, 11) - 0.5f) * 9f;
                float hills = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(220f, 360f, r)) * (18f + Fbm(p * (1f / 140f), 4, 23) * 40f);
                float ridges = Ridged(p * (1f / 380f), 4, 37);
                float mountains = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(300f, 700f, r)) * (60f + ridges * 230f);
                return meadow + hills + mountains;
            }

            float CanyonHeight(Vector2 p)
            {
                float r = (p - middle).magnitude;
                // The lakebed: dead flat but for low dunes and a few hummocks.
                float dunes = Mathf.Max(0f, Fbm(p * (1f / 70f), 3, 5) - 0.45f) * 6f;
                // The canyon wall all round, its foot wandering in and out, its face terraced into red strata.
                float angle = Mathf.Atan2(p.y - middle.y, p.x - middle.x);
                float reach = 370f + (Fbm(new Vector2(angle * 3f, 0.5f), 3, 71) - 0.5f) * 140f;
                float wall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(reach, reach + 70f, r));
                float top = 90f + Fbm(p * (1f / 180f), 4, 13) * 90f;
                float h = dunes + Terrace(wall * top, 9f);
                foreach (var (c, radius, height) in buttes)
                {
                    float d = (p - c).magnitude + (Fbm(p * (1f / 20f), 2, 3) - 0.5f) * radius * 0.5f;
                    float mesa = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius * 0.8f, radius * 1.35f, d));
                    // A scree skirt round its foot.
                    float skirt = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius, radius * 2f, d))) * 6f;
                    h = Mathf.Max(h, Terrace(mesa * height, 7f) + skirt);
                }
                return h;
            }

            // Steps of a height: flat ledges and steep risers.
            static float Terrace(float h, float step)
            {
                float k = h / step, floor = Mathf.Floor(k), f = k - floor;
                return (floor + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((f - 0.55f) / 0.45f))) * step;
            }

            public static float Fbm(Vector2 p, int octaves, int seed)
            {
                float sum = 0f, amp = 0.5f, total = 0f;
                for (int o = 0; o < octaves; o++)
                {
                    sum += Mathf.PerlinNoise(p.x + seed * 17.3f + 1000f, p.y + seed * 9.1f + 1000f) * amp;
                    total += amp;
                    p *= 2.03f;
                    amp *= 0.5f;
                }
                return sum / total;
            }

            static float Ridged(Vector2 p, int octaves, int seed)
            {
                float sum = 0f, amp = 0.5f, total = 0f, weight = 1f;
                for (int o = 0; o < octaves; o++)
                {
                    float n = 1f - Mathf.Abs(Mathf.PerlinNoise(p.x + seed * 13.7f + 500f, p.y + seed * 7.9f + 500f) * 2f - 1f);
                    n *= n * weight;
                    weight = Mathf.Clamp01(n * 1.6f);
                    sum += n * amp;
                    total += amp;
                    p *= 2.1f;
                    amp *= 0.5f;
                }
                return sum / total;
            }
        }

        const int HeightRes = 1025, SplatRes = 1024;

        static void BuildTerrain(Transform root, Spec spec, Land land, Look look)
        {
            string dataPath = spec.Folder + "/Terrain.asset";
            AssetDatabase.DeleteAsset(dataPath);
            // The asset first: its splat maps are sub-assets, kept only when made on a saved terrain.
            var data = new TerrainData { heightmapResolution = HeightRes };
            data.size = new Vector3(land.size, land.range, land.size);
            AssetDatabase.CreateAsset(data, dataPath);
            float half = land.size * 0.5f;

            // Heights, sampled at the heightmap's points (z rows, x columns).
            var heights = new float[HeightRes, HeightRes];
            var metres = new float[HeightRes, HeightRes];
            for (int z = 0; z < HeightRes; z++)
                for (int x = 0; x < HeightRes; x++)
                {
                    var p = new Vector2(x / (float)(HeightRes - 1) * land.size - half, z / (float)(HeightRes - 1) * land.size - half);
                    float h = land.Height(p);
                    metres[z, x] = h;
                    heights[z, x] = Mathf.Clamp01((h - land.bottom) / land.range);
                }
            data.SetHeights(0, 0, heights);

            // The layers, painted by height, slope and nearness to the road.
            bool pass = spec.theme == Theme.Pass;
            var layers = pass
                ? new[] { Layer(spec, "Grass", "Grass", new Color(0.62f, 0.78f, 0.42f), 9f), Layer(spec, "Rock", "RockCliff", new Color(0.82f, 0.82f, 0.84f), 14f),
                    Layer(spec, "Gravel", "Gravel", new Color(0.85f, 0.82f, 0.76f), 5f), Layer(spec, "Snow", "Ice", new Color(1.25f, 1.25f, 1.3f), 12f) }
                : new[] { Layer(spec, "Sand", "Sand", new Color(1.05f, 0.78f, 0.58f), 8f), Layer(spec, "RedRock", "RockCliff", new Color(1.05f, 0.55f, 0.36f), 16f),
                    Layer(spec, "Dirt", "Dirt", new Color(0.95f, 0.72f, 0.55f), 6f), Layer(spec, "Gravel", "Gravel", new Color(0.95f, 0.8f, 0.66f), 5f) };
            data.terrainLayers = layers;
            data.alphamapResolution = SplatRes;
            var splat = new float[SplatRes, SplatRes, layers.Length];
            float cellM = land.size / (HeightRes - 1);
            for (int z = 0; z < SplatRes; z++)
                for (int x = 0; x < SplatRes; x++)
                {
                    float hx = x / (float)(SplatRes - 1) * (HeightRes - 1), hz = z / (float)(SplatRes - 1) * (HeightRes - 1);
                    int ix = Mathf.Clamp(Mathf.RoundToInt(hx), 1, HeightRes - 2), iz = Mathf.Clamp(Mathf.RoundToInt(hz), 1, HeightRes - 2);
                    float h = metres[iz, ix];
                    float dx = (metres[iz, ix + 1] - metres[iz, ix - 1]) / (2f * cellM), dz = (metres[iz + 1, ix] - metres[iz - 1, ix]) / (2f * cellM);
                    float slope = Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
                    var p = new Vector2(x / (float)(SplatRes - 1) * land.size - half, z / (float)(SplatRes - 1) * land.size - half);
                    float road = land.DistanceToRoad(p);
                    float patch = Land.Fbm(p * (1f / 25f), 3, 19);
                    float[] w = new float[layers.Length];
                    if (pass)
                    {
                        float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(26f, 38f, slope));
                        float snow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(150f + patch * 40f, 200f + patch * 40f, h)) * (1f - rock * 0.6f);
                        float gravel = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7f, 14f + patch * 6f, road - 8f));
                        // The lake's shore: gravel.
                        float shore = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Land.LakeRadius * 0.8f, Land.LakeRadius * 1.05f, (p - land.lake).magnitude));
                        gravel = Mathf.Max(gravel, shore);
                        w[1] = rock;
                        w[3] = snow;
                        w[2] = gravel * (1f - rock);
                        w[0] = Mathf.Max(0f, 1f - w[1] - w[2] - w[3]);
                    }
                    else
                    {
                        float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 34f, slope));
                        rock = Mathf.Max(rock, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14f, 22f, h)));
                        float dirt = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 16f + patch * 10f, road - 9f));
                        float gravel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.72f, patch)) * (1f - rock);
                        w[1] = rock;
                        w[2] = dirt * (1f - rock);
                        w[3] = gravel * (1f - w[2]);
                        w[0] = Mathf.Max(0f, 1f - w[1] - w[2] - w[3]);
                    }
                    float sum = w.Sum();
                    for (int l = 0; l < w.Length; l++) splat[z, x, l] = w[l] / Mathf.Max(sum, 1e-4f);
                }
            data.SetAlphamaps(0, 0, splat);

            // Trees and boulders as the terrain's trees.
            var prototypes = Vegetation(spec, look);
            data.treePrototypes = prototypes.Select(p => new TreePrototype { prefab = p.prefab }).ToArray();
            data.SetTreeInstances(PlantTrees(spec, land, metres, prototypes).ToArray(), true);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Land";
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(-half, land.bottom, -half);
            var terrain = go.GetComponent<Terrain>();
            terrain.materialTemplate = TerrainMaterial(spec);
            terrain.heightmapPixelError = 5f;
            terrain.basemapDistance = 300f;
            terrain.treeDistance = spec.theme == Theme.Pass ? 750f : 900f;
            terrain.treeBillboardDistance = terrain.treeDistance;
            terrain.treeMaximumFullLODCount = 100000;
            terrain.drawInstanced = true;
            terrain.shadowCastingMode = ShadowCastingMode.On;
            // The trees and boulders are scenery: their prefabs carry no colliders, so the terrain makes none for them.
        }

        static TerrainLayer Layer(Spec spec, string name, string surface, Color tint, float tile)
        {
            string path = $"{spec.Folder}/{name}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (!layer)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }
            layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Surfaces}/{surface}/{surface}_BaseColor.png");
            layer.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Surfaces}/{surface}/{surface}_Normal.png");
            layer.tileSize = Vector2.one * tile;
            layer.diffuseRemapMin = Vector4.zero;
            layer.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f);
            layer.normalScale = 1f;
            layer.smoothness = 0.05f;
            layer.metallic = 0f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        static Material TerrainMaterial(Spec spec)
        {
            string path = $"{spec.Folder}/Terrain.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================= Vegetation and boulders =================

        sealed class Plant
        {
            public GameObject prefab;
            public string kind; // "pine", "rock", "scrub", "cactus"
        }

        static List<Plant> Vegetation(Spec spec, Look look)
        {
            var list = new List<Plant>();
            string folder = spec.Folder + "/Vegetation";
            if (spec.theme == Theme.Pass)
            {
                for (int k = 0; k < 3; k++)
                    list.Add(new Plant { kind = "pine", prefab = PrefabLod(folder, $"Pine{k}", PineMesh(k), PineLowMesh(k), 0.08f, 0.012f,
                        look.Bark, k == 1 ? look.NeedlesDark : look.Needles) });
                for (int k = 0; k < 2; k++)
                    list.Add(new Plant { kind = "rock", prefab = PrefabLod(folder, $"Boulder{k}", RockMesh(30 + k, new Vector3(1.6f, 1f, 1.3f)),
                        RockMesh(30 + k, new Vector3(1.6f, 1f, 1.3f), 0), 0.04f, 0.006f, look.Rock) });
            }
            else
            {
                for (int k = 0; k < 2; k++) list.Add(new Plant { kind = "scrub", prefab = Prefab(folder, $"Scrub{k}", ScrubMesh(k), look.Scrub) });
                for (int k = 0; k < 2; k++) list.Add(new Plant { kind = "cactus", prefab = Prefab(folder, $"Cactus{k}", CactusMesh(k), look.Cactus) });
                for (int k = 0; k < 3; k++)
                {
                    var shape = new Vector3(1.5f, 0.9f + k * 0.2f, 1.2f);
                    list.Add(new Plant { kind = "rock", prefab = PrefabLod(folder, $"Boulder{k}", RockMesh(50 + k, shape), RockMesh(50 + k, shape, 0), 0.04f, 0.006f, look.Rock) });
                }
            }
            return list;
        }

        // A prefab of one mesh (one material per submesh), its mesh an asset beside it.
        static GameObject Prefab(string folder, string name, Mesh mesh, params Material[] materials)
        {
            string meshPath = $"{folder}/{name}_Mesh.asset", prefabPath = $"{folder}/{name}.prefab";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>
        /// A prefab of two looks, near and far (a LODGroup, which the terrain's trees follow): <paramref name="near"/>
        /// while it fills more than <paramref name="nearUntil"/> of the screen's height, <paramref name="far"/> (casting
        /// no shadow) until <paramref name="cullBelow"/>, nothing smaller.
        /// </summary>
        static GameObject PrefabLod(string folder, string name, Mesh near, Mesh far, float nearUntil, float cullBelow, params Material[] materials)
        {
            string prefabPath = $"{folder}/{name}.prefab";
            AssetDatabase.DeleteAsset($"{folder}/{name}_Mesh.asset");
            var meshes = new[] { near, far };
            var go = new GameObject(name);
            var renderers = new Renderer[2];
            for (int k = 0; k < 2; k++)
            {
                string meshPath = $"{folder}/{name}_LOD{k}.asset";
                AssetDatabase.DeleteAsset(meshPath);
                AssetDatabase.CreateAsset(meshes[k], meshPath);
                var child = new GameObject($"LOD{k}");
                child.transform.SetParent(go.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = meshes[k];
                var renderer = child.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials.Take(meshes[k].subMeshCount).ToArray();
                renderer.shadowCastingMode = k == 0 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderers[k] = renderer;
            }
            var group = go.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(nearUntil, new[] { renderers[0] }), new LOD(cullBelow, new[] { renderers[1] }) });
            group.RecalculateBounds();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        // A pine far off: a trunk and one jagged cone.
        static Mesh PineLowMesh(int seed)
        {
            var random = new Random(100 + seed);
            var bark = new MeshBuilder();
            var needles = new MeshBuilder();
            DriftPortBuilder.Cylinder(bark, Vector3.zero, 0.035f, 0.02f, 0.2f, 4);
            JaggedCone(needles, new Vector3(0f, 0.14f, 0f), 0.26f, 0.86f, 6, random);
            return Combine("PineLow" + seed, bark, needles);
        }

        static Mesh Combine(string name, params MeshBuilder[] parts)
        {
            var all = new MeshBuilder();
            var starts = new List<int>();
            foreach (var part in parts)
            {
                starts.Add(all.triangles.Count);
                all.Append(part, Vector3.zero, Quaternion.identity);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(all.vertices);
            mesh.SetNormals(all.normals);
            mesh.SetUVs(0, all.uvs);
            mesh.subMeshCount = parts.Length;
            for (int k = 0; k < parts.Length; k++)
            {
                int end = k + 1 < parts.Length ? starts[k + 1] : all.triangles.Count;
                mesh.SetTriangles(all.triangles.GetRange(starts[k], end - starts[k]), k);
            }
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        // A pine about 1 m tall (the terrain scales it): a trunk and tiers of drooping, jagged cones.
        static Mesh PineMesh(int seed)
        {
            var random = new Random(100 + seed);
            var bark = new MeshBuilder();
            var needles = new MeshBuilder();
            DriftPortBuilder.Cylinder(bark, Vector3.zero, 0.035f, 0.012f, 0.42f, 7);
            int tiers = 5 + seed % 2;
            for (int k = 0; k < tiers; k++)
            {
                float t = k / (float)(tiers - 1);
                float y = Mathf.Lerp(0.16f, 0.72f, t);
                float radius = Mathf.Lerp(0.27f, 0.08f, t) * (0.9f + (float)random.NextDouble() * 0.2f);
                float height = Mathf.Lerp(0.3f, 0.26f, t);
                JaggedCone(needles, new Vector3(0f, y, 0f), radius, height, 9, random);
            }
            return Combine("Pine" + seed, bark, needles);
        }

        // A cone whose rim zigzags up and down (branch tips), drooping a little.
        static void JaggedCone(MeshBuilder mb, Vector3 bottom, float radius, float height, int sides, Random random)
        {
            Vector3 tip = bottom + Vector3.up * height;
            var rim = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float a = (k + (float)random.NextDouble() * 0.3f) * Mathf.PI * 2f / sides;
                float r = radius * (k % 2 == 0 ? 1f : 0.78f);
                rim[k] = bottom + new Vector3(Mathf.Cos(a) * r, (k % 2 == 0 ? -0.03f : 0.02f), Mathf.Sin(a) * r);
            }
            for (int k = 0; k < sides; k++)
            {
                Vector3 a = rim[k], b = rim[(k + 1) % sides];
                Vector3 outward = ((a + b) * 0.5f - bottom);
                outward.y = 0f;
                mb.Triangle(a, b, tip, outward.normalized + Vector3.up * 0.4f);
                mb.Triangle(a, bottom + Vector3.up * 0.02f, b, Vector3.down);
            }
        }

        // A boulder about 1 m across: a lumpy, faceted ball, squashed.
        static Mesh RockMesh(int seed, Vector3 scale, int subdivisions = 2)
        {
            var random = new Random(seed);
            var verts = new List<Vector3>
            {
                Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back,
            };
            var faces = new List<(int, int, int)>
            {
                (0, 4, 3), (0, 3, 5), (0, 5, 2), (0, 2, 4), (1, 3, 4), (1, 5, 3), (1, 2, 5), (1, 4, 2),
            };
            for (int level = 0; level < subdivisions; level++)
            {
                var next = new List<(int, int, int)>();
                var mids = new Dictionary<(int, int), int>();
                int Mid(int a, int b)
                {
                    var key = a < b ? (a, b) : (b, a);
                    if (mids.TryGetValue(key, out int m)) return m;
                    verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
                    return mids[key] = verts.Count - 1;
                }
                foreach (var (a, b, c) in faces)
                {
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.Add((a, ab, ca));
                    next.Add((b, bc, ab));
                    next.Add((c, ca, bc));
                    next.Add((ab, bc, ca));
                }
                faces = next;
            }
            float ox = (float)random.NextDouble() * 50f, oz = (float)random.NextDouble() * 50f;
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i];
                float bump = 0.75f + 0.45f * Mathf.PerlinNoise(v.x * 1.7f + ox, v.z * 1.7f + v.y * 1.3f + oz);
                v *= bump * 0.5f;
                v = Vector3.Scale(v, scale);
                if (v.y < -0.1f) v.y = -0.1f - (v.y + 0.1f) * 0.3f; // flattened underneath, sunk into the ground
                verts[i] = v + Vector3.up * 0.18f * scale.y;
            }
            var mb = new MeshBuilder();
            foreach (var (a, b, c) in faces)
            {
                Vector3 centre = (verts[a] + verts[b] + verts[c]) / 3f;
                mb.Triangle(verts[a], verts[b], verts[c], centre - Vector3.up * 0.18f * scale.y, 1.4f);
            }
            return Combine("Boulder" + seed, mb);
        }

        // A dry desert bush about 1 m across: twigs fanning up and out from its foot, a few dry clumps.
        static Mesh ScrubMesh(int seed)
        {
            var random = new Random(200 + seed);
            var mb = new MeshBuilder();
            int twigs = 14;
            for (int k = 0; k < twigs; k++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f;
                float lean = 0.35f + (float)random.NextDouble() * 0.5f;
                Vector3 dir = new Vector3(Mathf.Cos(a) * lean, 1f, Mathf.Sin(a) * lean).normalized;
                float length = 0.35f + (float)random.NextDouble() * 0.3f;
                Vector3 tip = dir * length;
                Vector3 side = Vector3.Cross(dir, Vector3.up).normalized * 0.02f;
                mb.Quad(-side, side, tip + side * 0.3f, tip - side * 0.3f, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.Cross(side, dir));
                mb.Quad(side, -side, tip - side * 0.3f, tip + side * 0.3f, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, -Vector3.Cross(side, dir));
                if (k % 3 == 0) JaggedCone(mb, tip - Vector3.up * 0.06f, 0.09f, 0.1f, 6, random);
            }
            return Combine("Scrub" + seed, mb);
        }

        // A columnar cactus about 1 m tall: a ribbed trunk and one or two arms turning up.
        static Mesh CactusMesh(int seed)
        {
            var mb = new MeshBuilder();
            DriftPortBuilder.Cylinder(mb, Vector3.zero, 0.09f, 0.085f, 0.85f, 8);
            DriftPortBuilder.Cylinder(mb, Vector3.up * 0.85f, 0.085f, 0.03f, 0.08f, 8);
            int arms = 1 + seed % 2;
            for (int k = 0; k < arms; k++)
            {
                float side = k == 0 ? 1f : -1f;
                float y = 0.35f + k * 0.12f;
                Vector3 elbow = new(side * 0.2f, y, 0f);
                // Out, then up.
                var outFrom = new Vector3(side * 0.06f, y, 0f);
                mb.Quad(outFrom + Vector3.forward * 0.05f, elbow + Vector3.forward * 0.05f, elbow + Vector3.forward * 0.05f + Vector3.up * 0.1f,
                    outFrom + Vector3.forward * 0.05f + Vector3.up * 0.1f, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.forward);
                mb.Quad(outFrom - Vector3.forward * 0.05f, elbow - Vector3.forward * 0.05f, elbow - Vector3.forward * 0.05f + Vector3.up * 0.1f,
                    outFrom - Vector3.forward * 0.05f + Vector3.up * 0.1f, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.back);
                DriftPortBuilder.Cylinder(mb, elbow, 0.06f, 0.055f, 0.32f, 7);
                DriftPortBuilder.Cylinder(mb, elbow + Vector3.up * 0.32f, 0.055f, 0.02f, 0.05f, 7);
            }
            return Combine("Cactus" + seed, mb);
        }

        static List<TreeInstance> PlantTrees(Spec spec, Land land, float[,] metres, List<Plant> plants)
        {
            var random = new Random(spec.theme == Theme.Pass ? 7 : 8);
            var trees = new List<TreeInstance>();
            float half = land.size * 0.5f, cellM = land.size / (HeightRes - 1);
            float HeightAt(Vector2 p, out float slope)
            {
                int ix = Mathf.Clamp(Mathf.RoundToInt((p.x + half) / cellM), 1, HeightRes - 2), iz = Mathf.Clamp(Mathf.RoundToInt((p.y + half) / cellM), 1, HeightRes - 2);
                float dx = (metres[iz, ix + 1] - metres[iz, ix - 1]) / (2f * cellM), dz = (metres[iz + 1, ix] - metres[iz - 1, ix]) / (2f * cellM);
                slope = Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
                return metres[iz, ix];
            }
            int Index(string kind)
            {
                var options = plants.Select((p, i) => (p, i)).Where(x => x.p.kind == kind).Select(x => x.i).ToList();
                return options[random.Next(options.Count)];
            }
            void Add(Vector2 p, int prototype, float scale, float squash = 1f)
            {
                trees.Add(new TreeInstance
                {
                    position = new Vector3((p.x + half) / land.size, 0f, (p.y + half) / land.size),
                    prototypeIndex = prototype,
                    widthScale = scale * squash,
                    heightScale = scale,
                    rotation = (float)random.NextDouble() * Mathf.PI * 2f,
                    color = Color.Lerp(Color.white, new Color(0.8f, 0.85f, 0.75f), (float)random.NextDouble()),
                    lightmapColor = Color.white,
                });
            }

            int tries = spec.theme == Theme.Pass ? 120000 : 60000;
            Vector2 middle = Vector2.zero;
            foreach (var q in land.TrackPoints) middle += q;
            middle /= Mathf.Max(1, land.TrackPoints.Count);
            for (int k = 0; k < tries; k++)
            {
                var p = new Vector2(((float)random.NextDouble() - 0.5f) * land.size * 0.98f, ((float)random.NextDouble() - 0.5f) * land.size * 0.98f);
                float d = land.DistanceToRoad(p);
                if (d < 16f) continue;
                float h = HeightAt(p, out float slope);
                if (spec.theme == Theme.Pass)
                {
                    if ((p - land.lake).magnitude < Land.LakeRadius * 1.05f) continue;
                    // Forest in clumps up the slopes, thinning out toward the tree line; none on the steep rock.
                    float clump = Land.Fbm(p * (1f / 60f), 3, 77);
                    float density = Mathf.InverseLerp(0.42f, 0.62f, clump) * (1f - Mathf.InverseLerp(110f, 170f, h)) * (slope < 34f ? 1f : 0f);
                    // Thinner on the far slopes, where the haze softens them anyway.
                    density *= Mathf.Lerp(1f, 0.4f, Mathf.InverseLerp(330f, 650f, (p - middle).magnitude));
                    if (d < 40f) density *= 0.35f;
                    if (random.NextDouble() < density * 0.9f)
                        Add(p, Index("pine"), Mathf.Lerp(9f, 19f, (float)random.NextDouble()) * Mathf.Lerp(1f, 0.6f, Mathf.InverseLerp(60f, 170f, h)), 0.9f + (float)random.NextDouble() * 0.25f);
                    else if (random.NextDouble() < (slope > 22f ? 0.015f : 0.002f) && h < 260f)
                        Add(p, Index("rock"), Mathf.Lerp(1.5f, 5f, (float)Math.Pow(random.NextDouble(), 2)));
                }
                else
                {
                    if (h > 12f) continue; // the flats and the scree only
                    float clump = Land.Fbm(p * (1f / 45f), 2, 41);
                    double roll = random.NextDouble();
                    if (roll < 0.02 * clump) Add(p, Index("scrub"), Mathf.Lerp(0.8f, 1.8f, (float)random.NextDouble()));
                    else if (roll < 0.02 * clump + 0.0035) Add(p, Index("cactus"), Mathf.Lerp(2.4f, 5.5f, (float)random.NextDouble()), 1f);
                    else if (roll < 0.02 * clump + 0.0035 + (slope > 8f ? 0.03 : 0.003))
                        Add(p, Index("rock"), Mathf.Lerp(1.2f, 7f, (float)Math.Pow(random.NextDouble(), 2.2)));
                }
            }
            Debug.Log($"[CarParty] {spec.course.Scene}: {trees.Count} trees and boulders planted ({string.Join(", ", plants.Select((p, i) => p.kind + " " + trees.Count(x => x.prototypeIndex == i)))}).");
            return trees;
        }

        // ================= Beyond the land: far mountains or canyon rims on the horizon =================

        static void Horizon(Transform root, Spec spec, Kit kit, Look look)
        {
            var mb = new MeshBuilder();
            var random = new Random(spec.theme == Theme.Pass ? 61 : 62);
            int segments = 96;
            float inner = 980f, outer = 1350f;
            var tops = new float[segments];
            for (int k = 0; k < segments; k++)
            {
                float a = k / (float)segments;
                tops[k] = spec.theme == Theme.Pass
                    ? 180f + Land.Fbm(new Vector2(a * 9f, 0.3f), 4, 5) * 380f
                    : 110f + Mathf.Round(Land.Fbm(new Vector2(a * 7f, 0.7f), 3, 9) * 4f) * 30f; // flat-topped rims
            }
            for (int k = 0; k < segments; k++)
            {
                float a0 = k / (float)segments * Mathf.PI * 2f, a1 = (k + 1) / (float)segments * Mathf.PI * 2f;
                Vector3 d0 = new(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                float t0 = tops[k], t1 = tops[(k + 1) % segments];
                Vector3 b0 = d0 * inner + Vector3.down * 20f, b1 = d1 * inner + Vector3.down * 20f;
                Vector3 p0 = d0 * (inner + (outer - inner) * 0.5f) + Vector3.up * t0, p1 = d1 * (inner + (outer - inner) * 0.5f) + Vector3.up * t1;
                Vector3 f0 = d0 * outer + Vector3.up * (t0 * 0.6f), f1 = d1 * outer + Vector3.up * (t1 * 0.6f);
                mb.Quad(b0, b1, p1, p0, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, -(d0 + d1));
                mb.Quad(p0, p1, f1, f0, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.up - (d0 + d1) * 0.2f);
            }
            DriftPortBuilder.Renderer(root, "Horizon", kit.Mesh(mb, "Horizon"), look.Horizon, ShadowCastingMode.Off);
        }

        // ================= The start: paddock, grandstands, arch =================

        static int StartSample(Track t, DriftCourse c) => t.SampleAt(c.StartDistance);

        // Toward the inside of the course at a sample (the side the middle of the course is on).
        static Vector3 Inward(Track t, int i)
        {
            Vector3 middle = Vector3.zero;
            foreach (var p in t.p) middle += p;
            middle /= t.Count;
            return Vector3.Dot(middle - t.p[i], t.right[i]) > 0f ? t.right[i] : -t.right[i];
        }

        static void Paddock(Transform root, Spec spec, Track t, Road r, Land land, Kit kit, Look look)
        {
            var course = spec.course;
            int start = StartSample(t, course);
            Vector3 at = t.p[start], forward = t.Dir(start), inward = Inward(t, start), outward = -inward;
            float faceCourse = DriftPortBuilder.Yaw(-inward), faceFromOut = DriftPortBuilder.Yaw(inward);
            var parent = DriftPortBuilder.Group(root, "Paddock");

            // The paddock: a concrete slab inside the start straight, the land flattened round it.
            float depth = 46f, length = 110f;
            Vector3 slabCentre = at + inward * (r.verge + depth * 0.5f) + forward * 6f;
            float yaw = DriftPortBuilder.Yaw(forward);
            land.flats.Add((new Vector2(slabCentre.x, slabCentre.z), new Vector2(depth * 0.5f + 4f, length * 0.5f + 4f), -yaw));
            // Grandstands' bank across the course.
            Vector3 bankCentre = at + outward * (r.verge + 9f);
            land.flats.Add((new Vector2(bankCentre.x, bankCentre.z), new Vector2(12f, 34f), -yaw));
            var slab = new MeshBuilder();
            Vector3 across = inward * (depth * 0.5f), along = forward * (length * 0.5f);
            Vector3 c0 = slabCentre - across - along + Vector3.up * -0.06f;
            slab.Quad(c0, c0 + along * 2f, c0 + along * 2f + across * 2f, c0 + across * 2f,
                Vector2.zero, new Vector2(0f, length / 4f), new Vector2(depth / 4f, length / 4f), new Vector2(depth / 4f, 0f), Vector3.up);
            DriftPortBuilder.Renderer(parent, "Paddock slab", kit.Mesh(slab, "PaddockSlab"), look.Slab, ShadowCastingMode.Off);

            Vector3 Inside(float a, float from) => at + forward * a + inward * (r.verge + from);
            Vector3 Outside(float a, float from) => at + forward * a + outward * (r.edge + from);

            // Grandstands across the course facing it; the crowd at the barrier both sides.
            for (int k = -2; k <= 2; k++) DriftPortBuilder.Model(parent, "Grandstand", Outside(k * 6.6f, 4.6f) + Vector3.down * 0.05f, faceFromOut);
            var random = new Random(11);
            var crowd = DriftPortBuilder.Group(parent, "Crowd at the start");
            for (int k = 0; k < 14; k++)
            {
                float a = (k % 2 == 0 ? -1f : 1f) * Mathf.Lerp(18f, 34f, (float)random.NextDouble());
                bool inside = k % 3 == 0;
                Vector3 p = inside ? Inside(a, -3.2f) : Outside(a, 1.2f + (float)random.NextDouble());
                DriftPortBuilder.Model(crowd, k % 3 == 0 ? "SpectatorCheering" : "SpectatorStanding", p + Vector3.down * 0.3f,
                    (inside ? faceCourse : faceFromOut) + (float)(random.NextDouble() - 0.5) * 40f);
            }
            crowd.gameObject.AddComponent<PortCheer>();

            // The teams' paddock: tents, racks, chests, a generator, flight cases; the screen and floodlights.
            for (int k = 0; k < 6; k++)
            {
                DriftPortBuilder.Model(parent, "ServiceTent", Inside(-40f + k * 15f, 14f), faceCourse);
                DriftPortBuilder.Model(parent, k % 2 == 0 ? "TireRack" : "ToolChest", Inside(-36f + k * 15f, 8f), faceCourse);
                DriftPortBuilder.Model(parent, "FloorJack", Inside(-43f + k * 15f, 9f), faceCourse + 30f);
                if (k % 2 == 1) DriftPortBuilder.Model(parent, "FlightCase", Inside(-44f + k * 15f, 22f), faceCourse + 90f);
            }
            DriftPortBuilder.Model(parent, "Generator", Inside(50f, 20f), faceCourse);
            DriftPortBuilder.Model(parent, "CableReel", Inside(46f, 18f), faceCourse);
            DriftPortBuilder.Model(parent, "EventDisplay", Inside(30f, 3.5f), faceCourse, 1.4f);
            foreach (float a in new[] { -26f, 22f }) DriftPortBuilder.Model(parent, "Floodlight", Inside(a, 1.5f), faceCourse, 1.6f);
            for (float a = -90f; a <= 90f; a += 18f)
            {
                if (Mathf.Abs(a) < 22f) continue;
                int s = t.SampleAt(course.StartDistance + a);
                DriftPortBuilder.Model(parent, "FlagBanner", t.At(s, -Mathf.Sign(Vector3.Dot(inward, t.right[s])) * (r.edge + 1.6f), -0.3f), DriftPortBuilder.Yaw(-inward));
            }
            for (int k = -3; k <= 3; k++) DriftPortBuilder.Model(parent, "SponsorBarrier", Outside(k * 3.2f + 40f, 1.3f), faceFromOut);

            // The start arch over the course.
            DriftPortBuilder.Model(parent, "FestivalArch", at + forward * 6f, DriftPortBuilder.Yaw(forward) + 180f, 1.65f * course.Width / DriftPortTrack.Width);
        }

        // ================= Round the course =================

        static void Trackside(Transform root, Spec spec, Track t, Road r, Land land, Kit kit, Look look)
        {
            var parent = DriftPortBuilder.Group(root, "Trackside");
            var corners = Corners(t);
            var random = new Random(23);

            // Chevrons outside every sharp bend, facing the cars coming at it.
            foreach (int i in corners)
            {
                float turn = t.turn[i];
                if (Mathf.Abs(turn) < 50f) continue;
                float yaw = DriftPortBuilder.Yaw(-t.Dir(i - 9));
                float outside = -Mathf.Sign(turn) * (r.edge + 1.4f);
                foreach (int k in new[] { -3, 0, 3 })
                    DriftPortBuilder.Model(parent, spec.theme == Theme.Pass ? "ChevronBoard" : "RaceChevron", t.At(i + k, outside, -0.3f), yaw, 1.6f, mirror: turn < 0f);
            }

            // Crowds on banks outside the sharpest bends, a grandstand behind the sharpest of all.
            int crowds = 0;
            foreach (int i in corners.OrderByDescending(i => Mathf.Abs(t.turn[i])))
            {
                if (crowds >= 5) break;
                float outside = -Mathf.Sign(t.turn[i]);
                Vector3 bank = t.At(i, outside * (r.verge + 6f));
                land.flats.Add((new Vector2(bank.x, bank.z), new Vector2(9f, 18f), -DriftPortBuilder.Yaw(t.Dir(i))));
                var group = DriftPortBuilder.Group(parent, "Crowd at a bend");
                for (int k = -3; k <= 3; k++)
                {
                    Vector3 p = t.At(i + k * 2, outside * (r.verge + 1.5f + (float)random.NextDouble() * 4f), -0.4f);
                    DriftPortBuilder.Model(group, k % 2 == 0 ? "SpectatorCheering" : "SpectatorStanding", p,
                        DriftPortBuilder.Yaw(-t.right[i] * outside) + (float)(random.NextDouble() - 0.5) * 30f);
                }
                group.gameObject.AddComponent<PortCheer>();
                if (crowds == 0)
                    for (int k = -1; k <= 1; k++)
                        DriftPortBuilder.Model(parent, "Grandstand", t.At(i + k * 3, outside * (r.verge + 12f), -0.4f), DriftPortBuilder.Yaw(-t.right[i] * outside));
                DriftPortBuilder.Model(parent, "Floodlight", t.At(i + 6, outside * (r.verge + 3f), -0.4f), DriftPortBuilder.Yaw(-t.right[i] * outside), 1.5f);
                crowds++;
            }

            // Cones and boards here and there behind the barriers; on the pass, rocks fallen by the verges.
            for (int i = 0; i < t.Count; i += 9)
            {
                if (random.NextDouble() > 0.35) continue;
                float side = random.NextDouble() < 0.5 ? -1f : 1f;
                Vector3 p = t.At(i, side * (r.edge + 2f + (float)random.NextDouble() * 2f), -0.25f);
                if (Vector3.Distance(p, t.p[StartSample(t, spec.course)]) < 120f) continue;
                DriftPortBuilder.Model(parent, "TrafficCone", p, (float)random.NextDouble() * 360f);
            }
            if (spec.theme == Theme.Canyon)
                foreach (int i in corners)
                {
                    if (Mathf.Abs(t.turn[i]) < 60f) continue;
                    float outside = -Mathf.Sign(t.turn[i]);
                    for (int k = -1; k <= 1; k++)
                        DriftPortBuilder.Model(parent, "TireBarrier", t.At(i + k * 4 + 12, outside * (r.edge + 2.4f), -0.3f), DriftPortBuilder.Yaw(t.Dir(i)));
                    DriftPortBuilder.Model(parent, "OilDrum", t.At(i - 14, outside * (r.edge + 2.5f), -0.3f), 0f);
                    DriftPortBuilder.Model(parent, "OilDrum", t.At(i - 14, outside * (r.edge + 3.3f), -0.3f), 40f);
                }
        }

        // The middle samples of the bends (the sharpest point of each run of bend samples).
        static List<int> Corners(Track t)
        {
            var corners = new List<int>();
            int n = t.Count;
            int i = 0;
            while (i < n && t.Bend(i)) i++; // start outside a bend
            for (int k = 0; k < n; k++)
            {
                int at = (i + k) % n;
                if (!t.Bend(at)) continue;
                int best = at, end = k;
                while (end < n && t.Bend((i + end) % n))
                {
                    int s = (i + end) % n;
                    if (Mathf.Abs(t.turn[s]) > Mathf.Abs(t.turn[best])) best = s;
                    end++;
                }
                corners.Add(best);
                k = end;
            }
            return corners;
        }

        // ================= The pass: the lake, its jetty and cabins =================

        static void Lakeside(Transform root, Land land, Kit kit, Look look)
        {
            var parent = DriftPortBuilder.Group(root, "Lake");
            // The water: a grid disc (the shader's ripples want vertices to move).
            var water = new MeshBuilder();
            int rings = 24, spokes = 64;
            float radius = Land.LakeRadius * 1.1f;
            for (int ring = 0; ring < rings; ring++)
                for (int k = 0; k < spokes; k++)
                {
                    float r0 = radius * ring / rings, r1 = radius * (ring + 1) / rings;
                    float a0 = k * Mathf.PI * 2f / spokes, a1 = (k + 1) * Mathf.PI * 2f / spokes;
                    Vector3 P(float r, float a) => new(land.lake.x + Mathf.Cos(a) * r, Land.LakeLevel, land.lake.y + Mathf.Sin(a) * r);
                    water.Quad(P(r0, a0), P(r1, a0), P(r1, a1), P(r0, a1), Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.up);
                }
            if (look.Water) DriftPortBuilder.Renderer(parent, "Water", kit.Mesh(water, "Lake"), look.Water, ShadowCastingMode.Off);

            // A wooden jetty out from the shore nearest the course, and cabins along the shore.
            Vector2 toCourse = -land.lake.normalized;
            Vector2 shore = land.lake + toCourse * Land.LakeRadius * 0.82f;
            var jetty = new MeshBuilder();
            Vector3 dir = new(-toCourse.x, 0f, -toCourse.y);
            Vector3 foot = new(shore.x, Land.LakeLevel + 0.6f, shore.y);
            Box(jetty, foot - Vector3.up * 0.15f + dir * 9f, dir, 2.4f, 22f, 0.15f);
            for (int k = 0; k < 6; k++)
                foreach (float side in new[] { -1f, 1f })
                    Box(jetty, foot + dir * (k * 4f) + new Vector3(dir.z, 0f, -dir.x) * side * 1.1f + Vector3.down * 2.6f, dir, 0.2f, 0.2f, 2.6f);
            DriftPortBuilder.Renderer(parent, "Jetty", kit.Mesh(jetty, "Jetty"), look.Wood, ShadowCastingMode.On);

            var walls = new MeshBuilder();
            var roofs = new MeshBuilder();
            for (int k = 0; k < 4; k++)
            {
                float a = Mathf.Atan2(toCourse.y, toCourse.x) + (k - 1.5f) * 0.42f + 0.9f;
                Vector2 c = land.lake + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (Land.LakeRadius * 1.25f + k % 2 * 8f);
                float ground = land.Height(c);
                Vector3 front = new Vector3(land.lake.x - c.x, 0f, land.lake.y - c.y).normalized;
                Cabin(walls, roofs, new Vector3(c.x, ground - 0.3f, c.y), front, 6f + k % 2 * 2f, 5f);
                // A stone chimney through the roof, smoking.
                Vector3 side = new(front.z, 0f, -front.x);
                Vector3 chimney = new Vector3(c.x, ground - 0.3f, c.y) + side * 1.4f - front * 0.8f;
                DriftPortBuilder.Cube(walls, chimney + new Vector3(-0.35f, 3.5f, -0.35f), chimney + new Vector3(0.35f, 5.9f, 0.35f));
                ChimneySmoke(parent, chimney + Vector3.up * 6f);
            }
            // A rowing boat out on the water, rocking.
            var hull = new MeshBuilder();
            DriftPortBuilder.Cube(hull, new Vector3(-0.7f, -0.2f, -2f), new Vector3(0.7f, 0.35f, 2f));
            DriftPortBuilder.Cube(hull, new Vector3(-0.45f, -0.1f, 2f), new Vector3(0.45f, 0.35f, 2.6f));
            DriftPortBuilder.Cube(hull, new Vector3(-0.65f, 0.3f, -0.3f), new Vector3(0.65f, 0.38f, 0.1f));
            var boat = DriftPortBuilder.Renderer(parent, "Boat", kit.Mesh(hull, "Boat"), look.Wood, ShadowCastingMode.On);
            boat.transform.SetLocalPositionAndRotation(new Vector3(land.lake.x + 18f, Land.LakeLevel, land.lake.y - 12f), Quaternion.Euler(0f, 35f, 0f));
            boat.AddComponent<PortSway>().Configure(0.06f, 4f, 1.5f, 3.6f, 0f);
            DriftPortBuilder.Renderer(parent, "Cabins", kit.Mesh(walls, "CabinWalls"), look.Timber, ShadowCastingMode.On);
            DriftPortBuilder.Renderer(parent, "Cabin roofs", kit.Mesh(roofs, "CabinRoofs"), look.Roof, ShadowCastingMode.On);
        }

        // A log cabin: walls, a steep gable roof overhanging them.
        static void Cabin(MeshBuilder walls, MeshBuilder roofs, Vector3 foot, Vector3 front, float width, float depth)
        {
            Vector3 right = new(front.z, 0f, -front.x);
            const float wallHeight = 2.8f, ridge = 2.4f;
            Box(walls, foot, front, width, depth, wallHeight);
            // The gables.
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 baseCentre = foot + front * (s * depth * 0.5f) + Vector3.up * wallHeight;
                walls.Triangle(baseCentre - right * (width * 0.5f), baseCentre + right * (width * 0.5f), baseCentre + Vector3.up * ridge, front * s);
            }
            Vector3 eave = Vector3.up * (wallHeight - 0.15f), top = Vector3.up * (wallHeight + ridge);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 e0 = foot + eave + right * (s * (width * 0.5f + 0.5f)) - front * (depth * 0.5f + 0.4f);
                Vector3 e1 = e0 + front * (depth + 0.8f);
                Vector3 t0 = foot + top - front * (depth * 0.5f + 0.4f), t1 = t0 + front * (depth + 0.8f);
                roofs.Quad(e0, e1, t1, t0, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, right * s + Vector3.up);
                roofs.Quad(e0, t0, t1, e1, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, -(right * s + Vector3.up));
            }
        }

        // ================= The canyon: the camp, the water tower, dust devils =================

        static void CanyonLife(Transform root, Spec spec, Land land, Kit kit, Look look)
        {
            var parent = DriftPortBuilder.Group(root, "Canyon");
            var random = new Random(31);

            // A water tower on legs out on the flats, where it shows from the course.
            Vector2 towerAt = FindOpen(land, new Vector2(-60f, -40f), 22f, random);
            var tank = new MeshBuilder();
            var legs = new MeshBuilder();
            Vector3 foot = new(towerAt.x, -0.4f, towerAt.y);
            DriftPortBuilder.Cylinder(tank, foot + Vector3.up * 12f, 3.6f, 3.6f, 5.5f, 16);
            DriftPortBuilder.Cylinder(tank, foot + Vector3.up * 17.5f, 3.8f, 0.4f, 1.6f, 16);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Vector3 leg = new(Mathf.Cos(a) * 3f, 0f, Mathf.Sin(a) * 3f);
                Box(legs, foot + leg, leg, 0.3f, 0.3f, 12.2f);
            }
            DriftPortBuilder.Renderer(parent, "Water tower", kit.Mesh(tank, "WaterTower"), look.Tank, ShadowCastingMode.On);
            DriftPortBuilder.Renderer(parent, "Water tower legs", kit.Mesh(legs, "WaterTowerLegs"), look.Post, ShadowCastingMode.On);

            // Containers stacked by the paddock's far side (the event's stores).
            int start = 0;
            var track = new Track(spec.course.Line3(3f));
            start = track.SampleAt(spec.course.StartDistance);
            Vector3 inward = Inward(track, start), forward = track.Dir(start);
            Vector3 store = track.p[start] + inward * (new Road(spec.course).verge + 52f) - forward * 30f;
            for (int k = 0; k < 4; k++)
            {
                var go = new GameObject("Container");
                go.transform.SetParent(parent, false);
                go.transform.SetLocalPositionAndRotation(store + forward * (k % 3 * 6.5f) + Vector3.up * (k / 3 * 2.6f - 0.3f), Quaternion.LookRotation(inward));
                go.AddComponent<MeshFilter>().sharedMesh = kit.Container;
                go.AddComponent<MeshRenderer>().sharedMaterials = kit.ContainerLook(k % kit.ContainerPaints.Length);
            }

            // Dust devils turning slowly out on the flats.
            var smoke = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Fx/Materials/M_FxSmoke.mat");
            if (smoke)
                for (int k = 0; k < 3; k++)
                {
                    float a = k * 2.1f + 0.4f;
                    Vector2 at = FindOpen(land, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 250f, 12f, random);
                    DustDevil(parent, new Vector3(at.x, 0f, at.y), smoke, k);
                }
            CanyonExtras(root, spec, track, land, kit, look, towerAt);
        }

        // Somewhere near hint that is flat lakebed well off the course.
        static Vector2 FindOpen(Land land, Vector2 hint, float clearance, Random random)
        {
            for (int k = 0; k < 200; k++)
            {
                Vector2 p = hint + new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * (20f + k * 3f);
                if (land.DistanceToRoad(p) > clearance + 20f && Mathf.Abs(land.Height(p)) < 1.5f) return p;
            }
            return hint;
        }

        // A whirl of dust: puffs carried round and up a tall cone, drifting slowly (a particle system on the effects' smoke).
        static void DustDevil(Transform parent, Vector3 at, Material smoke, int seed)
        {
            var go = new GameObject("Dust devil");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var system = go.AddComponent<ParticleSystem>();
            var main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.68f, 0.5f, 0.35f), new Color(0.75f, 0.58f, 0.42f, 0.28f));
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 120;
            var emission = system.emission;
            emission.rateOverTime = 18f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.5f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.orbitalY = new ParticleSystem.MinMaxCurve(1.4f);
            velocity.radial = new ParticleSystem.MinMaxCurve(0.6f);
            velocity.y = new ParticleSystem.MinMaxCurve(4.5f);
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 2.6f)));
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = smoke;
            FxLibrary.Dress(system, FxKind.Smoke, 0.3f);
            renderer.sharedMaterial = smoke;
            // It wanders: a slow drift across the flats (PortSway-like motion would need a script; a wide noise does).
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 1.2f;
            noise.frequency = 0.1f;
            noise.scrollSpeed = 0.2f + seed * 0.05f;
        }

        // ================= Life: the little moving things and what lies off the road =================

        // A material made once for the map (into its Generated folder).
        static Material Mat(Spec spec, string name, Color color, float smoothness = 0.2f, float metallic = 0f, Color? emission = null)
        {
            string path = $"{spec.Folder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static GameObject Piece(Transform parent, string name, Mesh mesh, Material material, Vector3 local, Quaternion rotation, bool shadows = true)
        {
            var go = DriftPortBuilder.Renderer(parent, name, mesh, material, shadows ? ShadowCastingMode.On : ShadowCastingMode.Off);
            go.transform.SetLocalPositionAndRotation(local, rotation);
            return go;
        }

        // Birds circling high (the port's gulls' way of flying, bigger and darker): eagles over the pass, vultures over
        // the canyon.
        static void Raptors(Transform root, Spec spec, Kit kit, Vector2[] centres, float height, Color colour)
        {
            var parent = DriftPortBuilder.Group(root, spec.theme == Theme.Pass ? "Eagles" : "Vultures");
            var feathers = Mat(spec, "Feathers", colour, 0.1f);
            var body = new MeshBuilder();
            DriftPortBuilder.Cube(body, new Vector3(-0.12f, -0.1f, -0.42f), new Vector3(0.12f, 0.1f, 0.38f));
            DriftPortBuilder.Cube(body, new Vector3(-0.07f, -0.02f, 0.36f), new Vector3(0.07f, 0.1f, 0.52f));
            DriftPortBuilder.Cube(body, new Vector3(-0.2f, -0.02f, -0.62f), new Vector3(0.2f, 0.02f, -0.4f)); // the tail fanned
            var left = new MeshBuilder();
            var right = new MeshBuilder();
            // Long broad wings, the primaries spread at the tips.
            foreach (var (mb, s) in new[] { (left, -1f), (right, 1f) })
            {
                DriftPortBuilder.Cube(mb, new Vector3(Mathf.Min(0f, s * 1.1f), -0.015f, -0.2f), new Vector3(Mathf.Max(0f, s * 1.1f), 0.015f, 0.2f));
                for (int k = 0; k < 4; k++)
                {
                    float z = -0.12f + k * 0.09f;
                    DriftPortBuilder.Cube(mb, new Vector3(Mathf.Min(s * 1.1f, s * 1.5f), -0.01f, z - 0.03f), new Vector3(Mathf.Max(s * 1.1f, s * 1.5f), 0.01f, z + 0.03f));
                }
            }
            var meshes = (body: kit.Mesh(body, "RaptorBody"), left: kit.Mesh(left, "RaptorWingLeft"), right: kit.Mesh(right, "RaptorWingRight"));
            var random = new Random(spec.theme == Theme.Pass ? 91 : 92);
            foreach (var centre in centres)
            {
                var flock = DriftPortBuilder.Group(parent, "Flock");
                flock.localPosition = new Vector3(centre.x, height + (float)random.NextDouble() * 30f, centre.y);
                flock.localScale = Vector3.one * 2.2f;
                for (int g = 0; g < 3; g++)
                {
                    var bird = DriftPortBuilder.Group(flock, "Bird");
                    var l = DriftPortBuilder.Renderer(bird, "Wing", meshes.left, feathers, ShadowCastingMode.Off).transform;
                    var r = DriftPortBuilder.Renderer(bird, "Wing", meshes.right, feathers, ShadowCastingMode.Off).transform;
                    l.localPosition = new Vector3(-0.1f, 0.03f, 0f);
                    r.localPosition = new Vector3(0.1f, 0.03f, 0f);
                    DriftPortBuilder.Renderer(bird, "Body", meshes.body, feathers, ShadowCastingMode.Off);
                }
                // Slow, wide soaring (the radius in the flock's own, scaled, metres).
                flock.gameObject.AddComponent<PortGulls>().Configure(26f + (float)random.NextDouble() * 14f, 3.2f);
            }
        }

        // Marshals at the sharpest bends, behind the barrier on the outside, waving their flags now and then.
        static void Marshals(Transform root, Spec spec, Track t, Road r)
        {
            var parent = DriftPortBuilder.Group(root, "Marshals");
            var corners = Corners(t).OrderByDescending(i => Mathf.Abs(t.turn[i])).Take(6).ToList();
            int n = 0;
            foreach (int i in corners)
            {
                float outside = -Mathf.Sign(t.turn[i]);
                Vector3 at = t.At(i - 8, outside * (r.edge + 1.6f), -0.3f);
                float face = DriftPortBuilder.Yaw(-t.right[i] * outside);
                var marshal = DriftPortBuilder.Group(parent, "Marshal");
                marshal.localPosition = at;
                marshal.localRotation = Quaternion.Euler(0f, face, 0f);
                DriftPortBuilder.Model(marshal, "SpectatorStanding", Vector3.zero, 0f);
                var arm = DriftPortBuilder.Group(marshal, "Flag arm");
                arm.localPosition = new Vector3(0.35f, 1.35f, 0.1f);
                DriftPortBuilder.Model(arm, "HandheldFlag", Vector3.zero, 90f);
                arm.gameObject.AddComponent<DriftWave>().Configure(Vector3.forward, 38f, 0.75f, n * 1.7f, -10f, 0.55f);
                n++;
            }
        }

        // ---------- The pass ----------

        static void PassLife(Transform root, Spec spec, Track t, Road r, Land land, Kit kit, Look look)
        {
            Vector2 middle = Vector2.zero;
            foreach (var p in t.p) middle += new Vector2(p.x, p.z);
            middle /= t.Count;
            Raptors(root, spec, kit, new[] { middle + new Vector2(-260f, 120f), middle + new Vector2(240f, -220f), middle + new Vector2(-120f, -320f) }, 95f,
                new Color(0.24f, 0.17f, 0.11f));
            Cableway(root, spec, land, kit, middle);
            Pasture(root, spec, land, kit, look);
        }

        // A cableway from the meadow's edge up the mountainside: two stations, lattice towers between them, two cables
        // and red cabins riding round (DriftCableway).
        static void Cableway(Transform root, Spec spec, Land land, Kit kit, Vector2 middle)
        {
            var parent = DriftPortBuilder.Group(root, "Cableway");
            var red = Mat(spec, "Cabin_Red", new Color(0.72f, 0.1f, 0.08f), 0.45f, 0.2f);
            var steel = Mat(spec, "Lift_Steel", new Color(0.55f, 0.57f, 0.6f), 0.4f, 0.6f);
            var station = Mat(spec, "Lift_Station", new Color(0.86f, 0.84f, 0.8f), 0.2f);
            // Up the north-west flank, away from the lake.
            Vector2 dir = new Vector2(-0.8f, 0.6f).normalized, side = new(dir.y, -dir.x);
            Vector2 a = middle + dir * 300f, b = middle + dir * 620f;
            float ha = land.Height(a), hb = land.Height(b);
            const float towerHeight = 15f, gap = 3.2f;
            var towers = new List<Vector3>();
            int spans = 6;
            for (int k = 0; k <= spans; k++)
            {
                Vector2 p = Vector2.Lerp(a, b, k / (float)spans);
                towers.Add(new Vector3(p.x, land.Height(p), p.y));
            }
            var lattice = new MeshBuilder();
            var houses = new MeshBuilder();
            var roofs = new MeshBuilder();
            for (int k = 0; k < towers.Count; k++)
            {
                Vector3 foot = towers[k];
                bool end = k == 0 || k == towers.Count - 1;
                if (end)
                {
                    // A station: a hall with the bullwheel under its roof.
                    Vector3 o = foot + Vector3.up * -1f;
                    Box(houses, o, new Vector3(dir.x, 0f, dir.y), 12f, 14f, 7f + 1f);
                    Box(roofs, o + Vector3.up * 8f, new Vector3(dir.x, 0f, dir.y), 13f, 15f, 0.6f);
                    continue;
                }
                float height = towerHeight + (Mathf.Abs(towers[k].y - Mathf.Lerp(ha, hb, k / (float)spans)) * 0.3f);
                foreach (float s in new[] { -1f, 1f })
                    Box(lattice, foot + new Vector3(side.x, 0f, side.y) * s * 0.9f, new Vector3(dir.x, 0f, dir.y), 0.5f, 0.5f, height);
                Box(lattice, foot + Vector3.up * height, new Vector3(side.x, 0f, side.y), 0.4f, gap * 2f + 1.2f, 0.5f);
                towers[k] = foot + Vector3.up * height;
            }
            towers[0] += Vector3.up * 6f;
            towers[towers.Count - 1] += Vector3.up * 6f;
            DriftPortBuilder.Renderer(parent, "Towers", kit.Mesh(lattice, "LiftTowers"), steel, ShadowCastingMode.On);
            DriftPortBuilder.Renderer(parent, "Stations", kit.Mesh(houses, "LiftStations"), station, ShadowCastingMode.On);
            DriftPortBuilder.Renderer(parent, "Station roofs", kit.Mesh(roofs, "LiftRoofs"), red, ShadowCastingMode.On);

            // The cables: up one side, back down the other.
            var loop = new List<Vector3>();
            Vector3 off = new Vector3(side.x, 0f, side.y) * gap;
            foreach (var p in towers) loop.Add(p + off);
            for (int k = towers.Count - 1; k >= 0; k--) loop.Add(towers[k] - off);
            var cables = new MeshBuilder();
            for (int k = 0; k < loop.Count; k++)
            {
                Vector3 p0 = loop[k], p1 = loop[(k + 1) % loop.Count];
                if (Vector3.Distance(p0, p1) < 0.5f) continue;
                Vector3 along = (p1 - p0).normalized;
                Box(cables, p0 - Vector3.up * 0.04f, along, 0.08f, 0.08f, 0.08f);
                // A thin bar from p0 to p1.
                Vector3 across = Vector3.Cross(along, Vector3.up).normalized * 0.05f;
                cables.Quad(p0 - across, p1 - across, p1 + across, p0 + across, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.up);
                cables.Quad(p0 + across, p1 + across, p1 - across, p0 - across, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.down);
            }
            DriftPortBuilder.Renderer(parent, "Cables", kit.Mesh(cables, "LiftCables"), kit.Black, ShadowCastingMode.Off);

            // The cabins: a red box with dark windows, hung from an arm and a grip on the cable.
            var body = new MeshBuilder();
            var glass = new MeshBuilder();
            var hanger = new MeshBuilder();
            DriftPortBuilder.Cube(body, new Vector3(-1f, -4.6f, -1.2f), new Vector3(1f, -2.6f, 1.2f));
            DriftPortBuilder.Cube(body, new Vector3(-0.9f, -2.6f, -1.1f), new Vector3(0.9f, -2.4f, 1.1f));
            DriftPortBuilder.Cube(glass, new Vector3(-1.02f, -3.6f, -1f), new Vector3(1.02f, -2.8f, 1f));
            DriftPortBuilder.Cube(glass, new Vector3(-0.8f, -3.6f, -1.22f), new Vector3(0.8f, -2.8f, 1.22f));
            DriftPortBuilder.Cube(hanger, new Vector3(-0.06f, -2.4f, -0.06f), new Vector3(0.06f, 0f, 0.06f));
            DriftPortBuilder.Cube(hanger, new Vector3(-0.15f, -0.1f, -0.3f), new Vector3(0.15f, 0.1f, 0.3f));
            var cabinMeshes = (kit.Mesh(body, "CabinBody"), kit.Mesh(glass, "CabinGlass"), kit.Mesh(hanger, "CabinHanger"));
            var line = DriftPortBuilder.Group(parent, "Cabins");
            for (int c = 0; c < 10; c++)
            {
                var cabin = DriftPortBuilder.Group(line, "Cabin");
                DriftPortBuilder.Renderer(cabin, "Body", cabinMeshes.Item1, red, ShadowCastingMode.On);
                DriftPortBuilder.Renderer(cabin, "Windows", cabinMeshes.Item2, kit.Glass, ShadowCastingMode.Off);
                DriftPortBuilder.Renderer(cabin, "Hanger", cabinMeshes.Item3, steel, ShadowCastingMode.Off);
            }
            line.gameObject.AddComponent<DriftCableway>().Configure(loop.ToArray(), 3.5f);
        }

        // A sheep pasture on the meadow by the lake: a wooden fence round it, sheep grazing (DriftWander), hay bales.
        static void Pasture(Transform root, Spec spec, Land land, Kit kit, Look look)
        {
            var parent = DriftPortBuilder.Group(root, "Pasture");
            // Between the lake and the course, on open grass.
            Vector2 toCourse = (-land.lake).normalized;
            Vector2 centre = land.lake + new Vector2(toCourse.y, -toCourse.x) * (Land.LakeRadius + 55f);
            for (int k = 0; k < 40 && land.DistanceToRoad(centre) < 70f; k++) centre += (centre - land.lake).normalized * 5f;
            const float fence = 34f;

            var posts = new MeshBuilder();
            var rails = new MeshBuilder();
            int count = 40;
            for (int k = 0; k < count; k++)
            {
                float a0 = k * Mathf.PI * 2f / count, a1 = (k + 1) * Mathf.PI * 2f / count;
                Vector2 p0 = centre + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * fence, p1 = centre + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * fence;
                if (k == 3) continue; // the gate's gap
                Vector3 q0 = new(p0.x, land.Height(p0), p0.y), q1 = new(p1.x, land.Height(p1), p1.y);
                Box(posts, q0 - Vector3.up * 0.2f, q1 - q0, 0.14f, 0.14f, 1.35f);
                foreach (float y in new[] { 0.5f, 1f })
                {
                    Vector3 along = (q1 - q0).normalized, across = Vector3.Cross(along, Vector3.up).normalized * 0.04f;
                    Vector3 r0 = q0 + Vector3.up * y, r1 = q1 + Vector3.up * y;
                    rails.Quad(r0 - across, r1 - across, r1 - across + Vector3.up * 0.1f, r0 - across + Vector3.up * 0.1f, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, -across);
                    rails.Quad(r0 + across, r1 + across, r1 + across + Vector3.up * 0.1f, r0 + across + Vector3.up * 0.1f, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, across);
                }
            }
            DriftPortBuilder.Renderer(parent, "Fence posts", kit.Mesh(posts, "FencePosts"), look.Timber, ShadowCastingMode.On);
            DriftPortBuilder.Renderer(parent, "Fence rails", kit.Mesh(rails, "FenceRails"), look.Timber, ShadowCastingMode.On);

            // Hay bales by the gate.
            var hay = Mat(spec, "Hay", new Color(0.78f, 0.66f, 0.36f), 0.05f);
            var bales = new MeshBuilder();
            for (int k = 0; k < 5; k++)
            {
                float a = 0.4f + k * 0.09f;
                Vector2 p = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (fence + 4f + (k % 2) * 2.2f);
                Vector3 foot = new(p.x, land.Height(p) - 0.1f, p.y);
                // A round bale on its side: a cylinder lying along x.
                var bale = new MeshBuilder();
                DriftPortBuilder.Cylinder(bale, Vector3.zero, 0.75f, 0.75f, 1.2f, 12);
                bales.Append(bale, foot + Vector3.up * 0.75f + Vector3.right * -0.6f, Quaternion.Euler(0f, k * 37f, 90f));
            }
            DriftPortBuilder.Renderer(parent, "Hay bales", kit.Mesh(bales, "HayBales"), hay, ShadowCastingMode.On);

            // The sheep: a woolly body, dark legs and head (its first child, which dips to graze).
            var wool = Mat(spec, "Wool", new Color(0.92f, 0.9f, 0.84f), 0.05f);
            var face = Mat(spec, "SheepFace", new Color(0.12f, 0.11f, 0.1f), 0.1f);
            var body = new MeshBuilder();
            DriftPortBuilder.Cube(body, new Vector3(-0.42f, 0.45f, -0.6f), new Vector3(0.42f, 1.05f, 0.55f));
            DriftPortBuilder.Cube(body, new Vector3(-0.36f, 0.95f, -0.5f), new Vector3(0.36f, 1.15f, 0.45f));
            var legs = new MeshBuilder();
            foreach (float x in new[] { -0.25f, 0.25f })
                foreach (float z in new[] { -0.4f, 0.38f })
                    DriftPortBuilder.Cube(legs, new Vector3(x - 0.07f, 0f, z - 0.07f), new Vector3(x + 0.07f, 0.5f, z + 0.07f));
            var head = new MeshBuilder();
            DriftPortBuilder.Cube(head, new Vector3(-0.17f, -0.2f, 0f), new Vector3(0.17f, 0.18f, 0.42f));
            DriftPortBuilder.Cube(head, new Vector3(-0.3f, 0.02f, 0.06f), new Vector3(0.3f, 0.1f, 0.16f)); // ears
            var sheepMeshes = (kit.Mesh(body, "SheepBody"), kit.Mesh(legs, "SheepLegs"), kit.Mesh(head, "SheepHead"));
            var flock = DriftPortBuilder.Group(parent, "Sheep");
            float ground = land.Height(centre);
            flock.localPosition = new Vector3(centre.x, ground, centre.y);
            for (int k = 0; k < 14; k++)
            {
                var sheep = DriftPortBuilder.Group(flock, "Sheep");
                sheep.localScale = Vector3.one * (0.85f + (k % 4) * 0.08f);
                var headPivot = DriftPortBuilder.Group(sheep, "Head");
                headPivot.localPosition = new Vector3(0f, 0.95f, 0.5f);
                DriftPortBuilder.Renderer(headPivot, "Head", sheepMeshes.Item3, face, ShadowCastingMode.On);
                DriftPortBuilder.Renderer(sheep, "Body", sheepMeshes.Item1, wool, ShadowCastingMode.On);
                DriftPortBuilder.Renderer(sheep, "Legs", sheepMeshes.Item2, face, ShadowCastingMode.On);
            }
            flock.gameObject.AddComponent<DriftWander>().Configure(fence - 6f, 0.012f);
        }

        // ---------- The canyon ----------

        static void CanyonExtras(Transform root, Spec spec, Track t, Land land, Kit kit, Look look, Vector2 towerAt)
        {
            Vector2 middle = Vector2.zero;
            foreach (var p in t.p) middle += new Vector2(p.x, p.z);
            middle /= t.Count;
            var random = new Random(77);
            Raptors(root, spec, kit, new[] { middle + new Vector2(-150f, 210f), middle + new Vector2(200f, -60f) }, 75f, new Color(0.13f, 0.11f, 0.1f));
            WindPump(root, spec, kit, look, towerAt + new Vector2(9f, 4f));
            for (int k = 0; k < 3; k++)
            {
                float a = 0.9f + k * 1.9f;
                Vector2 at = FindOpen(land, middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 190f, 14f, random);
                Pumpjack(root, spec, kit, new Vector3(at.x, -0.4f, at.y), a * Mathf.Rad2Deg, k * 2.1f);
            }
            Tumbleweeds(root, spec, kit, new Vector3(middle.x, 0f, middle.y - 235f), 90f, 10);
            Tumbleweeds(root, spec, kit, new Vector3(middle.x - 20f, 0f, middle.y + 245f), 90f, 8);
            Balloons(root, spec, kit, middle);
            PowerLine(root, spec, kit, look, land, t, middle);
        }

        // A farm wind pump by the water tower: a lattice tower, its many-bladed wheel turning, a tail vane behind it.
        static void WindPump(Transform root, Spec spec, Kit kit, Look look, Vector2 at)
        {
            var parent = DriftPortBuilder.Group(root, "Wind pump");
            parent.localPosition = new Vector3(at.x, -0.4f, at.y);
            parent.localRotation = Quaternion.Euler(0f, 210f, 0f);
            var lattice = new MeshBuilder();
            const float height = 11f;
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Vector3 foot = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.6f, top = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.35f + Vector3.up * height;
                Vector3 along = top - foot, across = Vector3.Cross(along.normalized, Vector3.up).normalized * 0.07f;
                lattice.Quad(foot - across, top - across, top + across, foot + across, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, foot);
                lattice.Quad(foot + across, top + across, top - across, foot - across, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, -foot);
            }
            for (float y = 2f; y < height; y += 3f)
            {
                float r = Mathf.Lerp(1.6f, 0.35f, y / height);
                DriftPortBuilder.Cube(lattice, new Vector3(-r, y, -r), new Vector3(r, y + 0.08f, -r + 0.08f));
                DriftPortBuilder.Cube(lattice, new Vector3(-r, y, r - 0.08f), new Vector3(r, y + 0.08f, r));
            }
            DriftPortBuilder.Cube(lattice, new Vector3(-0.2f, height, -0.4f), new Vector3(0.2f, height + 0.4f, 0.6f)); // the head
            var vane = new MeshBuilder();
            DriftPortBuilder.Cube(vane, new Vector3(-0.04f, height + 0.1f, -3.2f), new Vector3(0.04f, height + 0.2f, -0.3f));
            DriftPortBuilder.Cube(vane, new Vector3(-0.03f, height - 0.4f, -4.4f), new Vector3(0.03f, height + 0.9f, -3f));
            var metal = Mat(spec, "WindPump_Metal", new Color(0.62f, 0.6f, 0.56f), 0.35f, 0.5f);
            DriftPortBuilder.Renderer(parent, "Tower", kit.Mesh(lattice, "WindPumpTower"), metal, ShadowCastingMode.On);
            DriftPortBuilder.Renderer(parent, "Vane", kit.Mesh(vane, "WindPumpVane"), kit.Red, ShadowCastingMode.On);
            var wheel = new MeshBuilder();
            int blades = 18;
            for (int k = 0; k < blades; k++)
            {
                float a = k * Mathf.PI * 2f / blades;
                Vector3 d = new(Mathf.Cos(a), Mathf.Sin(a), 0f), w = new(-Mathf.Sin(a), Mathf.Cos(a), 0f);
                Vector3 i0 = d * 0.5f, o0 = d * 2.1f;
                // Each blade twisted a little (its trailing edge set back).
                wheel.Quad(i0 - w * 0.09f, o0 - w * 0.2f, o0 + w * 0.2f + Vector3.forward * 0.12f, i0 + w * 0.09f + Vector3.forward * 0.05f,
                    Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.forward);
                wheel.Quad(i0 + w * 0.09f + Vector3.forward * 0.05f, o0 + w * 0.2f + Vector3.forward * 0.12f, o0 - w * 0.2f, i0 - w * 0.09f,
                    Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.back);
            }
            var hub = Piece(parent, "Wheel", kit.Mesh(wheel, "WindPumpWheel"), metal, new Vector3(0f, height + 0.2f, 0.9f), Quaternion.identity);
            hub.AddComponent<DriftSpin>().Configure(Vector3.forward, 70f, 0f);
        }

        // An oil pumpjack: its samson post and frame, the walking beam rocking on top with the horse's head at its front,
        // the crank and counterweights turning at its back, the rod riding up and down into the well.
        static void Pumpjack(Transform root, Spec spec, Kit kit, Vector3 at, float yaw, float phase)
        {
            var parent = DriftPortBuilder.Group(root, "Pumpjack");
            parent.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var yellow = Mat(spec, "Pumpjack_Yellow", new Color(0.86f, 0.62f, 0.1f), 0.35f, 0.3f);
            var dark = Mat(spec, "Pumpjack_Dark", new Color(0.18f, 0.18f, 0.2f), 0.3f, 0.4f);
            var frame = new MeshBuilder();
            DriftPortBuilder.Cube(frame, new Vector3(-1f, 0f, -3.5f), new Vector3(1f, 0.4f, 3.2f)); // skid
            foreach (float x in new[] { -0.6f, 0.6f })
            {
                // The samson post's legs, leaning in.
                Vector3 foot0 = new(x, 0.4f, -1.4f), foot1 = new(x, 0.4f, 1.2f), top = new(x * 0.4f, 4.4f, 0f);
                foreach (var foot in new[] { foot0, foot1 })
                {
                    Vector3 along = top - foot, across = Vector3.Cross(along.normalized, Vector3.right).normalized * 0.12f;
                    frame.Quad(foot - Vector3.right * 0.12f, top - Vector3.right * 0.12f, top + Vector3.right * 0.12f, foot + Vector3.right * 0.12f,
                        Vector2.zero, Vector2.up, Vector2.one, Vector2.right, across);
                    frame.Quad(foot + Vector3.right * 0.12f, top + Vector3.right * 0.12f, top - Vector3.right * 0.12f, foot - Vector3.right * 0.12f,
                        Vector2.zero, Vector2.up, Vector2.one, Vector2.right, -across);
                }
            }
            DriftPortBuilder.Cube(frame, new Vector3(-0.5f, 0.4f, -3.4f), new Vector3(0.5f, 1.6f, -2.4f)); // the gearbox
            DriftPortBuilder.Cube(frame, new Vector3(-0.25f, 0f, 3.4f), new Vector3(0.25f, 0.9f, 3.9f)); // the wellhead
            DriftPortBuilder.Renderer(parent, "Frame", kit.Mesh(frame, "PumpjackFrame"), dark, ShadowCastingMode.On);

            var beamPivot = DriftPortBuilder.Group(parent, "Beam");
            beamPivot.localPosition = new Vector3(0f, 4.5f, 0f);
            var beam = new MeshBuilder();
            DriftPortBuilder.Cube(beam, new Vector3(-0.22f, -0.3f, -3.2f), new Vector3(0.22f, 0.3f, 3f));
            // The horse's head: a curved plate at the front, here a stack of boxes stepping down.
            for (int k = 0; k < 5; k++)
            {
                float z = 3f + k * 0.18f, y0 = -1.1f + k * 0.12f, y1 = 0.45f - k * 0.08f;
                DriftPortBuilder.Cube(beam, new Vector3(-0.3f, y0, z), new Vector3(0.3f, y1, z + 0.2f));
            }
            DriftPortBuilder.Renderer(beamPivot, "Beam", kit.Mesh(beam, "PumpjackBeam"), yellow, ShadowCastingMode.On);

            var crankPivot = DriftPortBuilder.Group(parent, "Crank");
            crankPivot.localPosition = new Vector3(0f, 1.3f, -2.9f);
            var crank = new MeshBuilder();
            foreach (float x in new[] { -0.7f, 0.7f })
            {
                DriftPortBuilder.Cube(crank, new Vector3(x - 0.08f, -0.2f, -0.2f), new Vector3(x + 0.08f, 0.2f, 1.6f));
                DriftPortBuilder.Cube(crank, new Vector3(x - 0.15f, -0.6f, 1.2f), new Vector3(x + 0.15f, 0.6f, 2.1f)); // counterweight
            }
            DriftPortBuilder.Renderer(crankPivot, "Crank", kit.Mesh(crank, "PumpjackCrank"), dark, ShadowCastingMode.On);

            var rod = DriftPortBuilder.Group(parent, "Rod");
            rod.localPosition = new Vector3(0f, 2.2f, 3.55f);
            var rodMesh = new MeshBuilder();
            DriftPortBuilder.Cube(rodMesh, new Vector3(-0.03f, -1.4f, -0.03f), new Vector3(0.03f, 1.4f, 0.03f));
            DriftPortBuilder.Renderer(rod, "Rod", kit.Mesh(rodMesh, "PumpjackRod"), kit.Iron, ShadowCastingMode.Off);
            parent.gameObject.AddComponent<DriftPumpjack>().Configure(beamPivot, crankPivot, rod, 5.5f + phase * 0.3f, phase, 3.4f);
        }

        // Tumbleweeds bowling across the flats (DriftTumbleweeds), downwind along x.
        static void Tumbleweeds(Transform root, Spec spec, Kit kit, Vector3 centre, float yaw, int count)
        {
            var parent = DriftPortBuilder.Group(root, "Tumbleweeds");
            parent.SetLocalPositionAndRotation(centre, Quaternion.Euler(0f, yaw, 0f));
            var dry = Mat(spec, "Tumbleweed", new Color(0.62f, 0.5f, 0.32f), 0.05f);
            var random = new Random(55);
            var ball = new MeshBuilder();
            // A tangle: thin twigs every way through a ball.
            for (int k = 0; k < 40; k++)
            {
                var d = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f).normalized;
                var e = Vector3.Cross(d, Random3(random)).normalized * 0.025f;
                Vector3 a = -d * 0.5f, b = d * 0.5f;
                ball.Quad(a - e, b - e, b + e, a + e, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.Cross(d, e));
                ball.Quad(a + e, b + e, b - e, a - e, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, -Vector3.Cross(d, e));
            }
            var mesh = kit.Mesh(ball, "Tumbleweed");
            for (int k = 0; k < count; k++)
            {
                var weed = DriftPortBuilder.Renderer(parent, "Tumbleweed", mesh, dry, ShadowCastingMode.On).transform;
                weed.localScale = Vector3.one * (0.8f + (float)random.NextDouble() * 0.8f);
            }
            parent.gameObject.AddComponent<DriftTumbleweeds>().Configure(240f, 40f, 4.5f);
        }

        static Vector3 Random3(Random random) => new((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f);

        // Hot-air balloons drifting round high over the canyon (DriftOrbit): a striped envelope, a basket under it.
        static void Balloons(Transform root, Spec spec, Kit kit, Vector2 middle)
        {
            var parent = DriftPortBuilder.Group(root, "Balloons");
            parent.localPosition = new Vector3(middle.x, 0f, middle.y);
            var palettes = new[]
            {
                (Mat(spec, "Balloon_Red", new Color(0.86f, 0.18f, 0.12f), 0.3f), Mat(spec, "Balloon_Yellow", new Color(0.95f, 0.78f, 0.18f), 0.3f)),
                (Mat(spec, "Balloon_Blue", new Color(0.16f, 0.36f, 0.8f), 0.3f), Mat(spec, "Balloon_White", new Color(0.92f, 0.92f, 0.9f), 0.3f)),
                (Mat(spec, "Balloon_Green", new Color(0.2f, 0.6f, 0.36f), 0.3f), Mat(spec, "Balloon_Orange", new Color(0.95f, 0.5f, 0.12f), 0.3f)),
            };
            // The envelope's profile (radius at height), turned round in gores.
            (float y, float r)[] profile = { (0f, 0.7f), (1.5f, 1.4f), (4f, 4.4f), (7f, 6.4f), (10f, 7f), (13f, 6.4f), (15.5f, 4.6f), (17f, 2.2f), (17.6f, 0f) };
            const int gores = 16;
            var stripeA = new MeshBuilder();
            var stripeB = new MeshBuilder();
            for (int g = 0; g < gores; g++)
            {
                float a0 = g * Mathf.PI * 2f / gores, a1 = (g + 1) * Mathf.PI * 2f / gores;
                var mb = g % 2 == 0 ? stripeA : stripeB;
                for (int k = 0; k < profile.Length - 1; k++)
                {
                    var (y0, r0) = profile[k];
                    var (y1, r1) = profile[k + 1];
                    Vector3 P(float r, float y, float a) => new(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                    Vector3 mid = P((r0 + r1) * 0.5f, (y0 + y1) * 0.5f, (a0 + a1) * 0.5f);
                    mb.Quad(P(r0, y0, a0), P(r1, y1, a0), P(r1, y1, a1), P(r0, y0, a1), Vector2.zero, Vector2.up, Vector2.one, Vector2.right,
                        new Vector3(mid.x, 0f, mid.z));
                }
            }
            var basket = new MeshBuilder();
            DriftPortBuilder.Cube(basket, new Vector3(-0.8f, -4.2f, -0.8f), new Vector3(0.8f, -3f, 0.8f));
            var ropes = new MeshBuilder();
            foreach (var (x, z) in new[] { (-0.7f, -0.7f), (0.7f, -0.7f), (0.7f, 0.7f), (-0.7f, 0.7f) })
                DriftPortBuilder.Cube(ropes, new Vector3(x - 0.02f, -3f, z - 0.02f), new Vector3(x + 0.02f, 0.2f, z + 0.02f));
            var meshes = (kit.Mesh(stripeA, "BalloonA"), kit.Mesh(stripeB, "BalloonB"), kit.Mesh(basket, "BalloonBasket"), kit.Mesh(ropes, "BalloonRopes"));
            var heights = new[] { 150f, 190f, 125f };
            for (int k = 0; k < 3; k++)
            {
                var balloon = DriftPortBuilder.Group(parent, "Balloon");
                balloon.localPosition = new Vector3(0f, heights[k], 0f);
                var (a, b) = palettes[k];
                DriftPortBuilder.Renderer(balloon, "Envelope A", meshes.Item1, a, ShadowCastingMode.On);
                DriftPortBuilder.Renderer(balloon, "Envelope B", meshes.Item2, b, ShadowCastingMode.On);
                DriftPortBuilder.Renderer(balloon, "Basket", meshes.Item3, kit.Wood, ShadowCastingMode.On);
                DriftPortBuilder.Renderer(balloon, "Ropes", meshes.Item4, kit.Black, ShadowCastingMode.Off);
            }
            parent.gameObject.AddComponent<DriftOrbit>().Configure(330f, 2.2f, 12f);
        }

        // A line of wooden telephone poles from the paddock out across the flats to the canyon wall, wires sagging between.
        static void PowerLine(Transform root, Spec spec, Kit kit, Look look, Land land, Track t, Vector2 middle)
        {
            var parent = DriftPortBuilder.Group(root, "Power line");
            int start = StartSample(t, spec.course);
            Vector3 inward = Inward(t, start);
            Vector2 from = new Vector2(t.p[start].x, t.p[start].z) + new Vector2(inward.x, inward.z) * 60f;
            // Out toward the far wall, avoiding the course: the way from the middle through the paddock, turned a little.
            Vector2 dir = (from - middle).normalized;
            if (dir.sqrMagnitude < 0.5f) dir = Vector2.right;
            dir = new Vector2(dir.x * 0.94f - dir.y * 0.34f, dir.x * 0.34f + dir.y * 0.94f);
            var poles = new MeshBuilder();
            var wires = new MeshBuilder();
            var tops = new List<Vector3>();
            for (float d = 0f; d < 700f; d += 38f)
            {
                Vector2 p = from + dir * d;
                if (land.DistanceToRoad(p) < 14f) continue;
                float h = land.Height(p);
                if (h > 40f) break; // up against the cliff
                Vector3 foot = new(p.x, h - 0.3f, p.y);
                Box(poles, foot, new Vector3(dir.x, 0f, dir.y), 0.26f, 0.26f, 8.5f);
                Vector3 across = new Vector3(-dir.y, 0f, dir.x);
                Box(poles, foot + Vector3.up * 7.6f - across * 0f, across, 0.14f, 2.2f, 0.16f);
                tops.Add(foot + Vector3.up * 7.75f);
            }
            for (int k = 0; k + 1 < tops.Count; k++)
                foreach (float s in new[] { -0.9f, 0f, 0.9f })
                {
                    Vector3 across = new Vector3(-dir.y, 0f, dir.x) * s;
                    Vector3 a = tops[k] + across, b = tops[k + 1] + across;
                    const int segments = 8;
                    for (int j = 0; j < segments; j++)
                    {
                        float u0 = j / (float)segments, u1 = (j + 1) / (float)segments;
                        Vector3 p0 = Vector3.Lerp(a, b, u0) + Vector3.down * Mathf.Sin(u0 * Mathf.PI) * 0.9f;
                        Vector3 p1 = Vector3.Lerp(a, b, u1) + Vector3.down * Mathf.Sin(u1 * Mathf.PI) * 0.9f;
                        Vector3 side = Vector3.Cross((p1 - p0).normalized, Vector3.up).normalized * 0.025f;
                        wires.Quad(p0 - side, p1 - side, p1 + side, p0 + side, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.up);
                        wires.Quad(p0 + side, p1 + side, p1 - side, p0 - side, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.down);
                    }
                }
            DriftPortBuilder.Renderer(parent, "Poles", kit.Mesh(poles, "Poles"), look.Timber, ShadowCastingMode.On);
            DriftPortBuilder.Renderer(parent, "Wires", kit.Mesh(wires, "Wires"), kit.Black, ShadowCastingMode.Off);
        }

        // A thin plume of wood smoke from a chimney (the effects' smoke on a particle system), drifting off on the wind.
        static void ChimneySmoke(Transform parent, Vector3 at)
        {
            var smoke = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Fx/Materials/M_FxSmoke.mat");
            if (!smoke) return;
            var go = new GameObject("Chimney smoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var system = go.AddComponent<ParticleSystem>();
            var main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.72f, 0.72f, 0.74f, 0.45f), new Color(0.6f, 0.6f, 0.62f, 0.35f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var emission = system.emission;
            emission.rateOverTime = 4f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = 0.15f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0.8f);
            velocity.y = new ParticleSystem.MinMaxCurve(0f);
            velocity.z = new ParticleSystem.MinMaxCurve(0.3f);
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 4f)));
            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.4f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = smoke;
            FxLibrary.Dress(system, FxKind.Smoke, 0.3f);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = smoke;
        }

        // ================= Light and air =================

        static (Vector3 sun, Color sunColour, float intensity, Color fog, float density, Color sky, Color ambientSky, Color equator, Color ground, float ambient) Air(Theme theme) =>
            theme == Theme.Pass
                ? (new Vector3(17f, -62f, 0f), new Color(1f, 0.8f, 0.58f), 1.75f, new Color(0.8f, 0.76f, 0.74f), 0.0009f, new Color(0.52f, 0.64f, 0.84f),
                    new Color(0.5f, 0.6f, 0.85f), new Color(1f, 0.78f, 0.62f), new Color(0.3f, 0.3f, 0.28f), 1f)
                : (new Vector3(46f, 132f, 0f), new Color(1f, 0.92f, 0.78f), 1.9f, new Color(0.93f, 0.79f, 0.62f), 0.0013f, new Color(0.62f, 0.76f, 0.94f),
                    new Color(0.62f, 0.74f, 0.96f), new Color(1f, 0.85f, 0.68f), new Color(0.62f, 0.42f, 0.3f), 1.05f);

        static void Atmosphere(Transform root, Spec spec)
        {
            var a = Air(spec.theme);
            root.gameObject.AddComponent<DriftAtmosphere>().Configure(a.sun, a.sunColour, a.intensity, a.fog, a.density, a.sky, a.ambientSky, a.equator, a.ground, a.ambient);
        }

        // The scene's own lighting settings (seen while editing it alone; in play the Playground's are used, and the
        // DriftAtmosphere sets them).
        static void ApplySceneLook(Spec spec)
        {
            var a = Air(spec.theme);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = a.fog;
            RenderSettings.fogDensity = a.density;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = a.ambientSky;
            RenderSettings.ambientEquatorColor = a.equator;
            RenderSettings.ambientGroundColor = a.ground;
            RenderSettings.skybox = null;
        }

        // ================= Pictures =================

        /// <summary>Views of the open map into <paramref name="folder"/>: from above, the start, the bends, the land.</summary>
        static void Capture(Spec spec, string folder)
        {
            Directory.CreateDirectory(folder);
            var scene = SceneManager.GetActiveScene();
            var root = scene.GetRootGameObjects().First(x => x.name.StartsWith(spec.RootPrefix)).transform;
            var track = new Track(spec.course.Line3(3f));
            Vector3 o = root.position;
            var a = Air(spec.theme);
            var sun = new GameObject("Capture sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(a.sun);
            sun.color = a.sunColour;
            sun.intensity = a.intensity;
            sun.shadows = LightShadows.Soft;
            ApplySceneLook(spec);
            var camera = new GameObject("Capture camera").AddComponent<Camera>();
            camera.farClipPlane = 1500f;
            camera.fieldOfView = 60f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = a.sky;
            int start = StartSample(track, spec.course);
            var corners = Corners(track).OrderByDescending(i => Mathf.Abs(track.turn[i])).ToList();

            void Shot(string name, Vector3 from, Vector3 at)
            {
                camera.transform.position = o + from;
                camera.transform.LookAt(o + at);
                const int w = 1600, h = 900;
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), tex.EncodeToJPG(90));
                camera.targetTexture = null;
                RenderTexture.active = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }

            Vector3 s = track.p[start], f = track.Dir(start), inward = Inward(track, start);
            Shot("00_warmup", new Vector3(-260f, 260f, -420f), Vector3.zero);
            Shot("01_overview", new Vector3(-260f, 260f, -420f), new Vector3(0f, 0f, 20f));
            Shot("02_start_chase", s - f * 26f + Vector3.up * 3f, s + f * 30f + Vector3.up * 1f);
            Shot("03_start_side", s - inward * 30f + f * 10f + Vector3.up * 8f, s + inward * 20f);
            for (int k = 0; k < Mathf.Min(3, corners.Count); k++)
            {
                int i = corners[k];
                Vector3 c = track.p[i], come = track.Dir(i - 12);
                Shot($"04_bend{k}_chase", track.p[(i - 14 + track.Count) % track.Count] - come * 6f + Vector3.up * 2.6f, c + Vector3.up * 1.2f);
                Shot($"05_bend{k}_air", c - come * 40f + Vector3.up * 30f + inward * 10f, c);
            }
            Shot("06_land_low", s + f * 60f - inward * 4f + Vector3.up * 2.5f, s + f * 60f - inward * 400f + Vector3.up * 60f);
            Shot("07_land_far", new Vector3(0f, 40f, -260f), new Vector3(0f, 60f, 400f));
            camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            camera.orthographic = true;
            camera.orthographicSize = 300f;
            Shot("08_plan", new Vector3(0f, 500f, 0f), new Vector3(0f, 0f, 0.01f));
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(sun.gameObject);
        }
    }
}

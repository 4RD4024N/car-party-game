using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.Surfaces;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace CarParty.TrackGen.Game.EditorTools
{
    /// <summary>
    /// The drift mode's generated maps. The centre line is a <see cref="DriftCourse"/> fitted as control points, so the mode's
    /// scoring zones, grid and bots fit the road to the centimetre; change the corners there, not in the definition.
    /// The scene keeps the generator (the track is built as it loads) and, under "Dressing", what stands round the track.
    /// </summary>
    public static partial class DriftTracks
    {
        const string MapsFolder = "Assets/_Game/Scenes/Maps/";
        const string PlaygroundPath = "Assets/_Game/Scenes/Playground.unity";
        const string TracksFolder = "Assets/_Game/TrackGen/Tracks/";
        const string CircuitPath = "Assets/_Game/TrackGen/Biomes/Biome_CircuitKit.asset";
        const string StandsPath = "Assets/_Game/TrackGen/Biomes/Biome_DriftStands.asset";
        const string Materials = "Assets/_Game/TrackGen/Materials/Drift";
        const string RaceMaterials = "Assets/_Game/TrackGen/Materials/Race/";
        const string TyreAtlas = "Assets/_Game/TrackGen/Materials/T_Drift_PaintedTyres.png";
        const string Kit = "Assets/_Game/Art/Drift/Prefabs/Individual/";

        /// <summary>DriftMode's centre.</summary>
        static readonly Vector3 Centre = new(-1400f, 300f, -2600f);

        const float PaddockDepth = 34f, PaddockLength = 92f;

        /// <summary>What one map adds to the drift tracks' common recipe.</summary>
        abstract class Map
        {
            public abstract string Key { get; }
            public abstract string Title { get; }
            public abstract DriftCourse Course { get; }
            public string ScenePath => MapsFolder + Course.Scene + ".unity";
            public string DefinitionPath => $"{TracksFolder}Drift_{Key}.asset";
            public string PropsPath => $"{TracksFolder}Drift_{Key}_Props.asset";
            /// <summary>The drive surface beyond the barriers.</summary>
            public abstract string Land { get; }

            /// <summary>Land, biome and whatever differs from the common bands and barriers.</summary>
            public abstract void Configure(TrackDefinition definition);
            public abstract void Components(GameObject generator);
            public abstract void Look(TrackGenerator generator);
            public abstract void Air(DriftAtmosphere air);
            /// <summary>With the land first built: yards to level and spots to keep clear. True: build again with them.</summary>
            public virtual bool Yards(Dresser on) => false;
            public abstract void Paddock(Dresser on, Transform group, Func<float, float, Vector3> at, Vector3 toRoad);
            /// <summary>Small things where the tyre wall begins.</summary>
            public abstract void WallEnd(Dresser on, Transform group, int sample, float outside);
            public abstract void Life(Dresser on);
            /// <summary>Height of made ground (a quay, a yard) under a spot; null: the land's own.</summary>
            public virtual float? Floor(Dresser on, Vector3 at) => null;
        }

        static readonly Map[] Maps = { new Desert(), new Rize(), new Port(), new Airport() };

        static Map Find(string key) => Maps.First(m => m.Key == key);

        [MenuItem("Car Party/Drift Generator/Rebuild Desert (Kızıl Çöl)")]
        static void BuildDesert() => BuildMenu("Desert");

        [MenuItem("Car Party/Drift Generator/Rebuild Rize (Rize Çay Vadisi)")]
        static void BuildRize() => BuildMenu("Rize");

        [MenuItem("Car Party/Drift Generator/Rebuild Port (Konteyner Limanı)")]
        static void BuildPort() => BuildMenu("Port");

        [MenuItem("Car Party/Drift Generator/Rebuild Airport (Uluslararası Havalimanı)")]
        static void BuildAirport() => BuildMenu("Airport");

        static void BuildMenu(string key)
        {
            var map = Find(key);
            if (!EditorUtility.DisplayDialog("Rebuild " + map.Title,
                    $"Build {map.Course.Scene} again from its course and settings?\n\nIts definition and everything under " +
                    "\"Dressing\" are made anew: changes made to them in the editor are lost.", "Build", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build(key);
            Register();
        }

        public static string Build(string key)
        {
            var map = Find(key);
            var course = map.Course;
            var definition = Definition(map, Line(course));

            var scene = SceneManager.GetSceneByPath(map.ScenePath);
            bool opened = !scene.isLoaded;
            if (opened)
                scene = File.Exists(map.ScenePath) ? EditorSceneManager.OpenScene(map.ScenePath, OpenSceneMode.Additive)
                    : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            foreach (var old in scene.GetRootGameObjects()) Object.DestroyImmediate(old);
            // the steps after a build know the map by its scene's name
            EditorSceneManager.SaveScene(scene, map.ScenePath);

            var go = new GameObject($"Track Generator ({map.Title})");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = Centre;
            var generator = go.AddComponent<TrackGenerator>();
            generator.Definition = definition;
            generator.BuildOnLoad = true;
            map.Components(go);
            Surfaces(go.AddComponent<TrackDriveSurfaces>(), map.Land);
            go.AddComponent<DriftTrackSetup>();
            if (!AssetDatabase.IsValidFolder(Materials)) AssetDatabase.CreateFolder("Assets/_Game/TrackGen/Materials", "Drift");
            map.Look(generator);
            CarParty.TrackGen.EditorTools.TrackGenMenu.FillMissingMaterials(generator);
            map.Air(go.AddComponent<DriftAtmosphere>());

            var result = generator.Generate();
            Physics.SyncTransforms();
            var dresser = new Dresser(map, scene, generator, result);
            if (map.Yards(dresser))
            {
                EditorUtility.SetDirty(definition);
                result = generator.Generate();
                Physics.SyncTransforms();
                dresser.Rebuilt(result);
            }
            dresser.Dress();
            Levels(map, dresser.Root);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, map.ScenePath);
            string report = $"[DriftTracks] {map.ScenePath}: {result.length:0} m, {result.analysis.corners.Count} corners, " +
                            $"{result.barriers.Count(b => b.type == BarrierType.TyreWall)} tyre wall pieces, {result.scatterCount} scattered, " +
                            $"{result.milliseconds:0} ms." + string.Concat(result.issues.Select(i => $"\n  {i.severity}: {i.message}"));
            if (result.HasErrors) Debug.LogError(report); else Debug.Log(report);
            if (opened) EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.SaveAssets();
            return report;
        }

        /// <summary>The course's middle line from its start line on, as control points the spline follows closely.</summary>
        public static List<Vector3> Line(DriftCourse course)
        {
            // the very line the mode scores on: another step would shift the heights between the corners
            var dense = course.Line3(3f);
            float left = course.StartDistance;
            Vector3 start = dense[0];
            for (int i = 0; i < dense.Count; i++)
            {
                Vector3 a = dense[i], b = dense[(i + 1) % dense.Count];
                float step = Vector3.Distance(a, b);
                if (left <= step)
                {
                    start = Vector3.Lerp(a, b, left / step);
                    break;
                }
                left -= step;
            }
            int near = Enumerable.Range(0, dense.Count).OrderBy(i => (dense[i] - start).sqrMagnitude).First();
            var turned = new List<Vector3>(dense.Count) { start };
            for (int k = 1; k < dense.Count; k++)
            {
                var p = dense[(near + k) % dense.Count];
                if (Vector3.Distance(p, start) > 1f) turned.Add(p);
            }
            return CentreLineFitter.Fit(turned, true, 0.06f, 12f, 30).points;
        }

        static TrackDefinition Definition(Map map, List<Vector3> line)
        {
            var course = map.Course;
            var d = AssetDatabase.LoadAssetAtPath<TrackDefinition>(map.DefinitionPath);
            if (!d)
            {
                d = ScriptableObject.CreateInstance<TrackDefinition>();
                AssetDatabase.CreateAsset(d, map.DefinitionPath);
            }
            d.closed = true;
            d.controlPoints = line.Select(p => new TrackControlPoint(p, course.Width * 0.5f)).ToList();
            d.sampling = new TrackSamplingSettings { spacing = 3f, maxAngleStep = 4f };
            d.analysis = new TrackAnalysisSettings();
            // paved right up to the barriers, wider where a slide runs out: nothing to snag a car going sideways
            d.bands = new TrackBandSettings
            {
                edgeLineWidth = 0.3f, kerbWidth = 1.2f, kerbCrown = 0.04f, grassWidth = 0f, pavedApron = 1.4f,
                runoffMin = 3.2f, runoffMax = 4.5f, runoffPerSpeedSquared = 0.008f, runoffLead = 14f, runoffTrail = 22f,
                asphaltRunoffAboveSpeed = 0f, blendLength = 16f, barrierGap = 0.4f,
            };
            d.barriers = new TrackBarrierSettings
            {
                concreteAroundStart = 46f, minRunLength = 12f, tyresAtCorners = true, apexTyres = 13f, paintBlock = 2.6f, tyreStack = 4, tyreRadius = 0.36f,
                armcoHeight = 0.85f,
            };
            d.debris = new TrackDebrisSettings { intensity = 0.6f, driftArcs = true, dirtTracks = false, gravelSpill = false, marbles = false };
            d.circuit = Stands();
            d.pit = new TrackPitSettings { enabled = false };
            d.trackside = new TracksideSettings { grandstandBelowSpeed = 60f, startGrandstandLength = 42f, brakeBoardMinDrop = 40f, marshalSpacing = 420f };
            map.Configure(d);
            d.terrain.flatZones = new List<TerrainFlatZone> { Paddock(line, course) };
            EditorUtility.SetDirty(d);
            return d;
        }

        /// <summary>The race tracks' curved stands without their catch fences, which would hide the painted tyres at the apexes.</summary>
        static TrackBiome Stands()
        {
            var kit = AssetDatabase.LoadAssetAtPath<TrackBiome>(StandsPath);
            if (kit) return kit;
            AssetDatabase.CopyAsset(CircuitPath, StandsPath);
            kit = AssetDatabase.LoadAssetAtPath<TrackBiome>(StandsPath);
            kit.venue.fences.enabled = false;
            EditorUtility.SetDirty(kit);
            return kit;
        }

        /// <summary>The way into the course from the start line (-1 left, 1 right of driving).</summary>
        static float Infield(List<Vector3> line)
        {
            Vector3 middle = Vector3.zero;
            foreach (var p in line) middle += p / line.Count;
            return Mathf.Sign(Vector3.Dot(middle - line[0], Vector3.Cross(Vector3.up, line[1] - line[0])));
        }

        static TerrainFlatZone Paddock(List<Vector3> line, DriftCourse course)
        {
            Vector3 forward = (line[1] - line[0]).normalized, inward = Vector3.Cross(Vector3.up, forward) * Infield(line);
            Vector3 at = line[0] + inward * (course.Width * 0.5f + 4f + PaddockDepth * 0.5f);
            return new TerrainFlatZone
            {
                center = new Vector2(at.x, at.z), size = new Vector2(PaddockDepth, PaddockLength), height = line[0].y, blend = 14f, sink = 0.04f,
                yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg,
            };
        }

        static void Surfaces(TrackDriveSurfaces surfaces, string land)
        {
            var ground = DriveSurfaceRegistry.Instance ? DriveSurfaceRegistry.Instance.Find(land) : null;
            if (!ground) Debug.LogError($"[DriftTracks] no {land} drive surface.");
            var so = new SerializedObject(surfaces);
            // the land beyond the barriers takes the grass band's ground
            so.FindProperty("grass").objectReferenceValue = ground;
            so.FindProperty("gravel").objectReferenceValue = ground;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- look

        static Material Tyres()
        {
            if (AssetImporter.GetAtPath(TyreAtlas) is TextureImporter importer && (importer.wrapMode != TextureWrapMode.Repeat || importer.textureCompression != TextureImporterCompression.Uncompressed))
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.anisoLevel = 4;
                importer.SaveAndReimport();
            }
            string path = Materials + "/M_Drift_PaintedTyres.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TyreAtlas));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material From(string name, string source, Action<Material> set)
        {
            string path = $"{Materials}/{name}.mat";
            var from = AssetDatabase.LoadAssetAtPath<Material>(source);
            if (!from) throw new FileNotFoundException(source);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(from) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            set(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Set(Material m, string property, string hex)
        {
            if (ColorUtility.TryParseHtmlString("#" + hex, out var colour)) m.SetColor(property, colour);
        }

        // ---- the map list

        /// <summary>Into the build and at the end of the drift mode's maps in the Playground.</summary>
        public static void Register()
        {
            foreach (var map in Maps)
                if (File.Exists(map.ScenePath) && EditorBuildSettings.scenes.All(s => s.path != map.ScenePath))
                    EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(map.ScenePath, true)).ToArray();

            var playground = SceneManager.GetSceneByPath(PlaygroundPath);
            bool opened = !playground.isLoaded;
            if (opened) playground = EditorSceneManager.OpenScene(PlaygroundPath, OpenSceneMode.Additive);
            bool changed = false;
            foreach (var mode in playground.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DriftMode>(true)))
            {
                var so = new SerializedObject(mode);
                var list = so.FindProperty("mapScenes");
                foreach (var map in Maps)
                {
                    if (!File.Exists(map.ScenePath)) continue;
                    if (Enumerable.Range(0, list.arraySize).Any(i => list.GetArrayElementAtIndex(i).stringValue == map.Course.Scene)) continue;
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = map.Course.Scene;
                    changed = true;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(playground);
                EditorSceneManager.SaveScene(playground);
            }
            if (opened) EditorSceneManager.CloseScene(playground, true);
        }

        /// <summary>Pictures of the map from the player's camera and above, without playing. Opens it alone; nothing is saved.</summary>
        public static void Capture(string key, string folder, bool night)
        {
            Directory.CreateDirectory(folder);
            var scene = EditorSceneManager.OpenScene(Find(key).ScenePath, OpenSceneMode.Single);
            var generator = scene.GetRootGameObjects().Select(g => g.GetComponent<TrackGenerator>()).First(g => g);
            var result = generator.Generate();
            var line = new TrackLine(result.samples, true, result.length);
            var airs = generator.GetComponents<DriftAtmosphere>();
            var air = new SerializedObject(night ? airs[^1] : airs[0]);
            if (generator.TryGetComponent(out HarbourNight change)) change.Show(night);
            Color Colour(string name) => air.FindProperty(name).colorValue;
            var sun = new GameObject("Capture sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(air.FindProperty("sunAngles").vector3Value);
            sun.color = Colour("sunColour");
            sun.intensity = air.FindProperty("sunIntensity").floatValue;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Colour("fogColour");
            RenderSettings.fogDensity = air.FindProperty("fogDensity").floatValue;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Colour("ambientSky");
            RenderSettings.ambientEquatorColor = Colour("ambientEquator");
            RenderSettings.ambientGroundColor = Colour("ambientGround");
            var camera = new GameObject("Capture camera").AddComponent<Camera>();
            camera.farClipPlane = 2500f;
            camera.fieldOfView = 62f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.Lerp(Colour("skyColour"), Colour("fogColour"), 0.35f);
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            var picture = new Texture2D(1600, 900, TextureFormat.RGB24, false);

            void Shot(string name, Vector3 from, Vector3 at)
            {
                camera.transform.position = Centre + from;
                camera.transform.LookAt(Centre + at);
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                picture.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                picture.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), picture.EncodeToJPG(88));
            }
            // as DriftMode's camera rides: 8 m behind, 3.4 m up
            void Chase(string name, int sample)
            {
                var s = result.samples[sample];
                Shot(name, s.position - s.tangent * 8f + Vector3.up * 3.4f, s.position + s.tangent * 12f + Vector3.up);
            }
            Shot("00_warmup", new Vector3(0f, 330f, -430f), Vector3.zero);
            Shot("01_air", new Vector3(-120f, 250f, -400f), new Vector3(0f, 0f, 0f));
            Chase("02_start", DebrisPlanner.Advance(line, 0, -22f));
            foreach (var corner in result.analysis.corners)
                Chase($"10_{corner.Label}", DebrisPlanner.Advance(line, corner.entry, -8f));
            var tight = result.analysis.corners.OrderByDescending(c => c.turnDegrees).First();
            var apex = result.samples[tight.apex];
            Shot("20_tight_air", apex.position + apex.right * tight.direction * 38f + Vector3.up * 24f, apex.position);
            Shot("21_wall", apex.position + apex.right * tight.direction * 3f - apex.tangent * 12f + Vector3.up * 2f, apex.position - apex.right * tight.direction * 12f + apex.tangent * 6f);
            var first = result.samples[0];
            Shot("22_paddock", first.position + Vector3.up * 16f - first.right * 24f - first.tangent * 40f, first.position + first.tangent * 12f);
            camera.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(picture);
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(sun.gameObject);
            EditorSceneManager.OpenScene(PlaygroundPath, OpenSceneMode.Single);
        }

        // ---- what stands round the track

        sealed class Dresser
        {
            public readonly TrackGenerator generator;
            public TrackBuildResult result;
            public TrackLine line;
            readonly Map map;
            readonly Transform root;
            public Transform Root => root;
            public readonly List<(Vector2 at, float radius)> taken = new();
            readonly Random random = new(41);

            public Dresser(Map map, Scene scene, TrackGenerator generator, TrackBuildResult result)
            {
                this.map = map;
                this.generator = generator;
                var go = new GameObject("Dressing");
                SceneManager.MoveGameObjectToScene(go, scene);
                go.transform.position = Centre;
                root = go.transform;
                Rebuilt(result);
            }

            /// <summary>The track as built now; what was claimed before is forgotten.</summary>
            public void Rebuilt(TrackBuildResult built)
            {
                result = built;
                line = new TrackLine(result.samples, true, result.length);
                taken.Clear();
                foreach (var mast in result.masts) taken.Add((Flat(mast.pose.position), 1.8f));
                foreach (var prop in result.trackside) taken.Add((Flat(prop.pose.position), 2f));
                foreach (var stand in result.stands)
                    for (int i = 0; i < stand.front.Count; i++)
                        for (float d = 0f; d < 9f; d += 3f) taken.Add((Flat(stand.front[i] + stand.outward[i] * d), 3f));
            }

            public void Dress()
            {
                AssetDatabase.DeleteAsset(map.PropsPath);
                AssetDatabase.CreateAsset(new Mesh { name = $"Drift_{map.Key}_Props" }, map.PropsPath);
                Start();
                foreach (var corner in result.analysis.corners)
                    if (corner.turnDegrees >= 40f) Corner(corner);
                map.Life(this);
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (!t.GetComponentInParent<PortCheer>(true) && !Moves(t))
                        GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
            }

            static bool Moves(Transform t)
            {
                for (; t; t = t.parent)
                    if (t.GetComponent<Animator>() || t.GetComponent<ParticleSystem>() || t.name.StartsWith("Moving")) return true;
                return false;
            }

            public float Rand(float a, float b) => a + (float)random.NextDouble() * (b - a);
            public static Vector2 Flat(Vector3 v) => new(v.x, v.z);
            public static Quaternion Facing(Vector3 direction) => Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, Vector3.up), Vector3.up);

            /// <summary>Beside the track, this far behind the barrier's face (side: -1 left, 1 right).</summary>
            public Vector3 Beside(int sample, float side, float behind)
            {
                var s = result.samples[line.Wrap(sample)];
                return s.PointAt(side * (TrackDistanceField.Outer(s, result.sections[line.Wrap(sample)], side > 0f) + behind));
            }

            public Vector3 Ground(Vector3 local)
            {
                if (map.Floor(this, local) is { } floor)
                {
                    local.y = floor;
                    return local;
                }
                var terrain = result.terrain;
                if (terrain) local.y = terrain.SampleHeight(Centre + local) + terrain.transform.position.y - Centre.y;
                return local;
            }

            /// <summary>Clear of every stretch of road and its barriers, and of what is already there.</summary>
            public bool Free(Vector3 p, float radius)
            {
                var flat = Flat(p);
                foreach (var (at, r) in taken)
                    if ((at - flat).sqrMagnitude < (r + radius) * (r + radius)) return false;
                for (int i = 0; i < line.Count; i++)
                {
                    var s = result.samples[i];
                    Vector3 d = p - s.position;
                    d.y = 0f;
                    bool right = Vector3.Dot(d, s.right) > 0f;
                    float keep = TrackDistanceField.Outer(s, result.sections[i], right) + 0.6f + Mathf.Min(radius, 4f);
                    if (d.sqrMagnitude < keep * keep) return false;
                }
                return true;
            }

            /// <summary>No road nearer than this past its barriers.</summary>
            public bool ClearOfRoad(Vector3 p, float radius)
            {
                for (int i = 0; i < line.Count; i++)
                {
                    var s = result.samples[i];
                    Vector2 d = Flat(p) - Flat(s.position);
                    float keep = Mathf.Max(TrackDistanceField.Outer(s, result.sections[i], true), TrackDistanceField.Outer(s, result.sections[i], false)) + 1.5f + radius;
                    if (d.sqrMagnitude < keep * keep) return false;
                }
                return true;
            }

            public GameObject Place(Transform parent, string prefab, Vector3 at, Quaternion rotation, float scale = 1f, float radius = 0f, bool mirror = false)
            {
                if (radius > 0f)
                {
                    if (!Free(at, radius)) return null;
                    taken.Add((Flat(at), radius));
                }
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefab.Contains("/") ? prefab : Kit + prefab + ".prefab");
                if (!asset)
                {
                    Debug.LogWarning($"[DriftTracks] no {prefab}.");
                    return null;
                }
                var go = OnePiece(asset, parent);
                go.transform.localPosition = Ground(at);
                go.transform.localRotation = rotation * asset.transform.localRotation;
                go.transform.localScale = Vector3.Scale(asset.transform.localScale * scale, new Vector3(mirror ? -1f : 1f, 1f, 1f));
                return go;
            }

            readonly Dictionary<GameObject, (Mesh mesh, Material[] materials)> baked = new();

            /// <summary>
            /// The prefab as one mesh with a submesh per material: these props are modelled in up to thirty parts, and all of
            /// them stand behind the barriers, where nothing can touch their colliders.
            /// </summary>
            GameObject OnePiece(GameObject prefab, Transform parent)
            {
                if (!baked.TryGetValue(prefab, out var look)) baked[prefab] = look = Bake(prefab);
                var go = new GameObject(prefab.name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = look.mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = look.materials;
                return go;
            }

            (Mesh mesh, Material[] materials) Bake(GameObject prefab)
            {
                var far = new HashSet<Renderer>();
                foreach (var group in prefab.GetComponentsInChildren<LODGroup>(true))
                    foreach (var lod in group.GetLODs().Skip(1))
                        far.UnionWith(lod.renderers);
                var parts = new Dictionary<Material, List<CombineInstance>>();
                var toRoot = prefab.transform.worldToLocalMatrix;
                foreach (var part in prefab.GetComponentsInChildren<MeshRenderer>())
                {
                    var mesh = part.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                    if (!mesh || !part.enabled || far.Contains(part)) continue;
                    var materials = part.sharedMaterials;
                    for (int i = 0; i < mesh.subMeshCount && materials.Length > 0; i++)
                    {
                        var material = materials[Mathf.Min(i, materials.Length - 1)];
                        // blanked lettering is an empty mesh: combined, its submesh vanishes and the materials after it shift
                        if (!material || mesh.GetIndexCount(i) == 0) continue;
                        // a palette model straight from its file still wears the importer's plain white
                        if (material.name == "Lit") material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Arenas/Palette_Track.mat");
                        if (!parts.TryGetValue(material, out var list)) parts[material] = list = new List<CombineInstance>();
                        list.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = toRoot * part.transform.localToWorldMatrix });
                    }
                }
                var pieces = new List<CombineInstance>();
                foreach (var list in parts.Values)
                {
                    var piece = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    piece.CombineMeshes(list.ToArray(), true, true);
                    pieces.Add(new CombineInstance { mesh = piece });
                }
                // chosen before combining: changing it on a filled mesh empties its triangles
                var whole = new Mesh
                {
                    name = prefab.name,
                    indexFormat = pieces.Sum(p => p.mesh.vertexCount) < 65536 ? UnityEngine.Rendering.IndexFormat.UInt16 : UnityEngine.Rendering.IndexFormat.UInt32,
                };
                whole.CombineMeshes(pieces.ToArray(), false, false);
                foreach (var piece in pieces) Object.DestroyImmediate(piece.mesh);
                whole.RecalculateBounds();
                AssetDatabase.AddObjectToAsset(whole, map.PropsPath);
                return (whole, parts.Keys.ToArray());
            }

            public Transform Group(string name, Transform parent = null)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent ? parent : root, false);
                return t;
            }

            public void Crowd(Transform parent, Func<int, Vector3> spot, Vector3 towards, int count)
            {
                var group = Group("Crowd", parent);
                for (int i = 0; i < count; i++)
                    Place(group, i % 3 == 0 ? "SpectatorStanding" : "SpectatorCheering", spot(i), Facing(towards) * Quaternion.Euler(0f, Rand(-22f, 22f), 0f),
                        radius: 0.45f);
                if (group.childCount == 0) Object.DestroyImmediate(group.gameObject);
                else group.gameObject.AddComponent<PortCheer>();
            }

            void Start()
            {
                var start = result.samples[0];
                Vector3 forward = Vector3.ProjectOnPlane(start.tangent, Vector3.up).normalized;
                float side = Infield(generator.Definition.controlPoints.Select(p => p.position).ToList());
                Vector3 inward = Vector3.Cross(Vector3.up, forward) * side;
                Vector3 toRoad = -inward;
                var paddock = Group("Paddock");
                float edge = TrackDistanceField.Outer(start, result.sections[0], side > 0f);
                Vector3 In(float along, float behind) => start.position + forward * along + inward * (edge + behind);

                // legs outside the walls either side
                var arch = Place(paddock, "FestivalArch", start.position + forward * 5f, Facing(-forward), 2f);
                if (arch) arch.transform.localPosition = new Vector3(arch.transform.localPosition.x, start.position.y - 0.1f, arch.transform.localPosition.z);

                for (int k = 0; k < 6; k++)
                {
                    float a = -37f + k * 14f;
                    Place(paddock, "ServiceTent", In(a, 13f), Facing(toRoad), 1.25f, 3.4f);
                    Place(paddock, k % 2 == 0 ? "TireRack" : "ToolChest", In(a + 4.6f, 11f), Facing(toRoad), 1.15f, 0.8f);
                    Place(paddock, "FloorJack", In(a - 4f, 8.5f), Facing(toRoad) * Quaternion.Euler(0f, 30f, 0f), 1f, 0.6f);
                    if (k % 2 == 1) Place(paddock, "FlightCase", In(a + 4.4f, 14f), Facing(forward), 1.1f, 0.8f);
                    for (int t = 0; t < 3; t++) Place(paddock, "SpareWheel", In(a - 4.8f + t * 0.95f, 15.5f), Facing(toRoad), 1.1f);
                }
                map.Paddock(this, paddock, In, toRoad);
                Place(paddock, "Generator", In(44f, 18f), Facing(toRoad), 1.2f, 1.4f);
                Place(paddock, "EventDisplay", In(30f, 5f), Facing(toRoad), 1.4f, 4f);
                foreach (float a in new[] { -24f, 20f }) Place(paddock, "Floodlight", In(a, 3f), Facing(toRoad), 1.7f, 1f);
                for (int k = -5; k <= 5; k++)
                    if (Mathf.Abs(k) > 1)
                    {
                        int at = DebrisPlanner.Advance(line, 0, k * 11f);
                        foreach (float s in new[] { -1f, 1f }) Place(paddock, "FlagBanner", Beside(at, s, 1.6f), Facing(forward), 1.5f, 0.5f);
                    }
                Crowd(paddock, i => In(-16f + i * 2.6f, 2.6f + Rand(0f, 1.4f)), toRoad, 10);
            }

            /// <summary>Boards and people where the slides end; heaps and drums where the tyre wall begins.</summary>
            void Corner(CornerInfo corner)
            {
                float outside = -corner.direction;
                var group = Group("Corner " + corner.Label);
                Vector3 oncoming = -result.samples[corner.entry].tangent;
                float around = line.Forward(corner.entry, corner.exit);

                // arrows along the first two thirds, readable on the way in
                int boards = Mathf.Clamp(Mathf.RoundToInt(around / 11f), 3, 7);
                for (int k = 0; k < boards; k++)
                {
                    int at = DebrisPlanner.Advance(line, corner.entry, around * (0.1f + 0.75f * k / (boards - 1)));
                    Vector3 toRoad = -result.samples[at].right * outside;
                    Place(group, "RaceChevron", Beside(at, outside, 2.3f), Facing(oncoming.normalized + toRoad), 1.7f, 0.8f, mirror: corner.direction < 0);
                }
                // flags down the exit
                for (int k = 0; k < 4; k++)
                {
                    int at = DebrisPlanner.Advance(line, corner.exit, 3f + k * 7f);
                    Place(group, "FlagBanner", Beside(at, outside, 2.2f), Facing(-result.samples[at].right * outside), 1.5f, 0.6f);
                }
                int lead = DebrisPlanner.Advance(line, corner.entry, -16f);
                map.WallEnd(this, group, lead, outside);
                int trail = DebrisPlanner.Advance(line, corner.exit, 32f);
                for (int k = 0; k < 2; k++)
                    Place(group, "TireBarrier", Beside(DebrisPlanner.Advance(line, trail, k * 3.2f), outside, 2.2f), Facing(result.samples[trail].right), 1.2f, 1.2f);

                if (corner.turnDegrees < 75f) return;
                // the people stand back from the boards, behind a fence, opposite the apex
                int apex = corner.apex;
                Vector3 look = -result.samples[apex].right * outside;
                for (int k = -2; k <= 2; k++)
                {
                    int at = DebrisPlanner.Advance(line, apex, k * 2.7f);
                    Place(group, "CrowdFence", Beside(at, outside, 5.2f), Facing(-result.samples[at].right * outside), 1.1f, 1.2f);
                }
                Crowd(group, i => Beside(DebrisPlanner.Advance(line, apex, (i % 5 - 2) * 2.4f + Rand(-0.5f, 0.5f)), outside, 7f + i / 5 * 1.5f + Rand(0f, 0.5f)), look, 9);
                Place(group, "Floodlight", Beside(DebrisPlanner.Advance(line, corner.exit, -2f), outside, 4.6f),
                    Facing(-result.samples[corner.exit].right * outside), 1.6f, 1f);
            }

            public Transform Copy(Transform from, Transform parent)
            {
                var go = Object.Instantiate(from.gameObject, parent, false);
                go.name = from.name;
                go.transform.SetLocalPositionAndRotation(from.localPosition, from.localRotation);
                return go.transform;
            }

            /// <summary>Onto the nearest free, level ground to the hint.</summary>
            public void Settle(Transform thing, Vector3 hint, float radius)
            {
                for (int k = 0; k < 400; k++)
                {
                    float a = k * 2.4f, r = Mathf.Sqrt(k) * 5f;
                    var p = Ground(new Vector3(hint.x + Mathf.Cos(a) * r, 0f, hint.z + Mathf.Sin(a) * r));
                    if (!Free(p, radius + 3f)) continue;
                    float low = p.y, high = p.y;
                    for (int s = 0; s < 8; s++)
                    {
                        float y = Ground(p + Quaternion.Euler(0f, s * 45f, 0f) * Vector3.forward * radius).y;
                        low = Mathf.Min(low, y);
                        high = Mathf.Max(high, y);
                    }
                    if (high - low > 1.2f) continue;
                    p.y = low;
                    thing.localPosition = p;
                    taken.Add((Flat(p), radius));
                    return;
                }
                Debug.LogWarning($"[DriftTracks] no room for {thing.name}; left out.");
                Object.DestroyImmediate(thing.gameObject);
            }
        }
    }
}

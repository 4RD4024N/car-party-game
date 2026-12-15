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
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = System.Random;
using Track = CarParty.EditorTools.DriftPortBuilder.Track;
using MeshBuilder = CarParty.EditorTools.DriftPortBuilder.MeshBuilder;
using Kit = CarParty.EditorTools.DriftPortBuilder.Kit;

namespace CarParty.EditorTools
{
    /// <summary>Dresses the Drift Pass course as Rize tea terraces on a foggy morning; rebuilt when course, models or Version change.</summary>
    public static class DriftTeaBuilder
    {
        /// <summary>Raise to force a rebuild.</summary>
        const int Version = 3; // 2: dry road, no drizzle, track palette; 3: the kit (Black Sea trees, homesteads, tea works, rocks)
        static readonly Vector3 Center = new(-1400f, 300f, -2600f);
        const string ScenesFolder = "Assets/_Game/Scenes/Maps";
        const string Folder = "Assets/_Game/Art/Drift/TeaGenerated";
        const string Surfaces = "Assets/_Game/Art/Surfaces";
        const string Models = "Assets/_Game/Art/Arenas";
        const string RootPrefix = "Drift Tea #";

        static DriftCourse Course => DriftCourses.Pass;
        static string ScenePath => $"{ScenesFolder}/{Course.Scene}.unity";

        // key, size as the script fits them (x width, z length, y height)
        static readonly (string key, Vector3 size)[] Parts =
        {
            ("DriftTeaTerrace", new Vector3(3f, 1.2f, 10f)), ("DriftTeaTerraceLow", new Vector3(3f, 1.2f, 10f)), ("DriftTeaWall", new Vector3(0.85f, 2.25f, 10f)),
            ("DriftTeaHut", new Vector3(6.4f, 5.4f, 5.4f)), ("DriftTeaCable", new Vector3(2.2f, 9f, 0.9f)), ("DriftTeaCableStation", new Vector3(7f, 6f, 7f)),
            ("DriftTeaSack", new Vector3(0.9f, 2.2f, 0.9f)), ("DriftTeaVillage", new Vector3(150f, 46f, 90f)), ("DriftTeaStall", new Vector3(6f, 4.2f, 4f)),
            // the kit, real size (DriftTeaKitNature, DriftTeaKitBuild and DriftTeaKitProp.py; sizes from their reports)
            K("SpruceTall", 6f, 18f, 6f), K("SpruceTallLow", 6f, 18f, 6f), K("SpruceMid", 4.4f, 11f, 4.4f), K("SpruceMidLow", 4.4f, 11f, 4.4f),
            K("SpruceYoung", 2.8f, 5.5f, 2.8f), K("SpruceYoungLow", 2.8f, 5.5f, 2.8f), K("AlderA", 6f, 13f, 6f), K("AlderALow", 6f, 13f, 6f),
            K("AlderB", 5.6f, 9.5f, 5.6f), K("AlderBLow", 5.6f, 9.5f, 5.6f), K("Chestnut", 11f, 12f, 11f), K("ChestnutLow", 11f, 12f, 11f),
            K("Hazel", 4.2f, 3.6f, 4.2f), K("HazelLow", 4.2f, 3.6f, 4.2f), K("TeaBush", 1.1f, 0.9f, 1.1f), K("TeaRowEnd", 3f, 1.2f, 2.5f),
            K("Rhododendron", 2.6f, 2f, 2.4f), K("Fern", 1.5f, 0.8f, 1.5f), K("BoulderS", 1.5f, 1f, 1.3f), K("BoulderL", 3f, 2.1f, 2.6f),
            K("Cascade", 6f, 3.4f, 4.5f),
            K("Serender", 4f, 6f, 4f), K("House", 8.6f, 8f, 7.8f), K("WeighShed", 6f, 4f, 4f), K("Bridge", 4.5f, 7.5f, 26f),
            K("WallCornerOut", 1.5f, 2.25f, 1.5f), K("WallCornerIn", 2.22f, 2.25f, 2.22f), K("WallEndA", 0.85f, 2.25f, 2f), K("WallEndB", 0.85f, 2.25f, 2f),
            K("Fence", 0.2f, 1.25f, 4f), K("FencePost", 0.2f, 1.25f, 0.2f), K("Gate", 0.9f, 2.9f, 4f), K("Fountain", 1.5f, 2f, 0.8f),
            K("Factory", 40f, 18f, 25f),
            K("Basket", 0.6f, 0.75f, 0.45f), K("BasketFull", 0.6f, 0.92f, 0.45f), K("SackPile", 2.03f, 1.2f, 1.52f), K("Rail", 1f, 0.7f, 4f),
            K("RailEnd", 0.6f, 1f, 1f), K("Cart", 0.9f, 1.09f, 2.4f), K("Crate", 0.8f, 0.55f, 0.55f), K("CrateStack", 1.69f, 0.99f, 0.69f),
            K("Table", 1.1f, 1.02f, 1.91f), K("Bench", 2f, 0.92f, 0.7f), K("Milestone", 0.44f, 0.72f, 0.28f), K("Tarp", 4f, 0.4f, 3f),
            K("Hay", 2f, 2.6f, 2f), K("Logs", 2f, 1.05f, 0.8f), K("Barrel", 0.62f, 0.99f, 0.62f), K("HoseReel", 0.72f, 0.84f, 0.97f),
        };

        const string KitPrefix = "DriftTeaKit";
        static (string, Vector3) K(string name, float width, float height, float length) => (KitPrefix + name, new Vector3(width, height, length));

        static string ModelPath(string key) => $"{Models}/{key}.fbx";

        static string Stamp()
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            string text = Course.Signature + "|v" + Version;
            foreach (var (key, _) in Parts)
                if (File.Exists(ModelPath(key)))
                    text += "|" + Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(ModelPath(key))));
            return Hash128.Compute(text).ToString().Substring(0, 10);
        }

        static bool OutOfDate() =>
            Parts.All(p => File.Exists(ModelPath(p.key))) &&
            (!File.Exists(ScenePath) || !File.ReadAllText(ScenePath).Contains("m_Name: " + RootPrefix + Stamp()));

        public static void BuildIfOutOfDate()
        {
            if (!OutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Build();
                Debug.Log($"[CarParty] {Course.Scene} built as {DriftTeaDrizzle.MapName}.");
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Drift/Rebuild Rize Çay Bahçeleri (Map_Drift_Pass)", priority = 42)]
        public static void Build()
        {
            if (Parts.Any(p => !File.Exists(ModelPath(p.key))))
            {
                Debug.LogError("[CarParty] Art/Arenas/DriftTea*.fbx are missing: run ArtSource/Maps/_build/DriftTea.py and DriftTeaKit*.py in Blender first.");
                return;
            }
            // models first, so a broken import leaves the scene as it was
            EnsureFolder(Folder);
            EnsureFolder(Folder + "/Vegetation");
            var palette = Palette();
            modelMeshes.Clear();
            var baked = new Baked(palette);

            Scene scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects())
                if (go.name != "MapLinks") Object.DestroyImmediate(go);

            var root = new GameObject(RootPrefix + Stamp()).transform;
            root.position = Center;
            var kit = new Kit();
            var look = new Look(kit, palette);
            var track = new Track(Course.Line3(3f));
            var road = new Road(Course);
            var land = new Land(track, road);

            Tarmac(root, track, road, kit, look);
            Walls(root, track, road, kit, look, baked);
            Markings(root, track, road, Course, kit);
            // paddock and banks first: they tell the land where to stay flat
            Paddock(root, track, road, land, kit, look, baked);
            Trackside(root, track, road, land);
            Vector2 hillFoot = new(-215f, 190f), hillTop = new(-430f, 370f);
            // before the hill cable: its top station stands in the factory's yard
            Factory(root, hillFoot, hillTop, land, baked);
            Cableway(root, "Infield cable line", new Vector2(-70f, -30f), new Vector2(-30f, 75f), 3, land, kit, look, baked);
            Cableway(root, "Hill cable line", hillFoot, hillTop, 6, land, kit, look, baked);
            Villages(root, land, look, baked);
            Huts(root, track, road, land, look, baked);
            // the kit's dressing levels its own yards and keeps rows and trees off them, so it comes before the terrain
            Homesteads(root, track, road, land, baked);
            TeaWorks(root, road, land, baked);
            Wilds(root, track, road, land, baked);
            Milestones(root, track, road, land, baked);
            BuildTerrain(root, land, look, baked);
            Horizon(root, kit, look);
            Fog(root, land);
            // no drizzle: the art rules keep every map dry
            Marshals(root, track, road);
            Atmosphere(root);

            MarkStatic(root);
            kit.Save(Folder + "/Meshes.asset");
            ApplySceneLook();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static void MarkStatic(Transform root)
        {
            var moving = new HashSet<Transform>();
            foreach (var b in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (b is PortCheer or DriftWave or DriftCableway or DriftTeaDrizzle)
                    moving.Add(b.transform);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == root || t.GetComponent<ParticleSystem>() || t.GetComponent<Terrain>()) continue;
                bool under = false;
                for (var x = t; x && x != root; x = x.parent)
                    if (moving.Contains(x)) { under = true; break; }
                if (!under) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        // the race tracks' palette (Map Track Palette), not CityPalette
        static Material Palette() => PrototypeBuilder.ParkTrackPalette();

        sealed class Part
        {
            public readonly List<Vector3> vertices = new(), normals = new();
            public readonly List<Vector2> uvs = new();
            public readonly List<int> triangles = new();
            Bounds? bounds;

            public Bounds Bounds
            {
                get
                {
                    if (bounds.HasValue) return bounds.Value;
                    var b = new Bounds(vertices[0], Vector3.zero);
                    foreach (var v in vertices) b.Encapsulate(v);
                    bounds = b;
                    return b;
                }
            }

            public Mesh Fresh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            }
        }

        sealed class Baked
        {
            public readonly Material palette;
            public readonly Part terrace, terraceLow, wall, hut, pylon, station, sack, village, stall;
            // by name without the prefix; not placed yet: TeaRowEnd, WallCornerOut, WallCornerIn
            public readonly Dictionary<string, Part> kit = new();

            public Baked(Material palette)
            {
                this.palette = palette;
                terrace = Bake("DriftTeaTerrace", feet: -0.3f);
                terraceLow = Bake("DriftTeaTerraceLow", feet: -0.3f);
                wall = Bake("DriftTeaWall", feet: -0.4f, courseFaceAtZero: true);
                hut = Bake("DriftTeaHut");
                pylon = Bake("DriftTeaCable");
                station = Bake("DriftTeaCableStation");
                sack = Bake("DriftTeaSack", hangFromTop: true);
                village = Bake("DriftTeaVillage");
                stall = Bake("DriftTeaStall");
                // wall pieces share the wall tile's section, the cart is modelled riding its rail
                foreach (var (key, _) in Parts)
                    if (key.StartsWith(KitPrefix))
                        kit[key.Substring(KitPrefix.Length)] = Bake(key, feet: key.Contains("KitWall") ? -0.4f : key.EndsWith("KitCart") ? 0.46f : 0f,
                            courseFaceAtZero: key.Contains("KitWallEnd"));
            }

            static Part Bake(string key, float feet = 0f, bool courseFaceAtZero = false, bool hangFromTop = false)
            {
                string path = ModelPath(key);
                if (AssetImporter.GetAtPath(path) == null) AssetDatabase.ImportAsset(path);
                if (AssetImporter.GetAtPath(path) is ModelImporter model)
                {
                    bool changed = model.materialImportMode != ModelImporterMaterialImportMode.None || model.addCollider || model.importAnimation
                                   || model.importCameras || model.importLights || !model.isReadable;
                    model.materialImportMode = ModelImporterMaterialImportMode.None;
                    model.addCollider = false;
                    model.importAnimation = false;
                    model.importCameras = false;
                    model.importLights = false;
                    model.animationType = ModelImporterAnimationType.None;
                    model.isReadable = true;
                    if (changed) model.SaveAndReimport();
                }
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!asset) throw new InvalidOperationException($"[CarParty] {path} did not import.");
                var part = new Part();
                var turn = Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f));
                foreach (var filter in asset.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh = filter.sharedMesh;
                    if (!mesh) continue;
                    Matrix4x4 m = turn * filter.transform.localToWorldMatrix;
                    int first = part.vertices.Count;
                    var v = mesh.vertices;
                    var n = mesh.normals;
                    var uv = mesh.uv;
                    for (int i = 0; i < v.Length; i++)
                    {
                        part.vertices.Add(m.MultiplyPoint3x4(v[i]));
                        part.normals.Add(n.Length == v.Length ? m.MultiplyVector(n[i]).normalized : Vector3.up);
                        part.uvs.Add(uv.Length == v.Length ? uv[i] : Vector2.zero);
                    }
                    for (int s = 0; s < mesh.subMeshCount; s++)
                        foreach (int t in mesh.GetTriangles(s))
                            part.triangles.Add(first + t);
                }
                if (part.vertices.Count == 0) throw new InvalidOperationException($"[CarParty] {path} has no mesh.");

                var bounds = new Bounds(part.vertices[0], Vector3.zero);
                foreach (var v in part.vertices) bounds.Encapsulate(v);
                var want = Parts.First(p => p.key == key).size;
                float scale = want.y / Mathf.Max(bounds.size.y, 1e-4f);
                if (Mathf.Abs(bounds.size.x * scale - want.x) > want.x * 0.1f || Mathf.Abs(bounds.size.z * scale - want.z) > want.z * 0.1f)
                    Debug.LogWarning($"[CarParty] {key} arrives {bounds.size * scale}, expected {want}: its axes are not what the builder takes them for.");
                float y0 = hangFromTop ? bounds.max.y : bounds.min.y;
                float x0 = courseFaceAtZero ? bounds.min.x : bounds.center.x;
                for (int i = 0; i < part.vertices.Count; i++)
                {
                    Vector3 v = part.vertices[i];
                    part.vertices[i] = new Vector3((v.x - x0) * scale, (v.y - y0) * scale + feet, (v.z - bounds.center.z) * scale);
                }
                return part;
            }
        }

        static GameObject Place(Transform parent, string name, Part part, Kit kit, Material palette, Vector3 at, float yaw, Vector3? scale = null, bool shadows = true)
        {
            var go = DriftPortBuilder.Renderer(parent, name, ModelMesh(part, name, kit), palette, shadows ? ShadowCastingMode.On : ShadowCastingMode.Off);
            go.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            if (scale.HasValue) go.transform.localScale = scale.Value;
            return go;
        }

        static readonly Dictionary<Part, Mesh> modelMeshes = new();
        static Mesh ModelMesh(Part part, string name, Kit kit)
        {
            if (modelMeshes.TryGetValue(part, out var mesh) && mesh) return mesh;
            mesh = part.Fresh(name);
            kit.Add(mesh);
            modelMeshes[part] = mesh;
            return mesh;
        }

        // a kit part; with a ground it is solid, a box over its bounds drawn in by fit
        static GameObject Prop(Transform parent, Baked baked, string name, Vector3 at, float yaw, string ground = null, float scale = 1f, float fit = 0.9f,
            bool shadows = true)
        {
            var part = baked.kit[name];
            var go = Place(parent, name, part, Kit.Current, baked.palette, at, yaw, scale == 1f ? (Vector3?)null : Vector3.one * scale, shadows);
            if (ground == null) return go;
            Hull(go, part, fit);
            DriveSurfaceTag.Set(go, DriveGround(ground));
            return go;
        }

        static void Hull(GameObject go, Part part, float fit)
        {
            var box = go.AddComponent<BoxCollider>();
            box.center = part.Bounds.center;
            box.size = Vector3.Scale(part.Bounds.size, new Vector3(fit, 1f, fit));
        }

        static DriveSurface DriveGround(string name)
        {
            var surface = DriveSurfaceRegistry.Instance.Find(name);
            if (!surface || !EditorUtility.IsPersistent(surface))
                Debug.LogError($"[CarParty] {Course.Scene}: no {name} drive surface asset (Car Party → Surfaces → Create Drive Surface Assets).");
            return surface;
        }

        sealed class Look
        {
            public readonly Material Palette, Verge, Bark, Leaves, LeavesDark, Spruce, Slab, Horizon, Road, Rain;

            public Look(Kit kit, Material palette)
            {
                Palette = palette;
                Verge = Surface("Verge", "Gravel", new Color(0.56f, 0.56f, 0.54f), 0.35f);
                Bark = Paint("Bark", new Color(0.24f, 0.19f, 0.15f), 0.15f);
                Leaves = Paint("Leaves", new Color(0.2f, 0.44f, 0.2f), 0.25f);
                LeavesDark = Paint("Leaves_Dark", new Color(0.13f, 0.33f, 0.17f), 0.25f);
                Spruce = Paint("Spruce", new Color(0.08f, 0.21f, 0.14f), 0.2f);
                Slab = Surface("Paddock", "Concrete", new Color(0.56f, 0.57f, 0.56f), 0.4f);
                Horizon = Paint("Horizon", new Color(0.46f, 0.54f, 0.5f), 0.05f);

                string roadPath = Folder + "/WetAsphalt.mat";
                Road = AssetDatabase.LoadAssetAtPath<Material>(roadPath);
                if (!Road)
                {
                    Road = new Material(kit.Asphalt);
                    AssetDatabase.CreateAsset(Road, roadPath);
                }
                else Road.CopyPropertiesFromMaterial(kit.Asphalt);
                // dry slate asphalt (the name stays for the asset's links)
                Road.SetColor("_BaseColor", new Color(0.27f, 0.29f, 0.33f));
                Road.SetFloat("_Smoothness", 0.3f);
                EditorUtility.SetDirty(Road);

                string rainPath = Folder + "/Drizzle.mat";
                Rain = AssetDatabase.LoadAssetAtPath<Material>(rainPath);
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (!Rain)
                {
                    Rain = new Material(shader);
                    AssetDatabase.CreateAsset(Rain, rainPath);
                }
                Rain.shader = shader;
                Rain.SetFloat("_Surface", 1f);
                Rain.SetFloat("_Blend", 0f);
                Rain.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                Rain.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                Rain.SetFloat("_ZWrite", 0f);
                Rain.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                Rain.SetOverrideTag("RenderType", "Transparent");
                Rain.renderQueue = (int)RenderQueue.Transparent;
                Rain.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(Rain);
            }

            static Material Paint(string name, Color color, float smoothness, float metallic = 0f)
            {
                string path = $"{Folder}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m)
                {
                    m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(m, path);
                }
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Smoothness", smoothness);
                m.SetFloat("_Metallic", metallic);
                EditorUtility.SetDirty(m);
                return m;
            }

            static Material Surface(string name, string surface, Color tint, float smoothness, float scale = 0.33f)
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

        static void Tarmac(Transform root, Track t, Road r, Kit kit, Look look)
        {
            var tarmac = new MeshBuilder();
            DriftPortBuilder.Strip(tarmac, t, -r.edge, r.edge, 0f, 0f, 8f, _ => Vector3.up);
            var mesh = kit.Mesh(tarmac, "Road");
            var go = DriftPortBuilder.Renderer(root, "Course tarmac", mesh, look.Road, ShadowCastingMode.Off);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;

            var verge = new MeshBuilder();
            foreach (float side in new[] { -1f, 1f })
                DriftPortBuilder.Strip(verge, t, side * r.edge, side * r.verge, -0.02f, -0.32f, 3f, _ => Vector3.up);
            var vergeMesh = kit.Mesh(verge, "Verge");
            DriftPortBuilder.Renderer(root, "Verges", vergeMesh, look.Verge, ShadowCastingMode.Off).AddComponent<MeshCollider>().sharedMesh = vergeMesh;
        }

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

        // whole number of 10 m tiles per lap so the ends meet
        static void Walls(Transform root, Track t, Road r, Kit kit, Look look, Baked baked)
        {
            var parent = DriftPortBuilder.Group(root, "Walls");
            int tiles = Mathf.Max(1, Mathf.RoundToInt(t.length / 10f));
            float length = t.length / tiles;
            const int tilesInChunk = 24;
            int n = t.Count;
            foreach (float side in new[] { -1f, 1f })
            {
                for (int chunk = 0; chunk * tilesInChunk < tiles; chunk++)
                {
                    var mb = new MeshBuilder();
                    for (int k = chunk * tilesInChunk; k < Mathf.Min(tiles, (chunk + 1) * tilesInChunk); k++)
                    {
                        int first = mb.vertices.Count;
                        foreach (var v in baked.wall.vertices)
                        {
                            // left side is turned about the vertical, not mirrored, so faces stay outward
                            float u = side > 0f ? (v.z + 5f) / 10f : (5f - v.z) / 10f;
                            float d = Mathf.Repeat((k + Mathf.Clamp01(u)) * length, t.length);
                            int i = Sample(t, d);
                            float end = t.AlongEnd(i);
                            float frac = Mathf.Clamp01((d - t.along[i]) / Mathf.Max(end - t.along[i], 0.001f));
                            float s = side * (r.edge + v.x);
                            mb.vertices.Add(Vector3.Lerp(t.At(i, s, v.y), t.At((i + 1) % n, s, v.y), frac));
                            mb.normals.Add(Vector3.up);
                        }
                        mb.uvs.AddRange(baked.wall.uvs);
                        foreach (int index in baked.wall.triangles) mb.triangles.Add(first + index);
                    }
                    var mesh = kit.Mesh(mb, side > 0f ? "WallRight" + chunk : "WallLeft" + chunk);
                    mesh.RecalculateNormals();
                    mesh.RecalculateTangents();
                    DriftPortBuilder.Renderer(parent, "Wall", mesh, look.Palette, ShadowCastingMode.On);
                }
            }

            var red = new MeshBuilder();
            var white = new MeshBuilder();
            foreach (float side in new[] { -1f, 1f })
            {
                float next = 0f;
                for (int i = 0; i < t.Count; i++)
                {
                    if (t.along[i] < next) continue;
                    next = t.along[i] + 4f;
                    if (!t.Bend(i)) continue;
                    var mb = (int)(t.along[i] / 4f) % 2 == 0 ? red : white;
                    Box(mb, t.At(i, side * (r.edge - 0.03f), 0.6f), t.Dir(i), 0.05f, 0.5f, 0.5f);
                }
            }
            DriftPortBuilder.Renderer(parent, "Boards red", kit.Mesh(red, "BoardsRed"), kit.Red, ShadowCastingMode.Off);
            DriftPortBuilder.Renderer(parent, "Boards white", kit.Mesh(white, "BoardsWhite"), kit.White, ShadowCastingMode.Off);
            BarrierCollider(parent, t, r, kit);
        }

        static int Sample(Track t, float distance)
        {
            int lo = 0, hi = t.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (t.along[mid] <= distance) lo = mid;
                else hi = mid - 1;
            }
            return lo;
        }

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

        sealed class Land
        {
            public const float Size = 1500f, Bottom = -24f, Range = 460f;
            public const float Step = 2.4f;
            public const float TeaReach = 530f;
            readonly Track track;
            readonly Road road;
            public readonly Vector2 middle;
            public readonly List<(Vector2 centre, Vector2 half, float yaw)> flats = new();
            public readonly List<(Vector2 centre, float radius)> reserved = new();
            public readonly List<(Vector2 a, Vector2 b)> corridors = new();
            // yards levelled after the terraces are shaped
            public readonly List<(Vector2 centre, float radius, float blend, float level)> pads = new();
            public readonly List<(Vector2 at, float yaw)> huts = new();
            // cable stations, with the way their line runs on
            public readonly List<(Vector2 at, Vector2 along)> stations = new();
            public readonly (Vector2 centre, float radius, float level)[] hilltops =
            {
                (new Vector2(50f, 430f), 92f, 62.4f + Step * 0.3f),
                (new Vector2(470f, -60f), 92f, 72f + Step * 0.3f),
            };
            readonly Dictionary<(int, int), List<int>> cells = new();
            const float Cell = 30f;

            public Land(Track track, Road road)
            {
                this.track = track;
                this.road = road;
                middle = Vector2.zero;
                foreach (var p in track.p) middle += new Vector2(p.x, p.z);
                middle /= track.Count;
                for (int i = 0; i < track.Count; i++)
                {
                    var key = Key(new Vector2(track.p[i].x, track.p[i].z));
                    if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<int>();
                    list.Add(i);
                }
            }

            static (int, int) Key(Vector2 p) => (Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell));

            public float DistanceToRoad(Vector2 point) => DistanceToRoad(point, out _);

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

            public float Flatness(Vector2 p)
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

            public float Wild(Vector2 p) => Wild(p, out _, out _);

            float Wild(Vector2 p, out float d, out float roadHeight)
            {
                d = DistanceToRoad(p, out roadHeight);
                float lift = roadHeight * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(25f, 150f, d)));
                return Hills(p) + lift;
            }

            float Hills(Vector2 p)
            {
                float r = (p - middle).magnitude;
                float rolling = (Fbm(p * (1f / 130f), 3, 11) - 0.5f) * 22f;
                float hills = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(180f, 420f, r)) * (14f + Fbm(p * (1f / 150f), 4, 23) * 46f);
                float far = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(380f, 720f, r)) * (40f + Ridged(p * (1f / 420f), 4, 37) * 150f);
                float h = rolling + hills + far;
                foreach (var (centre, radius, level) in hilltops)
                {
                    float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius, radius * 2.1f, (p - centre).magnitude));
                    h = Mathf.Lerp(h, level, w);
                }
                return h;
            }

            public float Height(Vector2 p)
            {
                float wild = Wild(p, out float d, out float roadHeight);
                float bed = roadHeight - 0.4f;
                float amount = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TeaReach - 40f, TeaReach + 50f, (p - middle).magnitude));
                float stepped = Mathf.Lerp(wild, Terrace(wild), amount);
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(road.verge + 1f, road.verge + 46f, d));
                float h = Mathf.Lerp(Mathf.Lerp(bed, stepped, rise), bed, Flatness(p));
                foreach (var (centre, radius, blend, level) in pads)
                {
                    float far = (p - centre).magnitude;
                    if (far < radius + blend) h = Mathf.Lerp(level, h, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius, radius + blend, far)));
                }
                return h;
            }

            // a level yard; rows and trees stay off it
            public void Level(Vector2 centre, float radius, float blend, float level)
            {
                pads.Add((centre, radius, blend, level));
                reserved.Add((centre, radius + 1f));
            }

            public (float low, float high) Span(Vector2 p, float radius)
            {
                float low = Height(p), high = low;
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 4f, h = Height(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (k < 8 ? radius : radius * 0.5f));
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                }
                return (low, high);
            }

            public bool Clear(Vector2 p, float reach)
            {
                foreach (var (centre, radius) in reserved)
                    if ((p - centre).magnitude < radius + reach) return false;
                return true;
            }

            // free ground: reach metres all round stay off the road's side (fromRoad from its middle), the flats, the cables and everything reserved
            public bool Open(Vector2 p, float reach, float fromRoad)
            {
                if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > Size * 0.5f - reach - 20f) return false;
                if (DistanceToRoad(p) < fromRoad + reach || !Clear(p, reach) || InCorridor(p, reach + 4f) || Flatness(p) > 0.02f) return false;
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f;
                    if (Flatness(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * reach) > 0.02f) return false;
                }
                return true;
            }

            public static float Terrace(float h)
            {
                float k = h / Step, floor = Mathf.Floor(k), f = k - floor;
                return (floor + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((f - 0.72f) / 0.28f))) * Step;
            }

            public static float Grove(Vector2 p) => Fbm(p * (1f / 70f), 3, 77);
            public const float GroveLine = 0.6f;

            public bool Reserved(Vector2 p)
            {
                foreach (var (centre, radius) in reserved)
                    if ((p - centre).sqrMagnitude < radius * radius) return true;
                return false;
            }

            public bool InCorridor(Vector2 p, float width)
            {
                foreach (var (a, b) in corridors)
                {
                    Vector2 ab = b - a;
                    float tt = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                    if ((a + ab * tt - p).sqrMagnitude < width * width) return true;
                }
                return false;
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

        static void BuildTerrain(Transform root, Land land, Look look, Baked baked)
        {
            string dataPath = Folder + "/Terrain.asset";
            AssetDatabase.DeleteAsset(dataPath);
            var data = new TerrainData { heightmapResolution = HeightRes };
            data.size = new Vector3(Land.Size, Land.Range, Land.Size);
            AssetDatabase.CreateAsset(data, dataPath);
            float half = Land.Size * 0.5f;

            var heights = new float[HeightRes, HeightRes];
            var metres = new float[HeightRes, HeightRes];
            for (int z = 0; z < HeightRes; z++)
                for (int x = 0; x < HeightRes; x++)
                {
                    var p = new Vector2(x / (float)(HeightRes - 1) * Land.Size - half, z / (float)(HeightRes - 1) * Land.Size - half);
                    float h = land.Height(p);
                    metres[z, x] = h;
                    heights[z, x] = Mathf.Clamp01((h - Land.Bottom) / Land.Range);
                }
            data.SetHeights(0, 0, heights);

            var layers = new[]
            {
                Layer("Grass", "Grass", new Color(0.5f, 0.72f, 0.4f), 9f), Layer("MossyStone", "RockCliff", new Color(0.56f, 0.64f, 0.5f), 7f),
                Layer("Gravel", "Gravel", new Color(0.62f, 0.62f, 0.58f), 5f), Layer("Soil", "Dirt", new Color(0.52f, 0.4f, 0.3f), 6f),
            };
            data.terrainLayers = layers;
            data.alphamapResolution = SplatRes;
            var splat = new float[SplatRes, SplatRes, layers.Length];
            float cellM = Land.Size / (HeightRes - 1);
            for (int z = 0; z < SplatRes; z++)
                for (int x = 0; x < SplatRes; x++)
                {
                    float hx = x / (float)(SplatRes - 1) * (HeightRes - 1), hz = z / (float)(SplatRes - 1) * (HeightRes - 1);
                    int ix = Mathf.Clamp(Mathf.RoundToInt(hx), 1, HeightRes - 2), iz = Mathf.Clamp(Mathf.RoundToInt(hz), 1, HeightRes - 2);
                    float dx = (metres[iz, ix + 1] - metres[iz, ix - 1]) / (2f * cellM), dz = (metres[iz + 1, ix] - metres[iz - 1, ix]) / (2f * cellM);
                    float slope = Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
                    var p = new Vector2(x / (float)(SplatRes - 1) * Land.Size - half, z / (float)(SplatRes - 1) * Land.Size - half);
                    float road = land.DistanceToRoad(p);
                    float patch = Land.Fbm(p * (1f / 25f), 3, 19);
                    float r = (p - land.middle).magnitude;
                    float stone = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f, 36f, slope));
                    float gravel = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 12f + patch * 6f, road - 8f))) * (1f - stone);
                    float tea = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Land.TeaReach - 20f, Land.TeaReach + 40f, r)))
                                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Land.GroveLine - 0.02f, Land.GroveLine + 0.04f, Land.Grove(p))));
                    float[] w = new float[layers.Length];
                    w[1] = stone;
                    w[2] = gravel;
                    w[3] = tea * Mathf.Lerp(0.45f, 1f, patch) * (1f - stone) * (1f - gravel);
                    w[0] = Mathf.Max(0f, 1f - w[1] - w[2] - w[3]);
                    float sum = w.Sum();
                    for (int l = 0; l < w.Length; l++) splat[z, x, l] = w[l] / Mathf.Max(sum, 1e-4f);
                }
            data.SetAlphamaps(0, 0, splat);

            var prototypes = Vegetation(look, baked);
            data.treePrototypes = prototypes.Select(p => new TreePrototype { prefab = p.prefab }).ToArray();
            var random = new Random(7);
            var instances = TeaRows(land, metres, random);
            int rows = instances.Count;
            PlantTrees(land, metres, prototypes, instances, random);
            data.SetTreeInstances(instances.ToArray(), true);
            Debug.Log($"[CarParty] {Course.Scene}: {rows} tea row tiles and {instances.Count - rows} trees planted.");
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Land";
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(-half, Land.Bottom, -half);
            var terrain = go.GetComponent<Terrain>();
            terrain.materialTemplate = TerrainMaterial();
            terrain.heightmapPixelError = 5f;
            terrain.basemapDistance = 300f;
            terrain.treeDistance = 680f;
            terrain.treeBillboardDistance = terrain.treeDistance;
            terrain.treeMaximumFullLODCount = 100000;
            terrain.drawInstanced = true;
            terrain.shadowCastingMode = ShadowCastingMode.On;
        }

        static TerrainLayer Layer(string name, string surface, Color tint, float tile)
        {
            string path = $"{Folder}/{name}.terrainlayer";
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

        static Material TerrainMaterial()
        {
            string path = $"{Folder}/Terrain.mat";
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

        const int TeaPrototype = 0;

        static float SampleMetres(float[,] metres, Vector2 p)
        {
            float half = Land.Size * 0.5f, cell = Land.Size / (HeightRes - 1);
            float fx = Mathf.Clamp((p.x + half) / cell, 0f, HeightRes - 1.001f), fz = Mathf.Clamp((p.y + half) / cell, 0f, HeightRes - 1.001f);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            return Mathf.Lerp(Mathf.Lerp(metres[iz, ix], metres[iz, ix + 1], tx), Mathf.Lerp(metres[iz + 1, ix], metres[iz + 1, ix + 1], tx), tz);
        }

        static List<TreeInstance> TeaRows(Land land, float[,] metres, Random random)
        {
            const int stride = 4;
            int res = (HeightRes - 1) / stride + 1;
            float cell = Land.Size / (res - 1), half = Land.Size * 0.5f;
            var wild = new float[res, res];
            float low = float.MaxValue, high = float.MinValue;
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    var p = new Vector2(x * cell - half, z * cell - half);
                    if ((p - land.middle).magnitude > Land.TeaReach + 60f) { wild[z, x] = float.NaN; continue; }
                    float h = land.Wild(p);
                    wild[z, x] = h;
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                }

            float SlopeAt(Vector2 p)
            {
                int ix = Mathf.Clamp(Mathf.RoundToInt((p.x + half) / cell), 1, res - 2), iz = Mathf.Clamp(Mathf.RoundToInt((p.y + half) / cell), 1, res - 2);
                float dx = (wild[iz, ix + 1] - wild[iz, ix - 1]) / (2f * cell), dz = (wild[iz + 1, ix] - wild[iz - 1, ix]) / (2f * cell);
                return float.IsNaN(dx) || float.IsNaN(dz) ? 9f : Mathf.Sqrt(dx * dx + dz * dz);
            }

            float clear = new Road(Course).verge + 4f;
            var placed = new List<(Vector2 c, Vector2 dir)>();
            var buckets = new Dictionary<(int, int), List<int>>();
            (int, int) Bucket(Vector2 c) => (Mathf.FloorToInt(c.x / 14f), Mathf.FloorToInt(c.y / 14f));

            bool Free(Vector2 c, Vector2 dir)
            {
                var (bx, bz) = Bucket(c);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (!buckets.TryGetValue((bx + dx, bz + dz), out var list)) continue;
                        foreach (int i in list)
                            if (Overlap(c, dir, placed[i].c, placed[i].dir)) return false;
                    }
                return true;
            }

            bool Suits(Vector2 c, Vector2 dir, float maxSlope)
            {
                Vector2 e0 = c - dir * 5f, e1 = c + dir * 5f, side = new Vector2(dir.y, -dir.x) * 1.5f;
                if ((c - land.middle).magnitude > Land.TeaReach) return false;
                if (SlopeAt(c) > maxSlope) return false;
                if (land.DistanceToRoad(c) < clear || land.DistanceToRoad(e0) < clear || land.DistanceToRoad(e1) < clear) return false;
                if (Land.Grove(c) > Land.GroveLine || Land.Grove(e0) > Land.GroveLine || Land.Grove(e1) > Land.GroveLine) return false;
                if (land.Reserved(c) || land.Reserved(e0) || land.Reserved(e1)) return false;
                if (land.Flatness(c) > 0.02f || land.Flatness(e0) > 0.02f || land.Flatness(e1) > 0.02f) return false;
                if (Mathf.Abs(SampleMetres(metres, e0) - SampleMetres(metres, e1)) > 0.55f) return false;
                float h = SampleMetres(metres, c);
                if (Mathf.Abs(SampleMetres(metres, e0) - h) > 0.4f || Mathf.Abs(SampleMetres(metres, e1) - h) > 0.4f) return false;
                if (Mathf.Abs(SampleMetres(metres, c + side) - h) > 0.45f || Mathf.Abs(SampleMetres(metres, c - side) - h) > 0.45f) return false;
                return Free(c, dir);
            }

            var trees = new List<TreeInstance>();
            int firstLevel = Mathf.FloorToInt(low / Land.Step), lastLevel = Mathf.CeilToInt(high / Land.Step);
            foreach (var (fraction, maxSlope) in new[] { (0.36f, 0.62f), (0.1f, 0.15f), (0.62f, 0.15f), (0.23f, 0.085f), (0.49f, 0.085f) })
                for (int k = firstLevel; k <= lastLevel; k++)
                    foreach (var line in Contours(wild, res, cell, half, (k + fraction) * Land.Step))
                    {
                        float length = 0f;
                        for (int i = 1; i < line.Count; i++) length += Vector2.Distance(line[i - 1], line[i]);
                        const float spacing = 10.35f;
                        if (length < spacing) continue;
                        Vector2 last = default;
                        bool have = false;
                        foreach (var at in Resample(line, spacing))
                        {
                            if (have)
                            {
                                Vector2 chord = at - last;
                                float size = chord.magnitude;
                                if (size > 10.02f)
                                {
                                    Vector2 dir = chord / size, c = (at + last) * 0.5f;
                                    if (Suits(c, dir, maxSlope))
                                    {
                                        placed.Add((c, dir));
                                        var bucket = Bucket(c);
                                        if (!buckets.TryGetValue(bucket, out var list)) buckets[bucket] = list = new List<int>();
                                        list.Add(placed.Count - 1);
                                        float yaw = Mathf.Atan2(dir.x, dir.y);
                                        if (random.NextDouble() < 0.5) yaw += Mathf.PI;
                                        trees.Add(new TreeInstance
                                        {
                                            position = new Vector3((c.x + half) / Land.Size, 0f, (c.y + half) / Land.Size),
                                            prototypeIndex = TeaPrototype,
                                            widthScale = 1f,
                                            heightScale = 1f + (float)random.NextDouble() * 0.12f,
                                            rotation = yaw,
                                            color = Color.white,
                                            lightmapColor = Color.white,
                                        });
                                    }
                                }
                            }
                            last = at;
                            have = true;
                        }
                    }
            return trees;
        }

        static bool Overlap(Vector2 ca, Vector2 da, Vector2 cb, Vector2 db)
        {
            const float halfLength = 5.02f, halfWidth = 1.52f;
            Vector2 sa = new(da.y, -da.x), sb = new(db.y, -db.x), d = cb - ca;
            if (d.sqrMagnitude > 150f) return false;
            foreach (var axis in new[] { da, sa, db, sb })
            {
                float ra = Mathf.Abs(Vector2.Dot(axis, da)) * halfLength + Mathf.Abs(Vector2.Dot(axis, sa)) * halfWidth;
                float rb = Mathf.Abs(Vector2.Dot(axis, db)) * halfLength + Mathf.Abs(Vector2.Dot(axis, sb)) * halfWidth;
                if (Mathf.Abs(Vector2.Dot(axis, d)) > ra + rb) return false;
            }
            return true;
        }

        static IEnumerable<Vector2> Resample(List<Vector2> line, float spacing)
        {
            Vector2 at = line[0];
            yield return at;
            float need = spacing;
            for (int i = 1; i < line.Count; i++)
            {
                Vector2 from = at, to = line[i];
                float size = Vector2.Distance(from, to);
                while (size >= need && size > 0f)
                {
                    from = Vector2.Lerp(from, to, need / size);
                    yield return from;
                    size = Vector2.Distance(from, to);
                    need = spacing;
                }
                need -= size;
                at = to;
            }
        }

        // marching squares over the grid; NaN cells are skipped
        static List<List<Vector2>> Contours(float[,] h, int res, float cell, float half, float level)
        {
            var points = new Dictionary<long, Vector2>();
            var links = new Dictionary<long, List<long>>();
            long EdgeKey(int kind, int x, int z) => ((long)kind << 40) | ((long)x << 20) | (uint)z;
            void Link(long a, long b)
            {
                if (!links.TryGetValue(a, out var la)) links[a] = la = new List<long>(2);
                if (!links.TryGetValue(b, out var lb)) links[b] = lb = new List<long>(2);
                la.Add(b);
                lb.Add(a);
            }

            var keys = new long[4];
            for (int z = 0; z < res - 1; z++)
                for (int x = 0; x < res - 1; x++)
                {
                    float a = h[z, x], b = h[z, x + 1], c = h[z + 1, x + 1], d = h[z + 1, x];
                    if (float.IsNaN(a) || float.IsNaN(b) || float.IsNaN(c) || float.IsNaN(d)) continue;
                    int mask = (a >= level ? 1 : 0) | (b >= level ? 2 : 0) | (c >= level ? 4 : 0) | (d >= level ? 8 : 0);
                    if (mask == 0 || mask == 15) continue;
                    float X = x * cell - half, Z = z * cell - half;
                    int count = 0;
                    void Edge(float va, float vb, Vector2 pa, Vector2 pb, long key)
                    {
                        if (va >= level == vb >= level) return;
                        points[key] = Vector2.Lerp(pa, pb, (level - va) / (vb - va));
                        keys[count++] = key;
                    }
                    Edge(a, b, new Vector2(X, Z), new Vector2(X + cell, Z), EdgeKey(0, x, z));
                    Edge(b, c, new Vector2(X + cell, Z), new Vector2(X + cell, Z + cell), EdgeKey(1, x + 1, z));
                    Edge(c, d, new Vector2(X + cell, Z + cell), new Vector2(X, Z + cell), EdgeKey(0, x, z + 1));
                    Edge(d, a, new Vector2(X, Z + cell), new Vector2(X, Z), EdgeKey(1, x, z));
                    if (count == 2) Link(keys[0], keys[1]);
                    else if (count == 4)
                    {
                        Link(keys[0], keys[1]);
                        Link(keys[2], keys[3]);
                    }
                }

            var lines = new List<List<Vector2>>();
            var seen = new HashSet<long>();
            void Trace(long start)
            {
                var line = new List<Vector2>();
                long at = start;
                while (true)
                {
                    seen.Add(at);
                    line.Add(points[at]);
                    long next = -1;
                    foreach (long n in links[at])
                        if (!seen.Contains(n)) { next = n; break; }
                    if (next < 0) break;
                    at = next;
                }
                if (line.Count > 1) lines.Add(line);
            }
            foreach (var pair in links)
                if (pair.Value.Count == 1 && !seen.Contains(pair.Key)) Trace(pair.Key);
            foreach (var pair in links)
                if (!seen.Contains(pair.Key)) Trace(pair.Key);
            return lines;
        }

        sealed class Plant
        {
            public GameObject prefab;
            public string kind;
        }

        static List<Plant> Vegetation(Look look, Baked baked)
        {
            string folder = Folder + "/Vegetation";
            var list = new List<Plant>
            {
                // TeaPrototype first: its near look draws above 5% of screen height (~180 m)
                new() { kind = "tea", prefab = PrefabLod(folder, "TeaRow", baked.terrace.Fresh("TeaRow"), baked.terraceLow.Fresh("TeaRowLow"), 0.05f, 0.004f, baked.palette) },
            };
            // the kit's Black Sea trees, real size, each with its far look
            foreach (var (name, kind, nearUntil) in new[]
                     {
                         ("SpruceTall", "spruce", 0.08f), ("SpruceMid", "spruce", 0.08f), ("SpruceYoung", "sapling", 0.08f), ("AlderA", "alder", 0.09f),
                         ("AlderB", "alder", 0.09f), ("Chestnut", "chestnut", 0.09f), ("Hazel", "hazel", 0.06f),
                     })
                list.Add(new Plant { kind = kind, prefab = PrefabLod(folder, "Kit" + name, baked.kit[name].Fresh(name), baked.kit[name + "Low"].Fresh(name + "Low"), nearUntil, 0.012f, baked.palette) });
            // the code-made trees are not planted here any more; the lobby and the park maps still take these prefabs
            for (int k = 0; k < 3; k++)
                PrefabLod(folder, $"Alder{k}", RoundTree(k, true), RoundTree(k, false), 0.09f, 0.012f, look.Bark, k == 1 ? look.LeavesDark : look.Leaves);
            for (int k = 0; k < 2; k++)
                PrefabLod(folder, $"Spruce{k}", SpruceMesh(k), SpruceLowMesh(k), 0.08f, 0.012f, look.Bark, look.Spruce);
            PrefabLod(folder, "Hazel", Shrub(), RoundTree(7, false), 0.06f, 0.012f, look.Bark, look.Leaves);
            return list;
        }

        static GameObject PrefabLod(string folder, string name, Mesh near, Mesh far, float nearUntil, float cullBelow, params Material[] materials)
        {
            string prefabPath = $"{folder}/{name}.prefab";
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

        static Mesh RoundTree(int seed, bool detailed)
        {
            var random = new Random(300 + seed);
            var bark = new MeshBuilder();
            var leaves = new MeshBuilder();
            DriftPortBuilder.Cylinder(bark, Vector3.zero, 0.05f, 0.03f, 0.5f, detailed ? 7 : 4);
            if (detailed)
            {
                Blob(leaves, new Vector3(0f, 0.58f, 0f), new Vector3(0.36f, 0.3f, 0.36f), random, 2);
                for (int k = 0; k < 3; k++)
                {
                    float a = k * 2.1f + (float)random.NextDouble();
                    Blob(leaves, new Vector3(Mathf.Cos(a) * 0.2f, 0.56f + (float)random.NextDouble() * 0.16f, Mathf.Sin(a) * 0.2f), Vector3.one * (0.2f + (float)random.NextDouble() * 0.08f), random, 1);
                }
            }
            else Blob(leaves, new Vector3(0f, 0.6f, 0f), new Vector3(0.42f, 0.36f, 0.42f), random, 1);
            return Combine("Alder" + seed, bark, leaves);
        }

        static Mesh Shrub()
        {
            var random = new Random(411);
            var bark = new MeshBuilder();
            var leaves = new MeshBuilder();
            DriftPortBuilder.Cylinder(bark, Vector3.zero, 0.05f, 0.03f, 0.4f, 5);
            Blob(leaves, new Vector3(0f, 0.5f, 0f), new Vector3(0.5f, 0.42f, 0.5f), random, 2);
            return Combine("Hazel", bark, leaves);
        }

        static void Blob(MeshBuilder mb, Vector3 centre, Vector3 scale, Random random, int subdivisions)
        {
            var verts = new List<Vector3> { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            var faces = new List<(int, int, int)> { (0, 4, 3), (0, 3, 5), (0, 5, 2), (0, 2, 4), (1, 3, 4), (1, 5, 3), (1, 2, 5), (1, 4, 2) };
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
                float bump = 0.85f + 0.3f * Mathf.PerlinNoise(v.x * 2f + ox, v.z * 2f + v.y * 1.4f + oz);
                verts[i] = centre + Vector3.Scale(v * bump, scale);
            }
            foreach (var (a, b, c) in faces)
                mb.Triangle(verts[a], verts[b], verts[c], (verts[a] + verts[b] + verts[c]) / 3f - centre, 1.4f);
        }

        static Mesh SpruceLowMesh(int seed)
        {
            var random = new Random(100 + seed);
            var bark = new MeshBuilder();
            var needles = new MeshBuilder();
            DriftPortBuilder.Cylinder(bark, Vector3.zero, 0.03f, 0.02f, 0.2f, 4);
            JaggedCone(needles, new Vector3(0f, 0.12f, 0f), 0.2f, 0.88f, 6, random);
            return Combine("SpruceLow" + seed, bark, needles);
        }

        static Mesh SpruceMesh(int seed)
        {
            var random = new Random(100 + seed);
            var bark = new MeshBuilder();
            var needles = new MeshBuilder();
            DriftPortBuilder.Cylinder(bark, Vector3.zero, 0.03f, 0.01f, 0.42f, 7);
            int tiers = 6 + seed % 2;
            for (int k = 0; k < tiers; k++)
            {
                float t = k / (float)(tiers - 1);
                JaggedCone(needles, new Vector3(0f, Mathf.Lerp(0.12f, 0.76f, t), 0f), Mathf.Lerp(0.2f, 0.05f, t) * (0.9f + (float)random.NextDouble() * 0.2f), Mathf.Lerp(0.26f, 0.22f, t), 8, random);
            }
            return Combine("Spruce" + seed, bark, needles);
        }

        static void JaggedCone(MeshBuilder mb, Vector3 bottom, float radius, float height, int sides, Random random)
        {
            Vector3 tip = bottom + Vector3.up * height;
            var rim = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float a = (k + (float)random.NextDouble() * 0.3f) * Mathf.PI * 2f / sides;
                float r = radius * (k % 2 == 0 ? 1f : 0.78f);
                rim[k] = bottom + new Vector3(Mathf.Cos(a) * r, k % 2 == 0 ? -0.03f : 0.02f, Mathf.Sin(a) * r);
            }
            for (int k = 0; k < sides; k++)
            {
                Vector3 a = rim[k], b = rim[(k + 1) % sides];
                Vector3 outward = (a + b) * 0.5f - bottom;
                outward.y = 0f;
                mb.Triangle(a, b, tip, outward.normalized + Vector3.up * 0.4f);
                mb.Triangle(a, bottom + Vector3.up * 0.02f, b, Vector3.down);
            }
        }

        static void PlantTrees(Land land, float[,] metres, List<Plant> plants, List<TreeInstance> trees, Random random)
        {
            float half = Land.Size * 0.5f, cellM = Land.Size / (HeightRes - 1);
            float SlopeAt(Vector2 p)
            {
                int ix = Mathf.Clamp(Mathf.RoundToInt((p.x + half) / cellM), 1, HeightRes - 2), iz = Mathf.Clamp(Mathf.RoundToInt((p.y + half) / cellM), 1, HeightRes - 2);
                float dx = (metres[iz, ix + 1] - metres[iz, ix - 1]) / (2f * cellM), dz = (metres[iz + 1, ix] - metres[iz - 1, ix]) / (2f * cellM);
                return Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
            }
            int Index(string kind)
            {
                var options = plants.Select((p, i) => (p, i)).Where(x => x.p.kind == kind).Select(x => x.i).ToList();
                return options[random.Next(options.Count)];
            }
            void Add(Vector2 p, int prototype, float scale, float squash)
            {
                trees.Add(new TreeInstance
                {
                    position = new Vector3((p.x + half) / Land.Size, 0f, (p.y + half) / Land.Size),
                    prototypeIndex = prototype,
                    widthScale = scale * squash,
                    heightScale = scale,
                    rotation = (float)random.NextDouble() * Mathf.PI * 2f,
                    color = Color.Lerp(Color.white, new Color(0.8f, 0.85f, 0.75f), (float)random.NextDouble()),
                    lightmapColor = Color.white,
                });
            }

            const int tries = 110000;
            for (int k = 0; k < tries; k++)
            {
                var p = new Vector2(((float)random.NextDouble() - 0.5f) * Land.Size * 0.98f, ((float)random.NextDouble() - 0.5f) * Land.Size * 0.98f);
                float d = land.DistanceToRoad(p);
                if (d < 18f) continue;
                if (land.Reserved(p) || land.InCorridor(p, 9f) || land.Flatness(p) > 0.05f) continue;
                if (SlopeAt(p) > 34f) continue;
                float r = (p - land.middle).magnitude;
                float grove = Land.Grove(p);
                double roll = random.NextDouble();
                // the kit's trees are real size: scale only varies them
                float size = Mathf.Lerp(0.85f, 1.2f, (float)random.NextDouble()), squash = 0.92f + (float)random.NextDouble() * 0.18f;
                double pick = random.NextDouble();
                if (r < Land.TeaReach - 6f)
                {
                    if (grove < Land.GroveLine + 0.015f) continue;
                    if (d < 36f && roll > 0.3) continue;
                    // groves among the tea: alder and hazel, by the road nothing else; further in a chestnut or a spruce now and then
                    if (d < 36f) pick *= 0.72;
                    if (pick < 0.5) Add(p, Index("alder"), size, squash);
                    else if (pick < 0.72) Add(p, Index("hazel"), size, squash);
                    else if (pick < 0.86) Add(p, Index("chestnut"), size * 0.9f, 1f);
                    else Add(p, Index(pick < 0.94 ? "sapling" : "spruce"), size, squash);
                }
                else
                {
                    float clump = Land.Fbm(p * (1f / 60f), 3, 31);
                    float density = Mathf.InverseLerp(0.3f, 0.5f, clump) * Mathf.Lerp(0.9f, 0.3f, Mathf.InverseLerp(560f, 800f, r));
                    if (roll > density) continue;
                    // spruce takes the hills; alder and chestnut hold the lower rim
                    float spruce = Mathf.Lerp(0.62f, 0.97f, Mathf.InverseLerp(520f, 700f, r));
                    if (pick < spruce) Add(p, Index(pick < spruce * 0.18f ? "sapling" : "spruce"), size, squash);
                    else Add(p, Index(pick > 0.94 ? "chestnut" : "alder"), size, squash);
                }
            }
        }

        static void Horizon(Transform root, Kit kit, Look look)
        {
            var mb = new MeshBuilder();
            const int segments = 96;
            const float inner = 980f, outer = 1350f;
            var tops = new float[segments];
            for (int k = 0; k < segments; k++)
                tops[k] = 130f + Land.Fbm(new Vector2(k / (float)segments * 9f, 0.3f), 4, 5) * 220f;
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

        static int StartSample(Track t, DriftCourse c) => t.SampleAt(c.StartDistance);

        static Vector3 Inward(Track t, int i)
        {
            Vector3 middle = Vector3.zero;
            foreach (var p in t.p) middle += p;
            middle /= t.Count;
            return Vector3.Dot(middle - t.p[i], t.right[i]) > 0f ? t.right[i] : -t.right[i];
        }

        static void Paddock(Transform root, Track t, Road r, Land land, Kit kit, Look look, Baked baked)
        {
            var course = Course;
            int start = StartSample(t, course);
            Vector3 at = t.p[start], forward = t.Dir(start), inward = Inward(t, start), outward = -inward;
            float faceCourse = DriftPortBuilder.Yaw(-inward), faceFromOut = DriftPortBuilder.Yaw(inward);
            var parent = DriftPortBuilder.Group(root, "Paddock");

            float depth = 46f, length = 110f;
            Vector3 slabCentre = at + inward * (r.verge + depth * 0.5f) + forward * 6f;
            float yaw = DriftPortBuilder.Yaw(forward);
            land.flats.Add((new Vector2(slabCentre.x, slabCentre.z), new Vector2(depth * 0.5f + 4f, length * 0.5f + 4f), -yaw));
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

            for (int k = 0; k < 6; k++)
            {
                DriftPortBuilder.Model(parent, "ServiceTent", Inside(-40f + k * 15f, 14f), faceCourse);
                DriftPortBuilder.Model(parent, k % 2 == 0 ? "TireRack" : "ToolChest", Inside(-36f + k * 15f, 8f), faceCourse);
                DriftPortBuilder.Model(parent, "FloorJack", Inside(-43f + k * 15f, 9f), faceCourse + 30f);
                if (k % 2 == 1) DriftPortBuilder.Model(parent, "FlightCase", Inside(-44f + k * 15f, 22f), faceCourse + 90f);
            }
            foreach (float a in new[] { -22f, 14f })
                Place(parent, "Tea stall", baked.stall, kit, baked.palette, Inside(a, 34f) + Vector3.down * 0.08f, faceCourse);
            // tea garden at the back of the slab: tables and benches by the stalls, a fountain against a stub of terrace wall
            Vector3 onSlab = Vector3.down * 0.06f, alongWall = Quaternion.Euler(0f, faceCourse, 0f) * Vector3.right;
            foreach (float a in new[] { -15.6f, 7.6f })
            {
                Prop(parent, baked, "Table", Inside(a, 33.6f) + onSlab, faceCourse, "Wood");
                Prop(parent, baked, "Bench", Inside(a, 36.4f) + onSlab, faceCourse, "Wood");
            }
            Prop(parent, baked, "Table", Inside(-11.4f, 34.8f) + onSlab, faceCourse + 90f, "Wood");
            Vector3 spring = Inside(-4f, 44.4f) + onSlab;
            Prop(parent, baked, "Fountain", spring, faceCourse, "Stone");
            Prop(parent, baked, "WallEndB", spring + inward * 0.4f - alongWall, faceCourse + 90f, "Stone", fit: 1f);
            Prop(parent, baked, "WallEndA", spring + inward * 0.4f + alongWall, faceCourse + 90f, "Stone", fit: 1f);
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

            DriftPortBuilder.Model(parent, "FestivalArch", at + forward * 6f, DriftPortBuilder.Yaw(forward) + 180f, 1.65f * course.Width / DriftPortTrack.Width);
        }

        static void Trackside(Transform root, Track t, Road r, Land land)
        {
            var parent = DriftPortBuilder.Group(root, "Trackside");
            var corners = Corners(t);
            var random = new Random(23);

            foreach (int i in corners)
            {
                float turn = t.turn[i];
                if (Mathf.Abs(turn) < 50f) continue;
                float yaw = DriftPortBuilder.Yaw(-t.Dir(i - 9));
                float outside = -Mathf.Sign(turn) * (r.edge + 1.4f);
                foreach (int k in new[] { -3, 0, 3 })
                    DriftPortBuilder.Model(parent, "ChevronBoard", t.At(i + k, outside, -0.3f), yaw, 1.6f, mirror: turn < 0f);
            }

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

            for (int i = 0; i < t.Count; i += 9)
            {
                if (random.NextDouble() > 0.3) continue;
                float side = random.NextDouble() < 0.5 ? -1f : 1f;
                Vector3 p = t.At(i, side * (r.edge + 2f + (float)random.NextDouble() * 2f), -0.25f);
                if (Vector3.Distance(p, t.p[StartSample(t, Course)]) < 120f) continue;
                DriftPortBuilder.Model(parent, "TrafficCone", p, (float)random.NextDouble() * 360f);
            }
        }

        static List<int> Corners(Track t)
        {
            var corners = new List<int>();
            int n = t.Count;
            int i = 0;
            while (i < n && t.Bend(i)) i++;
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

        static void Marshals(Transform root, Track t, Road r)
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

        // wire pair 1.36 m apart to match the pylon wheels
        static void Cableway(Transform root, string name, Vector2 a, Vector2 b, int spans, Land land, Kit kit, Look look, Baked baked)
        {
            const float pylonWire = 8.6f, stationWire = 4.4f, wheels = 0.68f, sag = 0.022f;
            var parent = DriftPortBuilder.Group(root, name);
            Vector2 dir = (b - a).normalized;
            float yaw = DriftPortBuilder.Yaw(new Vector3(dir.x, 0f, dir.y));
            Vector3 right = new Vector3(dir.y, 0f, -dir.x) * wheels;
            var feet = new Vector3[spans + 1];
            var wire = new float[spans + 1];
            for (int k = 0; k <= spans; k++)
            {
                Vector2 p = Vector2.Lerp(a, b, k / (float)spans);
                feet[k] = new Vector3(p.x, land.Height(p), p.y);
                wire[k] = k == 0 || k == spans ? stationWire : pylonWire;
                land.reserved.Add((p, k == 0 || k == spans ? 9f : 3.2f));
            }
            land.corridors.Add((a, b));
            land.stations.Add((a, dir));
            land.stations.Add((b, -dir));

            // pylons grow where the ground bulges so a sack (2.2 m) clears the rows
            for (int pass = 0; pass < 4; pass++)
                for (int k = 0; k < spans; k++)
                {
                    Vector3 p0 = feet[k] + Vector3.up * wire[k], p1 = feet[k + 1] + Vector3.up * wire[k + 1];
                    float span = Vector3.Distance(p0, p1);
                    for (int s = 1; s < 8; s++)
                    {
                        float u = s / 8f;
                        Vector3 q = Vector3.Lerp(p0, p1, u);
                        float clearance = q.y - span * sag * 4f * u * (1f - u) - 2.2f - land.Height(new Vector2(q.x, q.z));
                        if (clearance >= 1.4f) continue;
                        float lift = 1.4f - clearance;
                        if (k > 0) wire[k] += lift;
                        if (k + 1 < spans) wire[k + 1] += lift;
                    }
                }

            for (int k = 0; k <= spans; k++)
            {
                if (k == 0 || k == spans)
                {
                    Place(parent, "Station", baked.station, kit, baked.palette, feet[k] + Vector3.down * 0.15f, k == 0 ? yaw : yaw + 180f);
                    wire[k] -= 0.15f;
                }
                else
                {
                    float scale = wire[k] / pylonWire;
                    Place(parent, "Pylon", baked.pylon, kit, baked.palette, feet[k] + Vector3.down * 0.1f, yaw, new Vector3(1f, scale, 1f));
                    wire[k] -= 0.1f;
                }
            }

            var along = new List<Vector3>();
            for (int k = 0; k < spans; k++)
            {
                Vector3 p0 = feet[k] + Vector3.up * wire[k], p1 = feet[k + 1] + Vector3.up * wire[k + 1];
                float span = Vector3.Distance(p0, p1);
                for (int s = 0; s < 6; s++)
                {
                    float u = s / 6f;
                    along.Add(Vector3.Lerp(p0, p1, u) + Vector3.down * (span * sag * 4f * u * (1f - u)));
                }
            }
            along.Add(feet[spans] + Vector3.up * wire[spans]);
            var loop = new List<Vector3>();
            foreach (var p in along) loop.Add(p + right);
            for (int k = along.Count - 1; k >= 0; k--) loop.Add(along[k] - right);

            var cables = new MeshBuilder();
            for (int k = 0; k < loop.Count; k++)
                Rod(cables, loop[k], loop[(k + 1) % loop.Count], 0.035f);
            DriftPortBuilder.Renderer(parent, "Wires", kit.Mesh(cables, name + " wires"), kit.Black, ShadowCastingMode.Off);

            float length = 0f;
            for (int k = 0; k < loop.Count; k++) length += Vector3.Distance(loop[k], loop[(k + 1) % loop.Count]);
            int sacks = Mathf.Max(4, Mathf.RoundToInt(length / 16f));
            var line = DriftPortBuilder.Group(parent, "Sacks");
            for (int c = 0; c < sacks; c++)
                Place(line, "Sack", baked.sack, kit, baked.palette, loop[0], 0f);
            line.gameObject.AddComponent<DriftCableway>().Configure(loop.ToArray(), 3f);
        }

        static void Rod(MeshBuilder mb, Vector3 a, Vector3 b, float radius)
        {
            Vector3 along = b - a;
            if (along.sqrMagnitude < 1e-4f) return;
            Vector3 x = Vector3.Cross(along.normalized, Mathf.Abs(along.normalized.y) > 0.9f ? Vector3.right : Vector3.up).normalized * radius;
            Vector3 y = Vector3.Cross(along.normalized, x).normalized * radius;
            Vector3[] c = { x + y, -x + y, -x - y, x - y };
            for (int k = 0; k < 4; k++)
            {
                Vector3 c0 = c[k], c1 = c[(k + 1) % 4];
                mb.Quad(a + c0, a + c1, b + c1, b + c0, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, (c0 + c1).normalized);
            }
        }

        static void Villages(Transform root, Land land, Look look, Baked baked)
        {
            var parent = DriftPortBuilder.Group(root, "Villages");
            var kit = Kit.Current;
            int n = 0;
            foreach (var (centre, radius, _) in land.hilltops)
            {
                float ground = land.Height(centre);
                Vector2 toMiddle = (land.middle - centre).normalized;
                float yaw = DriftPortBuilder.Yaw(new Vector3(toMiddle.x, 0f, toMiddle.y));
                Vector3 foot = new(centre.x, ground - 0.25f, centre.y);
                Place(parent, "Village", baked.village, kit, baked.palette, foot, yaw);
                land.reserved.Add((centre, radius));
                var turn = Quaternion.Euler(0f, yaw, 0f);
                for (int k = 0; k < 3; k++)
                    ChimneySmoke(parent, foot + turn * new Vector3(-44f + k * 44f + n * 8f, 16f + k * 4f, 18f - k * 16f));
                n++;
            }
        }

        static void Huts(Transform root, Track t, Road r, Land land, Look look, Baked baked)
        {
            var parent = DriftPortBuilder.Group(root, "Huts");
            var kit = Kit.Current;
            var placed = new List<Vector2>();
            var random = new Random(53);
            float clear = r.verge + 9f;

            bool Try(Vector2 p)
            {
                if ((p - land.middle).magnitude > Land.TeaReach - 20f) return false;
                float d = land.DistanceToRoad(p);
                if (d < clear || d > 110f) return false;
                if (land.Flatness(p) > 0.02f || land.Reserved(p)) return false;
                foreach (var q in placed)
                    if ((p - q).sqrMagnitude < 42f * 42f) return false;
                float low = float.MaxValue, high = float.MinValue;
                foreach (var o in new[] { new Vector2(-2.6f, -2.2f), new Vector2(2.6f, -2.2f), new Vector2(-2.6f, 2.2f), new Vector2(2.6f, 2.2f), Vector2.zero })
                {
                    float h = land.Height(p + o);
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                }
                if (high - low > 0.95f) return false;

                // stilts are 1.4 m: the highest ground is 1 m up them
                float yaw = DriftPortBuilder.Yaw(ToRoad(t, p));
                Vector3 foot = new(p.x, high - 1f, p.y);
                Place(parent, "Hut", baked.hut, kit, baked.palette, foot, yaw);
                land.reserved.Add((p, 7f));
                land.huts.Add((p, yaw));
                placed.Add(p);
                if (placed.Count % 3 == 1)
                    ChimneySmoke(parent, foot + Quaternion.Euler(0f, yaw, 0f) * new Vector3(1.4f, 5.6f, -1.3f));
                return true;
            }

            foreach (int i in Corners(t))
            {
                float outside = -Mathf.Sign(t.turn[i]);
                foreach (float from in new[] { 14f, 22f, 32f })
                    if (Try(Flat2(t.At(i, outside * (r.verge + from))))) break;
            }
            for (int k = 0; k < 900 && placed.Count < 18; k++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f, far = Mathf.Lerp(60f, 460f, (float)random.NextDouble());
                Try(land.middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * far);
            }
            Debug.Log($"[CarParty] {Course.Scene}: {placed.Count} tea huts placed.");
        }

        static Vector2 Flat2(Vector3 v) => new(v.x, v.z);

        static Vector3 ToRoad(Track t, Vector2 p)
        {
            int nearest = 0;
            float best = float.MaxValue;
            for (int i = 0; i < t.Count; i++)
            {
                float d = (Flat2(t.p[i]) - p).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                nearest = i;
            }
            return new Vector3(t.p[nearest].x - p.x, 0f, t.p[nearest].z - p.y).normalized;
        }

        // far backdrop at the head of the hill cable, its yard levelled at the top station's height
        static void Factory(Transform root, Vector2 from, Vector2 to, Land land, Baked baked)
        {
            Vector2 dir = (to - from).normalized, centre = to + dir * 32f;
            float level = land.Height(to);
            land.Level(centre, 30f, 20f, level);
            Prop(root, baked, "Factory", new Vector3(centre.x, level - 0.1f, centre.y), DriftPortBuilder.Yaw(new Vector3(-dir.x, 0f, -dir.y)));
        }

        static void Homesteads(Transform root, Track t, Road r, Land land, Baked baked)
        {
            var parent = DriftPortBuilder.Group(root, "Homesteads");
            var random = new Random(71);
            var placed = new List<Vector2>();
            const float yard = 16f, blend = 7f;
            // level ground first, then whatever a yard can still be cut into
            foreach (float uneven in new[] { 1.5f, 2.6f })
                for (int k = 0; k < 1500 && placed.Count < 6; k++)
                {
                    float a = (float)random.NextDouble() * Mathf.PI * 2f, far = Mathf.Lerp(70f, 440f, (float)random.NextDouble());
                    Vector2 p = land.middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * far;
                    if (land.DistanceToRoad(p) > 125f || placed.Any(q => (p - q).sqrMagnitude < 110f * 110f)) continue;
                    if (!land.Open(p, yard + blend, r.verge + 6f)) continue;
                    var (low, high) = land.Span(p, yard - 2f);
                    if (high - low > uneven) continue;
                    placed.Add(p);
                    Homestead(parent, t, land, baked, p, yard, blend, placed.Count % 2 == 0 ? 1f : -1f);
                }
            Debug.Log($"[CarParty] {Course.Scene}: {placed.Count} homesteads placed.");
        }

        // house, granary and yard behind a fence, the gate towards the road; side mirrors the yard
        static void Homestead(Transform parent, Track t, Land land, Baked baked, Vector2 p, float yard, float blend, float side)
        {
            float level = land.Height(p);
            land.Level(p, yard, blend, level);
            var home = DriftPortBuilder.Group(parent, "Homestead");
            home.SetLocalPositionAndRotation(new Vector3(p.x, level - 0.04f, p.y), Quaternion.Euler(0f, DriftPortBuilder.Yaw(ToRoad(t, p)), 0f));
            Vector3 On(float x, float z) => new(x * side, 0f, z);

            Prop(home, baked, "House", On(0f, -2f), 0f, "Stone", fit: 0.85f);
            Prop(home, baked, "Serender", On(-6.8f, 4.5f), 90f * side, "Wood", fit: 0.8f);
            Prop(home, baked, "Hay", On(7.2f, 5.2f), 0f, "Grass", fit: 0.8f);
            Prop(home, baked, "Logs", On(5.3f, -3.4f), 90f, "Wood");
            Prop(home, baked, "Barrel", On(-5f, 0.6f), 0f, "Metal");
            Prop(home, baked, "HoseReel", On(-5.2f, -1.2f), 0f, shadows: false);
            Prop(home, baked, "Tarp", On(2.4f, 6.6f), 12f * side, shadows: false);
            Prop(home, baked, "BasketFull", On(4.9f, 6f), 30f, shadows: false);
            Prop(home, baked, "Basket", On(-0.5f, 8.2f), 200f, shadows: false);
            for (int k = 0; k < 4; k++) Prop(home, baked, "TeaBush", On(8.6f, -4.4f + k * 1.4f), k * 70f, shadows: false);

            // one tag for the whole fence; the gate takes the middle tile in line with the front door, the corner post closes two runs
            var fence = DriftPortBuilder.Group(home, "Fence");
            DriveSurfaceTag.Set(fence.gameObject, DriveGround("Wood"));
            void Run(Vector3 from, Vector3 dir, int tiles, int gate = -1)
            {
                for (int k = 0; k < tiles; k++)
                {
                    string name = k == gate ? "Gate" : "Fence";
                    Hull(Prop(fence, baked, name, from + dir * (k * 4f + 2f), DriftPortBuilder.Yaw(dir)), baked.kit[name], 1f);
                }
            }
            Run(new Vector3(-10.1f, 0f, 10f), Vector3.right, 5, 2);
            Run(new Vector3(-10f, 0f, -6.1f), Vector3.forward, 4);
            Run(new Vector3(10f, 0f, -6.1f), Vector3.forward, 4);
            Hull(Prop(fence, baked, "FencePost", new Vector3(10f, 0f, 10f), 0f), baked.kit["FencePost"], 1f);
        }

        static void TeaWorks(Transform root, Road r, Land land, Baked baked)
        {
            var parent = DriftPortBuilder.Group(root, "Tea works");
            float clear = r.verge + 6f;

            // a weigh shed beside each cable station that has the room, its open side to the station
            int sheds = 0;
            foreach (var (at, along) in land.stations)
            {
                Vector2 side = new(along.y, -along.x);
                foreach (var offset in new[] { side * 20f, side * -20f, side * 20f - along * 9f, side * -20f - along * 9f, side * 22f + along * 9f, side * -22f + along * 9f })
                {
                    Vector2 p = at + offset;
                    if (!land.Open(p, 10.5f, clear)) continue;
                    var (low, high) = land.Span(p, 5f);
                    if (high - low > 2f) continue;
                    float level = land.Height(p);
                    land.Level(p, 5.5f, 5f, level);
                    var shed = DriftPortBuilder.Group(parent, "Weigh shed");
                    shed.SetLocalPositionAndRotation(new Vector3(p.x, level - 0.04f, p.y), Quaternion.Euler(0f, DriftPortBuilder.Yaw(new Vector3(-offset.x, 0f, -offset.y)), 0f));
                    Prop(shed, baked, "WeighShed", Vector3.zero, 0f, "Wood", fit: 0.95f);
                    Prop(shed, baked, "SackPile", new Vector3(2.2f, 0f, 3.4f), 20f);
                    Prop(shed, baked, "CrateStack", new Vector3(-2.3f, 0f, 3f), 12f, "Wood");
                    Prop(shed, baked, "BasketFull", new Vector3(-0.5f, 0f, 3.3f), 40f, shadows: false);
                    Prop(shed, baked, "BasketFull", new Vector3(0.3f, 0f, 4.1f), 150f, shadows: false);
                    sheds++;
                    break;
                }
            }

            // what the pickers leave in front of a hut
            for (int i = 0; i < land.huts.Count; i++)
            {
                var (at, yaw) = land.huts[i];
                var turn = Quaternion.Euler(0f, yaw, 0f);
                float side = i % 2 == 0 ? 1f : -1f;
                Vector3 On(float x, float z)
                {
                    Vector3 o = turn * new Vector3(x * side, 0f, z);
                    Vector2 q = at + new Vector2(o.x, o.z);
                    return new Vector3(q.x, land.Height(q) - 0.04f, q.y);
                }
                Prop(parent, baked, i % 2 == 0 ? "BasketFull" : "Basket", On(-2.2f, 4.3f), yaw + 160f, shadows: false);
                switch (i % 3)
                {
                    case 0:
                        Prop(parent, baked, "SackPile", On(2.4f, 4.6f), yaw + 20f);
                        break;
                    case 1:
                        Prop(parent, baked, "CrateStack", On(2.2f, 4.2f), yaw + 8f, "Wood");
                        Prop(parent, baked, "Crate", On(3.7f, 4.9f), yaw + 70f, "Wood", shadows: false);
                        break;
                    default:
                        Prop(parent, baked, "Barrel", On(3.9f, 2f), yaw, "Metal");
                        Prop(parent, baked, "HoseReel", On(3.8f, 3.4f), yaw, shadows: false);
                        break;
                }
            }

            // monorail: from every other hut the straight run that climbs most, as long as one climbs at all
            int runs = 0;
            for (int i = 0; i < land.huts.Count && runs < 3; i += 2)
            {
                List<Vector3> joints = null;
                float climb = 5f;
                for (int a = 0; a < 12; a++)
                {
                    Vector2 u = new(Mathf.Cos(a * Mathf.PI / 6f), Mathf.Sin(a * Mathf.PI / 6f));
                    var run = RailRun(land, land.huts[i].at + u * 10.5f, u, 8, clear);
                    if (run == null || run[run.Count - 1].y - run[0].y <= climb) continue;
                    climb = run[run.Count - 1].y - run[0].y;
                    joints = run;
                }
                if (joints == null) continue;
                Monorail(parent, land, baked, joints, runs++);
            }
            Debug.Log($"[CarParty] {Course.Scene}: {sheds} weigh sheds and {runs} monorail runs placed.");
        }

        // joints 4 m apart from the low end; null where the run leaves free ground or is too steep for the cart
        static List<Vector3> RailRun(Land land, Vector2 from, Vector2 u, int tiles, float clear)
        {
            var joints = new List<Vector3>();
            for (int k = 0; k <= tiles; k++)
            {
                Vector2 p = from + u * (k * 4f);
                if ((p - land.middle).magnitude > Land.TeaReach - 10f || !land.Open(p, 2.6f, clear)) return null;
                joints.Add(new Vector3(p.x, land.Height(p), p.y));
            }
            // lift the rail over ground that bulges between two joints
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < tiles; k++)
                {
                    Vector3 mid = (joints[k] + joints[k + 1]) * 0.5f;
                    float over = land.Height(Flat2(mid)) - 0.3f - mid.y;
                    if (over <= 0f) continue;
                    joints[k] += Vector3.up * over;
                    joints[k + 1] += Vector3.up * over;
                }
            for (int k = 0; k < tiles; k++)
                if (Mathf.Abs(joints[k + 1].y - joints[k].y) > 2.6f) return null;
            return joints;
        }

        static void Monorail(Transform parent, Land land, Baked baked, List<Vector3> joints, int n)
        {
            var tile = baked.kit["Rail"];
            var mb = new MeshBuilder();
            int gentle = 1;
            for (int k = 0; k + 1 < joints.Count; k++)
            {
                Vector3 a = joints[k], b = joints[k + 1], forward = new Vector3(b.x - a.x, 0f, b.z - a.z).normalized, right = new(forward.z, 0f, -forward.x);
                int first = mb.vertices.Count;
                // sheared, not tilted: the trestles stay upright, and their feet go down to the ground
                foreach (var v in tile.vertices)
                {
                    Vector3 at = Vector3.LerpUnclamped(a, b, (v.z + 2f) / 4f) + right * v.x + Vector3.up * v.y;
                    if (v.y < 0.01f) at.y = Mathf.Min(at.y, land.Height(Flat2(at))) - 0.06f;
                    mb.vertices.Add(at);
                    mb.normals.Add(Vector3.up);
                }
                mb.uvs.AddRange(tile.uvs);
                foreach (int index in tile.triangles) mb.triangles.Add(first + index);
                if (k > 0 && k + 2 < joints.Count && Mathf.Abs(b.y - a.y) < Mathf.Abs(joints[gentle + 1].y - joints[gentle].y)) gentle = k;
            }
            // tea rows are 3 m wide and only ask at their middle and ends
            foreach (var joint in joints) land.reserved.Add((Flat2(joint), 3.6f));
            var mesh = Kit.Current.Mesh(mb, "Monorail" + n);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            var rail = DriftPortBuilder.Renderer(parent, "Monorail", mesh, baked.palette, ShadowCastingMode.On);
            rail.AddComponent<MeshCollider>().sharedMesh = mesh;
            DriveSurfaceTag.Set(rail, DriveGround("Metal"));

            Vector3 from = joints[0], to = joints[joints.Count - 1], along = new Vector3(to.x - from.x, 0f, to.z - from.z).normalized;
            float yaw = DriftPortBuilder.Yaw(along);
            Prop(parent, baked, "RailEnd", from - along * 0.5f + Vector3.down * 0.04f, yaw + 180f, "Concrete", fit: 1f);
            Prop(parent, baked, "RailEnd", to + along * 0.5f + Vector3.down * 0.04f, yaw, "Concrete", fit: 1f);
            // the cart is modelled in the tile's frame, the rail top 0.7 up: it tips about that point on the gentlest tile
            Vector3 g0 = joints[gentle], g1 = joints[gentle + 1];
            var tilt = Quaternion.LookRotation(g1 - g0);
            var cart = Prop(parent, baked, "Cart", Vector3.zero, 0f, "Metal");
            cart.transform.SetLocalPositionAndRotation((g0 + g1) * 0.5f + Vector3.up * 0.7f - tilt * (Vector3.up * 0.7f), tilt);
        }

        static void Wilds(Transform root, Track t, Road r, Land land, Baked baked)
        {
            var parent = DriftPortBuilder.Group(root, "Wilds");
            var random = new Random(97);
            float clear = r.verge + 6f;
            float Roll() => (float)random.NextDouble();
            Vector2 Turned(float metres)
            {
                float a = Roll() * Mathf.PI * 2f;
                return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * metres;
            }
            // leans most of the way into the slope, so nothing hangs off a terrace riser
            GameObject Rest(string name, Vector2 q, float sink, string ground = null, float scale = 1f, bool shadows = true)
            {
                var go = Prop(parent, baked, name, new Vector3(q.x, land.Height(q) - sink, q.y), 0f, ground, scale, 0.85f, shadows);
                Vector3 normal = new Vector3(land.Height(q - Vector2.right) - land.Height(q + Vector2.right), 2f, land.Height(q - Vector2.up) - land.Height(q + Vector2.up)).normalized;
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, normal, 0.7f)) * Quaternion.Euler(0f, Roll() * 360f, 0f);
                return go;
            }

            // a humpback bridge over the deepest dip off the road. Decor: nothing drives there, so no collider
            (Vector2 p, Vector2 u, float bank, float dip) span = default;
            for (int k = 0; k < 5000; k++)
            {
                Vector2 p = land.middle + Turned(Mathf.Lerp(110f, 470f, Roll())), u = Turned(1f);
                float d = land.DistanceToRoad(p);
                if (d < 50f || d > 135f) continue;
                float bank0 = land.Height(p - u * 13f), bank1 = land.Height(p + u * 13f), bed = float.MinValue;
                if (Mathf.Abs(bank0 - bank1) > 0.6f) continue;
                for (float s = -5f; s <= 5f; s += 2.5f) bed = Mathf.Max(bed, land.Height(p + u * s));
                float dip = Mathf.Min(bank0, bank1) - bed;
                if (dip <= span.dip || !land.Open(p, 16f, clear)) continue;
                span = (p, u, Mathf.Min(bank0, bank1), dip);
            }
            if (span.dip >= 1.5f)
            {
                // the deck ends are 2.3 above the model's foot
                Prop(parent, baked, "Bridge", new Vector3(span.p.x, span.bank - 2.3f, span.p.y), DriftPortBuilder.Yaw(new Vector3(span.u.x, 0f, span.u.y)));
                foreach (float s in new[] { -9f, 0f, 9f }) land.reserved.Add((span.p + span.u * s, 8f));
            }

            // cascades where a terrace riser is steep and straight enough to take the two steps
            var falls = new List<Vector2>();
            for (int k = 0; k < 4000 && falls.Count < 3; k++)
            {
                Vector2 p = land.middle + Turned(Mathf.Lerp(60f, 460f, Roll()));
                float d = land.DistanceToRoad(p);
                if (d < 30f || d > 110f || falls.Any(q => (p - q).sqrMagnitude < 150f * 150f)) continue;
                Vector2 fall = new(land.Height(p - Vector2.right * 2f) - land.Height(p + Vector2.right * 2f), land.Height(p - Vector2.up * 2f) - land.Height(p + Vector2.up * 2f));
                if (fall.magnitude < 1.2f) continue;
                Vector2 down = fall.normalized, across = new(down.y, -down.x);
                bool fits = true;
                foreach (float s in new[] { -2.4f, 0f, 2.4f })
                {
                    float drop = land.Height(p + across * s - down * 2.4f) - land.Height(p + across * s + down * 2.4f);
                    fits &= drop > 1.9f && drop < 2.9f;
                }
                if (!fits || !land.Open(p, 7f, clear)) continue;
                falls.Add(p);
                land.reserved.Add((p, 7f));
                // the model's back goes into the slope, its lower pool lies 0.2 above its foot
                var cascade = Prop(parent, baked, "Cascade", new Vector3(p.x, land.Height(p + down * 2.25f) - 0.2f, p.y), DriftPortBuilder.Yaw(new Vector3(down.x, 0f, down.y)));
                cascade.AddComponent<MeshCollider>().sharedMesh = cascade.GetComponent<MeshFilter>().sharedMesh;
                DriveSurfaceTag.Set(cascade, DriveGround("Stone"));
                Rest("Fern", p + across * 3.6f + down, 0.08f, shadows: false);
                Rest("Fern", p - across * 3.7f - down * 0.5f, 0.08f, shadows: false);
                Rest("Rhododendron", p - across * 4.3f + down * 1.5f, 0.15f);
                Rest("BoulderS", p + across * 4f - down * 1.2f, 0.25f, "Stone", 1.2f);
            }

            // lone granaries on level treads, a haystack beside every other one
            var granaries = new List<Vector2>();
            for (int k = 0; k < 2500 && granaries.Count < 5; k++)
            {
                Vector2 p = land.middle + Turned(Mathf.Lerp(60f, 440f, Roll()));
                float d = land.DistanceToRoad(p);
                if (d < 28f || d > 100f || granaries.Any(q => (p - q).sqrMagnitude < 120f * 120f)) continue;
                var (low, high) = land.Span(p, 2.8f);
                if (high - low > 0.45f || !land.Open(p, 5.5f, clear)) continue;
                granaries.Add(p);
                land.reserved.Add((p, 6f));
                Vector3 toRoad = ToRoad(t, p);
                Prop(parent, baked, "Serender", new Vector3(p.x, low - 0.05f, p.y), DriftPortBuilder.Yaw(toRoad), "Wood", fit: 0.8f);
                Vector2 beside = p + new Vector2(toRoad.z, -toRoad.x) * 3.8f;
                if (granaries.Count % 2 == 1) Prop(parent, baked, "Hay", new Vector3(beside.x, land.Height(beside) - 0.05f, beside.y), 0f, "Grass", fit: 0.8f);
            }

            // rock gardens on the risers and in the groves: a boulder or three, ferns, sometimes a rhododendron
            var rocks = new List<Vector2>();
            for (int k = 0; k < 8000 && rocks.Count < 26; k++)
            {
                Vector2 p = land.middle + Turned(Mathf.Lerp(40f, 500f, Roll()));
                if (land.DistanceToRoad(p) > 110f || rocks.Any(q => (p - q).sqrMagnitude < 38f * 38f)) continue;
                var (low, high) = land.Span(p, 2.5f);
                if (high - low < 0.9f && Land.Grove(p) < Land.GroveLine) continue;
                if (!land.Open(p, 5.5f, clear)) continue;
                rocks.Add(p);
                land.reserved.Add((p, 6.5f));
                Rest("BoulderL", p, 0.35f, "Stone", Mathf.Lerp(0.85f, 1.25f, Roll()));
                for (int n = random.Next(1, 3); n > 0; n--)
                    Rest("BoulderS", p + Turned(Mathf.Lerp(2.3f, 3.4f, Roll())), 0.25f, "Stone", Mathf.Lerp(0.8f, 1.3f, Roll()));
                for (int n = random.Next(2, 4); n > 0; n--)
                    Rest("Fern", p + Turned(Mathf.Lerp(1.9f, 4.2f, Roll())), 0.08f, scale: Mathf.Lerp(0.9f, 1.3f, Roll()), shadows: false);
                if (Roll() < 0.6f) Rest("Rhododendron", p + Turned(Mathf.Lerp(3.2f, 4.4f, Roll())), 0.15f);
            }
            Debug.Log($"[CarParty] {Course.Scene}: {(span.dip >= 1.5f ? "a bridge" : "no dip deep enough for the bridge")}, {falls.Count} cascades, {granaries.Count} lone granaries and {rocks.Count} rock gardens placed.");
        }

        // km stones behind the wall on the straights, one side, every 100 m
        static void Milestones(Transform root, Track t, Road r, Land land, Baked baked)
        {
            var parent = DriftPortBuilder.Group(root, "Milestones");
            for (float d = 60f; d < t.length - 60f; d += 100f)
            {
                int i = t.SampleAt(Course.StartDistance + d);
                Vector3 at = t.At(i, r.edge + 1.15f, -0.14f);
                if (t.Bend(i) || land.Flatness(Flat2(at)) > 0.3f) continue;
                Prop(parent, baked, "Milestone", at, DriftPortBuilder.Yaw(-t.right[i]), "Stone", shadows: false);
            }
        }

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

        static void Fog(Transform root, Land land)
        {
            var smoke = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Fx/Materials/M_FxSmoke.mat");
            if (!smoke) return;
            var parent = DriftPortBuilder.Group(root, "Fog banks");
            (Vector2 at, float size)[] banks =
            {
                (new Vector2(-300f, 60f), 150f), (new Vector2(-180f, 300f), 170f), (new Vector2(110f, 330f), 170f), (new Vector2(330f, 180f), 170f),
                (new Vector2(350f, -160f), 170f), (new Vector2(90f, -300f), 160f), (new Vector2(-290f, -220f), 160f), (new Vector2(-35f, 20f), 90f),
            };
            for (int b = 0; b < banks.Length; b++)
            {
                var (at, size) = banks[b];
                var go = new GameObject("Fog bank");
                go.transform.SetParent(parent, false);
                // high enough to keep the road in sight; the middle one higher, it lies inside the lap
                float above = b == banks.Length - 1 ? 26f : 16f;
                go.transform.localPosition = new Vector3(at.x, land.Height(at) + above, at.y);
                var system = go.AddComponent<ParticleSystem>();
                var main = system.main;
                main.loop = true;
                main.prewarm = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(36f, 54f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(size * 0.35f, size * 0.6f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.84f, 0.88f, 0.87f, 0.26f), new Color(0.78f, 0.84f, 0.83f, 0.18f));
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 22;
                var emission = system.emission;
                emission.rateOverTime = 0.4f;
                var shape = system.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(size, 8f, size * 0.7f);
                var velocity = system.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = new ParticleSystem.MinMaxCurve(1.6f);
                velocity.y = new ParticleSystem.MinMaxCurve(0f);
                velocity.z = new ParticleSystem.MinMaxCurve(0.7f);
                var colour = system.colorOverLifetime;
                colour.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
                colour.color = g;
                go.GetComponent<ParticleSystemRenderer>().sharedMaterial = smoke;
                FxLibrary.Dress(system, FxKind.Smoke, 0.3f);
                go.GetComponent<ParticleSystemRenderer>().sharedMaterial = smoke;
            }
        }

        static readonly (Vector3 sun, Color sunColour, float intensity, Color fog, float density, Color sky, Color ambientSky, Color equator, Color ground, float ambient) Air =
            (new Vector3(30f, -50f, 0f), new Color(0.96f, 0.96f, 0.9f), 0.85f, new Color(0.75f, 0.8f, 0.79f), 0.0026f, new Color(0.75f, 0.8f, 0.79f),
                new Color(0.72f, 0.8f, 0.82f), new Color(0.7f, 0.76f, 0.7f), new Color(0.34f, 0.42f, 0.3f), 1.05f);

        static void Atmosphere(Transform root)
        {
            root.gameObject.AddComponent<DriftAtmosphere>().ClearToSky()
                .Configure(Air.sun, Air.sunColour, Air.intensity, Air.fog, Air.density, Air.sky, Air.ambientSky, Air.equator, Air.ground, Air.ambient);
        }

        // DriftAtmosphere overrides these in play
        static void ApplySceneLook()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Air.fog;
            RenderSettings.fogDensity = Air.density;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Air.ambientSky;
            RenderSettings.ambientEquatorColor = Air.equator;
            RenderSettings.ambientGroundColor = Air.ground;
            RenderSettings.skybox = null;
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Fx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CarParty.EditorTools
{
    /// <summary>
    /// PARK USTASI's maps in the race tracks' look (docs/ART_DIRECTION.md), laid over the built scenes: one clean palette material, the tracks' kerbs
    /// along lot edges and islands, the tracks' trees for the models' own, stouter bay posts, calmer light. Visuals only: no collider is touched.
    /// <para>Versioned by a root object, so a scene its builder made anew gets it again; meshes are always reworked from the model's own.</para>
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int ParkLookVersion = 2;      // 2: shadows only from the sun, far lights culled, mall floor paint as thin mesh (audit K-01/K-02)
        const string ParkLookPrefix = "ParkLook_v";
        const string ParkLookFolder = Root + "/Art/Arenas/ParkLook";
        static string ParkLookRoot => ParkLookPrefix + ParkLookVersion;

        const float KerbWide = 0.9f, KerbCrown = 0.06f, KerbStripe = 1.5f;

        sealed class ParkLookPlan
        {
            public string model;                                // the fbx its meshes come from (null: the mall, its own material set)
            public string[] floors = { };                       // lot floors: a kerb along the inside of their walled edges
            public string wall = "";                            // the walls those edges are measured to (by part of name)
            public string[] painted = { };                      // green here is paint, not grass
            public string[] meadow = { };                       // bare land: grass all over
            public string[] calm = { };                         // asphalt laid in a busy pattern, evened out
            public string[] islands = { };                      // raised islands: a kerb round the outside
            public string[] trees = { };                        // meshes with trees in them, taken out for the tracks' trees
            public string[] posts = { };                        // bay furniture whose thin posts are made stouter
            public string[] hidden = { };                       // renderers switched off
            public string[] keep = { };                         // renderers (by part of name) that keep their own material
            public System.Action<DriftAtmosphere> light;
        }

        static readonly Dictionary<string, ParkLookPlan> ParkLooks = new()
        {
            ["Map_Parking"] = new ParkLookPlan { hidden = new[] { "Visual_Oil_and_rubber_residue" } },
            ["Map_Park_Cinema"] = new ParkLookPlan
            {
                model = "ParkCinema", floors = new[] { "ROAD_ParkCinemaTerrace" }, wall = "Fence", calm = new[] { "ROAD_ParkCinemaTerrace", "DECO_ParkCinemaGround" }, trees = new[] { "DECO_ParkCinemaTrees" },
                light = air => ParkLight(air, SkyStyle.Night, new Vector3(42f, 200f, 0f), new Color(0.6f, 0.7f, 1f), 0.6f,
                    new Color(0.05f, 0.07f, 0.15f), 0.0012f, new Color(0.03f, 0.045f, 0.12f),
                    new Color(0.36f, 0.43f, 0.7f), new Color(0.34f, 0.36f, 0.54f), new Color(0.16f, 0.17f, 0.26f)),
            },
            ["Map_Park_Stop"] = new ParkLookPlan
            {
                model = "ParkStop", floors = new[] { "ROAD_ParkStop_floor" }, wall = "_walls", islands = new[] { "SOLID_ParkStop_islands", "SOLID_ParkStop_sidewalk" },
                trees = new[] { "DECO_ParkStop_crown", "SOLID_ParkStop_trunks", "DECO_ParkStop_outside" }, posts = new[] { "DECO_ParkStop_bayparts" },
                // the model's own sky is a dome of flat cells with hard seams: the game's dusk sky takes its place
                hidden = new[] { "DECO_ParkStop_env_sky", "DECO_ParkStop_glow_sun" },
                light = air => ParkLight(air, SkyStyle.Dusk, new Vector3(20f, -35f, 0f), new Color(1f, 0.78f, 0.56f), 1.35f,
                    new Color(0.8f, 0.62f, 0.58f), 0.0007f, new Color(0.36f, 0.36f, 0.62f),
                    new Color(0.6f, 0.66f, 0.92f), new Color(0.7f, 0.64f, 0.66f), new Color(0.32f, 0.33f, 0.4f)),
            },
            ["Map_Park_Ferry"] = new ParkLookPlan
            {
                model = "ParkFerry", floors = new[] { "ROAD_ParkFerry_quay" }, wall = "_walls", painted = new[] { "ROAD_ParkFerry_deck" }, islands = new[] { "SOLID_ParkFerry_isles" },
                posts = new[] { "DECO_ParkFerry_bayparts" }, hidden = new[] { "DECO_ParkFerry_beam_cones" },
                keep = new[] { "WATER_", "_beam" },
                light = air => ParkLight(air, SkyStyle.Dusk, new Vector3(18f, -73f, 0f), new Color(1f, 0.76f, 0.56f), 1.3f,
                    new Color(0.68f, 0.5f, 0.52f), 0.0008f, new Color(0.18f, 0.24f, 0.5f),
                    new Color(0.56f, 0.64f, 0.92f), new Color(0.62f, 0.58f, 0.64f), new Color(0.28f, 0.3f, 0.4f)),
            },
            ["Map_Park_Airport"] = new ParkLookPlan
            {
                model = "ParkAirport", floors = new[] { "ROAD_ParkAirport_floor" }, wall = "_walls", meadow = new[] { "DECO_ParkAirport_env_terrain" }, islands = new[] { "SOLID_ParkAirport_islands" },
                trees = new[] { "SOLID_ParkAirport_plants", "DECO_ParkAirport_outside" }, posts = new[] { "DECO_ParkAirport_bayparts" },
                keep = new[] { "_glass_", "_paint_", "DECO_ParkAirportJet" },
                light = air => ParkLight(air, SkyStyle.Day, new Vector3(48f, 215f, 0f), new Color(1f, 0.96f, 0.86f), 1.6f,
                    new Color(0.72f, 0.82f, 0.94f), 0.0009f, new Color(0.36f, 0.62f, 0.95f),
                    new Color(0.6f, 0.76f, 0.98f), new Color(0.82f, 0.83f, 0.8f), new Color(0.42f, 0.44f, 0.42f)),
            },
            ["Map_Park_Ski"] = new ParkLookPlan
            {
                model = "ParkSki", posts = new[] { "DECO_ParkSki_bayparts" },
                keep = new[] { "_snow_", "ROAD_ParkSki_ice" },
            },
            ["Map_Park_Fair"] = new ParkLookPlan
            {
                model = "ParkFair", floors = new[] { "ROAD_ParkFair_floor" }, wall = "_fence", trees = new[] { "DECO_ParkFair_outside" }, posts = new[] { "DECO_ParkFair_bayparts" },
                keep = new[] { "_cloth", "_bulbs_" },
                light = air => ParkLight(air, SkyStyle.Night, new Vector3(42f, 150f, 0f), new Color(0.62f, 0.7f, 1f), 0.55f,
                    new Color(0.06f, 0.06f, 0.14f), 0.0014f, new Color(0.03f, 0.04f, 0.12f),
                    new Color(0.34f, 0.4f, 0.66f), new Color(0.36f, 0.33f, 0.5f), new Color(0.16f, 0.15f, 0.24f)),
            },
        };

        static void ParkLight(DriftAtmosphere air, SkyStyle sky, Vector3 sun, Color sunColour, float intensity, Color fog, float density, Color skyColour,
            Color ambientSky, Color equator, Color ground) =>
            air.ClearToSky().Sky(sky).Configure(sun, sunColour, intensity, fog, density, skyColour, ambientSky, equator, ground, 1f);

        [MenuItem("Car Party/Maps/Parking/Apply Track Look To All")]
        public static void ApplyParkLookToAll()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ApplyParkLook(BuiltParkScenes);
        }

        public static void ApplyParkLookIfOutOfDate() =>
            ApplyParkLook(BuiltParkScenes.Where(s => !File.ReadAllText($"{MapsFolder}/{s}.unity").Contains("m_Name: " + ParkLookRoot)).ToArray());

        static void ApplyParkLook(string[] scenes)
        {
            scenes = scenes.Where(ParkLooks.ContainsKey).ToArray();
            if (scenes.Length == 0) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (var name in scenes)
                {
                    var scene = EditorSceneManager.OpenScene($"{MapsFolder}/{name}.unity", OpenSceneMode.Single);
                    LayParkLook(scene, name, ParkLooks[name]);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        static void LayParkLook(UnityEngine.SceneManagement.Scene scene, string name, ParkLookPlan plan)
        {
            var roots = scene.GetRootGameObjects();
            foreach (var old in roots.Where(r => r.name.StartsWith(ParkLookPrefix))) Object.DestroyImmediate(old);
            roots = scene.GetRootGameObjects();
            var look = new GameObject(ParkLookRoot).transform;
            EnsureFolder(ParkLookFolder);

            var renderers = roots.SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
            foreach (var r in renderers)
                if (plan.hidden.Any(r.name.StartsWith)) r.enabled = false;
            int unshadowed = ParkLightCost(roots, look);
            if (plan.model == null)
            {
                ParkMallMaterials();
                int paintParts = ParkMallPaintAsMesh(roots);
                Debug.Log($"[CarParty] {name}: track look laid, {unshadowed} lights without shadows, floor paint {(paintParts > 0 ? "as thin mesh" : "not found")}.");
                return;
            }

            // back to the model's own meshes first (by node: a saved mesh takes its file's name)
            var originals = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Art/Arenas/{plan.model}.fbx").GetComponentsInChildren<MeshFilter>(true)
                .GroupBy(f => f.name).ToDictionary(g => g.Key, g => g.First().sharedMesh);
            foreach (var filter in renderers.Select(r => r.GetComponent<MeshFilter>()))
                if (filter && filter.sharedMesh && AssetDatabase.GetAssetPath(filter.sharedMesh).StartsWith(ParkLookFolder))
                {
                    if (originals.TryGetValue(filter.name, out var own)) filter.sharedMesh = own;
                    else Debug.LogError($"[CarParty] {name}: {filter.name} has no mesh in {plan.model}.fbx to go back to.");
                }

            Material palette = ParkTrackPalette(), painted = ParkTrackPalette("_Painted", 0f), meadow = ParkTrackPalette("_Meadow", 2f), calm = ParkTrackPalette("_Calm", 1f, 0.08f);
            foreach (var r in renderers)
            {
                if (!r.sharedMaterial || plan.keep.Any(r.name.Contains)) continue;
                string shader = r.sharedMaterial.shader.name;
                if (shader is "CarParty/Surface Triplanar" or "CarParty/Map Track Palette" or "CarParty/ParkFerry Wet" or "CarParty/ParkFair Ground"
                    or "CarParty/ParkSki Asphalt" or "CarParty/Park Airport Tarmac")
                    r.sharedMaterial = plan.painted.Any(r.name.StartsWith) ? painted : plan.meadow.Any(r.name.StartsWith) ? meadow
                        : plan.calm.Any(r.name.StartsWith) ? calm : palette;
            }
            ParkKeptMaterials(name);

            Physics.SyncTransforms();
            var kerb = ParkKerbMaterial();
            int kerbs = 0, trees = 0;
            foreach (var r in renderers.Where(r => plan.floors.Any(r.name.StartsWith))) kerbs += LayKerbs(look, name, r, kerb, plan.wall);
            foreach (var r in renderers.Where(r => plan.islands.Any(r.name.StartsWith))) kerbs += LayKerbs(look, name, r, kerb, null);
            foreach (var r in renderers.Where(r => plan.posts.Any(r.name.StartsWith))) StouterPosts(name, r.GetComponent<MeshFilter>());
            trees = SwapTrees(look, name, renderers.Where(r => plan.trees.Any(r.name.StartsWith)).Select(r => r.GetComponent<MeshFilter>()).ToArray());

            var air = roots.Select(r => r.GetComponentInChildren<DriftAtmosphere>(true)).FirstOrDefault(a => a);
            if (air && plan.light != null)
            {
                plan.light(air);
                EditorUtility.SetDirty(air);
            }
            Debug.Log($"[CarParty] {name}: track look laid, {kerbs} kerb runs, {trees} trees, {unshadowed} lights without shadows.");
        }

        // ---------------------------------------------------------------- performance

        // only the sun casts realtime shadows; point and spot lights far from every camera switch off while playing (FarLightCull)
        static int ParkLightCost(GameObject[] roots, Transform look)
        {
            int count = 0;
            foreach (var l in roots.SelectMany(r => r.GetComponentsInChildren<Light>(true)))
            {
                if (l.type == LightType.Directional || l.shadows == LightShadows.None || l.lightmapBakeType == LightmapBakeType.Baked) continue;
                l.shadows = LightShadows.None;
                EditorUtility.SetDirty(l);
                count++;
            }
            look.gameObject.AddComponent<FarLightCull>();
            return count;
        }

        // the mall's floor paint went to 112 decal projectors (ParkingDecalBuilder); back to the model's own paint mesh, lifted clear of
        // the floor so it does not flicker, and the projectors removed
        static int ParkMallPaintAsMesh(GameObject[] roots)
        {
            var mall = roots.FirstOrDefault(r => r.name == "MallParking_144");
            if (!mall) return 0;
            var decals = mall.transform.Find("ParkingFloorDecals");
            if (decals) Object.DestroyImmediate(decals.gameObject);
            int done = 0;
            foreach (string part in new[] { "Visual_Paint___ivory", "Visual_Safety___amber" })
            {
                var node = mall.transform.Find(part);
                var source = AssetDatabase.LoadAssetAtPath<Mesh>($"{Root}/Art/Parking/Meshes/{part}.asset");
                if (!node || !source || !node.TryGetComponent<MeshFilter>(out var filter)) continue;
                var lifted = Object.Instantiate(source);
                lifted.name = part + "_Lifted";
                var v = lifted.vertices;
                for (int i = 0; i < v.Length; i++)
                    if (v[i].y >= 0.001f && v[i].y <= 0.08f) v[i].y += 0.012f;
                lifted.vertices = v;
                lifted.RecalculateBounds();
                string path = $"{ParkLookFolder}/{lifted.name}.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(lifted, path);
                filter.sharedMesh = lifted;
                if (node.TryGetComponent<MeshRenderer>(out var r)) r.shadowCastingMode = ShadowCastingMode.Off;
                done++;
            }
            return done;
        }

        // ---------------------------------------------------------------- materials

        /// <summary>The palette's colours in the race tracks' look: clean paint, slate asphalt, the tracks' grass</summary>
        public static Material ParkTrackPalette(string kind = "", float grass = 1f, float patches = 0.4f)
        {
            var m = MapShaderMaterial("Palette_Track" + kind, "CarParty/Map Track Palette");
            m.SetFloat("_Grass", grass);
            m.SetFloat("_Patches", patches);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetTexture("_SurfaceIds", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Surfaces/_Built/SurfaceCells.asset"));
            EditorUtility.SetDirty(m);
            return m;
        }

        // the tracks' own kerb shader, cleaner: nobody races over these
        static Material ParkKerbMaterial()
        {
            var m = MapShaderMaterial("Park_Kerb", "CarParty/Race Kerb");
            m.SetFloat("_KerbWidth", KerbWide);
            m.SetFloat("_StripeLength", KerbStripe);
            m.SetFloat("_Wear", 0.08f);
            m.SetFloat("_Rubber", 0.15f);
            m.SetFloat("_Dirt", 0.08f);
            m.SetColor("_ColorA", new Color(0.8f, 0.12f, 0.09f));
            m.SetColor("_ColorB", new Color(0.92f, 0.92f, 0.9f));
            EditorUtility.SetDirty(m);
            return m;
        }

        // materials the maps keep, with their dirt, glitter and clutter turned down
        static void ParkKeptMaterials(string scene)
        {
            void Set(string file, params (string name, float value)[] values)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Arenas/{file}.mat");
                if (!m) return;
                foreach (var (name, value) in values)
                    if (m.HasProperty(name)) m.SetFloat(name, value);
                EditorUtility.SetDirty(m);
            }
            switch (scene)
            {
                case "Map_Park_Airport":
                    Set("ParkAirport_Glass", ("_Clouds", 0.12f), ("_Blinds", 0.06f), ("_Wobble", 0.012f), ("_Glint", 0.8f));
                    break;
                case "Map_Park_Ski":
                    Set("Palette_ParkSki_Snow", ("_Grit", 0f), ("_Sparkle", 0f), ("_Drift", 0.35f));
                    Set("Palette_ParkSki_SnowFar", ("_Grit", 0f), ("_Sparkle", 0f), ("_Drift", 0.4f));
                    break;
                case "Map_Park_Fair":
                    foreach (var part in new[] { "Strings", "Fence", "Wheel", "Carousel", "Gate", "Coaster" }) Set("ParkFair_Bulbs" + part, ("_Glow", 2.2f), ("_Dim", 0.45f));
                    break;
                case "Map_Park_Ferry":
                    Set("ParkFerry_Water", ("_FoamStrength", 0.4f), ("_Glint", 0.8f), ("_LampGlint", 0.8f), ("_RippleStrength", 0.2f));
                    break;
            }
        }

        // the mall is another pipeline (Art/Parking): its baked dirt goes, its colours come to the palette's strength
        static void ParkMallMaterials()
        {
            var flat = new Dictionary<string, (string hex, float smooth)>
            {
                ["Floor___satin_concrete"] = ("5A6373", 0.25f), ["Concrete___warm"] = ("C7C4BD", 0.15f), ["Concrete___graphite"] = ("3A4356", 0.2f),
                ["Walls___light_ivory"] = ("E8E5DC", 0.2f), ["Parapet___rain_streaks"] = ("D4D1C8", 0.15f), ["Paint___ivory"] = ("F2F2ED", 0.25f),
                ["Galvanised_steel"] = ("8E99A8", 0.35f), ["Rubber___charcoal"] = ("1F2636", 0.2f), ["Safety___amber"] = ("F6B926", 0.3f),
                ["Services___fire_red"] = ("E63946", 0.35f), ["Zone_A___petrol"] = ("149C8E", 0.3f), ["Zone_A___signature"] = ("149C8E", 0.35f),
                ["Zone_B___signature"] = ("E63946", 0.35f), ["Zone_C___signature"] = ("2B5FD0", 0.35f), ["Zone_D___signature"] = ("7D42C8", 0.35f),
                ["Glazing___blue"] = ("2F5F94", 0.8f), ["Exterior___windows"] = ("2F5F94", 0.7f), ["Exterior___asphalt"] = ("40444D", 0.22f),
                ["City___bark"] = ("6B4A30", 0.15f), ["City___blue_grey"] = ("6C86A0", 0.2f), ["City___dark_metal"] = ("2A3346", 0.3f),
                ["City___foliage"] = ("357F3C", 0.12f), ["City___limestone"] = ("DCCFB4", 0.2f), ["City___sidewalk"] = ("B4B3AC", 0.15f),
                ["City___terracotta"] = ("C9633A", 0.2f), ["Exterior___pale_building"] = ("A9B7C2", 0.2f),
            };
            foreach (var (file, (hex, smooth)) in flat)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Parking/Materials/{file}.mat");
                if (!m || !ColorUtility.TryParseHtmlString("#" + hex, out var colour)) continue;
                m.SetFloat("_UseTexture", 0f);
                m.SetColor("_BaseColor", colour);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(m);
            }
        }

        // ---------------------------------------------------------------- mesh parts

        // a mesh's loose parts (triangles joined by position), each with its own size and the palette colour most of it wears
        sealed class MeshPart
        {
            public List<int> triangles = new();
            public Bounds bounds;
            public Color colour;
            public Vector2 Middle => new(bounds.center.x, bounds.center.z);
            public float Wide => Mathf.Max(bounds.size.x, bounds.size.z);
            public float Narrow => Mathf.Min(bounds.size.x, bounds.size.z);
            public bool Green => colour.g > colour.r * 1.04f && colour.g > colour.b * 1.04f;
        }

        static Texture2D readPalette;

        static List<MeshPart> PartsOf(Mesh mesh, Vector3[] world)
        {
            if (!readPalette)
            {
                readPalette = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                readPalette.LoadImage(File.ReadAllBytes(CityPalettePath));
            }
            var uv = mesh.uv;
            var triangles = mesh.triangles;
            var ids = new Dictionary<Vector3Int, int>();
            var parent = new List<int>();
            int Find(int a)
            {
                while (parent[a] != a) a = parent[a] = parent[parent[a]];
                return a;
            }
            var welded = new int[world.Length];
            for (int i = 0; i < world.Length; i++)
            {
                var key = Vector3Int.RoundToInt(world[i] * 200f);
                if (!ids.TryGetValue(key, out int id))
                {
                    ids[key] = id = parent.Count;
                    parent.Add(id);
                }
                welded[i] = id;
            }
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int a = Find(welded[triangles[t]]);
                parent[Find(welded[triangles[t + 1]])] = a;
                parent[Find(welded[triangles[t + 2]])] = a;
            }
            var parts = new Dictionary<int, MeshPart>();
            var worn = new Dictionary<MeshPart, Dictionary<Color, float>>();
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int key = Find(welded[triangles[t]]);
                Vector3 a = world[triangles[t]], b = world[triangles[t + 1]], c = world[triangles[t + 2]];
                if (!parts.TryGetValue(key, out var part))
                {
                    parts[key] = part = new MeshPart { bounds = new Bounds(a, Vector3.zero) };
                    worn[part] = new Dictionary<Color, float>();
                }
                part.bounds.Encapsulate(a);
                part.bounds.Encapsulate(b);
                part.bounds.Encapsulate(c);
                part.triangles.Add(t);
                var at = (uv[triangles[t]] + uv[triangles[t + 1]] + uv[triangles[t + 2]]) / 3f;
                var colour = readPalette.GetPixelBilinear(at.x, at.y);
                worn[part].TryGetValue(colour, out float area);
                worn[part][colour] = area + Vector3.Cross(b - a, c - a).magnitude;
            }
            foreach (var (part, colours) in worn) part.colour = colours.OrderByDescending(c => c.Value).First().Key;
            return parts.Values.ToList();
        }

        static Vector3[] WorldVertices(MeshFilter filter)
        {
            var matrix = filter.transform.localToWorldMatrix;
            return filter.sharedMesh.vertices.Select(v => matrix.MultiplyPoint3x4(v)).ToArray();
        }

        // kept beside the model, overwritten in place so the scene's reference holds
        static Mesh SaveParkMesh(string scene, string file, Mesh mesh)
        {
            string path = $"{ParkLookFolder}/{scene}_{file}.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!saved)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            string name = mesh.name;
            EditorUtility.CopySerialized(mesh, saved);
            saved.name = name;
            EditorUtility.SetDirty(saved);
            Object.DestroyImmediate(mesh);
            return saved;
        }

        // bay posts (a hand wide, over a metre tall) nearly twice as stout
        static void StouterPosts(string scene, MeshFilter filter)
        {
            var world = WorldVertices(filter);
            var source = filter.sharedMesh;
            var triangles = source.triangles;
            var mesh = Object.Instantiate(source);
            mesh.name = source.name;
            var vertices = mesh.vertices;
            var back = filter.transform.worldToLocalMatrix;
            int posts = 0;
            foreach (var part in PartsOf(source, world))
            {
                if (part.Wide > 0.22f || part.bounds.size.y < 0.9f) continue;
                posts++;
                foreach (int i in part.triangles.SelectMany(t => new[] { triangles[t], triangles[t + 1], triangles[t + 2] }).Distinct())
                {
                    var v = world[i];
                    v.x = part.bounds.center.x + (v.x - part.bounds.center.x) * 1.8f;
                    v.z = part.bounds.center.z + (v.z - part.bounds.center.z) * 1.8f;
                    vertices[i] = back.MultiplyPoint3x4(v);
                }
            }
            if (posts == 0)
            {
                Object.DestroyImmediate(mesh);
                return;
            }
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            filter.sharedMesh = SaveParkMesh(scene, filter.name, mesh);
        }

        // ---------------------------------------------------------------- trees

        // the trees modelled into the meshes come out, one of the tracks' pines or spruces stands in each one's place at its height
        static int SwapTrees(Transform look, string scene, MeshFilter[] filters)
        {
            var prefabs = new[]
            {
                "PassGenerated/Vegetation/Pine0", "PassGenerated/Vegetation/Pine1", "PassGenerated/Vegetation/Pine2",
                "TeaGenerated/Vegetation/Spruce0", "TeaGenerated/Vegetation/Spruce1",
            }.Select(p => AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Art/Drift/{p}.prefab")).Where(p => p).ToArray();
            if (prefabs.Length == 0 || filters.Length == 0) return 0;

            var all = filters.Where(f => f && f.sharedMesh).Select(f => (filter: f, parts: PartsOf(f.sharedMesh, WorldVertices(f)))).ToArray();
            var crowns = new List<Bounds>();
            foreach (var part in all.SelectMany(a => a.parts))
            {
                if (!part.Green || part.Wide > 9f || part.Narrow < part.Wide * 0.6f || part.bounds.size.y < 0.8f) continue;
                int at = crowns.FindIndex(c => new Vector2(c.center.x - part.bounds.center.x, c.center.z - part.bounds.center.z).magnitude < 0.8f);
                if (at < 0) crowns.Add(part.bounds);
                else
                {
                    var joined = crowns[at];
                    joined.Encapsulate(part.bounds);
                    crowns[at] = joined;
                }
            }
            // shrubs stay shrubs
            crowns.RemoveAll(c => c.size.y < 2.2f);
            bool OfTree(MeshPart part) => part.Wide < 9f && crowns.Any(c =>
                new Vector2(c.center.x - part.bounds.center.x, c.center.z - part.bounds.center.z).magnitude < 0.8f
                && (part.Green || part.Wide < 1.4f) && part.bounds.min.y < c.max.y && part.bounds.max.y > c.min.y - 3f);

            var feet = crowns.Select(c => c.min.y).ToArray();
            foreach (var (filter, parts) in all)
            {
                var gone = parts.Where(OfTree).ToArray();
                if (gone.Length == 0) continue;
                foreach (var part in gone)
                    for (int i = 0; i < crowns.Count; i++)
                        if (new Vector2(crowns[i].center.x - part.bounds.center.x, crowns[i].center.z - part.bounds.center.z).magnitude < 0.8f)
                            feet[i] = Mathf.Min(feet[i], part.bounds.min.y);
                var source = filter.sharedMesh;
                var lost = new HashSet<int>(gone.SelectMany(p => p.triangles));
                var triangles = source.triangles;
                var kept = new List<int>();
                for (int t = 0; t < triangles.Length; t += 3)
                    if (!lost.Contains(t)) kept.AddRange(new[] { triangles[t], triangles[t + 1], triangles[t + 2] });
                var mesh = Object.Instantiate(source);
                mesh.name = source.name;
                mesh.subMeshCount = 1;
                mesh.SetTriangles(kept, 0);
                mesh.Optimize();
                filter.sharedMesh = SaveParkMesh(scene, filter.name, mesh);
            }

            var parent = new GameObject("Trees").transform;
            parent.SetParent(look, false);
            var random = new System.Random(scene.Aggregate(17, (h, c) => h * 31 + c));
            for (int i = 0; i < crowns.Count; i++)
            {
                var tree = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[random.Next(prefabs.Length)], parent);
                foreach (var c in tree.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                tree.transform.position = Vector3.zero;
                var size = tree.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                float scale = (crowns[i].max.y - feet[i]) / Mathf.Max(size.size.y, 0.1f) * (0.95f + 0.25f * (float)random.NextDouble());
                tree.transform.localScale *= scale;
                tree.transform.SetPositionAndRotation(new Vector3(crowns[i].center.x, feet[i] - size.min.y * scale - 0.05f, crowns[i].center.z),
                    Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f));
                GameObjectUtility.SetStaticEditorFlags(tree, StaticEditorFlags.BatchingStatic);
            }
            return crowns.Count;
        }

        // ---------------------------------------------------------------- kerbs

        // kerb runs along a flat mesh's outline: inside a lot's walled edges (none where the way is open), or outside an island's foot
        static int LayKerbs(Transform look, string scene, MeshRenderer renderer, Material material, string wall)
        {
            bool inside = wall != null;
            var insets = new List<float>();
            var filter = renderer.GetComponent<MeshFilter>();
            var world = WorldVertices(filter);
            var triangles = filter.sharedMesh.triangles;
            var tops = new List<(Vector3 a, Vector3 b, Vector3 c)>();
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 a = world[triangles[t]], b = world[triangles[t + 1]], c = world[triangles[t + 2]];
                // an island is measured to the foot of its sloped sides
                if (Vector3.Cross(b - a, c - a).normalized.y > (inside ? 0.9f : 0.2f)) tops.Add((a, b, c));
            }
            bool Covered(Vector3 p) => tops.Any(t =>
            {
                float Side(Vector3 u, Vector3 v) => (v.x - u.x) * (p.z - u.z) - (v.z - u.z) * (p.x - u.x);
                float d = Side(t.a, t.b), e = Side(t.b, t.c), f = Side(t.c, t.a);
                return (d <= 0.001f && e <= 0.001f && f <= 0.001f) || (d >= -0.001f && e >= -0.001f && f >= -0.001f);
            });

            // the outline: short pieces of every edge with the mesh on its one side only (patches may meet at T-joints)
            var pieces = new List<(Vector3 a, Vector3 b)>();
            foreach (var t in tops)
                foreach (var (from, to) in new[] { (t.a, t.b), (t.b, t.c), (t.c, t.a) })
                {
                    Vector3 along = to - from;
                    along.y = 0f;
                    float length = along.magnitude;
                    if (length < 0.05f) continue;
                    along /= length;
                    // Unity winds clockwise seen from above: the face lies to the edge's right
                    Vector3 outward = -Vector3.Cross(Vector3.up, along);
                    int n = Mathf.Max(1, Mathf.CeilToInt(length / 2f));
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 a = Vector3.Lerp(from, to, i / (float)n), b = Vector3.Lerp(from, to, (i + 1f) / n), middle = (a + b) * 0.5f;
                        if (Covered(middle + outward * 0.12f) || !Covered(middle - outward * 0.12f)) continue;
                        // a step within an island is not its edge
                        if (!inside && (Covered(middle + outward * 0.3f) || Covered(middle + outward * 0.6f))) continue;
                        if (inside)
                        {
                            float inset = WallAt(middle, outward);
                            if (inset < 0f) continue;
                            insets.Add(inset);
                        }
                        pieces.Add((a, b));
                    }
                }

            // of two edges close side by side (a thin rim's inner and outer) only the outer is the island's
            if (!inside)
            {
                var all = pieces.ToArray();
                pieces.RemoveAll(p => all.Any(q =>
                {
                    Vector3 along = p.b - p.a, other = q.b - q.a, apart = (q.a + q.b - p.a - p.b) * 0.5f;
                    along.y = other.y = apart.y = 0f;
                    along.Normalize();
                    float outer = Vector3.Dot(apart, -Vector3.Cross(Vector3.up, along));
                    return Vector3.Dot(along, other.normalized) > 0.95f && Mathf.Abs(Vector3.Dot(apart, along)) < 1.2f && outer > 0.02f && outer < 0.8f;
                }));
            }

            // how far in from the floor's edge its wall stands (the floor runs on under it); -1: no wall, the way is open
            float WallAt(Vector3 at, Vector3 outward)
            {
                const float Back = 4f;
                foreach (var hit in Physics.RaycastAll(at - outward * Back + Vector3.up * 0.5f, outward, Back + 2f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                    if (hit.collider.name.Contains(wall)) return Mathf.Max(0f, Back - hit.distance);
                return -1f;
            }

            static Vector3Int Key(Vector3 p) => new(Mathf.RoundToInt(p.x * 20f), 0, Mathf.RoundToInt(p.z * 20f));
            var starts = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < pieces.Count; i++) starts[Key(pieces[i].a)] = i;
            var ends = new HashSet<Vector3Int>(pieces.Select(p => Key(p.b)));
            var used = new bool[pieces.Count];
            var runs = new List<(List<Vector3> points, bool closed)>();
            // open runs first, from their heads; what is left are loops
            foreach (int first in Enumerable.Range(0, pieces.Count).OrderBy(i => ends.Contains(Key(pieces[i].a)) ? 1 : 0))
            {
                if (used[first]) continue;
                var points = new List<Vector3> { pieces[first].a };
                int at = first;
                bool closed = false;
                while (true)
                {
                    used[at] = true;
                    points.Add(pieces[at].b);
                    if (!starts.TryGetValue(Key(pieces[at].b), out int next)) break;
                    if (used[next])
                    {
                        closed = next == first;
                        break;
                    }
                    at = next;
                }
                if (closed) points.RemoveAt(points.Count - 1);
                float total = 0f;
                for (int i = 1; i < points.Count; i++) total += Vector3.Distance(points[i - 1], points[i]);
                if (total > KerbStripe * 2f) runs.Add((points, closed));
            }
            if (runs.Count == 0) return 0;
            insets.Sort();
            float setBack = insets.Count > 0 ? insets[insets.Count / 2] : 0f;

            const int Across = 5;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var uv2 = new List<Vector2>();
            var faces = new List<int>();
            foreach (var (points, closed) in runs)
            {
                int n = points.Count, rings = closed ? n + 1 : n;
                float total = 0f;
                for (int i = 1; i < rings; i++) total += Vector3.Distance(points[i - 1], points[i % n]);
                // whole pairs of blocks, so a loop closes on its own colour
                float stretch = Mathf.Max(1f, Mathf.Round(total / (2f * KerbStripe))) * 2f * KerbStripe / total;
                float along = 0f;
                int head = vertices.Count;
                for (int i = 0; i < rings; i++)
                {
                    Vector3 here = points[i % n];
                    Vector3 before = closed ? points[(i - 1 + n) % n] : points[Mathf.Max(i - 1, 0)], after = closed ? points[(i + 1) % n] : points[Mathf.Min(i + 1, n - 1)];
                    if (i > 0) along += Vector3.Distance(points[i - 1], here) * stretch;
                    Vector3 u = here - before, v = after - here;
                    u.y = v.y = 0f;
                    if (u.sqrMagnitude < 1e-6f) u = v;
                    if (v.sqrMagnitude < 1e-6f) v = u;
                    Vector3 sideU = -Vector3.Cross(Vector3.up, u.normalized), sideV = -Vector3.Cross(Vector3.up, v.normalized);
                    Vector3 side = (sideU + sideV).normalized;
                    side /= Mathf.Clamp(Vector3.Dot(side, sideU), 0.5f, 1f);
                    if (inside) side = -side;
                    for (int k = 0; k < Across; k++)
                    {
                        float t = k / (Across - 1f);
                        // from the wall or the island's side (t 0) out to the cars' side (t 1)
                        Vector3 p = here + side * (setBack + t * KerbWide);
                        p.y = GroundAt(p, here.y) + 0.012f + KerbCrown * (1f - Mathf.Cos(2f * Mathf.PI * t)) * 0.5f;
                        vertices.Add(p - look.position);
                        // the shader reads metres across a 12 m road, the kerb beyond its edge, its road side nearest
                        float beyond = 0.2f + (1f - t) * KerbWide;
                        uv.Add(new Vector2(6f + beyond, along));
                        uv2.Add(new Vector2(1f + beyond / 12f, 0f));
                    }
                }
                for (int i = 0; i < rings - 1; i++)
                    for (int k = 0; k < Across - 1; k++)
                    {
                        int a = head + i * Across + k, b = a + 1, c = a + Across, d = c + 1;
                        faces.AddRange(inside ? new[] { a, c, b, b, c, d } : new[] { a, b, c, b, d, c });
                    }
            }
            var mesh = new Mesh { name = renderer.name + "_kerb", indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, uv2);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            if (mesh.normals.Average(v => v.y) < 0f)
            {
                faces.Reverse();
                mesh.SetTriangles(faces, 0);
                mesh.RecalculateNormals();
            }
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var kerb = new GameObject(renderer.name + "_kerb");
            kerb.transform.SetParent(look, false);
            kerb.AddComponent<MeshFilter>().sharedMesh = SaveParkMesh(scene, renderer.name + "_kerb", mesh);
            var drawn = kerb.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = material;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(kerb, StaticEditorFlags.BatchingStatic);
            return runs.Count;

            // the ground a car stands on there; an island's top is not it
            static float GroundAt(Vector3 p, float near)
            {
                float best = float.NegativeInfinity;
                foreach (var hit in Physics.RaycastAll(p + Vector3.up * 0.6f, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.normal.y > 0.8f && hit.collider.name.StartsWith("ROAD_")) best = Mathf.Max(best, hit.point.y);
                return float.IsNegativeInfinity(best) ? near : best;
            }
        }
    }
}

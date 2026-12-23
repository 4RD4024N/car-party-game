using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.CombatGen.EditorTools;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.Surfaces;
using CarParty.TrackGen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CarParty.FrontGen.EditorTools
{
    /// <summary>Makes the minefield's maps: the themes, a definition and a scene (generator only) each, their place in the build and in the mode's list; and stills of them.</summary>
    public static class FrontGenMenu
    {
        const string Root = "Assets/_Game/FrontGen", MapsFolder = "Assets/_Game/Scenes/Maps", PlaygroundPath = "Assets/_Game/Scenes/Playground.unity";
        const string Ground = "Assets/_Game/CombatGen/Materials/Ground/", Kit = "Assets/_Game/CombatGen/Themes/Military/Kit/";
        const string Party = "Assets/_Game/Art/Resources/Party/", Tea = "Assets/_Game/Art/Arenas/DriftTeaKit", Rocks = "Assets/_Game/TrackGen/Biomes/Rocks/";
        /// <summary>Clear of the Playground's own ground and of the other maps.</summary>
        static readonly Vector3 MapPosition = new(-2800f, 300f, 0f);

        [MenuItem("Car Party/Front Generator/Minefield Map: Mountain")]
        public static void Mountain() => CreateMap("Mountain", MountainTheme(), 4, lane => (lane.bend, lane.bendLength, lane.bendPhase) = (14f, 260f, 0.6f));

        [MenuItem("Car Party/Front Generator/Minefield Map: Desert")]
        public static void Desert() => CreateMap("Desert", DesertTheme(), 11, lane => (lane.bend, lane.bendLength, lane.bendPhase) = (12f, 300f, 2.4f));

        /// <summary>A new minefield map called Map_Mine_Gen_<paramref name="key"/>: its definition and scene made if missing, on every list it belongs to.</summary>
        public static FrontDefinition CreateMap(string key, FrontTheme theme, int seed, Action<MineLane> lane = null)
        {
            string scene = $"Map_Mine_Gen_{key}", scenePath = $"{MapsFolder}/{scene}.unity", path = $"{Root}/Definitions/Front_{key}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<FrontDefinition>(path);
            if (!definition)
            {
                definition = ScriptableObject.CreateInstance<FrontDefinition>();
                (definition.theme, definition.seed) = (theme, seed);
                lane?.Invoke(definition.lane);
                AssetDatabase.CreateAsset(definition, path);
            }
            if (!definition.theme) definition.theme = theme;
            EditorUtility.SetDirty(definition);
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath))
            {
                var made = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                var go = new GameObject($"Front Generator ({key})");
                SceneManager.MoveGameObjectToScene(go, made);
                go.transform.position = MapPosition;
                go.AddComponent<FrontGenerator>().Definition = definition;
                EditorSceneManager.SaveScene(made, scenePath);
                EditorSceneManager.CloseScene(made, true);
            }
            AssetDatabase.SaveAssetIfDirty(definition);
            Register(scene, scenePath);
            return definition;
        }

        static void Register(string scene, string scenePath)
        {
            var builds = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (builds.All(b => b.path != scenePath))
            {
                builds.Add(new EditorBuildSettingsScene(scenePath, true));
                EditorBuildSettings.scenes = builds.ToArray();
            }
            if (File.ReadAllText(PlaygroundPath).Contains("- " + scene)) return;
            var playground = SceneManager.GetSceneByPath(PlaygroundPath);
            bool opened = !playground.isLoaded;
            if (opened) playground = EditorSceneManager.OpenScene(PlaygroundPath, OpenSceneMode.Additive);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<MineRaceMode>(true))
                {
                    var so = new SerializedObject(mode);
                    var list = so.FindProperty("mapScenes");
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = scene;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            if (opened) EditorSceneManager.CloseScene(playground, true);
        }

        // ---- the themes: made once; after that their assets are what counts

        public static FrontTheme MountainTheme() => Theme("Mountain", t =>
        {
            t.biome = Growth("Mountain", "Assets/_Game/TrackGen/Biomes/Biome_PineHills.asset", b =>
            {
                // cropped, trodden pasture: duller than the race tracks' verges
                (b.grassHealthy, b.grassDry) = (new Color(0.31f, 0.45f, 0.19f), new Color(0.47f, 0.47f, 0.25f));
                (b.grassDensity, b.grassPatchiness) = (5, 0.38f);
            });
            t.land = Land("Mountain", "M_Summit_Land", m =>
            {
                m.SetFloat("_DryAmount", 0.6f);
                m.SetFloat("_Flowers", 0.08f);
                m.SetColor("_GrassLush", new Color(0.25f, 0.41f, 0.16f));
                m.SetColor("_DirtColor", new Color(0.4f, 0.32f, 0.23f));
            });
            t.country = new FrontTheme.Country { hillHeight = 88f, hillRun = 205f, hillScale = 200f, ridges = 0.8f, erosion = 0.7f, climb = 9f, swell = 2.4f, bumps = 1f, bareStrip = 0.72f };
            t.borders = Borders((BorderKind.Trench, 1.3f), (BorderKind.Logs, 1.2f), (BorderKind.Sandbags, 1f), (BorderKind.Wire, 1f), (BorderKind.Rocks, 0.8f), (BorderKind.Hedgehogs, 0.5f));
            t.rocks = Load(Rocks + "Rock0_Base.prefab", Rocks + "Rock1_Dark.prefab", Rocks + "Rock2_Base.prefab");
            Mark(t, Kit + "Bunker.prefab", 2, 16f, 45f, 9f);
            Mark(t, Kit + "Tank1.prefab", 1, 6f, 18f, 5.5f, faces: false);
            Mark(t, Kit + "Tank3.prefab", 1, 6f, 18f, 5.5f, faces: false);
            Mark(t, Party + "HauntWreck.fbx", 3, 5f, 16f, 3.5f, faces: false, bury: 0.12f);
            Mark(t, Party + "HauntRuinWall.fbx", 3, 14f, 50f, 6f);
            Mark(t, Party + "NumberIceCabin.fbx", 2, 20f, 60f, 7f);
            t.shellHoles = 80;
            t.surface = Resources.Load<DriveSurface>("DriveSurfaces/Dirt");
            (t.trail, t.dust) = (new Color(0.17f, 0.12f, 0.08f), new Color(0.55f, 0.46f, 0.35f));
            t.light = new FrontTheme.Light
            {
                sunAngles = new Vector3(38f, -52f, 0f), sunColour = new Color(1f, 0.95f, 0.86f), sunIntensity = 1.65f,
                fogColour = new Color(0.72f, 0.8f, 0.87f), fogDensity = 0.0013f, skyColour = new Color(0.42f, 0.62f, 0.88f),
                ambientSky = new Color(0.55f, 0.7f, 0.92f), ambientEquator = new Color(0.76f, 0.78f, 0.74f), ambientGround = new Color(0.33f, 0.33f, 0.28f),
                skyStyle = (int)SkyStyle.Day,
            };
        }, new Color(0.62f, 0.55f, 0.4f), new Color(0.5f, 0.47f, 0.34f));

        public static FrontTheme DesertTheme() => Theme("Desert", t =>
        {
            t.biome = Growth("Desert", "Assets/_Game/CombatGen/Themes/Military/Biome_Military.asset", b =>
            {
                // sandstone instead of the grey stones, and nothing but dry scrub between
                var stones = SandRocks();
                b.scatter.RemoveAll(r => !r.prefab || r.name is "DryBush" or "StrawWeed" or "StrawTuft" or "KingDesertWadiRock" or "MineSavannaBoulder" or "HauntTree");
                ScatterRule Stone(string name, int which, float small, float big, float spacing, float density, float reach) => new()
                {
                    name = name, prefab = stones[which], scale = new Vector2(small, big), spacing = spacing, density = density, minBeyondBarrier = 7f, maxBeyondBarrier = reach,
                    maxSlope = 60f, maxRock = 1f, patchiness = 0.42f, patchScale = 70f, keepOutOfSightlines = false, bury = 0.32f, slopeAffinity = 0.35f, heightVariation = 1.5f,
                };
                foreach (var scrub in b.scatter.Where(r => r.name.EndsWith("Scrub"))) scrub.prefab = Tinted(scrub.prefab, new Color(0.5f, 0.42f, 0.3f));
                b.scatter.Add(Stone("Boulder", 0, 1.6f, 3.4f, 11f, 0.4f, 0f));
                b.scatter.Add(Stone("Boulder flat", 1, 1.4f, 3f, 12f, 0.35f, 0f));
                b.scatter.Add(Stone("Stone", 2, 0.5f, 1.1f, 5f, 0.4f, 200f));
                b.scatter.Add(Stone("Pebble", 0, 0.2f, 0.45f, 2.4f, 0.35f, 90f));
                (b.grassHealthy, b.grassDry) = (new Color(0.68f, 0.57f, 0.34f), new Color(0.6f, 0.48f, 0.3f));
                b.grassPatchiness = 0.56f;
            });
            t.land = Land("Desert", "M_Military_Land", m =>
            {
                m.SetColor("_DirtColor", new Color(0.6f, 0.47f, 0.33f));
                m.SetColor("_GrassLush", new Color(0.7f, 0.57f, 0.41f));
                m.SetColor("_GrassDry", new Color(0.75f, 0.64f, 0.48f));
                m.SetColor("_GrassDark", new Color(0.6f, 0.47f, 0.32f));
                m.SetColor("_RockColor", new Color(0.62f, 0.45f, 0.32f));
            });
            t.country = new FrontTheme.Country { hillHeight = 30f, hillRun = 190f, hillScale = 150f, ridges = 0.15f, mesas = 52f, erosion = 0.35f, climb = 2f, swell = 2.6f, bumps = 1.1f, rockSlope = 31f, bareStrip = 0.9f, trodden = 12f };
            t.borders = Borders((BorderKind.Trench, 1.3f), (BorderKind.Sandbags, 1.4f), (BorderKind.Wire, 1.2f), (BorderKind.Hedgehogs, 0.9f), (BorderKind.Logs, 0.4f), (BorderKind.Rocks, 0.5f));
            t.rocks = SandRocks();
            Mark(t, Kit + "Bunker.prefab", 2, 16f, 45f, 9f);
            Mark(t, Kit + "Tank1.prefab", 1, 6f, 20f, 5.5f, faces: false);
            Mark(t, Kit + "Tank2.prefab", 2, 6f, 30f, 5.5f, faces: false);
            Mark(t, Kit + "Helicopter.prefab", 1, 16f, 40f, 9f, faces: false);
            Mark(t, Kit + "Radar.prefab", 1, 40f, 80f, 9f);
            Mark(t, Party + "KingDesertHouse.fbx", 3, 22f, 70f, 9f);
            Mark(t, Party + "HauntWreck.fbx", 3, 5f, 16f, 3.5f, faces: false, bury: 0.2f);
            t.shellHoles = 100;
            t.surface = Resources.Load<DriveSurface>("DriveSurfaces/Sand");
            (t.trail, t.dust) = (new Color(0.4f, 0.29f, 0.17f), new Color(0.83f, 0.68f, 0.46f));
            t.light = new FrontTheme.Light
            {
                sunAngles = new Vector3(46f, 128f, 0f), sunColour = new Color(1f, 0.95f, 0.86f), sunIntensity = 1.6f,
                fogColour = new Color(0.86f, 0.81f, 0.73f), fogDensity = 0.0014f, skyColour = new Color(0.44f, 0.64f, 0.88f),
                ambientSky = new Color(0.62f, 0.74f, 0.92f), ambientEquator = new Color(0.94f, 0.84f, 0.68f), ambientGround = new Color(0.5f, 0.4f, 0.28f),
                skyStyle = (int)SkyStyle.Day,
            };
        }, new Color(0.66f, 0.56f, 0.4f), new Color(0.55f, 0.45f, 0.31f));

        static FrontTheme Theme(string key, Action<FrontTheme> fill, Color bag, Color otherBag)
        {
            string path = $"{Root}/Themes/Front_{key}.asset";
            var theme = AssetDatabase.LoadAssetAtPath<FrontTheme>(path);
            if (theme) return theme;
            theme = ScriptableObject.CreateInstance<FrontTheme>();
            theme.sandbag = Paint(key + "_SandbagCanvas", bag, 0.08f);
            theme.sandbagAlt = Paint(key + "_SandbagCanvasWorn", otherBag, 0.08f);
            theme.timber = Paint(key + "_Timber", new Color(0.5f, 0.36f, 0.22f), 0.12f);
            theme.timberDark = Paint(key + "_TimberDark", new Color(0.31f, 0.22f, 0.14f), 0.12f);
            theme.steel = Paint(key + "_RustSteel", new Color(0.34f, 0.21f, 0.15f), 0.3f);
            theme.wire = Paint(key + "_WireSteel", new Color(0.3f, 0.29f, 0.28f), 0.45f);
            theme.stores = Load(Tea + "Barrel.fbx", Tea + "Crate.fbx", Tea + "CrateStack.fbx", Tea + "Logs.fbx");
            fill(theme);
            AssetDatabase.CreateAsset(theme, path);
            AssetDatabase.SaveAssetIfDirty(theme);
            return theme;
        }

        static List<FrontTheme.Border> Borders(params (BorderKind kind, float weight)[] kinds) =>
            kinds.Select(k => new FrontTheme.Border { kind = k.kind, weight = k.weight, length = k.kind == BorderKind.Trench ? new Vector2(38f, 62f) : new Vector2(22f, 42f) }).ToList();

        static void Mark(FrontTheme theme, string path, int count, float near, float far, float room, bool faces = true, float bury = 0f)
        {
            var prefab = Load(path).FirstOrDefault();
            if (prefab) theme.landmarks.Add(new FrontTheme.Landmark { prefab = prefab, count = count, beyond = new Vector2(near, far), room = room, facesStrip = faces, bury = bury });
        }

        static List<GameObject> Load(params string[] paths)
        {
            var found = new List<GameObject>();
            foreach (string path in paths)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model) found.Add(path.EndsWith(".fbx") ? ThemeKit.Paletted(model) : model);
                else Debug.LogWarning($"[FrontGen] nothing at {path}");
            }
            return found;
        }

        static Material Paint(string name, Color colour, float smoothness)
        {
            string path = $"{Root}/Materials/M_Front_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            Directory.CreateDirectory(Root + "/Materials");
            MapPaint.TryKind(name, out var kind);
            material = MapPaint.Create(colour, smoothness, kind);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>The race tracks' rocks in sandstone.</summary>
        static List<GameObject> SandRocks()
        {
            var made = new List<GameObject>();
            string materialPath = Root + "/Materials/M_Front_Desert_Sandstone.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            foreach (string name in new[] { "Rock0_Base", "Rock1_Base", "Rock2_Base" })
            {
                string path = $"{Root}/Themes/{name.Replace("Base", "Sandstone")}.prefab";
                var rock = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!rock)
                {
                    var copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Rocks + name + ".prefab"));
                    foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!material)
                        {
                            material = new Material(renderer.sharedMaterial);
                            material.SetColor("_BaseColor", new Color(0.98f, 0.78f, 0.6f));
                            foreach (string growth in new[] { "_Moss", "_Lichen", "_MossAmount", "_LichenAmount" })
                                if (material.HasProperty(growth)) material.SetFloat(growth, 0f);
                            AssetDatabase.CreateAsset(material, materialPath);
                        }
                        renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
                    }
                    rock = PrefabUtility.SaveAsPrefabAsset(copy, path);
                    Object.DestroyImmediate(copy);
                }
                made.Add(rock);
            }
            return made;
        }

        // a plant's own copy in another colour
        static GameObject Tinted(GameObject plant, Color colour)
        {
            string path = $"{Root}/Themes/{plant.name}_Dry.prefab";
            var made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (made) return made;
            var copy = Object.Instantiate(plant);
            var tinted = new Dictionary<Material, Material>();
            foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m =>
                {
                    if (!m || tinted.TryGetValue(m, out var done)) return m ? tinted[m] : m;
                    done = new Material(m);
                    done.SetColor("_BaseColor", colour);
                    AssetDatabase.CreateAsset(done, $"{Root}/Materials/M_Front_{plant.name}_Dry{tinted.Count}.mat");
                    return tinted[m] = done;
                }).ToArray();
            made = PrefabUtility.SaveAsPrefabAsset(copy, path);
            Object.DestroyImmediate(copy);
            return made;
        }

        // the theme's own copy of a biome: what is changed here changes nothing on the race's maps
        static TrackBiome Growth(string key, string from, Action<TrackBiome> change)
        {
            string path = $"{Root}/Themes/Biome_Front_{key}.asset";
            var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(path);
            if (biome) return biome;
            biome = Object.Instantiate(AssetDatabase.LoadAssetAtPath<TrackBiome>(from));
            change?.Invoke(biome);
            AssetDatabase.CreateAsset(biome, path);
            return biome;
        }

        static Material Land(string key, string from, Action<Material> change)
        {
            string path = $"{Root}/Materials/M_Front_{key}_Land.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            Directory.CreateDirectory(Root + "/Materials");
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>(Ground + from + ".mat"));
            material.SetFloat("_Scorch", 1f);
            material.SetFloat("_Trodden", 1f);
            change?.Invoke(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ---- stills

        /// <summary>Stills of a map as a player sees it, cars standing in them; opens its scene. Returns the load in numbers.</summary>
        public static string Capture(string key, string folder, bool craters = true)
        {
            Directory.CreateDirectory(folder);
            var scene = EditorSceneManager.OpenScene($"{MapsFolder}/Map_Mine_Gen_{key}.unity", OpenSceneMode.Single);
            var generator = scene.GetRootGameObjects().Select(g => g.GetComponent<FrontGenerator>()).First(g => g);
            BuildClock.Clear();
            generator.Generate();
            string report = Report(generator);
            var front = generator.Root.GetComponent<MineFront>();
            var lane = front.Lane;
            MapStill.Set(generator.Root.GetComponent<DriftAtmosphere>(), scene.name);

            Vector3 On(float z, float x = 0f, float up = 0f) => front.OnGround(generator.transform.position + new Vector3(lane.Shift(z) + x, 0f, z)) + Vector3.up * up;
            void Chase(string name, float z, float x = 0f) =>
                MapStill.Shoot(Path.Combine(folder, name + ".jpg"), On(z, x) - lane.Facing(z) * Vector3.forward * 8f + Vector3.up * 3.4f, On(z + 12f, x, 1f));

            Vector3 middle = generator.transform.position;
            MapStill.Shoot(Path.Combine(folder, "00_warmup.jpg"), On(0f, 0f, 60f), On(80f));
            MapStill.Shoot(Path.Combine(folder, "01_air.jpg"), middle + new Vector3(-150f, 190f, -430f), middle + new Vector3(0f, 0f, -60f));
            if (craters)
            {
                var mines = lane.LayMines(0.3f, 5);
                var blown = Enumerable.Range(0, mines.Length).Where(i => mines[i] && i % 7 == 0 && Mathf.Abs(lane.Middle(i).x - lane.Shift(lane.Middle(i).z) + 3f) > 9f).ToList();
                front.Dig(blown, new List<int>(), 5);
            }
            var cars = new List<GameObject>();
            void Car(float z, float x, string asset)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(asset);
                if (!prefab) return;
                var car = Object.Instantiate(prefab);
                car.hideFlags = HideFlags.DontSave;
                car.transform.SetPositionAndRotation(On(z, x), Quaternion.FromToRotation(Vector3.up, front.Normal(On(z, x))) * lane.Facing(z) * Quaternion.Euler(0f, 180f, 0f));
                cars.Add(car);
            }
            var models = CarModels();
            float[] places = { -lane.HalfLength - 8f, -170f, -95f, -20f, 60f, 140f, 205f };
            for (int i = 0; i < places.Length && models.Count > 0; i++)
            {
                Car(places[i], 0f, models[i * 3 % models.Count]);
                Car(places[i] + 9f, -7f, models[(i * 5 + 1) % models.Count]);
            }
            Physics.SyncTransforms();
            for (int i = 0; i < places.Length; i++) Chase($"1{i}_drive", places[i]);
            foreach (var kind in generator.Plan.runs.GroupBy(r => r.kind))
            {
                var run = kind.OrderByDescending(r => r.Length).First();
                var at = generator.Plan.LineAt((run.from + run.to) * 0.5f);
                var ahead = generator.Plan.LineAt((run.from + run.to) * 0.5f + 7f);
                Vector3 Place(LinePoint p, float outward, float up) =>
                    front.OnGround(middle + new Vector3(p.position.x + p.outward.x * outward, 0f, p.position.y + p.outward.y * outward)) + Vector3.up * up;
                MapStill.Shoot(Path.Combine(folder, $"20_{kind.Key}.jpg"), Place(at, -7f, 2.2f), Place(ahead, 1f, 0.7f));
                if (kind.Key == BorderKind.Trench) MapStill.Shoot(Path.Combine(folder, "21_TrenchInside.jpg"), Place(at, 1.5f, 4.2f), Place(ahead, 3.2f, 0.4f));
            }
            foreach (var car in cars) Object.DestroyImmediate(car);
            return report;
        }

        // whole cars only: the folders hold bumpers and wings too
        static List<string> CarModels() => new[] { "golf-mk5", "lada-niva", "mercedes-w124", "rally-sedan", "s1-quattro", "saloon-80s", "fiat-126p-mavi" }
            .Select(folder => AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/_Game/Art/RealCars/" + folder }).Select(AssetDatabase.GUIDToAssetPath)
                .OrderByDescending(p => new FileInfo(p).Length).FirstOrDefault(p => p.EndsWith(".prefab") || p.EndsWith(".fbx") || p.EndsWith(".glb"))).Where(p => p != null).ToList();

        /// <summary>What a map costs: build steps, triangles, renderers, trees.</summary>
        public static string Report(FrontGenerator generator)
        {
            int near = 0, far = 0, things = 0;
            foreach (var filter in generator.Root.GetComponentsInChildren<MeshFilter>())
            {
                int count = filter.sharedMesh ? Enumerable.Range(0, filter.sharedMesh.subMeshCount).Sum(s => (int)filter.sharedMesh.GetIndexCount(s) / 3) : 0;
                if (filter.name == "Near") near += count;
                else if (filter.name == "Far") far += count;
                else things += count;
            }
            var land = generator.Root.GetComponentInChildren<Terrain>();
            return $"{generator.name}: built in {generator.Milliseconds:0} ms; line near {near / 1000}k / far {far / 1000}k tris, things {things / 1000}k; " +
                   $"{generator.Root.GetComponentsInChildren<Renderer>().Length} renderers, {land.terrainData.treeInstanceCount} scattered ({land.terrainData.treePrototypes.Length} kinds), " +
                   $"{generator.Plan.landmarks.Count} landmarks, {generator.Plan.runs.Count} runs\n" + string.Join("\n", BuildClock.Steps.Where(s => s.ms > 20).Select(s => $"  {s.step}: {s.ms:0} ms"));
        }
    }

    [CustomEditor(typeof(FrontGenerator))]
    public class FrontGeneratorEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var generator = (FrontGenerator)target;
            var definition = generator.Definition;
            if (!definition)
            {
                EditorGUILayout.HelpBox("Give it a map (Car Party/Front Generator).", MessageType.Info);
                return;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Build")) generator.Generate();
                if (GUILayout.Button("New seed"))
                {
                    Undo.RecordObject(definition, "New front seed");
                    definition.seed = UnityEngine.Random.Range(1, 100000);
                    EditorUtility.SetDirty(definition);
                    generator.Generate();
                }
            }
            EditorGUILayout.LabelField($"Seed {definition.seed}, {(generator.Plan != null ? $"built in {generator.Milliseconds:0} ms" : "not built")}");
            EditorGUILayout.HelpBox("The map's look is in its definition and its theme; every machine builds the same one from the seed.", MessageType.None);
        }
    }
}

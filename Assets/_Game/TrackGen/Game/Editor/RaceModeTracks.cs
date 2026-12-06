using System.Collections.Generic;
using System.Linq;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.TrackGen.Game.EditorTools
{
    /// <summary>
    /// The race mode's four generated tracks: each laid out as a designer would describe it (straights and
    /// arcs, <see cref="TrackSketch"/>), closed exactly, built by the generator into a scene of its own
    /// (Maps/Map_Race_&lt;Key&gt;), put in the build and made the race's whole map list in the Playground.
    /// <list type="bullet">
    /// <item>Meadow (Çayır Halkası): ~1.3 km, wide, flat, flowing bends: the easy one.</item>
    /// <item>Valley (Vadi Pisti): ~1.9 km, a chicane, a banked sweeper, a hairpin and an S, rolling ground.</item>
    /// <item>Summit (Zirve Yolu): ~2.7 km, narrow, four climbing switchbacks, tight esses and a long fast descent.</item>
    /// <item>Marina (Marina Gecesi): ~2.4 km, flat and wide, floodlit at dusk (Gulf Night biome): a long start straight with
    /// the pit lane, a hairpin into a long back straight, then a twisty run round the marina.</item>
    /// </list>
    /// The scenes hold only the generator and its definition: the track is built as the scene loads (a second or so, behind
    /// the loading screen). Building again only makes what is missing: a track that is there keeps every change made to it in
    /// the editor; Reset Race Mode Track puts one back to its layout here.
    /// </summary>
    public static class RaceModeTracks
    {
        const string MapsFolder = "Assets/_Game/Scenes/Maps";
        const string TracksFolder = "Assets/_Game/TrackGen/Tracks";
        const string BiomesFolder = "Assets/_Game/TrackGen/Biomes";
        const string MaterialsFolder = "Assets/_Game/TrackGen/Materials";
        const string PlaygroundPath = "Assets/_Game/Scenes/Playground.unity";
        const string AsphaltPath = MaterialsFolder + "/M_TrackGen_Asphalt.mat";
        const string AsphaltTextures = "Assets/_Game/Art/Surfaces/Asphalt/Asphalt_";
        const string BannerMaterialPath = "Assets/_Game/Materials/GateBanner.mat";
        const string PillarMaterialPath = MaterialsFolder + "/M_TrackGen_Concrete.mat";
        const string PineBiomePath = BiomesFolder + "/Biome_PineHills.asset";
        const string MeadowBiomePath = BiomesFolder + "/Biome_Meadow.asset";
        const string GulfBiomePath = CarParty.TrackGen.EditorTools.GulfNightKit.BiomePath;

        /// <summary>Far from the Playground's own ground, as the old modelled tracks were.</summary>
        static readonly Vector3 WorldPosition = new(-5000f, 0f, -5000f);

        /// <summary>A straight (<c>arc</c> 0) or an arc (degrees, positive right), climbing <c>rise</c> metres.</summary>
        readonly struct Seg
        {
            public readonly float length, radius, degrees, rise, bank;
            Seg(float length, float radius, float degrees, float rise, float bank)
            {
                this.length = length; this.radius = radius; this.degrees = degrees; this.rise = rise; this.bank = bank;
            }
            public bool IsStraight => radius <= 0f;
            public float Length => IsStraight ? length : Mathf.Abs(degrees) * Mathf.Deg2Rad * radius;
            public static Seg S(float length, float rise = 0f) => new(length, 0f, 0f, rise, 0f);
            public static Seg A(float radius, float degrees, float rise = 0f, float bank = 0f) => new(0f, radius, degrees, rise, bank);
            public Seg WithLength(float l) => new(l, radius, degrees, rise, bank);
            public Seg WithRise(float r) => new(length, radius, degrees, r, bank);
        }

        class Preset
        {
            public string key, name;
            public float halfWidth;
            public Seg[] layout;
            public int seed;
            public float amplitude, scale, rockSlope, debris;
            public string biome;
        }

        static Seg S(float l, float r = 0f) => Seg.S(l, r);
        static Seg A(float radius, float deg, float r = 0f, float bank = 0f) => Seg.A(radius, deg, r, bank);

        // The first and last straights are the start straight's two halves: the line is between them, the grid behind it.
        static readonly Preset[] Presets =
        {
            new()
            {
                key = "Meadow", name = "Çayır Halkası", halfWidth = 7.5f, seed = 11, amplitude = 10f, scale = 520f, rockSlope = 40f,
                debris = 0.4f, biome = MeadowBiomePath,
                layout = new[]
                {
                    S(120), A(60, 90, 1), S(110, 2), A(80, 60, 1), A(90, -30), S(90, -1), A(50, 120, -1), S(150, -2), A(70, 60),
                    S(60), A(65, 60), S(110),
                },
            },
            new()
            {
                key = "Valley", name = "Vadi Pisti", halfWidth = 6f, seed = 23, amplitude = 24f, scale = 420f, rockSlope = 34f,
                debris = 0.7f, biome = PineBiomePath,
                layout = new[]
                {
                    S(110), A(30, 90), S(120, 3), A(40, -45), S(15), A(40, 45, 1), S(100, 6), A(80, 90, 3, 5), S(70, 2), A(24, -180),
                    S(90, 2), A(40, 90), S(40), A(40, 90, -1), S(170, -10), A(45, 90), S(90), A(45, -60), S(20), A(45, 60),
                    S(80, -2), A(50, 90), S(110),
                },
            },
            new()
            {
                key = "Summit", name = "Zirve Yolu", halfWidth = 4.8f, seed = 37, amplitude = 42f, scale = 360f, rockSlope = 26f,
                debris = 1f, biome = PineBiomePath,
                layout = new[]
                {
                    S(150), A(30, 37), S(72), A(25, 100, 1), S(90, 4), A(30, -60, 1), A(30, 60, 1), S(140, 7), A(26, -175, 2),
                    S(120, 6), A(26, 178, 2), S(110, 6), A(24, -178, 2), S(110, 6), A(24, 178, 2), S(130, 6), A(70, 60, 2),
                    S(80, -3), A(20, -80), A(20, 80), A(20, -60), S(100, -4), A(28, 170, -2), S(180, -12), A(45, -90, -2),
                    S(70, -4), A(32, 110, -2), S(130, -7), A(35, -40), A(35, 70, -1), S(150),
                },
            },
            new()
            {
                // the start straight's halves are long: the pit lane runs beside them
                key = "Marina", name = "Marina Gecesi", halfWidth = 7f, seed = 53, amplitude = 6f, scale = 380f, rockSlope = 45f,
                debris = 0.3f, biome = GulfBiomePath,
                layout = new[]
                {
                    S(190), A(40, 90), S(120), A(25, 150), S(300), A(45, -60), S(30), A(45, 60), S(90), A(35, 90), S(60),
                    A(30, -90), S(50), A(30, 90), S(40), A(40, 30), S(190),
                },
            },
        };

        public static IEnumerable<string> SceneNames => Presets.Select(p => $"Map_Race_{p.key}");

        [MenuItem("Car Party/Track Generator/Build Race Mode Tracks")]
        static void BuildAllMenu()
        {
            if (!EditorUtility.DisplayDialog("Build Race Mode Tracks",
                    "Create whichever of the race's tracks (Map_Race_Meadow, Map_Race_Valley, Map_Race_Summit, Map_Race_Marina) is missing " +
                    "and make them the race's map list in the Playground and the build?\n\n" +
                    "A track that is already there is kept as it is, with every change made to it in the editor.", "Build", "Cancel"))
                return;
            BuildAll();
        }

        [MenuItem("Car Party/Track Generator/Reset Race Mode Track/Çayır Halkası (Meadow)")]
        static void ResetMeadow() => ResetMenu("Meadow");

        [MenuItem("Car Party/Track Generator/Reset Race Mode Track/Vadi Pisti (Valley)")]
        static void ResetValley() => ResetMenu("Valley");

        [MenuItem("Car Party/Track Generator/Reset Race Mode Track/Zirve Yolu (Summit)")]
        static void ResetSummit() => ResetMenu("Summit");

        [MenuItem("Car Party/Track Generator/Reset Race Mode Track/Marina Gecesi (Marina)")]
        static void ResetMarina() => ResetMenu("Marina");

        [MenuItem("Car Party/Track Generator/Add Pit And Grandstands To Race Tracks")]
        static void AddCircuitMenu()
        {
            if (!EditorUtility.DisplayDialog("Add Pit And Grandstands",
                    "Give the countryside race tracks (Meadow, Valley, Summit) a pit lane with garages beside the start straight " +
                    "and grandstands following the barrier round the slow corners?\n\nTheir layouts and other changes are kept.",
                    "Add", "Cancel"))
                return;
            AddCircuit();
        }

        /// <summary>The circuit kit's pit and curved stands on every countryside track, each built again to check it.</summary>
        public static string AddCircuit()
        {
            var reports = new List<string>();
            foreach (var preset in Presets)
            {
                if (preset.biome == GulfBiomePath) continue;
                var definition = AssetDatabase.LoadAssetAtPath<TrackDefinition>($"{TracksFolder}/Race_{preset.key}.asset");
                if (!definition) continue;
                Undo.RecordObject(definition, "Add Pit And Grandstands");
                CarParty.TrackGen.EditorTools.GulfNightKit.ApplyCircuit(definition);
                EditorUtility.SetDirty(definition);
                string scenePath = $"{MapsFolder}/Map_Race_{preset.key}.unity";
                var scene = SceneManager.GetSceneByPath(scenePath);
                bool opened = !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                var generator = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<TrackGenerator>(true)).FirstOrDefault(g => g);
                if (generator) reports.Add(Report(scenePath, definition, generator.Generate()));
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", reports);
        }

        static void ResetMenu(string key)
        {
            var preset = Presets.First(p => p.key == key);
            if (!EditorUtility.DisplayDialog($"Reset {preset.name}",
                    $"Put {preset.name} back to the layout written in RaceModeTracks.cs?\n\n" +
                    $"Its control points and land settings in Race_{key}.asset are rewritten: every change made to them in the " +
                    "editor is lost. This cannot be undone.", "Reset", "Cancel"))
                return;
            Build(key, reset: true);
        }

        /// <summary>Every missing track made (the ones there are kept), then the race's map list and the build set.</summary>
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var asphalt = Asphalt();
            EnsureMeadowBiome();
            CarParty.TrackGen.EditorTools.GulfNightKit.Ensure();
            foreach (var preset in Presets) Build(preset, asphalt, reset: false);
            Register();
        }

        /// <summary>One track: made if missing; with <paramref name="reset"/>, its definition rewritten from the layout here.</summary>
        public static string Build(string key, bool reset = false)
        {
            var preset = Presets.First(p => p.key == key);
            EnsureMeadowBiome();
            CarParty.TrackGen.EditorTools.GulfNightKit.Ensure();
            return Build(preset, Asphalt(), reset);
        }

        static string Build(Preset preset, Material asphalt, bool reset)
        {
            // The definition holds the track's shape and look, and the editor's changes: only ever written when it is new or
            // when asked to be reset.
            string defPath = $"{TracksFolder}/Race_{preset.key}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<TrackDefinition>(defPath);
            bool fresh = !definition;
            if (fresh)
            {
                definition = ScriptableObject.CreateInstance<TrackDefinition>();
                AssetDatabase.CreateAsset(definition, defPath);
            }
            if (fresh || reset) ApplyLayout(definition, preset);

            string scenePath = $"{MapsFolder}/Map_Race_{preset.key}.unity";
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath))
                return Report(scenePath, definition, CreateScene(preset, definition, asphalt, scenePath));

            // The scene is there: it keeps its generator (and the materials set on it); only pointed at the definition again
            // if it lost it, and the track built afresh to check it when its definition was just written.
            var scene = SceneManager.GetSceneByPath(scenePath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            var generator = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<TrackGenerator>(true)).FirstOrDefault(g => g);
            string report;
            if (!generator)
                report = $"[TrackGen] {scenePath}: no Track Generator in it; left alone (delete the scene to have it made again).";
            else
            {
                if (generator.Definition != definition)
                {
                    generator.Definition = definition;
                    EditorUtility.SetDirty(generator);
                    EditorSceneManager.SaveScene(scene);
                }
                report = fresh || reset
                    ? Report(scenePath, definition, generator.Generate())
                    : $"[TrackGen] {scenePath}: kept as it is (Reset Race Mode Track puts it back to its layout).";
            }
            if (opened) EditorSceneManager.CloseScene(scene, true);
            if (!generator || !(fresh || reset)) Debug.Log(report); // Report logs its own
            return report;
        }

        /// <summary>The layout here, closed, as the definition's control points, with the land's settings for this track.</summary>
        static void ApplyLayout(TrackDefinition definition, Preset preset)
        {
            var layout = Close(preset.layout);
            var sketch = new TrackSketch(Vector3.zero, 0f, preset.halfWidth);
            foreach (var s in layout)
                if (s.IsStraight) sketch.Straight(s.length, s.rise);
                else sketch.Arc(s.radius, s.degrees, s.rise, s.bank);

            Undo.RecordObject(definition, "Reset Race Track");
            definition.closed = true;
            definition.controlPoints = sketch.Build(closed: true);
            definition.terrain ??= new TrackTerrainSettings();
            definition.terrain.enabled = true;
            definition.terrain.margin = 280f; // the land's edge well out in the haze
            definition.terrain.seed = preset.seed;
            definition.terrain.amplitude = preset.amplitude;
            definition.terrain.scale = preset.scale;
            definition.terrain.rockSlope = preset.rockSlope;
            definition.debris ??= new TrackDebrisSettings();
            definition.debris.intensity = preset.debris;
            definition.biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(preset.biome);
            // a venue biome wants its own land, bands and stands; the countryside ones get the circuit kit's pit and stands
            if (preset.biome == GulfBiomePath) CarParty.TrackGen.EditorTools.GulfNightKit.ApplyTrackSettings(definition);
            else CarParty.TrackGen.EditorTools.GulfNightKit.ApplyCircuit(definition);
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
        }

        /// <summary>A new scene of its own with the generator, built once to check it, saved (without what was built).</summary>
        static TrackBuildResult CreateScene(Preset preset, TrackDefinition definition, Material asphalt, string scenePath)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var go = new GameObject($"Track Generator ({preset.name})");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = WorldPosition;
            var generator = go.AddComponent<TrackGenerator>();
            generator.Definition = definition;
            generator.BuildOnLoad = true; // the scene keeps only the generator: the track is built as it loads
            go.AddComponent<TrackDriveSurfaces>();
            var race = go.AddComponent<TrackRaceSetup>();
            var so = new SerializedObject(race);
            so.FindProperty("trackName").stringValue = preset.name;
            so.FindProperty("pillarMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(PillarMaterialPath);
            so.FindProperty("bannerMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(BannerMaterialPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            if (asphalt) generator.SetBandMaterial(BandType.Asphalt, asphalt);
            CarParty.TrackGen.EditorTools.TrackGenMenu.FillMissingMaterials(generator);
            var result = generator.Generate();
            EditorSceneManager.SaveScene(scene, scenePath);
            EditorSceneManager.CloseScene(scene, true);
            return result;
        }

        static string Report(string scenePath, TrackDefinition definition, TrackBuildResult result)
        {
            var errors = result.issues.Where(i => i.severity == TrackIssueSeverity.Error).Select(i => i.message).ToList();
            var warnings = result.issues.Where(i => i.severity == TrackIssueSeverity.Warning).Select(i => i.message).ToList();
            string report = $"[TrackGen] {scenePath}: {result.length:0} m, {definition.controlPoints.Count} control points, " +
                            $"{result.race?.gates.Length ?? 0} gates, {result.race?.spawns.Length ?? 0} grid slots; " +
                            $"{errors.Count} errors, {warnings.Count} warnings." +
                            string.Concat(errors.Select(e => "\n  ERROR " + e)) + string.Concat(warnings.Select(w => "\n  warn " + w));
            if (errors.Count > 0) Debug.LogWarning(report); else Debug.Log(report);
            return report;
        }

        /// <summary>
        /// The layout closed exactly: the gap is taken up by lengthening or shortening two straights (the pair that changes
        /// least, never the start straight's halves, none shorter than 40 m) and the height left over is spread over the
        /// straights going the other way, by their length.
        /// </summary>
        static Seg[] Close(Seg[] layout)
        {
            float turn = layout.Where(s => !s.IsStraight).Sum(s => s.degrees);
            if (Mathf.Abs(turn - 360f) > 0.01f) throw new System.InvalidOperationException($"The layout turns {turn}°, not 360°.");

            var headings = new float[layout.Length];
            Vector2 end = Vector2.zero;
            float h = 0f;
            for (int k = 0; k < layout.Length; k++)
            {
                headings[k] = h;
                var s = layout[k];
                if (s.IsStraight) end += Dir(h) * s.length;
                else
                {
                    end += Dir(h + s.degrees * 0.5f) * (2f * s.radius * Mathf.Sin(Mathf.Abs(s.degrees) * 0.5f * Mathf.Deg2Rad));
                    h += s.degrees;
                }
            }

            float minStraight = Mathf.Min(40f, layout.Where(s => s.IsStraight).Min(s => s.length));
            var straights = Enumerable.Range(1, layout.Length - 2).Where(k => layout[k].IsStraight).ToArray();
            int bi = -1, bj = -1;
            float best = float.MaxValue, bli = 0f, blj = 0f;
            foreach (int i in straights)
                foreach (int j in straights)
                {
                    if (i == j) continue;
                    Vector2 fi = Dir(headings[i]), fj = Dir(headings[j]);
                    float det = fi.x * fj.y - fj.x * fi.y;
                    if (Mathf.Abs(det) < 1e-4f) continue;
                    // li * fi + lj * fj = -end
                    float li = (-end.x * fj.y + end.y * fj.x) / det;
                    float lj = (-end.y * fi.x + end.x * fi.y) / det;
                    if (layout[i].length + li < minStraight || layout[j].length + lj < minStraight) continue;
                    float cost = Mathf.Abs(li) + Mathf.Abs(lj);
                    if (cost < best) (best, bi, bj, bli, blj) = (cost, i, j, li, lj);
                }
            if (bi < 0) throw new System.InvalidOperationException("No two straights close this layout.");

            var closed = (Seg[])layout.Clone();
            closed[bi] = closed[bi].WithLength(closed[bi].length + bli);
            closed[bj] = closed[bj].WithLength(closed[bj].length + blj);

            float rise = closed.Sum(s => s.rise);
            if (Mathf.Abs(rise) > 1e-4f)
            {
                var pool = Enumerable.Range(0, closed.Length).Where(k => closed[k].IsStraight && (rise > 0f ? closed[k].rise < 0f : closed[k].rise > 0f)).ToList();
                if (pool.Count == 0) pool = Enumerable.Range(1, closed.Length - 2).Where(k => closed[k].IsStraight).ToList();
                float total = pool.Sum(k => closed[k].length);
                foreach (int k in pool) closed[k] = closed[k].WithRise(closed[k].rise - rise * closed[k].length / total);
            }
            return closed;
        }

        static Vector2 Dir(float heading) => new(Mathf.Sin(heading * Mathf.Deg2Rad), Mathf.Cos(heading * Mathf.Deg2Rad));

        /// <summary>A real asphalt for the road (the generator's own placeholder is a measuring grid).</summary>
        static Material Asphalt()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(AsphaltPath);
            if (material) return material;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) return null;
            material = new Material(shader) { name = "M_TrackGen_Asphalt" };
            var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(AsphaltTextures + "BaseColor.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(AsphaltTextures + "Normal.png");
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(AsphaltTextures + "MetallicSmoothness.png");
            var tiling = new Vector2(0.125f, 0.125f); // UVs are metres: one tile every 8 m
            material.SetColor("_BaseColor", new Color(0.82f, 0.82f, 0.84f));
            if (baseMap) { material.SetTexture("_BaseMap", baseMap); material.SetTextureScale("_BaseMap", tiling); }
            if (normal)
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", 0.6f);
                material.EnableKeyword("_NORMALMAP");
            }
            if (mask)
            {
                material.SetTexture("_MetallicGlossMap", mask);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            material.SetFloat("_Smoothness", 0.25f);
            material.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(material, AsphaltPath);
            return material;
        }

        static void EnsureMeadowBiome() => CarParty.TrackGen.EditorTools.TrackGenMenu.MeadowBiome();

        /// <summary>The tracks in the build (the old modelled race scenes out) and the race's whole map list in the Playground.</summary>
        static void Register()
        {
            var names = SceneNames.ToList();
            var paths = names.Select(n => $"{MapsFolder}/{n}.unity").ToList();
            var builds = EditorBuildSettings.scenes
                .Where(b => !(b.path.StartsWith(MapsFolder + "/Map_Race_") && !paths.Contains(b.path))).ToList();
            foreach (var path in paths)
                if (!builds.Any(b => b.path == path)) builds.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = builds.ToArray();

            var playground = SceneManager.GetSceneByPath(PlaygroundPath);
            bool opened = !playground.isLoaded;
            if (opened) playground = EditorSceneManager.OpenScene(PlaygroundPath, OpenSceneMode.Additive);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<RaceMode>(true))
                {
                    if (mode.GetType() != typeof(RaceMode)) continue; // the combat race has its own maps
                    var so = new SerializedObject(mode);
                    so.FindProperty("mapScene").stringValue = string.Empty;
                    var list = so.FindProperty("mapScenes");
                    list.arraySize = names.Count;
                    for (int i = 0; i < names.Count; i++) list.GetArrayElementAtIndex(i).stringValue = names[i];
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            if (opened) EditorSceneManager.CloseScene(playground, true);
            Debug.Log("[TrackGen] Race mode maps: " + string.Join(", ", names));
        }
    }
}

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
    /// The race mode's generated tracks (sketched as straights and arcs, closed exactly, one scene each under
    /// Maps/Map_Race_&lt;Key&gt;): Plains and Forest in the green country, Summit in the mountains,
    /// Marina and MarinaCoast by the sea (Gulf Night biome), two in the desert, two on an airport (RaceBiomes). About 2.7 km each, Marina 2.1.
    /// The scenes hold only the generator and its definition; the track is built as the scene loads. Building again only
    /// makes what is missing, so editor changes survive; Reset Race Mode Track puts one back to its layout.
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
        const string PineBiomePath = BiomesFolder + "/Biome_PineHills.asset";
        const string MeadowBiomePath = BiomesFolder + "/Biome_Meadow.asset";
        const string GulfBiomePath = CarParty.TrackGen.EditorTools.GulfNightKit.BiomePath;

        /// <summary>Far from the Playground's own ground.</summary>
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
            /// <summary>Crests and dips along the lap, the start straight and level ground (an airport's slabs) left flat: the big ones' height (m).</summary>
            public float roll;
            /// <summary>Bends lean in by this much (degrees), the tightest most.</summary>
            public float lean;
            /// <summary>Written turning right overall, driven the other way round: the first bend goes left.</summary>
            public bool mirrored;
        }

        static Seg S(float l, float r = 0f) => Seg.S(l, r);
        static Seg A(float radius, float deg, float r = 0f, float bank = 0f) => Seg.A(radius, deg, r, bank);

        // The first and last straights are the start straight's two halves: the line is between them, the grid behind it.
        static readonly Preset[] Presets =
        {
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
                // wide and fast over rolling land, two hairpins where the long straights end
                key = "Plains", name = "Ova Pisti", halfWidth = 7.5f, seed = 61, amplitude = 11f, scale = 540f, rockSlope = 40f,
                debris = 0.4f, biome = MeadowBiomePath, roll = 2.3f, lean = 4f,
                layout = new[]
                {
                    S(176), A(70, 85, 1), S(229, 4), A(120, -30, 1), S(89, 2), A(100, 45, 1), S(156, -5), A(20, 175, -1), S(65, 2),
                    A(65, -125, 1), S(208, -4), A(90, 35, -1), S(97, 3), A(60, 100, 1), S(93, 2), A(20, -170, 1), S(47, -2),
                    A(75, 150, -1), S(73, -1), A(55, 30), S(88, -2), A(80, 65), S(176),
                },
            },
            new()
            {
                // a mountain road: hairpin over hairpin up through the pines, down the far side; the first bend goes left
                key = "Forest", name = "Orman Halkası", halfWidth = 6f, seed = 71, amplitude = 24f, scale = 420f, rockSlope = 34f,
                debris = 0.7f, biome = PineBiomePath, roll = 1.9f, lean = 5f, mirrored = true,
                layout = new[]
                {
                    S(150), A(40, 80, 1), S(77, 4), A(50, -70, 1), S(42, 2), A(15, 170, 1), S(77, 6), A(15, -170, 1), S(105, 7),
                    A(50, 90, 1), S(134, 5), A(28, 150, 1), S(86, -3), A(45, -110, -1), S(97, -5), A(70, 100, -2), S(71, -4),
                    A(17, -165, -1), S(95, -5), A(36, 150, -1), S(198, -9), A(40, -45), S(64, 3), A(60, 95, 1), S(55, -3), A(45, 85),
                    S(150),
                },
            },
            new()
            {
                // esses, a long climb stacked in three hairpins between the mesas, then down through the canyon
                key = "DesertCanyon", name = "Kanyon Yolu", halfWidth = 6f, seed = 83, amplitude = 11f, scale = 260f, rockSlope = 33f,
                debris = 0.6f, roll = 1.9f, lean = 5f,
                layout = new[]
                {
                    S(150), A(45, 75), S(46, 1), A(35, -55, 1), S(28, 1), A(35, 65, 1), S(110, 6), A(16, 175, 1), S(81, 5), A(16, -172, 1),
                    S(224, 12), A(18, 165, 1), S(205, -10), A(60, -75, -2), S(129, -4), A(90, 75, -2), S(109, -2), A(45, -105, -1),
                    S(75, -2), A(35, 120, -1), S(267, -9), A(45, 92), S(150),
                },
            },
            new()
            {
                // flat out over the sand, left-handed: great loops and one hairpin, the road rising and falling with the dunes
                key = "DesertDunes", name = "Kumul Pisti", halfWidth = 7.5f, seed = 97, amplitude = 6f, scale = 300f, rockSlope = 60f,
                debris = 0.5f, roll = 2.9f, lean = 5f, mirrored = true,
                layout = new[]
                {
                    S(180), A(90, 95, 2), S(98, -2), A(140, -50, 1), S(148, 5), A(80, 135, 1), S(140, -4), A(110, -110, 1), S(47, 2),
                    A(18, 175, 1), S(92, -3), A(70, -95, -1), S(192, 5), A(50, 135, 1), S(139, -3), A(60, -80, 1), S(52, 2), A(70, 75, -1),
                    S(275, -6), A(90, 80, -1), S(180),
                },
            },
            new()
            {
                // the closed runway before the terminal, a double hairpin out on the field and back along the runway in use (RaceBiomes.Airport)
                key = "AirportTerminal", name = "Terminal Turu", halfWidth = 7f, seed = 12, amplitude = 17f, scale = 300f, rockSlope = 50f,
                debris = 0.35f, roll = 2.6f, lean = 3.5f,
                layout = new[]
                {
                    S(210), A(40, 135), S(162), A(45, -105), S(98), A(16, 172), S(106), A(16, -172), S(245), A(50, 80), S(143), A(45, 120),
                    S(260), A(45, -70), S(28), A(45, 80), S(41), A(40, -95), S(76), A(40, 135), S(28), A(45, 80), S(210),
                },
            },
            new()
            {
                // left-handed from beside the runway in use; one hairpin inside an open hangar, two more right after
                key = "AirportHangar", name = "Hangar Dönüşü", halfWidth = 6.5f, seed = 29, amplitude = 17f, scale = 300f, rockSlope = 50f,
                debris = 0.35f, roll = 2.6f, lean = 3.5f, mirrored = true,
                layout = new[]
                {
                    S(190), A(60, 95), S(193), A(45, -75), S(52), A(45, 110), S(271), A(35, 115), S(59), A(17, -180), S(96), A(70, 95),
                    S(128), A(16, 170), S(84), A(16, -170), S(246), A(45, 90), S(169), A(40, 75), S(67), A(35, -115), S(129), A(40, 65),
                    S(83), A(40, 85), S(190),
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
            new()
            {
                // left-handed along the sea: the promenade in short hops, two hairpins on the way out
                key = "MarinaCoast", name = "Sahil Yolu", halfWidth = 7f, seed = 67, amplitude = 6f, scale = 380f, rockSlope = 45f,
                debris = 0.3f, biome = GulfBiomePath, roll = 1.5f, lean = 3f, mirrored = true,
                layout = new[]
                {
                    S(200), A(45, 120), S(173), A(40, -50), S(47), A(40, 60), S(71), A(16, -170), S(125), A(60, 135), S(226), A(18, 170),
                    S(64), A(30, -115), S(110), A(30, 75), S(184), A(80, 80), S(169), A(45, -100), S(43), A(45, 50), S(67), A(40, 105),
                    S(200),
                },
            },
        };

        public static IEnumerable<string> SceneNames => Presets.Select(p => $"Map_Race_{p.key}");

        [MenuItem("Car Party/Track Generator/Build Race Mode Tracks")]
        static void BuildAllMenu()
        {
            if (!EditorUtility.DisplayDialog("Build Race Mode Tracks",
                    "Create whichever of the race's tracks (Map_Race_Plains, Map_Race_Summit, Map_Race_Marina...) is missing " +
                    "and make them the race's map list in the Playground and the build?\n\n" +
                    "A track that is already there is kept as it is, with every change made to it in the editor.", "Build", "Cancel"))
                return;
            BuildAll();
        }

        [MenuItem("Car Party/Track Generator/Reset Race Mode Track/Zirve Yolu (Summit)")]
        static void ResetSummit() => ResetMenu("Summit");

        [MenuItem("Car Party/Track Generator/Reset Race Mode Track/Ova Pisti (Plains)")]
        static void ResetPlains() => ResetMenu("Plains");

        [MenuItem("Car Party/Track Generator/Reset Race Mode Track/Orman Halkası (Forest)")]
        static void ResetForest() => ResetMenu("Forest");

        [MenuItem("Car Party/Track Generator/Reset Race Mode Track/Marina Gecesi (Marina)")]
        static void ResetMarina() => ResetMenu("Marina");

        [MenuItem("Car Party/Track Generator/Reset Race Mode Track/Sahil Yolu (MarinaCoast)")]
        static void ResetMarinaCoast() => ResetMenu("MarinaCoast");

        [MenuItem("Car Party/Track Generator/Reset Race Mode Track/Kanyon Yolu (DesertCanyon)")]
        static void ResetDesertCanyon() => ResetMenu("DesertCanyon");

        [MenuItem("Car Party/Track Generator/Reset Race Mode Track/Kumul Pisti (DesertDunes)")]
        static void ResetDesertDunes() => ResetMenu("DesertDunes");

        [MenuItem("Car Party/Track Generator/Reset Race Mode Track/Terminal Turu (AirportTerminal)")]
        static void ResetAirportTerminal() => ResetMenu("AirportTerminal");

        [MenuItem("Car Party/Track Generator/Reset Race Mode Track/Hangar Dönüşü (AirportHangar)")]
        static void ResetAirportHangar() => ResetMenu("AirportHangar");

        [MenuItem("Car Party/Track Generator/Add Pit And Grandstands To Race Tracks")]
        static void AddCircuitMenu()
        {
            if (!EditorUtility.DisplayDialog("Add Pit And Grandstands",
                    "Give the countryside race tracks (Plains, Forest, Summit) a pit lane with garages beside the start straight " +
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
                if (preset.biome == GulfBiomePath || RaceBiomes.Covers(preset.key)) continue;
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
            // definition holds shape, look and editor changes: written only when new or reset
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

            // an existing scene keeps its generator and materials; only re-pointed at the definition if it lost it
            var scene = SceneManager.GetSceneByPath(scenePath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            var generator = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<TrackGenerator>(true)).FirstOrDefault(g => g);
            string report;
            if (!generator)
                report = $"[TrackGen] {scenePath}: no Track Generator in it; left alone (delete the scene to have it made again).";
            else
            {
                bool repointed = generator.Definition != definition;
                if (repointed)
                {
                    generator.Definition = definition;
                    EditorUtility.SetDirty(generator);
                }
                bool changed = RaceLook.Apply(generator, preset.key) || repointed;
                TrackBuildResult built = null;
                if (fresh || reset)
                {
                    if (RaceBiomes.Covers(preset.key))
                    {
                        RaceBiomes.Apply(generator, preset.key);
                        changed = true;
                    }
                    built = generator.Generate();
                    if (changed) RaceBiomes.Dress(scene, generator, built, preset.key);
                }
                if (changed) EditorSceneManager.SaveScene(scene);
                report = built != null
                    ? Report(scenePath, definition, built)
                    : $"[TrackGen] {scenePath}: kept as it is (Reset Race Mode Track puts it back to its layout).";
            }
            if (opened) EditorSceneManager.CloseScene(scene, true);
            if (!generator || !(fresh || reset)) Debug.Log(report);
            return report;
        }

        /// <summary>The layout here, closed, as the definition's control points, with the land's settings for this track.</summary>
        static void ApplyLayout(TrackDefinition definition, Preset preset)
        {
            var layout = Close(preset.layout);
            var sketch = new TrackSketch(Vector3.zero, 0f, preset.halfWidth);
            int way = preset.mirrored ? -1 : 1;
            foreach (var s in layout)
                if (s.IsStraight)
                {
                    // points close enough to hold the crests
                    int pieces = preset.roll > 0f ? Mathf.Max(1, Mathf.RoundToInt(s.length / 24f)) : 1;
                    for (int k = 0; k < pieces; k++) sketch.Straight(s.length / pieces, s.rise / pieces);
                }
                else
                {
                    float bank = s.bank != 0f || preset.lean <= 0f ? s.bank : Mathf.Sign(s.degrees) * preset.lean * Mathf.Lerp(1f, 0.6f, (s.radius - 20f) / 80f);
                    sketch.Arc(s.radius, s.degrees * way, s.rise, bank * way);
                }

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
            if (preset.biome != null) definition.biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(preset.biome);
            // a venue biome wants its own land, bands and stands; the countryside ones get the circuit kit's pit and stands
            if (RaceBiomes.Covers(preset.key)) RaceBiomes.Configure(definition, preset.key);
            else if (preset.biome == GulfBiomePath) CarParty.TrackGen.EditorTools.GulfNightKit.ApplyTrackSettings(definition);
            else CarParty.TrackGen.EditorTools.GulfNightKit.ApplyCircuit(definition);
            if (preset.roll > 0f) Roll(definition, preset, layout);
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Lays long crests and dips (and shorter ones over them) along the lap, the same number of whole waves each so it closes.
        /// Nothing on the start straight, where the grid and the pit are, and nothing by a level pad: the road lies on those.
        /// </summary>
        static void Roll(TrackDefinition definition, Preset preset, Seg[] layout)
        {
            var points = definition.controlPoints;
            float lap = layout.Sum(s => s.Length), at = 0f;
            float before = layout[^1].length + 30f, after = layout[0].length + 30f;
            var random = new System.Random(preset.seed * 31 + 5);
            float Phase() => (float)random.NextDouble() * Mathf.PI * 2f;
            var waves = new[] { (high: 1f, n: Mathf.Round(lap / 245f), phase: Phase()), (high: 0.3f, n: Mathf.Round(lap / 118f), phase: Phase()) };
            var give = new float[points.Count];
            var apart = new float[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                if (i > 0) at += apart[i - 1] = Vector2.Distance(new Vector2(points[i].position.x, points[i].position.z), new Vector2(points[i - 1].position.x, points[i - 1].position.z));
                var p = new Vector2(points[i].position.x, points[i].position.z);
                float free = Mathf.SmoothStep(0f, 1f, Mathf.Min(at - after, lap - at - before) / 110f);
                float level = 1f;
                foreach (var zone in definition.terrain.flatZones) level = Mathf.Min(level, Mathf.SmoothStep(0f, 1f, (zone.DistanceTo(p) - 16f) / 75f));
                float high = 0f;
                foreach (var w in waves) high += w.high * Mathf.Sin(at / lap * w.n * Mathf.PI * 2f + w.phase);
                // mostly up from the plain: a dip deeper than the land round it holds water, and hides the next bend
                points[i].position.y = points[i].position.y * level + preset.roll * free * level * (high + 0.45f);
                // level by the pit's mouths too
                points[i].bank *= level * Mathf.Clamp01((Mathf.Min(at - after, lap - at - before) + 30f) / 40f);
                give[i] = free * level;
            }
            // a climb and a crest may add up to more than a road should have: no steeper than this, and no crest (1/m) so sharp
            // that a car at full speed leaves the road on it
            const float Steepest = 0.095f, Sharpest = 0.0021f;
            for (int round = 0; round < 1500; round++)
            {
                for (int i = 1; i < points.Count - 1; i++)
                {
                    float back = apart[i - 1], ahead = apart[i];
                    if (back <= 0f || ahead <= 0f) continue;
                    float over = (points[i].position.y - points[i - 1].position.y) / back - (points[i + 1].position.y - points[i].position.y) / ahead
                        - Sharpest * 0.5f * (back + ahead);
                    if (over <= 0f) continue;
                    if (give[i] > 0.05f) points[i].position.y -= 0.9f * over / (1f / back + 1f / ahead);
                    // the edge of the level part stays: the dip before or after it comes up
                    else if (give[i - 1] > 0f) points[i - 1].position.y += 0.5f * over * back;
                    else if (give[i + 1] > 0f) points[i + 1].position.y += 0.5f * over * ahead;
                }
                for (int i = 0; i < points.Count - 1; i++)
                {
                    float rise = points[i + 1].position.y - points[i].position.y, much = Mathf.Abs(rise) - Steepest * apart[i];
                    float both = give[i] + give[i + 1];
                    if (much <= 0f || both <= 0f) continue;
                    points[i].position.y += Mathf.Sign(rise) * much * give[i] / both;
                    points[i + 1].position.y -= Mathf.Sign(rise) * much * give[i + 1] / both;
                }
            }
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
            so.ApplyModifiedPropertiesWithoutUndo();
            if (asphalt) generator.SetBandMaterial(BandType.Asphalt, asphalt);
            CarParty.TrackGen.EditorTools.TrackGenMenu.FillMissingMaterials(generator);
            RaceLook.Apply(generator, preset.key); // the countryside tracks' own shaders over the shared placeholders
            if (RaceBiomes.Covers(preset.key)) RaceBiomes.Apply(generator, preset.key);
            var result = generator.Generate();
            RaceBiomes.Dress(scene, generator, result, preset.key);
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

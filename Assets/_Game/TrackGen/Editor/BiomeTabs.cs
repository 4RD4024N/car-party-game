using System;
using UnityEditor;
using UnityEngine;

namespace CarParty.TrackGen.EditorTools
{
    /// <summary>
    /// One tab per biome in the generator's inspector: what it is, its asset, and a button that puts it on the track with
    /// the land and band settings it is made for. A new biome is a new entry in <see cref="Kinds"/>.
    /// </summary>
    public static class BiomeTabs
    {
        public class Kind
        {
            public string title, path, blurb;
            public Func<TrackBiome> ensure;
            public Action<TrackDefinition> settings;
            public Func<string> problem; // why it cannot be made yet, or null
        }

        public static readonly Kind[] Kinds =
        {
            new()
            {
                title = "Pine Hills", path = TrackGenMenu.PineBiomePath,
                blurb = "Rolling hills under pine and spruce forest, boulders on the slopes, gravel traps at slow corners.",
                ensure = TrackGenMenu.DefaultBiome, settings = d => Countryside(d, amplitude: 28f, scale: 420f),
            },
            new()
            {
                title = "Meadow", path = TrackGenMenu.MeadowBiomePath,
                blurb = "Open grassland, gentle and wide, the pines thinned to clumps.",
                ensure = TrackGenMenu.MeadowBiome, settings = d => Countryside(d, amplitude: 10f, scale: 520f),
            },
            new()
            {
                title = "Gulf Night", path = GulfNightKit.BiomePath,
                blurb = "A floodlit marina circuit at dusk: masts of floodlights round the lap, tent-roofed grandstands full of " +
                        "fans, a pit lane with its garages and engineers' stands on the start straight, teal painted asphalt " +
                        "run-off instead of gravel, paving and sand with palms beyond, yachts in the water and a lit skyline.",
                ensure = () => GulfNightKit.Ensure(), settings = GulfNightKit.ApplyTrackSettings,
                problem = () => GulfNightKit.ModelsPresent ? null
                    : $"Its models are not built yet. Run Blender once:\nBlender -b -P {GulfNightKit.BlenderScript}",
            },
        };

        static int tab = -1;
        static bool showAsset;
        static Editor biomeEditor;

        public static int IndexOf(TrackBiome biome)
        {
            if (!biome) return -1;
            string path = AssetDatabase.GetAssetPath(biome);
            return Array.FindIndex(Kinds, k => k.path == path);
        }

        /// <summary>The biome tabs; true when the track must be built again, land and all.</summary>
        public static bool Draw(TrackGenerator generator)
        {
            var definition = generator.Definition;
            if (!definition) return false;
            int current = IndexOf(definition.biome);
            if (tab < 0) tab = Mathf.Max(0, current);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Biome", EditorStyles.boldLabel);
            var titles = Array.ConvertAll(Kinds, k => k.title);
            if (current >= 0) titles[current] += " ✓";
            tab = GUILayout.Toolbar(Mathf.Clamp(tab, 0, Kinds.Length - 1), titles);
            var kind = Kinds[tab];
            EditorGUILayout.HelpBox(kind.blurb, MessageType.None);

            bool rebuild = false;
            string problem = kind.problem?.Invoke();
            if (problem != null)
            {
                EditorGUILayout.HelpBox(problem, MessageType.Warning);
                return false;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (current == tab)
                {
                    if (GUILayout.Button(new GUIContent("Re-apply Its Settings", "Land shape, bands and stands as this biome wants them.")))
                        rebuild = Use(definition, kind);
                }
                else if (GUILayout.Button($"Use {kind.title} On This Track", GUILayout.Height(24)))
                    rebuild = Use(definition, kind);
                if (kind.path == GulfNightKit.BiomePath &&
                    GUILayout.Button(new GUIContent("Rebuild Kit", "Materials, textures and the biome asset made again from the models."),
                        GUILayout.Width(90)))
                {
                    GulfNightKit.Ensure(rebuild: true);
                    rebuild = current == tab;
                }
            }

            // countryside: the Gulf Night pit buildings and curved grandstands, without the rest of its venue
            if (current == tab && kind.path != GulfNightKit.BiomePath && GulfNightKit.ModelsPresent)
            {
                bool has = definition.circuit && definition.pit != null && definition.pit.enabled;
                bool want = EditorGUILayout.ToggleLeft(new GUIContent("Pit Lane And Grandstands",
                    "A pit lane with its garages beside the start straight, and grandstands following the barrier round the slow " +
                    "corners (the circuit kit). Move the pit with its handle in the scene."), has);
                if (want != has)
                {
                    Undo.RecordObject(definition, "Pit Lane And Grandstands");
                    if (want) GulfNightKit.ApplyCircuit(definition);
                    else
                    {
                        definition.circuit = null;
                        if (definition.pit != null) definition.pit.enabled = false;
                    }
                    EditorUtility.SetDirty(definition);
                    rebuild = true;
                }
            }

            var asset = AssetDatabase.LoadAssetAtPath<TrackBiome>(kind.path);
            if (asset)
            {
                showAsset = EditorGUILayout.Foldout(showAsset, $"{kind.title} biome asset", true);
                if (showAsset)
                {
                    using (new EditorGUI.IndentLevelScope())
                    {
                        EditorGUI.BeginChangeCheck();
                        Editor.CreateCachedEditor(asset, null, ref biomeEditor);
                        biomeEditor.OnInspectorGUI();
                        if (EditorGUI.EndChangeCheck() && current == tab) rebuild = true;
                    }
                }
            }
            return rebuild;
        }

        static bool Use(TrackDefinition definition, Kind kind)
        {
            var biome = kind.ensure();
            if (!biome) return false;
            Undo.RecordObject(definition, $"Use {kind.title} Biome");
            definition.biome = biome;
            kind.settings?.Invoke(definition);
            EditorUtility.SetDirty(definition);
            return true;
        }

        /// <summary>Countryside: the generator's own defaults for land and bands, hills of this size.</summary>
        static void Countryside(TrackDefinition definition, float amplitude, float scale)
        {
            definition.terrain ??= new TrackTerrainSettings();
            var plain = new TrackTerrainSettings();
            var t = definition.terrain;
            t.amplitude = amplitude;
            t.scale = scale;
            t.heightOffset = plain.heightOffset;
            t.erosion = plain.erosion;
            t.rockSlope = plain.rockSlope;
            t.dirtAroundBarrier = plain.dirtAroundBarrier;
            t.platform = plain.platform;
            t.blend = plain.blend;
            t.maxSlope = plain.maxSlope;
            definition.bands ??= new TrackBandSettings();
            var bands = new TrackBandSettings();
            definition.bands.grassWidth = bands.grassWidth;
            definition.bands.pavedApron = bands.pavedApron;
            definition.bands.asphaltRunoffAboveSpeed = bands.asphaltRunoffAboveSpeed;
            definition.bands.kerbWidth = bands.kerbWidth;
            definition.trackside ??= new TracksideSettings();
            var trackside = new TracksideSettings();
            definition.trackside.grandstandRows = trackside.grandstandRows;
            definition.trackside.grandstandBelowSpeed = trackside.grandstandBelowSpeed;
        }
    }
}

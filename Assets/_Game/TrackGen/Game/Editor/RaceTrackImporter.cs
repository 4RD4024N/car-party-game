using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace CarParty.TrackGen.Game.EditorTools
{
    /// <summary>
    /// Brings one of the game's modelled race tracks into the generator: reads its centre line from the scene's
    /// RaceTrackSet (world space, in driving order, already fitted to the model when the scene was built), starts it at the
    /// start gate, fits control points to it and makes a definition and a generator from them, at the same place in the world.
    /// The scene file is read as text, not opened, so nothing open in the editor is touched.
    /// </summary>
    public class RaceTrackImporter : EditorWindow
    {
        const string MapsFolder = "Assets/_Game/Scenes/Maps";
        const string TracksFolder = "Assets/_Game/TrackGen/Tracks";

        string[] scenes = System.Array.Empty<string>();
        int chosen;
        float tolerance = 1f;
        float maxSpacing = 60f;
        float halfWidth; // 0: from the scene's gates

        [MenuItem("Car Party/Track Generator/Import Race Track...")]
        static void Open() => GetWindow<RaceTrackImporter>(true, "Import Race Track").Find();

        void Find()
        {
            scenes = Directory.Exists(MapsFolder)
                ? Directory.GetFiles(MapsFolder, "*.unity").Select(p => p.Replace('\\', '/'))
                    .Where(p => File.ReadAllText(p).Contains("gatePathIndex:")).OrderBy(p => p).ToArray()
                : System.Array.Empty<string>();
            chosen = Mathf.Clamp(chosen, 0, Mathf.Max(0, scenes.Length - 1));
        }

        void OnGUI()
        {
            EditorGUILayout.HelpBox("A modelled race track's centre line becomes control points; the generator then builds its " +
                                    "road, bands, barriers, land and race data afresh. The new generator stands at the world origin, " +
                                    "so the track lands where the original is.", MessageType.None);
            if (scenes.Length == 0)
            {
                EditorGUILayout.HelpBox($"No race scenes with a centre line in {MapsFolder}.", MessageType.Info);
                if (GUILayout.Button("Look Again")) Find();
                return;
            }
            chosen = EditorGUILayout.Popup("Race Scene", chosen, scenes.Select(Path.GetFileNameWithoutExtension).ToArray());
            tolerance = EditorGUILayout.Slider(new GUIContent("Tolerance (m)", "How far the fitted spline may stray from the original line."), tolerance, 0.2f, 5f);
            maxSpacing = EditorGUILayout.Slider(new GUIContent("Max Spacing (m)", "No two control points further apart than this."), maxSpacing, 15f, 150f);
            halfWidth = EditorGUILayout.Slider(new GUIContent("Half Width (m)", "0: from the original's gates."), halfWidth, 0f, 12f);
            EditorGUILayout.Space();
            if (GUILayout.Button("Import", GUILayout.Height(28))) Import(scenes[chosen]);
        }

        void Import(string scenePath)
        {
            if (!Read(scenePath, out var line, out float width, out string name))
            {
                EditorUtility.DisplayDialog("Import Race Track", $"No centre line could be read from {scenePath}.", "OK");
                return;
            }
            float half = halfWidth > 0f ? halfWidth : width;
            var fit = CentreLineFitter.Fit(line, true, tolerance, maxSpacing);

            var definition = CreateInstance<TrackDefinition>();
            definition.closed = true;
            definition.controlPoints = fit.points.Select(p => new TrackControlPoint(p, half)).ToList();
            if (!AssetDatabase.IsValidFolder(TracksFolder)) AssetDatabase.CreateFolder("Assets/_Game/TrackGen", "Tracks");
            string sceneName = Path.GetFileNameWithoutExtension(scenePath);
            string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{TracksFolder}/{sceneName}_Imported.asset");
            AssetDatabase.CreateAsset(definition, assetPath);
            AssetDatabase.SaveAssets();

            var go = new GameObject($"Track Generator ({name})");
            Undo.RegisterCreatedObjectUndo(go, "Import Race Track");
            var generator = go.AddComponent<TrackGenerator>();
            generator.Definition = definition;
            go.AddComponent<TrackDriveSurfaces>();
            var race = go.AddComponent<TrackRaceSetup>();
            var so = new SerializedObject(race);
            so.FindProperty("trackName").stringValue = name;
            so.ApplyModifiedPropertiesWithoutUndo();
            CarParty.TrackGen.EditorTools.TrackGenMenu.FillMissingMaterials(generator);
            var result = generator.Generate();
            Selection.activeGameObject = go;

            Debug.Log($"[TrackGen] {name}: {line.Count} centre-line points → {fit.points.Count} control points " +
                      $"(within {fit.maxDeviation:0.00} m after {fit.iterations} refinements), half-width {half:0.0} m; " +
                      $"{result.issues.Count(i => i.severity == TrackIssueSeverity.Error)} errors, " +
                      $"{result.issues.Count(i => i.severity == TrackIssueSeverity.Warning)} warnings.");
        }

        static readonly Regex PathBlock = new(@"\n(\s*)path:\s*\n((?:\1- \{x: [^}]*\}\s*\n)+)");
        static readonly Regex Point = new(@"\{x: ([-\d.eE+]+), y: ([-\d.eE+]+), z: ([-\d.eE+]+)\}");
        static readonly Regex GateIndexBlock = new(@"\n(\s*)gatePathIndex:\s*\n((?:\1- -?\d+\s*\n)+)");
        static readonly Regex WidthBlock = new(@"\n(\s*)gateHalfWidths:\s*\n((?:\1- [-\d.eE+]+\s*\n)+)");
        static readonly Regex NameLine = new(@"\n\s*- name: (.+)\n\s*gates:");

        /// <summary>
        /// The scene's first track: its centre line started at the start gate, a road half-width from its gates (their pillars
        /// stand just past the road's edge: the median, less a margin), and its name.
        /// </summary>
        public static bool Read(string scenePath, out List<Vector3> line, out float halfWidth, out string name)
        {
            line = new List<Vector3>();
            halfWidth = 6f;
            name = Path.GetFileNameWithoutExtension(scenePath);
            if (!File.Exists(scenePath)) return false;
            string text = File.ReadAllText(scenePath).Replace("\r\n", "\n");

            var path = PathBlock.Match(text);
            if (!path.Success) return false;
            foreach (Match m in Point.Matches(path.Groups[2].Value))
                line.Add(new Vector3(F(m.Groups[1].Value), F(m.Groups[2].Value), F(m.Groups[3].Value)));
            if (line.Count < 4) return false;

            var gates = GateIndexBlock.Match(text);
            if (gates.Success)
            {
                var first = Regex.Match(gates.Groups[2].Value, @"- (-?\d+)");
                int start = first.Success ? int.Parse(first.Groups[1].Value) : 0;
                if (start > 0 && start < line.Count) line = line.Skip(start).Concat(line.Take(start)).ToList();
            }

            var widths = WidthBlock.Match(text);
            if (widths.Success)
            {
                var values = Regex.Matches(widths.Groups[2].Value, @"- ([-\d.eE+]+)").Select(m => F(m.Groups[1].Value)).OrderBy(v => v).ToList();
                if (values.Count > 0) halfWidth = Mathf.Clamp(values[values.Count / 2] - 1.5f, 4.5f, 10f);
            }

            var named = NameLine.Match(text);
            if (named.Success) name = named.Groups[1].Value.Trim().Trim('"');
            return true;
        }

        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    }
}

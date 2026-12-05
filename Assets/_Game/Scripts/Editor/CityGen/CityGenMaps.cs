using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CarParty.CityGen;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Where generated cities live and how they join the modes. Hırsız Polis: a scene of its own (Maps/Map_Cops_Gen_&lt;Key&gt;) holding
    /// only a <see cref="CityGenerator"/> that builds the city as it loads; the cops maps' upkeep puts every such scene in the mode's
    /// list and the build. Trafikte Saklambaç: the definition in the Playground mode's generatedCities, built in code each round.
    /// The map's name goes into the language tables (map.&lt;scene&gt;).
    /// </summary>
    public static class CityGenMaps
    {
        public const string DefinitionsFolder = "Assets/_Game/CityGen/Maps";
        const string ScenesFolder = "Assets/_Game/Scenes/Maps";
        const string PlaygroundPath = "Assets/_Game/Scenes/Playground.unity";
        const string LootBagPath = "Assets/_Game/Art/Props/LootBag.fbx";
        static readonly string[] LocTables = { "Assets/_Game/Resources/Loc/tr.json", "Assets/_Game/Resources/Loc/en.json" };

        /// <summary>Far from the Playground's own ground, as the other map scenes are.</summary>
        public static readonly Vector3 WorldPosition = new(4000f, 0f, 4000f);

        public static GameObject LootBag => AssetDatabase.LoadAssetAtPath<GameObject>(LootBagPath);

        public static string SceneName(CityMapDefinition definition) => PrototypeBuilder.GeneratedCopsPrefix + definition.Key;

        static string ScenePath(CityMapDefinition definition) => $"{ScenesFolder}/{SceneName(definition)}.unity";

        public static IEnumerable<CityMapDefinition> All() =>
            AssetDatabase.FindAssets("t:" + nameof(CityMapDefinition))
                .Select(g => AssetDatabase.LoadAssetAtPath<CityMapDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(d => d)
                .OrderBy(d => d.name, System.StringComparer.Ordinal);

        public static CityMapDefinition Create()
        {
            EnsureFolder(DefinitionsFolder);
            var definition = ScriptableObject.CreateInstance<CityMapDefinition>();
            definition.seed = Random.Range(1, 999999);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{DefinitionsFolder}/City_{All().Count() + 1:00}.asset");
            definition.displayName = "Şehir " + Path.GetFileNameWithoutExtension(path).Replace("City_", "");
            AssetDatabase.CreateAsset(definition, path);
            AssetDatabase.SaveAssets();
            return definition;
        }

        public static CityMapDefinition Duplicate(CityMapDefinition source)
        {
            EnsureFolder(DefinitionsFolder);
            var copy = Object.Instantiate(source);
            copy.displayName = source.Title + " 2";
            string path = AssetDatabase.GenerateUniqueAssetPath($"{DefinitionsFolder}/{source.name}.asset");
            AssetDatabase.CreateAsset(copy, path);
            AssetDatabase.SaveAssets();
            return copy;
        }

        public static bool InCops(CityMapDefinition definition) => definition && File.Exists(ScenePath(definition));

        public static bool InTraffic(CityMapDefinition definition)
        {
            if (!definition || !File.Exists(PlaygroundPath)) return false;
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(definition));
            return !string.IsNullOrEmpty(guid) && File.ReadAllText(PlaygroundPath).Contains("guid: " + guid);
        }

        // ---------- Hırsız Polis ----------

        public static string AddToCops(CityMapDefinition definition)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "Vazgeçildi.";
            string path = ScenePath(definition);
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened)
                scene = File.Exists(path)
                    ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive)
                    : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var generator = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<CityGenerator>(true)).FirstOrDefault(g => g);
            if (!generator)
            {
                var go = new GameObject($"City Generator ({definition.Title})");
                SceneManager.MoveGameObjectToScene(go, scene);
                go.transform.position = WorldPosition;
                generator = go.AddComponent<CityGenerator>();
            }
            generator.Definition = definition;
            generator.BuildOnLoad = true; // the scene keeps only the generator
            generator.SetLootBag(LootBag, PrototypeBuilder.CityPaletteMaterial());
            generator.gameObject.name = $"City Generator ({definition.Title})";
            EditorUtility.SetDirty(generator);
            // what an open scene shows was built from it: not saved (DontSave), so the scene stays this one object
            var built = generator.transform.Find(CityGenerator.GeneratedRootName);
            if (built) generator.Clear();
            EditorSceneManager.SaveScene(scene, path);
            if (opened) EditorSceneManager.CloseScene(scene, true);

            WriteName(SceneName(definition), definition.Title);
            PrototypeBuilder.RegisterCopsMapsNow();
            var layout = CityLayoutPlanner.Plan(definition);
            return $"{definition.Title} Hırsız Polis'te ({SceneName(definition)}): {layout.copSpawns.Count} polis / {layout.robberSpawns.Count} hırsız başlangıcı, " +
                   $"{layout.loot.Count} ganimet, {layout.escapes.Count} kaçış." + (layout.warnings.Count > 0 ? " Uyarı: " + string.Join(" ", layout.warnings) : "");
        }

        public static string RemoveFromCops(CityMapDefinition definition)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "Vazgeçildi.";
            string path = ScenePath(definition);
            var scene = SceneManager.GetSceneByPath(path);
            if (scene.isLoaded && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.DeleteAsset(path);
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(b => b.path != path).ToArray();
            RemoveName(SceneName(definition));
            PrototypeBuilder.RegisterCopsMapsNow();
            return $"{definition.Title} Hırsız Polis'ten çıkarıldı.";
        }

        // ---------- Trafikte Saklambaç ----------

        public static string AddToTraffic(CityMapDefinition definition) =>
            EditTraffic(list =>
            {
                if (!list.Contains(definition)) list.Add(definition);
            }, $"{definition.Title} Trafikte Saklambaç'ta.");

        public static string RemoveFromTraffic(CityMapDefinition definition) =>
            EditTraffic(list => list.RemoveAll(d => d == definition || !d), $"{definition.Title} Trafikte Saklambaç'tan çıkarıldı.");

        static string EditTraffic(System.Action<List<CityMapDefinition>> change, string done)
        {
            if (!File.Exists(PlaygroundPath)) return "Playground sahnesi yok.";
            var playground = SceneManager.GetSceneByPath(PlaygroundPath);
            bool opened = !playground.isLoaded;
            if (opened) playground = EditorSceneManager.OpenScene(PlaygroundPath, OpenSceneMode.Additive);
            int found = 0;
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<TrafficHuntMode>(true))
                {
                    var so = new SerializedObject(mode);
                    var property = so.FindProperty("generatedCities");
                    var list = new List<CityMapDefinition>();
                    for (int i = 0; i < property.arraySize; i++)
                        list.Add(property.GetArrayElementAtIndex(i).objectReferenceValue as CityMapDefinition);
                    change(list);
                    property.arraySize = list.Count;
                    for (int i = 0; i < list.Count; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
                    so.ApplyModifiedPropertiesWithoutUndo();
                    found++;
                }
            if (found > 0)
            {
                EditorSceneManager.MarkSceneDirty(playground);
                EditorSceneManager.SaveScene(playground);
            }
            if (opened) EditorSceneManager.CloseScene(playground, true);
            return found > 0 ? done : "Playground'da Trafikte Saklambaç modu bulunamadı.";
        }

        // ---------- names in the language tables ----------

        static void WriteName(string scene, string title)
        {
            string key = "map." + scene;
            string line = $"  \"{key}\": \"{Escape(title)}\"";
            foreach (var path in LocTables)
            {
                if (!File.Exists(path)) continue;
                string text = File.ReadAllText(path);
                string newline = text.Contains("\r\n") ? "\r\n" : "\n";
                var existing = new Regex("^[ \\t]*\"" + Regex.Escape(key) + "\"\\s*:\\s*\"(?:[^\"\\\\]|\\\\.)*\"", RegexOptions.Multiline);
                if (existing.IsMatch(text)) text = existing.Replace(text, line, 1);
                else
                {
                    int close = text.LastIndexOf('}');
                    if (close < 0) continue;
                    int last = close - 1;
                    while (last >= 0 && char.IsWhiteSpace(text[last])) last--;
                    string comma = last >= 0 && text[last] != '{' ? "," : "";
                    text = text.Substring(0, last + 1) + comma + newline + line + newline + text.Substring(close);
                }
                File.WriteAllText(path, text);
                AssetDatabase.ImportAsset(path);
            }
        }

        static void RemoveName(string scene)
        {
            string key = "map." + scene;
            foreach (var path in LocTables)
            {
                if (!File.Exists(path)) continue;
                string newline = File.ReadAllText(path).Contains("\r\n") ? "\r\n" : "\n";
                var lines = File.ReadAllLines(path).ToList();
                int index = lines.FindIndex(l => l.TrimStart().StartsWith("\"" + key + "\""));
                if (index < 0) continue;
                bool hadComma = lines[index].TrimEnd().EndsWith(",");
                lines.RemoveAt(index);
                // it was the last entry: the one before it loses its comma
                if (!hadComma)
                    for (int i = index - 1; i >= 0; i--)
                    {
                        string t = lines[i].TrimEnd();
                        if (t.Length == 0) continue;
                        if (t.EndsWith(",")) lines[i] = t.Substring(0, t.Length - 1);
                        break;
                    }
                File.WriteAllText(path, string.Join(newline, lines) + newline);
                AssetDatabase.ImportAsset(path);
            }
        }

        static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");

        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}

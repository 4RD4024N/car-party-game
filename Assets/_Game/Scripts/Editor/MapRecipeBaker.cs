using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CarParty.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Writes a <see cref="MapRecipe"/> for every map scene that is built on load: which definition its generator holds, so the game can start
    /// on the map before the scene is there. Read from the scene files; run before every build, and by -executeMethod ...MapRecipeBaker.Bake.
    /// </summary>
    public class MapRecipeBaker : IPreprocessBuildWithReport
    {
        const string Scenes = "Assets/_Game/Scenes/Maps", Resource = "Assets/_Game/Resources/MapRecipes";
        static readonly string[] Generators = { "CarParty.TrackGen.TrackGenerator", "CarParty.CombatGen.CombatTrackGenerator", "CarParty.Cities.Game.CityMap", "CarParty.FrontGen.FrontGenerator" };

        public int callbackOrder => -50;
        public void OnPreprocessBuild(BuildReport report) => Bake();

        /// <summary>The definition the scene's generator builds on load; null when the scene has none.</summary>
        public static ScriptableObject DefinitionIn(string scenePath)
        {
            foreach (string part in Regex.Split(File.ReadAllText(scenePath), "^--- ", RegexOptions.Multiline))
            {
                if (!part.Contains("MonoBehaviour:") || Regex.IsMatch(part, @"^  buildOnLoad: 0", RegexOptions.Multiline)) continue;
                var script = Regex.Match(part, @"m_Script: \{fileID: \d+, guid: (\w+)");
                var definition = Regex.Match(part, @"^  definition: \{fileID: \d+, guid: (\w+)", RegexOptions.Multiline);
                if (!script.Success || !definition.Success) continue;
                var type = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(script.Groups[1].Value))?.GetClass();
                if (type != null && Generators.Contains(type.FullName)) return AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(definition.Groups[1].Value));
            }
            return null;
        }

        public static string[] MapScenes => Directory.GetFiles(Scenes, "*.unity").Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToArray();

        public static MapRecipe RecipeOf(string scenePath) => AssetDatabase.LoadAssetAtPath<MapRecipe>($"{Resource}/{Path.GetFileNameWithoutExtension(scenePath)}.asset");

        [MenuItem("Car Party/Maps/Map Recipes")]
        public static void Bake()
        {
            Directory.CreateDirectory(Resource);
            int written = 0;
            foreach (string scene in MapScenes)
            {
                var definition = DefinitionIn(scene);
                var recipe = RecipeOf(scene);
                if (recipe ? recipe.definition == definition : !definition) continue;
                if (!recipe) AssetDatabase.CreateAsset(recipe = ScriptableObject.CreateInstance<MapRecipe>(), $"{Resource}/{Path.GetFileNameWithoutExtension(scene)}.asset");
                recipe.definition = definition;
                EditorUtility.SetDirty(recipe);
                AssetDatabase.SaveAssetIfDirty(recipe);
                written++;
            }
            Debug.Log($"[MapRecipes] {written} written, {MapScenes.Count(s => RecipeOf(s))} maps can be worked out ahead.");
        }
    }
}

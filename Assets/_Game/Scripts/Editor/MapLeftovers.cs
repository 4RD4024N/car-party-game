using System.Linq;
using CarParty.Dev;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;

namespace CarParty.EditorTools
{
    /// <summary>Opens maps one after another, leaves each and lists what of it stays in memory: output/perf/map-leftovers.txt.
    /// -maps Race_Summit,Cops_Gen_Kiyi. Shows what the builders hold; what only play holds is in the PerfLog.</summary>
    static class MapLeftovers
    {
        static void Batch()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-maps");
            string[] maps = (at >= 0 ? args[at + 1] : "Lobby,Race_Summit,Combat_Gen_Meadow,Cops_Gen_Kiyi").Split(',');
            var text = new System.Text.StringBuilder();
            void Free(string label, bool full)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Cars.CarLodTable.Release();
                Cars.CarVisuals.ForgetWheels();
                System.GC.Collect();
                EditorUtility.UnloadUnusedAssetsImmediate(true);
                var meshes = Resources.FindObjectsOfTypeAll<Mesh>();
                text.AppendLine($"== {label}: meshes {meshes.Length}, {meshes.Sum(m => Profiler.GetRuntimeMemorySizeLong(m)) / 1048576f:0.0} MB");
                if (full) text.AppendLine(HeldAssets.Report());
            }
            Free("before", true);
            foreach (string map in maps)
            {
                string path = AssetDatabase.FindAssets("t:Scene Map_" + map).Select(AssetDatabase.GUIDToAssetPath).First(p => p.EndsWith("/Map_" + map + ".unity"));
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var build = b ? b.GetType().GetMethods().FirstOrDefault(m => m.Name == (b.GetType().Name == "CityMap" ? "Build" : "Generate") && m.GetParameters().All(p => p.IsOptional)) : null;
                    build?.Invoke(b, build.GetParameters().Select(p => p.DefaultValue).ToArray());
                }
                var there = Resources.FindObjectsOfTypeAll<Mesh>();
                text.AppendLine($"-- {map} open: meshes {there.Length}, {there.Sum(m => Profiler.GetRuntimeMemorySizeLong(m)) / 1048576f:0.0} MB");
                text.AppendLine(HeldAssets.Report(14));
                Free("after " + map, true);
            }
            System.IO.Directory.CreateDirectory("output/perf");
            System.IO.File.WriteAllText("output/perf/map-leftovers.txt", text.ToString());
        }
    }
}

using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Windows build of every enabled build scene: Car Party → Build Windows, or batch mode with -buildPath.</summary>
    public static class DevBuild
    {
        const string DefaultFolder = "Builds/Windows";

        [MenuItem("Car Party/Build Windows", priority = 60)]
        public static void BuildWindows()
        {
            var args = System.Environment.GetCommandLineArgs();
            int index = System.Array.IndexOf(args, "-buildPath");
            string folder = index >= 0 && index + 1 < args.Length ? args[index + 1] : DefaultFolder;

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Path.Combine(folder, "CarParty.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[CarParty] Build {report.summary.result}: {options.locationPathName}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}

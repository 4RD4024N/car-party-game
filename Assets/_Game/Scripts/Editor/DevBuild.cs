using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Windows build of every enabled scene; batch mode takes -buildPath.</summary>
    public static class DevBuild
    {
        const string DefaultFolder = "Builds/Windows";

        [MenuItem("Car Party/Build Windows", priority = 60)]
        public static void BuildWindows()
        {
            MapOccluderBaker.BakeIfOutOfDate();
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

        const string PlayFolder = "Builds/Play";
        const string PlayExe = "FenderBender.exe";

        /// <summary>The build that goes to players: no development build (no dev overlay, profiler or perf logs), into a
        /// clean folder, without the files that are not to ship, then zipped next to it ready to send</summary>
        [MenuItem("Car Party/Build For Play", priority = 61)]
        public static void BuildForPlay()
        {
            MapOccluderBaker.BakeIfOutOfDate();
            // a clean folder: files of an older build must not ride along
            if (Directory.Exists(PlayFolder)) Directory.Delete(PlayFolder, true);
            Directory.CreateDirectory(PlayFolder);

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Path.Combine(PlayFolder, PlayExe),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            // C# as native code for players; the dev build stays on Mono, which builds sooner
            var windows = UnityEditor.Build.NamedBuildTarget.Standalone;
            var backend = PlayerSettings.GetScriptingBackend(windows);
            var stripping = PlayerSettings.GetManagedStrippingLevel(windows);
            BuildReport report;
            try
            {
                PlayerSettings.SetScriptingBackend(windows, ScriptingImplementation.IL2CPP);
                // MapLinks and others find types by name: our own code must not be stripped
                PlayerSettings.SetManagedStrippingLevel(windows, ManagedStrippingLevel.Minimal);
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                PlayerSettings.SetScriptingBackend(windows, backend);
                PlayerSettings.SetManagedStrippingLevel(windows, stripping);
                AssetDatabase.SaveAssets();
            }
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[CarParty] Build For Play {report.summary.result}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            // debug symbols and generated code Unity leaves next to the game, marked by Unity itself as not to ship
            // ("..._DoNotShip", "..._ButDontShipItWithYourGame")
            foreach (var mark in new[] { "*DoNotShip*", "*DontShip*" })
                foreach (var dir in Directory.GetDirectories(PlayFolder, mark, SearchOption.TopDirectoryOnly))
                    Directory.Delete(dir, true);

            string zip = Path.Combine("Builds", $"FenderBender-{System.DateTime.Now:yyyy-MM-dd-HHmm}.zip");
            if (File.Exists(zip)) File.Delete(zip);
            System.IO.Compression.ZipFile.CreateFromDirectory(PlayFolder, zip, System.IO.Compression.CompressionLevel.Optimal, false);
            long mb = new FileInfo(zip).Length / (1024 * 1024);
            Debug.Log($"[CarParty] Build For Play ready: {Path.GetFullPath(PlayFolder)} (zip: {Path.GetFullPath(zip)}, {mb} MB)");
            if (!Application.isBatchMode) EditorUtility.RevealInFinder(zip);
        }
    }
}

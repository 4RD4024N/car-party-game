using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>The build Dev.FrameBench measures: native code as players get, a development build for the timers, and a name of its own so
    /// that its settings and saves are not the player's. <c>-batchmode -executeMethod CarParty.EditorTools.FrameBenchBuild.Batch -quit</c></summary>
    static class FrameBenchBuild
    {
        const string Exe = "Builds/Bench/FrameBench.exe";

        static void Batch()
        {
            var windows = NamedBuildTarget.Standalone;
            string name = PlayerSettings.productName;
            var backend = PlayerSettings.GetScriptingBackend(windows);
            var stripping = PlayerSettings.GetManagedStrippingLevel(windows);
            BuildReport report;
            try
            {
                PlayerSettings.productName = name + " bench";
                PlayerSettings.SetScriptingBackend(windows, ScriptingImplementation.IL2CPP);
                PlayerSettings.SetManagedStrippingLevel(windows, ManagedStrippingLevel.Minimal);
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = Exe,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.Development,
                });
            }
            finally
            {
                PlayerSettings.productName = name;
                PlayerSettings.SetScriptingBackend(windows, backend);
                PlayerSettings.SetManagedStrippingLevel(windows, stripping);
                AssetDatabase.SaveAssets();
            }
            Debug.Log($"[FrameBench] Build {report.summary.result} in {report.summary.totalTime:mm\\:ss}: {Exe}");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}

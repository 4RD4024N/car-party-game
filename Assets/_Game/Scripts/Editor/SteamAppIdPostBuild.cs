using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Copies steam_appid.txt next to standalone builds so they run outside Steam during development.
    /// Remove this once the game ships through Steam with its own App ID.
    /// </summary>
    public class SteamAppIdPostBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (target != BuildTarget.StandaloneWindows64 && target != BuildTarget.StandaloneWindows &&
                target != BuildTarget.StandaloneLinux64 && target != BuildTarget.StandaloneOSX)
                return;

            const string source = "steam_appid.txt";
            if (!File.Exists(source)) return;

            string outputPath = report.summary.outputPath;
            string directory = Directory.Exists(outputPath) ? outputPath : Path.GetDirectoryName(outputPath);
            File.Copy(source, Path.Combine(directory, source), true);
            Debug.Log($"[CarParty] Copied {source} to {directory}");
        }
    }
}

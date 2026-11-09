using System.IO;
using CarParty.Cars;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.Editor
{
    /// <summary>Switch all saved cars together, including the unpacked Playground car.</summary>
    public static class DrivingVersionMenu
    {
        static readonly Regex VersionField = new(
            @"(?m)(  m_EditorClassIdentifier: CarParty.Runtime::CarParty.Cars.CarController\r?\n  useSimPhysics: [01]\r?\n)(?:  drivingVersion: [01]\r?\n)?");

        [MenuItem("Car Party/Cars/Driving/Use V1 (Original)")]
        public static void UseV1() => SetVersion(0);

        [MenuItem("Car Party/Cars/Driving/Use V2 (chillDrift)")]
        public static void UseV2() => SetVersion(1);

        [MenuItem("Car Party/Cars/Driving/Use V1 (Original)", true)]
        [MenuItem("Car Party/Cars/Driving/Use V2 (chillDrift)", true)]
        static bool CanSwitch() => EditorApplication.isPlaying || !EditorApplication.isPlayingOrWillChangePlaymode;

        static void SetVersion(int version)
        {
            if (EditorApplication.isPlaying)
            {
                CarController.SetSessionDrivingVersion((DrivingVersion)version);
                Debug.Log($"Driving V{version + 1} applied for this Play session.");
                return;
            }
            // Save before touching YAML, so reopening cannot discard an unsaved scene edit.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            int changed = 0;
            foreach (string extension in new[] { "*.prefab", "*.unity" })
            foreach (string path in Directory.GetFiles("Assets/_Game", extension, SearchOption.AllDirectories))
            {
                string before = File.ReadAllText(path);
                string after = VersionField.Replace(before, m => m.Groups[1].Value + $"  drivingVersion: {version}\n");
                if (before == after) continue;
                File.WriteAllText(path, after);
                changed++;
            }
            AssetDatabase.Refresh();
            if (changed > 0 && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            Debug.Log($"Driving V{version + 1} selected in {changed} saved assets. Start Play to compare.");
        }
    }
}

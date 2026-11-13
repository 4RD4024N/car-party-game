#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using CarParty.Dev;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    /// <summary>
    /// The crash lab by eye (docs/IMPACT_TASKS.md CK-04): this machine's car thrown into each lab target at two speeds,
    /// a still a moment after each hit (Recordings/ImpactShots, or IMPACT_OUT), and the hit's numbers in the log.
    /// Explicit: not part of a test run.
    /// </summary>
    [Explicit, Category("Playtest")]
    public class ImpactShots
    {
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("IMPACT_OUT") is { Length: > 0 } o ? o : "Recordings/ImpactShots");
        static readonly float[] Speeds = { 8f, 20f };

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator ShootImpacts()
        {
            Directory.CreateDirectory(Folder);
            LogAssert.ignoreFailingMessages = true;
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.StartSolo(0);
            float wait = 0f;
            while (!NetworkPlayer.Local && wait < 20f) { wait += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(NetworkPlayer.Local, "No local player");
            for (int i = 0; i < 60; i++) yield return null;

            var rig = ImpactLabRig.Build(NetworkPlayer.Local.Car);
            for (int i = 0; i < 30; i++) yield return null;
            for (int target = 0; target < ImpactLabRig.Targets.Length; target++)
                foreach (float speed in Speeds)
                {
                    float before = rig.LastHitTime;
                    rig.Fire(target, speed, false);
                    float t = 0f;
                    while (rig.LastHitTime == before && t < 4f) { t += Time.deltaTime; yield return null; }
                    // A moment after the hit: the sparks and the dust are out.
                    for (float s = 0f; s < 0.12f; s += Time.deltaTime) yield return null;
                    yield return new WaitForEndOfFrame();
                    string name = $"{ImpactLabRig.Targets[target].name}_{speed:0}";
                    var shot = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(Folder, name + ".png"), shot.EncodeToPNG());
                    UnityEngine.Object.Destroy(shot);
                    string numbers = rig.LastHitTime == before ? "no hit" : ImpactLabRig.Describe(rig.LastHit).Replace('\n', ' ');
                    Debug.Log($"[ImpactShots] {name}: {numbers}");
                    for (float s = 0f; s < 1f; s += Time.deltaTime) yield return null;
                }
            UnityEngine.Object.Destroy(rig.gameObject);
        }
    }
}
#endif

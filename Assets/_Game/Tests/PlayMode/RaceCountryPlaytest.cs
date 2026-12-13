#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    /// <summary>
    /// The countryside race tracks (Meadow, Valley, Summit), each built as it loads: every renderer checked for a missing or
    /// broken shader, the road, kerbs, verges, walls and land counted on the Race* shaders, and one still of each from above a
    /// corner. Explicit; output in Recordings/RaceCountry (or RACECOUNTRY_OUT).
    /// </summary>
    [Explicit, Category("Playtest")]
    public class RaceCountryPlaytest
    {
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("RACECOUNTRY_OUT") is { Length: > 0 } o ? o : "Recordings/RaceCountry");
        const int Width = 1600, Height = 900;

        [UnityTest, Timeout(600000)]
        public IEnumerator Stills([Values("Meadow", "Valley", "Summit")] string key)
        {
            Directory.CreateDirectory(Folder);
            LogAssert.ignoreFailingMessages = true;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                $"Assets/_Game/Scenes/Maps/Map_Race_{key}.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 10; i++) yield return null;

            var generatorType = Type.GetType("CarParty.TrackGen.TrackGenerator, CarParty.TrackGen");
            Assert.IsNotNull(generatorType, "TrackGenerator type");
            var generator = Object.FindFirstObjectByType(generatorType) as Component;
            Assert.IsNotNull(generator, $"no generator in Map_Race_{key}");
            var result = generatorType.GetProperty("LastResult").GetValue(generator);
            var samples = (Array)result.GetType().GetField("samples").GetValue(result);
            Assert.IsNotNull(samples, "the track was not built");

            int race = 0, broken = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                {
                    if (!m) continue;
                    if (!m.shader || !m.shader.isSupported || m.shader.name == "Hidden/InternalErrorShader")
                    {
                        broken++;
                        Debug.LogError($"[RaceCountry] broken shader on {r.name}: {m.name}");
                    }
                    if (m.shader && m.shader.name.StartsWith("CarParty/Race ")) race++;
                }
            var terrain = Object.FindFirstObjectByType<Terrain>();
            string land = terrain && terrain.materialTemplate ? terrain.materialTemplate.shader.name : "none";
            Debug.Log($"[RaceCountry] {key}: {samples.Length} samples, {race} material slots on Race shaders, {broken} broken, land {land}");
            Assert.Greater(race, 0, "no Race shaders on the track");
            Assert.AreEqual(0, broken, "broken shaders");
            Assert.AreEqual("CarParty/Race Terrain", land, "the land's shader");

            var go = new GameObject("RaceCountryCam", typeof(Camera)) { tag = "MainCamera" };
            var cam = go.GetComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 4000f;
            foreach (var other in Object.FindObjectsByType<Camera>()) if (other != cam) other.enabled = false;

            Vector3 Pos(int i) => generator.transform.TransformPoint((Vector3)Field(samples.GetValue(i), "position"));
            Vector3 Dir(int i) => generator.transform.TransformDirection((Vector3)Field(samples.GetValue(i), "tangent")).normalized;
            // the sharpest-turning point of the lap's first third: kerbs, verge and run-off in view, the land behind
            int best = 0;
            float sharpest = -1f;
            for (int i = 4; i < samples.Length / 3; i++)
            {
                float turn = Vector3.Angle(Dir(i - 4), Dir(i));
                if (turn > sharpest) (sharpest, best) = (turn, i);
            }
            var at = Pos(best);
            var from = at - Dir(best) * 22f + Vector3.up * 7f;
            yield return Shot(cam, key, from, at + Dir(best) * 25f);
        }

        static object Field(object boxed, string name) => boxed.GetType().GetField(name).GetValue(boxed);

        static IEnumerator Shot(Camera cam, string name, Vector3 from, Vector3 at)
        {
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, Vector3.up));
            for (int i = 0; i < 4; i++) yield return null;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            var previous = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), tex.EncodeToJPG(88));
            rt.Release();
            Object.Destroy(rt);
            Object.Destroy(tex);
        }
    }
}
#endif

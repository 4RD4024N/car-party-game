#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    /// <summary>
    /// Marina Gecesi on its own, built as it loads: a few stills of its road, pit and harbour (the RaceMarina* shaders), and
    /// every renderer checked for a missing or broken shader. Explicit; output in Recordings/RaceMarina (or RACEMARINA_OUT).
    /// </summary>
    [Explicit, Category("Playtest")]
    public class RaceMarinaPlaytest
    {
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("RACEMARINA_OUT") is { Length: > 0 } o ? o : "Recordings/RaceMarina");
        const int Width = 1600, Height = 900;

        [UnityTest, Timeout(600000)]
        public IEnumerator Stills()
        {
            Directory.CreateDirectory(Folder);
            LogAssert.ignoreFailingMessages = true;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Game/Scenes/Maps/Map_Race_Marina.unity", new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 10; i++) yield return null;

            var generatorType = Type.GetType("CarParty.TrackGen.TrackGenerator, CarParty.TrackGen");
            Assert.IsNotNull(generatorType, "TrackGenerator type");
            var generator = Object.FindFirstObjectByType(generatorType) as Component;
            Assert.IsNotNull(generator, "no generator in Map_Race_Marina");
            var result = generatorType.GetProperty("LastResult").GetValue(generator);
            var samples = (Array)result.GetType().GetField("samples").GetValue(result);
            Assert.IsNotNull(samples, "the track was not built");

            // every material on the track: on a Race Marina shader, none broken
            int marina = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>())
                foreach (var m in r.sharedMaterials)
                {
                    if (!m) continue;
                    if (!m.shader || !m.shader.isSupported || m.shader.name == "Hidden/InternalErrorShader")
                        Debug.LogError($"[RaceMarina] broken shader on {r.name}: {m.name}");
                    if (m.shader && m.shader.name.StartsWith("CarParty/Race Marina")) marina++;
                }
            Debug.Log($"[RaceMarina] {samples.Length} samples, {marina} material slots on Race Marina shaders");
            Assert.Greater(marina, 0, "no Race Marina shaders on the track");

            var go = new GameObject("RaceMarinaCam", typeof(Camera)) { tag = "MainCamera" };
            var cam = go.GetComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 4000f;
            foreach (var other in Object.FindObjectsByType<Camera>()) if (other != cam) other.enabled = false;

            Vector3 Pos(int i) => generator.transform.TransformPoint((Vector3)Field(samples.GetValue(i), "position"));
            Vector3 Dir(int i) => generator.transform.TransformDirection((Vector3)Field(samples.GetValue(i), "tangent")).normalized;
            int At(float metres) => Enumerable.Range(0, samples.Length).OrderBy(i => Mathf.Abs((float)Field(samples.GetValue(i), "distance") - metres)).First();

            // the start straight low, the long back straight very low (far-field shimmer), a corner from above
            int s = At(60f);
            yield return Shot(cam, "start", Pos(s) - Dir(s) * 6f + Vector3.up * 2f, Pos(s) + Dir(s) * 40f);
            int b = At(640f);
            yield return Shot(cam, "straight", Pos(b) + Vector3.up * 1.1f, Pos(b) + Dir(b) * 120f + Vector3.down * 0.5f);
            int c = At(320f);
            yield return Shot(cam, "corner", Pos(c) - Dir(c) * 25f + Vector3.up * 14f, Pos(c) + Dir(c) * 10f);

            var pit = GameObject.Find("PitBuilding");
            if (pit && pit.transform.childCount > 0)
            {
                var bay = pit.transform.GetChild(pit.transform.childCount / 2);
                yield return Shot(cam, "pit", bay.position + bay.forward * 16f + Vector3.up * 3f, bay.position + Vector3.up * 3f);
            }

            var water = GameObject.Find("Water");
            if (water && water.TryGetComponent<Renderer>(out var sea))
            {
                // the track's point with the most water past it, looking out over it
                float level = sea.bounds.center.y;
                var terrain = Object.FindFirstObjectByType<Terrain>();
                Vector3 centre = Enumerable.Range(0, samples.Length).Select(Pos).Aggregate(Vector3.zero, (a, p) => a + p) / samples.Length;
                int best = 0;
                float wettest = -1f;
                for (int i = 0; i < samples.Length; i += 8)
                {
                    var outward = Vector3.ProjectOnPlane(Pos(i) - centre, Vector3.up).normalized;
                    int wet = 0;
                    for (int k = 1; k <= 6; k++)
                    {
                        var q = Pos(i) + outward * (k * 30f);
                        if (!terrain || terrain.SampleHeight(q) + terrain.transform.position.y < level) wet++;
                    }
                    if (wet > wettest) (wettest, best) = (wet, i);
                }
                var away = Vector3.ProjectOnPlane(Pos(best) - centre, Vector3.up).normalized;
                yield return Shot(cam, "harbour", Pos(best) + Vector3.up * 5f, Pos(best) + away * 120f + Vector3.down * 4f);
            }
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

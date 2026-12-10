#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    /// <summary>
    /// Where a view's GPU time goes: renders the camera at 2560x1440, waits for the GPU each time, and again with each shader's renderers,
    /// the particles, shadows, post-processing and every renderer feature switched off in turn. The differences are each one's cost.
    /// </summary>
    static class GpuBreakdown
    {
        const int Width = 2560, Height = 1440, Repeats = 24;

        public static IEnumerator Run(Camera cam, StringBuilder report)
        {
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.DefaultHDR);
            var oldTarget = cam.targetTexture;
            cam.targetTexture = rt;
            try
            {
                yield return Measure(cam, rt);
                double all = last;
                report.AppendLine($"  GPU+submit at {Width}x{Height}: {all:F2} ms per view (camera at {cam.transform.position:F0})");
                var costs = new List<(string what, double ms, int count)>();

                var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .Where(r => r.enabled && r.isVisible && r is not ParticleSystemRenderer).ToList();
                foreach (var group in renderers.GroupBy(r => r.sharedMaterial && r.sharedMaterial.shader ? r.sharedMaterial.shader.name : "?"))
                {
                    var list = group.ToList();
                    foreach (var r in list) if (r) r.enabled = false;
                    yield return Measure(cam, rt);
                    costs.Add(($"shader {group.Key}", all - last, list.Count));
                    foreach (var r in list) if (r) r.enabled = true;
                }

                var particles = Object.FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None).Where(r => r.enabled).ToList();
                foreach (var group in particles.GroupBy(p => p.sharedMaterial ? p.sharedMaterial.name : "?"))
                {
                    var list = group.ToList();
                    foreach (var r in list) if (r) r.enabled = false;
                    yield return Measure(cam, rt);
                    costs.Add(($"particles {group.Key}", all - last, list.Count));
                    foreach (var r in list) if (r) r.enabled = true;
                }

                var camData = cam.GetComponents<Component>().FirstOrDefault(c => c && c.GetType().Name == "UniversalAdditionalCameraData");
                foreach (var prop in new[] { "renderShadows", "renderPostProcessing" })
                {
                    var p = camData ? camData.GetType().GetProperty(prop) : null;
                    if (p == null) continue;
                    object old = p.GetValue(camData);
                    p.SetValue(camData, false);
                    yield return Measure(cam, rt);
                    costs.Add((prop, all - last, 1));
                    p.SetValue(camData, old);
                }

                foreach (var feature in RendererFeatures())
                {
                    var active = feature.GetType().GetProperty("isActive");
                    if (active == null || !(bool)active.GetValue(feature)) continue;
                    var set = feature.GetType().GetMethod("SetActive");
                    set.Invoke(feature, new object[] { false });
                    yield return Measure(cam, rt);
                    costs.Add(($"feature {feature.name}", all - last, 1));
                    set.Invoke(feature, new object[] { true });
                }

                var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.type != LightType.Directional).ToList();
                foreach (var l in lights) if (l) l.enabled = false;
                yield return Measure(cam, rt);
                costs.Add(($"all {lights.Count} local lights", all - last, lights.Count));
                foreach (var l in lights) if (l) l.enabled = true;

                foreach (var c in costs.OrderByDescending(c => c.ms).Take(30))
                    report.AppendLine($"    {c.ms,6:F2} ms  {c.what} ({c.count})");
            }
            finally
            {
                cam.targetTexture = oldTarget;
                rt.Release();
                Object.Destroy(rt);
            }
        }

        static IEnumerable<ScriptableObject> RendererFeatures()
        {
            var asset = GraphicsSettings.currentRenderPipeline;
            if (!asset) yield break;
            var list = asset.GetType().GetField("m_RendererDataList", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(asset) as Array;
            if (list == null) yield break;
            foreach (var data in list)
            {
                if (data is not ScriptableObject so || !so) continue;
                if (so.GetType().GetProperty("rendererFeatures")?.GetValue(so) is not IEnumerable features) continue;
                foreach (var f in features)
                    if (f is ScriptableObject feature && feature) yield return feature;
            }
        }

        static double last;

        // one view a frame: rendering many in a frame grows the per-frame dynamic buffers until the device runs out of memory
        static IEnumerator Measure(Camera cam, RenderTexture rt)
        {
            var times = new List<double>();
            for (int i = 0; i < Repeats + 3; i++)
            {
                yield return null;
                AsyncGPUReadback.Request(rt, 0, 0, 1, 0, 1, 0, 1).WaitForCompletion();
                var sw = Stopwatch.StartNew();
                Frame(cam, rt);
                if (i >= 3) times.Add(sw.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            last = times.Take(Repeats / 2).Average();
        }

        static void Frame(Camera cam, RenderTexture rt)
        {
            cam.Render();
            AsyncGPUReadback.Request(rt, 0, 0, 1, 0, 1, 0, 1).WaitForCompletion();
        }
    }
}
#endif

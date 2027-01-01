using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CarParty.EditorTools
{
    /// <summary>What a map's picture costs the graphics card, part by part: the same views drawn with one thing left out at a time, at a
    /// large size (pixels) and a small one (corners and draws). Milliseconds a picture, the best of a few tries (the card's clock wanders);
    /// output/perf/gpu-LABEL.txt and one picture a view in output/perf/gpu-LABEL. -only takes the first few cases. -ultra yes: at 1440p with the
    /// ultra preset's shadows, occlusion, reflections and temporal smoothing, and each of them taken down to high in turn. -press: tyre ruts (Fx.GroundPress) all over one view, then without. -presets yes: the
    /// four graphics presets instead, 1440p and small, and what Core.CardSpeed makes of this card.</summary>
    /// <c>-batchmode -executeMethod CarParty.EditorTools.MapGpuCost.Batch -scenes Map_Mine_Gen_Mountain -label before</c>
    static class MapGpuCost
    {
        const int Shots = 8, Tries = 4;

        static void Batch()
        {
            string[] args = Environment.GetCommandLineArgs();
            string Arg(string name, string other) => Array.IndexOf(args, name) is var i && i >= 0 && i + 1 < args.Length ? args[i + 1] : other;
            var text = new StringBuilder();
            foreach (string name in Arg("-scenes", "Map_Mine_Gen_Mountain").Split(','))
            {
                string path = AssetDatabase.FindAssets(name + " t:Scene").Select(AssetDatabase.GUIDToAssetPath).First(p => p.EndsWith("/" + name + ".unity"));
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                MapLoadCount.BuildMaps();
                if (Arg("-presets", "no") == "yes") Presets(name, text);
                else Measure(name, text, $"output/perf/gpu-{Arg("-label", "now")}", int.Parse(Arg("-only", "99")), Arg("-ultra", "no") == "yes");
            }
            System.IO.Directory.CreateDirectory("output/perf");
            System.IO.File.WriteAllText($"output/perf/gpu-{Arg("-label", "now")}.txt", text.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Presets(string name, StringBuilder text)
        {
            var go = new GameObject("CostCam");
            var cam = go.AddComponent<Camera>();
            (cam.fieldOfView, cam.farClipPlane, cam.nearClipPlane, cam.allowHDR) = (62f, 2000f, 0.2f, true);
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            var volume = go.AddComponent<Volume>();
            (volume.isGlobal, volume.priority, volume.sharedProfile) = (true, 10f, ScriptableObject.CreateInstance<VolumeProfile>());
            var views = MapLoadCount.SpawnViews();
            views = Enumerable.Range(0, Mathf.Min(4, views.Count)).Select(i => views[i * (views.Count - 1) / Mathf.Max(1, Mathf.Min(4, views.Count) - 1)]).ToList();
            var probe = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            var picture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var watch = new System.Diagnostics.Stopwatch();
            var kept = Core.GraphicsOptions.All.Select(s => (s.Key, had: PlayerPrefs.HasKey(s.Key), was: PlayerPrefs.GetInt(s.Key))).ToArray();
            string folder = "output/perf/gpu-presets";
            System.IO.Directory.CreateDirectory(folder);
            while (!Core.CardSpeed.Step()) { }
            text.AppendLine($"{name}: card {Core.CardSpeed.PassMs:0.0000} ms a pass");
            try
            {
                for (int p = 0; p < Core.GraphicsOptions.PresetNames.Length; p++)
                {
                    Core.GraphicsOptions.Preset = p;
                    Fx.ScreenReflections.Fill(volume.sharedProfile, (int)Core.GraphicsOptions.Reflections.Value);
                    data.antialiasing = Core.GraphicsOptions.CameraAntialiasing;
                    float Time(int w, int h)
                    {
                        var target = RenderTexture.GetTemporary(w, h, 32, RenderTextureFormat.DefaultHDR);
                        cam.targetTexture = target;
                        void Wait()
                        {
                            RenderTexture.active = target;
                            probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                            RenderTexture.active = null;
                        }
                        float sum = 0f;
                        foreach (var (from, to) in views)
                        {
                            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                            for (int i = 0; i < 3; i++) cam.Render();
                            Wait();
                            float best = float.MaxValue;
                            for (int t = 0; t < Tries; t++)
                            {
                                watch.Restart();
                                for (int i = 0; i < Shots; i++) cam.Render();
                                Wait();
                                best = Mathf.Min(best, (float)watch.Elapsed.TotalMilliseconds / Shots);
                            }
                            sum += best;
                        }
                        cam.targetTexture = null;
                        RenderTexture.ReleaseTemporary(target);
                        return sum / views.Count;
                    }
                    float large = Time(2560, 1440), small = Time(640, 360);
                    text.AppendLine($"  {Core.GraphicsOptions.PresetNames[p],-12} 1440p {large,6:0.00} ms   360p {small,6:0.00} ms   {(large - small) / 3.456f:0.00} ms a megapixel");
                    var shot = RenderTexture.GetTemporary(1920, 1080, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    cam.targetTexture = shot;
                    for (int i = 0; i < 6; i++) cam.Render();
                    RenderTexture.active = shot;
                    picture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    RenderTexture.active = null;
                    cam.targetTexture = null;
                    RenderTexture.ReleaseTemporary(shot);
                    System.IO.File.WriteAllBytes($"{folder}/{name}_{p}.png", picture.EncodeToPNG());
                }
            }
            finally
            {
                // once more, with the card at work since a while
                Core.CardSpeed.Again();
                while (!Core.CardSpeed.Step()) { }
                text.AppendLine($"  card, warm: {Core.CardSpeed.PassMs:0.0000} ms a pass");
                foreach (var (key, had, was) in kept) if (had) PlayerPrefs.SetInt(key, was); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                Core.GraphicsOptions.PutBack();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void Measure(string name, StringBuilder text, string folder, int only, bool ultra)
        {
            var go = new GameObject("CostCam");
            var cam = go.AddComponent<Camera>();
            (cam.fieldOfView, cam.farClipPlane, cam.nearClipPlane, cam.allowHDR) = (62f, 2000f, 0.2f, true);
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            var views = MapLoadCount.SpawnViews();
            views = Enumerable.Range(0, Mathf.Min(4, views.Count)).Select(i => views[i * (views.Count - 1) / Mathf.Max(1, Mathf.Min(4, views.Count) - 1)]).ToList();
            bool press = Environment.GetCommandLineArgs().Contains("-press");
            if (press)
            {
                // one view, its ground driven over in every direction
                views = views.Take(1).ToList();
                var (from, to) = views[0];
                Vector3 ahead = Vector3.ProjectOnPlane(to - from, Vector3.up).normalized, side = Vector3.Cross(Vector3.up, ahead), middle = from + ahead * 16f;
                var line = new List<Vector3>();
                for (int i = 0; i < 700; i++)
                {
                    float a = i * 0.05f;
                    var at = middle + (ahead * Mathf.Sin(a * 1.07f) + side * Mathf.Cos(a * 0.83f)) * 15f;
                    line.Add(Physics.Raycast(at + Vector3.up * 8f, Vector3.down, out var hit, 30f) ? hit.point : at);
                }
                Fx.GroundPress.Preview(line, 0.06f);
            }
            var probe = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            var watch = new System.Diagnostics.Stopwatch();

            float Time(int w, int h)
            {
                var target = RenderTexture.GetTemporary(w, h, 32, RenderTextureFormat.DefaultHDR);
                cam.targetTexture = target;
                void Wait()
                {
                    RenderTexture.active = target;
                    probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                    RenderTexture.active = null;
                }
                float sum = 0f;
                foreach (var (from, to) in views)
                {
                    go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                    for (int i = 0; i < 3; i++) cam.Render();
                    Wait();
                    float best = float.MaxValue;
                    for (int t = 0; t < Tries; t++)
                    {
                        watch.Restart();
                        for (int i = 0; i < Shots; i++) cam.Render();
                        Wait();
                        best = Mathf.Min(best, (float)watch.Elapsed.TotalMilliseconds / Shots);
                    }
                    sum += best;
                }
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                return sum / views.Count;
            }

            System.IO.Directory.CreateDirectory(folder);
            data.renderPostProcessing = false;
            var plain = RenderTexture.GetTemporary(1920, 1080, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var picture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            cam.targetTexture = plain;
            for (int v = 0; v < views.Count; v++)
            {
                go.transform.SetPositionAndRotation(views[v].Item1, Quaternion.LookRotation(views[v].Item2 - views[v].Item1));
                for (int i = 0; i < 4; i++) cam.Render();
                RenderTexture.active = plain;
                picture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes($"{folder}/{name}_{v}.png", picture.EncodeToPNG());
            }
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(plain);
            data.renderPostProcessing = true;

            var terrains = Terrain.activeTerrains;
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l.shadows != LightShadows.None).ToArray();
            var kinds = lights.Select(l => l.shadows).ToArray();
            var meshes = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(r => r.enabled).ToArray();
            var features = Resources.FindObjectsOfTypeAll<ScriptableRendererFeature>().Where(f => f.isActive).ToArray();
            void Meshes(bool on) { foreach (var r in meshes) r.forceRenderingOff = !on; }

            var cases = new List<(string what, Action off, Action on)>
            {
                ("all", () => { }, () => { }),
                ("no ground", () => { foreach (var t in terrains) t.drawHeightmap = false; }, () => { foreach (var t in terrains) t.drawHeightmap = true; }),
                ("no trees, grass", () => { foreach (var t in terrains) t.drawTreesAndFoliage = false; }, () => { foreach (var t in terrains) t.drawTreesAndFoliage = true; }),
                ("no meshes", () => Meshes(false), () => Meshes(true)),
                ("no shadows", () => { foreach (var l in lights) l.shadows = LightShadows.None; }, () => { for (int i = 0; i < lights.Length; i++) lights[i].shadows = kinds[i]; }),
                ("no post", () => data.renderPostProcessing = false, () => data.renderPostProcessing = true),
            };
            if (press)
            {
                var look = Shader.GetGlobalVector("_GroundPressLook");
                cases = new() { cases[0], ("no ruts", () => Shader.SetGlobalVector("_GroundPressLook", Vector4.zero), () => Shader.SetGlobalVector("_GroundPressLook", look)), ("all again", () => { }, () => { }) };
            }
            Volume volume = null;
            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            int shadowSize = pipeline.mainLightShadowmapResolution;
            var occlusion = features.OfType<ScreenSpaceAmbientOcclusion>().ToArray();
            if (ultra)
            {
                volume = go.AddComponent<Volume>();
                (volume.isGlobal, volume.priority, volume.sharedProfile) = (true, 10f, ScriptableObject.CreateInstance<VolumeProfile>());
                void Mirrors(int quality) => Fx.ScreenReflections.Fill(volume.sharedProfile, quality);
                void Occlusion(bool half) { foreach (var f in occlusion) Core.GraphicsOptions.SetHalfResolution(f, half); }
                void Queue(int queue) { foreach (var t in terrains) if (t.materialTemplate) t.materialTemplate.renderQueue = queue; }
                Mirrors(2);
                Occlusion(false);
                pipeline.mainLightShadowmapResolution = 4096;
                data.antialiasing = AntialiasingMode.TemporalAntiAliasing;
                cases.InsertRange(1, new (string, Action, Action)[]
                {
                    ("ground drawn last", () => Queue(2400), () => Queue(-1)),
                    ("reflections high", () => Mirrors(1), () => Mirrors(2)),
                    ("reflections off", () => Mirrors(0), () => Mirrors(2)),
                    ("occlusion high", () => Occlusion(true), () => Occlusion(false)),
                    ("shadow map 2048", () => pipeline.mainLightShadowmapResolution = 2048, () => pipeline.mainLightShadowmapResolution = 4096),
                    ("no smoothing", () => data.antialiasing = AntialiasingMode.None, () => data.antialiasing = AntialiasingMode.TemporalAntiAliasing),
                    ("render scale 85%", () => pipeline.renderScale = 0.85f, () => pipeline.renderScale = 1f),
                    ("all again", () => { }, () => { }),
                });
            }
            foreach (var f in features) cases.Add(($"no {f.name}", () => f.SetActive(false), () => f.SetActive(true)));

            text.AppendLine($"{name}: {views.Count} views, {string.Join(", ", terrains.Select(t => $"{t.name} {t.terrainData.heightmapResolution} err {t.heightmapPixelError} base {t.basemapDistance} trees {t.terrainData.treeInstanceCount} layers {t.terrainData.terrainLayers.Length} {(t.materialTemplate ? t.materialTemplate.shader.name : "-")}"))}, {meshes.Length} meshes");
            float large = 0f, small = 0f;
            foreach (var (what, off, on) in cases.Take(only))
            {
                off();
                float a = ultra ? Time(2560, 1440) : Time(3840, 2160), b = Time(640, 360);
                on();
                if (what == "all") (large, small) = (a, b);
                text.AppendLine($"  {what,-28} {(ultra ? "1440p" : "4K")} {a,6:0.00} ms ({a - large,6:0.00})   small {b,6:0.00} ms ({b - small,6:0.00})");
            }
            if (ultra)
            {
                foreach (var f in occlusion) Core.GraphicsOptions.SetHalfResolution(f, true);
                pipeline.mainLightShadowmapResolution = shadowSize;
            }
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}

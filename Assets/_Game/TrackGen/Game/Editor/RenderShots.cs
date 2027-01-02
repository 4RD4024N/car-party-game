using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using CarParty.Fx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;

namespace CarParty.TrackGen.Game.EditorTools
{
    /// <summary>The same player's view of a few unlike maps with a car in it, before and after a change to the picture, and what a frame costs.</summary>
    /// <c>-batchmode -executeMethod CarParty.TrackGen.Game.EditorTools.RenderShots.Capture -shotTag after+before:contact,shadows,reflections,sky -shotOut folder [-shotMaps Map_Race_Plains,...] [-shotHours Sunny,...]</c>
    public static class RenderShots
    {
        static readonly (string map, MapHour hour)[] Views =
        {
            ("Map_Race_Plains", MapHour.Own), ("Map_Race_Marina", MapHour.Own), ("Map_Drift_Gen_Port", MapHour.Own), ("Map_Drift_Gen_Rize", MapHour.Own), ("Map_Race_Summit", MapHour.Own),
            ("Map_Park_Canakkale", MapHour.Own), ("Map_Paint_IceLake", MapHour.Own), ("Map_Sumo_Tower", MapHour.Own), ("Map_Park_Bolu", MapHour.Own), ("Map_Park_Istanbul", MapHour.Own),
        };

        public static void Capture()
        {
            string folder = Argument("-shotOut") ?? "output/rendershots";
            var only = (Argument("-shotMaps") ?? "").Split(',').Where(s => s.Length > 0).ToArray();
            // tag, or tag:what,is,off, several with + between
            var runs = (Argument("-shotTag") ?? "shot").Split('+').Select(r => r.Split(':')).Select(r => (tag: r[0], off: r.Length > 1 ? r[1].Split(',') : new string[0])).ToArray();
            Directory.CreateDirectory(folder);
            var hours = (Argument("-shotHours") ?? "").Split(',').Where(s => s.Length > 0).Select(s => System.Enum.Parse<MapHour>(s)).ToArray();
            foreach (var (map, hour) in Views.SelectMany(v => hours.Length == 0 ? new[] { v } : hours.Select(h => (v.map, hour: h))))
            {
                if (only.Length > 0 && !only.Contains(map)) continue;
                string path = $"Assets/_Game/Scenes/Maps/{map}.unity";
                if (!File.Exists(path)) continue;
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var generator = Object.FindObjectsByType<TrackGenerator>().FirstOrDefault();
                var track = generator ? generator.Generate() : null;
                var air = Object.FindObjectsByType<DriftAtmosphere>().FirstOrDefault();
                var (at, on) = track != null ? (generator.transform.TransformPoint(track.samples[track.samples.Length / 40].position), generator.transform.TransformDirection(track.samples[track.samples.Length / 40].tangent)) : Place(map);
                on = Vector3.ProjectOnPlane(on, Vector3.up).normalized;
                var car = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab"));
                car.transform.SetPositionAndRotation(at, Quaternion.LookRotation(on));
                float low = car.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).Min(r => r.bounds.min.y);
                car.transform.position += Vector3.up * (at.y - low);
                var side = Vector3.Cross(Vector3.up, on);
                // the car's own lamps need the game running: a pair like its dipped headlights
                if (hour == MapHour.Evening)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var lamp = new GameObject("headlight").AddComponent<Light>();
                        var style = CarParty.Cars.CarLights.BeamStyle.Default;
                        (lamp.type, lamp.intensity, lamp.range, lamp.spotAngle, lamp.innerSpotAngle, lamp.shadows) = (LightType.Spot, style.intensity, style.range, style.spread, style.innerSpread, LightShadows.Soft);
                        lamp.cookie = CarParty.Cars.HeadlightCookie.Dipped;
                        lamp.transform.SetPositionAndRotation(at + on * 2.4f + side * (s * 0.65f) + Vector3.up * 0.65f, Quaternion.LookRotation(on) * Quaternion.Euler(style.pitch, 0f, 0f));
                    }
                foreach (var (tag, off) in runs)
                {
                    MapStill.Contact = !off.Contains("contact") && !off.Contains("shadows");
                    MapStill.Sky = !off.Contains("sky");
                    MapStill.Reflections = off.Contains("reflections") ? 0 : 1;
                    MapStill.Wet = !off.Contains("wet");
                    MapStill.Clouds = !off.Contains("clouds");
                    MapStill.Photo = !off.Contains("photo");
                    MapStill.Air = off.Contains("air") ? 0 : off.Contains("fineair") ? 1 : 2;
                    foreach (var feature in ((UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline).rendererDataList[0].rendererFeatures)
                        if (feature.GetType().Name == "ScreenSpaceShadows") feature.SetActive(!off.Contains("shadows")); // not saved
                    MapStill.Set(air, map, hour: hour);
                    MapStill.Shoot(Path.Combine(folder, $"{tag}_{map}{(hour == MapHour.Own ? "" : "_" + hour)}_chase.png"), at - on * 8f + Vector3.up * 3.4f, at + on * 6f + Vector3.up * 0.8f, 60f);
                    MapStill.Shoot(Path.Combine(folder, $"{tag}_{map}{(hour == MapHour.Own ? "" : "_" + hour)}_near.png"), at + on * 4.2f + side * 3.2f + Vector3.up * 1.1f, at + Vector3.up * 0.6f, 45f);
                    // into the sun, from where something stands half in its way: there the air shows its light
                    var sunwards = Vector3.ProjectOnPlane(-RenderSettings.sun.transform.forward, Vector3.up).normalized;
                    var shade = Shade(track != null ? track.samples.Select(s => generator.transform.TransformPoint(s.position)) : Enumerable.Range(0, 400).Select(i => at + new Vector3(i % 20 - 10, 0f, i / 20 - 10) * 6f));
                    MapStill.Shoot(Path.Combine(folder, $"{tag}_{map}{(hour == MapHour.Own ? "" : "_" + hour)}_shade.png"), shade, shade + sunwards * 10f + Vector3.up * 2.5f, 75f);
                    MapStill.Shoot(Path.Combine(folder, $"{tag}_{map}{(hour == MapHour.Own ? "" : "_" + hour)}_sun.png"), at - sunwards * 8f + Vector3.up * 2.6f, at + sunwards * 6f + Vector3.up * 3f, 70f);
                    float cost = Cost(at - on * 8f + Vector3.up * 3.4f, at + on * 6f + Vector3.up * 0.8f);
                    var light = new Color[2];
                    RenderSettings.ambientProbe.Evaluate(new[] { -RenderSettings.sun.transform.forward, RenderSettings.sun.transform.forward }, light);
                    Debug.Log($"[RenderShots] {tag} {map} {hour}: {cost:0.00} ms a frame at {CostWidth} wide, at {at}, ambient sunwards {light[0]}, away {light[1]}");
                }
            }
        }

        /// <summary>A car crossing a still camera's view, then a camera that rides with it, frame by frame without playing: temporal
        /// smoothing's trails and the blur of what moves. <c>-executeMethod ...RenderShots.Motion -shotOut folder</c>, without -quit.</summary>
        public static void Motion()
        {
            string folder = Argument("-shotOut");
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Maps/Map_Race_Plains.unity", OpenSceneMode.Single);
            var generator = Object.FindObjectsByType<TrackGenerator>().First();
            var sample = generator.Generate().samples[60];
            Vector3 at = generator.transform.TransformPoint(sample.position), on = generator.transform.TransformDirection(sample.tangent);
            on = Vector3.ProjectOnPlane(on, Vector3.up).normalized;
            var side = Vector3.Cross(Vector3.up, on);
            var car = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab"));
            car.transform.rotation = Quaternion.LookRotation(on);
            MapStill.Set(Object.FindObjectsByType<DriftAtmosphere>().FirstOrDefault(), "Map_Race_Plains");
            var camera = new GameObject("motion camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.fieldOfView = 60f;
            camera.farClipPlane = 3000f;
            var data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.TemporalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            int step = 0, first = Time.frameCount;
            const int Run = 24;
            const float Step = 30f / 60f; // 30 m/s at 60 frames a second
            void Tick()
            {
                // the editor's own loop draws the frame, as in the game: only there does the engine keep where things were a frame ago
                if (step > 0 && step % Run == 0)
                {
                    int done = step / Run - 1;
                    var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(folder, $"motion_{(done >= 2 ? "ride" : "still")}_{(done % 2 == 1 ? "blur" : "taa")}.png"), image.EncodeToPNG());
                }
                int part = step / Run, i = step % Run;
                if (part == 4)
                {
                    EditorApplication.update -= Tick;
                    Debug.Log($"[RenderShots] motion: {step} steps over {Time.frameCount - first} frames");
                    EditorApplication.Exit(0);
                    return;
                }
                bool rides = part >= 2;
                MapStill.Blur = part % 2 == 1 ? 0.0038f * 60f : 0f;
                car.transform.position = at + on * ((i - Run + 1) * Step);
                camera.transform.position = rides ? car.transform.position - on * 8f + Vector3.up * 3.4f : at + side * 7f + Vector3.up * 1.4f;
                camera.transform.LookAt(rides ? car.transform.position + on * 6f + Vector3.up * 0.8f : at + Vector3.up * 0.7f);
                step++;
                EditorApplication.QueuePlayerLoopUpdate();
            }
            EditorApplication.update += Tick;
        }

        static Vector3 Shade(IEnumerable<Vector3> places)
        {
            Physics.SyncTransforms();
            var sun = RenderSettings.sun.transform.rotation;
            float best = -1f;
            var found = Vector3.zero;
            foreach (var place in places)
            {
                var eye = place + Vector3.up * 2.2f;
                if (Physics.CheckSphere(eye, 1.5f)) continue;
                int hits = 0;
                for (int i = 0; i < 49; i++)
                    if (Physics.Raycast(eye, -(sun * Quaternion.Euler((i % 7 - 3) * 5f, (i / 7 - 3) * 6f, 0f) * Vector3.forward), out var hit, 70f, ~0, QueryTriggerInteraction.Ignore) && hit.distance > 7f) hits++;
                float score = 1f - Mathf.Abs(hits / 49f - 0.5f);
                if (score > best) (best, found) = (score, eye);
            }
            return found;
        }

        // a level, open spot near a spawn point, else near the middle of the map, looking where it is open the furthest
        static (Vector3 at, Vector3 on) Place(string map)
        {
            Physics.SyncTransforms();
            // the lake's middle is a camp fire
            if (map == "Map_Paint_IceLake" && Physics.Raycast(new Vector3(-1400f, 330f, -1375f), Vector3.down, out var ice)) return (ice.point, Vector3.forward);
            var starts = Object.FindObjectsByType<Transform>().Where(t => t.name.ToLowerInvariant().Contains("spawn") && t.childCount == 0)
                .OrderBy(t => t.name, System.StringComparer.Ordinal).Select(t => t.position).Take(4).ToList();
            var bounds = new Bounds();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>())
            {
                if (r.bounds.size.x > 6000f || r.bounds.size.z > 6000f) continue;
                if (bounds.size == Vector3.zero) bounds = r.bounds; else bounds.Encapsulate(r.bounds);
            }
            for (int i = 0; i < 40; i++)
                starts.Add(new Vector3(bounds.center.x + Mathf.Cos(i * 2.4f) * i * 2f, bounds.max.y, bounds.center.z + Mathf.Sin(i * 2.4f) * i * 2f));
            foreach (var start in starts)
            {
                if (!Physics.Raycast(start + Vector3.up * 2f, Vector3.down, out var hit, 500f, ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.95f || !Level(hit.point)) continue;
                var best = Vector3.forward;
                float far = 0f;
                for (int k = 0; k < 16; k++)
                {
                    var dir = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
                    float open = Physics.Raycast(hit.point + Vector3.up * 1.2f, dir, out var wall, 80f, ~0, QueryTriggerInteraction.Ignore) ? wall.distance : 80f;
                    float back = Physics.Raycast(hit.point + Vector3.up * 2.5f, -dir, out var behind, 10f, ~0, QueryTriggerInteraction.Ignore) ? behind.distance : 10f;
                    if (open + back * 4f > far) (far, best) = (open + back * 4f, dir);
                }
                if (far > 45f) return (hit.point, best);
            }
            return (bounds.center, Vector3.forward);
        }

        // room for a car: its corners at one height
        static bool Level(Vector3 at)
        {
            for (int k = 0; k < 8; k++)
            {
                var corner = at + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 2.6f;
                if (!Physics.Raycast(corner + Vector3.up * 2f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.point.y - at.y) > 0.06f) return false;
            }
            return true;
        }

        // frames drawn one after another and waited for by reading a pixel back: processor and card together
        static int CostWidth => int.TryParse(Argument("-shotCost"), out int wide) ? wide : 1920;

        static float Cost(Vector3 from, Vector3 at)
        {
            var go = new GameObject("cost camera") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            camera.transform.position = from;
            camera.transform.LookAt(at);
            camera.fieldOfView = 60f;
            camera.farClipPlane = 3000f;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var target = new RenderTexture(CostWidth, CostWidth * 9 / 16, 24, RenderTextureFormat.ARGB32);
            var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
            camera.targetTexture = target;
            void Wait()
            {
                RenderTexture.active = target;
                pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                RenderTexture.active = null;
            }
            for (int i = 0; i < 20; i++) camera.Render();
            Wait();
            var rounds = new List<double>();
            for (int k = 0; k < 7; k++)
            {
                var clock = Stopwatch.StartNew();
                for (int i = 0; i < 20; i++) camera.Render();
                Wait();
                rounds.Add(clock.Elapsed.TotalMilliseconds / 20.0);
            }
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(pixel);
            Object.DestroyImmediate(go);
            return (float)rounds.OrderBy(x => x).ElementAt(3);
        }

        static string Argument(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}

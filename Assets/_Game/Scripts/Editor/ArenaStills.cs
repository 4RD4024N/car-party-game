using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Stills and the load of the arenas that modes build in code, without playing, into ArtSource/Renders/arenas.</summary>
    /// <c>-batchmode -executeMethod CarParty.EditorTools.ArenaStills.Capture -arenas Spleef:0,NightHunt:1 -tag before [-views "far=x,y,z,tx,ty,tz,fov;..."]</c>
    /// (needs a graphics device, the editor closed). Views are from the mode's middle; without them: from above and behind the first spawns.
    public static class ArenaStills
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const string Playground = "Assets/_Game/Scenes/Playground.unity";

        public static void Capture()
        {
            string tag = Argument("-tag") ?? "still";
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", "Renders", "arenas"));
            Directory.CreateDirectory(folder);
            ShaderUtil.allowAsyncCompilation = false;
            foreach (string item in (Argument("-arenas") ?? "").Split(',').Where(s => s.Length > 0))
            {
                var part = item.Split(':');
                try
                {
                    One(part[0], int.Parse(part[1]), tag, folder);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[ArenaStills] {item}: {e}");
                }
                finally
                {
                    ArenaKit.EditorArt = null;
                }
            }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void One(string name, int map, string tag, string folder)
        {
            var scene = EditorSceneManager.OpenScene(Playground, OpenSceneMode.Single);
            var objects = scene.GetRootGameObjects();
            ArenaKit.EditorArt = objects.SelectMany(g => g.GetComponentsInChildren<PartyArt>(true)).FirstOrDefault();
            var mode = objects.SelectMany(g => g.GetComponentsInChildren<GameMode>(true)).First(m => m.GetType().Name.StartsWith(name, StringComparison.OrdinalIgnoreCase));
            mode.SetMapChoice(map);
            GroundTones.Use(mode.MapKey);
            var before = new HashSet<Renderer>(UnityEngine.Object.FindObjectsByType<Renderer>());
            // a maze stands only once its seed is known
            if (mode is LabyrinthMode) mode.GetType().GetMethod("Grow", Any).Invoke(mode, new object[] { int.Parse(Argument("-seed") ?? "7") });
            mode.ShowMap();
            // the hall as for four players
            if (mode is DynoMode) 
            {
                // its hall is built as it wakes, which the editor doesn't do by itself
                foreach (var hall in UnityEngine.Object.FindObjectsByType<DynoUnderHall>())
                    if (hall.transform.childCount == 0) typeof(DynoUnderHall).GetMethod("Awake", Any).Invoke(hall, null);
                mode.GetType().GetMethod("EnsureHallCount", Any).Invoke(mode, new object[] { 4 });
            }
            var renderers = UnityEngine.Object.FindObjectsByType<Renderer>().Where(r => !before.Contains(r) && r.enabled).ToList();
            long triangles = 0;
            foreach (var r in renderers)
            {
                var mesh = r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                if (mesh) for (int i = 0; i < mesh.subMeshCount; i++) triangles += mesh.GetIndexCount(i) / 3;
            }
            Debug.Log($"[ArenaStills] {name}:{map} {tag}: {renderers.Count} renderers, {triangles} triangles, " +
                      $"{renderers.SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().Count()} materials, {UnityEngine.Object.FindObjectsByType<Light>().Count(l => l.enabled && l.type != LightType.Directional)} lamps");
            foreach (var r in renderers)
                if (r.sharedMaterials.Any(m => !m || !m.shader || m.shader.name == "Hidden/InternalErrorShader")) Debug.LogWarning($"[ArenaStills] {name}:{map} no material on {r.name}");

            // the temple's giant, five seconds into its waking
            if (tag.Contains("wake") && mode.GetType().GetProperty("Current", Any)?.GetValue(mode) is { } built)
                built.GetType().GetMethod("Wake", Any)?.Invoke(built, new object[] { 14.0 });

            if (tag.Contains("splash")) Crowns(mode);

            var middle = mode.GetType().GetField("center", Any)?.GetValue(mode) is Vector3 c ? c
                : mode.GetType().GetProperty("center", Any)?.GetValue(mode) is Vector3 own ? own : Vector3.zero;
            bool night = mode is NightHuntMode;
            var air = UnityEngine.Object.FindObjectsByType<DriftAtmosphere>().FirstOrDefault(a => !night);
            MapStill.Set(air, name);
            if (night) Night(mode, map);
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>())
                if (!ps.transform.parent || !ps.transform.parent.GetComponentInParent<ParticleSystem>()) ps.Simulate(6f, true, true, true);

            var views = Argument("-views");
            var shots = new List<(string, Vector3, Vector3, float)>();
            if (mode is LabyrinthMode && views == null)
            {
                Maze(mode, Path.Combine(folder, $"{name}{map}"), tag);
                return;
            }
            if (mode is DynoMode && views == null) shots.AddRange(DynoViews(mode));
            else
            if (night)
            {
                // one work site as it stands in a round, half done
                Physics.SyncTransforms();
                var spots = (List<Vector3>)mode.GetType().GetField("patrol", Any).GetValue(mode);
                var marker = mode.GetType().GetMethod("MakeTaskMarker", Any).Invoke(mode, new object[] { 1 });
                if (marker.GetType().GetField("pad").GetValue(marker) is Material pad) pad.SetFloat("_Progress", 0.45f);
                shots.Add(("task", spots[1] + new Vector3(4f, 5f, -13f), spots[1] + Vector3.up * 0.6f, 60f));
            }
            if (views == null)
            {
                shots.Add(("far", middle + new Vector3(70f, 75f, -110f), middle, 55f));
                for (int i = 0; i < 3; i++)
                {
                    var at = mode.GetSpawnPose(i);
                    Vector3 ahead = at.rotation * Vector3.forward;
                    if (night) Beams(at.position, ahead);
                    shots.Add(("car" + i, at.position - ahead * 7.5f + Vector3.up * 2.8f, at.position + ahead * 6f + Vector3.up, 65f));
                }
            }
            else
                foreach (string view in views.Split(';').Where(v => v.Contains('=')))
                {
                    var n = view.Substring(view.IndexOf('=') + 1).Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                    var from = middle + new Vector3(n[0], n[1], n[2]);
                    var to = middle + new Vector3(n[3], n[4], n[5]);
                    // a car stands in front of a low camera
                    if (night && n[1] < 8f) Beams(from + (to - from).normalized * 7f + Vector3.down, Vector3.ProjectOnPlane(to - from, Vector3.up).normalized);
                    shots.Add((view.Substring(0, view.IndexOf('=')), from, to, n.Length > 6 ? n[6] : 60f));
                }
            Debug.Log("[Load]\n" + MapLoadCount.Views($"{name}:{map} {tag}", shots.Where(v => v.Item1 != "far").Select(v => (v.Item2, v.Item3)).ToList()));
            if (Argument("-cullcheck") != null)
            {
                var streets = new List<(Vector3, Vector3)>();
                for (int i = 0; i < 16; i++)
                {
                    var at = mode.GetSpawnPose(i);
                    var ahead = Quaternion.Euler(0f, i * 47f, 0f) * at.rotation * Vector3.forward;
                    streets.Add((at.position + Vector3.up * 2.6f, at.position + ahead * 8f + Vector3.up * 1.6f));
                }
                Debug.Log("[Load]\n" + MapLoadCount.Check($"{name}{map}", streets, folder));
                return;
            }
            foreach (var (view, from, to, fov) in shots)
                MapStill.Shoot(Path.Combine(folder, $"{name}{map}_{view}_{tag}.jpg"), from, to, fov, 1280, 720);
        }

        // the mode's own views from a car on the way out, its mist on
        static void Maze(GameMode mode, string stem, string tag)
        {
            Physics.SyncTransforms();
            object Get(string field) => mode.GetType().GetField(field, Any).GetValue(mode);
            var path = (List<Vector2Int>)Get("templatePath");
            Vector3 Cell(int i) => (Vector3)mode.GetType().GetMethod("CellWorld", Any).Invoke(mode,
                new[] { mode.GetType().GetMethod("MapCell", Any).Invoke(mode, new object[] { path[Mathf.Min(i, path.Count - 1)], 0 }) });
            var car = new GameObject("at").transform;
            // what hiding behind the walls leaves out, and whether any of it was in the picture
            bool checking = Argument("-cullcheck") != null;
            var poses = new List<(Vector3, Vector3)>();
            for (int i = 1; checking && i + 1 < path.Count && poses.Count < 24; i += 3)
                foreach (int view in new[] { 0, 2 })
                {
                    car.SetPositionAndRotation(Cell(i) + Vector3.up * 0.1f, Quaternion.LookRotation(Cell(i + 1) - Cell(i)));
                    mode.GetType().GetField("view", Any).SetValue(mode, Enum.ToObject(typeof(LabyrinthMode.MazeView), view));
                    mode.GetType().GetField("viewRead", Any).SetValue(mode, true);
                    mode.GetType().GetField("viewOf", Any).SetValue(mode, null);
                    if (mode.CameraPose(car, out var p, out var r, out _)) poses.Add((p, p + r * Vector3.forward * 10f));
                }
            if (checking)
            {
                foreach (bool on in new[] { false, true })
                {
                    MapCulling.On = on;
                    Debug.Log($"[Load]\nhiding {on} " + MapLoadCount.Views(Path.GetFileName(stem), poses));
                }
                Debug.Log("[Load]\n" + MapLoadCount.Check(Path.GetFileName(stem), poses, Path.GetDirectoryName(stem)));
                return;
            }
            foreach (var (i, view) in new[] { (3, 0), (3, 2), (12, 1), (12, 2), (22, 0), (22, 2) })
            {
                car.SetPositionAndRotation(Cell(i) + Vector3.up * 0.1f, Quaternion.LookRotation(Cell(i + 1) - Cell(i)));
                mode.GetType().GetField("view", Any).SetValue(mode, Enum.ToObject(typeof(LabyrinthMode.MazeView), view));
                mode.GetType().GetField("viewRead", Any).SetValue(mode, true);
                mode.GetType().GetField("viewOf", Any).SetValue(mode, null);
                if (!mode.CameraPose(car, out var p, out var r, out float fov)) continue;
                MapStill.Shoot($"{stem}_{(view == 0 ? "top" : view == 1 ? "turn" : "car")}{i}_{tag}.jpg", p, p + r * Vector3.forward * 10f, fov, 1280, 720);
            }
        }

        static List<(string, Vector3, Vector3, float)> DynoViews(GameMode mode)
        {
            var shots = new List<(string, Vector3, Vector3, float)>();
            // the pose at the end of the sweep and at its start
            foreach (var (name, time) in new[] { ("seat", 99f), ("wide", 0f) })
            {
                mode.GetType().GetField("cameraIntroTime", Any).SetValue(mode, time);
                var at = new GameObject("at").transform;
                at.position = mode.GetSpawnPose(1).position;
                if (mode.CameraPose(at, out var p, out var r, out float fov)) shots.Add((name, p, p + r * Vector3.forward * 10f, fov));
            }
            return shots;
        }

        // four water crowns side by side, a fifth of their life apart
        static void Crowns(GameMode mode)
        {
            var at = (Vector3)mode.GetType().GetField("center", Any).GetValue(mode) + Vector3.up * 0.2f;
            var ring = (Mesh)typeof(WaterCrown).GetMethod("Ring", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject("Crown");
                go.transform.position = at + Vector3.right * (i * 7f - 10.5f);
                go.AddComponent<MeshFilter>().sharedMesh = ring;
                var look = new Material(Shader.Find("CarParty/Fx Water Crown"));
                look.SetFloat("_Seed", i * 7.3f);
                look.SetFloat("_Age", 0.12f + i * 0.2f);
                look.SetVector("_Size", new Vector4(2.1f, 2.4f));
                var shown = go.AddComponent<MeshRenderer>();
                shown.sharedMaterial = look;
                shown.bounds = new Bounds(go.transform.position, Vector3.one * 14f);
            }
        }

        // the night the mode sets for a hider while a round is on
        internal static void Night(GameMode mode, int map)
        {
            foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
                if (light.type == LightType.Directional) light.enabled = light.name.IndexOf("moon", StringComparison.OrdinalIgnoreCase) >= 0;
            mode.GetType().GetMethod("SetNight", Any).Invoke(mode, new object[] { true, false });
            RenderSettings.sun = null;
            if (map == 2) (RenderSettings.fogDensity, RenderSettings.fogColor, RenderSettings.ambientLight) = (Shroom<float>("HiderDensity"), Shroom<Color>("HiderFog"), Shroom<Color>("HiderAmbient"));
            // MapStill's camera shows the sky: here it is the fog's colour
            var sky = new Material(Shader.Find("Unlit/Color")) { color = RenderSettings.fogColor };
            RenderSettings.skybox = sky;
        }

        static T Shroom<T>(string field) => (T)typeof(NightHuntMode).Assembly.GetTypes().First(t => t.Name == "HauntShroomRig")
            .GetField(field, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).GetValue(null);

        internal static void Beams(Vector3 at, Vector3 ahead)
        {
            foreach (float side in new[] { -0.7f, 0.7f })
            {
                var lamp = new GameObject("MapStill beam").AddComponent<Light>();
                lamp.type = LightType.Spot;
                lamp.transform.position = at + Vector3.up * 0.75f + ahead * 2.2f + Vector3.Cross(Vector3.up, ahead) * side;
                lamp.transform.rotation = Quaternion.LookRotation(ahead + Vector3.down * 0.08f);
                (lamp.range, lamp.spotAngle, lamp.innerSpotAngle, lamp.intensity) = (34f, 58f, 22f, 45f);
                lamp.color = new Color(1f, 0.93f, 0.8f);
            }
        }

        static string Argument(string name)
        {
            var all = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(all, name);
            return i >= 0 && i + 1 < all.Length ? all[i + 1] : null;
        }
    }
}

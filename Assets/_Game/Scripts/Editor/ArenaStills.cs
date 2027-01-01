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
            PrototypeBuilder.UpdatePartyMaps();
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
            if (mode is DynoMode) mode.GetType().GetMethod("EnsureHallCount", Any).Invoke(mode, new object[] { int.Parse(Argument("-bays") ?? "4") });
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
            // a minefield late in a round: every third mine gone off
            if (tag.Contains("blown") && UnityEngine.Object.FindAnyObjectByType<MineCourse>() is { } mined)
                mined.Dig(mined.LayMines(0.45f, 7).Select((m, i) => m ? i : -1).Where((i, k) => i >= 0 && i % 3 == 0).ToList(), new List<int>(), 7);
            if (tag.Contains("trail") && mode is TronMode) PrototypeBuilder.LayTronTrails(mode);
            if (tag.Contains("wet") && mode is PaintMode) PaintPreview.Show(mode);

            var middle = mode.GetType().GetField("center", Any)?.GetValue(mode) is Vector3 c ? c
                : mode.GetType().GetProperty("center", Any)?.GetValue(mode) is Vector3 own ? own : Vector3.zero;
            bool night = mode is NightHuntMode;
            var air = UnityEngine.Object.FindObjectsByType<DriftAtmosphere>().FirstOrDefault(a => !night);
            MapStill.Set(air, name);
            if (mode is DynoMode)
            {
                var hall = UnityEngine.Object.FindObjectsByType<DynoHall>().First();
                hall.FaceBay(Mathf.Min(1, hall.Count - 1));
                hall.PreviewMirror(MapStill.Style == SkyStyle.Night ? 0.5f : 1f);
            }
            if (night) Night(mode, map);
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>())
                if (!ps.transform.parent || !ps.transform.parent.GetComponentInParent<ParticleSystem>()) ps.Simulate(6f, true, true, true);

            var views = Argument("-views");
            // @file#: the views of each map in a file of its own, # is the map
            if (views != null && views.StartsWith("@")) views = File.ReadAllText(views.Substring(1).Replace("#", map.ToString()));
            var shots = new List<(string, Vector3, Vector3, float)>();
            if (mode is LabyrinthMode && views == null)
            {
                Maze(mode, Path.Combine(folder, $"{name}{map}"), tag);
                return;
            }
            if (mode is DynoMode && views == null) shots.AddRange(DynoViews(mode));
            else
            if (mode is LavaMode && map == 1 && views == null) shots.AddRange(ClimbViews(mode, middle));
            else
            if (mode is LavaMode && map > 1 && views == null) shots.AddRange(TrackViews(mode, middle));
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
            // asking for a start there would set the hall up for the players in the room: none
            if (mode is DynoMode && views == null) { }
            else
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
            var hall = UnityEngine.Object.FindObjectsByType<DynoHall>().First();
            var o = hall.transform.position;
            var at = new GameObject("at").transform;
            // the pose at the end of the sweep and at its start; then what the sweep and the podium pass
            foreach (var (name, time) in new[] { ("seat", 99f), ("wide", 0f) })
            {
                mode.GetType().GetField("cameraIntroTime", Any).SetValue(mode, time);
                at.position = hall.ScreenCenter;
                if (mode.CameraPose(at, out var p, out var r, out float fov)) shots.Add((name, p, p + r * Vector3.forward * 10f, fov));
            }
            if (Argument("-cars") != null) DynoCars(hall);
            float end = hall.Count * DynoHall.BayWidth * 0.5f;
            shots.Add(("left", o + new Vector3(1f, 2.4f, -8f), o + new Vector3(-end - 1.5f, 1.8f, 3f), 62f));
            shots.Add(("rig", o + new Vector3(DynoHall.BayX(1, hall.Count) + 3.1f, 1.9f, -4.6f), o + new Vector3(DynoHall.BayX(1, hall.Count), 0.8f, 1f), 50f));
            return shots;
        }

        // a car on every dyno, its tyres on the drums
        static void DynoCars(DynoHall hall)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
            Color[] paints = { new(0.1f, 0.3f, 0.9f), Color.red, Color.white, new(0.95f, 0.75f, 0.05f) };
            for (int i = 0; i < hall.Count; i++)
            {
                var go = UnityEngine.Object.Instantiate(prefab);
                var car = go.GetComponent<CarParty.Cars.CarVisuals>();
                car.DressInEditor = true;
                int model = i * 7 % car.Library.Count;
                for (int k = 0; k < 20000 && !car.WheelsReady(model, car.Kit); k++) System.Threading.Thread.Sleep(1);
                car.SetLook(new CarParty.Cars.CarVisuals.Look { model = model, color = paints[i % 4], rimColor = -1, hat = -1, kit = car.Kit, plate = "DYNO" });
                var at = hall.transform.position + Vector3.right * DynoHall.BayX(i, hall.Count);
                go.transform.position = at;
                float low = go.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).Min(r => r.bounds.min.y);
                go.transform.position += Vector3.up * (at.y + 0.6f - low);
            }
        }

        // a generated lava map from behind a car, at one of each thing on its road
        static List<(string, Vector3, Vector3, float)> TrackViews(GameMode mode, Vector3 middle)
        {
            int seed = int.Parse(Argument("-seed") ?? "3");
            var recipe = (LavaRecipe)mode.GetType().GetProperty("Recipe", Any).GetValue(mode);
            var road = (LavaRoad)mode.GetType().GetField("road", Any).GetValue(mode);
            var track = LavaTrack.For(recipe, seed);
            var found = new List<(string name, float s)> { ("start", 24f), ("bend", track.ToCorner(40f, out _) + 30f) };
            foreach (LavaEvent kind in Enum.GetValues(typeof(LavaEvent)))
                foreach (var it in track.stretches)
                    if (it.kind == kind)
                    {
                        found.Add((kind.ToString().ToLowerInvariant(), it.from - (kind == LavaEvent.Fissure ? 24f : 14f)));
                        break;
                    }
            float most = found.Max(f => f.s) * LavaRoute.Grade;
            // -lava <metres up>: only what stands in a round by then
            float lava = float.TryParse(Argument("-lava"), out float up) ? up : LavaClimbPath.LavaStart;
            if (Argument("-lava") != null)
            {
                most = lava + 12f;
                found.RemoveAll(f => f.s * LavaRoute.Grade < lava || f.s * LavaRoute.Grade > most + 12f);
                foreach (float on in new[] { 60f, 90f, 120f, 150f }) found.Add(("at" + on, lava / LavaRoute.Grade + on));
            }
            road.Refresh(seed, lava, most, 0);
            for (int i = 0; i < 400; i++)
            {
                road.Refresh(seed, lava, most, 99);
                System.Threading.Thread.Sleep(5);
                if (road.Standing > (most - lava) / 12f + 8f) break;
            }
            Physics.SyncTransforms();
            // in the game they go along with the camera
            var far = UnityEngine.Object.FindObjectsByType<MeshFilter>().FirstOrDefault(m => m.name == "Peaks");
            if (far)
            {
                var eye = track.At(Mathf.Max(lava, 0f) / LavaRoute.Grade + 100f).At(0f);
                far.transform.localPosition = new Vector3(eye.x, lava, eye.z);
                Debug.Log($"[ArenaStills] far mountains {far.sharedMesh.vertices.Where(v => v.y > 0f).Min(v => new Vector2(v.x, v.z).magnitude):0} m off, "
                    + $"{far.sharedMesh.vertices.Where(v => v.y > 0f && v.x < 0f && Mathf.Abs(v.z) < -v.x * 0.6f).Select(v => new Vector2(v.x, v.z).magnitude).DefaultIfEmpty(9999f).Min():0} m up the road");
            }
            Vector3 At(float s, float outBy, float over) => middle + track.At(s).At(outBy, over);
            var shots = found.Select(f => (f.name, At(f.s - 8f, 0f, 3.4f), At(f.s + 10f, 0f, 1f), 65f)).ToList();
            foreach (var (name, s) in found.Where(f => f.name is "bridge" or "fissure" or "tunnel" or "fork")) shots.Add((name + "over", At(s - 22f, 9f, 24f), At(s + 34f, 0f, 0f), 60f));
            foreach (var (name, s) in found.Where(f => f.name is "bridge" or "fissure" or "tunnel" or "fork"))
            {
                float on = s + (name == "fissure" ? 14f : 22f);
                shots.Add((name + "on", At(on - 8f, 1.5f, 3f), At(on + 8f, -0.5f, 0.4f), 65f));
            }
            shots.Add(("back", At(60f, 0f, 3.4f), At(20f, 0f, 0f), 65f));
            shots.Add(("air", At(0f, 0f, 190f) + new Vector3(60f, 0f, 120f), At(260f, 0f, 0f), 55f));
            Debug.Log($"[ArenaStills] legs {road.Standing}, {string.Join(", ", found.Select(f => f.name + " " + f.s.ToString("0")))}");
            return shots;
        }

        // rising lava's climb from behind a car at a few places on the road, with things lying on it, in the air and about to land
        static List<(string, Vector3, Vector3, float)> ClimbViews(GameMode mode, Vector3 middle)
        {
            var road = (LavaRoad)mode.GetType().GetField("road", Any).GetValue(mode);
            var falling = (LavaClimbFalls)mode.GetType().GetField("falling", Any).GetValue(mode);
            road.Refresh(1, LavaClimbPath.LavaStart, 40f, 99);
            var falls = new List<ClimbFall>();
            void Fall(int kind, float s, float outBy, float size, float left) => falls.Add(new ClimbFall
                { Id = falls.Count, Kind = (byte)kind, S = s, Out = outBy, Turn = 35f + falls.Count * 77f, Size = size, Lands = 100.0 + left, Breaks = left < 0f && left > -1f });
            Fall(0, 372f, -2.6f, 1f, -9f);
            Fall(2, 380f, 3f, 3.4f, -9f);
            Fall(1, 390f, 3.2f, 1f, -9f);
            Fall(3, 384f, -1.5f, 2.4f, 0.35f);
            Fall(0, 394f, -1f, 1f, 0.6f);
            Fall(2, 404f, 2f, 3.6f, 1f);
            Fall(3, 378f, 0.5f, 2.4f, -0.3f);
            Fall(3, 398f, -3f, 3f, 1.9f);
            // the last seconds played through, for the smoke and flames behind them
            foreach (float before in new[] { 9f, 5f, 3f }) falling.Refresh(falls, 100.0 - before);
            for (double now = 98.0; now <= 100.0; now += 0.04)
            {
                falling.Refresh(falls, now);
                foreach (var system in UnityEngine.Object.FindObjectsByType<ParticleSystem>())
                    if (system.transform.parent && system.transform.parent.name == "FxFallTrail") system.Simulate(0.04f, false, false, false);
            }
            Physics.SyncTransforms();
            Vector3 At(float s, float outBy, float over) => middle + LavaClimbPath.At(s).At(outBy, over);
            (string, Vector3, Vector3, float) Chase(string name, float s) => (name, At(s - 8f, 0f, 3.4f), At(s + 10f, 0f, 1f), 65f);
            return new List<(string, Vector3, Vector3, float)>
            {
                Chase("start", 24f), Chase("corner", 150f), Chase("lap", 700f), Chase("falls", 366f),
                ("near", At(364f, 0.5f, 1.7f), At(380f, 0.5f, 1.3f), 50f),
                ("edge", At(200f, -2f, 4f), At(260f, 30f, -14f), 65f),
                ("back", At(60f, 0f, 3.4f), At(20f, 0f, 0f), 65f),
                ("air", middle + new Vector3(230f, 130f, 330f), middle + Vector3.up * 55f, 55f),
            };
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

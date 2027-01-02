using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Fx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Stills and the load of maps that are scenes (the sumo's, a race's, a city's) with cars standing at their starts, without playing:
    /// from above, from behind three cars and low over the floor. The same views each time, so before and after can be laid side by side.</summary>
    /// <c>-batchmode -executeMethod CarParty.EditorTools.SceneStills.Capture -scenes Map_Sumo_Dam,... -tag after -out folder</c>, or <see cref="Take"/>.
    public static class SceneStills
    {
        public static void Capture()
        {
            foreach (string name in (Argument("-scenes") ?? "").Split(',').Where(s => s.Length > 0)) Debug.Log(Take(name, Argument("-out") ?? "output/scenestills", Argument("-tag") ?? "still"));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <param name="views">More views, from the map's middle: "name=x,y,z,tx,ty,tz,fov;..."</param>
        /// <param name="own">Only those.</param>
        public static string Take(string map, string folder, string tag, string views = null, bool own = false, int width = 1280)
        {
            Directory.CreateDirectory(folder);
            string scene = $"Assets/_Game/Scenes/Maps/{map}.unity";
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try { return Shoot(map, folder, tag, views, own, width); }
            finally
            {
                // opened afresh: a test run or a build saves the open scene, and the cars put out for the picture would then be in the map
                ShaderUtil.allowAsyncCompilation = async;
                EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            }
        }

        static string Shoot(string map, string folder, string tag, string views, bool own, int width)
        {
            MapLoadCount.BuildMaps();
            GroundTones.Use(map);
            var air = Object.FindObjectsByType<DriftAtmosphere>().FirstOrDefault();
            var centre = Object.FindObjectsByType<Transform>().FirstOrDefault(t => t.name == "MK_ARENA_CENTER");
            var middle = centre ? centre.position : air ? air.transform.position : Vector3.zero;
            var chase = MapLoadCount.SpawnViews();
            string load = MapLoadCount.Views(map + " " + tag, chase);
            PutCars(chase);
            MapStill.Set(air, map);
            var shots = new List<(string name, Vector3 from, Vector3 to, float fov)>();
            if (!own)
            {
                if (centre) shots.Add(("above", middle + new Vector3(62f, 68f, -96f), middle, 50f));
                foreach (int i in new[] { 0, chase.Count / 3, chase.Count * 2 / 3 }.Distinct()) shots.Add(("car" + i, chase[i].from + Vector3.up * 0.6f, chase[i].to, 62f));
                var near = chase[chase.Count / 2];
                var ahead = Vector3.ProjectOnPlane(near.to - near.from, Vector3.up).normalized;
                shots.Add(("near", near.to - Vector3.up * 0.1f + ahead * 2f + Vector3.up * 1.2f, near.to + ahead * 9f - Vector3.up, 55f));
            }
            shots.AddRange(Named(views, middle));
            foreach (var (name, from, to, fov) in shots) MapStill.Shoot(Path.Combine(folder, $"{map}_{name}_{tag}.jpg"), from, to, fov, width, width * 9 / 16);
            return load;
        }

        /// <summary>The same of a party map (Resources/PartyMaps), in a scene of its own: cars at some of its starts and along its "route" where it has
        /// one. Views in the map's own metres, as in <see cref="Take"/>. detail: the Detail setting to look with (0.6 low, 2 high).</summary>
        public static string TakeParty(string id, string folder, string tag, string views = null, bool own = false, int width = 1280, float detail = 2f)
        {
            Directory.CreateDirectory(folder);
            string was = EditorSceneManager.GetActiveScene().path;
            float bias = QualitySettings.lodBias, off = Shader.GetGlobalFloat("_MapPaintDetailOff");
            QualitySettings.lodBias = detail;
            Shader.SetGlobalFloat("_MapPaintDetailOff", detail < 0.8f ? 1f : 0f);
            GroundSets.Bind();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                var map = CarParty.Modes.PartyMap.Load(id, null, Vector3.zero);
                Physics.SyncTransforms();
                var at = map.Points("start").ToList();
                var way = map.Points("route").ToList();
                var stands = new List<Pose>();
                for (int i = 0; i < at.Count; i += Mathf.Max(1, at.Count / 6)) stands.Add(at[i]);
                float all = 0f;
                for (int i = 1; i < way.Count; i++) all += Vector3.Distance(way[i - 1].position, way[i].position);
                int first = stands.Count;
                foreach (float share in new[] { 0.14f, 0.38f, 0.62f, 0.86f })
                {
                    float left = share * all;
                    for (int i = 1; i < way.Count; i++)
                    {
                        float leg = Vector3.Distance(way[i - 1].position, way[i].position);
                        if (left > leg) { left -= leg; continue; }
                        var ahead = (way[i].position - way[i - 1].position).normalized;
                        stands.Add(new Pose(way[i - 1].position + ahead * left + Vector3.up * 0.5f, Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead, Vector3.up))));
                        break;
                    }
                }
                var chase = stands.Select(p => (from: p.position - p.forward * 7.5f + Vector3.up * 2.8f, to: p.position + p.forward * 6f + Vector3.up)).ToList();
                string load = MapLoadCount.Views(id + " " + tag, chase);
                PutCars(chase, chase.Count);
                MapStill.Set(Object.FindObjectsByType<DriftAtmosphere>().FirstOrDefault(), id);
                var shots = new List<(string name, Vector3 from, Vector3 to, float fov)>();
                if (!own)
                {
                    shots.Add(("start", chase[0].from + Vector3.up * 0.6f, chase[0].to, 62f));
                    for (int i = first; i < chase.Count; i++) shots.Add(("way" + (i - first + 1), chase[i].from + Vector3.up * 0.6f, chase[i].to, 62f));
                }
                shots.AddRange(Named(views, Vector3.zero));
                foreach (var (name, from, to, fov) in shots) MapStill.Shoot(Path.Combine(folder, $"{id}_{name}_{tag}.jpg"), from, to, fov, width, width * 9 / 16);
                return load;
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                QualitySettings.lodBias = bias;
                Shader.SetGlobalFloat("_MapPaintDetailOff", off);
                if (was.Length > 0) EditorSceneManager.OpenScene(was, OpenSceneMode.Single);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        static IEnumerable<(string name, Vector3 from, Vector3 to, float fov)> Named(string views, Vector3 middle)
        {
            foreach (string view in (views ?? "").Split(';').Where(v => v.Contains('=')))
            {
                var n = view.Substring(view.IndexOf('=') + 1).Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                yield return (view.Substring(0, view.IndexOf('=')), middle + new Vector3(n[0], n[1], n[2]), middle + new Vector3(n[3], n[4], n[5]), n.Length > 6 ? n[6] : 60f);
            }
        }

        static void PutCars(List<(Vector3 from, Vector3 to)> starts, int most = 8)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
            for (int i = 0; i < starts.Count; i += Mathf.Max(1, starts.Count / most))
            {
                var ahead = Vector3.ProjectOnPlane(starts[i].to - starts[i].from, Vector3.up).normalized;
                var at = starts[i].from + ahead * 7.5f;
                if (!Physics.Raycast(at + Vector3.up * 2f, Vector3.down, out var ground, 12f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var car = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                car.transform.SetPositionAndRotation(ground.point, Quaternion.LookRotation(ahead));
                float low = car.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).Min(r => r.bounds.min.y);
                car.transform.position += Vector3.up * (ground.point.y - low);
            }
        }

        static string Argument(string name)
        {
            var all = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(all, name);
            return i >= 0 && i + 1 < all.Length ? all[i + 1] : null;
        }
    }
}

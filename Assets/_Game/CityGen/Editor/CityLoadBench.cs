using System;
using System.Linq;
using System.Text;
using CarParty.Cities.Game;
using CarParty.TrackGen;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.Cities.EditorTools
{
    /// <summary>How long a city takes to build, step by step, and a fingerprint of what came out (the plan, every object's place, every
    /// mesh made): a faster builder has to build the same city. -executeMethod CarParty.Cities.EditorTools.CityLoadBench.Batch</summary>
    public static class CityLoadBench
    {
        public static void Batch()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Maps/Map_Cops_Gen_Kiyi.unity");
            var map = UnityEngine.Object.FindObjectsByType<CityMap>().First();
            for (int round = 0; round < 2; round++)
            {
                // the second as in the game: its sums worked out before on another core
                if (round == 1)
                {
                    var clump = CityWork.Clump.Of(map.Definition.kit);
                    MapAhead.Start(map.Definition, () => CityWork.Make(map.Definition, clump, false, true)).Wait();
                }
                BuildClock.Clear();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                map.Build();
                double built = clock.Elapsed.TotalMilliseconds;
                clock.Restart();
                clock.Restart();
                var ahead = CityWork.Make(map.Definition, null, false, true);
                double worked = clock.Elapsed.TotalMilliseconds;
                clock.Restart();
                var points = new CityCopsPlan(map.Plan, map.Definition.seed);
                double cops = clock.Elapsed.TotalMilliseconds;
                var log = new StringBuilder($"[CityLoadBench] round {round}: build {built:0} ms, starts and loot {cops:0} ms, all that can be done ahead {worked:0} ms\n");
                foreach (var (step, ms) in BuildClock.Steps.OrderByDescending(s => s.ms).Take(24)) log.AppendLine($"[CityLoadBench]   {ms,7:0.0}  {step}");
                log.AppendLine($"[CityLoadBench] print {Print(map, points):X16}");
                Debug.Log(log);
            }
        }

        static ulong Print(CityMap map, CityCopsPlan points)
        {
            ulong h = 14695981039346656037;
            void Int(int v) { unchecked { h = (h ^ (uint)v) * 1099511628211; } }
            void Add(Vector3 v) { Int(Mathf.RoundToInt(v.x * 1000f)); Int(Mathf.RoundToInt(v.y * 1000f)); Int(Mathf.RoundToInt(v.z * 1000f)); }
            var parts = new StringBuilder("[CityLoadBench] parts");
            void Part(string name) => parts.Append($" {name} {h:X16}");
            Int(map.Plan.Hash());
            foreach (var b in map.Plan.buildings) { Add(b.at); Add(b.size); }
            foreach (var p in map.Plan.props) Add(p.at);
            Part("plan");
            foreach (var t in map.GetComponentsInChildren<Transform>(true))
            {
                foreach (char c in t.name) Int(c);
                if (t.parent && t.parent.name is "Ground" or "Generated" && t != map.transform) Part(t.name.Replace(" ", "_") + (t.TryGetComponent(out MeshFilter f) && f.sharedMesh ? "," + f.sharedMesh.vertexCount : ""));
                Add(t.position);
                Add(t.eulerAngles);
                Add(t.lossyScale);
                Int(t.GetComponents<Component>().Length);
                if (t.TryGetComponent(out MeshFilter filter) && filter.sharedMesh && filter.sharedMesh.isReadable)
                {
                    foreach (var v in filter.sharedMesh.vertices) Add(v);
                    foreach (int i in filter.sharedMesh.triangles) Int(i);
                }
            }
            Part("all");
            Debug.Log(parts);
            foreach (var p in points.police.Concat(points.robbers).Concat(points.roads)) { Add(p.at); Add(p.front); }
            foreach (var p in points.loot) Add(p);
            foreach (var p in points.escapes) Add(p.at);
            return h;
        }
    }
}

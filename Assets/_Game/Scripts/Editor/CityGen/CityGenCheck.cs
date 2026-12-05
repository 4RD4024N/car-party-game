using System.Collections.Generic;
using System.Linq;
using CarParty.CityGen;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Plans many seeds and settings and checks what a player would trip over: every crossing reachable by street traffic, no dead
    /// ends, nothing solid on a street, no start inside a building, enough starts, loot and exits, the same city twice from one seed;
    /// then builds one city as Hırsız Polis and as Trafikte Saklambaç would. Batch: -executeMethod CarParty.EditorTools.CityGenCheck.Run
    /// </summary>
    public static class CityGenCheck
    {
        [MenuItem("Car Party/Map Generator/Check Generator", priority = 40)]
        public static void Menu() => Debug.Log(Check(out _));

        public static void Run()
        {
            string report = Check(out bool ok);
            Debug.Log(report);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static string Check(out bool ok)
        {
            var problems = new List<string>();
            var lines = new List<string>();
            int plans = 0;
            double slowest = 0;
            foreach (var theme in new[] { CityTheme.Mixed, CityTheme.Downtown, CityTheme.Residential, CityTheme.Industrial })
                foreach (int blocks in new[] { 3, 5, 8, 10 })
                    foreach (float jitter in new[] { 0f, 0.12f, 0.25f })
                        foreach (float merge in new[] { 0f, 0.5f })
                            for (int seed = 1; seed <= 3; seed++)
                            {
                                var d = ScriptableObject.CreateInstance<CityMapDefinition>();
                                d.name = "Check";
                                d.theme = theme;
                                d.blocksX = blocks;
                                d.blocksZ = Mathf.Max(3, blocks - seed % 2);
                                d.jitter = jitter;
                                d.mergeBlocks = merge;
                                d.blockSize = 56f + seed * 15f;
                                d.seed = seed * 7919 + blocks;
                                d.parks = d.carParks = d.plazas = 0.15f;
                                var layout = CityLayoutPlanner.Plan(d);
                                plans++;
                                slowest = System.Math.Max(slowest, layout.milliseconds);
                                string tag = $"{theme}/{blocks}x{d.blocksZ}/j{jitter}/m{merge}/s{d.seed}";
                                foreach (var p in Inspect(layout, d)) problems.Add($"{tag}: {p}");
                                var again = CityLayoutPlanner.Plan(d);
                                if (again.boxes.Count != layout.boxes.Count || again.surfaces.Count != layout.surfaces.Count
                                    || (layout.boxes.Count > 0 && again.boxes[layout.boxes.Count / 2].center != layout.boxes[layout.boxes.Count / 2].center))
                                    problems.Add($"{tag}: not the same city twice from one seed");
                                Object.DestroyImmediate(d);
                            }
            lines.Add($"[CityGen] {plans} plans checked, slowest {slowest:0} ms, {problems.Count} problems.");

            // one city built for real, both ways
            CityMapDefinition sample = null;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                // made after the new scene, which destroys loose objects
                sample = ScriptableObject.CreateInstance<CityMapDefinition>();
                sample.name = "CheckSample";
                sample.seed = 4242;
                var go = new GameObject("City");
                var generator = go.AddComponent<CityGenerator>();
                generator.BuildOnLoad = false;
                generator.Definition = sample;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var built = generator.Generate();
                double ms = watch.Elapsed.TotalMilliseconds;
                int renderers = go.GetComponentsInChildren<Renderer>(true).Length, colliders = go.GetComponentsInChildren<Collider>(true).Length;
                int links = go.GetComponentsInChildren<CarParty.Core.MapLinks>(true).Length;
                lines.Add($"[CityGen] Hırsız Polis build: {ms:0} ms, {renderers} renderers, {colliders} colliders, {built.loot.Count} loot, map links {links}.");
                if (links != 1) problems.Add("Hırsız Polis build has no MapLinks");
                generator.Clear();

                var city = new TrafficCity(new Vector3(0f, 300f, -2000f), 5150, null);
                watch.Restart();
                CityGenTraffic.Build(city, sample, null);
                lines.Add($"[CityGen] Trafikte Saklambaç build: {watch.Elapsed.TotalMilliseconds:0} ms, {city.Nodes.Count} crossings, {city.Lanes.Count} lanes, " +
                          $"{city.HiderSpawns.Count} hider / {city.HunterSpawns.Count} police starts, navigation {(city.Navigation != null ? "ok" : "missing")}.");
                if (city.Lanes.Count == 0 || !city.Root) problems.Add("Trafikte Saklambaç build made no lanes");
                for (int l = 0; l < city.Lanes.Count; l++)
                    if (city.Lanes[l].index != l || city.Out[city.Lanes[l].from].IndexOf(l) < 0) problems.Add($"lane {l} is not where TrafficSim looks for it");
                if (city.Root) Object.DestroyImmediate(city.Root.gameObject);
            }
            finally
            {
                if (sample) Object.DestroyImmediate(sample);
                setup = setup.Where(s => System.IO.File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }

            ok = problems.Count == 0;
            foreach (var p in problems.Take(40)) lines.Add("  PROBLEM " + p);
            if (problems.Count > 40) lines.Add($"  ... and {problems.Count - 40} more");
            lines.Add(ok ? "[CityGen] CHECK OK" : "[CityGen] CHECK FAILED");
            return string.Join("\n", lines);
        }

        static IEnumerable<string> Inspect(CityLayout layout, CityMapDefinition d)
        {
            // street traffic reaches every crossing that has streets, and none is a dead end
            var seen = new bool[layout.nodes.Count];
            var queue = new Queue<int>();
            int start = layout.degree.FindIndex(x => x > 0);
            if (start < 0) { yield return "no streets"; yield break; }
            queue.Enqueue(start);
            seen[start] = true;
            while (queue.Count > 0)
            {
                int n = queue.Dequeue();
                foreach (int l in layout.outLanes[n])
                {
                    int to = layout.lanes[l].to;
                    if (seen[to]) continue;
                    seen[to] = true;
                    queue.Enqueue(to);
                }
            }
            for (int n = 0; n < layout.nodes.Count; n++)
            {
                if (layout.degree[n] > 0 && !seen[n]) yield return $"crossing {n} cut off";
                if (layout.degree[n] == 1) yield return $"crossing {n} is a dead end";
            }
            foreach (var lane in layout.lanes)
                if (lane.length < 5f || float.IsNaN(lane.length)) yield return $"lane {lane.from}->{lane.to} is {lane.length:0.0} m";

            // nothing solid on a street (walls and the tunnels stand outside the ring)
            var streets = layout.edges.Where(e => !e.removed).Select(e => (a: layout.nodes[e.a], b: layout.nodes[e.b])).ToList();
            int onStreet = 0;
            foreach (var box in layout.boxes)
            {
                if (!box.collider || box.kind == CityBoxKind.Ground || box.kind == CityBoxKind.Wall || box.kind == CityBoxKind.Portal) continue;
                if (float.IsNaN(box.center.x) || float.IsNaN(box.size.x)) { yield return $"{box.name} has no place"; continue; }
                foreach (var corner in Corners(box))
                {
                    float near = streets.Min(s => Distance(corner, s.a, s.b));
                    if (near < TrafficCity.RoadHalf - 0.05f) { onStreet++; break; }
                }
            }
            if (onStreet > 0) yield return $"{onStreet} solid things reach onto a street";

            // no start inside a building
            var buildings = layout.boxes.Where(b => b.collider && b.kind == CityBoxKind.Building).ToList();
            var starts = layout.copSpawns.Concat(layout.robberSpawns).Concat(layout.respawns).Concat(layout.hiderSpawns)
                .Select(p => new Vector2(p.position.x, p.position.z)).Concat(layout.loot);
            int buried = starts.Count(p => buildings.Any(b => InBox(p, b, 1f)));
            if (buried > 0) yield return $"{buried} starts or loot inside a building";

            if (layout.copSpawns.Count < 2) yield return $"{layout.copSpawns.Count} police starts";
            if (layout.robberSpawns.Count < 2) yield return $"{layout.robberSpawns.Count} robber starts";
            if (layout.hideout == null) yield return "no hideout";
            if (layout.escapes.Count < 1) yield return "no escape";
            if (layout.loot.Count < Mathf.Min(3, d.lootPoints)) yield return $"{layout.loot.Count} loot points";
            if (layout.respawns.Count < 4) yield return $"{layout.respawns.Count} put-back points";
            if (layout.hiderSpawns.Count < 4) yield return $"{layout.hiderSpawns.Count} hider starts";
            if (layout.nodes.Count > 640) yield return "more crossings than TrafficCity holds";
        }

        static IEnumerable<Vector2> Corners(CityBox box)
        {
            var f = new Vector2(Mathf.Sin(box.yaw * Mathf.Deg2Rad), Mathf.Cos(box.yaw * Mathf.Deg2Rad));
            float sx = box.cylinder ? box.size.x : box.size.x, sz = box.cylinder ? box.size.x : box.size.z;
            return CityLayoutPlanner.Quad(new Vector2(box.center.x, box.center.z), f, sz, sx);
        }

        static bool InBox(Vector2 p, CityBox box, float margin)
        {
            var f = new Vector2(Mathf.Sin(box.yaw * Mathf.Deg2Rad), Mathf.Cos(box.yaw * Mathf.Deg2Rad));
            var r = CityLayoutPlanner.Right(f);
            Vector2 rel = p - new Vector2(box.center.x, box.center.z);
            return Mathf.Abs(Vector2.Dot(rel, r)) < box.size.x * 0.5f + margin && Mathf.Abs(Vector2.Dot(rel, f)) < box.size.z * 0.5f + margin;
        }

        static float Distance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return Vector2.Distance(p, a + ab * t);
        }
    }
}

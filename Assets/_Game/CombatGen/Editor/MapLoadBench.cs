using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using CarParty.TrackGen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.CombatGen.EditorTools
{
    /// <summary>
    /// How long each map built on load takes to build, step by step, and a fingerprint of what came out (land, paint, plants, meshes,
    /// places, colliders), so a faster builder can be shown to build the same map. Writes output/perf/map-load-&lt;label&gt;.txt.
    /// Batch mode: -executeMethod CarParty.CombatGen.EditorTools.MapLoadBench.Batch -label before [-maps Race_Summit,Lobby]
    /// </summary>
    public static class MapLoadBench
    {
        const string MapFolder = "Assets/_Game/Scenes/Maps/";
        static readonly string[] Maps =
        {
            "Map_Combat_Gen_Summit", "Map_Combat_Gen_Military", "Map_Combat_Gen_Meadow", "Map_Combat_Gen_Jungle", "Map_Combat_Gen_Coast", "Map_Combat_Gen_Airport",
            "Map_Race_Summit", "Map_Race_Plains", "Map_Race_Forest", "Map_Race_Marina", "Map_Race_MarinaCoast",
            "Map_Race_DesertCanyon", "Map_Race_DesertDunes", "Map_Race_AirportTerminal", "Map_Race_AirportHangar", "Map_Lobby",
            "Map_Drift_Gen_Rize", "Map_Drift_Gen_Port", "Map_Drift_Gen_Airport", "Map_Drift_Gen_Desert",
        };

        public static void Batch()
        {
            var args = Environment.GetCommandLineArgs();
            string After(string key) => Array.IndexOf(args, key) is var i && i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            var only = After("-maps")?.Split(',');
            Run(After("-label") ?? "now", only == null ? Maps : Maps.Where(m => only.Any(m.EndsWith)).ToArray());
        }

        [MenuItem("Car Party/Perf/Measure Map Building")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Run("now", Maps);
        }

        static void Run(string label, string[] maps)
        {
            Directory.CreateDirectory("output/perf");
            string file = $"output/perf/map-load-{label}.txt";
            var text = new StringBuilder();
            foreach (string map in maps)
            {
                EditorSceneManager.OpenScene(MapFolder + map + ".unity", OpenSceneMode.Single);
                // the third as in the game, its sums worked out before on another core. The second build: the first also pays for the JIT and for reading prefabs
                foreach (int pass in new[] { 1, 2, 3 })
                {
                    double ahead = pass == 3 ? WorkAhead() : 0.0;
                    BuildClock.Clear();
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    Transform root = null;
                    foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    {
                        foreach (var g in go.GetComponentsInChildren<TrackGenerator>(true))
                            if (g.BuildOnLoad) { g.Generate(); root = g.transform.Find(TrackGenerator.GeneratedRootName); }
                        foreach (var g in go.GetComponentsInChildren<CombatTrackGenerator>(true))
                            if (g.BuildOnLoad) { g.Generate(); root = g.transform.Find(CombatTrackGenerator.GeneratedRootName); }
                    }
                    double ms = watch.Elapsed.TotalMilliseconds;
                    text.AppendLine($"== {map} pass {pass}  {ms:0} ms" + (pass == 3 ? $", ahead {ahead:0} ms" : ""));
                    if (pass == 1 || !root) continue;
                    foreach (var (step, took) in BuildClock.Steps.OrderByDescending(s => s.ms))
                        if (took >= 5) text.AppendLine($"   {took,7:0} ms  {step}");
                    text.AppendLine("   prints " + Print(root));
                }
                File.WriteAllText(file, text.ToString());
            }
            Debug.Log("[MapLoadBench] " + file);
        }

        static double WorkAhead()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (var g in go.GetComponentsInChildren<TrackGenerator>(true)) if (g.BuildOnLoad) TrackGenerator.WorkAhead(g.Definition).Wait();
                foreach (var g in go.GetComponentsInChildren<CombatTrackGenerator>(true)) if (g.BuildOnLoad) CombatTrackGenerator.WorkAhead(g.Definition).Wait();
            }
            return watch.Elapsed.TotalMilliseconds;
        }

        /// <summary>One number per kind of thing built, the same whenever the map is.</summary>
        public static string Print(Transform root)
        {
            var parts = new List<string>();
            foreach (var terrain in root.GetComponentsInChildren<Terrain>(true))
            {
                var data = terrain.terrainData;
                int res = data.heightmapResolution;
                parts.Add("heights " + Hash(data.GetHeights(0, 0, res, res)));
                if (data.alphamapLayers > 0) parts.Add("paint " + Hash(data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight)));
                parts.Add($"trees {data.treeInstanceCount}:" + Hash(data.treeInstances));
                for (int i = 0; i < data.detailPrototypes.Length; i++)
                    parts.Add("grass " + Hash(data.GetDetailLayer(0, 0, data.detailWidth, data.detailHeight, i)));
            }
            ulong meshes = Seed, places = Seed, solids = Seed;
            int count = 0;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                count++;
                meshes = Mix(meshes, (ulong)mesh.vertexCount);
                if (!mesh.isReadable) continue;
                meshes = Mix(meshes, Number(mesh.vertices));
                meshes = Mix(meshes, Number(mesh.normals));
                meshes = Mix(meshes, Number(mesh.uv));
                meshes = Mix(meshes, Number(mesh.triangles));
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) places = Mix(places, Number(new[] { t.localToWorldMatrix }));
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
                solids = Mix(solids, c is BoxCollider b ? Number(new[] { b.center, b.size }) : c is CapsuleCollider p ? Number(new[] { p.center, new Vector3(p.radius, p.height) })
                    : c is MeshCollider m && m.sharedMesh ? (ulong)m.sharedMesh.vertexCount : 1);
            parts.Add($"meshes {count}:{meshes:x} places {places:x} colliders {solids:x}");
            return string.Join(" | ", parts);
        }

        const ulong Seed = 14695981039346656037;
        static ulong Mix(ulong h, ulong v) => (h ^ v) * 1099511628211;

        static ulong Number<T>(T[] values) where T : struct
        {
            ulong h = Seed;
            foreach (byte b in MemoryMarshal.AsBytes(new ReadOnlySpan<T>(values))) h = Mix(h, b);
            return h;
        }

        static string Hash<T>(T[] values) where T : struct => Number(values).ToString("x");
        static string Hash<T>(T[,] values) where T : struct => Hash(values.Cast<T>().ToArray());
        static string Hash<T>(T[,,] values) where T : struct => Hash(values.Cast<T>().ToArray());
    }
}

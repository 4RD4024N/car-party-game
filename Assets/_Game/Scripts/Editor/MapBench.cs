using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using CarParty.Fx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Several map jobs in one start of the editor: run builders, then take stills of map scenes and count their load, into ArtSource/Renders/maps.</summary>
    /// <c>-batchmode -executeMethod CarParty.EditorTools.MapBench.Run -do "Namespace.Type.Method;..." -shots "Scene|name=x,y,z,tx,ty,tz,fov|name=...;Scene|..." -tag before [-ruts]</c>
    /// Views are in the frame of the scene's first root. <c>-ruts</c>: tyre tracks are pressed into soft ground before the lens.
    public static class MapBench
    {
        const BindingFlags Any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        public static void Run()
        {
            ShaderUtil.allowAsyncCompilation = false;
            int failed = 0;
            foreach (string job in (Argument("-do") ?? "").Split(';').Select(s => s.Trim()).Where(s => s.Length > 0)) failed += Do(job) ? 0 : 1;
            string tag = Argument("-tag") ?? "still";
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", "Renders", "maps"));
            Directory.CreateDirectory(folder);
            foreach (string item in (Argument("-shots") ?? "").Split(';').Where(s => s.Length > 0))
                try { Shots(item.Split('|'), tag, folder); }
                catch (Exception e)
                {
                    failed++;
                    Debug.LogError($"[MapBench] {item}: {e}");
                }
            Debug.Log($"[MapBench] done, {failed} failed");
            if (Application.isBatchMode) EditorApplication.Exit(failed == 0 ? 0 : 1);
        }

        /// <summary>Every pass of every shader of the game compiled as its material would: nothing may come out magenta. For <c>-do</c>.</summary>
        public static string Shaders()
        {
            var bad = new List<string>();
            var all = AssetDatabase.FindAssets("t:Shader", new[] { "Assets/_Game" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray();
            foreach (string path in all)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (!shader) continue;
                var look = new Material(shader);
                for (int i = 0; i < look.passCount; i++) ShaderUtil.CompilePass(look, i, true);
                UnityEngine.Object.DestroyImmediate(look);
                if (ShaderUtil.GetShaderMessages(shader).Any(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)) bad.Add(shader.name);
            }
            if (bad.Count > 0) throw new InvalidOperationException("do not compile: " + string.Join(", ", bad));
            return $"{all.Length} shaders compile";
        }

        static bool Do(string job)
        {
            int dot = job.LastIndexOf('.');
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(job.Substring(0, dot))).FirstOrDefault(t => t != null);
            var method = type?.GetMethods(Any).FirstOrDefault(m => m.Name == job.Substring(dot + 1) && m.GetParameters().All(p => p.IsOptional));
            if (method == null)
            {
                Debug.LogError($"[MapBench] no {job}");
                return false;
            }
            try
            {
                var result = method.Invoke(null, method.GetParameters().Select(p => p.DefaultValue).ToArray());
                Debug.Log($"[MapBench] {job}: {result ?? "ok"}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[MapBench] {job}: {(e.InnerException ?? e)}");
                return false;
            }
        }

        static void Shots(string[] part, string tag, string folder)
        {
            string path = AssetDatabase.FindAssets($"{part[0]} t:Scene").Select(AssetDatabase.GUIDToAssetPath).First(p => Path.GetFileNameWithoutExtension(p) == part[0]);
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects()[0].transform;
            // land that is made when the game opens the map
            MapLoadCount.BuildMaps();
            MapStill.Set(UnityEngine.Object.FindObjectsByType<DriftAtmosphere>().FirstOrDefault(), part[0]);
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>())
                if (!ps.transform.parent || !ps.transform.parent.GetComponentInParent<ParticleSystem>()) ps.Simulate(6f, true, true, true);
            // a dam's gates open, the water half across and over the edge
            if (Environment.GetCommandLineArgs().Contains("-flood"))
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>().Where(r => r.name.StartsWith("JET_")))
                {
                    var look = new MaterialPropertyBlock();
                    look.SetFloat("_Front", r.name.StartsWith("JET_0") ? 24f : 58f);
                    look.SetFloat("_Tail", -12f);
                    look.SetFloat("_Strength", 1f);
                    r.enabled = true;
                    r.SetPropertyBlock(look);
                }
            var renderers = UnityEngine.Object.FindObjectsByType<Renderer>().Where(r => r.enabled).ToList();
            long triangles = 0;
            foreach (var r in renderers)
            {
                var mesh = r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                if (mesh) for (int i = 0; i < mesh.subMeshCount; i++) triangles += mesh.GetIndexCount(i) / 3;
                if (r.sharedMaterials.Any(m => !m || !m.shader || m.shader.name == "Hidden/InternalErrorShader")) Debug.LogWarning($"[MapBench] {part[0]} no material on {r.name}");
            }
            Debug.Log($"[MapBench] {part[0]} {tag}: root {root.name} at {root.position} turned {root.eulerAngles.y:0}, {renderers.Count} renderers, {triangles} triangles, " +
                      $"{renderers.SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().Count()} materials");
            var views = new List<(Vector3, Vector3)>();
            foreach (string view in part.Skip(1).Where(v => v.Contains('=')))
            {
                var n = view.Substring(view.IndexOf('=') + 1).Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                Vector3 P(int i) => root.position + root.rotation * new Vector3(n[i], n[i + 1], n[i + 2]);
                Vector3 from = P(0), to = P(3);
                views.Add((from, to));
                if (Argument("-ruts") != null || Environment.GetCommandLineArgs().Contains("-ruts"))
                {
                    // a bend driven through the middle of the picture
                    Vector3 ahead = Vector3.ProjectOnPlane(to - from, Vector3.up).normalized, side = Vector3.Cross(Vector3.up, ahead);
                    var line = new List<Vector3>();
                    for (int i = 0; i <= 90; i++)
                    {
                        float a = i / 90f * 2.1f - 0.5f;
                        var at = to + ahead * (Mathf.Sin(a) * 13f - 3f) + side * (Mathf.Cos(a) * 13f - 9f);
                        if (Physics.Raycast(at + Vector3.up * 6f, Vector3.down, out var hit, 30f)) at = hit.point;
                        line.Add(at);
                    }
                    GroundPress.Preview(line, 0.05f);
                }
                MapStill.Shoot(Path.Combine(folder, $"{part[0]}_{view.Substring(0, view.IndexOf('='))}_{tag}.png"), from, to, n.Length > 6 ? n[6] : 60f);
            }
            if (views.Count > 0) Debug.Log("[Load]\n" + MapLoadCount.Views($"{part[0]} {tag}", views));
        }
    }
}

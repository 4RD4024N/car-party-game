using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>What a camera has to draw, part by part: submeshes and triangles in view and shadow casters near it (LOD groups and
    /// Fx.MapCulling counted as they choose). A model of the load, not the profiler; for before and after.</summary>
    /// <c>-batchmode -executeMethod CarParty.EditorTools.MapLoadCount.Scenes -scenes Map_Park_Izmir,Map_Cops_Gen_Kiyi</c>
    public static class MapLoadCount
    {
        const float ShadowDistance = 145f;

        public static void Scenes()
        {
            string list = Argument("-scenes") ?? "";
            foreach (string name in list.Split(',').Where(s => s.Length > 0))
            {
                try
                {
                    string path = AssetDatabase.FindAssets(name + " t:Scene").Select(AssetDatabase.GUIDToAssetPath).First(p => Path.GetFileNameWithoutExtension(p) == name);
                    if (Argument("-noaudit") == null) Debug.Log("[Load]\n" + MapPerfAudit.Audit(path, null));
                    else EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    BuildMaps();
                    var views = SpawnViews();
                    Debug.Log("[Load]\n" + Views(name, views));
                    if (Argument("-cullcheck") != null) Debug.Log("[Load]\n" + Check(name, views, Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", "Renders", "arenas"))));
                }
                catch (Exception e)
                {
                    Debug.LogError($"[Load] {name}: {e}");
                }
            }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>Maps that build themselves a moment after the scene opens (cities, passes, tracks): now.</summary>
        internal static void BuildMaps()
        {
            foreach (var b in All<MonoBehaviour>().Where(b => b && b.GetType().Name is ("CityMap" or "FrontGenerator" or "TrackGenerator" or "CombatTrackGenerator")).ToList())
            {
                var build = b.GetType().GetMethods().First(m => m.Name is "Build" or "Generate" && m.GetParameters().All(p => p.IsOptional));
                build.Invoke(b, build.GetParameters().Select(p => p.DefaultValue).ToArray());
            }
        }

        // also what a preview keeps out of the saved scene
        static IEnumerable<T> All<T>() where T : Component => Enumerable.Range(0, UnityEngine.SceneManagement.SceneManager.sceneCount)
            .SelectMany(i => UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).GetRootGameObjects()).SelectMany(g => g.GetComponentsInChildren<T>());

        static string Argument(string name)
        {
            var all = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(all, name);
            return i >= 0 && i + 1 < all.Length ? all[i + 1] : null;
        }

        // behind whatever the scene marks as a start; else four ways from its middle
        internal static List<(Vector3 from, Vector3 to)> SpawnViews()
        {
            var views = new List<(Vector3, Vector3)>();
            var starts = All<Transform>().Where(t => (t.name.StartsWith("Spawn") || t.name.Contains("SPAWN") || t.name.Contains("LOOT") || t.name.StartsWith("Start")) && t.childCount == 0).ToList();
            // a city: beside its parked cars, along the street
            if (starts.Count == 0) starts = All<Transform>().Where(t => t.name == "ParkedCar").ToList();
            for (int i = 0; i < 12 && starts.Count > 0; i++)
            {
                var t = starts[i * (starts.Count - 1) / 11];
                views.Add((t.position - t.forward * 7.5f + Vector3.up * 2.8f, t.position + t.forward * 6f + Vector3.up));
            }
            if (views.Count == 0)
                for (int i = 0; i < 4; i++)
                {
                    var ahead = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward;
                    views.Add((Vector3.up * 3f - ahead * 20f, Vector3.up));
                }
            return views;
        }

        public static string Views(string name, IReadOnlyList<(Vector3 from, Vector3 to)> views, float fov = 60f)
        {
            var sb = new StringBuilder();
            var go = new GameObject("LoadCam") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            (cam.fieldOfView, cam.farClipPlane, cam.aspect) = (fov, 1500f, 16f / 9f);
            var all = All<MeshRenderer>()
                .Where(r => r.enabled && r.TryGetComponent(out MeshFilter f) && f.sharedMesh).ToList();
            sb.AppendLine($"hides behind {CarParty.Fx.MapCulling.Occluders} boxes, {CarParty.Fx.MapCulling.Items} things");
            var parts = new Dictionary<string, (int draws, long tris, int shadow, long shadowTris, int seen)>();
            foreach (var (from, to) in views)
            {
                go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                CarParty.Fx.MapCulling.View(cam);
                var (draws, tris, shadow, shadowTris, seen) = Count(cam, all, parts);
                sb.AppendLine($"{name} from {from:F0}: {seen} of {all.Count} renderers, {draws} draws, {tris / 1000}K tris | shadow {shadow} draws, {shadowTris / 1000}K tris");
            }
            int n = Mathf.Max(1, views.Count);
            foreach (var (part, p) in parts.OrderByDescending(p => p.Value.draws + p.Value.shadow).Take(22))
                sb.AppendLine($"    {part,-44} {p.seen / n,5} seen {p.draws / n,6} draws {p.tris / n / 1000,6}K | shadow {p.shadow / n,5} {p.shadowTris / n / 1000,6}K");
            UnityEngine.Object.DestroyImmediate(go);
            return sb.ToString();
        }

        /// <summary>The same views with and without MapCulling: any pixel that differs is something it took from the picture.</summary>
        public static string Check(string name, IReadOnlyList<(Vector3 from, Vector3 to)> views, string folder)
        {
            const int w = 960, h = 540;
            var sb = new StringBuilder($"{name}: hides behind {CarParty.Fx.MapCulling.Occluders} boxes, {CarParty.Fx.MapCulling.Items} things\n");
            var go = new GameObject("CheckCam") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            (cam.fieldOfView, cam.farClipPlane, cam.nearClipPlane) = (62f, 2000f, 0.2f);
            var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = target;
            Color32[] Shot(bool cull, string file)
            {
                CarParty.Fx.MapCulling.On = cull;
                for (int i = 0; i < 2; i++) cam.Render();
                var image = new Texture2D(w, h, TextureFormat.RGB24, false);
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = null;
                if (file != null) File.WriteAllBytes(file, image.EncodeToPNG());
                var pixels = image.GetPixels32();
                UnityEngine.Object.DestroyImmediate(image);
                return pixels;
            }
            CarParty.Fx.MapCulling.AllCameras = true;
            var parts = new Dictionary<string, (int, long, int, long, int)>();
            var all = All<MeshRenderer>().Where(r => r.enabled && r.TryGetComponent(out MeshFilter f) && f.sharedMesh).ToList();
            for (int v = 0; v < views.Count; v++)
            {
                go.transform.SetPositionAndRotation(views[v].from, Quaternion.LookRotation(views[v].to - views[v].from));
                int Off(Color32[] a, Color32[] b) => a.Where((p, i) => Mathf.Abs(p.r - b[i].r) + Mathf.Abs(p.g - b[i].g) + Mathf.Abs(p.b - b[i].b) > 24).Count();
                var whole = Shot(false, null);
                int noise = Off(whole, Shot(false, null));
                var before = Count(cam, all, parts);
                int differs = Off(whole, Shot(true, null));
                var after = Count(cam, all, parts);
                sb.AppendLine($"  view {v}: {differs} pixels differ (by itself {noise}) | draws {before.Item1} -> {after.Item1}, shadow {before.Item3} -> {after.Item3}, tris {(before.Item2 + before.Item4) / 1000}K -> {(after.Item2 + after.Item4) / 1000}K");
                if (differs - noise < 60) continue;
                Shot(false, Path.Combine(folder, $"{name}_check{v}_a.png"));
                Shot(true, Path.Combine(folder, $"{name}_check{v}_b.png"));
            }
            CarParty.Fx.MapCulling.On = true;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(go);
            return sb.ToString();
        }

        static (int, long, int, long, int) Count(Camera cam, List<MeshRenderer> all, Dictionary<string, (int, long, int, long, int)> parts)
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            Vector3 eye = cam.transform.position;
            float tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var chosen = new Dictionary<LODGroup, HashSet<Renderer>>();
            (int draws, long tris, int shadow, long shadowTris, int seen) sum = default;
            foreach (var r in all)
            {
                if (r.forceRenderingOff) continue;
                var group = r.GetComponentInParent<LODGroup>();
                if (group)
                {
                    if (!chosen.TryGetValue(group, out var level))
                    {
                        var lods = group.GetLODs();
                        Vector3 s = group.transform.lossyScale;
                        float size = group.size * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                        float d = Vector3.Distance(group.transform.TransformPoint(group.localReferencePoint), eye);
                        int i = Array.FindIndex(lods, l => size / (2f * d * tan) * 2f >= l.screenRelativeTransitionHeight);
                        chosen[group] = level = i < 0 ? new HashSet<Renderer>() : new HashSet<Renderer>(lods[i].renderers);
                    }
                    if (!level.Contains(r) && group.GetLODs().Any(l => l.renderers.Contains(r))) continue;
                }
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var bounds = r.bounds;
                // about what a mesh with its own levels picks: half per doubling past 8 m
                float far = Mathf.Sqrt(bounds.SqrDistance(eye));
                float share = mesh.lodCount > 1 ? Mathf.Max(1f / (1 << (mesh.lodCount - 1)), Mathf.Min(1f, 12f / Mathf.Max(far, 1f))) : 1f;
                long t = 0;
                for (int s = 0; s < mesh.subMeshCount; s++) t += mesh.GetIndexCount(s) / 3;
                t = (long)(t * share);
                int d2 = Mathf.Max(mesh.subMeshCount, r.sharedMaterials.Length);
                bool seen = r.shadowCastingMode != ShadowCastingMode.ShadowsOnly && GeometryUtility.TestPlanesAABB(planes, bounds);
                bool casts = r.shadowCastingMode != ShadowCastingMode.Off && far < ShadowDistance;
                if (!seen && !casts) continue;
                string part = Part(r.transform);
                parts.TryGetValue(part, out var p);
                if (seen) { sum.draws += d2; sum.tris += t; sum.seen++; p.Item1 += d2; p.Item2 += t; p.Item5++; }
                if (casts) { sum.shadow += d2; sum.shadowTris += t; p.Item3 += d2; p.Item4 += t; }
                parts[part] = p;
            }
            return sum;
        }

        static string Part(Transform t)
        {
            var path = new List<string>();
            for (; t; t = t.parent) path.Insert(0, t.name);
            string s = string.Join("/", path.Take(Mathf.Min(3, path.Count)));
            s = System.Text.RegularExpressions.Regex.Replace(s, @"[_ (]*\d+\)?", "");
            return s.Length > 44 ? s[..44] : s;
        }
    }
}

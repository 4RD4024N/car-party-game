using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CarParty.Cities.Game;
using UnityEditor;
using UnityEngine;

namespace CarParty.Cities.EditorTools
{
    /// <summary>Player-camera views of the open city (8 m behind, 3.4 m up) and a bird's eye, as PNGs, with the load each view sees: drawn objects and triangles after frustum and LOD.
    /// Taken in the editor, never in play mode; the same spots every time so before and after can be laid side by side.</summary>
    public static class CityShots
    {
        public static readonly (string name, Vector2 at, Vector2 towards)[] Spots =
        {
            ("sahil_yolu", new Vector2(-104f, -30f), new Vector2(-105f, 0f)),
            ("moda_caddesi", new Vector2(-6f, -18f), new Vector2(-20f, -62f)),
            ("donel_kavsak", new Vector2(80f, 94f), new Vector2(118f, 112f)),
            ("sahil_parki", new Vector2(-147f, 149f), new Vector2(-176f, 150f)),
            ("dere_caddesi", new Vector2(236f, -60f), new Vector2(226f, -118f)),
            ("guney", new Vector2(95f, -182f), new Vector2(130f, -190f)),
        };

        [MenuItem("Car Party/City Generator/Capture Player Views", priority = 64)]
        static void Menu() => Debug.Log(Capture("Temp/CityShots", "shot"));

        /// <summary>Renders every spot into <paramref name="folder"/> as {prefix}_{spot}.png; returns the load table.</summary>
        public static string Capture(string folder, string prefix, int width = 1280, int height = 720)
        {
            var map = Object.FindAnyObjectByType<CityMap>();
            if (!map) return "No city open.";
            if (map.Plan == null || !map.transform.Find(CityMap.RootName)) map.Build();
            var plan = map.Plan;
            Directory.CreateDirectory(folder);
            var report = new StringBuilder();
            // the same LOD distances every time, whatever quality level the editor is on
            float bias = QualitySettings.lodBias;
            QualitySettings.lodBias = 1f;
            var go = new GameObject("CityShotCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 1500f;
            // the game camera's look (post-processing) when there is one to copy
            var main = Camera.main ? Camera.main : Object.FindAnyObjectByType<Camera>();
            if (main) cam.CopyFrom(main);
            cam.fieldOfView = 60f;
            cam.farClipPlane = 1500f;
            // the picture's own shape, not the editor window's: what is counted is what is drawn
            cam.aspect = width / (float)height;
            try
            {
                var views = new List<(string name, Vector3 eye, Quaternion look)>();
                foreach (var (name, at, towards) in Spots)
                {
                    var road = plan.roads.Where(r => RoadSizes.Drivable(r.kind) && !r.outside).OrderBy(r => CityGeometry.Distance(at, r.line)).First();
                    int k = Enumerable.Range(0, road.line.Count).OrderBy(n => Vector2.Distance(road.line[n], at)).First();
                    k = Mathf.Clamp(k, 1, road.line.Count - 2);
                    Vector2 dir = (road.line[k + 1] - road.line[k - 1]).normalized;
                    if (Vector2.Dot(dir, towards - at) < 0f) dir = -dir;
                    Vector2 car = road.line[k] - CityGeometry.Left(dir) * (road.Half * 0.5f);
                    Vector2 back = car - dir * 8f;
                    Vector3 eye = map.transform.TransformPoint(new Vector3(back.x, Mathf.Max(plan.Height(back), plan.Height(car)) + 3.4f, back.y));
                    Vector3 target = map.transform.TransformPoint(new Vector3(car.x + dir.x * 10f, plan.Height(car + dir * 10f) + 1.2f, car.y + dir.y * 10f));
                    views.Add((name, eye, Quaternion.LookRotation(target - eye)));
                }
                views.Add(("kusbakisi", map.transform.TransformPoint(new Vector3(-260f, 260f, -260f)), Quaternion.Euler(38f, 45f, 0f)));

                var renderers = map.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
                var groups = map.GetComponentsInChildren<LODGroup>();
                report.AppendLine("view | drawn | draws (sub-meshes) | triangles | by part: draws/triangles");
                foreach (var (name, eye, look) in views)
                {
                    go.transform.SetPositionAndRotation(eye, look);
                    var parts = new Dictionary<string, (int drawn, int draws, long triangles)>();
                    var (drawn, draws, triangles) = Load(cam, renderers, groups, parts, map.transform.Find(CityMap.RootName));
                    report.AppendLine($"{name} | {drawn} | {draws} | {triangles:N0} | " + string.Join(", ", parts.OrderBy(p => p.Key).Select(p => $"{p.Key} {p.Value.draws}/{p.Value.triangles / 1000}k")));
                    var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes(Path.Combine(folder, $"{prefix}_{name}.png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    RenderTexture.active = null;
                    cam.targetTexture = null;
                    RenderTexture.ReleaseTemporary(rt);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                QualitySettings.lodBias = bias;
            }
            File.WriteAllText(Path.Combine(folder, $"{prefix}_load.txt"), report.ToString());
            return report.ToString();
        }

        /// <summary>What the camera would draw: renderers in its frustum whose LOD is showing at this distance (shadows not counted; static batching
        /// not counted either, so houses and garden edges, batched when the map loads, count one draw each here).</summary>
        static (int drawn, int draws, long triangles) Load(Camera cam, Renderer[] renderers, LODGroup[] groups,
            Dictionary<string, (int drawn, int draws, long triangles)> parts, Transform root)
        {
            var hidden = new HashSet<Renderer>();
            float half = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            foreach (var group in groups)
            {
                var lods = group.GetLODs();
                Vector3 centre = group.transform.TransformPoint(group.localReferencePoint);
                float size = group.size * Mathf.Max(Mathf.Abs(group.transform.lossyScale.x), Mathf.Abs(group.transform.lossyScale.y), Mathf.Abs(group.transform.lossyScale.z));
                float distance = Vector3.Distance(cam.transform.position, centre);
                float relative = size / (2f * distance * half) * QualitySettings.lodBias;
                int shown = -1;
                for (int i = 0; i < lods.Length; i++)
                    if (relative >= lods[i].screenRelativeTransitionHeight) { shown = i; break; }
                for (int i = 0; i < lods.Length; i++)
                    if (i != shown)
                        foreach (var r in lods[i].renderers)
                            if (r) hidden.Add(r);
            }
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            int drawn = 0, draws = 0;
            long triangles = 0;
            foreach (var r in renderers)
            {
                if (!r || hidden.Contains(r) || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                Mesh mesh = r is MeshRenderer && r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : r is SkinnedMeshRenderer s ? s.sharedMesh : null;
                if (!mesh) continue;
                // an empty sub-mesh draws nothing; a Mesh LOD mesh counted at its finest level (the most it can cost)
                long tris = 0;
                int used = 0;
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    long n = (mesh.lodCount > 1 ? mesh.GetLod(i, 0).indexCount : mesh.GetIndexCount(i)) / 3;
                    if (n == 0) continue;
                    tris += n;
                    used++;
                }
                drawn++;
                draws += used;
                triangles += tris;
                var part = r.transform;
                while (part.parent && part.parent != root) part = part.parent;
                parts.TryGetValue(part.name, out var sum);
                parts[part.name] = (sum.drawn + 1, sum.draws + used, sum.triangles + tris);
            }
            return (drawn, draws, triangles);
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CarParty.EditorTools
{
    /// <summary>
    /// A map's load without playing it: built as on load (the generators build in the editor too), then counted part by part
    /// and from the player's height along the road. Nothing is saved; the scene is closed as it was.
    /// </summary>
    public static class MapPerfAudit
    {
        const float LodBias = 2f, ShadowDistance = 145f, Fov = 60f;

        [MenuItem("Car Party/Perf/Audit Open Map Scene")]
        static void AuditMenu()
        {
            var scene = SceneManager.GetActiveScene();
            Debug.Log(Audit(scene.path, Path.Combine(Application.dataPath, "../output/perf")));
        }

        /// <summary>The scene's report; frames from the road go to <paramref name="frames"/> (none if null).</summary>
        public static string Audit(string scenePath, string frames)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            // build as on load: whatever builds itself on load and has not
            foreach (var behaviour in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true)))
            {
                if (!behaviour) continue;
                var type = behaviour.GetType();
                var build = type.GetProperty("BuildOnLoad");
                var generate = type.GetMethods().FirstOrDefault(m => m.Name == "Generate" && m.GetParameters().All(p => p.IsOptional));
                if (build == null || generate == null || !(bool)build.GetValue(behaviour)) continue;
                // built already (it builds itself when the scene opens in the editor)
                if (behaviour.transform.Find("Generated")) continue;
                generate.Invoke(behaviour, generate.GetParameters().Select(p => p.DefaultValue).ToArray());
            }
            long buildMs = clock.ElapsedMilliseconds;

            var sb = new StringBuilder();
            string name = Path.GetFileNameWithoutExtension(scenePath);
            var renderers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>()).Where(r => r.enabled && r.gameObject.activeInHierarchy
                && r.TryGetComponent(out MeshFilter f) && f.sharedMesh).ToList();
            var groups = renderers.Select(r => r.GetComponentInParent<LODGroup>()).Where(g => g).Distinct().ToList();
            // what a LODGroup shows from near: the rest of its levels are counted apart
            var farLevels = new HashSet<Renderer>(groups.SelectMany(g => g.GetLODs().Skip(1).SelectMany(l => l.renderers)).Where(r => r));
            var near = renderers.Where(r => !farLevels.Contains(r)).ToList();
            int Draws(Renderer r) => r.GetComponent<MeshFilter>().sharedMesh.subMeshCount;
            long Tris(Renderer r)
            {
                var m = r.GetComponent<MeshFilter>().sharedMesh;
                long t = 0;
                for (int s = 0; s < m.subMeshCount; s++) t += m.GetIndexCount(s) / 3;
                return t;
            }
            bool Culled(Renderer r)
            {
                var g = r.GetComponentInParent<LODGroup>();
                return g && g.GetLODs().Last().screenRelativeTransitionHeight > 0f;
            }

            sb.AppendLine($"## {name}");
            sb.AppendLine($"built in the editor in {buildMs} ms | renderers {renderers.Count} (near level {near.Count}) | LODGroups {groups.Count} | " +
                          $"near draws {near.Sum(Draws)} | near tris {near.Sum(Tris) / 1000}K | shadow casters {near.Count(r => r.shadowCastingMode != ShadowCastingMode.Off)} | " +
                          $"materials {near.SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().Count()} | meshes {near.Select(r => r.GetComponent<MeshFilter>().sharedMesh).Distinct().Count()}");
            foreach (var terrain in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Terrain>()))
            {
                var data = terrain.terrainData;
                sb.AppendLine($"terrain {terrain.name}: size {data.size}, heightmap {data.heightmapResolution}, pixel error {terrain.heightmapPixelError}, " +
                              $"trees {data.treeInstanceCount} ({data.treePrototypes.Length} kinds, billboard from {terrain.treeBillboardDistance} m, drawn to {terrain.treeDistance} m), " +
                              $"detail layers {data.detailPrototypes.Length} to {terrain.detailObjectDistance} m, instanced {terrain.drawInstanced}");
                var treeMaterials = data.treePrototypes.Where(p => p.prefab).SelectMany(p => p.prefab.GetComponentsInChildren<Renderer>(true)).SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().ToList();
                sb.AppendLine($"tree materials: {string.Join(", ", treeMaterials.Select(m => $"{m.name} [{m.shader.name}, instancing {(m.enableInstancing ? "on" : "off")}]"))}");
            }

            // by part of the map: two levels below the scene's root things
            string Part(Transform t)
            {
                var path = new List<string>();
                for (var p = t; p; p = p.parent) path.Insert(0, p.name);
                return string.Join("/", path.Take(Mathf.Min(path.Count - 1, 3)).Select(s => s.Length > 28 ? s[..28] : s));
            }
            sb.AppendLine();
            sb.AppendLine("| part | renderers | draws | tris | shadow | in LOD | culled far | small, never culled |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (var part in near.GroupBy(r => Part(r.transform)).OrderByDescending(g => g.Sum(Draws)).Take(14))
            {
                var list = part.ToList();
                int small = list.Count(r => !Culled(r) && Mathf.Max(r.bounds.size.x, r.bounds.size.y, r.bounds.size.z) < 4f);
                sb.AppendLine($"| {part.Key} | {list.Count} | {list.Sum(Draws)} | {list.Sum(Tris) / 1000}K | " +
                              $"{list.Count(r => r.shadowCastingMode != ShadowCastingMode.Off)} | {list.Count(r => r.GetComponentInParent<LODGroup>())} | {list.Count(Culled)} | {small} |");
            }
            // the heaviest meshes, by triangles drawn over the whole map
            sb.AppendLine();
            sb.AppendLine("heaviest meshes (copies × triangles): " + string.Join(", ", near.GroupBy(r => r.GetComponent<MeshFilter>().sharedMesh)
                .Select(g => (mesh: g.Key, count: g.Count(), tris: Tris(g.First()))).OrderByDescending(x => x.count * x.tris).Take(8)
                .Select(x => $"{x.mesh.name} {x.count}×{x.tris}")));

            // from the road at the player's height
            var road = renderers.Where(r => Part(r.transform).ToLowerInvariant().Contains("road") && !Part(r.transform).ToLowerInvariant().Contains("roadside"))
                .OrderBy(r => r.transform.GetSiblingIndex()).ToList();
            if (road.Count < 4) road = renderers.Where(r => r.GetComponent<MeshFilter>().sharedMesh.name.ToLowerInvariant().Contains("road")).ToList();
            sb.AppendLine();
            if (road.Count >= 2)
            {
                var go = new GameObject("AuditCam") { hideFlags = HideFlags.HideAndDontSave };
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = Fov;
                cam.farClipPlane = 3000f;
                var rt = frames != null ? new RenderTexture(1280, 720, 24) : null;
                cam.targetTexture = rt;
                if (frames != null) Directory.CreateDirectory(frames);
                var worst = (draws: 0, shadow: 0, tris: 0L, at: 0);
                var terrains = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Terrain>()).Where(t => t.drawTreesAndFoliage).ToList();
                // each kind of tree: its levels' screen shares, draws, triangles and shadows
                var kinds = terrains.ToDictionary(t => t, t => t.terrainData.treePrototypes.Select(p =>
                {
                    var group = p.prefab ? p.prefab.GetComponent<LODGroup>() : null;
                    if (!group)
                    {
                        // no levels: whole at any distance
                        var parts = p.prefab ? p.prefab.GetComponentsInChildren<MeshRenderer>() : System.Array.Empty<MeshRenderer>();
                        return (size: 8f, levels: new[] { (h: 0f, draws: parts.Sum(r => r.sharedMaterials.Length), tris: parts.Sum(Tris), shadow: true) });
                    }
                    return (size: group.size, levels: group.GetLODs().Select(l => (h: l.screenRelativeTransitionHeight,
                        draws: l.renderers.Where(r => r).Sum(r => r.sharedMaterials.Length),
                        tris: l.renderers.Where(r => r && r.GetComponent<MeshFilter>() && r.GetComponent<MeshFilter>().sharedMesh)
                            .Sum(r => { var m = r.GetComponent<MeshFilter>().sharedMesh; long n = 0; for (int s = 0; s < m.subMeshCount; s++) n += m.GetIndexCount(s) / 3; return n; }),
                        shadow: l.renderers.Any(r => r && r.shadowCastingMode != ShadowCastingMode.Off))).ToArray());
                }).ToArray());
                var rows = new List<string>();
                int views = Mathf.Min(6, road.Count - 1);
                for (int v = 0; v < views; v++)
                {
                    int i = v * (road.Count - 1) / views;
                    var from = road[i].bounds.center;
                    var to = road[Mathf.Min(road.Count - 1, i + 1)].bounds.center;
                    if ((to - from).sqrMagnitude < 1f) to = from + Vector3.forward * 10f;
                    var dir = Vector3.ProjectOnPlane(to - from, Vector3.up).normalized;
                    go.transform.position = from - dir * 8f + Vector3.up * 3.4f;
                    go.transform.rotation = Quaternion.LookRotation(dir * 10f + Vector3.down * 1.2f);
                    var planes = GeometryUtility.CalculateFrustumPlanes(cam);
                    int draws = 0, shadow = 0;
                    long tris = 0;
                    foreach (var r in renderers)
                    {
                        var g = r.GetComponentInParent<LODGroup>();
                        if (g)
                        {
                            var lods = g.GetLODs();
                            float size = g.size * Mathf.Max(g.transform.lossyScale.x, g.transform.lossyScale.y, g.transform.lossyScale.z);
                            float d = Vector3.Distance(g.transform.TransformPoint(g.localReferencePoint), cam.transform.position);
                            float h = size / (2f * d * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad)) * LodBias;
                            int chosen = System.Array.FindIndex(lods, l => h >= l.screenRelativeTransitionHeight);
                            if (chosen < 0 || System.Array.IndexOf(lods[chosen].renderers, r) < 0) continue;
                        }
                        if (GeometryUtility.TestPlanesAABB(planes, r.bounds))
                        {
                            draws += Draws(r);
                            tris += Tris(r);
                        }
                        if (r.shadowCastingMode != ShadowCastingMode.Off && r.bounds.SqrDistance(cam.transform.position) < ShadowDistance * ShadowDistance)
                            shadow += Draws(r);
                    }
                    // terrain trees: each at the level its size and distance pick, gone past its last
                    int trees = 0, treeShadow = 0, treeDraws = 0;
                    long treeTris = 0;
                    foreach (var terrain in terrains)
                    {
                        var data = terrain.terrainData;
                        float tan = 2f * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
                        foreach (var tree in data.treeInstances)
                        {
                            var at = Vector3.Scale(tree.position, data.size) + terrain.transform.position;
                            float d = Vector3.Distance(at, cam.transform.position);
                            if (d > terrain.treeDistance) continue;
                            var kind = kinds[terrain][tree.prototypeIndex];
                            float size = kind.size * Mathf.Max(tree.heightScale, tree.widthScale);
                            float h = size / (Mathf.Max(0.1f, d) * tan) * LodBias * terrain.treeLODBiasMultiplier;
                            int level = System.Array.FindIndex(kind.levels, x => h >= x.h);
                            if (level < 0) continue;
                            var chosenLevel = kind.levels[level];
                            var b = new Bounds(at + Vector3.up * size * 0.5f, Vector3.one * size);
                            if (GeometryUtility.TestPlanesAABB(planes, b))
                            {
                                trees++;
                                treeDraws += chosenLevel.draws;
                                treeTris += chosenLevel.tris;
                            }
                            if (chosenLevel.shadow && d < ShadowDistance) treeShadow += chosenLevel.draws;
                        }
                    }
                    rows.Add($"view {v}: draws {draws}, shadow-caster draws {shadow} (×cascades), tris {tris / 1000}K | terrain trees in view {trees} ({treeDraws} draws, {treeTris / 1000}K tris), tree shadow draws {treeShadow}");
                    if (draws > worst.draws) worst = (draws, shadow, tris, v);
                    if (rt)
                    {
                        cam.Render();
                        RenderTexture.active = rt;
                        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                        RenderTexture.active = null;
                        File.WriteAllBytes(Path.Combine(frames, $"{name}_view{v}.png"), tex.EncodeToPNG());
                        Object.DestroyImmediate(tex);
                    }
                }
                cam.targetTexture = null;
                if (rt) Object.DestroyImmediate(rt);
                Object.DestroyImmediate(go);
                sb.AppendLine($"from the road (8 m behind, 3.4 m up), worst view {worst.at}: draws {worst.draws}, shadow-caster draws {worst.shadow}, tris {worst.tris / 1000}K");
                foreach (var row in rows) sb.AppendLine("  " + row);
            }
            else sb.AppendLine("no road found for views");
            return sb.ToString();
        }
    }
}

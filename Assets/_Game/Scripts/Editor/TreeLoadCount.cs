using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>What the terrain's trees and rocks add to a view, which MapLoadCount does not see: one draw a material each, by kind and level.
    /// -batchmode -executeMethod CarParty.EditorTools.TreeLoadCount.Batch -scenes Map_Race_Summit</summary>
    static class TreeLoadCount
    {
        static void Batch()
        {
            var args = Environment.GetCommandLineArgs();
            var text = new StringBuilder();
            foreach (string name in args[Array.IndexOf(args, "-scenes") + 1].Split(','))
            {
                string path = AssetDatabase.FindAssets(name + " t:Scene").Select(AssetDatabase.GUIDToAssetPath).First(p => p.EndsWith("/" + name + ".unity"));
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                MapLoadCount.BuildMaps();
                var views = MapLoadCount.SpawnViews();
                var cam = new GameObject("TreeCam").AddComponent<Camera>();
                (cam.fieldOfView, cam.farClipPlane, cam.aspect) = (60f, 1500f, 16f / 9f);
                var found = new SortedDictionary<string, (int seen, int draws, long tris)>();
                int all = 0;
                foreach (var land in Terrain.activeTerrains)
                {
                    var data = land.terrainData;
                    all += data.treeInstanceCount;
                    var kinds = data.treePrototypes;
                    foreach (var (from, to) in views)
                    {
                        cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
                        var planes = GeometryUtility.CalculateFrustumPlanes(cam);
                        foreach (var tree in data.treeInstances)
                        {
                            var at = land.transform.position + Vector3.Scale(tree.position, data.size);
                            var prefab = kinds[tree.prototypeIndex].prefab;
                            var group = prefab.GetComponent<LODGroup>();
                            float size = (group ? group.size : 4f) * Mathf.Max(tree.heightScale, tree.widthScale), far = Vector3.Distance(at, from);
                            if (far > land.treeDistance || !GeometryUtility.TestPlanesAABB(planes, new Bounds(at + Vector3.up * size * 0.5f, Vector3.one * size))) continue;
                            Renderer[] shown;
                            int level = 0;
                            if (group)
                            {
                                var lods = group.GetLODs();
                                level = Array.FindIndex(lods, l => size * 2f / (1.155f * far) >= l.screenRelativeTransitionHeight);
                                if (level < 0) continue;
                                shown = lods[level].renderers;
                            }
                            else shown = prefab.GetComponentsInChildren<Renderer>();
                            string key = $"{prefab.name} level {level}";
                            found.TryGetValue(key, out var f);
                            foreach (var r in shown)
                            {
                                if (!r) continue;
                                f.draws += r.sharedMaterials.Length;
                                if (r.TryGetComponent(out MeshFilter m) && m.sharedMesh) f.tris += Enumerable.Range(0, m.sharedMesh.subMeshCount).Sum(s => (long)m.sharedMesh.GetIndexCount(s) / 3);
                            }
                            f.seen++;
                            found[key] = f;
                        }
                    }
                }
                int n = views.Count;
                text.AppendLine($"{name}: {all} trees; a view: {found.Values.Sum(f => f.draws) / n} draws, {found.Values.Sum(f => f.tris) / n / 1000}K tris");
                foreach (var (key, f) in found.OrderByDescending(f => f.Value.draws).Take(9)) text.AppendLine($"    {key,-40} {f.seen / n,5} seen {f.draws / n,5} draws {f.tris / n / 1000,5}K tris");
            }
            Debug.Log("[Trees]\n" + text);
            System.IO.File.WriteAllText("output/perf/trees.txt", text.ToString());
        }
    }
}

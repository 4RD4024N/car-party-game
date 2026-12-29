using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CarParty.Modes;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CarParty.FrontGen.EditorTools
{
    /// <summary>What one mine going off costs on the built minefields, step by step, with the picture that follows it (whose first draw does the
    /// land's own late work). -batchmode -executeMethod CarParty.FrontGen.EditorTools.MineDigBench.Batch</summary>
    public static class MineDigBench
    {
        const int Tries = 14;

        public static void Batch()
        {
            foreach (string name in new[] { "Mountain", "Desert" })
            {
                EditorSceneManager.OpenScene($"Assets/_Game/Scenes/Maps/Map_Mine_Gen_{name}.unity");
                var maker = UnityEngine.Object.FindObjectsByType<FrontGenerator>().First();
                maker.Generate();
                var front = maker.Root.GetComponent<MineFront>();
                var land = front.Land;
                var data = land.terrainData;
                var cam = new GameObject("DigCam").AddComponent<Camera>();
                cam.farClipPlane = 2000f;
                var target = new RenderTexture(1280, 720, 32);
                cam.targetTexture = target;
                var probe = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                var from = front.OnGround(maker.transform.position + new Vector3(0f, 0f, -120f)) + Vector3.up * 4f;
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(Vector3.forward));
                var watch = new Stopwatch();

                float Draw()
                {
                    watch.Restart();
                    cam.Render();
                    float ms = (float)watch.Elapsed.TotalMilliseconds;
                    RenderTexture.active = target;
                    probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                    RenderTexture.active = null;
                    return ms;
                }
                float Mid(List<float> all) => all.OrderBy(v => v).ElementAt(all.Count / 2);
                void Case(string what, Action<int> change)
                {
                    var step = new List<float>();
                    var draw = new List<float>();
                    for (int i = 0; i < Tries; i++)
                    {
                        for (int k = 0; k < 3; k++) Draw();
                        watch.Restart();
                        change(i);
                        step.Add((float)watch.Elapsed.TotalMilliseconds);
                        draw.Add(Draw());
                    }
                    Debug.Log($"[MineDigBench] {name} | {what}: step {Mid(step):0.00} ms, next picture {Mid(draw):0.00} ms (worst together {Enumerable.Range(0, Tries).Max(i => step[i] + draw[i]):0.0})");
                }

                Debug.Log($"[MineDigBench] {name}: heights {data.heightmapResolution}, paint {data.alphamapResolution}, trees {string.Join(" + ", maker.Root.GetComponentsInChildren<Terrain>().Select(t => t.terrainData.treeInstanceCount))}");
                int mid = data.heightmapResolution / 2;
                Case("nothing", _ => { });
                Case("a mine", i => front.Dig(new List<int> { 60 + i * 9 }, new List<int>(), 5));
                Case("heights alone", i => { data.SetHeightsDelayLOD(mid, mid + i, data.GetHeights(mid, mid + i, 16, 16)); });
                Case("heights and sync", i => { data.SetHeightsDelayLOD(mid, mid + i, data.GetHeights(mid, mid + i, 16, 16)); data.SyncHeightmap(); });
                Case("heights at once", i => data.SetHeights(mid, mid + i, data.GetHeights(mid, mid + i, 16, 16)));
                Case("paint", i => data.SetAlphamaps(mid, mid + i, data.GetAlphamaps(mid, mid + i, 24, 24)));
                UnityEngine.Object.DestroyImmediate(cam.gameObject);
                maker.Clear();
            }
        }
    }
}

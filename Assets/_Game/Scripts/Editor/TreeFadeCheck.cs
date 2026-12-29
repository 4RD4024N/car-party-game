using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>How a terrain tree goes from its light copy to the model as the camera nears: the share of the model at each distance
    /// (0 all copy, 1 all model), as the prefab asks now and with the fade spread over distance. Writes output/perf/treefade.
    /// -batchmode -executeMethod CarParty.EditorTools.TreeFadeCheck.Batch [-trees path,path] [-widths 0,0.3]</summary>
    static class TreeFadeCheck
    {
        const string Temp = "Assets/_Game/TreeFadeTemp", Out = "output/perf/treefade";
        const int Side = 480;

        static string Arg(string name, string or)
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, name);
            return i < 0 ? or : args[i + 1];
        }

        static void Batch()
        {
            const string V = "Assets/_Game/Art/Drift/";
            var trees = Arg("-trees", $"{V}PassGenerated/Vegetation/Pine0.prefab,{V}TeaGenerated/Vegetation/KitAlderA.prefab,{V}TeaGenerated/Vegetation/Spruce0.prefab,Assets/_Game/CombatGen/Themes/Jungle/Trees/JungleKapok_Tree.prefab").Split(',');
            var widths = Arg("-widths", "now,0.3").Split(',');
            Directory.CreateDirectory(Out);
            Directory.CreateDirectory(Temp);
            var text = new StringBuilder();
            float bias = QualitySettings.lodBias;
            QualitySettings.lodBias = 2f;
            try
            {
                foreach (string path in trees) One(path, widths, text);
            }
            finally
            {
                QualitySettings.lodBias = bias;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
                AssetDatabase.DeleteAsset(Temp);
            }
            Debug.Log("[TreeFade]\n" + text);
            File.WriteAllText(Out + "/fade.txt", text.ToString());
        }

        static GameObject Copy(string path, string as_, System.Action<LODGroup> change)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            change(root.GetComponent<LODGroup>());
            var made = PrefabUtility.SaveAsPrefabAsset(root, $"{Temp}/{Path.GetFileNameWithoutExtension(path)}_{as_}.prefab");
            PrefabUtility.UnloadPrefabContents(root);
            return made;
        }

        static void One(string path, string[] widths, StringBuilder text)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var sun = new GameObject("Sun").AddComponent<Light>();
            (sun.type, sun.intensity, sun.shadows) = (LightType.Directional, 1.3f, LightShadows.Soft);
            sun.transform.rotation = Quaternion.Euler(45f, 40f, 0f);
            RenderSettings.ambientLight = new Color(0.5f, 0.55f, 0.6f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;

            var kinds = new List<(string name, GameObject prefab)>
            {
                ("model", Copy(path, "model", g => { var l = g.GetLODs(); g.fadeMode = LODFadeMode.None; g.SetLODs(new[] { new LOD(0.001f, l[0].renderers) }); foreach (var r in l[1].renderers) r.enabled = false; })),
                ("copy", Copy(path, "copy", g => { var l = g.GetLODs(); g.fadeMode = LODFadeMode.None; g.SetLODs(new[] { new LOD(0.001f, l[1].renderers) }); foreach (var r in l[0].renderers) r.enabled = false; })),
            };
            foreach (string w in widths)
                kinds.Add((w, w == "now" ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : Copy(path, "w" + w.Replace('.', '_'), g =>
                {
                    g.fadeMode = LODFadeMode.CrossFade;
                    g.animateCrossFading = false;
                    var l = g.GetLODs();
                    l[0].fadeTransitionWidth = float.Parse(w, System.Globalization.CultureInfo.InvariantCulture);
                    g.SetLODs(l);
                })));

            // planted at the size that makes the group's switch fall at 55 m
            var own = kinds[0].prefab.GetComponent<LODGroup>();
            var live = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<LODGroup>();
            float scale = Mathf.Max(0.2f, live.GetLODs()[0].screenRelativeTransitionHeight * 1.155f * 55f / 2f / live.size);
            float tall = live.size * scale;
            var data = new TerrainData { heightmapResolution = 33, size = new Vector3(400f, 10f, 400f) };
            data.treePrototypes = kinds.Select(k => new TreePrototype { prefab = k.prefab }).ToArray();
            data.RefreshPrototypes();
            var land = Terrain.CreateTerrainGameObject(data).GetComponent<Terrain>();
            land.treeDistance = 1500f;
            land.drawInstanced = true;
            var cam = new GameObject("Cam").AddComponent<Camera>();
            (cam.fieldOfView, cam.farClipPlane, cam.aspect, cam.backgroundColor, cam.clearFlags) = (60f, 1000f, 1f, new Color(0.6f, 0.75f, 0.9f), CameraClearFlags.SolidColor);
            var target = new RenderTexture(Side, Side, 24);
            cam.targetTexture = target;
            var at = new Vector3(200f, 0f, 200f);

            Color32[] Shot(int kind, float metres, int frames)
            {
                data.SetTreeInstances(new[] { new TreeInstance { prototypeIndex = kind, position = new Vector3(0.5f, 0f, 0.5f), heightScale = scale, widthScale = scale, color = Color.white, lightmapColor = Color.white } }, false);
                land.Flush();
                cam.transform.position = at + new Vector3(0f, tall * 0.5f, -metres);
                cam.transform.LookAt(at + Vector3.up * tall * 0.45f);
                for (int i = 0; i < frames; i++) cam.Render();
                RenderTexture.active = target;
                var pic = new Texture2D(Side, Side, TextureFormat.RGB24, false);
                pic.ReadPixels(new Rect(0, 0, Side, Side), 0, 0);
                pic.Apply();
                var px = pic.GetPixels32();
                if (Mathf.Approximately(metres % 10f, 0f)) File.WriteAllBytes($"{Out}/{Path.GetFileNameWithoutExtension(path)}_{kinds[kind].name}_{metres:0}.png", pic.EncodeToPNG());
                Object.DestroyImmediate(pic);
                return px;
            }
            static float Apart(Color32[] a, Color32[] b)
            {
                long sum = 0;
                for (int i = 0; i < a.Length; i++) sum += Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b);
                return sum;
            }

            text.AppendLine($"{Path.GetFileNameWithoutExtension(path)}: {tall:0.0} m, thresholds {string.Join(" ", live.GetLODs().Select(l => l.screenRelativeTransitionHeight.ToString("0.000")))}");
            for (float m = 80f; m >= 30f; m -= 2.5f)
            {
                var model = Shot(0, m, 2);
                var copy = Shot(1, m, 2);
                float between = Mathf.Max(1f, Apart(model, copy));
                text.Append($"  {m,5:0.0} m  apart {between / 1000f,6:0}K ");
                for (int k = 2; k < kinds.Count; k++)
                {
                    var now = Shot(k, m, 3);
                    float a = Apart(now, model), b = Apart(now, copy);
                    text.Append($"  {kinds[k].name}: {b / Mathf.Max(1f, a + b):0.00}");
                }
                text.AppendLine();
            }
            cam.targetTexture = null;
            target.Release();
        }
    }
}

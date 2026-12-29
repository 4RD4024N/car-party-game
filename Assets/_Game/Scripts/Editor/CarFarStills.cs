using System;
using System.Linq;
using System.Text;
using CarParty.Cars;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CarParty.EditorTools
{
    /// <summary>Players' cars from the distance the light body takes over at (CarFar): the real one, the light one and the difference in one
    /// row a car, and what each costs to draw. output/perf/car-far.png and .txt.
    /// -batchmode -executeMethod CarParty.EditorTools.CarFarStills.Batch</summary>
    static class CarFarStills
    {
        const int W = 220, H = 110, Columns = 3;

        static void Batch()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 40f;
            var cam = Camera.main;
            var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab"));
            go.transform.position = Vector3.up * 0.6f;
            var car = go.GetComponent<CarVisuals>();
            car.DressInEditor = true;
            var fars = go.AddComponent<CarFar>();
            var count = car.Library.Count;
            var sheet = new Texture2D(W * 3 * Columns, H * ((count + Columns - 1) / Columns), TextureFormat.RGB24, false);
            var target = new RenderTexture(2560, 1440, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            (cam.targetTexture, cam.fieldOfView, cam.farClipPlane) = (target, 60f, 500f);
            cam.transform.position = go.transform.position + Quaternion.Euler(0f, 145f, 0f) * Vector3.forward * 70f + Vector3.up * 6f;
            cam.transform.LookAt(go.transform.position);
            cam.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var text = new StringBuilder();
            Color[] paints = { Color.red, new(0.1f, 0.3f, 0.9f), Color.white, new(0.95f, 0.75f, 0.05f), new(0.05f, 0.05f, 0.06f) };
            for (int m = 0; m < count; m++)
            {
                var kit = car.Kit;
                while (!car.WheelsReady(m, kit)) System.Threading.Thread.Sleep(1);
                car.SetLook(new CarVisuals.Look { model = m, color = paints[m % paints.Length], finish = (PaintFinish)(m % 4), rimColor = m % 3 - 1, hat = m % 5 == 0 ? 1 : -1, kit = kit, plate = "FAR" });
                bool fitted = fars.Fit();
                string name = car.Library[m].model ? car.Library[m].model.name : "-";
                if (!fitted)
                {
                    text.AppendLine($"{m,2} {name,-26} keeps its own body");
                    continue;
                }
                var street = CarLodTable.Of(car.Library[m].model);
                string Levels(Mesh mesh) => string.Join("/", Enumerable.Range(0, mesh.lodCount).Select(l => Enumerable.Range(0, mesh.subMeshCount).Sum(s => (int)mesh.GetLod(s, l).indexCount) / 3));
                text.AppendLine($"   street body {street.body.materials.Length} draws ({string.Join(",", street.body.materials.Select(x => x.name))}) {Levels(street.body.mesh)}; wheel {street.wheels[0].materials.Length} draws {Levels(street.wheels[0].mesh)}; far {Levels(street.far.mesh)}; own wheels {string.Join(",", car.Library[m].wheelNodes.Select(n => go.GetComponentsInChildren<Transform>().First(t => t.name == n).GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).Sum(r => r.sharedMaterials.Length)))}");
                var root = GameObject.Find(go.name + " (far)");
                var group = root.GetComponent<LODGroup>();
                Color[] Shot(int level)
                {
                    group.ForceLOD(level);
                    for (int i = 0; i < 3; i++) cam.Render();
                    RenderTexture.active = target;
                    var cut = new Texture2D(W, H, TextureFormat.RGB24, false);
                    cut.ReadPixels(new Rect(1280 - W / 2, 720 - H / 2, W, H), 0, 0);
                    RenderTexture.active = null;
                    var got = cut.GetPixels();
                    UnityEngine.Object.DestroyImmediate(cut);
                    return got;
                }
                Color[] a = Shot(0), b = Shot(1);
                group.ForceLOD(-1);
                var d = a.Select((c, i) => new Color(Mathf.Abs(c.r - b[i].r), Mathf.Abs(c.g - b[i].g), Mathf.Abs(c.b - b[i].b))).ToArray();
                int x = m % Columns * W * 3, y = sheet.height - H * (m / Columns + 1);
                sheet.SetPixels(x, y, W, H, a);
                sheet.SetPixels(x + W, y, W, H, b);
                sheet.SetPixels(x + W * 2, y, W, H, d);
                var near = group.GetLODs()[0].renderers;
                var all = car.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
                int Draws(Renderer[] of) => of.Where(r => r.enabled && r.gameObject.activeInHierarchy).Sum(r => r.sharedMaterials.Length);
                long Triangles(Renderer[] of) => of.Where(r => r.enabled && r.gameObject.activeInHierarchy && r.TryGetComponent(out MeshFilter f) && f.sharedMesh)
                    .Sum(r => Enumerable.Range(0, r.GetComponent<MeshFilter>().sharedMesh.subMeshCount).Sum(s => (long)r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(s) / 3));
                var rest = all.Except(near).ToArray();
                var light = root.GetComponentsInChildren<MeshRenderer>();
                text.AppendLine($"{m,2} {name,-26} draws {Draws(all),3} -> {Draws(rest) + Draws(light),3}   triangles {Triangles(all),6} -> {Triangles(rest) + Triangles(light.Where(r => r.name == "Far").ToArray()),6}   mean difference {d.Average(c => (c.r + c.g + c.b) / 3f):0.0000}   left: {string.Join(" ", rest.GroupBy(r => r.transform.parent ? r.transform.parent.name : "-").Select(g => g.Key + ":" + g.Count()))}");
            }
            System.IO.Directory.CreateDirectory("output/perf");
            System.IO.File.WriteAllBytes("output/perf/car-far.png", sheet.EncodeToPNG());
            System.IO.File.WriteAllText("output/perf/car-far.txt", text.ToString());
            Debug.Log(text);
        }
    }
}

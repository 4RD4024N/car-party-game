using System.Collections.Generic;
using System.Linq;
using System.Text;
using CarParty.Cars;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>What each player car costs to draw, built as in the game: draws (one per material of each part), shadow draws, corners and triangles.
    /// -executeMethod CarParty.EditorTools.CarDrawReport.Batch</summary>
    public static class CarDrawReport
    {
        public static void Batch()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var library = prefab.GetComponent<CarVisuals>().Library;
            var log = new StringBuilder("[CarDraws] name, parts, draws, of them shadow casting, materials, corners, triangles\n");
            for (int i = 0; i < library.Count; i++)
            {
                var car = Object.Instantiate(prefab);
                var visuals = car.GetComponent<CarVisuals>();
                typeof(CarVisuals).GetField("model", flags).SetValue(visuals, i);
                visuals.Build();
                var parts = car.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && r.TryGetComponent(out MeshFilter f) && f.sharedMesh).ToList();
                int draws = 0, casting = 0, corners = 0, triangles = 0;
                var materials = new HashSet<Material>();
                var looks = new Dictionary<string, int>();
                foreach (var r in parts)
                {
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    int n = Mathf.Min(mesh.subMeshCount, r.sharedMaterials.Length);
                    draws += n;
                    if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) casting += n;
                    corners += mesh.vertexCount;
                    for (int s = 0; s < n; s++)
                    {
                        var m = r.sharedMaterials[s];
                        triangles += (int)mesh.GetIndexCount(s) / 3;
                        if (!m) continue;
                        materials.Add(m);
                        string texture = m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") ? "+" + m.GetTexture("_BaseMap").name : "";
                        string look = $"{m.shader.name.Split('/').Last()}{(m.renderQueue > 2500 ? "~" : "")}{texture}";
                        looks[look] = looks.GetValueOrDefault(look) + 1;
                    }
                }
                log.AppendLine($"[CarDraws] {library[i].model.name,-20} {parts.Count,4} {draws,4} {casting,4} {materials.Count,4} {corners,7} {triangles,7}  {string.Join(", ", looks.OrderByDescending(l => l.Value).Take(7).Select(l => $"{l.Value} {l.Key}"))}");
                if (i is 0 or 17)
                    foreach (var r in parts)
                        log.AppendLine($"[CarParts] {library[i].model.name} {r.name} ({r.transform.parent.name}) {(r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off ? "" : "S")}: " +
                            string.Join(", ", r.sharedMaterials.Select(m => !m ? "-" : m.name + (m.HasProperty("_BaseColor") ? $"#{ColorUtility.ToHtmlStringRGB(m.color)}" : "") + (m.HasProperty("_Metallic") ? $"/{m.GetFloat("_Metallic"):0.##}/{m.GetFloat("_Smoothness"):0.##}" : "") + (m.shader.name.EndsWith("/Lit") && m.shader.name.StartsWith("Universal") ? "" : "@" + m.shader.name))));
                Object.DestroyImmediate(car);
            }
            Debug.Log(log);
        }
    }
}

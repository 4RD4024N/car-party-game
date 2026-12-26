using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CarParty.TrackGen.EditorTools
{
    /// <summary>The grass of one land: three tufts (mown, tall, in flower or seed) as terrain detail prefabs on CarParty/Race Grass, in the land material's colours.</summary>
    public static class GrassKit
    {
        const string Folder = "Assets/_Game/Art/Flora/Grass";

        /// <param name="straw">The blades' own colour; its alpha is how much of the ground's colour it replaces (a dry range on sand).</param>
        public static GameObject[] For(string key, Material land, Color straw)
        {
            var shader = Shader.Find("CarParty/Race Grass");
            if (!land || !shader)
            {
                Debug.LogError($"[GrassKit] {key}: no land material or no Race Grass shader.");
                return System.Array.Empty<GameObject>();
            }
            Directory.CreateDirectory(Folder);
            string path = $"{Folder}/M_Grass_{key}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            foreach (string name in new[] { "_GrassLush", "_GrassDry", "_GrassDark", "_FlowerColor" }) material.SetColor(name, land.GetColor(name));
            foreach (string name in new[] { "_DryAmount", "_Snow", "_SnowLine" }) material.SetFloat(name, land.GetFloat(name));
            material.SetColor("_Straw", straw);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return new[]
            {
                Prefab(key, "Mown", material, Tuft("Mown", 3, 10, 0.34f, 0.15f, 0.26f, 0.055f, 1, 0)),
                Prefab(key, "Tall", material, Tuft("Tall", 5, 10, 0.24f, 0.38f, 0.66f, 0.06f, 2, 0)),
                Prefab(key, "Bloom", material, Tuft("Bloom", 9, 6, 0.26f, 0.3f, 0.5f, 0.05f, 1, 4)),
            };
        }

        static GameObject Prefab(string key, string part, Material material, Mesh mesh)
        {
            string path = $"{Folder}/Grass_{key}_{part}.prefab";
            var go = new GameObject($"Grass_{key}_{part}");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return saved;
        }

        /// <summary>Blades leaning outwards from a round foot; <paramref name="heads"/> of them end in a flower or seed head.</summary>
        static Mesh Tuft(string name, int seed, int blades, float reach, float low, float high, float wide, int bends, int heads)
        {
            var random = new System.Random(seed);
            float R(float a, float b) => a + (b - a) * (float)random.NextDouble();
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            for (int k = 0; k < blades; k++)
            {
                float angle = (k + R(-0.35f, 0.35f)) * Mathf.PI * 2f / blades;
                var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var foot = outward * (reach * Mathf.Sqrt(R(0.02f, 1f)));
                float tall = R(low, high), lean = tall * R(0.15f, 0.5f), dice = R(0f, 1f);
                float turn = angle + R(0.9f, 2.2f);
                var side = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * (wide * R(0.8f, 1.3f));
                var normal = Vector3.Cross(side, Vector3.up).normalized;
                int first = vertices.Count;
                void Add(Vector3 p, float h)
                {
                    vertices.Add(p);
                    normals.Add(normal);
                    colours.Add(new Color(h, 0f, dice, 1f));
                }
                // a little into the ground, so a tuft on a slope shows no gap
                Add(foot - side - Vector3.up * 0.06f, 0f);
                Add(foot + side - Vector3.up * 0.06f, 0f);
                if (bends > 1)
                {
                    var middle = foot + outward * (lean * 0.3f) + Vector3.up * (tall * 0.6f);
                    Add(middle - side * 0.75f, 0.6f);
                    Add(middle + side * 0.75f, 0.6f);
                    triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
                    first += 2;
                }
                var tip = foot + outward * lean + Vector3.up * tall;
                Add(tip, 1f);
                triangles.AddRange(new[] { first, first + 2, first + 1 });
                if (k >= heads) continue;
                // a head: a flat diamond facing half up, seen from the road and from above
                float s = R(0.05f, 0.075f);
                int h0 = vertices.Count;
                var across = new Vector3(-outward.z, 0f, outward.x) * s;
                var up = (Vector3.up * 0.7f + outward * 0.7f) * s;
                foreach (var p in new[] { tip - across, tip + up, tip + across, tip - up })
                {
                    vertices.Add(p);
                    normals.Add(Vector3.up);
                    colours.Add(new Color(1f, 1f, dice, 1f));
                }
                triangles.AddRange(new[] { h0, h0 + 1, h0 + 2, h0, h0 + 2, h0 + 3 });
            }
            string path = $"{Folder}/Tuft_{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = !mesh;
            if (fresh) mesh = new Mesh();
            mesh.Clear();
            mesh.name = $"Tuft_{name}";
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}

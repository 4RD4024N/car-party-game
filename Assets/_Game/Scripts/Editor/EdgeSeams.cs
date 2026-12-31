using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CarParty.EditorTools
{
    /// <summary>Trodden earth over the border where asphalt was laid straight on grass or dirt: one thin mesh a map, drawn with the seam of
    /// CarParty/Combat Dirt. Look only: no collider, nothing else in the scene moves.</summary>
    public static class EdgeSeams
    {
        const string Folder = "Assets/_Game/Art/Arenas/";
        const string Name = "EdgeSeam";

        // m out from the asphalt's edge, how much earth lies there
        static readonly (float outward, float earth)[] OnGrass = { (-0.9f, 0f), (-0.25f, 0.62f), (0.1f, 1f), (0.55f, 0.85f), (1.7f, 0f) };
        static readonly (float outward, float earth)[] OnDirt = { (-1.3f, 0f), (-0.45f, 0.5f), (0.06f, 1f) };

        // the ring road's outer kerb: the paths meet it clean
        const float FisekhaneRing = 32.6f;

        [MenuItem("Car Party/Maps/Lay Earth On Asphalt Edges", priority = 61)]
        public static void LayAll()
        {
            In("Map_Ground", scene => Ground(scene));
            In(PrototypeBuilder.BombFisekhaneScene, Fisekhane);
            AssetDatabase.SaveAssets();
        }

        static void In(string map, System.Action<Scene> lay)
        {
            string path = $"Assets/_Game/Scenes/Maps/{map}.unity";
            if (!File.Exists(path)) return;
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            lay(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (opened && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        /// <summary>Free roam's asphalt pad on its lawn.</summary>
        public static void Ground(Scene scene)
        {
            var pad = Find(scene, "AsphaltPad");
            if (!pad) return;
            var b = pad.GetComponent<Renderer>().bounds;
            var build = new Strip(OnGrass);
            build.Rectangle(new Rect(b.min.x, b.min.z, b.size.x, b.size.z), b.max.y + 0.012f, _ => true);
            Lay(pad.parent, build, "Ground", null);
        }

        /// <summary>The fireworks yard's paths on its dirt.</summary>
        static void Fisekhane(Scene scene)
        {
            var yard = Find(scene, "YardDirt");
            if (!yard) return;
            var build = new Strip(OnDirt);
            foreach (var name in new[] { "PathUnderpass", "PathFrontW", "PathFrontE", "PathShed" })
            {
                var path = Find(scene, name);
                if (!path) continue;
                var b = path.GetComponent<MeshFilter>().sharedMesh.bounds;
                build.Rectangle(new Rect(b.min.x, b.min.z, b.size.x, b.size.z), b.max.y + 0.012f, p => new Vector2(p.x, p.z).magnitude > FisekhaneRing);
            }
            Lay(yard.parent, build, "Fisekhane", yard.GetComponent<Renderer>().sharedMaterial);
        }

        static Transform Find(Scene scene, string name) =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == name);

        static void Lay(Transform parent, Strip strip, string map, Material land)
        {
            var old = parent ? parent.Find(Name) : null;
            if (old) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(Name) { isStatic = true };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = strip.Save($"{Folder}{Name}_{map}.asset");
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Earth($"{Folder}M_{Name}_{map}.mat", land);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static Material Earth(string path, Material land)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("CarParty/Combat Dirt")), path);
            if (land) m.CopyPropertiesFromMaterial(land);
            m.SetFloat("_Shoulder", 1f); // the land's plain earth, no wheel ruts
            m.SetFloat("_Seam", 1f);
            m.SetFloat("_Ruts", 0f);
            m.SetFloat("_Stones", 0.5f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent - 50;
            foreach (var pass in new[] { "DepthOnly", "DepthNormals", "MOTIONVECTORS" }) m.SetShaderPassEnabled(pass, false);
            EditorUtility.SetDirty(m);
            return m;
        }

        sealed class Strip
        {
            readonly (float outward, float earth)[] rows;
            readonly List<Vector3> points = new();
            readonly List<Vector2> road = new(), edge = new();
            readonly List<Color> colours = new();
            readonly List<int> triangles = new();

            public Strip((float, float)[] rows) => this.rows = rows;

            /// <param name="wanted">Where along the border earth belongs.</param>
            public void Rectangle(Rect r, float y, System.Func<Vector3, bool> wanted)
            {
                var corners = new[] { new Vector3(r.xMin, y, r.yMin), new Vector3(r.xMin, y, r.yMax), new Vector3(r.xMax, y, r.yMax), new Vector3(r.xMax, y, r.yMin) };
                var line = new List<(Vector3 at, Vector3 off)>();
                for (int side = 0; side < 4; side++)
                {
                    Vector3 from = corners[side], to = corners[(side + 1) % 4], before = corners[(side + 3) % 4];
                    var dir = (to - from).normalized;
                    var off = Vector3.Cross(dir, Vector3.up);
                    line.Add((from, off + Vector3.Cross((from - before).normalized, Vector3.up)));
                    int steps = Mathf.Max(1, Mathf.RoundToInt((to - from).magnitude / 1.5f));
                    for (int i = 1; i < steps; i++) line.Add((Vector3.Lerp(from, to, i / (float)steps), off));
                }
                int first = points.Count, n = line.Count;
                float along = 0f;
                for (int i = 0; i < n; i++)
                {
                    var (at, off) = line[i];
                    if (i > 0) along += (at - line[i - 1].at).magnitude;
                    // wider and narrower as cars left it; the rows keep their order
                    float wide = Mathf.Lerp(0.55f, 1.45f, Mathf.PerlinNoise(at.x * 0.23f + 11.3f, at.z * 0.23f + 5.7f));
                    foreach (var (outward, earth) in rows)
                    {
                        points.Add(at + off * (outward * (earth < 1f ? wide : 1f)));
                        road.Add(new Vector2(outward, along));
                        edge.Add(new Vector2(10f, 0f));
                        colours.Add(new Color(1f, 1f, 1f, earth));
                    }
                }
                for (int i = 0; i < n; i++)
                {
                    int next = (i + 1) % n;
                    if (!wanted(line[i].at) || !wanted(line[next].at)) continue;
                    for (int k = 0; k + 1 < rows.Length; k++)
                    {
                        int a = first + i * rows.Length + k, b = first + next * rows.Length + k;
                        triangles.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                    }
                }
            }

            public Mesh Save(string path)
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool made = !mesh;
                if (made) mesh = new Mesh();
                mesh.Clear();
                mesh.name = Path.GetFileNameWithoutExtension(path);
                mesh.SetVertices(points);
                mesh.SetUVs(0, road);
                mesh.SetUVs(2, edge);
                mesh.SetColors(colours);
                mesh.SetNormals(Enumerable.Repeat(Vector3.up, points.Count).ToList());
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                if (made) AssetDatabase.CreateAsset(mesh, path);
                EditorUtility.SetDirty(mesh);
                return mesh;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.EditorTools;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.PitchGen.EditorTools
{
    /// <summary>What a pitch lies in: opening and keeping its scene, level fields, land that rises to hills far off, masts.</summary>
    public static class PitchPlace
    {
        public static Color Hex(string h) => ColorUtility.TryParseHtmlString("#" + h, out var c) ? c : Color.magenta;

        /// <summary>The picture kept under this path, drawn the first time.</summary>
        public static Texture2D Or(string path, Func<string, Texture2D> make) => AssetDatabase.LoadAssetAtPath<Texture2D>(path) is { } kept && kept ? kept : make(path);

        /// <summary>A new scene with the pitch's root in it, the one <paramref name="build"/> fills, linked to the mode and saved.</summary>
        public static string Scene(string name, string folder, Action<Transform> build)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory("Assets/_Game/PitchGen/Kit");
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject(name.Substring(name.LastIndexOf('_') + 1)).transform;
            root.SetPositionAndRotation(PrototypeBuilder.PitchCentre, PrototypeBuilder.PitchTurn);
            build(root);
            PrototypeBuilder.PitchGame(root, PitchKit.Starts);
            PrototypeBuilder.SavePitch(scene, name);
            AssetDatabase.SaveAssets();
            return $"[{name}] built in {watch.ElapsedMilliseconds} ms";
        }

        /// <summary>A flat face turned to look along <paramref name="to"/>, whichever way round its corners come.</summary>
        public static void Facing(Shape s, Color32 colour, float smooth, float lamp, Vector3 to, params Vector3[] p)
        {
            if (Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), to) < 0f) Array.Reverse(p);
            s.Face(colour, smooth, lamp, p);
        }

        /// <summary>A material of a map's own, its colours and amounts from another.</summary>
        public static Material Copy(string path, string source, (string name, string hex)[] colours, params (string name, float value)[] amounts)
        {
            var from = AssetDatabase.LoadAssetAtPath<Material>(source);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(from), path);
            else m.CopyPropertiesFromMaterial(from);
            // the land shader's instanced variant takes its places from a terrain's height map: a mesh would vanish
            m.enableInstancing = false;
            foreach (var (name, hex) in colours) m.SetColor(name, Hex(hex));
            foreach (var (name, value) in amounts) m.SetFloat(name, value);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh Grid(string name, int n, int m, Func<int, int, Vector3> at, Func<float, float, float> high, float tile, float lowest, float flat = 1f)
        {
            var vertices = new Vector3[(n + 1) * (m + 1)];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            for (int j = 0; j <= m; j++)
                for (int i = 0; i <= n; i++)
                {
                    var p = at(i, j);
                    const float e = 3f;
                    int k = j * (n + 1) + i;
                    vertices[k] = new Vector3(p.x, high(p.x, p.z), p.z);
                    normals[k] = new Vector3(high(p.x - e, p.z) - high(p.x + e, p.z), 2f * e * flat, high(p.x, p.z - e) - high(p.x, p.z + e)).normalized;
                    uvs[k] = new Vector2(p.x, p.z) / tile;
                }
            var triangles = new List<int>();
            for (int j = 0; j < m; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                    if (Mathf.Max(Mathf.Max(vertices[a].y, vertices[b].y), Mathf.Max(vertices[c].y, vertices[d].y)) < lowest) continue;
                    foreach (var (p, q, r) in new[] { (a, c, b), (b, c, d) })
                        triangles.AddRange(Vector3.Cross(vertices[q] - vertices[p], vertices[r] - vertices[p]).y >= 0f ? new[] { p, q, r } : new[] { p, r, q });
                }
            if (triangles.Count == 0) return null;
            var mesh = new Mesh { name = name, indexFormat = vertices.Length > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            (mesh.vertices, mesh.normals, mesh.uv, mesh.triangles) = (vertices, normals, uvs, triangles.ToArray());
            // corners nothing uses go
            mesh.Optimize();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A field of ground, its picture <paramref name="tile"/> metres wide; cells wholly under <paramref name="lowest"/> are left out.</summary>
        public static GameObject Field(Transform root, string name, string assets, Material material, Rect area, float step, Func<float, float, float> high, float tile = 8f, float lowest = -50f, bool shadow = false)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(area.width / step)), m = Mathf.Max(1, Mathf.RoundToInt(area.height / step));
            var mesh = Grid(name.Replace(" ", ""), n, m, (i, j) => new Vector3(Mathf.Lerp(area.xMin, area.xMax, i / (float)n), 0f, Mathf.Lerp(area.yMin, area.yMax, j / (float)m)), high, tile, lowest);
            return Show(root, name, Keep(mesh, assets), shadow, material);
        }

        /// <summary>Land in rings round the pitch, finer the nearer, in sectors that go out of sight by themselves. <paramref name="flat"/> over 1: slopes taken for gentler than they are, so more snow lies on them.</summary>
        public static void Land(Transform root, string name, string assets, Material material, Func<float, float, float> high, float from, float to, int around, int rings, float lowest, float flat = 1f, int sectors = 12)
        {
            int n = around / sectors;
            for (int q = 0; q < sectors; q++)
            {
                int first = q * n;
                var mesh = Grid(name.Replace(" ", "") + q, n, rings, (i, j) =>
                {
                    float a = (first + i) * Mathf.PI * 2f / (n * sectors), r = from * Mathf.Pow(to / from, j / (float)rings);
                    return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                }, high, 8f, lowest, flat);
                if (mesh) Show(root, name, Keep(mesh, assets), false, material);
            }
        }

        /// <summary>Far woods as rounded crowns, a few faces each: where <paramref name="grows"/> lets them, thicker by its amount.</summary>
        public static void Woods(Transform root, string name, string assets, Func<float, float, float> high, Func<float, float, float, float> grows, float from, float to, int count, Vector2 size, params Color32[] leaves)
        {
            const int parts = 4;
            var shapes = Enumerable.Range(0, parts).Select(_ => new Shape()).ToArray();
            var random = new System.Random(count + 7);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            for (int i = 0, stood = 0; i < count * 12 && stood < count; i++)
            {
                float a = Next(0f, Mathf.PI * 2f), r = Mathf.Sqrt(Next(from * from, to * to)), x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r, y = high(x, z);
                float up = new Vector3(high(x - 4f, z) - high(x + 4f, z), 8f, high(x, z - 4f) - high(x, z + 4f)).normalized.y;
                if (Next(0f, 1f) > grows(x, z, up)) continue;
                stood++;
                float wide = Next(size.x, size.y) * (0.75f + r / to * 0.7f), tall = wide * Next(0.75f, 1.05f);
                var c = Color32.Lerp(leaves[random.Next(leaves.Length)], leaves[random.Next(leaves.Length)], Next(0f, 1f));
                Color32 low = Color32.Lerp(c, new Color32(18, 44, 30, 255), 0.3f), top = Color32.Lerp(c, new Color32(190, 210, 120, 255), 0.14f);
                shapes[Mathf.Min(parts - 1, (int)(a / (Mathf.PI * 2f) * parts))].Turned(new Vector3(x, y - wide * 0.2f, z), Quaternion.Euler(Next(-9f, 9f), Next(0f, 360f), Next(-9f, 9f)), 6, 0.05f, (wide * 0.5f, 0f, low), (wide * 0.5f, tall * 0.5f, c), (0f, tall, top));
            }
            for (int i = 0; i < parts; i++) Show(root, name, Keep(shapes[i].Loose(name.Replace(" ", "") + i), assets), false, CoatBaker.Coat());
        }

        /// <summary>A floodlight mast of the race tracks', its lamp turned on a spot of the pitch.</summary>
        public static void Mast(Transform root, Vector3 at, Vector3 aim, float strength, float range, float angle, float size = 1f)
        {
            var mast = Prop(root, FloodlightKit.MastPath, at, Mathf.Atan2(-at.x, -at.z) * Mathf.Rad2Deg, size);
            var flood = mast.GetComponent<TrackFloodlight>();
            var lamp = flood.Lamp;
            lamp.transform.rotation = Quaternion.LookRotation(root.TransformPoint(aim) - lamp.transform.position);
            (lamp.spotAngle, lamp.innerSpotAngle, lamp.range, lamp.intensity, lamp.color) = (angle, angle * 0.65f, range, strength, new Color(1f, 0.97f, 0.9f));
            flood.Set(lamp, strength, range, 420f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(flood);
            PrefabUtility.RecordPrefabInstancePropertyModifications(lamp);
            PrefabUtility.RecordPrefabInstancePropertyModifications(lamp.transform);
        }
    }
}

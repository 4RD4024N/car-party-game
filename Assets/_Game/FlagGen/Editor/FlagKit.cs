using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Cameras;
using CarParty.EditorTools;
using CarParty.ParkGen.EditorTools;
using CarParty.Surfaces;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.FlagGen.EditorTools
{
    /// <summary>
    /// What every flag field (BAYRAK KAPMACA) is made of: its scene round CaptureTheFlagMode's centre (red's half on -x), tagged grounds, solids, an edge no car
    /// leaves by, bases, starts, things a car knocks about. A map's root is not turned: local x and z are the world's.
    /// </summary>
    public static class FlagKit
    {
        public static readonly Color32 TeamRed = new(206, 44, 40, 255), TeamBlue = new(34, 96, 206, 255);
        public const float Lid = 14f;

        public static Color32 Team(float x) => x < 0f ? TeamRed : TeamBlue;

        /// <summary>A new scene with the map's root in it, filled by <paramref name="build"/>, linked to the mode and saved.</summary>
        public static string Scene(string name, string folder, Action<Transform> build)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory("Assets/_Game/FlagGen/Kit");
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject(name.Substring(name.LastIndexOf('_') + 1)).transform;
            root.position = PrototypeBuilder.FlagCentre;
            build(root);
            PrototypeBuilder.FlagLinks(root);
            PrototypeBuilder.SaveFlagMap(scene, name);
            AssetDatabase.SaveAssets();
            return $"[{name}] built in {watch.ElapsedMilliseconds} ms";
        }

        public static void Tag(GameObject go, string surface)
        {
            var found = DriveSurfaceRegistry.Instance.Find(surface);
            if (!found) Debug.LogError($"[FlagKit] No ground called {surface} for {go.name}.");
            else DriveSurfaceTag.Set(go, found);
        }

        /// <summary>A matt ground of a map's own: a colour over one of the shared ground drawings (CarParty/Map Painted _Ground), a picture if it has one.</summary>
        public static Material Matt(string path, string hex, int ground, float amount = 0.8f, float drift = 0.6f, Texture2D picture = null, float tile = 1f, float smooth = 0.12f, float rim = 1f)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("CarParty/Map Painted")), path);
            m.SetColor("_BaseColor", PitchGen.EditorTools.PitchPlace.Hex(hex));
            m.SetTexture("_BaseMap", picture);
            m.SetTextureScale("_BaseMap", Vector2.one / tile);
            foreach (var (name, value) in new[] { ("_Smoothness", smooth), ("_DetailStrength", 0f), ("_Ground", (float)ground), ("_GroundAmount", amount), ("_GroundDrift", drift), ("_Rim", rim) }) m.SetFloat(name, value);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The bases' and starts' markers. A start looks along its yaw.</summary>
        public static void Marks(Transform root, Vector3 red, Vector3 blue, IEnumerable<(Vector3 at, float yaw)> reds, IEnumerable<(Vector3 at, float yaw)> blues)
        {
            var marks = new GameObject("Marks").transform;
            marks.SetParent(root, false);
            void Mark(string name, Vector3 at, float yaw)
            {
                var t = new GameObject(name).transform;
                t.SetParent(marks, false);
                t.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            }
            Mark("MK_BASE_RED", red, 0f);
            Mark("MK_BASE_BLUE", blue, 0f);
            int i = 1;
            foreach (var (at, yaw) in reds) Mark($"MK_SPAWN_RED_{i++}", at, yaw);
            i = 1;
            foreach (var (at, yaw) in blues) Mark($"MK_SPAWN_BLUE_{i++}", at, yaw);
        }

        /// <summary>Walls nobody sees along the field's edge and a lid over it; the camera looks through them. <paramref name="ring"/> runs either way.</summary>
        public static void Cage(Transform root, string assets, Vector2[] ring, float low = -5f)
        {
            int n = ring.Length;
            var vertices = ring.Select(p => new Vector3(p.x, low, p.y)).Concat(ring.Select(p => new Vector3(p.x, Lid, p.y))).Append(new Vector3(0f, Lid, 0f)).ToArray();
            var triangles = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                // seen from both sides: a car thrown against it from anywhere meets it
                foreach (var t in new[] { new[] { i, j, n + i }, new[] { j, n + j, n + i }, new[] { n + i, n + j, 2 * n } })
                {
                    triangles.AddRange(t);
                    triangles.AddRange(new[] { t[0], t[2], t[1] });
                }
            }
            var mesh = new Mesh { name = "Cage", vertices = vertices, triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("Cage");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshCollider>().sharedMesh = Keep(mesh, assets);
            go.AddComponent<CameraPassThrough>();
            Tag(go, "Stone");
        }

        /// <summary>A round solid, standing.</summary>
        public static void Round(Transform solid, string name, Vector3 foot, float radius, float high, string surface)
        {
            // eight sides out of four crossed boxes: a wheel meets flat faces, no capsule's dome to climb
            for (int i = 0; i < 4; i++)
                Solid(solid, name, foot + Vector3.up * high * 0.5f, new Vector3(radius * 0.828f, high, radius * 2f), DriveSurfaceRegistry.Instance.Find(surface), Quaternion.Euler(0f, i * 45f, 0f));
        }

        /// <summary>The land's material with its grass held under its rock: steep ground is bare, not grown over.</summary>
        public static Material Bare(Material land)
        {
            const string path = "Assets/_Game/FlagGen/Kit/T_Flag_Thin.asset";
            var thin = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!thin)
            {
                thin = new Texture2D(4, 4, TextureFormat.RGBA32, false, true) { name = "T_Flag_Thin", wrapMode = TextureWrapMode.Clamp };
                thin.SetPixels32(Enumerable.Repeat(new Color32(102, 0, 0, 0), 16).ToArray());
                thin.Apply();
                AssetDatabase.CreateAsset(thin, path);
            }
            land.SetTexture("_Control", thin);
            EditorUtility.SetDirty(land);
            return land;
        }

        /// <summary>A solid of any (convex) outline, standing.</summary>
        public static void Prism(Transform solid, string assets, string name, Vector2[] line, float low, float high, string surface)
        {
            int n = line.Length;
            var mesh = new Mesh { name = $"Solid_{solid.parent.name}_{name}_{solid.childCount}", vertices = line.Select(p => new Vector3(p.x, low, p.y)).Concat(line.Select(p => new Vector3(p.x, high, p.y))).ToArray() };
            mesh.triangles = Enumerable.Range(0, n).SelectMany(i => new[] { i, n + i, (i + 1) % n, (i + 1) % n, n + i, n + (i + 1) % n }).Concat(Enumerable.Range(1, n - 2).SelectMany(i => new[] { 0, i, i + 1, n, n + i + 1, n + i })).ToArray();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(solid, false);
            var c = go.AddComponent<MeshCollider>();
            c.convex = true;
            c.sharedMesh = Keep(mesh, assets);
            Tag(go, surface);
        }

        /// <summary>A solid of any corners: the skin drawn tight round them.</summary>
        public static void Hull(Transform solid, string assets, string name, string surface, params Vector3[] corners)
        {
            var mesh = new Mesh { name = $"Solid_{solid.parent.name}_{name}_{solid.childCount}", vertices = corners };
            mesh.triangles = Enumerable.Range(0, corners.Length - 2).SelectMany(i => new[] { i, i + 1, i + 2 }).ToArray();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(solid, false);
            var c = go.AddComponent<MeshCollider>();
            c.convex = true;
            c.sharedMesh = Keep(mesh, assets);
            Tag(go, surface);
        }

        /// <summary>A sheet of white water down a line of points, lip to foot; <paramref name="wide"/> along the wall, seen from <paramref name="front"/>.</summary>
        public static GameObject Fall(Transform root, string assets, string file, string name, Vector3[] line, Vector3 side, float wide, float spread, Vector3 front)
        {
            var mesh = new Mesh { name = name.Replace(" ", "") };
            var at = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < line.Length; i++)
            {
                float half = wide * 0.5f * Mathf.Lerp(1f, spread, i / (float)(line.Length - 1));
                for (int q = 0; q <= 4; q++) at.Add(line[i] + side * Mathf.Lerp(-half, half, q / 4f));
                if (i == 0) continue;
                for (int q = 0; q < 4; q++)
                {
                    int a = (i - 1) * 5 + q, c = a + 5;
                    tris.AddRange(new[] { a, a + 1, c, a + 1, c + 1, c });
                }
            }
            mesh.vertices = at.ToArray();
            mesh.uv = at.Select(p => new Vector2(Vector3.Dot(p, side), p.y)).ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            if (Vector3.Dot(mesh.normals[mesh.vertexCount / 2], front) < 0f) { mesh.triangles = mesh.triangles.Reverse().ToArray(); mesh.RecalculateNormals(); }
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var go = Show(root, name, Keep(mesh, assets), false, CoatBaker.Coat());
            var m = PrototypeBuilder.FlagFalls(file, go.GetComponent<Renderer>());
            m.SetColor("_WaterColor", new Color32(220, 235, 240, 255));
            m.SetColor("_DeepColor", new Color32(143, 185, 198, 255));
            m.SetFloat("_Foam", 0.8f);
            EditorUtility.SetDirty(m);
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        /// <summary>A log or pole between two points: bark, its cut ends pale with a ring in them.</summary>
        public static void Log(Shape s, Vector3 a, Vector3 b, float r, Color32 bark, int sides = 8)
        {
            Color32 cut = new(206, 168, 118, 255), heart = new(172, 124, 78, 255);
            var d = (b - a).normalized;
            s.Bar(a, b, r, r * 0.94f, bark, sides, 0.1f);
            foreach (int k in new[] { -1, 1 })
            {
                var turn = Quaternion.FromToRotation(Vector3.up, d * k);
                s.Turned((k < 0 ? a : b) - d * k * 0.01f, turn, sides, 0.1f, (r * 0.93f, 0f, cut), (r * 0.9f, 0.03f, cut), (r * 0.4f, 0.032f, heart), (0f, 0.034f, heart));
            }
        }

        // ---------- things a car knocks about ----------

        /// <summary>One kind of loose thing: its look (0 at its foot) and where they stand.</summary>
        public static void Loose(Transform root, string assets, string kind, Shape look, params (float x, float z, float yaw)[] at) => Loose(root, assets, kind, look, "", at);

        /// <summary>The same in a colour of its own (<paramref name="variant"/>).</summary>
        public static void Loose(Transform root, string assets, string kind, Shape look, string variant, params (float x, float z, float yaw)[] at)
        {
            var parent = root.Find("Loose");
            if (!parent)
            {
                parent = new GameObject("Loose").transform;
                parent.SetParent(root, false);
            }
            var mesh = Keep(look.Loose("Loose_" + kind + variant), assets);
            int n = parent.Cast<Transform>().Count(t => t.name.StartsWith($"BRK_{kind}_"));
            foreach (var (x, z, yaw) in at)
            {
                var go = Show(parent, $"BRK_{kind}_{++n:00}", mesh, true, CoatBaker.Coat());
                go.transform.SetLocalPositionAndRotation(new Vector3(x, 0.3f, z), Quaternion.Euler(0f, yaw, 0f));
            }
        }

        /// <summary>A pennant on a pole, swaying: a pivot at the pole with the cloth under it.</summary>
        public static void Banner(Transform root, string assets, Vector3 foot, float yaw, Color32 cloth, Color32 band, float high = 6.4f)
        {
            string name = "Banner_" + ColorUtility.ToHtmlStringRGB(cloth);
            var s = new Shape();
            s.Bar(Vector3.zero, Vector3.up * high, 0.08f, 0.07f, Cream, 8);
            s.Turned(Vector3.up * (high - 0.02f), Quaternion.identity, 8, 0.5f, (0.13f, 0f, Amber), (0.16f, 0.12f, Amber), (0f, 0.3f, Amber));
            float top = high - 0.2f;
            foreach (int k in new[] { 1, -1 })
            {
                Vector3 P(float x, float y) => new(x, y, 0.012f * k);
                PitchGen.EditorTools.PitchPlace.Facing(s, cloth, 0.12f, 0f, Vector3.forward * k, P(0.07f, top), P(1.3f, top), P(1.3f, top - 3.4f), P(0.07f, top - 2.9f));
                Vector3 Q(float x, float y) => new(x, y, 0.02f * k);
                PitchGen.EditorTools.PitchPlace.Facing(s, band, 0.12f, 0f, Vector3.forward * k, Q(0.07f, top - 0.75f), Q(1.3f, top - 0.75f), Q(1.3f, top - 1.2f), Q(0.07f, top - 1.2f));
            }
            var go = Show(root, "Banner", Keep(s.Loose(name), assets), true, CoatBaker.Coat());
            go.transform.SetLocalPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<Fx.DriftWave>().Configure(Vector3.up, 9f, 3.4f + Mathf.Repeat(foot.x, 1f), foot.z);
        }
    }
}

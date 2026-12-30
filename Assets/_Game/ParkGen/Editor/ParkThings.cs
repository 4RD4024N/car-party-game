using System.Collections.Generic;
using CarParty.Fx;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.ParkGen.EditorTools
{
    /// <summary>Whole things more than one car park has: a bus, a yard tractor with its trailer, market stalls, boats, a parapet, the sea.</summary>
    public static class ParkThings
    {
        /// <summary>A variant of a city's tree or bush for a park's own land. The generator sets the switch distances of whatever a biome plants on the
        /// prefab itself, so the city's must not be named there: its streets would change with them.</summary>
        public static GameObject Plant(string name) => Plant(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Art/Flora/{name}.prefab"));

        public static GameObject Plant(GameObject source)
        {
            const string folder = "Assets/_Game/ParkGen/Kit/Plants";
            string path = $"{folder}/Park_{source.name}.prefab";
            var own = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (own) return own;
            System.IO.Directory.CreateDirectory(folder);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
            own = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return own;
        }

        /// <summary>A tree of the race tracks' under fresh snow: its own prefab, its leaves white where the light falls and dark needles in the shade.</summary>
        public static GameObject Snowed(GameObject tree)
        {
            const string folder = "Assets/_Game/ParkGen/Kit/Plants";
            string path = $"{folder}/Snowed_{tree.name}.prefab";
            var go = (GameObject)PrefabUtility.InstantiatePrefab(tree);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterials = System.Array.ConvertAll(r.sharedMaterials, m =>
                {
                    if (!m || !m.HasProperty("_DeepColor")) return m;
                    string file = $"{folder}/Snowed_{m.name}.mat";
                    var own = AssetDatabase.LoadAssetAtPath<Material>(file);
                    if (!own) AssetDatabase.CreateAsset(own = new Material(m), file);
                    own.CopyPropertiesFromMaterial(m);
                    own.SetColor("_BaseColor", new Color(0.7f, 0.8f, 0.76f));
                    own.SetColor("_DeepColor", new Color(0.03f, 0.15f, 0.1f));
                    own.SetFloat("_Backlight", 0.05f);
                    own.SetFloat("_Vary", 0.2f);
                    own.SetFloat("_Smoothness", 0.25f);
                    own.SetFloat("_Sway", 0.35f);
                    EditorUtility.SetDirty(own);
                    return own;
                });
            var kept = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return kept;
        }

        static readonly Color32 Snow = new(238, 238, 232, 255), Timber = new(150, 98, 54, 255);

        /// <summary>A bus along +Z, its doors on the right; the windows one dark band. <paramref name="length"/>: 12.2 m, or half for a minibus.</summary>
        public static GameObject Bus(Transform root, string assets, string name, float length, Color32 body, Color32 band)
        {
            var s = new Shape();
            float h = length * 0.5f;
            s.Box(new Vector3(0f, 0.85f, 0f), new Vector3(2.56f, 0.86f, length), body, null, 0.6f);
            s.Box(new Vector3(0f, 0.62f, 0f), new Vector3(2.6f, 0.3f, length + 0.04f), band, null, 0.6f);
            s.Box(new Vector3(0f, 1.88f, 0f), new Vector3(2.46f, 1.24f, length - 0.1f), Glass, null, 0.88f);
            s.Box(new Vector3(0f, 2.72f, 0f), new Vector3(2.56f, 0.5f, length), body, null, 0.6f);
            s.Box(new Vector3(0f, 3.02f, -length * 0.11f), new Vector3(1.9f, 0.24f, length * 0.28f), body, null, 0.5f);
            int posts = Mathf.RoundToInt(length / 1.69f);
            for (int i = 0; i <= posts; i++)
                foreach (float x in new[] { -1.24f, 1.24f }) s.Box(new Vector3(x, 1.88f, -h + 0.2f + i * (length - 0.4f) / posts), new Vector3(0.06f, 1.26f, 0.12f), body, null, 0.6f);
            foreach (float z in length > 9f ? new[] { h - 1.4f, -0.6f } : new[] { h - 1.2f })
            {
                s.Box(new Vector3(1.27f, 1.42f, z), new Vector3(0.05f, 2.2f, 1.2f), Coal, null, 0.85f);
                s.Box(new Vector3(1.285f, 1.42f, z), new Vector3(0.06f, 2.2f, 0.06f), body);
            }
            foreach (float z in new[] { h * 0.56f, -h * 0.57f })
                foreach (float x in new[] { -1f, 1f })
                {
                    s.Bar(new Vector3(x, 0.5f, z), new Vector3(x * 1.3f, 0.5f, z), 0.5f, 0.5f, Coal, 14, 0.2f);
                    s.Bar(new Vector3(x * 1.29f, 0.5f, z), new Vector3(x * 1.31f, 0.5f, z), 0.27f, 0.27f, Pale, 10, 0.6f);
                }
            s.Box(new Vector3(0f, 2.7f, h), new Vector3(1.7f, 0.34f, 0.06f), Coal, null, 0.7f);
            foreach (float x in new[] { -0.95f, 0.95f })
            {
                s.Box(new Vector3(x, 0.86f, h + 0.01f), new Vector3(0.42f, 0.2f, 0.05f), Cream, null, 0.8f, 1.2f);
                s.Box(new Vector3(x, 0.95f, -h - 0.01f), new Vector3(0.22f, 0.34f, 0.05f), Red, null, 0.7f, 0.8f);
            }
            return Show(root, name, Keep(s.Loose(name), assets), true, CoatBaker.Coat(true));
        }

        /// <summary>A rendered wall on a stone foot, piers with broad steel rails between them to 2.6 m; one solid box 3 m high.</summary>
        public static void Parapet(Cells cells, Transform solid, Vector2 a, Vector2 b, Vector2Int render, Vector2Int rail)
        {
            var d = (b - a).normalized;
            var turn = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y));
            float length = Vector2.Distance(a, b);
            Vector3 On(float along, float y) => new(a.x + d.x * along, y, a.y + d.y * along);
            cells.Box(On(length * 0.5f, 0.16f), new Vector3(0.74f, 0.32f, length), StonePale, turn);
            cells.Box(On(length * 0.5f, 0.62f), new Vector3(0.6f, 0.62f, length), render, turn);
            cells.Box(On(length * 0.5f, 0.98f), new Vector3(0.78f, 0.13f, length + 0.06f), Kerb, turn, true);
            int bays = Mathf.Max(1, Mathf.RoundToInt(length / 6f));
            for (int i = 0; i <= bays; i++)
            {
                var foot = On(length * i / bays, 0f);
                cells.Box(foot + Vector3.up * 1.32f, new Vector3(0.62f, 2.64f, 0.62f), render, turn);
                cells.Box(foot + Vector3.up * 2.72f, new Vector3(0.78f, 0.16f, 0.78f), Kerb, turn, true);
            }
            foreach (float y in new[] { 1.28f, 1.6f, 1.92f, 2.24f }) cells.Box(On(length * 0.5f, y), new Vector3(0.07f, 0.15f, length), rail, turn, true);
            Solid(solid, "Wall", On(length * 0.5f, 1.5f), new Vector3(0.7f, 3f, length), Surface("Stone"), turn);
        }

        /// <summary>A yard tractor and its trailer as one 12.5 m body along +Z, axles named as ParkFerryRig turns them.</summary>
        public static (GameObject body, Renderer beacon) Tug(Transform root, string assets, string name, Color32 paint, Color32 load)
        {
            var s = new Shape();
            // tractor
            s.Box(new Vector3(0f, 0.82f, 4.4f), new Vector3(2.5f, 0.34f, 3.7f), Coal);
            s.Box(new Vector3(0f, 1.2f, 5.55f), new Vector3(2.6f, 0.86f, 1.36f), paint, null, 0.5f);
            s.Box(new Vector3(-0.55f, 2.35f, 5.05f), new Vector3(1.44f, 1.6f, 1.7f), paint, null, 0.5f);
            s.Box(new Vector3(-0.55f, 2.62f, 5.05f), new Vector3(1.48f, 0.82f, 1.74f), Glass, null, 0.9f);
            s.Box(new Vector3(-0.55f, 3.2f, 5.05f), new Vector3(1.6f, 0.16f, 1.86f), Snow, null, 0.4f);
            s.Box(new Vector3(0.75f, 1.85f, 5.4f), new Vector3(0.95f, 0.5f, 1f), paint, null, 0.5f);
            s.Bar(new Vector3(0.95f, 1.9f, 4.3f), new Vector3(0.95f, 3.3f, 4.3f), 0.1f, 0.1f, Pale, 8, 0.7f);
            foreach (float x in new[] { -0.95f, 0.95f })
            {
                s.Box(new Vector3(x, 1.25f, 6.25f), new Vector3(0.4f, 0.22f, 0.05f), Cream, null, 0.7f, 2f);
                s.Box(new Vector3(x, 0.95f, -6.24f), new Vector3(0.4f, 0.24f, 0.05f), Red, null, 0.5f, 1.6f);
            }
            for (int i = 0; i < 6; i++) s.Box(new Vector3(-1.1f + i * 0.44f, 0.86f, 6.24f), new Vector3(0.22f, 0.22f, 0.05f), i % 2 == 0 ? Amber : Coal, Quaternion.Euler(0f, 0f, 24f));
            // trailer and its load
            s.Box(new Vector3(0f, 1.14f, -1.4f), new Vector3(2.6f, 0.26f, 9.7f), Steel);
            s.Box(new Vector3(0f, 2.54f, -1.9f), new Vector3(2.56f, 2.54f, 8.6f), load, null, 0.4f);
            for (int i = 0; i < 17; i++)
                foreach (float x in new[] { -1.29f, 1.29f }) s.Box(new Vector3(x, 2.54f, -5.9f + i * 0.5f), new Vector3(0.05f, 2.3f, 0.16f), load, null, 0.4f);
            foreach (float y in new[] { 1.32f, 3.76f }) foreach (float x in new[] { -1.28f, 1.28f }) s.Box(new Vector3(x, y, -1.9f), new Vector3(0.1f, 0.14f, 8.64f), load, null, 0.4f);
            var go = Show(root, name, Keep(s.Loose(name), assets), true, CoatBaker.Coat(true));
            GameObjectUtility.SetStaticEditorFlags(go, 0);

            var w = new Shape();
            foreach (float x in new[] { -1f, 1f })
            {
                w.Bar(new Vector3(x * 0.82f, 0f, 0f), new Vector3(x * 1.28f, 0f, 0f), 0.52f, 0.52f, Coal, 14, 0.2f);
                w.Bar(new Vector3(x * 1.27f, 0f, 0f), new Vector3(x * 1.3f, 0f, 0f), 0.28f, 0.28f, Pale, 6, 0.6f);
                w.Bar(new Vector3(x * 1.29f, 0f, 0f), new Vector3(x * 1.33f, 0f, 0f), 0.1f, 0.1f, paint, 6, 0.6f);
            }
            var axle = Keep(w.Loose("Tug_Axle"), assets);
            int n = 1;
            foreach (float z in new[] { 5.1f, 2.6f, -3.9f, -5.2f })
            {
                var wheel = Show(go.transform, "Tug_wheel_" + n++, axle, false, CoatBaker.Coat());
                wheel.transform.localPosition = new Vector3(0f, 0.52f, z);
                GameObjectUtility.SetStaticEditorFlags(wheel, 0);
            }
            var b = new Shape();
            b.Box(Vector3.zero, new Vector3(0.28f, 0.24f, 0.28f), new Color32(255, 150, 20, 255), null, 0.4f, 4f);
            var beacon = Show(go.transform, "Beacon", Keep(b.Loose("Tug_Beacon"), assets), false, CoatBaker.Coat(true));
            beacon.transform.localPosition = new Vector3(-0.55f, 3.4f, 5.05f);
            GameObjectUtility.SetStaticEditorFlags(beacon, 0);

            var box = go.AddComponent<BoxCollider>();
            (box.center, box.size) = (new Vector3(0f, 1.95f, 0f), new Vector3(3f, 3.9f, 12.5f));
            var body = go.AddComponent<Rigidbody>();
            (body.isKinematic, body.useGravity) = (true, false);
            CarParty.Surfaces.DriveSurfaceTag.Set(go, Surface("Metal"));
            return (go, beacon.GetComponent<Renderer>());
        }

        /// <summary>A row of timber market stalls, 2.44 m deep: its counter looks along <paramref name="yaw"/>, an awning in two colours over it.</summary>
        public static void Stalls(Shape s, Transform solid, Vector3 middle, float yaw, float length, Color32 cloth, int count)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 P(float x, float y, float z) => middle + turn * new Vector3(x, y, z);
            float each = length / count;
            var random = new System.Random(count * 31 + Mathf.RoundToInt(middle.x));
            Color32[] goods = { Red, Amber, Green, Cream, Teal, new(236, 120, 40, 255), new(120, 60, 34, 255) };
            for (int i = 0; i < count; i++)
            {
                float x = (i + 0.5f) * each - length * 0.5f, w = each - 0.14f;
                // back and sides, the counter, dark inside
                s.Box(P(x, 1.27f, -0.55f), new Vector3(w, 2.54f, 1.3f), Timber, turn, 0.25f);
                s.Box(P(x, 0.5f, 0.55f), new Vector3(w, 1f, 1.2f), Timber, turn, 0.25f);
                s.Box(P(x, 1.04f, 0.6f), new Vector3(w + 0.04f, 0.08f, 1.3f), Cream, turn, 0.3f);
                for (int k = 0; k < Mathf.RoundToInt(w / 0.5f); k++) s.Box(P(x - w * 0.5f + 0.25f + k * 0.5f, 0.5f, 1.16f), new Vector3(0.06f, 0.98f, 0.03f), new Color32(118, 74, 40, 255), turn);
                s.Box(P(x, 1.75f, 0.11f), new Vector3(w - 0.3f, 1.2f, 0.04f), new Color32(58, 40, 30, 255), turn);
                s.Box(P(x, 2.24f, 0.2f), new Vector3(w * 0.7f, 0.06f, 0.16f), Warm, turn, 0.3f, 2.4f);
                for (int row = 0; row < 2; row++)
                    for (int k = 0; k < Mathf.RoundToInt(w / 0.42f); k++)
                        s.Box(P(x - w * 0.5f + 0.24f + k * 0.42f, row == 0 ? 1.17f : 1.6f, row == 0 ? 0.75f : 0.2f), new Vector3(0.32f, 0.12f + 0.16f * (float)random.NextDouble(), row == 0 ? 0.5f : 0.16f), goods[(i * 3 + k / 2 + row) % goods.Length], turn, 0.3f);
                foreach (float o in new[] { -w * 0.5f + 0.07f, w * 0.5f - 0.07f }) s.Box(P(x + o, 1.8f, 1.05f), new Vector3(0.12f, 1.5f, 0.12f), Timber, turn);
                // the awning's stripes
                int stripes = Mathf.Max(3, Mathf.RoundToInt(w / 0.5f));
                for (int k = 0; k < stripes; k++)
                {
                    float at = x - w * 0.5f + (k + 0.5f) * w / stripes;
                    s.Box(P(at, 2.72f, 0.62f), new Vector3(w / stripes, 0.07f, 1.95f), k % 2 == 0 ? cloth : Snow, turn * Quaternion.Euler(11f, 0f, 0f), 0.2f);
                    s.Box(P(at, 2.42f, 1.57f), new Vector3(w / stripes, 0.24f, 0.05f), k % 2 == 0 ? cloth : Snow, turn, 0.2f);
                }
            }
            Solid(solid, "Stalls", middle + Vector3.up * 1.295f, new Vector3(length, 2.59f, 2.44f), Surface("Wood"), turn);
        }

        /// <summary>A small fishing boat along +Z, 0 at the water.</summary>
        public static Shape Boat(Color32 hull, Color32 trim)
        {
            var s = new Shape();
            (float z, float half, float sheer)[] ribs = { (-3.6f, 0.95f, 0.82f), (-2f, 1.25f, 0.74f), (0f, 1.36f, 0.72f), (2f, 1.12f, 0.86f), (3.3f, 0.5f, 1.12f), (3.95f, 0.04f, 1.3f) };
            for (int i = 0; i < ribs.Length - 1; i++)
            {
                var (p, q) = (ribs[i], ribs[i + 1]);
                foreach (int k in new[] { -1, 1 })
                {
                    void Strip(float y0, float y1, float in0, float in1, Color32 c)
                    {
                        Vector3 a = new(k * p.half * in0, y0 * p.sheer, p.z), b = new(k * q.half * in0, y0 * q.sheer, q.z), e = new(k * q.half * in1, y1 * q.sheer, q.z), f = new(k * p.half * in1, y1 * p.sheer, p.z);
                        if (k > 0) s.Face(c, 0.45f, 0f, a, f, e, b);
                        else s.Face(c, 0.45f, 0f, a, b, e, f);
                    }
                    Strip(-0.6f, 0.08f, 0.55f, 0.88f, trim);
                    Strip(0.08f, 0.78f, 0.88f, 1f, hull);
                    Strip(0.78f, 1f, 1f, 1.05f, trim);
                }
                s.Face(Timber, 0.3f, 0f, new Vector3(-p.half, 0.6f * p.sheer, p.z), new Vector3(-q.half, 0.6f * q.sheer, q.z), new Vector3(q.half, 0.6f * q.sheer, q.z), new Vector3(p.half, 0.6f * p.sheer, p.z));
            }
            s.Face(hull, 0.45f, 0f, new Vector3(-0.95f, 0.82f, -3.6f), new Vector3(0.95f, 0.82f, -3.6f), new Vector3(0.6f, -0.4f, -3.6f), new Vector3(-0.6f, -0.4f, -3.6f));
            s.Box(new Vector3(0f, 1.35f, -1f), new Vector3(1.5f, 1.5f, 1.8f), Snow, null, 0.4f);
            s.Box(new Vector3(0f, 1.62f, -1f), new Vector3(1.54f, 0.5f, 1.84f), Glass, null, 0.85f);
            s.Box(new Vector3(0f, 2.16f, -1f), new Vector3(1.8f, 0.12f, 2.1f), trim, null, 0.4f);
            s.Bar(new Vector3(0f, 2.1f, -0.6f), new Vector3(0f, 3.7f, -0.6f), 0.06f, 0.05f, Timber, 6);
            s.Box(new Vector3(0f, 0.75f, 1.6f), new Vector3(1.1f, 0.4f, 1.1f), new Color32(40, 120, 130, 255), null, 0.2f);
            foreach (float z in new[] { -2.4f, 1f }) foreach (int k in new[] { -1, 1 }) s.Bar(new Vector3(k * 1.36f, 0.62f, z), new Vector3(k * 1.36f, 0.16f, z), 0.13f, 0.13f, Coal, 8);
            return s;
        }

        /// <summary>The sea as a level sheet. The shader reads the ground's depth under it.</summary>
        public static void Sea(Transform root, string assets, Material water, float level, Rect area)
        {
            const int n = 24;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int z = 0; z <= n; z++)
                for (int x = 0; x <= n; x++) vertices.Add(new Vector3(Mathf.Lerp(area.xMin, area.xMax, x / (float)n), 0f, Mathf.Lerp(area.yMin, area.yMax, z / (float)n)));
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    int i = z * (n + 1) + x;
                    triangles.AddRange(new[] { i, i + n + 1, i + 1, i + 1, i + n + 1, i + n + 2 });
                }
            var mesh = new Mesh { name = "Sea" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.SetUVs(0, vertices.ConvertAll(v => new Vector2(v.x, v.z)));
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var go = Show(root, "Sea", Keep(mesh, assets), false, water);
            go.transform.localPosition = Vector3.up * level;
        }

        /// <summary>A few gulls wheeling about a spot.</summary>
        public static void Gulls(Transform root, string assets, Vector3 about, int count, float radius)
        {
            var wing = new Shape();
            Color32 grey = new(196, 202, 206, 255);
            foreach (bool under in new[] { false, true })
            {
                Vector3 a = new(0f, 0f, 0.16f), b = new(0.62f, 0.05f, 0.1f), c = new(1.15f, 0f, -0.14f), d = new(0.55f, 0.03f, -0.16f), e = new(0f, 0f, -0.16f);
                if (under) wing.Face(Snow, 0.1f, 0f, a, b, c, d, e);
                else wing.Face(grey, 0.1f, 0f, e, d, c, b, a);
            }
            var body = new Shape();
            body.Bar(new Vector3(0f, 0f, -0.36f), new Vector3(0f, 0f, 0f), 0.05f, 0.13f, Snow, 6);
            body.Bar(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.03f, 0.4f), 0.13f, 0.05f, Snow, 6);
            body.Box(new Vector3(0f, 0.03f, 0.45f), new Vector3(0.04f, 0.04f, 0.14f), Amber);
            Mesh w = Keep(wing.Loose("Gull_Wing"), assets), t = Keep(body.Loose("Gull_Body"), assets);
            var coat = CoatBaker.Coat();
            var flock = new GameObject("Gulls").transform;
            flock.SetParent(root, false);
            flock.localPosition = about;
            for (int i = 0; i < count; i++)
            {
                var gull = Show(flock, "Gull", t, false, coat).transform;
                foreach (int k in new[] { 1, -1 })
                {
                    var part = Show(gull, "Wing", w, false, coat).transform;
                    // the left one is the right one turned over
                    part.localScale = new Vector3(k, 1f, 1f);
                    GameObjectUtility.SetStaticEditorFlags(part.gameObject, 0);
                }
                GameObjectUtility.SetStaticEditorFlags(gull.gameObject, 0);
                gull.localPosition = Quaternion.Euler(0f, i * 137f, 0f) * new Vector3(radius * 0.8f, i % 3, 0f);
            }
            flock.gameObject.AddComponent<PortGulls>().Configure(radius, 9f);
        }
    }
}

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CarParty.Cities.EditorTools
{
    /// <summary>
    /// The shore quarter's houses, drawn here in code after Moda, Kadıköy: flats with long balconies and flower boxes, row houses with a bay over a stone
    /// ground floor, stone-fronted flats with iron balconies, a seventies block, houses over shops and cafés, a wooden mansion. Each is one mesh in the
    /// city palette's cells, its glass in <see cref="CityFacades.GlassCell"/>, and a prefab in the kit's convention (pivot in the middle of the box, front along -Z).
    /// Drawn here with the front along +Z and the ground at 0; run the menu after a change.
    /// </summary>
    public static class CityHouseKit
    {
        public const string Folder = "Assets/_Game/CityGen/Houses";
        const string Meshes = Folder + "/CityHouses.asset";

        static Vector2Int C(int x, int y) => new(x, y);

        /// <summary>The cells <see cref="CityAssets"/> paints anew for each look: walls, doors, awnings and signs.</summary>
        public static readonly Vector2Int Wall = C(8, 3), Door = C(12, 1), Cloth = C(1, 3), Roof = C(13, 3);
        static readonly Vector2Int Trim = C(6, 12), Stone = C(10, 4), StoneDark = C(11, 4), Step = C(14, 11), Iron = C(4, 7), Glass = CityFacades.GlassCell, Leaf = C(8, 15), LeafLight = C(6, 15),
            Pink = C(9, 13), Flower = C(7, 14), Pot = C(2, 13), White = C(14, 4), Slab = C(12, 4), Wood = C(4, 1), DarkWood = C(7, 1), Lamp = C(5, 2), Slate = C(9, 8), Dark = C(13, 8), Brick = C(10, 0);

        public sealed class Model
        {
            public string name;
            /// <summary>Width, height, depth; and how much of the depth in front is only overhead (balconies, awnings) or steps: nothing to run into.</summary>
            public Vector3 size;
            public float overhang;
            /// <summary>Where the front door is, to the right of the middle seen from inside looking out (local +X of a front along +Z).</summary>
            public float door;
        }

        static readonly List<(Model model, System.Action<Draft, Model> draw)> All = new()
        {
            (new Model { name = "ModaApartment", size = new Vector3(12f, 18.4f, 12f), overhang = 1.3f, door = 3.6f }, (d, m) => Apartment(d, m, 4)),
            (new Model { name = "ModaGardenFlats", size = new Vector3(13f, 12.3f, 12f), overhang = 1.3f, door = 4f }, (d, m) => Apartment(d, m, 2)),
            (new Model { name = "ModaCumba", size = new Vector3(8f, 12.6f, 11f), overhang = 1f, door = -2.35f }, Cumba),
            (new Model { name = "ModaStone", size = new Vector3(11f, 17f, 12f), overhang = 1f }, StoneFlats),
            (new Model { name = "ModaBlock", size = new Vector3(14f, 21f, 13f), overhang = 1.3f }, Block),
            (new Model { name = "ModaShop", size = new Vector3(10f, 13.6f, 12f), overhang = 1.2f }, Shop),
            (new Model { name = "ModaCafe", size = new Vector3(7.6f, 11.6f, 11f), overhang = 1.4f }, Cafe),
            (new Model { name = "ModaMansion", size = new Vector3(13f, 12.4f, 11.5f), overhang = 0.4f }, Mansion),
        };

        public static CityKit.Building Building(string name, float weight, params BlockKind[] rows)
        {
            var (m, _) = All.Find(a => a.model.name == name);
            return new CityKit.Building { model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/{name}.prefab"), size = m.size, overhang = m.overhang, door = m.door, weight = weight, rows = rows };
        }

        [MenuItem("Car Party/City Generator/Build Houses", priority = 59)]
        public static void BuildAndUse()
        {
            Debug.Log(Build());
            CityAssets.UpdateKit();
        }

        public static string Build()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var palette = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/CityGen/Cities/City_Palette.mat");
            var kept = AssetDatabase.LoadMainAssetAtPath(Meshes) as Mesh;
            if (!kept) AssetDatabase.CreateAsset(kept = new Mesh { name = "CityHouses" }, Meshes);
            var old = new Dictionary<string, Mesh>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Meshes))
                if (o is Mesh mesh && mesh != kept) old[mesh.name] = mesh;
            var log = new System.Text.StringBuilder("[City] houses:");
            foreach (var (model, draw) in All)
            {
                var draft = new Draft();
                draw(draft, model);
                if (!old.TryGetValue(model.name, out var mesh)) AssetDatabase.AddObjectToAsset(mesh = new Mesh { name = model.name }, Meshes);
                draft.Into(mesh, model.size.y * 0.5f);
                EditorUtility.SetDirty(mesh);
                var b = mesh.bounds;
                log.Append($"\n  {model.name} {mesh.triangles.Length / 3} tris, box {b.min} .. {b.max} of {model.size}");
                var go = new GameObject(model.name);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = palette;
                PrefabUtility.SaveAsPrefabAsset(go, $"{Folder}/{model.name}.prefab");
                Object.DestroyImmediate(go);
            }
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        // ---------- the draft ----------

        public sealed class Draft
        {
            readonly List<Vector3> vertices = new(), normals = new();
            readonly List<Vector2> uvs = new();
            readonly List<int> triangles = new();
            Matrix4x4 frame = Matrix4x4.identity;

            /// <summary>What follows is drawn on a wall: x to its right seen from inside, y up, z out of it. 0 the front, 90 the +X side, 180 the back, -90 the -X side.</summary>
            public void On(float yaw, float out1) => frame = Matrix4x4.Rotate(Quaternion.Euler(0f, yaw, 0f)) * Matrix4x4.Translate(new Vector3(0f, 0f, out1));
            public void Free() => frame = Matrix4x4.identity;

            public void Face(Vector2Int cell, params Vector3[] p)
            {
                int from = vertices.Count;
                var q = System.Array.ConvertAll(p, v => frame.MultiplyPoint3x4(v));
                var normal = Vector3.Cross(q[1] - q[0], q[2] - q[0]).normalized;
                foreach (var v in q)
                {
                    vertices.Add(v);
                    normals.Add(normal);
                    uvs.Add(new Vector2((cell.x + 0.5f) / 16f, (cell.y + 0.5f) / 16f));
                }
                for (int i = 1; i < p.Length - 1; i++) triangles.AddRange(new[] { from, from + i, from + i + 1 });
            }

            /// <summary>An upright rectangle facing out of the wall.</summary>
            public void Pane(float x0, float x1, float y0, float y1, float z, Vector2Int cell) =>
                Face(cell, new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z));

            /// <summary>A box without the sides named in <paramref name="skip"/>: l r d u b f (-x +x -y +y -z +z).</summary>
            public void Box(float x0, float x1, float y0, float y1, float z0, float z1, Vector2Int cell, string skip = "b", float taper = 0f)
            {
                Vector3 P(float x, float y, float z) => new(y > y0 ? Mathf.Lerp(x, (x0 + x1) * 0.5f, taper) : x, y, y > y0 ? Mathf.Lerp(z, (z0 + z1) * 0.5f, taper) : z);
                if (!skip.Contains('f')) Face(cell, P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1));
                if (!skip.Contains('b')) Face(cell, P(x0, y1, z0), P(x1, y1, z0), P(x1, y0, z0), P(x0, y0, z0));
                if (!skip.Contains('r')) Face(cell, P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), P(x1, y0, z1));
                if (!skip.Contains('l')) Face(cell, P(x0, y0, z1), P(x0, y1, z1), P(x0, y1, z0), P(x0, y0, z0));
                if (!skip.Contains('u')) Face(cell, P(x0, y1, z0), P(x0, y1, z1), P(x1, y1, z1), P(x1, y1, z0));
                if (!skip.Contains('d')) Face(cell, P(x0, y0, z1), P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1));
            }

            /// <summary>Glass in a frame that stands off the wall; <paramref name="flat"/>: only drawn on it, for walls seen from afar.</summary>
            public void Window(float x, float y, float w, float h, Vector2Int trim, bool sill = false, bool flat = false, Vector2Int? shutters = null)
            {
                float a = x - w * 0.5f, b = x + w * 0.5f;
                if (flat)
                {
                    Pane(a - 0.1f, b + 0.1f, y - 0.1f, y + h + 0.1f, 0.03f, trim);
                    Pane(a, b, y, y + h, 0.05f, Glass);
                    return;
                }
                Box(a - 0.11f, b + 0.11f, y - 0.1f, y + h + 0.13f, 0f, 0.08f, trim);
                Pane(a, b, y, y + h, 0.1f, Glass);
                if (sill) Box(a - 0.2f, b + 0.2f, y - 0.2f, y - 0.08f, 0f, 0.2f, trim);
                if (shutters is not { } cell) return;
                foreach (float side in new[] { -1f, 1f })
                {
                    float s = x + side * (w * 0.5f + 0.13f + w * 0.24f);
                    Box(s - w * 0.24f, s + w * 0.24f, y - 0.05f, y + h + 0.08f, 0f, 0.06f, cell, "bd");
                }
            }

            /// <summary>An upright arch filled with one colour (or glass), its springing at <paramref name="y1"/>.</summary>
            public void Arch(float x, float w, float y0, float y1, float z, Vector2Int cell)
            {
                const int n = 6;
                var p = new Vector3[n + 3];
                p[0] = new Vector3(x - w * 0.5f, y0, z);
                p[1] = new Vector3(x + w * 0.5f, y0, z);
                for (int i = 0; i <= n; i++) p[i + 2] = new Vector3(x + Mathf.Cos(i * Mathf.PI / n) * w * 0.5f, y1 + Mathf.Sin(i * Mathf.PI / n) * w * 0.5f, z);
                Face(cell, p);
            }

            /// <summary>A slab out of the wall with a parapet round it: a solid one, or iron bars under a rail. With flowers on the parapet when asked.</summary>
            public void Balcony(float x0, float x1, float y, float depth, Vector2Int? panel, bool flowers, bool atLeft = true, bool atRight = true)
            {
                Box(x0, x1, y - 0.2f, y, 0f, depth, Trim);
                const float high = 0.95f, thick = 0.1f;
                if (panel is { } cell)
                {
                    Box(x0, x1, y, y + high, depth - thick, depth, cell, "d");
                    if (atLeft) Box(x0, x0 + thick, y, y + high, 0f, depth - thick, cell, "dbf");
                    if (atRight) Box(x1 - thick, x1, y, y + high, 0f, depth - thick, cell, "dbf");
                    Box(x0 - 0.03f, x1 + 0.03f, y + high, y + high + 0.07f, depth - thick - 0.05f, depth + 0.04f, Trim, "bd");
                }
                else
                {
                    Box(x0, x1, y + high - 0.08f, y + high, depth - 0.1f, depth, Iron, "");
                    foreach (float x in new[] { x0 + 0.05f, x1 - 0.05f }) Box(x - 0.05f, x + 0.05f, y + high - 0.08f, y + high, 0f, depth - 0.1f, Iron, "bf");
                    int bars = Mathf.Max(3, Mathf.RoundToInt((x1 - x0) / 0.32f));
                    for (int i = 0; i <= bars; i++)
                    {
                        float x = Mathf.Lerp(x0 + 0.05f, x1 - 0.05f, i / (float)bars);
                        Pane(x - 0.045f, x + 0.045f, y, y + high - 0.08f, depth - 0.02f, Iron);
                    }
                    Pane(x0, x1, y, y + 0.16f, depth - 0.015f, Iron);
                }
                if (flowers) Flowers(x0 + 0.25f, x1 - 0.25f, y + high - 0.22f, depth);
            }

            /// <summary>A trough on the outside of a rail or under a window, planted.</summary>
            public void Flowers(float x0, float x1, float y, float z)
            {
                Box(x0, x1, y, y + 0.24f, z, z + 0.26f, Pot, "bu");
                int n = Mathf.Max(2, Mathf.RoundToInt((x1 - x0) / 0.8f));
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(x0, x1, i / (float)n), b = Mathf.Lerp(x0, x1, (i + 1f) / n);
                    Box(a, b, y + 0.16f, y + (i % 2 == 0 ? 0.5f : 0.4f), z - 0.04f, z + 0.34f, i % 3 == 0 ? Leaf : i % 3 == 1 ? Pink : LeafLight, "bd", 0.35f);
                }
            }

            /// <summary>Striped cloth over a shop window, from the wall down and out.</summary>
            public void Awning(float x0, float x1, float high, float low, float out1, bool striped)
            {
                int n = striped ? Mathf.Max(3, Mathf.RoundToInt((x1 - x0) / 0.85f)) : 1;
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(x0, x1, i / (float)n), b = Mathf.Lerp(x0, x1, (i + 1f) / n);
                    var cell = i % 2 == 0 ? Cloth : White;
                    Face(cell, new Vector3(a, low, out1), new Vector3(b, low, out1), new Vector3(b, high, 0.05f), new Vector3(a, high, 0.05f));
                    Face(cell, new Vector3(a, high, 0.03f), new Vector3(b, high, 0.03f), new Vector3(b, low, out1 - 0.02f), new Vector3(a, low, out1 - 0.02f));
                    Pane(a, b, low - 0.28f, low, out1, cell);
                }
                foreach (float x in new[] { x0, x1 })
                {
                    Vector3 p = new(x, low, out1), q = new(x, high, 0.05f), r = new(x, low, 0.05f);
                    if (x == x0) Face(Cloth, p, q, r);
                    else Face(Cloth, r, q, p);
                }
            }

            /// <summary>A board with raised strokes that read as lettering.</summary>
            public void Sign(float x0, float x1, float y0, float y1, float z, Vector2Int board, int seed)
            {
                Box(x0, x1, y0, y1, 0f, z, board);
                var random = new System.Random(seed);
                float x = x0 + (x1 - x0) * 0.2f, mid = (y0 + y1) * 0.5f, h = (y1 - y0) * 0.26f;
                while (x < x1 - (x1 - x0) * 0.2f)
                {
                    float w = 0.14f + 0.16f * (float)random.NextDouble();
                    float up = random.Next(3) == 0 ? h * 1.25f : h;
                    Pane(x, x + w, mid - h, mid + up, z + 0.015f, White);
                    x += w + (random.Next(5) == 0 ? 0.3f : 0.09f);
                }
            }

            /// <summary>A hipped roof with its eaves' underside; <paramref name="flatTop"/> of its height cut off for a mansard.</summary>
            public void Hip(float x0, float x1, float z0, float z1, float y0, float y1, Vector2Int cell, float run)
            {
                Vector3 a = new(x0, y0, z0), b = new(x1, y0, z0), c = new(x1, y0, z1), d = new(x0, y0, z1);
                float rx = Mathf.Min(run, (x1 - x0) * 0.5f), rz = Mathf.Min(run, (z1 - z0) * 0.5f);
                Vector3 e = new(x0 + rx, y1, z0 + rz), f = new(x1 - rx, y1, z0 + rz), g = new(x1 - rx, y1, z1 - rz), h = new(x0 + rx, y1, z1 - rz);
                Slope(cell, d, c, g, h);
                Slope(cell, c, b, f, g);
                Slope(cell, b, a, e, f);
                Slope(cell, a, d, h, e);
                if (g.x - h.x > 0.05f && g.z - f.z > 0.05f) Face(Slab, e, h, g, f);
                Face(DarkWood, d, a, b, c);
            }

            // a roof's side, its two upper corners one where they meet
            void Slope(Vector2Int cell, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                if ((c - d).sqrMagnitude < 0.003f) Face(cell, a, b, c);
                else Face(cell, a, b, c, d);
            }

            /// <summary>A gable looking out of the wall: its triangle, its two slopes back into the roof.</summary>
            public void Gable(float x0, float x1, float y0, float y1, float z0, float z1, Vector2Int face, Vector2Int cover, float eave = 0.22f)
            {
                float m = (x0 + x1) * 0.5f;
                Face(face, new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(m, y1, z1));
                float slope = (y1 - y0) / (m - x0), low = y0 - eave * slope, z = z1 + eave;
                Vector3 l = new(x0 - eave, low, z), r = new(x1 + eave, low, z), t = new(m, y1, z), lb = new(x0 - eave, low, z0), rb = new(x1 + eave, low, z0), tb = new(m, y1, z0);
                Vector3 up = Vector3.up * 0.14f;
                Face(cover, l + up, t + up, tb + up, lb + up);
                Face(cover, t + up, r + up, rb + up, tb + up);
                Face(Trim, l, t, t + up, l + up);
                Face(Trim, t, r, r + up, t + up);
                Face(DarkWood, l, lb, tb, t);
                Face(DarkWood, t, tb, rb, r);
            }

            /// <summary>A way in set back into a wall that is drawn round it: its reveal, two steps, the door under a light.</summary>
            public void Entrance(float x, float w, float h, float deep, float rise, Vector2Int reveal, Vector2Int door, bool glazed)
            {
                float a = x - w * 0.5f, b = x + w * 0.5f;
                Face(reveal, new Vector3(a, 0f, 0f), new Vector3(a, 0f, -deep), new Vector3(a, h, -deep), new Vector3(a, h, 0f));
                Face(reveal, new Vector3(b, h, 0f), new Vector3(b, h, -deep), new Vector3(b, 0f, -deep), new Vector3(b, 0f, 0f));
                Face(reveal, new Vector3(a, h, -deep), new Vector3(b, h, -deep), new Vector3(b, h, 0f), new Vector3(a, h, 0f));
                Box(a, b, 0f, rise * 0.5f, -deep, 0.35f, Step, "bd");
                Box(a, b, 0f, rise, -deep, -0.05f, Step, "bdlr");
                Pane(a, b, rise, h, -deep, Trim);
                if (glazed)
                {
                    Pane(a + 0.12f, x - 0.06f, rise + 0.35f, h - 0.7f, -deep + 0.03f, Glass);
                    Pane(x + 0.06f, b - 0.12f, rise + 0.35f, h - 0.7f, -deep + 0.03f, Glass);
                    Pane(a + 0.06f, b - 0.06f, rise, rise + 0.35f, -deep + 0.02f, door);
                }
                else
                {
                    Pane(a + 0.12f, b - 0.12f, rise, h - 0.7f, -deep + 0.03f, door);
                    foreach (float side in new[] { -1f, 1f })
                        foreach (float y in new[] { 0.2f, 1.15f })
                            Box(x + side * (w * 0.21f) - w * 0.13f, x + side * (w * 0.21f) + w * 0.13f, rise + y, rise + y + 0.75f, -deep + 0.03f, -deep + 0.07f, door);
                }
                Pane(a + 0.12f, b - 0.12f, h - 0.6f, h - 0.12f, -deep + 0.03f, Glass);
                Box(x - 0.16f, x + 0.16f, h - 0.1f, h, -deep * 0.5f - 0.16f, -deep * 0.5f + 0.16f, Lamp, "u");
            }

            /// <summary>A wall from the ground up with a gap for <see cref="Entrance"/>.</summary>
            public void WallRound(float x0, float x1, float h, float gap, float w, float gapHeight, Vector2Int cell)
            {
                float a = gap - w * 0.5f, b = gap + w * 0.5f;
                Pane(x0, a, 0f, h, 0f, cell);
                Pane(b, x1, 0f, h, 0f, cell);
                Pane(a, b, gapHeight, h, 0f, cell);
            }

            /// <summary>An air conditioner's outer unit on its bracket.</summary>
            public void Air(float x, float y)
            {
                Box(x - 0.42f, x + 0.42f, y, y + 0.58f, 0.05f, 0.36f, White, "b");
                Pane(x - 0.3f, x + 0.12f, y + 0.09f, y + 0.49f, 0.37f, Dark);
            }

            /// <summary>As it was drawn, for kits with their own convention (the car parks').</summary>
            public Mesh Loose(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }

            /// <summary>Turned to the kit's convention: the pivot half way up, the front along -Z.</summary>
            public void Into(Mesh mesh, float half)
            {
                mesh.Clear();
                mesh.SetVertices(vertices.ConvertAll(v => new Vector3(-v.x, v.y - half, -v.z)));
                mesh.SetNormals(normals.ConvertAll(v => new Vector3(-v.x, v.y, -v.z)));
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
            }
        }

        /// <summary>The side and back walls of a body and what little is on them.</summary>
        static void Shell(Draft d, float w, float zb, float zf, float y0, float y1, Vector2Int cell, float firstSill, float storey, int storeys, bool front = false)
        {
            float middle = (zb + zf) * 0.5f, deep = zf - zb;
            foreach (float yaw in new[] { -90f, 90f, 180f })
            {
                bool back = yaw == 180f;
                // a side wall's own middle is not the box's
                float shift = back ? 0f : yaw > 0f ? -middle : middle, half = back ? w * 0.5f : deep * 0.5f;
                d.On(yaw, back ? -zb : w * 0.5f);
                d.Pane(shift - half, shift + half, y0, y1, 0f, cell);
                for (int k = 0; k < storeys; k++)
                {
                    float y = firstSill + k * storey;
                    if (back)
                        foreach (float x in new[] { -w * 0.25f, w * 0.25f }) d.Window(x, y, 1.2f, 1.5f, Trim, flat: true);
                    else d.Window(shift - (yaw > 0f ? deep : -deep) * 0.22f, y, 1f, 1.5f, Trim, flat: true);
                }
            }
            d.On(0f, zf);
            if (front) d.Pane(-w * 0.5f, w * 0.5f, y0, y1, 0f, cell);
        }

        // ---------- the houses ----------

        // flats from the sixties: long balconies with flower boxes by turns, a tiled band, a roof flat behind its terrace
        static void Apartment(Draft d, Model m, int upper)
        {
            float w = m.size.x, zb = -m.size.z * 0.5f, zf = m.size.z * 0.5f - m.overhang;
            const float g = 3.5f, f = 3.05f;
            float top = g + upper * f, x0 = -w * 0.5f, x1 = w * 0.5f, door = m.door;
            Shell(d, w, zb, zf, 0f, g, Stone, 1.2f, 1f, 0);
            Shell(d, w, zb, zf, g, top + 0.7f, Wall, g + 0.95f, f, upper, true);
            // the ground floor: stone, the way in under a canopy, windows with a planted sill
            d.WallRound(x0, x1, g, door, 2.4f, 2.9f, Stone);
            d.Entrance(door, 2.4f, 2.9f, 1.3f, 0.32f, Stone, Door, true);
            d.Box(door - 1.6f, door + 1.6f, 2.95f, 3.15f, 0f, 1.15f, Trim);
            d.Box(door - 1.5f, door + 1.5f, 3.15f, 3.42f, 0f, 0.1f, Door);
            foreach (float x in new[] { x0 + 1.9f, x0 + 4.6f })
            {
                d.Window(x, 1.05f, 1.7f, 1.5f, Trim);
                d.Flowers(x - 0.85f, x + 0.85f, 0.7f, 0.05f);
            }
            d.Box(x0, x1, 0f, 0.45f, 0f, 0.08f, StoneDark, "bd");
            // a band of wood or tile up the front beside the stair
            float band = door - 1.55f;
            d.Box(band - 0.45f, band + 0.45f, g, top + 0.7f, 0f, 0.1f, DarkWood, "bd");
            for (int k = 0; k < upper; k++)
            {
                float y = g + k * f;
                bool wide = k % 2 == 0;
                float b0 = x0 + 0.05f, b1 = wide ? band - 0.5f : band - 2.4f;
                d.Balcony(b0, b1, y, m.overhang - 0.35f, wide ? Wall : Trim, k % 2 == 0);
                // balcony doors: glass down to the floor
                d.Window((b0 + b1) * 0.5f - 1.1f, y + 0.12f, 1.7f, 2.2f, Trim);
                d.Window((b0 + b1) * 0.5f + 1.1f, y + 0.12f, 1.1f, 2.2f, Trim);
                if (!wide) d.Window(band - 1.45f, y + 0.95f, 1f, 1.4f, Trim);
                d.Window(door + 0.3f, y + 0.85f, 1.9f, 1.5f, Trim, sill: true);
                if (k % 3 == 1) d.Air(door + 0.3f, y + 0.02f);
            }
            d.Box(x0 - 0.06f, x1 + 0.06f, top - 0.12f, top + 0.12f, 0f, 0.14f, Trim);
            // the roof flat, set back behind the parapet, under its own thin roof
            d.Free();
            d.Face(Slab, new Vector3(x0, top, zb), new Vector3(x0, top, zf), new Vector3(x1, top, zf), new Vector3(x1, top, zb));
            d.Box(x0 - 0.05f, x1 + 0.05f, top + 0.7f, top + 0.8f, zf - 0.16f, zf + 0.06f, Trim, "");
            float rb = zb + 0.2f, rf = zf - 2.6f, r0 = x0 + 1.2f, r1 = x1 - 1.2f, high = top + 2.5f;
            d.Box(r0, r1, top, high, rb, rf, White, "ud");
            d.Box(r0 - 0.35f, r1 + 0.35f, high, high + 0.2f, rb - 0.15f, rf + 0.9f, Roof, "");
            d.On(0f, rf);
            foreach (float x in new[] { -w * 0.22f, w * 0.12f }) d.Window(x, top + 0.15f, 2.2f, 2f, Trim, flat: true);
            foreach (float x in new[] { x0 + 1f, x1 - 1f })
            {
                d.Box(x - 0.3f, x + 0.3f, top, top + 0.55f, 1.4f, 2f, Pot, "d");
                d.Box(x - 0.45f, x + 0.45f, top + 0.55f, top + 1.5f, 1.25f, 2.15f, Leaf, "d", 0.45f);
            }
        }

        // a wooden row house: stone below with an arched door, a bay on brackets over the pavement, deep eaves
        static void Cumba(Draft d, Model m)
        {
            float w = m.size.x - 0.5f, zb = -m.size.z * 0.5f + 0.3f, zf = m.size.z * 0.5f - m.overhang, x0 = -w * 0.5f, x1 = w * 0.5f, door = m.door;
            const float g = 3.5f, f = 3.2f, eave = g + 2f * f, bay = 1.75f, out1 = 0.85f;
            Shell(d, w, zb, zf, 0f, g, Stone, 1f, 1f, 0);
            Shell(d, w, zb, zf, g, eave, Wall, g + 0.8f, f, 2, true);
            d.WallRound(x0, x1, g, door, 1.6f, 3f, Stone);
            d.Entrance(door, 1.6f, 3f, 0.6f, 0.4f, StoneDark, Door, false);
            // stones round the door and at the house's corners
            for (int i = 0; i < 6; i++)
            {
                float y = 0.12f + i * 0.55f, long1 = i % 2 == 0 ? 0.52f : 0.34f;
                d.Box(x0 - 0.03f, x0 + long1, y, y + 0.45f, 0f, 0.07f, Trim, "bl");
                d.Box(x1 - long1, x1 + 0.03f, y, y + 0.45f, 0f, 0.07f, Trim, "br");
            }
            d.Box(door - 1.05f, door + 1.05f, 3f, 3.28f, 0f, 0.16f, Trim);
            d.Window(0.35f, 1.15f, 1.1f, 1.6f, Trim, sill: true);
            d.Window(2.35f, 1.15f, 1.1f, 1.6f, Trim, sill: true);
            d.Flowers(-0.25f, 0.95f, 0.72f, 0.05f);
            d.Box(x0 - 0.06f, x1 + 0.06f, g - 0.12f, g + 0.14f, 0f, 0.14f, Trim);
            d.Box(x0, x0 + 0.22f, g + 0.14f, eave, 0f, 0.09f, Trim, "bdu");
            d.Box(x1 - 0.22f, x1, g + 0.14f, eave, 0f, 0.09f, Trim, "bdu");
            // the bay
            float low = g + 0.35f;
            d.Box(-bay, bay, low, eave + 0.1f, 0f, out1, Wall, "bu");
            foreach (float x in new[] { -bay + 0.25f, 0f, bay - 0.25f })
                d.Face(Trim, new Vector3(x - 0.12f, low - 0.75f, 0.02f), new Vector3(x + 0.12f, low - 0.75f, 0.02f), new Vector3(x + 0.12f, low, out1 - 0.08f), new Vector3(x - 0.12f, low, out1 - 0.08f));
            d.Box(-bay - 0.06f, bay + 0.06f, low - 0.02f, low + 0.2f, 0f, out1 + 0.06f, Trim);
            d.Box(-bay - 0.06f, bay + 0.06f, low + f - 0.12f, low + f + 0.08f, 0f, out1 + 0.06f, Trim);
            for (int k = 0; k < 2; k++)
            {
                float y = low + k * f + 0.6f;
                d.On(0f, zf + out1);
                foreach (float x in new[] { -1.12f, 0f, 1.12f }) d.Window(x, y, 0.78f, 2f, Trim);
                d.On(0f, zf);
                foreach (float x in new[] { -2.85f, 2.85f }) d.Window(x, g + k * f + 0.85f, 0.75f, 1.8f, Trim, sill: true);
            }
            d.On(0f, zf);
            d.Gable(-bay - 0.05f, bay + 0.05f, eave + 0.1f, eave + 1.55f, -3f, out1, Wall, Roof);
            d.Arch(0f, 0.7f, eave + 0.35f, eave + 0.6f, out1 + 0.03f, Trim);
            d.Arch(0f, 0.46f, eave + 0.45f, eave + 0.62f, out1 + 0.05f, Glass);
            d.Free();
            d.Hip(-m.size.x * 0.5f, m.size.x * 0.5f, -m.size.z * 0.5f, zf + 0.5f, eave, m.size.y - 0.1f, Roof, m.size.x * 0.5f);
            Chimney(d, 1.9f, -2.2f, eave + 0.8f, m.size.y);
        }

        static void Chimney(Draft d, float x, float z, float y0, float y1)
        {
            d.Box(x - 0.35f, x + 0.35f, y0, y1 - 0.12f, z - 0.35f, z + 0.35f, Brick, "du");
            d.Box(x - 0.45f, x + 0.45f, y1 - 0.12f, y1, z - 0.45f, z + 0.45f, Trim, "");
        }

        // flats of the 1900s: coursed stone below round an arched gate, iron balconies up the middle, a slate mansard over a heavy cornice
        static void StoneFlats(Draft d, Model m)
        {
            float w = m.size.x - 0.4f, zb = -m.size.z * 0.5f, zf = m.size.z * 0.5f - m.overhang, x0 = -w * 0.5f, x1 = w * 0.5f;
            const float g = 4.1f, f = 3.35f, top = g + 3f * f;
            Shell(d, w, zb, zf, 0f, g, Stone, 1f, 1f, 0, true);
            Shell(d, w, zb, zf, g, top, Wall, g + 0.8f, f, 3, true);
            for (int i = 1; i < 7; i++)
            {
                float y = i * 0.56f;
                d.Pane(x0, -1.35f, y - 0.03f, y + 0.03f, 0.012f, StoneDark);
                d.Pane(1.35f, x1, y - 0.03f, y + 0.03f, 0.012f, StoneDark);
            }
            // the gate: iron and glass in an arch of paler stones, two steps, a lantern on each side
            d.Arch(0f, 2.7f, 0f, 2.2f, 0.05f, Trim);
            d.Arch(0f, 2f, 0.3f, 2.2f, 0.07f, Iron);
            d.Arch(0f, 1.7f, 2.25f, 2.3f, 0.09f, Glass);
            foreach (float x in new[] { -0.46f, 0.46f }) d.Pane(x - 0.36f, x + 0.36f, 0.75f, 2.1f, 0.09f, Glass);
            foreach (float x in new[] { -0.7f, -0.46f, -0.22f, 0.22f, 0.46f, 0.7f }) d.Pane(x - 0.03f, x + 0.03f, 0.75f, 2.1f, 0.11f, Iron);
            d.Box(-1.5f, 1.5f, 0f, 0.15f, 0f, 0.35f, Step, "bd");
            d.Box(-1.2f, 1.2f, 0.15f, 0.3f, 0f, 0.18f, Step, "bd");
            d.Box(-0.22f, 0.22f, 3.3f, 3.85f, 0f, 0.2f, Trim, "b", 0.1f);
            foreach (float x in new[] { -1.8f, 1.8f }) d.Box(x - 0.13f, x + 0.13f, 2.2f, 2.65f, 0.02f, 0.28f, Lamp, "b", 0.15f);
            foreach (float x in new[] { -3.6f, 3.6f })
            {
                d.Window(x, 1.25f, 1.5f, 1.9f, Trim, sill: true);
                for (int i = -2; i <= 2; i++) d.Pane(x + i * 0.3f - 0.03f, x + i * 0.3f + 0.03f, 1.25f, 3.15f, 0.12f, Iron);
            }
            d.Box(x0 - 0.1f, x1 + 0.1f, g - 0.15f, g + 0.15f, 0f, 0.2f, Trim);
            foreach (float x in new[] { x0 + 0.3f, x1 - 0.3f }) d.Box(x - 0.3f, x + 0.3f, g + 0.15f, top - 0.3f, 0f, 0.12f, Trim, "bdu");
            for (int k = 0; k < 3; k++)
            {
                float y = g + k * f + 0.18f;
                if (k < 2) d.Balcony(-1.7f, 1.7f, y, m.overhang - 0.25f, null, k == 0);
                else d.Balcony(-3.4f, 3.4f, y, m.overhang - 0.35f, null, true);
                d.Window(-0.72f, y + 0.08f, 1f, 2.35f, Trim);
                d.Window(0.72f, y + 0.08f, 1f, 2.35f, Trim);
                foreach (float x in new[] { -3.3f, 3.3f })
                {
                    d.Window(x, y + (k < 2 ? 0.6f : 0.08f), 1.15f, k < 2 ? 1.85f : 2.35f, Trim, sill: k < 2);
                    if (k < 2) d.Box(x - 0.85f, x + 0.85f, y + 2.62f, y + 2.8f, 0f, 0.22f, Trim);
                }
            }
            d.Free();
            d.Box(x0 - 0.2f, x1 + 0.2f, top - 0.3f, top, zb, zf + 0.35f, Trim, "bu");
            d.Hip(x0 - 0.2f, x1 + 0.2f, zb, zf + 0.35f, top, m.size.y - 0.35f, Slate, 1.2f);
            foreach (float x in new[] { -3.1f, 0f, 3.1f })
            {
                d.On(0f, zf - 0.3f);
                d.Box(x - 0.75f, x + 0.75f, top + 0.1f, top + 2f, -1.4f, 0.2f, Trim, "bud");
                d.Pane(x - 0.48f, x + 0.48f, top + 0.35f, top + 1.75f, 0.22f, Glass);
                d.Gable(x - 0.8f, x + 0.8f, top + 2f, top + 2.45f, -1.6f, 0.2f, Trim, Slate, 0.1f);
            }
            d.Free();
            Chimney(d, 3.6f, -3f, top + 1.6f, m.size.y);
        }

        // a block of the seventies: balconies left and right by turns, coloured panels, fins up the front, a glazed lobby between planters
        static void Block(Draft d, Model m)
        {
            float w = m.size.x, zb = -m.size.z * 0.5f, zf = m.size.z * 0.5f - m.overhang, x0 = -w * 0.5f, x1 = w * 0.5f;
            const float g = 3.6f, f = 3f;
            const int upper = 5;
            float top = g + upper * f;
            Shell(d, w, zb, zf, 0f, g, Stone, 1f, 1f, 0);
            Shell(d, w, zb, zf, g, top + 0.6f, Wall, g + 0.9f, f, upper, true);
            d.WallRound(x0, x1, g, 0f, 3.4f, 3f, Stone);
            d.Entrance(0f, 3.4f, 3f, 1.6f, 0.32f, StoneDark, Door, true);
            d.Box(-2.3f, 2.3f, 3.05f, 3.25f, 0f, 1.25f, Trim);
            foreach (float x in new[] { -1f, 1f })
            {
                d.Box(x * 2.15f - 0.13f, x * 2.15f + 0.13f, 0f, 3.05f, 0.85f, 1.1f, Trim, "du");
                d.Window(x * 4.6f, 1f, 3f, 1.7f, Trim);
                d.Box(x * 4.6f - 1.9f, x * 4.6f + 1.9f, 0f, 0.5f, 0f, 0.7f, StoneDark, "bd");
                for (int i = 0; i < 4; i++)
                {
                    float a = x * 4.6f - 1.7f + i * 0.85f;
                    d.Box(a, a + 0.85f, 0.5f, i % 2 == 0 ? 1.05f : 0.85f, 0.05f, 0.65f, i % 2 == 0 ? Leaf : LeafLight, "bd", 0.3f);
                }
            }
            foreach (float x in new[] { -0.95f, 0.95f }) d.Box(x - 0.12f, x + 0.12f, g, top + 0.6f, 0f, 0.55f, Trim, "bd");
            for (int k = 0; k < upper; k++)
            {
                float y = g + k * f;
                d.Window(0f, y + 0.7f, 1.2f, 1.6f, Trim);
                foreach (float x in new[] { -1f, 1f })
                {
                    bool balcony = k % 2 == 0 == x > 0f;
                    float a = x > 0f ? 1.3f : x0 + 0.1f, b = x > 0f ? x1 - 0.1f : -1.3f, c = (a + b) * 0.5f;
                    if (balcony)
                    {
                        d.Balcony(a, b, y, m.overhang - 0.1f - 0.26f, Door, k % 4 < 2);
                        d.Window(c - 1.2f, y + 0.12f, 1.9f, 2.15f, Trim);
                        d.Window(c + 1.4f, y + 0.12f, 1.2f, 2.15f, Trim);
                    }
                    else
                    {
                        d.Box(a, b, y + 0.05f, y + 0.8f, 0f, 0.08f, Trim);
                        d.Window(c - 1.3f, y + 0.95f, 1.8f, 1.45f, Trim);
                        d.Window(c + 1.3f, y + 0.95f, 1.8f, 1.45f, Trim);
                        if (k % 2 == 1) d.Air(c, y + 0.12f);
                    }
                }
            }
            d.Free();
            d.Face(Slab, new Vector3(x0, top, zb), new Vector3(x0, top, zf), new Vector3(x1, top, zf), new Vector3(x1, top, zb));
            d.Box(x0 - 0.06f, x1 + 0.06f, top + 0.5f, top + 0.7f, zf - 0.2f, zf + 0.1f, Trim, "");
            d.Box(-2f, 2f, top, m.size.y - 0.15f, -3f, 1.5f, White, "d");
            d.Box(-2.3f, 2.3f, m.size.y - 0.15f, m.size.y, -3.3f, 1.8f, Trim, "");
        }

        // two flats and an attic over a shop: striped awning, a board with its name, goods in the windows
        static void Shop(Draft d, Model m)
        {
            float w = m.size.x, zb = -m.size.z * 0.5f, zf = m.size.z * 0.5f - m.overhang, x0 = -w * 0.5f, x1 = w * 0.5f;
            const float g = 3.9f, f = 3f, top = g + 3f * f;
            Shell(d, w, zb, zf, 0f, g, Stone, 1f, 1f, 0);
            Shell(d, w, zb, zf, g, top + 0.5f, Wall, g + 0.9f, f, 3, true);
            Front(d, x0, x1, g, 1);
            d.Awning(x0 + 0.45f, x1 - 0.45f, 3f, 2.45f, m.overhang - 0.05f, true);
            d.Box(x0 - 0.05f, x1 + 0.05f, g - 0.05f, g + 0.15f, 0f, 0.16f, Trim);
            for (int k = 0; k < 3; k++)
            {
                float y = g + k * f + 0.15f;
                foreach (float x in new[] { -3.1f, 0f, 3.1f })
                {
                    bool door = x == 0f == (k % 2 == 0);
                    d.Window(x, y + (door ? 0.08f : 0.7f), 1.15f, door ? 2.25f : 1.6f, Trim, sill: !door, shutters: Door);
                    if (door) d.Balcony(x - 1.05f, x + 1.05f, y, 0.55f, null, k == 0);
                }
            }
            d.Box(x0 - 0.12f, x1 + 0.12f, top - 0.05f, top + 0.2f, 0f, 0.3f, Trim);
            d.Free();
            d.Face(Slab, new Vector3(x0, top, zb), new Vector3(x0, top, zf), new Vector3(x1, top, zf), new Vector3(x1, top, zb));
            d.Box(x0 - 0.04f, x1 + 0.04f, top + 0.5f, top + 0.62f, zf - 0.2f, zf + 0.05f, Trim, "");
        }

        // a shop's glazed front: pillars, a painted base, the door in the middle, the board over all
        static void Front(Draft d, float x0, float x1, float g, int seed)
        {
            d.Pane(x0, x1, 0f, g, 0f, Stone);
            d.Box(x0 + 0.35f, x1 - 0.35f, 0f, 0.55f, 0f, 0.14f, Door, "bd");
            d.Box(x0 + 0.35f, x1 - 0.35f, 0.55f, 2.95f, 0f, 0.1f, Trim, "bd");
            foreach (float side in new[] { -1f, 1f })
            {
                float a = side > 0f ? 0.85f : x0 + 0.55f, b = side > 0f ? x1 - 0.55f : -0.85f, c = (a + b) * 0.5f;
                d.Pane(a, c - 0.05f, 0.68f, 2.8f, 0.12f, Glass);
                d.Pane(c + 0.05f, b, 0.68f, 2.8f, 0.12f, Glass);
            }
            d.Box(-0.7f, 0.7f, 0f, 0.12f, 0f, 0.35f, Step, "bd");
            d.Box(-0.65f, 0.65f, 0.12f, 2.75f, 0.1f, 0.16f, Door, "bd");
            d.Pane(-0.45f, 0.45f, 0.75f, 2.55f, 0.18f, Glass);
            d.Sign(x0 + 0.35f, x1 - 0.35f, 3.05f, 3.75f, 0.14f, Cloth, seed);
        }

        // a narrow old house with a café in it: one wide awning, benches at the window, ivy, a gable to the street
        static void Cafe(Draft d, Model m)
        {
            float w = m.size.x - 0.3f, zb = -m.size.z * 0.5f, zf = m.size.z * 0.5f - m.overhang, x0 = -w * 0.5f, x1 = w * 0.5f;
            const float g = 3.8f, f = 3f, eave = g + 2f * f;
            Shell(d, w, zb, zf, 0f, g, Stone, 1f, 1f, 0);
            Shell(d, w, zb, zf, g, eave, Wall, g + 0.8f, f, 2, true);
            Front(d, x0, x1, g, 5);
            d.Awning(x0 + 0.3f, x1 - 0.3f, 3f, 2.35f, m.overhang - 0.05f, false);
            foreach (float x in new[] { -2.3f, 2.3f })
            {
                d.Box(x - 0.95f, x + 0.95f, 0.38f, 0.48f, 0.16f, 0.6f, Wood, "b");
                foreach (float e in new[] { -0.75f, 0.75f }) d.Box(x + e - 0.06f, x + e + 0.06f, 0f, 0.38f, 0.2f, 0.55f, Iron, "bud");
            }
            for (int k = 0; k < 2; k++)
            {
                float y = g + k * f + 0.75f;
                foreach (float x in new[] { -1.75f, 1.75f })
                {
                    d.Window(x, y, 1.15f, 1.65f, Trim, sill: true, shutters: Door);
                    if (k == 0) d.Flowers(x - 0.6f, x + 0.6f, y - 0.42f, 0.06f);
                }
            }
            // ivy up one corner
            var random = new System.Random(4);
            for (int i = 0; i < 7; i++)
            {
                float y = 0.2f + i * 1.25f, r = 0.75f - i * 0.05f + 0.25f * (float)random.NextDouble(), x = x1 - 0.45f + 0.2f * (float)random.NextDouble();
                float lean = 0.3f * (float)random.NextDouble() - 0.1f;
                d.Box(x - r + lean, Mathf.Min(x + r * 0.45f, m.size.x * 0.5f), y - 0.35f, y + 1.25f, 0f, 0.16f + 0.05f * (i % 3), i % 3 == 1 ? LeafLight : Leaf, "b", 0.12f);
            }
            d.Box(x0 - 0.05f, x1 + 0.05f, g - 0.05f, g + 0.15f, 0f, 0.14f, Trim);
            d.Gable(x0, x1, eave, m.size.y - 0.2f, zb - zf, 0f, Wall, Roof, 0.15f);
            d.Arch(0f, 1.1f, eave + 0.3f, eave + 0.75f, 0.04f, Trim);
            d.Arch(0f, 0.8f, eave + 0.4f, eave + 0.77f, 0.06f, Glass);
        }

        // a wooden mansion in its garden: white boards, green shutters, a porch on posts, a bay with its own gable
        static void Mansion(Draft d, Model m)
        {
            float w = m.size.x - 1f, zb = -m.size.z * 0.5f + 0.5f, zf = m.size.z * 0.5f - 2.4f, x0 = -w * 0.5f, x1 = w * 0.5f;
            const float g = 0.6f, f = 3.3f, eave = g + 2f * f, porch = 1.95f;
            Shell(d, w, zb, zf, 0f, g, StoneDark, 1f, 1f, 0, true);
            Shell(d, w, zb, zf, g, eave, Wall, g + 0.9f, f, 2, true);
            // porch: deck, steps, posts, rail, its roof
            d.Box(x0, x1, 0f, g, 0f, porch, StoneDark, "bd");
            d.Box(x0 - 0.05f, x1 + 0.05f, g, g + 0.08f, 0f, porch + 0.06f, Wood, "bd");
            d.Box(-1.4f, 1.4f, 0f, g * 0.66f, porch, porch + 0.25f, Step, "bd");
            d.Box(-1.4f, 1.4f, 0f, g * 0.33f, porch, porch + 0.42f, Step, "bd");
            foreach (float x in new[] { x0 + 0.2f, -3.4f, -1.55f, 1.55f, 3.4f, x1 - 0.2f }) d.Box(x - 0.11f, x + 0.11f, g, g + 2.75f, porch - 0.3f, porch - 0.08f, Trim, "du");
            foreach (float side in new[] { -1f, 1f })
            {
                float a = side > 0f ? 1.55f : x0 + 0.2f, b = side > 0f ? x1 - 0.2f : -1.55f;
                d.Box(a, b, g + 0.85f, g + 0.95f, porch - 0.24f, porch - 0.12f, Trim, "lr");
                int bars = Mathf.RoundToInt((b - a) / 0.42f);
                for (int i = 1; i < bars; i++) d.Pane(Mathf.Lerp(a, b, i / (float)bars) - 0.06f, Mathf.Lerp(a, b, i / (float)bars) + 0.06f, g + 0.08f, g + 0.85f, porch - 0.16f, Trim);
                d.Window(side * 3.9f, g + 0.75f, 1.2f, 1.8f, Trim, shutters: Door);
                d.Window(side * 4.2f, g + f + 0.75f, 1.2f, 1.75f, Trim, sill: true, shutters: Door);
                d.Flowers(side * 3.9f - 1.1f, side * 3.9f + 1.1f, g + 0.55f, porch - 0.1f);
            }
            d.Box(-0.95f, 0.95f, g + 0.08f, g + 2.75f, 0f, 0.1f, Trim, "bd");
            d.Pane(-0.65f, 0.65f, g + 0.12f, g + 2.1f, 0.12f, Door);
            d.Pane(-0.65f, 0.65f, g + 2.2f, g + 2.62f, 0.12f, Glass);
            d.Face(Roof, new Vector3(x0 - 0.1f, g + 2.8f, porch + 0.12f), new Vector3(x1 + 0.1f, g + 2.8f, porch + 0.12f), new Vector3(x1 + 0.1f, g + 3.35f, 0f), new Vector3(x0 - 0.1f, g + 3.35f, 0f));
            d.Box(x0 - 0.1f, x1 + 0.1f, g + 2.62f, g + 2.8f, 0f, porch + 0.12f, Trim, "bu");
            // the bay over the way in
            const float bay = 1.9f;
            d.Box(-bay, bay, g + f + 0.05f, eave + 0.1f, 0f, 1.35f, Wall, "bud");
            d.Box(-bay - 0.06f, bay + 0.06f, g + f + 0.05f, g + f + 0.25f, 0f, 1.41f, Trim, "bd");
            d.On(0f, zf + 1.35f);
            foreach (float x in new[] { -1.2f, 0f, 1.2f }) d.Window(x, g + f + 0.75f, 0.82f, 1.85f, Trim);
            d.On(0f, zf);
            d.Gable(-bay - 0.05f, bay + 0.05f, eave + 0.1f, eave + 1.9f, -4f, 1.35f, Wall, Roof, 0.3f);
            d.Arch(0f, 0.9f, eave + 0.4f, eave + 0.75f, 1.38f, Trim);
            d.Arch(0f, 0.62f, eave + 0.5f, eave + 0.77f, 1.4f, Glass);
            d.Box(x0 - 0.05f, x1 + 0.05f, eave - 0.25f, eave, 0f, 0.1f, Trim, "b");
            d.Free();
            d.Hip(-m.size.x * 0.5f, m.size.x * 0.5f, -m.size.z * 0.5f, zf + 0.6f, eave, m.size.y - 0.8f, Roof, (zf + 0.6f + m.size.z * 0.5f) * 0.5f);
            Chimney(d, 3f, -1.8f, eave + 1.6f, m.size.y);
        }
    }
}

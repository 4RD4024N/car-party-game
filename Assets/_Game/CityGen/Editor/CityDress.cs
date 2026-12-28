using System.Collections.Generic;
using System.Linq;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;

namespace CarParty.Cities.EditorTools
{
    /// <summary>What the palette models cannot say with a colour: their see-through glass and what shines at night, each cut out into a sub-mesh of its own.
    /// Lamps are drawn with the maps' lit coat (their palette colour in the corners, brightness in the alpha): a glow, no light, so they cost nothing more.</summary>
    static class CityDress
    {
        const string Folder = "Assets/_Game/CityGen/Cities";
        static readonly Vector2Int Tinted = new(15, 4);

        /// <summary>Faces of a palette cell that shine, between two heights (0..1 of the model's).</summary>
        readonly struct Lamp
        {
            public readonly Vector2Int cell;
            public readonly float brightness, above, below;
            public Lamp(int x, int y, float brightness, float above = 0f, float below = 1f) => (cell, this.brightness, this.above, this.below) = (new Vector2Int(x, y), brightness, above, below);
        }

        static readonly Dictionary<string, Lamp[]> Lamps = new()
        {
            ["TrafficTokyoLanterns"] = new Lamp[] { new(7, 8, 2.4f), new(0, 6, 2f) },
            ["CityGenKiosk"] = new Lamp[] { new(10, 10, 0.7f), new(5, 10, 0.7f), new(6, 10, 0.7f), new(1, 3, 0.7f, below: 0.72f), new(10, 14, 0.7f), new(12, 11, 0.7f) },
            // the poster at a bus stop's end is lit from behind
            ["CityGenBusStop"] = new Lamp[] { new(10, 12, 0.9f), new(6, 10, 0.9f) },
            ["CityGenBillboard"] = new Lamp[] { new(5, 2, 3f), new(10, 10, 0.5f), new(5, 10, 0.5f), new(6, 10, 0.5f), new(1, 9, 0.5f) },
            // the canopy's edge and the lamps under it, not the red of the pumps
            ["CityGenGasStation"] = new Lamp[] { new(1, 3, 1.1f, 0.55f), new(5, 2, 3f), new(10, 10, 0.8f) },
            ["CityGenHideout"] = new Lamp[] { new(0, 11, 2f), new(5, 2, 3f) },
            ["TrafficPoliceStation"] = new Lamp[] { new(1, 2, 1.6f), new(0, 2, 0.9f) },
        };

        public static void Things(CityKit kit, System.Action<Mesh> save)
        {
            foreach (var thing in kit.things)
            {
                (thing.mesh, thing.materials) = (null, System.Array.Empty<Material>());
                if (thing.prefab || !thing.model) continue;
                string name = thing.model.name;
                var source = thing.model.GetComponentInChildren<MeshFilter>().sharedMesh;
                if (thing.kind == PropKind.SiteFrame)
                {
                    // a wall this size needs its courses and a net its weave from across the street: materials of their own, seen further than the palette's detail
                    var (v, n, uv, tri) = CityFacades.Read(source);
                    var cells = new[] { new Vector2Int(-1, -1), new Vector2Int(7, 3), new Vector2Int(8, 15) };
                    var parts = cells.Select(_ => new List<int>()).ToArray();
                    for (int i = 0; i < tri.Length; i += 3) parts[Mathf.Max(0, System.Array.IndexOf(cells, CityFacades.Cell(uv[tri[i]])))].AddRange(new[] { tri[i], tri[i + 1], tri[i + 2] });
                    // the bricks are laid in the wall's own metres: they show on the low detail setting too, which drops the painted detail
                    foreach (int i in parts[1].Distinct()) uv[i] = (Mathf.Abs(n[i].y) > 0.7f ? new Vector2(v[i].x, v[i].z) : Mathf.Abs(n[i].x) > 0.7f ? new Vector2(v[i].z, v[i].y) : new Vector2(v[i].x, v[i].y)) / 2.4f;
                    var frame = new Mesh { name = name + "_dressed", vertices = v, normals = n, uv = uv, subMeshCount = 3 };
                    for (int i = 0; i < 3; i++) frame.SetTriangles(parts[i], i);
                    frame.RecalculateBounds();
                    thing.mesh = frame;
                    var brick = Surface(kit, "City_Brick", Color.white, "Concrete", 3f, 0.4f, 60f);
                    brick.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Art/Surfaces/BrickWall/BrickWall_BaseColor.png"));
                    thing.materials = new[] { kit.paint, brick, Surface(kit, "City_Net", new Color32(52, 128, 74, 255), "Fabric", 1.2f, 0.8f, 90f) };
                    save(frame);
                    continue;
                }
                if (thing.kind == PropKind.Ferry)
                {
                    // rooms behind a ship's windows, as in the houses
                    thing.mesh = CityFacades.Split(source, name + "_glass");
                    thing.materials = new[] { kit.paint, kit.glass };
                    save(thing.mesh);
                    continue;
                }
                var pane = thing.kind switch { PropKind.BusStop => Tinted, PropKind.Simit => CityFacades.GlassCell, _ => new Vector2Int(-1, -1) };
                var (mesh, kinds) = Cut(source, name, pane);
                if (!mesh) continue;
                thing.mesh = mesh;
                thing.materials = kinds.Select(k => k == 0 ? kit.paint : k == 1 ? kit.pane : kit.lamp).ToArray();
                save(mesh);
            }
        }

        /// <summary>A house's look, its glass cut out already, with its lamps as a third sub-mesh; null when nothing on it shines.</summary>
        public static Mesh House(Mesh look, string model)
        {
            if (!Lamps.TryGetValue(model, out var lamps)) return null;
            var mesh = Object.Instantiate(look);
            mesh.name = look.name;
            var colours = new Color32[mesh.vertexCount];
            var (rest, lit) = Shining(mesh, mesh.GetTriangles(0), lamps, colours);
            if (lit.Count == 0) return null;
            var glass = mesh.GetTriangles(1);
            mesh.colors32 = colours;
            mesh.subMeshCount = 3;
            mesh.SetTriangles(rest, 0);
            mesh.SetTriangles(glass, 1);
            mesh.SetTriangles(lit, 2);
            return mesh;
        }

        // sub-meshes in the order paint (0), pane (1), lamp (2), without the empty ones
        static (Mesh mesh, List<int> kinds) Cut(Mesh source, string model, Vector2Int pane)
        {
            Lamps.TryGetValue(model, out var lamps);
            if (lamps == null && pane.x < 0) return (null, null);
            var (v, n, uv, tri) = CityFacades.Read(source);
            var mesh = new Mesh { name = model + "_dressed", vertices = v, normals = n, uv = uv };
            var colours = new Color32[v.Length];
            var (rest, lit) = Shining(mesh, tri, lamps ?? System.Array.Empty<Lamp>(), colours);
            mesh.colors32 = colours;
            List<int> paint = new(), glass = new();
            for (int i = 0; i < rest.Count; i += 3) (CityFacades.Cell(uv[rest[i]]) == pane ? glass : paint).AddRange(rest.GetRange(i, 3));
            var parts = new[] { paint, glass, lit };
            var kinds = Enumerable.Range(0, 3).Where(k => parts[k].Count > 0).ToList();
            mesh.subMeshCount = kinds.Count;
            for (int i = 0; i < kinds.Count; i++) mesh.SetTriangles(parts[kinds[i]], i);
            mesh.RecalculateBounds();
            return (mesh, kinds);
        }

        static (List<int> rest, List<int> lit) Shining(Mesh mesh, int[] tri, Lamp[] lamps, Color32[] colours)
        {
            var v = mesh.vertices;
            var uv = mesh.uv;
            float low = v.Min(p => p.y), high = v.Max(p => p.y);
            var palette = new Texture2D(2, 2);
            palette.LoadImage(System.IO.File.ReadAllBytes("Assets/_Game/Art/City/city_palette.png"));
            List<int> rest = new(), lit = new();
            for (int i = 0; i < tri.Length; i += 3)
            {
                var cell = CityFacades.Cell(uv[tri[i]]);
                float up = ((v[tri[i]].y + v[tri[i + 1]].y + v[tri[i + 2]].y) / 3f - low) / Mathf.Max(high - low, 0.01f);
                int lamp = System.Array.FindIndex(lamps, l => l.cell == cell && up >= l.above && up <= l.below);
                (lamp < 0 ? rest : lit).AddRange(new[] { tri[i], tri[i + 1], tri[i + 2] });
                if (lamp < 0) continue;
                Color32 paint = palette.GetPixel((int)((cell.x + 0.5f) * palette.width / 16f), (int)((cell.y + 0.5f) * palette.height / 16f));
                paint.a = (byte)Mathf.RoundToInt(255f * (0.51f + 0.49f * Mathf.Clamp01(lamps[lamp].brightness / 4f)));
                for (int k = 0; k < 3; k++) colours[tri[i + k]] = paint;
            }
            Object.DestroyImmediate(palette);
            return (rest, lit);
        }

        // ---------- materials ----------

        public static void Materials(CityKit kit)
        {
            // the city's palette without its lawn: green on a model is paint, however it lies
            kit.paint = Of("City_Paint", kit.palette.shader);
            kit.paint.CopyPropertiesFromMaterial(kit.palette);
            kit.paint.SetFloat("_Grass", 0f);
            kit.paint.SetShaderPassEnabled("MOTIONVECTORS", false);
            kit.lamp = CoatBaker.Coat(true);

            const string clear = "Assets/_Game/TrackGen/Biomes/GulfNight/Materials/GV_GlassClear.mat";
            var from = AssetDatabase.LoadAssetAtPath<Material>(clear);
            kit.pane = Of("City_Pane", from.shader);
            kit.pane.CopyPropertiesFromMaterial(from);
            var tint = new Color(0.55f, 0.74f, 0.8f, 0.24f);
            kit.pane.SetColor("_BaseColor", tint);
            kit.pane.SetColor("_Color", tint);
            // a shelter's panes are single faces, seen from both sides
            kit.pane.SetFloat("_Cull", 0f);
            foreach (string pass in new[] { "MOTIONVECTORS", "DepthOnly", "SHADOWCASTER" }) kit.pane.SetShaderPassEnabled(pass, false);

            // sun-bleached limestone: the drift pass's boulders are far darker than this shore
            const string maps = "Assets/_Game/Art/MapPaint/Resources/MapPaint/MapPaint_Stone";
            kit.rock = Of("City_Rock", Shader.Find("CarParty/Map Painted"));
            kit.rock.SetColor("_BaseColor", new Color32(150, 143, 130, 255));
            kit.rock.SetTexture("_DetailMap", AssetDatabase.LoadAssetAtPath<Texture2D>(maps + ".png"));
            kit.rock.SetTexture("_DetailNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(maps + "_N.png"));
            kit.rock.SetFloat("_DetailTile", 3f);
            kit.rock.SetFloat("_DetailStrength", 0.35f);
            kit.rock.SetFloat("_Smoothness", 0.12f);
            kit.rock.SetFloat("_Mottle", 0.1f);
            kit.rock.enableInstancing = true;
            kit.rock.SetShaderPassEnabled("MOTIONVECTORS", false);

            kit.site = Dug("City_Site", "826850", "584636", "96795F", "8F8778", 0.9f, 0.9f);
            kit.sand = Dug("City_Sand", "CBB189", "B0956C", "CBB189", "CBB189", 0f, 0f);
            // a fountain's pale stone, and its water
            kit.marble = Of("City_Marble", kit.rock.shader);
            kit.marble.CopyPropertiesFromMaterial(kit.rock);
            kit.marble.SetColor("_BaseColor", new Color32(192, 180, 157, 255));
            kit.marble.SetFloat("_DetailTile", 2.2f);
            kit.marble.SetFloat("_DetailStrength", 0.22f);
            kit.marble.SetFloat("_Smoothness", 0.3f);
            kit.marble.SetFloat("_Mottle", 0.06f);
            kit.marble.SetShaderPassEnabled("MOTIONVECTORS", false);
            kit.fountain = Of("City_Fountain", Shader.Find("CarParty/City Fountain"));
            foreach (var m in new[] { kit.paint, kit.pane, kit.rock, kit.marble, kit.fountain }) EditorUtility.SetDirty(m);
            EditorUtility.SetDirty(kit);
        }

        /// <summary>One colour with one of the maps' painted details (Art/MapPaint) on it.</summary>
        static Material Surface(CityKit kit, string name, Color32 colour, string map, float tile, float strength, float far)
        {
            const string maps = "Assets/_Game/Art/MapPaint/Resources/MapPaint/MapPaint_";
            var m = Of(name, kit.rock.shader);
            m.CopyPropertiesFromMaterial(kit.rock);
            m.SetColor("_BaseColor", colour);
            m.SetTexture("_DetailMap", AssetDatabase.LoadAssetAtPath<Texture2D>(maps + map + ".png"));
            m.SetTexture("_DetailNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(maps + map + "_N.png"));
            m.SetFloat("_DetailTile", tile);
            m.SetFloat("_DetailStrength", strength);
            m.SetFloat("_DetailFar", far);
            m.SetShaderPassEnabled("MOTIONVECTORS", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The park's earth as solid ground of its own: no crumbling edge, other colours.</summary>
        static Material Dug(string name, string earth, string dark, string packed, string stone, float stones, float ruts)
        {
            var from = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/City_Earth.mat");
            var m = Of(name, from.shader);
            m.CopyPropertiesFromMaterial(from);
            foreach (var (property, hex) in new[] { ("_Earth", earth), ("_EarthDark", dark), ("_Packed", packed), ("_RockColor", stone), ("_DirtColor", dark) })
                if (ColorUtility.TryParseHtmlString("#" + hex, out var c)) m.SetColor(property, c);
            foreach (var (property, value) in new[] { ("_Stones", stones), ("_Ruts", ruts), ("_Seam", 0f), ("_Shoulder", 0f), ("_EdgeReach", 0f), ("_SrcBlend", 1f), ("_DstBlend", 0f), ("_ZWrite", 1f) }) m.SetFloat(property, value);
            m.SetOverrideTag("RenderType", "Opaque");
            m.renderQueue = 2000;
            foreach (string pass in new[] { "DepthOnly", "DepthNormals" }) m.SetShaderPassEnabled(pass, true);
            m.SetShaderPassEnabled("MOTIONVECTORS", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Of(string name, Shader shader)
        {
            string path = $"{Folder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(shader) { name = name }, path);
            m.shader = shader;
            return m;
        }
    }
}

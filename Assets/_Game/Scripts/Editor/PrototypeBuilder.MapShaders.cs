using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Materials of the modelled maps' own shaders (Assets/_Game/Shaders/Map*.shader), each made once and kept as an asset in Art/Arenas, so the shaders go into the build
    /// with the scenes that use them: water (<c>CarParty/Map Water</c>), falls (<c>Map Waterfall</c>), lit things (<c>Map Glow</c>), wet paint (<c>Map Wet Paint</c>),
    /// ice (<c>Map Ice</c>), a fire's flames (<c>Map Flame</c>) and the ground (<c>Map Ground</c>). The maps' builders set what differs from the shaders' defaults.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>The material asset Art/Arenas/<paramref name="file"/>.mat with this shader; one left from another shader is made anew, so it carries nothing over</summary>
        static Material MapShaderMaterial(string file, string shaderName)
        {
            string path = $"{Root}/Art/Arenas/{file}.mat";
            var shader = Shader.Find(shaderName);
            if (!shader)
            {
                Debug.LogError($"[CarParty] shader {shaderName} is missing: {file} falls back to URP Lit");
                shader = Shader.Find("Universal Render Pipeline/Lit");
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m && m.shader != shader)
            {
                AssetDatabase.DeleteAsset(path);
                m = null;
            }
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Water of a map: the shared ripple and foam maps; <paramref name="flow"/>: the sheet's second UV set is a stream's (CtfLandKit.py water_data)</summary>
        static Material MapWaterMaterial(string file, bool flow)
        {
            var m = MapShaderMaterial(file, "CarParty/Map Water");
            m.SetTexture("_RippleNormal", FootballTex("Water_N", normal: true));
            m.SetTexture("_FoamNoise", FootballTex("Water_Foam", linear: true));
            m.SetFloat("_Flow", flow ? 1f : 0f);
            CoreUtils.SetKeyword(m, "_FLOW", flow);
            return m;
        }

        /// <summary>
        /// A waterfall's material, its place read off the model: the steep faces are the sheet (their heights the lip and the foot, the way they face the way out of the wall,
        /// their spread its width), the level faces at the foot the pool.
        /// </summary>
        static Material MapFallsMaterial(string file, Renderer falls)
        {
            var m = MapShaderMaterial(file, "CarParty/Map Waterfall");
            m.SetTexture("_FoamNoise", FootballTex("Water_Foam", linear: true));
            var filter = falls ? falls.GetComponent<MeshFilter>() : null;
            if (!filter || !filter.sharedMesh) return m;
            var to = falls.transform.localToWorldMatrix;
            var points = filter.sharedMesh.vertices.Select(v => to.MultiplyPoint3x4(v)).ToArray();
            var normals = filter.sharedMesh.normals.Select(n => to.MultiplyVector(n).normalized).ToArray();
            var sheet = new List<Vector3>();
            Vector3 outward = Vector3.zero;
            for (int i = 0; i < points.Length && i < normals.Length; i++)
            {
                if (Mathf.Abs(normals[i].y) > 0.7f) continue;
                sheet.Add(points[i]);
                outward += new Vector3(normals[i].x, 0f, normals[i].z);
            }
            if (sheet.Count == 0 || outward.sqrMagnitude < 1e-6f) return m;
            outward.Normalize();
            var sideways = Vector3.Cross(Vector3.up, outward);
            float top = sheet.Max(p => p.y), bottom = sheet.Min(p => p.y);
            var foot = sheet.Where(p => p.y < bottom + 0.15f * (top - bottom)).ToArray();
            Vector3 centre = foot.Aggregate(Vector3.zero, (sum, p) => sum + p) / foot.Length;
            float half = sheet.Max(p => Mathf.Abs(Vector3.Dot(p - centre, sideways)));
            float pool = half * 1.5f;
            for (int i = 0; i < points.Length && i < normals.Length; i++)
                if (normals[i].y > 0.7f && points[i].y < bottom + 0.25f * (top - bottom))
                    pool = Mathf.Max(pool, Vector3.ProjectOnPlane(points[i] - centre, Vector3.up).magnitude);
            m.SetFloat("_TopY", top);
            m.SetFloat("_BottomY", bottom);
            m.SetVector("_Centre", new Vector4(centre.x, centre.z, 0f, 0f));
            m.SetVector("_Out", new Vector4(outward.x, outward.z, 0f, 0f));
            m.SetFloat("_HalfWidth", half);
            m.SetFloat("_PoolRadius", pool);
            return m;
        }

        /// <summary>Lit windows, lamps and embers: the palette's colour with its own light (a plain <paramref name="colour"/> without the palette: a lamp's bulb)</summary>
        static Material MapGlowMaterial(string file, float glow, float flicker = 0f, Color? colour = null)
        {
            var m = MapShaderMaterial(file, "CarParty/Map Glow");
            m.SetTexture("_BaseMap", colour.HasValue ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", colour ?? Color.white);
            m.SetFloat("_Glow", glow);
            m.SetFloat("_Flicker", flicker);
            return m;
        }

        /// <summary>Wet paint in the palette's colours</summary>
        static Material MapPaintMaterial(string file)
        {
            var m = MapShaderMaterial(file, "CarParty/Map Wet Paint");
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", Color.white);
            return m;
        }

        /// <summary>Ice in the palette's colours under a tint</summary>
        static Material MapIceMaterial(string file, Color tint)
        {
            var m = MapShaderMaterial(file, "CarParty/Map Ice");
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", tint);
            return m;
        }

        const string MapFloorMaterialName = "PaintFactory_Floor";

        /// <summary>The paint arenas' floor sheets (each its own picture on CarParty/Surface Triplanar): the library's surface laid over the picture as its detail</summary>
        static readonly Dictionary<string, string> MapFloorSurfaces = new()
        {
            [MapFloorMaterialName] = "Concrete",
            ["PaintTulip_Floor"] = "Grass",
            ["PaintGraffiti_Floor"] = "Concrete",
        };

        // the library's maps on a map's material, and the surfaces it names by their places in the library as it is now
        static bool MapSurfaces(Material m)
        {
            var library = CarParty.Fx.SurfaceLibrary.Instance;
            if (!library) return false;
            library.Bind(m);
            var names = library.SurfaceNames.ToList();
            if (m.shader.name == "CarParty/Map Ground")
            {
                m.SetFloat("_SandSurface", names.IndexOf("Sand"));
                m.SetFloat("_RockSurface", names.IndexOf("RockCliff"));
                m.SetFloat("_TurfSurface", names.IndexOf("Grass"));
            }
            else
            {
                int surface = MapFloorSurfaces.TryGetValue(m.name, out string named) ? names.IndexOf(named) : -1;
                m.SetFloat("_SurfaceIndex", surface >= 0 ? surface : names.IndexOf("Concrete"));
            }
            EditorUtility.SetDirty(m);
            return true;
        }

        /// <summary>After the surface library is built anew (SurfaceSetup.Build): a surface added to it moves the others' places, so the maps' materials get theirs again</summary>
        public static void RebindMapSurfaces()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Root + "/Art/Arenas" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m && (m.shader.name == "CarParty/Map Ground" || MapFloorSurfaces.ContainsKey(m.name))) MapSurfaces(m);
            }
        }

        // what a palette cell is on a map's ground (CarParty/Map Ground, the alpha of its _GroundCells)
        const int GroundSand = 1, GroundRock = 2, GroundMown = 3, GroundRough = 4, GroundGreen = 5;

        /// <summary>
        /// A map's ground: the palette's cells named in <paramref name="grounds"/> (hex colours, space separated) drawn as sand, rock or turf, each set in one colour
        /// (null: every cell in its own), whatever surface the cells' colours stand for elsewhere. The cells not named are of <paramref name="otherKind"/>, each in its
        /// own colour (0: the palette's own surfaces, as on CityPalette).
        /// </summary>
        static Material MapGroundMaterial(string file, int otherKind, params (string hexes, int kind, string colour)[] grounds)
        {
            var m = MapShaderMaterial(file, "CarParty/Map Ground");
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_NormalStrength", 1f);
            if (!MapSurfaces(m)) Debug.LogError($"[CarParty] no surface library: {file} is drawn without its surfaces");

            var byHex = new Dictionary<string, (int kind, Color32? colour)>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var (hexes, kind, colour) in grounds)
            {
                Color32? drawn = null;
                if (colour != null && ColorUtility.TryParseHtmlString("#" + colour, out var parsed)) drawn = parsed;
                foreach (string hex in hexes.Split(' ', System.StringSplitOptions.RemoveEmptyEntries)) byHex[hex] = (kind, drawn);
            }
            const int cells = 16;
            var palette = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            palette.LoadImage(System.IO.File.ReadAllBytes(CityPalettePath));
            var table = new Texture2D(cells, cells, TextureFormat.RGBA32, false, false)
                { name = file + "_Cells", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            int size = palette.width / cells;
            var found = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            for (int cy = 0; cy < cells; cy++)
                for (int cx = 0; cx < cells; cx++)
                {
                    Color32 own = palette.GetPixel(cx * size + size / 2, cy * size + size / 2);
                    string hex = ColorUtility.ToHtmlStringRGB(own);
                    var (kind, drawn) = byHex.TryGetValue(hex, out var named) ? named : (otherKind, (Color32?)null);
                    if (byHex.ContainsKey(hex)) found.Add(hex);
                    Color32 c = drawn ?? own;
                    table.SetPixel(cx, cy, new Color32(c.r, c.g, c.b, (byte)kind));
                }
            table.Apply(false, false);
            Object.DestroyImmediate(palette);
            foreach (string hex in byHex.Keys.Where(h => !found.Contains(h))) Debug.LogWarning($"[CarParty] {file}: {hex} is not a palette cell");

            string path = $"{Root}/Art/Arenas/{file}_Cells.asset";
            var kept = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (kept)
            {
                EditorUtility.CopySerialized(table, kept);
                Object.DestroyImmediate(table);
                EditorUtility.SetDirty(kept);
            }
            else
            {
                AssetDatabase.CreateAsset(table, path);
                kept = table;
            }
            m.SetTexture("_GroundCells", kept);
            return m;
        }

        /// <summary>A fire's flames: a tall card and two lesser ones about it, each turning to the camera about its foot (the shader does that)</summary>
        static void MapFlames(Transform parent, string name, Vector3 foot, float width, float height)
        {
            var material = MapShaderMaterial("MapFlame", "CarParty/Map Flame");
            var card = MapFlameCard();
            var fire = new GameObject(name).transform;
            fire.SetParent(parent, false);
            fire.position = foot;
            foreach (var (at, size) in new[] { (Vector3.zero, 1f), (new Vector3(0.24f, 0f, 0.13f), 0.7f), (new Vector3(-0.2f, 0f, -0.19f), 0.62f) })
            {
                var go = new GameObject("Flame");
                go.transform.SetParent(fire, false);
                go.transform.localPosition = at * width;
                go.transform.localScale = new Vector3(width * size, height * size, width * size);
                go.AddComponent<MeshFilter>().sharedMesh = card;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        // a unit card standing on its foot: x across (-0.5..0.5), y up (0..1); its bounds a box, for the card turns about its foot
        static Mesh MapFlameCard()
        {
            const string path = Root + "/Art/Arenas/MapFlameCard.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh) return mesh;
            mesh = new Mesh { name = "MapFlameCard" };
            mesh.vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 1f, 0f), new Vector3(0.5f, 1f, 0f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.normals = Enumerable.Repeat(Vector3.back, 4).ToArray();
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(1.6f, 1f, 1.6f));
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}

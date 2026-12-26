using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The older cars came with some forty plain materials, each a draw of its own in every part that has it. On import the plain ones of a
    /// part become one: a small texture holds a column for each (its colour; in the alpha of the four rows its smoothness, metal, chrome and
    /// kind) and the corners point at their column. CarParty/Car Trim reads it back exactly. Paint, glass, lamps and wheels keep their own.
    /// </summary>
    static class CarTrimPalette
    {
        public const string Name = "Trim_Palette";
        const int Width = 64, Rows = 4;

        public static bool Is(Material m) => m && m.name.StartsWith(Name);

        public static void Merge(GameObject root, AssetImportContext context)
        {
            var parts = root.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => !OnWheelOrLamp(r.transform, root.transform) && r.TryGetComponent(out MeshFilter f) && f.sharedMesh).ToList();
            // a car with an atlas has done this already
            if (parts.Any(r => r.sharedMaterials.Any(m => m && m.name.StartsWith("Trim_Atlas")))) return;
            var plain = parts.SelectMany(r => r.sharedMaterials).Where(Plain).Distinct().OrderBy(m => m.name, System.StringComparer.Ordinal).ToList();
            if (plain.Count < 2 || plain.Count > Width) return;

            var picture = new Texture2D(Width, Rows, TextureFormat.RGBA32, false) { name = Name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0 };
            var pixels = new Color[Width * Rows];
            for (int i = 0; i < plain.Count; i++)
            {
                var m = plain[i];
                var (chrome, kind) = CarVisuals.SurfaceOf(m.name);
                // a dark hollow takes no sheen from the sky
                if (m.name.StartsWith("LampBlack") || m.name.StartsWith("LampCavity")) kind = 3f;
                var values = new[] { m.GetFloat("_Smoothness"), m.GetFloat("_Metallic"), chrome, kind / 3f };
                for (int row = 0; row < Rows; row++)
                {
                    var c = m.GetColor("_BaseColor");
                    c.a = values[row];
                    pixels[row * Width + i] = c;
                }
            }
            picture.SetPixels(pixels);
            picture.Apply(false, false);
            var palette = new Material(plain[0]) { name = Name };
            palette.SetColor("_BaseColor", Color.white);
            palette.SetTexture("_BaseMap", picture);
            palette.SetFloat("_Metallic", 0f);
            palette.SetFloat("_Smoothness", 0.38f);
            context.AddObjectToAsset(Name + "_Picture", picture);
            context.AddObjectToAsset(Name, palette);

            var done = new HashSet<Mesh>();
            foreach (var r in parts)
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var materials = r.sharedMaterials;
                if (materials.Length != mesh.subMeshCount || !materials.Any(Plain) || !done.Add(mesh)) continue;
                r.sharedMaterials = Join(mesh, materials, plain, palette);
            }
        }

        static bool OnWheelOrLamp(Transform t, Transform root)
        {
            for (; t && t != root; t = t.parent)
                if (t.name.StartsWith("wheel") || t.name == "LampRig") return true;
            return false;
        }

        static bool Plain(Material m)
        {
            if (!m || m.shader.name != "Universal Render Pipeline/Lit") return false;
            string n = m.name;
            return !n.StartsWith("CarPaint") && !n.StartsWith("Glass") && !n.Contains("Lens") && (!n.Contains("Lamp") || Housing(n)) && !n.StartsWith("Tire") && !n.StartsWith("Rim")
                   && !m.GetTexture("_BaseMap") && m.GetFloat("_Surface") < 0.5f && Mathf.Approximately(m.GetFloat("_Cull"), 2f)
                   && !m.IsKeywordEnabled("_EMISSION") && !m.IsKeywordEnabled("_NORMALMAP") && !m.IsKeywordEnabled("_METALLICSPECGLOSSMAP") && !m.IsKeywordEnabled("_ALPHATEST_ON");
        }

        // the unlit insides of a lamp: the lenses keep their own (BoostTrails looks for the red ones)
        static bool Housing(string n) => n.StartsWith("LampBlack") || n.StartsWith("LampCavity") || n.StartsWith("LampBezel") || n.StartsWith("LampSilver") || n.StartsWith("LampGuide");

        static Material[] Join(Mesh mesh, Material[] materials, List<Material> plain, Material palette)
        {
            var (vertices, normals, tangents, uv) = (mesh.vertices, mesh.normals, mesh.tangents, mesh.uv);
            var colours = mesh.colors32;
            var lists = new List<List<int>>();
            var worn = new List<Material>();
            var (outV, outN, outT, outUv, outC) = (new List<Vector3>(), new List<Vector3>(), new List<Vector4>(), new List<Vector2>(), new List<Color32>());
            var place = new Dictionary<(Vector3 at, Vector3 normal, Vector2 uv, int own), int>();
            int joined = -1;
            for (int s = 0; s < materials.Length; s++)
            {
                bool merges = Plain(materials[s]);
                if (!merges || joined < 0)
                {
                    if (merges) joined = lists.Count;
                    lists.Add(new List<int>());
                    worn.Add(merges ? palette : materials[s]);
                }
                var into = lists[merges ? joined : lists.Count - 1];
                var cell = merges ? new Vector2((plain.IndexOf(materials[s]) + 0.5f) / Width, 0.5f / Rows) : default;
                foreach (int i in mesh.GetTriangles(s))
                {
                    var at = merges ? cell : uv.Length > 0 ? uv[i] : default;
                    // the corners of what keeps its material stay as they are; a plain one's need not differ by the texture place they had
                    var key = (vertices[i], normals[i], at, merges ? -1 : i);
                    if (!place.TryGetValue(key, out int index))
                    {
                        place[key] = index = outV.Count;
                        outV.Add(vertices[i]);
                        outN.Add(normals[i]);
                        if (tangents.Length > 0) outT.Add(tangents[i]);
                        if (colours.Length > 0) outC.Add(colours[i]);
                        outUv.Add(at);
                    }
                    into.Add(index);
                }
            }
            var bounds = mesh.bounds;
            mesh.Clear();
            mesh.indexFormat = outV.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(outV);
            mesh.SetNormals(outN);
            if (outT.Count > 0) mesh.SetTangents(outT);
            if (outC.Count > 0) mesh.SetColors(outC);
            mesh.SetUVs(0, outUv);
            mesh.subMeshCount = lists.Count;
            for (int s = 0; s < lists.Count; s++) mesh.SetTriangles(lists[s], s, false);
            mesh.bounds = bounds;
            return worn.ToArray();
        }

        /// <summary>The colour and shine a corner of a joined part stands for.</summary>
        public static (Color colour, float smoothness) Look(Material palette, Vector2 uv)
        {
            var picture = (Texture2D)palette.GetTexture("_BaseMap");
            var c = picture.GetPixel(Mathf.Clamp((int)(uv.x * Width), 0, Width - 1), 0);
            return (new Color(c.r, c.g, c.b), c.a);
        }

        /// <summary>What nobody can miss the shadow of: it lies inside the shadow of the body round it, or is a lamp's glow.</summary>
        public static bool ShadowUnseen(Transform part) =>
            part.parent && part.parent.name == "LampRig" || part.name.StartsWith("caliper") || part.name.StartsWith("body_engine")
            || part.name.StartsWith("body_") && part.name.Contains("glass") && (part.name.Contains("lamp") || part.name.Contains("tail"));
    }
}

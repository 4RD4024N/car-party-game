using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CarParty.TrackGen.EditorTools
{
    /// <summary>
    /// A scatter plant as the terrain draws it best: the model near, then a picture of it on two crossed cards (four triangles,
    /// one material), then nothing. Rocks keep their mesh but drop their shadow. Made per theme, so the shared models stay as
    /// they are on the maps that place them by hand.
    /// </summary>
    public static class TreeLook
    {
        enum Kind { Tree, Plant, Rock }

        // where each level ends (m) at the default Detail (lodBias 2, 60 degree view): the model, its picture, then gone;
        // a plant or rock is seen further the taller it stands (a 5 m cactus marks the desert, a tuft is a speck by 90 m)
        static (float near, float far) Reach(Kind kind, float tall) => kind switch
        {
            Kind.Tree => (70f, 900f),
            Kind.Plant => (Mathf.Clamp(tall * 8f, 15f, 40f), Mathf.Clamp(tall * 50f, 90f, 300f)),
            _ => (45f, Mathf.Clamp(tall * 60f, 120f, 250f)),
        };
        const float TreeTall = 6f, ShadowTall = 3f;
        const int Tile = 256, Supersample = 2;
        const int CaptureLayer = 31;

        /// <summary>Every rule's plant in <paramref name="folder"/> as its terrain tree; a rule already pointing at one is left.</summary>
        /// <param name="turning">Trees on one card that turns to the camera: crossed ones double a thin or leaning trunk. Low plants
        /// stay crossed, or a field of them would all show one face.</param>
        public static int Apply(TrackBiome biome, string folder, bool turning = false)
        {
            if (!biome || biome.scatter == null) return 0;
            int made = 0;
            var done = new Dictionary<GameObject, GameObject>();
            foreach (var rule in biome.scatter)
            {
                if (rule == null || !rule.prefab || AssetDatabase.GetAssetPath(rule.prefab).StartsWith(folder)) continue;
                if (!done.TryGetValue(rule.prefab, out var tree))
                {
                    tree = Make(rule.prefab, folder, rule.scale, turning);
                    done[rule.prefab] = tree;
                    made++;
                }
                if (tree) rule.prefab = tree;
            }
            EditorUtility.SetDirty(biome);
            return made;
        }

        static GameObject Make(GameObject source, string folder, Vector2 scale, bool turning)
        {
            Directory.CreateDirectory(folder);
            float height = ScatterPlanner.Footprint.Of(source).height;
            float tall = height * Mathf.Max(scale.x, scale.y), mid = 0.5f * (scale.x + scale.y);
            string lower = source.name.ToLowerInvariant();
            var kind = lower.Contains("rock") || lower.Contains("boulder") ? Kind.Rock : tall >= TreeTall ? Kind.Tree : Kind.Plant;

            var root = new GameObject($"{source.name}_Tree");
            try
            {
                var near = Object.Instantiate(source, root.transform, false);
                near.name = "Near";
                foreach (var group in near.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(group);
                var nearRenderers = near.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled).ToArray();
                if (nearRenderers.Length == 0) return null;
                // a low plant's shadow is lost in the grass; trees, rocks and a tall cactus keep theirs near
                bool shadow = kind != Kind.Plant || tall >= ShadowTall;
                foreach (var r in nearRenderers) r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;

                Renderer[] farRenderers;
                if (kind == Kind.Rock)
                {
                    var far = Object.Instantiate(near, root.transform, false);
                    far.name = "Far";
                    foreach (var c in far.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    farRenderers = far.GetComponentsInChildren<MeshRenderer>(true);
                    foreach (var r in farRenderers) r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else farRenderers = new Renderer[] { Picture(root.transform, nearRenderers, folder, source.name, kind == Kind.Tree,
                    turning && kind == Kind.Tree) };

                var lod = root.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.5f, nearRenderers), new LOD(0.1f, farRenderers) });
                lod.RecalculateBounds();
                // the group's size grows with each instance's scale on the terrain: thresholds for the middle one
                var (nearM, farM) = Reach(kind, tall);
                var levels = lod.GetLODs();
                levels[0].screenRelativeTransitionHeight = FarLook.At(lod.size * mid, nearM);
                levels[1].screenRelativeTransitionHeight = Mathf.Min(levels[0].screenRelativeTransitionHeight * 0.9f, FarLook.At(lod.size * mid, farM));
                lod.SetLODs(levels);
                // terrain trees are out of Fx.LodFade's reach: the prefab itself asks to dither between its levels
                lod.fadeMode = LODFadeMode.CrossFade;
                lod.animateCrossFading = true;

                string path = $"{folder}/{root.name}.prefab";
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>The model's colours from the front and the side on two crossed cards, lit by the map like any leaf.</summary>
        static MeshRenderer Picture(Transform root, MeshRenderer[] renderers, string folder, string name, bool shadows, bool turning)
        {
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float side = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) * 1.02f;
            var centre = bounds.center;

            var texture = Capture(renderers, centre, side);
            string texturePath = $"{folder}/{name}_Picture.png";
            File.WriteAllBytes(texturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.mipMapsPreserveCoverage = true;
            importer.alphaTestReferenceValue = 0.5f;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = Tile * 2;
            // small already: a lower texture setting would only thicken trunks and eat the leaves' tips
            importer.ignoreMipmapLimit = true;
            importer.SaveAndReimport();

            string materialPath = $"{folder}/{name}_Picture.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.shader = Shader.Find(turning ? "CarParty/Map Tree Card" : "Universal Render Pipeline/Lit");
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            // a turning card has one face to the light where a crown has many
            material.SetColor("_BaseColor", turning ? new Color(1.16f, 1.12f, 1.05f) : Color.white);
            if (!turning)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.5f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetFloat("_Cull", 0f);
                material.SetFloat("_Smoothness", 0f);
                material.SetFloat("_Metallic", 0f);
                material.SetFloat("_SpecularHighlights", 0f);
                material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                material.SetFloat("_EnvironmentReflections", 0f);
                material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);

            // two cards through the middle, along x and along z; the normals point up so both faces light like a crown
            float h = side * 0.5f;
            var c = centre - root.position;
            var mesh = new Mesh
            {
                name = $"{name}_Picture",
                vertices = new[]
                {
                    c + new Vector3(-h, -h, 0f), c + new Vector3(h, -h, 0f), c + new Vector3(h, h, 0f), c + new Vector3(-h, h, 0f),
                    c + new Vector3(0f, -h, h), c + new Vector3(0f, -h, -h), c + new Vector3(0f, h, -h), c + new Vector3(0f, h, h),
                },
                uv = new[]
                {
                    new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 1f),
                    new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                },
                normals = Enumerable.Repeat(Vector3.up, 8).ToArray(),
                triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 },
            };
            if (turning)
            {
                // the shader turns it about the foot: only how far across and how high count
                mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                float reach = h + Mathf.Max(Mathf.Abs(c.x), Mathf.Abs(c.z));
                mesh.bounds = new Bounds(new Vector3(0f, c.y, 0f), new Vector3(reach * 2f, side, reach * 2f));
            }
            else mesh.RecalculateBounds();
            string meshPath = $"{folder}/{name}_Picture.asset";
            var oldMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (oldMesh)
            {
                oldMesh.Clear();
                EditorUtility.CopySerialized(mesh, oldMesh);
                Object.DestroyImmediate(mesh);
                mesh = oldMesh;
            }
            else AssetDatabase.CreateAsset(mesh, meshPath);

            var go = new GameObject("Far");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return renderer;
        }

        /// <summary>Front (looking along +z) and side (along +x) side by side; alpha from a black and a white backdrop.</summary>
        static Texture2D Capture(MeshRenderer[] renderers, Vector3 centre, float side)
        {
            // the colours themselves: an even white ambient, no lamp, no fog
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l.enabled).ToList();
            var ambientMode = RenderSettings.ambientMode;
            var ambientLight = RenderSettings.ambientLight;
            var ambientProbe = RenderSettings.ambientProbe;
            bool fog = RenderSettings.fog;
            var layers = renderers.Select(r => r.gameObject.layer).ToArray();
            var go = new GameObject("TreeLookCamera") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(Tile * Supersample, Tile * Supersample, 24, RenderTextureFormat.ARGB32);
            var result = new Texture2D(Tile * 2, Tile, TextureFormat.RGBA32, false);
            try
            {
                foreach (var l in lights) l.enabled = false;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Color.white;
                var probe = new SphericalHarmonicsL2();
                probe.AddAmbientLight(Color.white);
                RenderSettings.ambientProbe = probe;
                RenderSettings.fog = false;
                foreach (var r in renderers) r.gameObject.layer = CaptureLayer;

                var cam = go.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = side * 0.5f;
                cam.aspect = 1f;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = side * 4f;
                cam.cullingMask = 1 << CaptureLayer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.allowHDR = false;
                cam.allowMSAA = false;
                cam.targetTexture = rt;
                var data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = false;
                data.renderShadows = false;
                data.antialiasing = AntialiasingMode.None;

                var views = new[] { Vector3.forward, Vector3.right };
                for (int v = 0; v < views.Length; v++)
                {
                    go.transform.position = centre - views[v] * side * 2f;
                    go.transform.rotation = Quaternion.LookRotation(views[v], Vector3.up);
                    var black = Grab(cam, rt, Color.black);
                    var white = Grab(cam, rt, Color.white);
                    for (int y = 0; y < Tile; y++)
                    for (int x = 0; x < Tile; x++)
                    {
                        // a box of the supersampled pixels
                        Color sum = Color.clear;
                        float alphaSum = 0f;
                        for (int sy = 0; sy < Supersample; sy++)
                        for (int sx = 0; sx < Supersample; sx++)
                        {
                            int i = (y * Supersample + sy) * Tile * Supersample + x * Supersample + sx;
                            Color b = black[i], w = white[i];
                            float a = Mathf.Clamp01(1f - ((w.r - b.r) + (w.g - b.g) + (w.b - b.b)) / 3f);
                            sum += b; // the colour over black is colour × alpha
                            alphaSum += a;
                        }
                        float alpha = alphaSum / (Supersample * Supersample);
                        var colour = alpha > 0.001f ? sum / (Supersample * Supersample) / alpha : Color.black;
                        colour.a = alpha;
                        result.SetPixel(v * Tile + x, y, colour);
                    }
                }
                Bleed(result);
                result.Apply();
                return result;
            }
            finally
            {
                for (int i = 0; i < renderers.Length; i++) renderers[i].gameObject.layer = layers[i];
                foreach (var l in lights) if (l) l.enabled = true;
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientLight = ambientLight;
                RenderSettings.ambientProbe = ambientProbe;
                RenderSettings.fog = fog;
                Object.DestroyImmediate(go);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        static Color[] Grab(Camera cam, RenderTexture rt, Color backdrop)
        {
            cam.backgroundColor = backdrop;
            cam.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var read = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = previous;
            var pixels = read.GetPixels();
            Object.DestroyImmediate(read);
            return pixels;
        }

        // the empty pixels take their neighbours' colour, so the mipmaps do not darken the edges
        static void Bleed(Texture2D texture)
        {
            var pixels = texture.GetPixels();
            int w = texture.width, h = texture.height;
            for (int pass = 0; pass < 8; pass++)
            {
                var next = (Color[])pixels.Clone();
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (pixels[i].a > 0.001f || pixels[i].r + pixels[i].g + pixels[i].b > 0f) continue;
                    Color sum = Color.clear;
                    int n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        var p = pixels[ny * w + nx];
                        if (p.a <= 0.001f && p.r + p.g + p.b <= 0f) continue;
                        sum += p;
                        n++;
                    }
                    if (n == 0) continue;
                    var c = sum / n;
                    c.a = 0f;
                    next[i] = c;
                }
                pixels = next;
            }
            texture.SetPixels(pixels);
        }
    }
}

using System.IO;
using CarParty.Fx;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Makes the particle materials from the Blender-rendered textures in Art/Fx/Textures (Tools/fx/render_fx.py) and
    /// gathers them into Resources/FxLibrary, which the game's effects read (<see cref="FxLibrary"/>). Runs by itself
    /// when the library is missing or older than the code's <see cref="FxLibrary.CurrentVersion"/>; by hand from the
    /// menu, or from the command line: <c>-executeMethod CarParty.EditorTools.FxLibraryBuilder.Build</c>.
    /// </summary>
    public static class FxLibraryBuilder
    {
        const string Root = "Assets/_Game/Art/Fx";
        const string TextureFolder = Root + "/Textures";
        const string MaterialFolder = Root + "/Materials";
        const string LibraryPath = Root + "/Resources/FxLibrary.asset";

        // Additive sprites are premultiplied onto black (alpha 1): no alpha-is-transparency dilation for them.
        static bool IsAdditive(string name) => name is "T_Fire" or "T_Spark" or "T_Flare" or "T_Beam";

        [InitializeOnLoadMethod]
        static void BuildIfOutOfDate()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                var library = AssetDatabase.LoadAssetAtPath<FxLibrary>(LibraryPath);
                if (library && library.Version >= FxLibrary.CurrentVersion) return;
                if (!File.Exists(TextureFolder + "/T_SmokePuff.png")) return;
                Build();
            };
        }

        [MenuItem("Car Party/Effects/Rebuild Fx Library")]
        public static void Build()
        {
            EnsureFolder(MaterialFolder);
            EnsureFolder(Root + "/Resources");
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder }))
                ApplyImportSettings(AssetDatabase.GUIDToAssetPath(guid));

            var unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var lit = Shader.Find("Universal Render Pipeline/Particles/Lit");
            var smoke = Particle("M_FxSmoke", unlit, "T_SmokePuff", additive: false, Color.white, flipbook: true, softFar: 1.2f);
            var explosion = Particle("M_FxExplosion", unlit, "T_Explosion", additive: false, Color.white, flipbook: true, softFar: 1.5f);
            var fire = Particle("M_FxFire", unlit, "T_Fire", additive: true, new Color(3f, 3f, 3f, 1f), flipbook: true, softFar: 0.6f);
            var spark = Particle("M_FxSpark", unlit, "T_Spark", additive: true, new Color(4f, 4f, 4f, 1f), flipbook: false, softFar: 0f);
            var flare = Particle("M_FxFlare", unlit, "T_Flare", additive: true, new Color(2.6f, 2.6f, 2.6f, 1f), flipbook: false, softFar: 0.8f);
            var ring = Particle("M_FxRing", unlit, "T_Ring", additive: true, new Color(1.6f, 1.6f, 1.6f, 1f), flipbook: false, softFar: 0f);
            var tread = Particle("M_FxTread", unlit, "T_Tread", additive: false, Color.white, flipbook: false, softFar: 0f);
            var debris = Debris("M_FxDebris", lit, new Color(0.12f, 0.11f, 0.1f, 1f), 0.25f, 0.3f);
            var blob = Debris("M_FxBlob", lit, Color.white, 0.75f, 0f);
            blob.SetFloat("_Cull", (float)CullMode.Off); // confetti cards show both faces
            var beam = Particle("M_FxBeam", unlit, "T_Beam", additive: true, new Color(3f, 3f, 3f, 1f), flipbook: false, softFar: 0f);
            var sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

            var library = AssetDatabase.LoadAssetAtPath<FxLibrary>(LibraryPath);
            if (!library)
            {
                library = ScriptableObject.CreateInstance<FxLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.Set(smoke, explosion, fire, spark, flare, ring, debris, tread, cube, blob, beam, sphere);
            library.SetExtras(LoadOrCreate("M_FxShield", Shader.Find("CarParty/Fx Shield")), ConfettiMesh());
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("[CarParty] Fx library built: " + LibraryPath);
        }

        static void ApplyImportSettings(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return;
            string name = Path.GetFileNameWithoutExtension(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = !IsAdditive(name);
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            importer.wrapMode = TextureWrapMode.Clamp;
            if (name == "T_Tread")
            {
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
            }
            importer.filterMode = FilterMode.Bilinear;
            importer.anisoLevel = name == "T_Tread" ? 4 : 1;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        static readonly int SoftParams = Shader.PropertyToID("_SoftParticleFadeParams"), CameraParams = Shader.PropertyToID("_CameraFadeParams");

        /// <summary>A URP particle material: alpha blended or additive, optionally blending flipbook frames, softened
        /// where it meets the ground (<paramref name="softFar"/> metres; 0 for none) and fading right at the camera.</summary>
        static Material Particle(string name, Shader shader, string texture, bool additive, Color tint, bool flipbook, float softFar)
        {
            var material = LoadOrCreate(name, shader);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{texture}.png"));
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;

            material.SetFloat("_FlipbookBlending", flipbook ? 1f : 0f);
            Toggle(material, "_FLIPBOOKBLENDING_ON", flipbook);

            bool soft = softFar > 0f;
            material.SetFloat("_SoftParticlesEnabled", soft ? 1f : 0f);
            material.SetFloat("_SoftParticlesNearFadeDistance", 0f);
            material.SetFloat("_SoftParticlesFarFadeDistance", Mathf.Max(softFar, 0.01f));
            material.SetVector(SoftParams, new Vector4(0f, 1f / Mathf.Max(softFar, 0.01f), 0f, 0f));
            Toggle(material, "_SOFTPARTICLES_ON", soft);

            // Fading out right in front of the camera, so a big puff never fills the screen with a hard edge.
            material.SetFloat("_CameraFadingEnabled", 1f);
            material.SetFloat("_CameraNearFadeDistance", 0.4f);
            material.SetFloat("_CameraFarFadeDistance", 1.6f);
            material.SetVector(CameraParams, new Vector4(0.4f, 1f / 1.2f, 0f, 0f));
            Toggle(material, "_FADING_ON", true);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Debris(string name, Shader shader, Color color, float smoothness, float metallic)
        {
            var material = LoadOrCreate(name, shader);
            material.SetTexture("_BaseMap", Texture2D.whiteTexture);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Surface", 0f);
            material.SetFloat("_ZWrite", 1f);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Geometry;
            EditorUtility.SetDirty(material);
            return material;
        }

        const string ConfettiMeshPath = Root + "/Materials/FxConfetti.asset";

        /// <summary>A confetti scrap: a card 1 × 0.55, faintly bent, its faces each way.</summary>
        static Mesh ConfettiMesh()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ConfettiMeshPath);
            bool fresh = !mesh;
            if (fresh) mesh = new Mesh { name = "FxConfetti" };
            mesh.Clear();
            var vertices = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            const int segments = 4;
            for (int side = 0; side < 2; side++)
            {
                int start = vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float x = i / (float)segments - 0.5f;
                    float bend = 0.08f * Mathf.Cos(x * Mathf.PI);
                    var normal = side == 0 ? Vector3.forward : Vector3.back;
                    vertices.Add(new Vector3(x, -0.275f, bend));
                    vertices.Add(new Vector3(x, 0.275f, bend));
                    normals.Add(normal);
                    normals.Add(normal);
                }
                for (int i = 0; i < segments; i++)
                {
                    int a = start + i * 2;
                    if (side == 0) triangles.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
                    else triangles.AddRange(new[] { a, a + 2, a + 1, a + 2, a + 3, a + 1 });
                }
            }
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, ConfettiMeshPath);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Material LoadOrCreate(string name, Shader shader)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            return material;
        }

        static void Toggle(Material material, string keyword, bool on)
        {
            if (on) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
    }
}

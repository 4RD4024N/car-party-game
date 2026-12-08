using System.IO;
using CarParty.Fx;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>Builds particle materials from Art/Fx/Textures into Resources/FxLibrary; reruns when outdated or via -executeMethod ...Build.</summary>
    public static class FxLibraryBuilder
    {
        const string Root = "Assets/_Game/Art/Fx";
        const string TextureFolder = Root + "/Textures";
        const string MaterialFolder = Root + "/Materials";
        const string LibraryPath = Root + "/Resources/FxLibrary.asset";

        // additive sprites are premultiplied onto black (alpha 1), so no alpha dilation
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

        [MenuItem("Car Party/Art/Rebuild Fx Library")]
        public static void Build()
        {
            EnsureFolder(MaterialFolder);
            EnsureFolder(Root + "/Resources");
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder }))
                ApplyImportSettings(AssetDatabase.GUIDToAssetPath(guid));

            var unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var lit = Shader.Find("Universal Render Pipeline/Particles/Lit");
            var smokeShader = Shader.Find("CarParty/Fx Smoke");
            bool litSmoke = Compiles(smokeShader);
            Compiles(Shader.Find("CarParty/Oil Slick"));
            var smoke = litSmoke
                ? Smoke("M_FxSmoke", smokeShader, "T_SmokePuff", FxKind.Smoke, softFar: 1.2f, heat: 0f, tearing: 0.8f)
                : Particle("M_FxSmoke", unlit, "T_SmokePuff", additive: false, Color.white, flipbook: true, softFar: 1.2f);
            // the fireball: its flames glow, its soot is lit; the flipbook already thins it out, so it tears less
            var explosion = litSmoke
                ? Smoke("M_FxExplosion", smokeShader, "T_Explosion", FxKind.Explosion, softFar: 1.5f, heat: 2.2f, tearing: 0.45f)
                : Particle("M_FxExplosion", unlit, "T_Explosion", additive: false, Color.white, flipbook: true, softFar: 1.5f);
            var fire = Particle("M_FxFire", unlit, "T_Fire", additive: true, new Color(3f, 3f, 3f, 1f), flipbook: true, softFar: 0.6f);
            var spark = Particle("M_FxSpark", unlit, "T_Spark", additive: true, new Color(4f, 4f, 4f, 1f), flipbook: false, softFar: 0f);
            var flare = Particle("M_FxFlare", unlit, "T_Flare", additive: true, new Color(2.6f, 2.6f, 2.6f, 1f), flipbook: false, softFar: 0.8f);
            var ring = Particle("M_FxRing", unlit, "T_Ring", additive: true, new Color(1.6f, 1.6f, 1.6f, 1f), flipbook: false, softFar: 0f);
            var tread = Particle("M_FxTread", unlit, "T_Tread", additive: false, Color.white, flipbook: false, softFar: 0f);
            var debris = Debris("M_FxDebris", lit, Color.white, 0.3f, 0.35f);
            var blob = Debris("M_FxBlob", lit, Color.white, 0.75f, 0f);
            blob.SetFloat("_Cull", (float)CullMode.Off);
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
            library.SetDebrisMeshes(DebrisMeshes());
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

            // fade near the camera so big puffs don't fill the screen with a hard edge
            material.SetFloat("_CameraFadingEnabled", 1f);
            material.SetFloat("_CameraNearFadeDistance", 0.4f);
            material.SetFloat("_CameraFarFadeDistance", 1.6f);
            material.SetVector(CameraParams, new Vector4(0.4f, 1f / 1.2f, 0f, 0f));
            Toggle(material, "_FADING_ON", true);
            EditorUtility.SetDirty(material);
            return material;
        }

        // the lit smoke (CarParty/Fx Smoke): the shader's own defaults carry the look; the picture, the fades, the flame glow
        // and how much it tears with age are set
        static Material Smoke(string name, Shader shader, string texture, FxKind kind, float softFar, float heat, float tearing)
        {
            var material = LoadOrCreate(name, shader);
            material.shaderKeywords = System.Array.Empty<string>();
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{texture}.png"));
            material.SetColor("_BaseColor", Color.white);
            var tiles = FxLibrary.Tiles(kind);
            material.SetVector("_Tiles", new Vector4(tiles.x, tiles.y, 0f, 0f));
            material.SetFloat("_Heat", heat);
            material.SetFloat("_Erosion", tearing);
            material.SetFloat("_SoftDistance", softFar);
            material.SetVector("_CameraFade", new Vector4(0.4f, 1.6f, 0f, 0f));
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        // compiles the shader as the game draws it (sun shadows, clustered lamps, fog); false and its errors logged when it has any
        static bool Compiles(Shader shader)
        {
            if (!shader) return false;
            var probe = new Material(shader);
            ShaderUtil.CompilePass(probe, 0, true);
            probe.EnableKeyword("_MAIN_LIGHT_SHADOWS_CASCADE");
            probe.EnableKeyword("_ADDITIONAL_LIGHTS");
            probe.EnableKeyword("_CLUSTER_LIGHT_LOOP");
            probe.EnableKeyword("_REFLECTION_PROBE_BLENDING");
            probe.EnableKeyword("FOG_EXP2");
            ShaderUtil.CompilePass(probe, 0, true);
            Object.DestroyImmediate(probe);
            bool ok = true;
            foreach (var message in ShaderUtil.GetShaderMessages(shader))
            {
                if (message.severity != UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) continue;
                Debug.LogError($"[CarParty] {shader.name} line {message.line}: {message.message}");
                ok = false;
            }
            return ok;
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

        // wreck bits, ~1 m longest side (particle size scales it); fixed seed so builds match
        static Mesh[] DebrisMeshes()
        {
            var rng = new System.Random(7341);
            return new[]
            {
                DebrisMesh("FxDebrisChunk", rng, sides: 5, thickness: 0.7f, topScale: 0.62f, skew: 0.18f, stretch: 1.1f, bend: 0f),
                DebrisMesh("FxDebrisShard", rng, sides: 3, thickness: 0.1f, topScale: 0.92f, skew: 0.04f, stretch: 1.7f, bend: 0f),
                DebrisMesh("FxDebrisPanel", rng, sides: 4, thickness: 0.06f, topScale: 1f, skew: 0f, stretch: 1.5f, bend: 0.35f),
                DebrisMesh("FxDebrisWedge", rng, sides: 4, thickness: 0.5f, topScale: 0.28f, skew: 0.3f, stretch: 1.25f, bend: 0f),
            };
        }

        // irregular prism; saved next to the materials or updated in place
        static Mesh DebrisMesh(string name, System.Random rng, int sides, float thickness, float topScale, float skew, float stretch, float bend)
        {
            float Next() => (float)rng.NextDouble();
            var outline = new Vector2[sides];
            float start = Next() * Mathf.PI * 2f;
            for (int i = 0; i < sides; i++)
            {
                float a = start + (i + (Next() - 0.5f) * 0.55f) / sides * Mathf.PI * 2f;
                float r = 0.32f + Next() * 0.22f;
                outline[i] = new Vector2(Mathf.Cos(a) * r * stretch, Mathf.Sin(a) * r);
            }
            var shift = new Vector2((Next() - 0.5f) * skew, (Next() - 0.5f) * skew);
            var bottom = new Vector3[sides];
            var top = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                var o = outline[i];
                var t = o * topScale + shift;
                bottom[i] = new Vector3(o.x, -thickness * 0.5f + bend * o.x * o.x, o.y);
                top[i] = new Vector3(t.x, thickness * 0.5f + bend * t.x * t.x, t.y);
            }

            var vertices = new System.Collections.Generic.List<Vector3>();
            var normals = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            Vector3 centre = Vector3.zero;
            foreach (var v in bottom) centre += v;
            foreach (var v in top) centre += v;
            centre /= sides * 2;

            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                var n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-10f) return;
                if (Vector3.Dot(n, (a + b + c) / 3f - centre) < 0f)
                {
                    (b, c) = (c, b);
                    n = -n;
                }
                n.Normalize();
                int index = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                normals.Add(n);
                normals.Add(n);
                normals.Add(n);
                triangles.Add(index);
                triangles.Add(index + 1);
                triangles.Add(index + 2);
            }

            for (int i = 1; i < sides - 1; i++)
            {
                Tri(top[0], top[i], top[i + 1]);
                Tri(bottom[0], bottom[i], bottom[i + 1]);
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Tri(bottom[i], bottom[j], top[j]);
                Tri(bottom[i], top[j], top[i]);
            }

            var bounds = new Bounds(vertices[0], Vector3.zero);
            foreach (var v in vertices) bounds.Encapsulate(v);
            float longest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            for (int i = 0; i < vertices.Count; i++) vertices[i] = (vertices[i] - bounds.center) / Mathf.Max(0.001f, longest);

            string path = $"{MaterialFolder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = !mesh;
            if (fresh) mesh = new Mesh { name = name };
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, path);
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

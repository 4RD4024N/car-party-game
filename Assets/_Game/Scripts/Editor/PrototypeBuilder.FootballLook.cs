using System.IO;
using CarParty.Fx;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CarParty.EditorTools
{
    // Materials, post-processing and small life the football themes share. Textures come from
    // ArtSource/Arenas/_build/football_textures.py; a model's sheets get their material by object name.
    public static partial class PrototypeBuilder
    {
        const string FootballTexFolder = Root + "/Art/Arenas/FootballTex";
        const string FootballMatFolder = Root + "/Art/Arenas/FootballMat";
        const string UrpLit = "Universal Render Pipeline/Lit";

        static Texture2D FootballTex(string name, bool normal = false, bool linear = false, bool clamp = false, bool cutout = false, int max = 2048)
        {
            string path = $"{FootballTexFolder}/{name}.png";
            if (!File.Exists(path)) path = $"{FootballTexFolder}/{name}.jpg";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer)
            {
                Debug.LogWarning($"[CarParty] Football texture {name} is missing: run ArtSource/Arenas/_build/football_textures.py.");
                return null;
            }
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            var wrap = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (importer.textureType != type || (!normal && importer.sRGBTexture == linear) || importer.wrapMode != wrap || importer.maxTextureSize != max
                || importer.mipMapsPreserveCoverage != cutout || importer.anisoLevel != 8)
            {
                importer.textureType = type;
                if (!normal) importer.sRGBTexture = !linear;
                importer.wrapMode = wrap;
                importer.maxTextureSize = max;
                importer.mipMapsPreserveCoverage = cutout;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material FootballMat(string name, string shaderName)
        {
            EnsureFolder(FootballMatFolder);
            string path = $"{FootballMatFolder}/{name}.mat";
            var shader = Shader.Find(shaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader) m.shader = shader;
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void LitMaps(Material m, Texture2D colour, Texture2D normal, float smoothness, bool smoothnessInAlpha, float bump = 1f)
        {
            m.SetTexture("_BaseMap", colour);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_SmoothnessTextureChannel", smoothnessInAlpha ? 1f : 0f);
            CoreUtils.SetKeyword(m, "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A", smoothnessInAlpha);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", bump);
            CoreUtils.SetKeyword(m, "_NORMALMAP", normal);
        }

        static void LitEmission(Material m, Texture2D map, Color colour)
        {
            // URP keeps _EMISSION only on materials flagged as emissive
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", map);
            m.SetColor("_EmissionColor", colour);
        }

        // matte ground: no mirrored lamps or sky, the art rules' smoothness
        static void LitMatte(Material m, float smoothness = 0.3f)
        {
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }

        static void LitCutout(Material m, float cutoff)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", cutoff);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
        }

        // the whole pitch in one map (colour, markings, wear; smoothness in a second map) with a tiling close-up detail over it.
        // Its name decides the drive surface: only the grass one is called a pitch.
        // gloss: false drops the smoothness map (its puddles) for one flat smoothness
        static Material FootballPitchMaterial(string theme, string detail, float detailTile, float smoothness, float detailBump = 1f, float emission = 0f, bool gloss = true)
        {
            var m = FootballMat(theme == "Stadium" ? "FootballPitch_Stadium" : "FootballFloor_" + theme, UrpLit);
            LitMaps(m, FootballTex("Pitch_" + theme, clamp: true, max: 4096), null, smoothness, false);
            m.SetTexture("_MetallicGlossMap", gloss ? FootballTex("Pitch_" + theme + "_M", linear: true, clamp: true) : null);
            CoreUtils.SetKeyword(m, "_METALLICSPECGLOSSMAP", gloss);
            m.SetTexture("_DetailAlbedoMap", FootballTex("Detail_" + detail, linear: true));
            m.SetTexture("_DetailNormalMap", FootballTex("Detail_" + detail + "_N", normal: true));
            // the pitch maps cover 100 x 64 m (football_kit.py PITCH_UV)
            var tiling = new Vector2(100f / detailTile, 64f / detailTile);
            m.SetTextureScale("_DetailAlbedoMap", tiling);
            m.SetFloat("_DetailAlbedoMapScale", 1f);
            m.SetFloat("_DetailNormalMapScale", detailBump);
            m.EnableKeyword("_DETAIL_MULX2");
            if (emission > 0f) LitEmission(m, FootballTex("Pitch_" + theme + "_E", clamp: true), Color.white * emission);
            return m;
        }

        // tiling ground (sand, snow, basalt, lawn, paving): the model's UVs are already in tiles
        static Material FootballGroundMaterial(string name, float smoothness, float bump = 1f, float emission = 0f, Color? tint = null, string variant = "")
        {
            var m = FootballMat("FootballGround_" + name + variant, UrpLit);
            LitMaps(m, FootballTex("Ground_" + name), FootballTex("Ground_" + name + "_N", normal: true), smoothness, true, bump);
            if (tint.HasValue) m.SetColor("_BaseColor", tint.Value);
            if (emission > 0f) LitEmission(m, FootballTex("Ground_" + name + "_E"), Color.white * emission);
            return m;
        }

        static Material FootballGlassMaterial(string name, Color colour, float smoothness = 0.92f)
        {
            var m = FootballMat("FootballGlass_" + name, UrpLit);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.SetShaderPassEnabled("DepthOnly", false);
            return m;
        }

        // see-through sheet from a texture's alpha: chain link, palm fronds, pine cards
        static Material FootballCutoutMaterial(string texture, Color tint, float smoothness = 0.1f, float cutoff = 0.4f, string variant = "")
        {
            var m = FootballMat("FootballCutout_" + texture + variant, UrpLit);
            LitMaps(m, FootballTex(texture, cutout: true), null, smoothness, false);
            m.SetColor("_BaseColor", tint);
            LitCutout(m, cutoff);
            return m;
        }

        static Material FootballAdsMaterial(string name, float glow)
        {
            var m = FootballMat("FootballAds_" + name, UrpLit);
            var ads = FootballTex("Ads", clamp: true);
            LitMaps(m, ads, null, 0.35f, false);
            if (glow > 0f) LitEmission(m, ads, Color.white * glow);
            else m.DisableKeyword("_EMISSION");
            return m;
        }

        static Material FootballFacadeMaterial(string name, Color tint, float windows)
        {
            var m = FootballMat("FootballFacade_" + name, UrpLit);
            LitMaps(m, FootballTex("Facade"), null, 0.9f, true);
            m.SetColor("_BaseColor", tint);
            LitEmission(m, FootballTex("Facade_E"), Color.white * windows);
            return m;
        }

        static Material FootballSkylineMaterial(string name, Color tint)
        {
            var m = FootballMat("FootballSkyline_" + name, "Universal Render Pipeline/Unlit");
            m.SetTexture("_BaseMap", FootballTex("Skyline", cutout: true));
            m.SetColor("_BaseColor", tint);
            LitCutout(m, 0.5f);
            return m;
        }

        static Material FootballWaterMaterial(string name, Color deep, Color shallow, Color sky, float waveHeight, float glint, float foam)
        {
            var m = FootballMat("FootballWater_" + name, "CarParty/Drift Water");
            m.SetColor("_DeepColor", deep);
            m.SetColor("_ShallowColor", shallow);
            m.SetColor("_SkyZenith", sky);
            m.SetTexture("_RippleNormal", FootballTex("Water_N", normal: true));
            m.SetTexture("_FoamNoise", FootballTex("Water_Foam", linear: true));
            m.SetFloat("_WaveHeight", waveHeight);
            m.SetFloat("_Glint", glint);
            m.SetFloat("_ShoreFoam", foam);
            m.SetFloat("_WaveLength", 60f); // long swell: the sea mesh is coarse
            m.SetFloat("_RippleSize", 7f);
            m.SetFloat("_RippleStrength", 0.3f);
            m.SetFloat("_Reflection", 0.55f);
            return m;
        }

        static Material FootballLavaMaterial(string name, float tile, Vector2 flow, float glow, float heat, bool meshUvs)
        {
            var m = FootballMat("FootballLava_" + name, "CarParty/Football Lava");
            m.SetTexture("_MainTex", FootballTex("Lava", linear: true));
            m.SetFloat("_Tile", tile);
            m.SetVector("_Flow", flow);
            m.SetFloat("_Glow", glow);
            m.SetFloat("_Heat", heat);
            m.SetFloat("_UseUV", meshUvs ? 1f : 0f);
            return m;
        }

        // mountains, caldera, islands: snow / rock / low ground blended by slope and height (heights from the pitch's level)
        static Material FootballTerrainMaterial(string name, FootballPitch pitch, Color top, Color slope, Color low, Vector2 slopeRange, float lowTop, float lowBlend,
            bool lowOnFlatOnly, Color glow, float tile = 40f)
        {
            var m = FootballMat("FootballTerrain_" + name, "CarParty/Football Terrain");
            m.SetTexture("_MainTex", FootballTex("Detail_Rock", linear: true));
            m.SetFloat("_Tile", tile);
            m.SetColor("_TopColor", top);
            m.SetColor("_SlopeColor", slope);
            m.SetColor("_LowColor", low);
            m.SetVector("_Slope", slopeRange);
            m.SetVector("_Low", new Vector4(pitch.frame.position.y + lowTop, lowBlend, lowOnFlatOnly ? 1f : 0f, 0f));
            m.SetColor("_LowGlow", glow);
            return m;
        }

        static Material FootballBeamMaterial(string name, Color colour, string texture = "Beam")
        {
            var m = FootballMat("FootballBeam_" + name, "CarParty/Football Beam");
            m.SetTexture("_MainTex", FootballTex(texture, linear: true, clamp: true));
            m.SetColor("_Color", colour);
            return m;
        }

        // first matching name prefix wins; a null material keeps the palette
        static void FootballSkin(FootballPitch pitch, params (string prefix, Material material, bool shadows)[] rules)
        {
            foreach (var r in pitch.root.GetComponentsInChildren<Renderer>(true))
                foreach (var (prefix, material, shadows) in rules)
                {
                    if (!r.name.StartsWith(prefix)) continue;
                    if (material) r.sharedMaterial = material;
                    if (!shadows) NoShadow(r);
                    break;
                }
        }

        // the map's own grade on top of the game's: filmic curve, bloom for lamps and lava, a tint, darker corners
        static void FootballGrade(FootballPitch pitch, string theme, float bloom, float threshold, float exposure, float contrast, float saturation,
            Color filter, float temperature, float vignette)
        {
            EnsureFolder(FootballMatFolder);
            string path = $"{FootballMatFolder}/FootballGrade_{theme}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            T Part<T>() where T : VolumeComponent
            {
                if (profile.TryGet<T>(out var part)) return part;
                part = profile.Add<T>(true);
                part.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(part, profile);
                return part;
            }
            Part<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var glow = Part<Bloom>();
            glow.intensity.Override(bloom);
            glow.threshold.Override(threshold);
            glow.scatter.Override(0.72f);
            var colour = Part<ColorAdjustments>();
            colour.postExposure.Override(exposure);
            colour.contrast.Override(contrast);
            colour.saturation.Override(saturation);
            colour.colorFilter.Override(filter);
            Part<WhiteBalance>().temperature.Override(temperature);
            var corners = Part<Vignette>();
            corners.intensity.Override(vignette);
            corners.smoothness.Override(0.45f);
            EditorUtility.SetDirty(profile);

            var volume = new GameObject("Grade").AddComponent<Volume>();
            volume.transform.SetParent(pitch.root, false);
            volume.isGlobal = true;
            volume.priority = 20f;
            volume.sharedProfile = profile;
        }

        static void FootballReflections(FootballPitch pitch, float intensity = 1f)
        {
            var probe = new GameObject("Reflections").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(pitch.root, false);
            probe.transform.position = pitch.frame.position + Vector3.up * 6f;
            probe.mode = ReflectionProbeMode.Custom;
            probe.size = new Vector3(900f, 400f, 900f);
            probe.intensity = intensity;
            probe.gameObject.AddComponent<FootballReflection>();
        }

        // crowd blocks bounce a little out of step, flags swing on their poles
        static void FootballLife(FootballPitch pitch, float bob = 0.06f)
        {
            int k = 0;
            foreach (var t in FindAllPrefixed(pitch.root, "DECO_crowd"))
            {
                FootballMoving(t);
                t.gameObject.AddComponent<PortSway>().Configure(bob, 0f, 0f, 0.62f + 0.07f * (k % 5), k * 0.23f);
                k++;
            }
            foreach (var t in FindAllPrefixed(pitch.root, "DECO_flag_"))
            {
                FootballMoving(t);
                t.gameObject.AddComponent<DriftWave>().Configure(Vector3.up, 16f, 2.2f + 0.3f * (k % 4), k * 0.7f);
                k++;
            }
        }

        static Light FootballPointLight(Transform parent, Vector3 position, Color colour, float range, float intensity)
        {
            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(parent, true);
            light.transform.position = position;
            light.type = LightType.Point;
            light.color = colour;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }
    }
}

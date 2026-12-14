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

        // the whole pitch in one flat map (colour and markings), matte: no smoothness map, no close-up detail (docs/ART_DIRECTION.md).
        // Its name decides the drive surface: only the grass one is called a pitch.
        static Material FootballPitchMaterial(string theme, float smoothness = 0.3f, float emission = 0f)
        {
            var m = FootballMat(theme == "Stadium" ? "FootballPitch_Stadium" : "FootballFloor_" + theme, UrpLit);
            LitMaps(m, FootballTex("Pitch_" + theme, clamp: true, max: 4096), null, smoothness, false);
            LitFlat(m, smoothness);
            if (emission > 0f) LitEmission(m, FootballTex("Pitch_" + theme + "_E", clamp: true), Color.white * emission);
            return m;
        }

        // tiling ground (sand, snow, basalt, lawn, paving), matte and without relief: the model's UVs are already in tiles
        static Material FootballGroundMaterial(string name, Color? tint = null, string variant = "")
        {
            var m = FootballMat("FootballGround_" + name + variant, UrpLit);
            LitMaps(m, FootballTex("Ground_" + name), null, 0.3f, false);
            LitFlat(m, 0.3f);
            if (tint.HasValue) m.SetColor("_BaseColor", tint.Value);
            return m;
        }

        // a kept material back to plain matte: the gloss, detail and glow maps an earlier build gave it are taken off
        static void LitFlat(Material m, float smoothness)
        {
            m.SetTexture("_MetallicGlossMap", null);
            m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.SetTexture("_DetailAlbedoMap", null);
            m.SetTexture("_DetailNormalMap", null);
            m.DisableKeyword("_DETAIL_MULX2");
            m.SetTexture("_EmissionMap", null);
            m.SetColor("_EmissionColor", Color.black);
            m.DisableKeyword("_EMISSION");
            LitMatte(m, smoothness);
        }

        static Material FootballGlassMaterial(string name, Color colour, float smoothness = 0.8f)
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
            // smoothness from the map's alpha: wall 0.3, window glass 0.8
            LitMaps(m, FootballTex("Facade"), null, 1f, true);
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

        // light cones and pools are off the list (art rules): the lamps light the pitch, no beam is drawn
        static void FootballNoBeams(FootballPitch pitch)
        {
            foreach (var r in pitch.root.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("DECO_beams")) r.enabled = false;
        }

        // the model's palette meshes in the race tracks' look (clean paint, slate asphalt, the tracks' grass) instead of the city palette
        static void FootballTrackPalette(Transform root)
        {
            var city = PaletteMaterial();
            var track = ParkTrackPalette();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial == city) r.sharedMaterial = track;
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

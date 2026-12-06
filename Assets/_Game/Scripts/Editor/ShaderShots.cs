using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Fx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Stills of the modelled maps' water, falls, fires and lit things, as the game lights them (the map's <see cref="DriftAtmosphere"/> put up by hand: sun, fog,
    /// ambient, the procedural sky, the game's grading and bloom), into ArtSource/Renders/shaders.
    /// From the command line, with a graphics device (no -nographics):
    /// <c>-batchmode -executeMethod CarParty.EditorTools.ShaderShots.Capture -shotTag after [-shotMaps Golf,Pirate] [-shotOnly falls]</c>
    /// </summary>
    public static class ShaderShots
    {
        const int Width = 1600, Height = 900;

        enum Frame { World, Inward }

        // where the camera stands and looks, from a target: a marker (MK_...), a renderer's middle (r:name part), or the map's root ("");
        // World: offsets along the scene's axes; Inward: z toward the map's middle, x to its right, so a thing at the rim is seen from the field
        readonly struct Shot
        {
            public readonly string name, target;
            public readonly Vector3 from, look;
            public readonly Frame frame;
            public readonly float fov;

            public Shot(string name, string target, Vector3 from, Vector3 look, Frame frame = Frame.World, float fov = 55f)
            {
                this.name = name;
                this.target = target;
                this.from = from;
                this.look = look;
                this.frame = frame;
                this.fov = fov;
            }
        }

        static readonly Dictionary<string, Shot[]> Maps = new()
        {
            ["Map_Ctf_Golf"] = new[]
            {
                new Shot("overview", "", new Vector3(0f, 70f, -85f), Vector3.zero),
                new Shot("burn", "", new Vector3(-3f, 4.5f, 13f), new Vector3(-12f, -0.3f, 20f)),
                new Shot("burn_low", "", new Vector3(-4f, 1.4f, 11.3f), new Vector3(-14f, -0.3f, 22.4f)),
                new Shot("bridge", "", new Vector3(10f, 3f, -11f), new Vector3(0f, -0.3f, 0f)),
                new Shot("pond", "MK_FOUNTAIN_0", new Vector3(0f, 7f, 24f), Vector3.zero, Frame.Inward),
                new Shot("pond_low", "MK_FOUNTAIN_0", new Vector3(4f, 1.8f, 17f), new Vector3(0f, 0.3f, 0f), Frame.Inward),
            },
            ["Map_Ctf_Forest"] = new[]
            {
                new Shot("overview", "", new Vector3(0f, 70f, -85f), Vector3.zero),
                new Shot("falls", "MK_FALLS", new Vector3(0.5f, 2.2f, 13f), new Vector3(0f, 3.5f, 0f), Frame.Inward),
                new Shot("falls_wide", "MK_FALLS", new Vector3(7f, 10f, 24f), new Vector3(0f, 3f, 0f), Frame.Inward),
                new Shot("river", "", new Vector3(0f, 2.4f, -1f), new Vector3(0f, -3.1f, 15f)),
                new Shot("river_low", "MK_FALLS", new Vector3(0.6f, 1.5f, 24f), new Vector3(0f, 1.5f, 0f), Frame.Inward),
                new Shot("cave", "MK_CAVE", new Vector3(0.5f, 2.2f, 13f), new Vector3(0f, 1f, 0f), Frame.Inward),
                new Shot("fire", "MK_FIRE_RED", new Vector3(2f, 2.2f, 7f), new Vector3(0f, 0.6f, 0f), Frame.Inward),
            },
            ["Map_Ctf_Mars"] = new[]
            {
                new Shot("overview", "", new Vector3(0f, 70f, -85f), Vector3.zero),
                new Shot("base", "MK_RED_BASE", new Vector3(8f, 5f, 28f), new Vector3(0f, 3f, 0f), Frame.Inward),
                new Shot("vent", "MK_VENT_lander", new Vector3(3f, 3f, 14f), new Vector3(0f, 2f, 0f), Frame.Inward),
                new Shot("dust", "MK_DUST_01", new Vector3(0f, 3f, 18f), new Vector3(0f, 1f, 0f), Frame.Inward),
                new Shot("beacon", "MK_BLINK_comm", new Vector3(4f, -4f, 26f), new Vector3(0f, -3f, 0f), Frame.Inward),
                new Shot("low", "", new Vector3(-20f, 2f, -14f), new Vector3(20f, 4f, 10f)),
            },
            ["Map_Ctf_Pirate"] = new[]
            {
                new Shot("overview", "", new Vector3(0f, 70f, -85f), Vector3.zero),
                new Shot("lagoon", "", new Vector3(-40f, 7f, -16f), new Vector3(-22f, 0f, 6f)),
                new Shot("lagoon_low", "", new Vector3(-41f, 1.7f, -5f), new Vector3(-24f, 0f, 3f)),
                new Shot("sea", "", new Vector3(6f, 7f, 16f), new Vector3(0f, 0f, 70f)),
                new Shot("falls", "MK_MIST_01", new Vector3(2f, 3f, 20f), new Vector3(0f, 6f, 0f), Frame.Inward),
                new Shot("falls_wide", "MK_MIST_01", new Vector3(13f, 5f, 27f), new Vector3(0f, 5f, 0f), Frame.Inward),
                new Shot("ship", "MK_LAMP_ship_red", new Vector3(10f, 2f, 22f), new Vector3(0f, 0f, 0f), Frame.Inward),
                new Shot("tunnel", "", new Vector3(-26f, 2.6f, 3f), new Vector3(0f, 2.4f, 0f)),
            },
            ["Map_Paint_Factory"] = new[]
            {
                new Shot("overview", "", new Vector3(46f, 16f, -46f), new Vector3(0f, 4f, 0f), fov: 70f),
                new Shot("pool", "", new Vector3(-36f, 5f, -40f), new Vector3(-54.78f, 1f, -54.78f)),
                new Shot("tub", "", new Vector3(-8f, 4f, -10f), new Vector3(-19.5f, 1.5f, -19.5f)),
                new Shot("pours", "r:_gloss_pours", new Vector3(6f, 0f, 22f), Vector3.zero, Frame.Inward),
                new Shot("streams", "r:_gloss_streams", new Vector3(6f, 0f, 22f), Vector3.zero, Frame.Inward),
                new Shot("rays", "MK_DUST_1", new Vector3(8f, -6f, 26f), new Vector3(0f, 0f, 0f), Frame.Inward),
                new Shot("low", "", new Vector3(30f, 2f, -8f), new Vector3(0f, 5f, 6f), fov: 65f),
            },
            ["Map_Paint_IceLake"] = new[]
            {
                new Shot("overview", "", new Vector3(0f, 60f, -95f), Vector3.zero),
                new Shot("ice_low", "", new Vector3(16f, 1.8f, -30f), new Vector3(4f, 0f, 0f)),
                new Shot("ice_mid", "", new Vector3(-20f, 7f, -34f), new Vector3(0f, 0f, 4f)),
                new Shot("fire", "MK_FIRE", new Vector3(4f, 2f, -7.5f), new Vector3(0f, 0.6f, 0f)),
                new Shot("fall", "r:_gloss_fall", new Vector3(5f, -2f, 30f), Vector3.zero, Frame.Inward),
                new Shot("village", "r:_glow_village", new Vector3(6f, 2f, 34f), Vector3.zero, Frame.Inward),
                new Shot("smoke", "MK_SMOKE_cabin_1", new Vector3(6f, -2f, 22f), new Vector3(0f, 2f, 0f), Frame.Inward),
            },
            ["Map_Paint_Tulip"] = new[]
            {
                new Shot("overview", "", new Vector3(-24f, 30f, 84f), new Vector3(0f, 0f, -12f), fov: 65f),
                new Shot("low", "", new Vector3(14f, 2.2f, -30f), new Vector3(-6f, 3f, 40f), fov: 65f),
                new Shot("mill", "MK_MILL_HUB", new Vector3(10f, -18f, 46f), new Vector3(0f, -6f, 0f), Frame.Inward),
                new Shot("canal", "MK_LAMP_2", new Vector3(8f, 0f, 12f), new Vector3(0f, -3f, -6f), Frame.Inward),
            },
            ["Map_Paint_Graffiti"] = new[]
            {
                new Shot("overview", "", new Vector3(40f, 34f, -70f), new Vector3(0f, 2f, 0f), fov: 65f),
                new Shot("low", "", new Vector3(30f, 2.2f, -34f), new Vector3(0f, 4f, 10f), fov: 65f),
                new Shot("can", "MK_SPRAY", new Vector3(6f, -3f, 16f), new Vector3(0f, -2f, 0f)),
                new Shot("pool", "r:_gloss_pool", new Vector3(6f, 5f, 18f), Vector3.zero, Frame.Inward),
            },
        };

        /// <summary>Builds and checks the maps (all, or -shotMaps), then takes their stills: one editor start for a round of changes</summary>
        public static void RebuildAndCapture()
        {
            var wanted = (Argument("-shotMaps") ?? "").Split(',').Where(s => s.Length > 0).ToArray();
            bool Wanted(string map) => wanted.Length == 0 || wanted.Any(w => map.Equals(w, System.StringComparison.OrdinalIgnoreCase));
            if (Wanted("Golf")) PrototypeBuilder.BuildAndCheckCtfGolf();
            if (Wanted("Forest")) PrototypeBuilder.BuildAndCheckCtfForest();
            if (Wanted("Mars")) PrototypeBuilder.BuildAndCheckCtfMars();
            if (Wanted("Pirate")) PrototypeBuilder.BuildAndCheckCtfPirate();
            if (Wanted("Factory")) PrototypeBuilder.BuildAndCheckPaintFactory();
            if (Wanted("IceLake")) PrototypeBuilder.BuildAndCheckPaintIceLake();
            if (Wanted("Tulip")) PrototypeBuilder.BuildAndCheckPaintTulip();
            if (Wanted("Graffiti")) PrototypeBuilder.BuildAndCheckPaintGraffiti();
            AssetDatabase.SaveAssets();
            Capture();
        }

        public static void Capture()
        {
            string tag = Argument("-shotTag") ?? "shot";
            string only = Argument("-shotOnly");
            var wanted = (Argument("-shotMaps") ?? "").Split(',').Where(s => s.Length > 0).ToArray();
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", "Renders", "shaders"));
            Directory.CreateDirectory(folder);
            CheckShaders();
            foreach (var (sceneName, shots) in Maps.Select(m => (m.Key, m.Value)))
            {
                if (wanted.Length > 0 && !wanted.Any(w => sceneName.EndsWith("_" + w, System.StringComparison.OrdinalIgnoreCase))) continue;
                string path = $"Assets/_Game/Scenes/Maps/{sceneName}.unity";
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"[ShaderShots] no scene {path}");
                    continue;
                }
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var air = Object.FindObjectsByType<DriftAtmosphere>().FirstOrDefault();
                var root = air ? air.transform : null;
                if (!root)
                {
                    Debug.LogWarning($"[ShaderShots] {sceneName}: no atmosphere, skipped");
                    continue;
                }
                Light(air);
                foreach (var ps in Object.FindObjectsByType<ParticleSystem>())
                    if (!ps.transform.parent || !ps.transform.parent.GetComponentInParent<ParticleSystem>()) ps.Simulate(9f, true, true, true);

                var all = root.GetComponentsInChildren<Transform>(true);
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r.sharedMaterial || !r.sharedMaterial.shader.name.StartsWith("CarParty/Map Water")) continue;
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    Debug.Log($"[ShaderShots] {sceneName} water {r.name}: {mesh.vertexCount} vertices, uv2 {mesh.uv2.Length}, colours {mesh.colors32.Length}, " +
                              $"flow keyword {r.sharedMaterial.IsKeywordEnabled("_FLOW")}, queue {r.sharedMaterial.renderQueue}");
                }
                foreach (var shot in shots)
                {
                    if (only != null && !shot.name.Contains(only)) continue;
                    Vector3 target = root.position;
                    if (shot.target.StartsWith("r:"))
                    {
                        var r = root.GetComponentsInChildren<Renderer>(true).FirstOrDefault(x => x.name.Contains(shot.target.Substring(2)));
                        if (!r)
                        {
                            Debug.LogWarning($"[ShaderShots] {sceneName}/{shot.name}: no renderer {shot.target}");
                            continue;
                        }
                        target = r.bounds.center;
                    }
                    else if (shot.target.Length > 0)
                    {
                        var mark = all.FirstOrDefault(t => t.name == shot.target);
                        if (!mark)
                        {
                            Debug.LogWarning($"[ShaderShots] {sceneName}/{shot.name}: no marker {shot.target}");
                            continue;
                        }
                        target = mark.position;
                    }
                    Vector3 inward = Vector3.ProjectOnPlane(root.position - target, Vector3.up);
                    inward = inward.sqrMagnitude > 1f ? inward.normalized : Vector3.back;
                    var basis = shot.frame == Frame.Inward ? Quaternion.LookRotation(inward) : Quaternion.identity;
                    string file = Path.Combine(folder, $"{tag}_{sceneName.Substring(4)}_{shot.name}.png");
                    Shoot(file, target + basis * shot.from, target + basis * shot.look, shot.fov);
                }
                Debug.Log($"[ShaderShots] {sceneName} done ({tag})");
            }
            Debug.Log($"[ShaderShots] stills in {folder}");
        }

        // a shader that fails to compile falls back without a word in a still: say so first
        static void CheckShaders()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/_Game/Shaders" }))
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                if (!shader || !shader.name.StartsWith("CarParty/Map ")) continue;
                var probe = new Material(shader);
                for (int pass = 0; pass < probe.passCount; pass++) ShaderUtil.CompilePass(probe, pass, true);
                Object.DestroyImmediate(probe);
                var messages = ShaderUtil.GetShaderMessages(shader);
                Debug.Log($"[ShaderShots] {shader.name}: supported {shader.isSupported}, {shader.passCount} passes, errors {ShaderUtil.ShaderHasError(shader)}, {messages.Length} messages");
                foreach (var message in messages) Debug.Log($"[ShaderShots] {shader.name} {message.severity}: {message.message} (line {message.line}, {message.file})");
            }
        }

        static string Argument(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        // the map's light as DriftAtmosphere.Apply and PartyAtmosphere put it up in play
        static void Light(DriftAtmosphere air)
        {
            var so = new SerializedObject(air);
            Vector3 angles = so.FindProperty("sunAngles").vector3Value;
            Color sunColour = so.FindProperty("sunColour").colorValue, fog = so.FindProperty("fogColour").colorValue, sky = so.FindProperty("skyColour").colorValue;
            float intensity = so.FindProperty("sunIntensity").floatValue, density = so.FindProperty("fogDensity").floatValue;
            var style = (SkyStyle)so.FindProperty("sky").enumValueIndex;

            var sun = new GameObject("ShotSun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(angles);
            sun.color = sunColour;
            sun.intensity = intensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            RenderSettings.sun = sun;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = density;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = so.FindProperty("ambientSky").colorValue;
            RenderSettings.ambientEquatorColor = so.FindProperty("ambientEquator").colorValue;
            RenderSettings.ambientGroundColor = so.FindProperty("ambientGround").colorValue;
            RenderSettings.ambientIntensity = so.FindProperty("ambientIntensity").floatValue;
            RenderSettings.reflectionIntensity = 1f;

            var shader = Shader.Find("CarParty/PartySkybox");
            if (shader)
            {
                var look = MapSky.Build(MapSky.Resolve(style, angles, sunColour, intensity, fog, density, sky), sky, fog, sunColour);
                var m = new Material(shader);
                m.SetColor("_ZenithColor", look.zenith);
                m.SetColor("_MidSkyColor", look.mid);
                m.SetColor("_HorizonColor", look.horizon);
                m.SetColor("_GroundColor", look.ground);
                m.SetColor("_SunColor", look.sun);
                m.SetColor("_CloudColor", look.cloudLit);
                m.SetColor("_CloudShadowColor", look.cloudShade);
                m.SetFloat("_CloudCoverage", look.clouds);
                m.SetFloat("_Stars", look.stars);
                m.SetFloat("_SunGlow", look.sunGlow);
                m.SetFloat("_SunDisc", look.sunDisc);
                m.SetFloat("_HorizonGlow", look.haze);
                RenderSettings.skybox = m;
            }
            DynamicGI.UpdateEnvironment();
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) urp.shadowDistance = 145f;

            // PartyAtmosphere's grading: neutral tonemapping, a little contrast and saturation, bloom over white, a hint of vignette
            var volume = new GameObject("ShotGrading").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var grade = profile.Add<ColorAdjustments>(true);
            grade.postExposure.Override(PartyAtmosphere.BaseExposure);
            grade.contrast.Override(PartyAtmosphere.BaseContrast);
            grade.saturation.Override(PartyAtmosphere.BaseSaturation);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(PartyAtmosphere.BloomThreshold);
            bloom.intensity.Override(PartyAtmosphere.BloomIntensity);
            bloom.scatter.Override(PartyAtmosphere.BloomScatter);
            bloom.clamp.Override(PartyAtmosphere.BloomClamp);
            bloom.highQualityFiltering.Override(true);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(PartyAtmosphere.BaseVignette);
            vignette.smoothness.Override(0.4f);
        }

        static void Shoot(string file, Vector3 from, Vector3 at, float fov)
        {
            var go = new GameObject("ShotCamera") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            camera.transform.position = from;
            camera.transform.LookAt(at);
            camera.fieldOfView = fov;
            camera.nearClipPlane = 0.2f;
            camera.farClipPlane = 3000f;
            camera.clearFlags = RenderSettings.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            camera.allowHDR = true;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.stopNaN = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.requiresDepthTexture = true;
            data.requiresColorTexture = true;
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            File.WriteAllBytes(file, image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(go);
        }
    }
}

#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CarParty.Fx
{
    /// <summary>
    /// Stills of a map open in the editor as the game shows it, without playing: its own light and sky, the hour's
    /// <see cref="MapMood"/> in the same post stack, the haze, and reflections of that sky. The scene is changed: open another after.
    /// </summary>
    public static class MapStill
    {
        const string Made = "MapStill";
        /// <summary>Share of a frame's movement the screen blurs; needs frames that follow each other.</summary>
        public static float Blur;
        static MapMood mood;
        static float groundY;
        static bool lobby;

        /// <summary>The hour the map under the open scene has.</summary>
        public static SkyStyle Style { get; private set; }

        /// <summary>Screen space reflections as the setting's steps (0 none .. 2); the contact shadows; the sky's own ambient light: to compare a picture without them.</summary>
        public static int Reflections = 1;
        public static bool Contact = true, Sky = true;
        /// <summary>The photographed sky; the light in the air as the setting's steps (0 none .. 2).</summary>
        public static bool Photo;
        /// <summary>What the rain left on the road.</summary>
        public static bool Wet = true;
        public static int Air;
        /// <summary>The passing clouds' shade, and how far they have gone (s).</summary>
        public static bool Clouds = true;
        public static float CloudsAt = 20f;

        /// <summary>Lights the open scene: by the map's rig, or by the table of maps without one.</summary>
        /// <param name="air">The map's own rig (the night one where it has two); null: the table's light for <paramref name="scene"/>.</param>
        /// <param name="hour">Another hour than the map was lit for, as a round can toss it.</param>
        /// <param name="instead">Another mood than the map's hour gives, to compare.</param>
        public static void Set(DriftAtmosphere air, string scene, MapMood? instead = null, MapHour hour = MapHour.Own)
        {
            foreach (var old in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t && t.name.StartsWith(Made)).ToList())
                if (old) Object.DestroyImmediate(old.gameObject);
            foreach (var light in Object.FindObjectsByType<Light>())
                if (light.type == LightType.Directional) light.enabled = false;
            var sun = new GameObject(Made + " sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            RenderSettings.sun = sun;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.reflectionIntensity = 1f;

            SkyLook look;
            float glow = 0f;
            if (air) (Style, look, glow) = air.Light(sun, hour);
            else
            {
                var table = MapHours.At(hour, MapSky.LightingFor(scene));
                glow = table.glow;
                Style = table.sky;
                look = MapSky.Themed(MapSky.Build(table), scene);
                sun.transform.rotation = Quaternion.Euler(table.sunAngles);
                sun.color = table.sunColour;
                sun.intensity = table.sunIntensity;
                RenderSettings.fogColor = table.fog;
                RenderSettings.fogDensity = table.fogDensity * MapSky.FogScale;
                RenderSettings.ambientSkyColor = table.ambientSky;
                RenderSettings.ambientEquatorColor = table.ambientEquator;
                RenderSettings.ambientGroundColor = table.ambientGround;
            }
            mood = instead ?? MapMood.For(Style).Glowing(glow);
            if (hour == MapHour.Evening) mood = mood.Misty();
            lobby = scene is "Map_Lobby" or "Map_Combat_Gen_Summit";
            PartyAtmosphere.PreviewSky(look, Style, Photo);
            var renderers = new List<Renderer>(Object.FindObjectsByType<MeshRenderer>());
            groundY = Ground(renderers, air ? air.transform.position.y : 0f);
            MapLook.Preview(mood, renderers, air ? air.transform.position : Vector3.zero, Wet ? MapLook.Wetness(scene, Style) : 0f);
            CloudShade.Wear(Clouds && CloudShade.Wanted(scene, Style) ? sun : null, CloudsAt);
            Mirror(look);
            SkyAmbient.Enabled = Sky;
            SkyAmbient.Keep(look);
            Grade();
            RenderPipelineManager.beginCameraRendering -= OnAnyCamera;
            RenderPipelineManager.beginCameraRendering += OnAnyCamera;
        }

        static void OnAnyCamera(ScriptableRenderContext context, Camera camera)
        {
            if (Contact && camera.cameraType == CameraType.Game) ContactShadows.Draw(camera);
            if (camera.cameraType == CameraType.Game) AirLight.Draw(camera, mood, groundY, Air);
            if (Blur > 0f && camera.cameraType == CameraType.Game) ScreenFeel.PreviewBlur(camera, Blur);
        }

        // the middle height of the map's floor, as MapLook finds it: the mist lies on it
        static float Ground(List<Renderer> renderers, float without)
        {
            var bounds = new Bounds();
            foreach (var r in renderers)
            {
                if (r.bounds.size.x > 6000f || r.bounds.size.z > 6000f) continue;
                if (bounds.size == Vector3.zero) bounds = r.bounds;
                else bounds.Encapsulate(r.bounds);
            }
            Physics.SyncTransforms();
            const int cells = 40;
            var found = new List<float>();
            for (int z = 0; z < cells; z++)
                for (int x = 0; x < cells; x++)
                {
                    var from = new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, (x + 0.5f) / cells), bounds.max.y + 5f, Mathf.Lerp(bounds.min.z, bounds.max.z, (z + 0.5f) / cells));
                    var hits = Physics.RaycastAll(from, Vector3.down, bounds.size.y + 10f, ~0, QueryTriggerInteraction.Ignore).Where(h => h.normal.y > 0.7f).ToList();
                    if (hits.Count > 0) found.Add(hits.Min(h => h.point.y));
                }
            if (found.Count == 0) return without;
            found.Sort();
            return found[found.Count / 2];
        }

        // the editor keeps the sky of whatever was open before in its reflections: this one's, as a small cube
        static void Mirror(in SkyLook look)
        {
            const int size = 32;
            var cube = new Cubemap(size, TextureFormat.RGBAHalf, true) { name = Made, hideFlags = HideFlags.DontSave };
            for (int face = 0; face < 6; face++)
            {
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float up = face == (int)CubemapFace.PositiveY ? 1f : face == (int)CubemapFace.NegativeY ? -1f : 1f - (y + 0.5f) / size * 2f;
                        pixels[y * size + x] = (up < 0f ? Color.Lerp(look.horizon, look.ground, -up * 3f)
                            : up < 0.35f ? Color.Lerp(look.horizon, look.mid, up / 0.35f) : Color.Lerp(look.mid, look.zenith, (up - 0.35f) / 0.65f)).linear;
                    }
                cube.SetPixels(pixels, (CubemapFace)face);
            }
            cube.Apply(true);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = cube;
        }

        // PartyAtmosphere's volume and ModeGrading's over it, at rest
        static void Grade()
        {
            var volume = new GameObject(Made + " grading").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.DontSave;
            volume.sharedProfile = profile;
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var colour = profile.Add<ColorAdjustments>(true);
            colour.postExposure.Override(PartyAtmosphere.BaseExposure + mood.exposure);
            colour.contrast.Override(PartyAtmosphere.BaseContrast + mood.contrast);
            colour.saturation.Override(PartyAtmosphere.BaseSaturation + mood.saturation);
            var tones = profile.Add<ShadowsMidtonesHighlights>(true);
            tones.shadows.Override(PartyAtmosphere.BaseShadows);
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(mood.shade);
            split.highlights.Override(mood.light);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(mood.bloomThreshold);
            bloom.intensity.Override(mood.bloomIntensity);
            bloom.scatter.Override(mood.bloomScatter);
            bloom.clamp.Override(PartyAtmosphere.BloomClamp);
            bloom.highQualityFiltering.Override(true);
            ScreenReflections.Fill(profile, Reflections);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(PartyAtmosphere.BaseVignette + mood.vignette);
            vignette.smoothness.Override(0.4f);
        }

        public static void Shoot(string file, Vector3 from, Vector3 at, float fov = 62f, int width = 1600, int height = 900)
        {
            var go = new GameObject(Made + " camera") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            camera.transform.position = from;
            camera.transform.LookAt(at);
            camera.fieldOfView = fov;
            camera.nearClipPlane = 0.2f;
            camera.farClipPlane = 3000f;
            camera.clearFlags = CameraClearFlags.Skybox;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.stopNaN = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.requiresDepthTexture = true;
            data.requiresColorTexture = true;
            float shadows = 0f;
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline) (shadows, pipeline.shadowDistance) = (pipeline.shadowDistance, 145f);
            void OnCamera(ScriptableRenderContext context, Camera which)
            {
                if (which == camera) MapLook.PreviewHaze(camera, mood, groundY, lobby);
            }
            RenderPipelineManager.beginCameraRendering += OnCamera;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                // reflections read the frame before
                for (int i = 0; i < 4; i++) camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(file, file.EndsWith(".jpg") ? image.EncodeToJPG(88) : image.EncodeToPNG());
            }
            finally
            {
                RenderPipelineManager.beginCameraRendering -= OnCamera;
                if (pipeline) pipeline.shadowDistance = shadows;
                RenderTexture.active = null;
                camera.targetTexture = null;
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(go);
            }
        }
    }
}
#endif

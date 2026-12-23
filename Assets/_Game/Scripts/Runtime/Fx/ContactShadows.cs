using CarParty.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace CarParty.Fx
{
    /// <summary>The sun's shadow where things touch (the Contact Shadow shader), over what URP's Screen Space Shadows feature drew:
    /// every surface that takes the sun's shadow takes this with it. Main camera only, from the medium shadow setting up.</summary>
    public static class ContactShadows
    {
        // length of the walk near the camera, how thick what blocks it is taken to be, and where it is gone (m)
        const float Reach = 0.4f, Thickness = 0.3f, GoneBy = 45f;
        static readonly int FromScreenId = Shader.PropertyToID("_FromScreen"), ToScreenId = Shader.PropertyToID("_ToScreen"),
            SunId = Shader.PropertyToID("_ContactSun"), ReachId = Shader.PropertyToID("_ContactReach"),
            ShadowId = Shader.PropertyToID("_ScreenSpaceShadowmapTexture");
        static Material material;
        static Pass pass;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            RenderPipelineManager.beginCameraRendering += OnCamera;
        }

        static void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType == CameraType.Game && camera == Camera.main && GraphicsOptions.ScreenShadows) Draw(camera);
        }

        /// <summary>Adds the pass to this camera's frame (stills in the editor call it themselves).</summary>
        internal static void Draw(Camera camera)
        {
            if (!material)
            {
                var shader = Shader.Find("Hidden/CarParty/Contact Shadow");
                if (!shader || !shader.isSupported) return;
                material = new Material(shader) { name = "ContactShadow", hideFlags = HideFlags.HideAndDontSave };
            }
            pass ??= new Pass();
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        sealed class Pass : ScriptableRenderPass
        {
            class Data
            {
                public Material material;
                public TextureHandle depth;
            }

            public Pass()
            {
                // the feature draws at + 1
                renderPassEvent = RenderPassEvent.AfterRenderingPrePasses + 2;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var lights = frameData.Get<UniversalLightData>();
                var resources = frameData.Get<UniversalResourceData>();
                if (!material || lights.mainLightIndex < 0 || !frameData.Get<UniversalShadowData>().supportsMainLightShadows
                    || !resources.cameraDepthTexture.IsValid()) return;
                var cameraData = frameData.Get<UniversalCameraData>();
                var sun = lights.visibleLights[lights.mainLightIndex];

                var view = cameraData.GetViewMatrix();
                view.SetColumn(3, new Vector4(0f, 0f, 0f, 1f));
                var toScreen = GL.GetGPUProjectionMatrix(cameraData.GetProjectionMatrix(), false) * view;
                material.SetMatrix(ToScreenId, toScreen);
                material.SetMatrix(FromScreenId, toScreen.inverse);
                Vector3 towards = -sun.localToWorldMatrix.GetColumn(2);
                material.SetVector(SunId, new Vector4(towards.x, towards.y, towards.z, sun.light ? sun.light.shadowStrength : 1f));
                // the noise only moves where the temporal pass evens it out
                bool temporal = cameraData.antialiasing == AntialiasingMode.TemporalAntiAliasing;
                material.SetVector(ReachId, new Vector4(Reach, Thickness, GoneBy, temporal ? Time.frameCount % 8 : 0));

                var description = cameraData.cameraTargetDescriptor;
                description.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None;
                description.msaaSamples = 1;
                description.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm;
                var target = UniversalRenderer.CreateRenderGraphTexture(renderGraph, description, "_ContactShadowTexture", false);
                using var builder = renderGraph.AddRasterRenderPass<Data>("Contact Shadows", out var data);
                data.material = material;
                data.depth = resources.cameraDepthTexture;
                builder.UseTexture(data.depth);
                builder.UseGlobalTexture(ShadowId);
                builder.SetRenderAttachment(target, 0);
                builder.SetGlobalTextureAfterPass(target, ShadowId);
                builder.SetRenderFunc(static (Data d, RasterGraphContext context) =>
                    Blitter.BlitTexture(context.cmd, d.depth, new Vector4(1f, 1f, 0f, 0f), d.material, 0));
            }
        }
    }
}

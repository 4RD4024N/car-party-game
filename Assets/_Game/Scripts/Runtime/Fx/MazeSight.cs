using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace CarParty.Fx
{
    /// <summary>The labyrinth's mist: solid past a circle round the followed car, whatever the camera, the screen's shape or the
    /// graphics settings, so no view shows more of the maze than another (shader "Hidden/CarParty/Maze Sight").</summary>
    public static class MazeSight
    {
        static readonly int SightId = Shader.PropertyToID("_Sight"), ColourId = Shader.PropertyToID("_SightColour");
        static Material material;
        static Pass pass;
        static bool on;
        static Vector4 sight;
        static Color colour;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() => Hide();

        /// <summary>Every frame while the maze is played: <paramref name="clear"/> metres round the car without mist, nothing past <paramref name="end"/>.</summary>
        public static void Show(Vector3 car, float clear, float end, Color mist)
        {
            sight = new Vector4(car.x, car.z, clear, end);
            colour = mist;
            if (on) return;
            on = true;
            RenderPipelineManager.beginCameraRendering += OnCamera;
        }

        public static void Hide()
        {
            if (on) RenderPipelineManager.beginCameraRendering -= OnCamera;
            on = false;
        }

        static void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game || Application.isPlaying && camera != Camera.main) return;
            if (!material)
            {
                var shader = Shader.Find("Hidden/CarParty/Maze Sight");
                if (!shader) return;
                material = new Material(shader) { name = "MazeSight", hideFlags = HideFlags.HideAndDontSave };
            }
            material.SetVector(SightId, sight);
            material.SetVector(ColourId, colour.linear);
            pass ??= new Pass();
            pass.material = material;
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        sealed class Pass : ScriptableRenderPass
        {
            public Material material;

            class Data
            {
                public TextureHandle source;
                public Material material;
            }

            public Pass()
            {
                // over smoke and lights too: they stand in the same mist
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (!material || resources.isActiveTargetBackBuffer) return;
                var source = resources.activeColorTexture;
                var description = renderGraph.GetTextureDesc(source);
                description.name = "MazeSight";
                description.clearBuffer = false;
                description.depthBufferBits = 0;
                var target = renderGraph.CreateTexture(description);
                using (var builder = renderGraph.AddRasterRenderPass<Data>("MazeSight", out var data))
                {
                    data.source = source;
                    data.material = material;
                    builder.UseTexture(source);
                    if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture);
                    builder.UseAllGlobalTextures(true);
                    builder.SetRenderAttachment(target, 0);
                    builder.SetRenderFunc((Data d, RasterGraphContext context) =>
                        Blitter.BlitTexture(context.cmd, d.source, new Vector4(1f, 1f, 0f, 0f), d.material, 0));
                }
                resources.cameraColor = target;
            }
        }
    }
}

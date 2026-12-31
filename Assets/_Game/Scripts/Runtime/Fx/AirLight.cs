using CarParty.Core;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace CarParty.Fx
{
    /// <summary>Volumetric light (the Air Light shader): the sun's shafts between what throws shadows, and the glow in front of the lamps
    /// nearest the camera. How much of either an hour has is <see cref="MapMood"/>'s; whether and how finely, the player's setting.</summary>
    public static class AirLight
    {
        const int Lamps = 8;
        // as far as the sun's shadow is worth following, and how far off a lamp still counts (m)
        const float Reach = 130f, LampReach = 90f;
        // how strongly the light keeps its way through the air: shafts show towards the sun, hardly with it behind
        const float Forward = 0.72f;
        const float ThinsBy = 0.02f;
        // a headlight is a hundred times a street lamp: in the air it may not be, or whoever faces it sees nothing else
        const float Strongest = 160f;

        static readonly int SunId = Shader.PropertyToID("_AirSun"), SunDirId = Shader.PropertyToID("_AirSunDir"), ShapeId = Shader.PropertyToID("_AirShape"),
            WalkId = Shader.PropertyToID("_AirWalk"), TexelId = Shader.PropertyToID("_AirTexel"), LampAtId = Shader.PropertyToID("_AirLampAt"),
            LampOnId = Shader.PropertyToID("_AirLampOn"), LampColourId = Shader.PropertyToID("_AirLampColour"), LampConeId = Shader.PropertyToID("_AirLampCone");

        static Material material;
        static Pass pass;

        /// <summary>Adds the pass to this camera's frame.</summary>
        /// <param name="quality">The setting's step: 1 or 2.</param>
        internal static void Draw(Camera camera, in MapMood mood, float groundY, int quality)
        {
            if (quality <= 0 || mood.shafts <= 0f && mood.beams <= 0f) return;
            if (!material)
            {
                var shader = Shader.Find("Hidden/CarParty/Air Light");
                if (!shader || !shader.isSupported) return;
                material = new Material(shader) { name = "AirLight", hideFlags = HideFlags.HideAndDontSave };
            }
            pass ??= new Pass();
            (pass.shafts, pass.beams, pass.groundY, pass.quality) = (mood.shafts, mood.beams, groundY, quality);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        sealed class Pass : ScriptableRenderPass
        {
            public float shafts, beams, groundY;
            public int quality;
            readonly Vector4[] at = new Vector4[Lamps], on = new Vector4[Lamps], colour = new Vector4[Lamps], cone = new Vector4[Lamps];
            readonly float[] worth = new float[Lamps];

            class Data
            {
                public Material material;
                public TextureHandle source;
                public int step;
            }

            public Pass()
            {
                // under the haze, which stands in front of it
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing - 1;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (!material || resources.isActiveTargetBackBuffer || !resources.cameraDepthTexture.IsValid()) return;
                var cameraData = frameData.Get<UniversalCameraData>();
                var lights = frameData.Get<UniversalLightData>();
                var shadows = frameData.Get<UniversalShadowData>();

                bool sunUp = shafts > 0f && lights.mainLightIndex >= 0 && shadows.supportsMainLightShadows;
                if (sunUp)
                {
                    var sun = lights.visibleLights[lights.mainLightIndex];
                    Vector3 towards = -sun.localToWorldMatrix.GetColumn(2);
                    Color c = sun.finalColor * shafts;
                    material.SetVector(SunId, new Vector4(c.r, c.g, c.b, 1f));
                    material.SetVector(SunDirId, new Vector4(towards.x, towards.y, towards.z, Forward));
                }
                else material.SetVector(SunId, Vector4.zero);
                int lamps = beams > 0f ? Gather(lights, cameraData.worldSpaceCameraPos) : 0;
                if (!sunUp && lamps == 0) return;

                bool fine = quality > 1, temporal = cameraData.antialiasing == AntialiasingMode.TemporalAntiAliasing;
                material.SetVector(ShapeId, new Vector4(Reach, groundY, ThinsBy, shadows.mainLightShadowCascadesCount));
                material.SetVector(WalkId, new Vector4(fine ? 28 : 14, fine ? 8 : 5, temporal ? Time.frameCount % 8 : 0, lamps));
                material.SetVectorArray(LampAtId, at);
                material.SetVectorArray(LampOnId, on);
                material.SetVectorArray(LampColourId, colour);
                material.SetVectorArray(LampConeId, cone);

                var description = cameraData.cameraTargetDescriptor;
                description.width = Mathf.Max(1, description.width / 2);
                description.height = Mathf.Max(1, description.height / 2);
                description.depthStencilFormat = GraphicsFormat.None;
                description.msaaSamples = 1;
                description.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat;
                material.SetVector(TexelId, new Vector4(1f / description.width, 1f / description.height, description.width, description.height));
                var first = UniversalRenderer.CreateRenderGraphTexture(renderGraph, description, "_AirLight", false);
                var second = UniversalRenderer.CreateRenderGraphTexture(renderGraph, description, "_AirLightEven", false);
                Step(renderGraph, "Air Light March", resources.cameraDepthTexture, first, 0, resources);
                Step(renderGraph, "Air Light Across", first, second, 1, resources);
                Step(renderGraph, "Air Light Down", second, first, 2, resources);
                Step(renderGraph, "Air Light Add", first, resources.activeColorTexture, 3, resources);
            }

            static void Step(RenderGraph renderGraph, string name, TextureHandle source, TextureHandle target, int step, UniversalResourceData resources)
            {
                using var builder = renderGraph.AddRasterRenderPass<Data>(name, out var data);
                (data.material, data.source, data.step) = (material, source, step);
                builder.UseTexture(source);
                if (step == 3) builder.UseTexture(resources.cameraDepthTexture);
                if (step == 0)
                {
                    if (resources.mainShadowsTexture.IsValid()) builder.UseTexture(resources.mainShadowsTexture);
                    if (resources.additionalShadowsTexture.IsValid()) builder.UseTexture(resources.additionalShadowsTexture);
                    builder.UseAllGlobalTextures(true);
                }
                builder.SetRenderAttachment(target, 0, step == 3 ? AccessFlags.ReadWrite : AccessFlags.WriteAll);
                builder.SetRenderFunc(static (Data d, RasterGraphContext context) =>
                    Blitter.BlitTexture(context.cmd, d.source, new Vector4(1f, 1f, 0f, 0f), d.material, d.step));
            }

            // the lamps that matter most to this picture; their shadows go by their place among the lights without the sun
            int Gather(UniversalLightData lights, Vector3 eye)
            {
                int count = 0, extra = -1;
                for (int i = 0; i < lights.visibleLights.Length; i++)
                {
                    if (i == lights.mainLightIndex) continue;
                    extra++;
                    var light = lights.visibleLights[i];
                    if (light.lightType is not (LightType.Spot or LightType.Point)) continue;
                    Vector3 place = light.localToWorldMatrix.GetColumn(3);
                    float distance = Vector3.Distance(place, eye);
                    if (distance > light.range + LampReach) continue;
                    float value = light.finalColor.maxColorComponent * light.range / (distance + 5f);
                    int slot = count;
                    if (count < Lamps) count++;
                    else
                    {
                        slot = 0;
                        for (int k = 1; k < Lamps; k++) if (worth[k] < worth[slot]) slot = k;
                        if (worth[slot] >= value) continue;
                    }
                    worth[slot] = value;
                    at[slot] = new Vector4(place.x, place.y, place.z, 1f / Mathf.Max(light.range * light.range, 0.01f));
                    Vector3 way = light.localToWorldMatrix.GetColumn(2);
                    on[slot] = new Vector4(way.x, way.y, way.z, extra);
                    float strong = light.finalColor.maxColorComponent;
                    Color c = light.finalColor * (beams * Strongest / (Strongest + strong) * Mathf.Clamp01((light.range + LampReach - distance) / 20f));
                    colour[slot] = new Vector4(c.r, c.g, c.b, 0f);
                    if (light.lightType == LightType.Point) cone[slot] = new Vector4(0f, 1f, 0f, 0f);
                    else
                    {
                        float outer = Mathf.Cos(light.spotAngle * 0.5f * Mathf.Deg2Rad), inner = Mathf.Lerp(1f, outer, 0.35f);
                        float scale = 1f / Mathf.Max(inner - outer, 1e-3f);
                        cone[slot] = new Vector4(scale, -outer * scale, 0f, 0f);
                    }
                }
                return count;
            }
        }
    }
}

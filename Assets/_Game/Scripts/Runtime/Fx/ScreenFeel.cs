using CarParty.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace CarParty.Fx
{
    /// <summary>The whole-screen part of how driving feels (the Screen Feel shader): edges streaking with speed, colours pulling apart on boost, a ring through the picture from a crash. Main camera only, off with the Effects setting, and not drawn at all while there is nothing to show.</summary>
    public static class ScreenFeel
    {
        const int MaxWaves = 4;
        // a ring spreads at this speed (m/s) from the crash and is gone after this long
        const float WaveSpeed = 16f, WaveLife = 0.45f;
        // push at the crash, in screen heights, for a full-strength wreck right in front of the camera
        const float WavePush = 0.03f;
        // how fast the streaks come and go (per second)
        const float Rise = 2.5f, Fall = 1.8f;

        static readonly int WavesId = Shader.PropertyToID("_Waves"), SpeedId = Shader.PropertyToID("_Speed"), BoostId = Shader.PropertyToID("_Boost"),
            SmokeId = Shader.PropertyToID("_Smoke"), OilId = Shader.PropertyToID("_Oil"), JamId = Shader.PropertyToID("_Jam");
        // oil runs off the glass in this long; a jam comes in hard, settles, and clears over its last part
        const float OilLife = 2.8f, JamClear = 0.45f;
        static float oilAt = -1f, oilSeed, jamFrom = -1f, jamUntil = -1f;

        struct Wave
        {
            public Vector3 point;
            public float born, strength;
        }

        static readonly Wave[] waves = new Wave[MaxWaves];
        static readonly Vector4[] packed = new Vector4[MaxWaves];
        static float speed, boost, speedTarget, boostTarget, drivenAt, steppedAt, smoke, smokedAt = -1f;
        static int nextWave;
        static Material material;
        static Pass pass;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            RenderPipelineManager.beginCameraRendering += OnCamera;
            System.Array.Clear(waves, 0, waves.Length);
            speed = boost = speedTarget = boostTarget = smoke = 0f;
            smokedAt = -1f;
            oilAt = jamFrom = jamUntil = -1f;
        }

        /// <summary>Oil thrown over the watched car's glass: dark blots that run down the picture and are gone in a few seconds.</summary>
        public static void Oil()
        {
            oilAt = Time.unscaledTime;
            oilSeed = Random.value * 50f;
        }

        /// <summary>The watched car's electrics are jammed for seconds: the picture tears, rolls and loses its colour.</summary>
        public static void Jam(float seconds)
        {
            jamFrom = Time.unscaledTime;
            jamUntil = jamFrom + Mathf.Max(0.1f, seconds);
        }

        /// <summary>How fast the watched car goes (0 slow .. 1 flat out) and how hard it boosts (0..1). Call every frame; it falls back to nothing when the calls stop.</summary>
        public static void Drive(float speed01, float boost01)
        {
            speedTarget = Mathf.Clamp01(speed01);
            boostTarget = Mathf.Clamp01(boost01);
            drivenAt = Time.unscaledTime;
        }

        /// <summary>The watched car is in a smoke cloud, amount 0 (clear) .. 1: smoke rolls over the picture. Call every frame it should show.
        /// False when this cannot draw it (Effects off, no shader): the caller then shows its own grey.</summary>
        public static bool Smoke(float amount)
        {
            if (GraphicsOptions.Effects.Value < 0.5f || !Material()) return false;
            smoke = Mathf.Clamp01(amount);
            smokedAt = Time.unscaledTime;
            return true;
        }

        static Material Material()
        {
            if (material) return material;
            var shader = Shader.Find("Hidden/CarParty/Screen Feel");
            if (!shader) return null;
            return material = new Material(shader) { name = "ScreenFeel", hideFlags = HideFlags.HideAndDontSave };
        }

        /// <summary>A crash at worldPoint, strength 0..1: a ring spreads from it through the picture.</summary>
        public static void Shock(Vector3 worldPoint, float strength)
        {
            if (strength <= 0.01f) return;
            waves[nextWave] = new Wave { point = worldPoint, born = Time.unscaledTime, strength = Mathf.Clamp01(strength) };
            nextWave = (nextWave + 1) % MaxWaves;
        }

        static void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game || camera != Camera.main) return;
            if (GraphicsOptions.Effects.Value < 0.5f) return;
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - steppedAt, 0f, 0.1f);
            steppedAt = now;
            bool driven = now - drivenAt < 0.25f;
            speed = Mathf.MoveTowards(speed, driven ? speedTarget : 0f, (speedTarget > speed ? Rise : Fall) * dt);
            boost = Mathf.MoveTowards(boost, driven ? boostTarget : 0f, (boostTarget > boost ? Rise : Fall) * dt);

            float smokeNow = smokedAt >= 0f && now - smokedAt < 0.25f ? smoke : 0f;
            float oilNow = oilAt >= 0f ? Mathf.Clamp01(1f - (now - oilAt) / OilLife) : 0f;
            float jamNow = 0f;
            if (jamUntil > now)
                jamNow = Mathf.Min(Mathf.Lerp(1f, 0.55f, Mathf.Clamp01((now - jamFrom) / 0.35f)), (jamUntil - now) / JamClear);
            bool any = speed > 0.01f || boost > 0.01f || smokeNow > 0.005f || oilNow > 0.001f || jamNow > 0.001f;
            float halfHeight = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            for (int i = 0; i < MaxWaves; i++)
            {
                packed[i] = Vector4.zero;
                float age = now - waves[i].born;
                if (waves[i].strength <= 0f || age >= WaveLife) continue;
                Vector3 seen = camera.WorldToViewportPoint(waves[i].point);
                if (seen.z < 0.3f) continue;
                // a metre at that distance, in screen heights
                float metre = 1f / (2f * seen.z * halfHeight);
                float fade = 1f - age / WaveLife;
                float push = WavePush * waves[i].strength * fade * fade * Mathf.Min(1f, 10f / seen.z);
                packed[i] = new Vector4(seen.x, seen.y, WaveSpeed * age * metre, push);
                any |= push > 0.0005f;
            }
            if (!any) return;

            if (!Material()) return;
            material.SetFloat(SmokeId, smokeNow);
            material.SetVector(OilId, new Vector4(oilNow, oilSeed, 0f, 0f));
            material.SetFloat(JamId, jamNow);
            material.SetFloat(SpeedId, speed);
            material.SetFloat(BoostId, boost);
            material.SetVectorArray(WavesId, packed);
            pass ??= new Pass();
            pass.material = material;
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        // the picture so far through the material into a new one, which the post effects then take
        sealed class Pass : ScriptableRenderPass
        {
            public Material material;

            public Pass()
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (!material || resources.isActiveTargetBackBuffer) return;
                var source = resources.activeColorTexture;
                var description = renderGraph.GetTextureDesc(source);
                description.name = "ScreenFeel";
                description.clearBuffer = false;
                description.depthBufferBits = 0;
                var target = renderGraph.CreateTexture(description);
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, target, material, 0), "ScreenFeel");
                resources.cameraColor = target;
            }
        }
    }
}

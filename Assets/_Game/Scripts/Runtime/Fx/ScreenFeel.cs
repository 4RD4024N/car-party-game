using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace CarParty.Fx
{
    /// <summary>The whole-screen part of how driving feels (the Screen Feel shader): edges streaking with speed, the world running a little past a fast camera, colours pulling apart on boost, a ring through the picture from a crash. Main camera only, off with the Effects setting, and not drawn at all while there is nothing to show.</summary>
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
        static readonly int BlurId = Shader.PropertyToID("_Blur"), FromScreenId = Shader.PropertyToID("_FromScreen"),
            ToLastId = Shader.PropertyToID("_ToLastScreen"), CarsId = Shader.PropertyToID("_SharpCars"), CarCountId = Shader.PropertyToID("_SharpCarCount");
        // motion blur: the shutter's open time (s), the longest smear (screen heights) and the camera speeds (m/s) it comes in over
        const float Shutter = 0.0038f, LongestSmear = 0.011f, BlurFrom = 6f, BlurFull = 18f;
        // further than this (m) or turned more than this (degrees) in a frame is a cut, not a move
        const float CutDistance = 5f, CutAngle = 20f;
        const int MaxCars = 8;
        const float CarsWithin = 60f;
        static readonly Matrix4x4[] sharpCars = new Matrix4x4[MaxCars];
        static Matrix4x4 lastView, lastProjection, toLast = Matrix4x4.identity;
        static Vector3 lastPosition;
        static Quaternion lastRotation;
        static Camera lastCamera;
        static int blurFrame = -1;
        static float blur;
        // oil runs off the glass in this long; a jam comes in hard, settles, and clears over its last part
        const float OilLife = 2.8f, JamClear = 0.45f;
        const float SplashAgain = 1.2f;
        static float splashedAt = -10f;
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
            LensSplash.Clear();
            splashedAt = -10f;
            lastCamera = null;
            blurFrame = -1;
            blur = 0f;
        }

        /// <summary>Oil thrown over the watched car's glass: dark blots that run down the picture and are gone in a few seconds.</summary>
        public static void Oil()
        {
            oilAt = Time.unscaledTime;
            oilSeed = Random.value * 50f;
        }

        /// <summary>The watched car went through water, or mud of this colour: drops on the rim of the glass that run off, strength 0..1.</summary>
        public static void Splash(float strength, bool mud, Color color)
        {
            float now = Time.unscaledTime;
            if (now - splashedAt < SplashAgain || GraphicsOptions.Effects.Value < 0.5f) return;
            splashedAt = now;
            LensSplash.Throw(strength, mud, color, (float)Screen.width / Mathf.Max(1, Screen.height));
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

        // where this frame's points were on the last one's screen; kept about the camera, as maps lie kilometres from the origin
        static void StepBlur(Camera camera)
        {
            if (blurFrame == Time.frameCount && lastCamera == camera) return;
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            var view = camera.worldToCameraMatrix;
            view.SetColumn(3, new Vector4(0f, 0f, 0f, 1f));
            var projection = GL.GetGPUProjectionMatrix(camera.nonJitteredProjectionMatrix, false);
            float dt = FilmClock.Delta;
            Vector3 moved = position - lastPosition;
            bool goesOn = lastCamera == camera && blurFrame == Time.frameCount - 1 && dt > 1e-4f && dt < 0.1f
                && moved.magnitude < CutDistance && Quaternion.Angle(rotation, lastRotation) < CutAngle;
            blur = goesOn && GraphicsOptions.MotionBlur.Value > 0f
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(BlurFrom, BlurFull, moved.magnitude / dt)) * Mathf.Min(1f, Shutter / dt) : 0f;
            if (goesOn) toLast = lastProjection * lastView * Matrix4x4.Translate(moved);
            lastView = view;
            lastProjection = projection;
            lastPosition = position;
            lastRotation = rotation;
            lastCamera = camera;
            blurFrame = Time.frameCount;
        }

        // the cars stay sharp: they go with the camera or are what one looks at
        static int SharpCars(Vector3 eye)
        {
            int count = 0;
            foreach (var car in CarController.All)
            {
                if (count == MaxCars) break;
                if (!car || !car.IsInWorld || (car.transform.position - eye).sqrMagnitude > CarsWithin * CarsWithin) continue;
                var (center, half, rotation) = car.BodyBox(0.15f);
                // down to the road, for the tyres
                float below = car.WheelRadius;
                center -= rotation * new Vector3(0f, below * 0.5f, 0f);
                half.y += below * 0.5f;
                sharpCars[count++] = Matrix4x4.TRS(center - eye, rotation, half).inverse;
            }
            return count;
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
            LensSplash.Step(dt, speed);
            float jamNow = 0f;
            if (jamUntil > now)
                jamNow = Mathf.Min(Mathf.Lerp(1f, 0.55f, Mathf.Clamp01((now - jamFrom) / 0.35f)), (jamUntil - now) / JamClear);
            StepBlur(camera);
            bool any = blur > 0.01f || speed > 0.01f || boost > 0.01f || smokeNow > 0.005f || oilNow > 0.001f || LensSplash.Any || jamNow > 0.001f;
            float halfHeight = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            for (int i = 0; i < MaxWaves; i++)
            {
                packed[i] = Vector4.zero;
                float age = now - waves[i].born;
                if (waves[i].strength <= 0f || age >= WaveLife) continue;
                Vector3 seen = camera.WorldToViewportPoint(waves[i].point);
                if (seen.z < 0.3f) continue;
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
            material.SetVector(BlurId, new Vector4(blur, LongestSmear, 0f, 0f));
            if (blur > 0.01f)
            {
                material.SetMatrix(FromScreenId, (lastProjection * lastView).inverse);
                material.SetMatrix(ToLastId, toLast);
                material.SetInteger(CarCountId, SharpCars(lastPosition));
                material.SetMatrixArray(CarsId, sharpCars);
            }
            pass ??= new Pass();
            pass.material = material;
            pass.drops = LensSplash.Ready(camera.aspect, out pass.dropCount);
            pass.ConfigureInput(blur > 0.01f ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        sealed class Pass : ScriptableRenderPass
        {
            public Material material, drops;
            public int dropCount;
            static readonly int PictureId = Shader.PropertyToID("_BlitTexture");

            class DropData
            {
                public Material material;
                public TextureHandle picture;
                public int count;
            }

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
                using (var builder = renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, target, material, 0), "ScreenFeel", true))
                    if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture);
                // the drops go over the finished picture and bend the one from before: no copy of their own
                if (drops && dropCount > 0)
                    using (var builder = renderGraph.AddRasterRenderPass<DropData>("LensSplash", out var data))
                    {
                        data.material = drops;
                        data.picture = source;
                        data.count = dropCount;
                        builder.UseTexture(source);
                        builder.SetRenderAttachment(target, 0);
                        builder.SetRenderFunc(static (DropData d, RasterGraphContext context) =>
                        {
                            d.material.SetTexture(PictureId, d.picture);
                            LensSplash.Draw(context.cmd, d.material, d.count);
                        });
                    }
                resources.cameraColor = target;
            }
        }
    }
}

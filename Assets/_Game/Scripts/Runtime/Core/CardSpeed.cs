using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Core
{
    /// <summary>How fast this graphics card is, by timing a fixed piece of work on it, and the graphics preset that
    /// speed, the screen and the card's memory can carry. A suggestion in the settings menu, and what a machine that never chose anything starts on (GraphicsOptions).</summary>
    public static class CardSpeed
    {
        const int Size = 1024, Steps = 60, MostPasses = 32;
        const float StepMs = 5f;

        // Measured with MapGpuCost -presets on an RTX 4070 Ti SUPER: the card's own time for one pass, and a map's picture
        // (the dearest of those measured) for each preset: a part every screen size pays (a guess: what was measured there is mostly the
        // processor's) plus a part per million pixels
        const float ReferencePassMs = 0.56f;
        static readonly (float still, float perMegapixel)[] PresetMs = { (0.4f, 0.25f), (0.6f, 0.55f), (1f, 0.72f), (1.2f, 0.83f) };

        // a round over the empty map: what brings ultra at 1440p to the 7.9 ms recorded in play on the dearest map
        const float Round = 1.9f;
        // a steady 60 a second on the dearest map; most maps then run well above it
        const float FrameMs = 1000f / 60f;

        static float best = float.MaxValue, waiting = float.MaxValue;
        static int taken;
        static bool failed;

        /// <summary>One pass on this card in milliseconds, as far as it is known; 0 when it cannot be timed.</summary>
        public static float PassMs => failed || taken == 0 ? 0f : best;

        /// <summary>Times the card once more (some 5 ms); call it on frames of their own until it returns true. One time is not enough: a card
        /// with little to do runs slowly and needs a moment of work to get up to speed.</summary>
        public static bool Step()
        {
            if (failed || taken >= Steps) return true;
            try
            {
                Time();
                taken++;
            }
            catch (Exception e)
            {
                failed = true;
                Debug.LogWarning("[CarParty] The graphics card could not be timed: " + e.Message);
            }
            return failed || taken >= Steps;
        }

        /// <summary>Forgets what was timed (for the editor's measuring).</summary>
        public static void Again() => (best, taken, failed) = (float.MaxValue, 0, false);

        static void Time()
        {
            var shader = Resources.Load<Shader>("Shaders/CardSpeed");
            if (!shader || !shader.isSupported || !SystemInfo.supportsAsyncGPUReadback)
            {
                failed = true;
                return;
            }
            var material = new Material(shader);
            var target = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32);
            var commands = new CommandBuffer { name = "Card speed" };
            var watch = new System.Diagnostics.Stopwatch();
            float Draw(int passes)
            {
                commands.Clear();
                commands.SetRenderTarget(target);
                for (int i = 0; i < passes; i++) commands.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3);
                watch.Restart();
                Graphics.ExecuteCommandBuffer(commands);
                AsyncGPUReadback.Request(target, 0, 0, 1, 0, 1, 0, 1).WaitForCompletion();
                return (float)watch.Elapsed.TotalMilliseconds;
            }
            try
            {
                // the frame before this one is out of the way after the first; what waiting itself costs is taken off
                Draw(0);
                waiting = Mathf.Min(waiting, Draw(0));
                int passes = best < float.MaxValue ? Mathf.Clamp(Mathf.RoundToInt(StepMs / best), 1, MostPasses) : 1;
                best = Mathf.Min(best, Mathf.Max(0.001f, (Draw(passes) - waiting) / passes));
            }
            finally
            {
                commands.Release();
                RenderTexture.ReleaseTemporary(target);
                if (Application.isPlaying) UnityEngine.Object.Destroy(material);
                else UnityEngine.Object.DestroyImmediate(material);
            }
        }

        /// <summary>The preset (index in GraphicsOptions.PresetNames) this machine can carry on its screen.</summary>
        public static int Suggested()
        {
            float pass = PassMs;
            return pass <= 0f ? GraphicsOptions.PresetFor(SystemInfo.graphicsDeviceName, SystemInfo.graphicsMemorySize)
                : Suggest(pass, Screen.width * Screen.height, SystemInfo.graphicsMemorySize);
        }

        /// <summary>The best looking preset that holds 60 pictures a second and whose textures the memory holds.</summary>
        public static int Suggest(float pass, int pixels, int megabytes)
        {
            int most = megabytes < 3000 ? 0 : megabytes < 5900 ? 1 : megabytes < 7900 ? 2 : 3;
            float slower = pass / ReferencePassMs;
            for (int p = most; p > 0; p--)
                if ((PresetMs[p].still + PresetMs[p].perMegapixel * pixels / 1e6f) * slower * Round <= FrameMs) return p;
            return 0;
        }
    }
}

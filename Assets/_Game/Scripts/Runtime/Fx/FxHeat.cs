using CarParty.Core;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Bent air (CarParty/Fx Heat): a blast's pressure ring and the shimmer over flames. Off with the Effects setting and without the shader.</summary>
    public static class FxHeat
    {
        static Material ring, shimmer;
        static bool looked;
        static Shader shader;

        static bool Ready
        {
            get
            {
                if (GraphicsOptions.Effects.Value < 0.5f) return false;
                if (!looked)
                {
                    looked = true;
                    shader = Shader.Find("CarParty/Fx Heat");
                    if (shader && !shader.isSupported) shader = null;
                }
                return shader;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => looked = false;

        /// <summary>The pressure ring's material (for a card lying flat); null when off.</summary>
        public static Material Ring
        {
            get
            {
                if (!Ready) return null;
                if (!ring)
                {
                    ring = new Material(shader) { name = "FxHeatRing" };
                    ring.SetFloat("_Ring", 1f);
                    ring.SetFloat("_Strength", 0.55f);
                }
                return ring;
            }
        }

        /// <summary>The hot-air shimmer's material (for cards facing the camera); null when off.</summary>
        public static Material Shimmer
        {
            get
            {
                if (!Ready) return null;
                if (!shimmer)
                {
                    shimmer = new Material(shader) { name = "FxHeatShimmer" };
                    shimmer.SetFloat("_Ring", 0f);
                    shimmer.SetFloat("_Strength", 0.22f);
                }
                return shimmer;
            }
        }

        /// <summary>Makes a particle system draw bent air instead of a picture; false when off (the system is then left without a renderer's material and draws nothing).</summary>
        public static bool Dress(ParticleSystem system, bool flatRing)
        {
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            var material = flatRing ? Ring : Shimmer;
            renderer.enabled = material;
            if (!material) return false;
            renderer.sharedMaterial = material;
            renderer.renderMode = flatRing ? ParticleSystemRenderMode.HorizontalBillboard : ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var sheet = system.textureSheetAnimation;
            sheet.enabled = false;
            return true;
        }
    }
}

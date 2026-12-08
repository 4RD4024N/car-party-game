using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>The oil slick's look (CarParty/Oil Slick): one shared material; each slick tells it where it lies through a property block.</summary>
    public static class OilSlick
    {
        static readonly int SlickId = Shader.PropertyToID("_Slick"), WaveId = Shader.PropertyToID("_Wave");
        static Material material;
        static MaterialPropertyBlock block;

        /// <summary>The shared material; null without the shader. Never destroy it: copy it for a material of your own.</summary>
        public static Material Material
        {
            get
            {
                if (material) return material;
                var shader = Shader.Find("CarParty/Oil Slick");
                if (!shader || !shader.isSupported) return null;
                return material = new Material(shader) { name = "OilSlick (shared)" };
            }
        }

        /// <summary>Puts the oil on everything drawn under root; the renderers, or null without the shader (root keeps its own look).</summary>
        public static Renderer[] Dress(GameObject root)
        {
            var oil = Material;
            if (!oil || !root) return null;
            var renderers = root.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers)
            {
                r.sharedMaterial = oil;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return renderers;
        }

        /// <summary>Where the slick lies now: its middle (world) and radius (m). sinceSpin: seconds since a car spun on it, below 0 for none.</summary>
        public static void Set(Renderer[] renderers, Vector3 centre, float radius, float sinceSpin = -1f)
        {
            if (renderers == null) return;
            block ??= new MaterialPropertyBlock();
            block.SetVector(SlickId, new Vector4(centre.x, centre.y, centre.z, radius));
            // every slick its own film and rim, the same on every machine
            block.SetVector(WaveId, new Vector4(sinceSpin, Mathf.Repeat(centre.x * 0.37f + centre.z * 0.73f, 1f), 0f, 0f));
            foreach (var r in renderers)
                if (r) r.SetPropertyBlock(block);
        }
    }
}

using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// A dipped headlight's light as a spot cookie: a level cut-off that steps up on the kerb side, a hot middle just under it,
    /// a wide spread and a weak pool before the bumper. Laid out in the spot's own angles, so it only fits <see cref="Spread"/>.
    /// </summary>
    public static class HeadlightCookie
    {
        public const float Spread = 100f;
        const int Size = 512;
        static Texture2D texture;

        public static Texture2D Dipped
        {
            get
            {
                if (texture) return texture;
                texture = new Texture2D(Size, Size, TextureFormat.RGBAHalf, false, true)
                {
                    name = "HeadlightCookie", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
                };
                float edge = Mathf.Tan(Spread * 0.5f * Mathf.Deg2Rad);
                var pixels = new Color[Size * Size];
                for (int y = 1; y < Size - 1; y++)
                    for (int x = 1; x < Size - 1; x++)
                    {
                        float u = (x + 0.5f) / Size * 2f - 1f, v = (y + 0.5f) / Size * 2f - 1f;
                        float value = Level(Mathf.Atan(u * edge) * Mathf.Rad2Deg, Mathf.Atan(v * edge) * Mathf.Rad2Deg);
                        value *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.98f, Mathf.Sqrt(u * u + v * v)));
                        pixels[y * Size + x] = new Color(value, value, value, value);
                    }
                texture.SetPixels(pixels);
                texture.Apply(false, true);
                return texture;
            }
        }

        /// <summary>Brightness (0..1) this many degrees to the right of the axis and above it.</summary>
        public static float Level(float across, float up)
        {
            // the cut-off: level on the oncoming side, up 15 degrees on the kerb side, then level again
            float cut = -0.6f + Mathf.Clamp(across * Mathf.Tan(15f * Mathf.Deg2Rad), 0f, 1.8f);
            float below = cut - up;
            float Lobe(float x, float y, float wide, float tall) => Mathf.Exp(-(across - x) * (across - x) / (2f * wide * wide) - (below - y) * (below - y) / (2f * tall * tall));
            float light = 0.5f * Lobe(1.5f, 1.6f, 7f, 2.1f) + 0.46f * Lobe(0f, 4f, 18f, 4f) + 0.24f * Lobe(0f, 11f, 24f, 7f) + 0.05f * Lobe(0f, 22f, 26f, 11f);
            // what the glass scatters above it: signs and walls still show a little
            float over = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.7f, 0.5f, below));
            return Mathf.Clamp01(light * Mathf.Lerp(0.03f, 1f, over) + 0.004f);
        }
    }
}

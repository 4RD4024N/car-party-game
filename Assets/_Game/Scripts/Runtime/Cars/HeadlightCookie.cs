using System.Threading.Tasks;
using Unity.Mathematics;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// A dipped headlight's light as a spot cookie: a level cut-off that steps up on the kerb side, a hot middle just under it,
    /// a wide spread and a weak pool before the bumper. Laid out in the spot's own angles, so it only fits <see cref="Spread"/>.
    /// </summary>
    public static class HeadlightCookie
    {
        public const float Spread = 100f, Full = 34f;
        const int Size = 512;
        static Texture2D texture;
        static Task<half4[]> work;

        // a quarter of a million points, 65 ms of the frame the first car switched its lamps on in: worked out while the game starts
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin() => work ??= Task.Run(Pixels);

        public static Texture2D Dipped
        {
            get
            {
                if (texture) return texture;
                texture = new Texture2D(Size, Size, TextureFormat.RGBAHalf, false, true)
                {
                    name = "HeadlightCookie", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
                };
                Begin();
                texture.SetPixelData(work.Result, 0);
                work = null;
                texture.Apply(false, true);
                return texture;
            }
        }

        static half4[] Pixels()
        {
            float edge = Mathf.Tan(Spread * 0.5f * Mathf.Deg2Rad);
            var pixels = new half4[Size * Size];
            for (int y = 1; y < Size - 1; y++)
                for (int x = 1; x < Size - 1; x++)
                {
                    float u = (x + 0.5f) / Size * 2f - 1f, v = (y + 0.5f) / Size * 2f - 1f;
                    float value = Level(Mathf.Atan(u * edge) * Mathf.Rad2Deg, Mathf.Atan(v * edge) * Mathf.Rad2Deg);
                    // no edge to either side: it melts into the dark. The last of it is the spot's own falloff (Full): the
                    // atlas keeps too few shades for a smooth end
                    float rim = 1f - Mathf.InverseLerp(0.3f, 1.1f, Mathf.Sqrt(u * u * 1.15f + v * v));
                    value *= rim * rim * (3f - 2f * rim);
                    // the reflector's facets and the glass: faint upright streaks and patches, never an even wash
                    float streaks = Mathf.PerlinNoise(u * 26f + 40f, v * 3f + 11f), patches = Mathf.PerlinNoise(u * 7f + 3f, v * 9f + 60f);
                    value = Mathf.Clamp01(value * (0.8f + 0.24f * streaks + 0.18f * patches));
                    pixels[y * Size + x] = new half4((half)value);
                }
            return pixels;
        }

        /// <summary>Brightness (0..1) this many degrees to the right of the axis and above it.</summary>
        public static float Level(float across, float up)
        {
            // the cut-off: level on the oncoming side, up 15 degrees on the kerb side, then level again
            float cut = -0.6f + Mathf.Clamp(across * Mathf.Tan(15f * Mathf.Deg2Rad), 0f, 1.8f);
            float below = cut - up;
            float Lobe(float x, float y, float wide, float tall) => Mathf.Exp(-(across - x) * (across - x) / (2f * wide * wide) - (below - y) * (below - y) / (2f * tall * tall));
            float light = 0.6f * Lobe(1.5f, 1.6f, 8f, 2.2f) + 0.5f * Lobe(0f, 4f, 20f, 4f) + 0.2f * Lobe(0f, 10f, 26f, 6f) + 0.03f * Lobe(0f, 21f, 26f, 10f);
            // what the glass scatters above it: signs and walls still show a little
            float over = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.7f, 0.5f, below));
            return Mathf.Clamp01(light * Mathf.Lerp(0.03f, 1f, over) + 0.004f);
        }
    }
}

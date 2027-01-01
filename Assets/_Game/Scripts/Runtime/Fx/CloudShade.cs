using CarParty.Core;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CarParty.Fx
{
    /// <summary>The shade of passing clouds on the big open maps by day: one small tiling picture worn by the sun as its cookie and slid along
    /// with the wind, so ground, cars and trees all take it for one texture read. Looks only.</summary>
    public static class CloudShade
    {
        const int Size = 128;
        // metres one tile covers; share of the sun let through in the middle of a cloud
        const float Tile = 420f, Through = 0.32f;
        static readonly Vector2 Wind = new(6.5f, 3.5f);
        static readonly string[] Open = { "Map_Race_", "Map_Drift_", "Map_Combat_", "Map_Cops_", "Map_Flag_", "Map_Mine_", "Map_Ground" };

        static Texture2D picture;
        static Light worn;
        static UniversalAdditionalLightData data;

        public static bool Wanted(string map, SkyStyle style)
        {
            if (map == null || style is not (SkyStyle.Day or SkyStyle.GoldenHour) || map.Contains("Mars")) return false;
            foreach (string open in Open)
                if (map.StartsWith(open)) return true;
            return false;
        }

        /// <summary>Each frame: the sun that should wear the shade, or null. A sun with a cookie of its own keeps it.</summary>
        public static void Wear(Light sun, float seconds)
        {
            if (sun != worn)
            {
                if (worn && worn.cookie == picture) worn.cookie = null;
                worn = sun && !sun.cookie ? sun : null;
                data = worn ? worn.GetUniversalAdditionalLightData() : null;
                if (data) data.lightCookieSize = new Vector2(Tile, Tile);
            }
            if (!worn) return;
            if (!worn.cookie) worn.cookie = Picture();
            data.lightCookieOffset = new Vector2(Mathf.Repeat(Wind.x * seconds, Tile), Mathf.Repeat(Wind.y * seconds, Tile));
        }

        static Texture2D Picture()
        {
            if (picture) return picture;
            var pixels = new byte[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var p = new float2(x, y) / Size;
                    // periodic noise: the picture meets itself at its edges
                    float n = noise.pnoise(p * 3f, new float2(3f)) + 0.5f * noise.pnoise(p * 6f + 0.37f, new float2(6f)) + 0.22f * noise.pnoise(p * 12f + 0.71f, new float2(12f));
                    pixels[y * Size + x] = (byte)Mathf.RoundToInt(255f * Mathf.Lerp(1f, Through, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.02f, 0.2f, n))));
                }
            picture = new Texture2D(Size, Size, TextureFormat.R8, true, true)
            { name = "CloudShade", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave };
            picture.SetPixelData(pixels, 0);
            picture.Apply(true, true);
            return picture;
        }
    }
}

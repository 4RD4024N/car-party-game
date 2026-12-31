using CarParty.Core;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>A photographed sky (HDR, CC0 from polyhaven.com: Resources/Sky) in place of the drawn one where the setting asks for it:
    /// one for each open hour, turned so its sun stands where the map's does and as bright as the map's own sky would be. The horizon stays
    /// the map's, so fog and far hills still end in it. Space, water and rooms keep their drawn sky.</summary>
    public static class PhotoSky
    {
        // how high the sun stands in the picture (degrees), and how many times the sky's middle brightness it may shine,
        // and how far the picture takes the map's own sky colour: a night photograph is grey beside a blue one
        static readonly (string file, float sun, float most, float tint)[] Pictures =
        {
            ("Sky_Day", 48.5f, 60f, 0f), ("Sky_Golden", 16.2f, 40f, 0.25f), ("Sky_Dusk", 7.7f, 40f, 0.35f), ("Sky_Night", 17.6f, 30f, 0.65f), ("Sky_Overcast", 23.2f, 8f, 0f),
        };
        const float FadeSeconds = 0.4f;

        static readonly int MixId = Shader.PropertyToID("_PhotoMix"), TextureId = Shader.PropertyToID("_Photo"), ShapeId = Shader.PropertyToID("_PhotoShape"), TintId = Shader.PropertyToID("_PhotoTint");

        static Texture2D picture;
        static ResourceRequest coming;
        static int shown = -1, wanted = -1;
        static float mix;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            picture = null;
            coming = null;
            shown = wanted = -1;
            mix = 0f;
        }

        static int For(SkyStyle style) => style switch
        {
            SkyStyle.Auto or SkyStyle.Day => 0,
            SkyStyle.GoldenHour => 1,
            SkyStyle.Dusk => 2,
            SkyStyle.Night => 3,
            SkyStyle.Overcast => 4,
            _ => -1,
        };

        /// <summary>Every frame: fades to the hour's picture, or back to the drawn sky. True once another sky is fully up.</summary>
        public static bool Keep(Material sky, SkyStyle style, in SkyLook look)
        {
            int want = GraphicsOptions.Sky.Value > 0f ? For(style) : -1;
            if (want != wanted)
            {
                wanted = want;
                coming = want >= 0 && want != shown ? Resources.LoadAsync<Texture2D>("Sky/" + Pictures[want].file) : null;
            }
            bool right = wanted >= 0 && wanted == shown;
            float before = mix;
            mix = Mathf.MoveTowards(mix, right ? 1f : 0f, Time.unscaledDeltaTime / FadeSeconds);
            bool changed = mix != before && (mix >= 1f || mix <= 0f && wanted < 0);
            if (!right && mix <= 0f && (wanted < 0 || coming is { isDone: true }))
            {
                // only the one on show is kept in memory
                var old = picture;
                picture = wanted < 0 ? null : coming.asset as Texture2D;
                shown = picture ? wanted : -1;
                coming = null;
                sky.SetTexture(TextureId, picture);
                if (old && old != picture) Resources.UnloadAsset(old);
            }
            Push(sky, look);
            return changed;
        }

        static void Push(Material sky, in SkyLook look)
        {
            sky.SetFloat(MixId, shown < 0 ? 0f : mix);
            if (shown < 0) return;
            var (_, height, most, tint) = Pictures[shown];
            var middle = Color.Lerp(look.mid, look.zenith, 0.5f).linear;
            float level = 0.2126f * middle.r + 0.7152f * middle.g + 0.0722f * middle.b;
            sky.SetVector(ShapeId, new Vector4(level, height * Mathf.Deg2Rad, level * most, 0f));
            sky.SetVector(TintId, Vector4.Lerp(Vector4.one, (Vector4)middle / Mathf.Max(level, 1e-4f), tint));
        }

#if UNITY_EDITOR
        /// <summary>At once, for a still in the editor (<see cref="MapStill"/>).</summary>
        internal static void Preview(Material sky, SkyStyle style, in SkyLook look, bool on)
        {
            shown = on ? For(style) : -1;
            picture = shown < 0 ? null : Resources.Load<Texture2D>("Sky/" + Pictures[shown].file);
            if (!picture) shown = -1;
            mix = 1f;
            sky.SetTexture(TextureId, picture);
            Push(sky, look);
        }
#endif
    }
}

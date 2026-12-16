using UnityEngine;

namespace CarParty.UI
{
    /// <summary>The podium's own sounds, made in code.</summary>
    static class PodiumSounds
    {
        const int Rate = 44100;
        static AudioClip drumRoll;

        /// <summary>A snare roll speeding up and swelling for 1.85 s, cut dead for the champion's reveal.</summary>
        public static AudioClip DrumRoll => drumRoll ? drumRoll : drumRoll = MakeRoll(1.85f);

        static AudioClip MakeRoll(float seconds)
        {
            int count = Mathf.RoundToInt(seconds * Rate);
            var data = new float[count];
            var random = new System.Random(4711);
            float next = 0f, age = 1f, gain = 0f, buzz = 0f;
            for (int i = 0; i < count; i++)
            {
                float time = i / (float)Rate, progress = time / seconds;
                if (time >= next)
                {
                    age = 0f;
                    gain = 0.6f + 0.4f * (float)random.NextDouble();
                    next = time + 1f / Mathf.Lerp(13f, 30f, progress);
                }
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                // the snares' rattle under the strokes, a little darker
                buzz += (noise - buzz) * 0.25f;
                float stroke = noise * Mathf.Exp(-age * 55f) * 0.75f + Mathf.Sin(2f * Mathf.PI * 185f * age) * Mathf.Exp(-age * 38f) * 0.5f;
                float swell = Mathf.Lerp(0.15f, 1f, progress * progress);
                float tail = Mathf.Clamp01((seconds - time) / 0.02f);
                data[i] = Mathf.Clamp((stroke * gain + buzz * 0.18f) * swell * tail * 0.8f, -1f, 1f);
                age += 1f / Rate;
            }
            var clip = AudioClip.Create("PodiumDrumRoll", count, 1, Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return clip;
        }
    }
}

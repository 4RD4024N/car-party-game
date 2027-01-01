using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>Sounds in several takes: recorded clips name, name_1... (Resources/Sfx, credits in CREDITS.txt) or synthesised ones; a play never repeats the last take</summary>
    public static partial class SoundBank
    {
        sealed class SoundSet
        {
            public AudioClip[] clips;
            public float pitchMin, pitchMax;
            public bool recorded;
            public int last = -1;
        }

        const int MaxVariants = 12;
        static readonly Dictionary<string, SoundSet> sets = new();
        static readonly Dictionary<AudioClip, SoundSet> setOf = new();

        static SoundSet Set(string name, float pitchMin, float pitchMax, int synthTakes, Func<int, AudioClip> synth)
        {
            if (sets.TryGetValue(name, out var set) && Alive(set)) return set;
            var list = new List<AudioClip>();
            var plain = Recorded(name);
            if (plain) list.Add(plain);
            for (int i = 1; i <= MaxVariants; i++)
            {
                var clip = Recorded(name + "_" + i);
                if (!clip) break;
                list.Add(clip);
            }
            bool recorded = list.Count > 0;
            if (!recorded && synth != null)
                for (int i = 0; i < Mathf.Max(1, synthTakes); i++)
                {
                    var clip = synth(i);
                    if (clip) list.Add(clip);
                }
            set = new SoundSet { clips = list.ToArray(), pitchMin = pitchMin, pitchMax = pitchMax, recorded = recorded };
            foreach (var clip in set.clips) setOf[clip] = set;
            sets[name] = set;
            return set;
        }

        static bool Alive(SoundSet set)
        {
            foreach (var clip in set.clips)
                if (!clip) return false;
            return true;
        }

        static AudioClip Pick(SoundSet set)
        {
            int n = set.clips.Length;
            if (n == 0) return null;
            if (n == 1) return set.clips[0];
            int pick = UnityEngine.Random.Range(0, n);
            if (pick == set.last) pick = (pick + 1 + UnityEngine.Random.Range(0, n - 1)) % n;
            set.last = pick;
            return set.clips[pick];
        }

        static AudioClip Take(string name, float pitchMin, float pitchMax, int synthTakes, Func<int, AudioClip> synth) =>
            Pick(Set(name, pitchMin, pitchMax, synthTakes, synth));

        /// <summary>Pitch for a clip from its sound's own range, else min..max</summary>
        public static float PitchOf(AudioClip clip, float min = 0.9f, float max = 1.1f)
        {
            if (clip && setOf.TryGetValue(clip, out var set)) { min = set.pitchMin; max = set.pitchMax; }
            return Mathf.Approximately(min, max) ? min : UnityEngine.Random.Range(min, max);
        }

        public static bool SameSound(AudioClip a, AudioClip b) =>
            a == b || (a && b && setOf.TryGetValue(a, out var x) && setOf.TryGetValue(b, out var y) && x == y);

        public static bool IsRecorded(AudioClip clip) => clip && setOf.TryGetValue(clip, out var set) && set.recorded;

        static AudioClip Synth(string name, float seconds, Func<float, float> sample)
        {
            int count = Mathf.RoundToInt(seconds * Rate);
            var data = new float[count];
            for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(sample(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return clip;
        }

        public static AudioClip Count => Take("Count", 1f, 1f, 1, i => Synth("Count", 0.5f, CountSample(i)));

        public static (float pitch, float volume) CountdownStep(int second) => second switch
        {
            >= 3 => (1f, 0.6f),
            2 => (1.12246f, 0.72f),
            _ => (1.25992f, 0.88f),
        };

        /// <summary>Recorded bang (25 CC0 bang SFX), else a synthesised boom</summary>
        public static AudioClip GoBoom => Take("GoBoom", 0.97f, 1.03f, 1, i => Synth("GoBoom", 0.9f, GoBoomSample()));

        /// <summary>Crowd cheer and confetti pop; never a horn, horns are the players'</summary>
        public static AudioClip Celebrate => Take("Celebrate", 0.96f, 1.04f, 2, i => Synth("Celebrate", 2.6f, CheerSample(77 + i)));

        public static AudioClip Stadium => Take("Stadium", 1f, 1f, 1, i => Synth("Stadium", 4.5f, CheerSample(500)));

        /// <summary>A football crowd: its murmur (a loop), the shout at a hard shot, the sinking "aah" off the woodwork, the roar at a goal</summary>
        public static AudioClip CrowdBed => Take("CrowdBed", 1f, 1f, 1, _ => null);

        public static AudioClip CrowdRise => Take("CrowdRise", 0.95f, 1.06f, 2, i => Synth("CrowdRise", 2f, CheerSample(610 + i)));

        public static AudioClip CrowdAah => Take("CrowdAah", 0.95f, 1.05f, 2, i => Synth("CrowdAah", 2f, CheerSample(640 + i)));

        public static AudioClip CrowdGoal => Take("CrowdGoal", 0.98f, 1.03f, 1, i => Synth("CrowdGoal", 4f, CheerSample(670 + i)));

        // Kenney, CC0
        public static AudioClip RoundWin => Take("RoundWin", 1f, 1f, 1, i => Synth("RoundWin", 1f, ChimeRunSample(new[] { 0, 4, 7, 12 }, 0.09f)));

        public static AudioClip PointsTick => Take("PointsTick", 0.95f, 1.06f, 3, i => Synth("PointsTick", 0.15f, ClackSample(300 + i)));

        public static AudioClip LevelUp => Take("LevelUp", 1f, 1f, 1, i => Synth("LevelUp", 1f, ChimeRunSample(new[] { 0, 2, 4, 7, 12 }, 0.07f)));

        public static AudioClip UiConfirm => Take("UiConfirm", 1f, 1f, 1, i => Synth("UiConfirm", 0.4f, ChimeRunSample(new[] { 7, 12 }, 0.08f)));

        public static AudioClip FallWhoosh => Take("FallWhoosh", 0.85f, 1.1f, 2, i => Synth("FallWhoosh", 0.9f, WhooshSample(900 + i)));

        public static AudioClip KnockOff => Take("KnockOff", 0.97f, 1.04f, 1, i => Synth("KnockOff", 0.6f, KnockOffSample()));

        public static AudioClip SuddenDeath => Take("SuddenDeath", 1f, 1f, 1, i => Synth("SuddenDeath", 2.2f, SuddenDeathSample()));

        public static AudioClip LockBeep => Take("LockBeep", 0.98f, 1.02f, 2, i => Synth("LockBeep", 0.09f, LockBeepSample(i)));

        public static AudioClip Ratchet => Take("Ratchet", 0.94f, 1.06f, 3, i => Synth("Ratchet", 0.08f, ClackSample(700 + i)));

        public static AudioClip WarningChime => Take("WarningChime", 1f, 1f, 1, i => Synth("WarningChime", 1.1f, WarningChimeSample));

        public static AudioClip SonarPing => Take("SonarPing", 0.98f, 1.02f, 1, i => Synth("SonarPing", 1.6f, SonarPingSample()));

        public static AudioClip RecordRewind => Take("RecordRewind", 0.95f, 1.05f, 1, i => Synth("RecordRewind", 1.1f, RecordRewindSample()));

        public static AudioClip Stamp => Take("Stamp", 0.96f, 1.04f, 1, i => Synth("Stamp", 0.3f, StampSample()));

        /// <summary>Seamless horn loop pitched by body length in m: small cars beep higher</summary>
        public static AudioClip HornLoop(float length)
        {
            int size = length < 4.15f ? 0 : length < 4.9f ? 1 : 2;
            return HornLoopOf(size);
        }

        static readonly AudioClip[] hornLoops = new AudioClip[3];
        static readonly string[] HornNames = { "Horn_Small", "Horn_Medium", "Horn_Large" };

        static AudioClip HornLoopOf(int size)
        {
            ref var clip = ref hornLoops[size];
            if (clip) return clip;
            clip = Recorded(HornNames[size]);
            if (!clip)
            {
                // no recording: two buzzy discs a minor third apart, whole cycles so it loops
                float f = size == 0 ? 480f : size == 1 ? 400f : 300f;
                clip = Synth(HornNames[size], 1f, HornLoopSample(f));
            }
            return clip;
        }

        /// <summary>A short honk: a horn loop with a press and a release</summary>
        static AudioClip Honk(int size, float seconds)
        {
            var loop = HornLoopOf(size);
            int count = Mathf.RoundToInt(seconds * Rate);
            var data = new float[count];
            var src = new float[loop.samples * loop.channels];
            bool read = loop.loadType == AudioClipLoadType.DecompressOnLoad && loop.GetData(src, 0);
            if (!read)
            {
                var horn = HornLoopSample(400f);
                return Synth("Honk" + size, seconds, t => horn(t) * Envelope(t, seconds));
            }
            int step = loop.channels;
            float rateScale = loop.frequency / (float)Rate;
            int frames = loop.samples;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float p = i * rateScale;
                int j = (int)p % frames;
                data[i] = src[j * step] * Envelope(t, seconds) * 0.9f;
            }
            var clip = AudioClip.Create("Honk" + size, count, 1, Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return clip;

            static float Envelope(float t, float length) => Mathf.Clamp01(t / 0.012f) * Mathf.Clamp01((length - t) / 0.06f);
        }

        public static AudioClip TrainHorn => Take("TrainHorn", 0.97f, 1.03f, 1, i => Honk(2, 1.3f));

        static Func<float, float> CountSample(int take)
        {
            var random = new System.Random(4100 + take);
            float low = 0f;
            return t =>
            {
                float knock = (Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 55f)
                               + Mathf.Sin(2f * Mathf.PI * 1310f * t) * Mathf.Exp(-t * 80f) * 0.5f) * 0.55f;
                low += (Noise(random) - low) * 0.5f;
                float click = low * Mathf.Exp(-t * 400f) * 0.5f;
                // small bell around 1046 Hz, upper partials die first
                float bell = Mathf.Sin(2f * Mathf.PI * 1046.5f * t) * Mathf.Exp(-t * 7f) * 0.42f
                             + Mathf.Sin(2f * Mathf.PI * 2093f * 1.003f * t) * Mathf.Exp(-t * 11f) * 0.16f
                             + Mathf.Sin(2f * Mathf.PI * 2830f * t) * Mathf.Exp(-t * 18f) * 0.09f
                             + Mathf.Sin(2f * Mathf.PI * 3920f * t) * Mathf.Exp(-t * 30f) * 0.05f;
                return SoftClip((knock + click + bell) * 1.1f) * Attack(t, 0.0008f) * Release(t, 0.5f, 0.08f);
            };
        }

        static Func<float, float> GoBoomSample()
        {
            var random = new System.Random(5150);
            float low = 0f, lower = 0f;
            return t =>
            {
                float hz = Mathf.Lerp(110f, 42f, Mathf.Clamp01(t / 0.25f));
                float boom = Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Exp(-t * 6f);
                low += (Noise(random) - low) * Mathf.Lerp(0.6f, 0.04f, Mathf.Clamp01(t / 0.3f));
                lower += (low - lower) * 0.01f;
                float air = (low - lower) * Mathf.Exp(-t * 7f) * 1.4f;
                return SoftClip(boom + air) * Attack(t, 0.001f) * Release(t, 0.9f, 0.2f);
            };
        }

        static Func<float, float> CheerSample(int seed)
        {
            var random = new System.Random(seed);
            const int Clappers = 24;
            var next = new float[Clappers];
            var level = new float[Clappers];
            for (int i = 0; i < Clappers; i++) next[i] = (float)random.NextDouble() * 0.3f;
            float roarLow = 0f, roarBand = 0f, clapLow = 0f;
            return t =>
            {
                float n = Noise(random);
                float clap = 0f;
                for (int i = 0; i < Clappers; i++)
                {
                    if (t >= next[i])
                    {
                        level[i] = 0.5f + (float)random.NextDouble() * 0.5f;
                        next[i] = t + 0.17f + (float)random.NextDouble() * 0.2f;
                    }
                    level[i] *= 0.996f;
                    clap += level[i] * level[i] * level[i];
                }
                clapLow += (n - clapLow) * 0.5f;
                float claps = (n - clapLow) * clap * 0.12f;
                roarLow += (Noise(random) - roarLow) * 0.08f;
                roarBand += (roarLow - roarBand) * 0.02f;
                float swell = Mathf.Clamp01(t / 0.4f) * (0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 0.7f * t));
                float roar = (roarLow - roarBand) * swell * 2.2f;
                return SoftClip(claps + roar) * 0.8f * Release(t, 2.6f, 1f);
            };
        }

        static Func<float, float> ChimeRunSample(int[] steps, float gap)
        {
            return t =>
            {
                float v = 0f;
                for (int i = 0; i < steps.Length; i++)
                {
                    float u = t - i * gap;
                    if (u < 0f) break;
                    float f = 523.25f * Mathf.Pow(2f, steps[i] / 12f);
                    float decay = i == steps.Length - 1 ? 4f : 9f;
                    v += (Mathf.Sin(2f * Mathf.PI * f * u) * 0.5f + Mathf.Sin(2f * Mathf.PI * f * 2.004f * u) * 0.18f
                          + Mathf.Sin(2f * Mathf.PI * f * 3.01f * u) * Mathf.Exp(-u * 20f) * 0.1f) * Mathf.Exp(-u * decay) * Attack(u, 0.003f);
                }
                return SoftClip(v * 0.6f);
            };
        }

        static Func<float, float> ClackSample(int seed)
        {
            var random = new System.Random(seed);
            float f1 = 1800f + (float)random.NextDouble() * 1400f, f2 = f1 * 1.62f;
            float low = 0f, band = 0f;
            return t =>
            {
                low += (Noise(random) - low) * 0.6f;
                band += (low - band) * 0.15f;
                float burst = (low - band) * Mathf.Exp(-t * 260f) * 1.6f;
                float ring = (Mathf.Sin(2f * Mathf.PI * f1 * t) + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.5f) * Mathf.Exp(-t * 90f) * 0.35f;
                return SoftClip(burst + ring) * Attack(t, 0.0004f);
            };
        }

        static Func<float, float> WhooshSample(int seed)
        {
            var random = new System.Random(seed);
            float low = 0f, band = 0f;
            return t =>
            {
                float k = Mathf.Clamp01(t / 0.9f);
                float open = Mathf.Lerp(0.35f, 0.04f, k);
                low += (Noise(random) - low) * open;
                band += (low - band) * open * 0.3f;
                float swell = Mathf.Sin(Mathf.PI * Mathf.Pow(k, 0.6f));
                return (low - band) * swell * 2.4f;
            };
        }

        static Func<float, float> KnockOffSample()
        {
            var thud = BumpSample();
            var chime = ChimeRunSample(new[] { 7, 12, 19 }, 0.06f);
            return t => SoftClip(thud(t) * 0.8f + (t > 0.04f ? chime(t - 0.04f) * 0.7f : 0f)) * Release(t, 0.6f, 0.1f);
        }

        static Func<float, float> SuddenDeathSample()
        {
            var random = new System.Random(6660);
            float low = 0f, drone = 0f;
            return t =>
            {
                float drums = 0f;
                foreach (float at in new[] { 0f, 0.42f })
                {
                    float u = t - at;
                    if (u < 0f) continue;
                    float hz = Mathf.Lerp(90f, 45f, Mathf.Clamp01(u / 0.3f));
                    drums += Mathf.Sin(2f * Mathf.PI * hz * u) * Mathf.Exp(-u * 5f);
                }
                low += (Noise(random) - low) * 0.2f;
                float slap = low * (Mathf.Exp(-t * 30f) + (t > 0.42f ? Mathf.Exp(-(t - 0.42f) * 30f) : 0f)) * 0.8f;
                float rise = Mathf.Lerp(1f, 1.5f, Mathf.Clamp01((t - 0.4f) / 1.6f));
                float raw = 0f;
                foreach (float f in new[] { 110f, 116.5f, 164.8f })
                    raw += Mathf.Repeat(f * rise * t, 1f) * 2f - 1f;
                drone += (raw - drone) * 0.05f;
                float swell = Mathf.Clamp01((t - 0.3f) / 1.2f) * Release(t, 2.2f, 0.5f);
                return SoftClip(drums * 0.9f + slap + drone * 0.35f * swell) * Attack(t, 0.001f) * Release(t, 2.2f, 0.2f);
            };
        }

        static Func<float, float> LockBeepSample(int take)
        {
            float f = take == 0 ? 1760f : 1720f;
            return t =>
            {
                float w = 2f * Mathf.PI * f * t;
                float chirp = 1f + 0.04f * Mathf.Exp(-t * 80f);
                float tone = Mathf.Sin(w * chirp) + Mathf.Sin(3f * w * chirp) * 0.22f + Mathf.Sin(5f * w * chirp) * 0.08f;
                return tone * 0.35f * Attack(t, 0.002f) * Release(t, 0.09f, 0.03f);
            };
        }

        static float WarningChimeSample(float t)
        {
            float v = 0f;
            (float at, float hz)[] notes = { (0f, 659.25f), (0.38f, 523.25f) };
            foreach (var (at, hz) in notes)
            {
                float u = t - at;
                if (u < 0f) continue;
                v += (Mathf.Sin(2f * Mathf.PI * hz * u) * 0.5f + Mathf.Sin(2f * Mathf.PI * hz * 2.76f * u) * Mathf.Exp(-u * 6f) * 0.2f
                      + Mathf.Sin(2f * Mathf.PI * hz * 5.4f * u) * Mathf.Exp(-u * 14f) * 0.08f) * Mathf.Exp(-u * 3.2f) * Attack(u, 0.002f);
            }
            return SoftClip(v * 0.8f) * Release(t, 1.1f, 0.2f);
        }

        static Func<float, float> SonarPingSample()
        {
            return t =>
            {
                float v = 0f;
                float[] delays = { 0f, 0.34f, 0.71f };
                float[] gains = { 1f, 0.35f, 0.14f };
                for (int i = 0; i < delays.Length; i++)
                {
                    float u = t - delays[i];
                    if (u < 0f) continue;
                    float hz = 1250f * (1f - 0.01f * i) * (1f + 0.003f * Mathf.Sin(2f * Mathf.PI * 6f * u));
                    v += (Mathf.Sin(2f * Mathf.PI * hz * u) + Mathf.Sin(2f * Mathf.PI * hz * 2.01f * u) * 0.12f / (i + 1))
                         * Mathf.Exp(-u * 5.5f) * Attack(u, 0.004f) * gains[i];
                }
                return v * 0.42f * Release(t, 1.6f, 0.2f);
            };
        }

        static Func<float, float> RecordRewindSample()
        {
            var random = new System.Random(1212);
            float low = 0f, band = 0f, phase = 0f;
            return t =>
            {
                float k = Mathf.Clamp01(t / 1.1f);
                float speed = Mathf.Lerp(0.3f, 2.2f, k * k);
                phase += 2f * Mathf.PI * 18f * speed / Rate;
                float chatter = 0.6f + 0.4f * Mathf.Sin(phase);
                low += (Noise(random) - low) * Mathf.Lerp(0.05f, 0.35f, k);
                band += (low - band) * 0.04f;
                float hiss = (low - band) * 1.6f * chatter;
                float tone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 900f, k * k) * t) * 0.25f * chatter;
                return SoftClip(hiss + tone) * Attack(t, 0.02f) * Release(t, 1.1f, 0.12f);
            };
        }

        static Func<float, float> StampSample()
        {
            var random = new System.Random(3030);
            float low = 0f, lower = 0f;
            return t =>
            {
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(150f, 80f, Mathf.Clamp01(t / 0.1f)) * t) * Mathf.Exp(-t * 28f);
                low += (Noise(random) - low) * 0.3f;
                lower += (low - lower) * 0.3f;
                float slap = lower * Mathf.Exp(-t * 60f) * 1.8f;
                return SoftClip((thump + slap) * 1.1f) * Attack(t, 0.0008f) * Release(t, 0.3f, 0.05f);
            };
        }

        static Func<float, float> HornLoopSample(float f)
        {
            float g = Mathf.Round(f * 1.1892f);
            float low = 0f;
            return t =>
            {
                float a = Mathf.Repeat(f * t, 1f) < 0.35f ? 1f : -0.55f;
                float b = Mathf.Repeat(g * t, 1f) < 0.35f ? 1f : -0.55f;
                low += (a + b - low) * 0.22f;
                return SoftClip(low * 0.6f) * 0.8f;
            };
        }
    }
}

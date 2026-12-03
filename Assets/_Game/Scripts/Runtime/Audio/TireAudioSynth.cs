using System.Threading.Tasks;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>Tyre loops for TireSoundMixer, ported from Muavin Sim's ProceduralAudio and synthesised on a background thread</summary>
    public static class TireAudioSynth
    {
        public const int SampleRate = 44100;
        // loop lengths that never line up, so layered they take a minute to repeat
        const float ScrubSeconds = 3.3f, SquealSeconds = 4.3f, SkidSeconds = 3.7f;

        static Task<float[][]> pending;
        static float[][] samples; // scrub, squeal, skid, chirp
        static AudioClip scrub, squeal, skid, chirp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Warm()
        {
            if (samples != null || pending != null) return;
            pending = Task.Run(() => new[]
            {
                TireScrub(805), TireSqueal(808), TireSkid(812), TireChirp(815),
            });
        }

        // recorded takes (name, name_1...; cut by ArtSource/Sfx/_build/cut_sfx.py) replace a layer's synth
        const int MaxTakes = 12;
        static bool looked;
        static AudioClip[] recordedScrub, recordedSqueal, recordedSkid, recordedChirps;
        static int lastChirp = -1;

        static void FindRecorded()
        {
            if (looked && !Lost(recordedScrub) && !Lost(recordedSqueal) && !Lost(recordedSkid) && !Lost(recordedChirps)) return;
            looked = true;
            recordedScrub = Takes("TireScrub");
            recordedSqueal = Takes("TireSqueal");
            recordedSkid = Takes("TireSkid");
            recordedChirps = Takes("TireChirp");
            lastChirp = -1;
        }

        // samples loaded now so a loop's random start can be set before it plays
        static AudioClip[] Takes(string name)
        {
            var list = new System.Collections.Generic.List<AudioClip>();
            var plain = SoundBank.Recorded(name);
            if (plain) list.Add(plain);
            for (int i = 1; i <= MaxTakes; i++)
            {
                var clip = SoundBank.Recorded(name + "_" + i);
                if (!clip) break;
                list.Add(clip);
            }
            foreach (var clip in list) clip.LoadAudioData();
            return list.ToArray();
        }

        // takes go Unity-null when a scene unloads
        static bool Lost(AudioClip[] takes) => takes.Length > 0 && !takes[0];

        public static AudioClip NextChirp()
        {
            FindRecorded();
            int n = recordedChirps.Length;
            if (n == 0) return chirp;
            int pick = Random.Range(0, n);
            if (n > 1 && pick == lastChirp) pick = (pick + 1 + Random.Range(0, n - 1)) % n;
            lastChirp = pick;
            return recordedChirps[pick];
        }

        /// <summary>Takes of each loop plus a chirp, once every layer has one (false until the background synthesis is done)</summary>
        public static bool TryGetTakes(out AudioClip[] scrubTakes, out AudioClip[] squealTakes, out AudioClip[] skidTakes, out AudioClip chirpClip)
        {
            Warm();
            FindRecorded();
            if (samples == null && pending != null && pending.IsCompleted)
            {
                if (pending.IsFaulted)
                {
                    Debug.LogException(pending.Exception);
                    pending = null;
                }
                else
                {
                    samples = pending.Result;
                }
            }
            // runtime clips can unload with a scene, remade from the kept samples
            if (samples != null && !scrub)
            {
                scrub = ToClip("TireScrub", samples[0]);
                squeal = ToClip("TireSqueal", samples[1]);
                skid = ToClip("TireSkid", samples[2]);
                chirp = ToClip("TireChirp", samples[3]);
            }
            scrubTakes = Or(recordedScrub, scrub);
            squealTakes = Or(recordedSqueal, squeal);
            skidTakes = Or(recordedSkid, skid);
            chirpClip = recordedChirps.Length > 0 ? recordedChirps[0] : chirp;
            return scrubTakes.Length > 0 && squealTakes.Length > 0 && skidTakes.Length > 0 && chirpClip;

            static AudioClip[] Or(AudioClip[] recorded, AudioClip synth) =>
                recorded.Length > 0 ? recorded : synth ? new[] { synth } : System.Array.Empty<AudioClip>();
        }

        public static bool TryGetClips(out AudioClip scrubClip, out AudioClip squealClip, out AudioClip skidClip, out AudioClip chirpClip)
        {
            bool ready = TryGetTakes(out var scrubs, out var squeals, out var skids, out chirpClip);
            scrubClip = scrubs.Length > 0 ? scrubs[0] : null;
            squealClip = squeals.Length > 0 ? squeals[0] : null;
            skidClip = skids.Length > 0 ? skids[0] : null;
            return ready;
        }

        static float[] WhiteNoise(int length, System.Random random)
        {
            float[] noise = new float[length];
            for (int i = 0; i < length; i++) noise[i] = (float)(random.NextDouble() * 2.0 - 1.0);
            return noise;
        }

        // low-pass run twice round the loop keeping the second lap: no jump at the wrap
        static void CircularLowPass(float[] data, float cutoffHz)
        {
            float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * cutoffHz / SampleRate);
            float state = 0f;
            float[] output = new float[data.Length];
            for (int lap = 0; lap < 2; lap++)
            {
                for (int i = 0; i < data.Length; i++)
                {
                    state += alpha * (data[i] - state);
                    output[i] = state;
                }
            }
            System.Array.Copy(output, data, data.Length);
        }

        static void CircularHighPass(float[] data, float cutoffHz)
        {
            float[] low = (float[])data.Clone();
            CircularLowPass(low, cutoffHz);
            for (int i = 0; i < data.Length; i++) data[i] -= low[i];
        }

        static float Whole(float hz, float seconds) => Mathf.Max(1f, Mathf.Round(hz * seconds)) / seconds;

        static float[] NarrowNoise(int length, float lowHz, float highHz, System.Random random)
        {
            float[] noise = WhiteNoise(length, random);
            for (int i = 0; i < 3; i++) CircularHighPass(noise, lowHz);
            for (int i = 0; i < 3; i++) CircularLowPass(noise, highHz);
            return Normalized(noise);
        }

        static float[] Wander(int length, float hz, System.Random random)
        {
            float[] wander = WhiteNoise(length, random);
            CircularLowPass(wander, hz);
            CircularLowPass(wander, hz);
            return Normalized(wander);
        }

        static float[] Normalized(float[] data)
        {
            double sum = 0.0;
            foreach (float value in data) sum += value * value;
            float scale = 1f / Mathf.Max(1e-9f, Mathf.Sqrt((float)(sum / data.Length)));
            for (int i = 0; i < data.Length; i++) data[i] *= scale;
            return data;
        }

        static float[] TireSqueal(int seed)
        {
            int length = Mathf.RoundToInt(SquealSeconds * SampleRate);
            var random = new System.Random(seed);
            float[] jitter = Wander(length, 6f, random), jitter2 = Wander(length, 6f, random);
            float[] hiss = NarrowNoise(length, 700f, 1400f, random);
            float[] flutter = Wander(length, 22f, random);
            float tone = Whole(1000f, SquealSeconds), second = Whole(1220f, SquealSeconds), slow = Whole(0.5f, SquealSeconds), beat = Whole(6.5f, SquealSeconds);
            float[] samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float a = 2f * Mathf.PI * tone * t + 2.2f * jitter[i] + 50f / slow * Mathf.Sin(2f * Mathf.PI * slow * t);
                float b = 2f * Mathf.PI * second * t + 2.2f * jitter2[i] - 40f / slow * Mathf.Sin(2f * Mathf.PI * slow * t + 2f);
                float howl = Mathf.Sin(a) + 0.12f * Mathf.Sin(2f * a + 0.7f) + 0.04f * Mathf.Sin(3f * a + 1.3f)
                             + 0.45f * (Mathf.Sin(b) + 0.1f * Mathf.Sin(2f * b));
                float grip = Mathf.Clamp(0.5f + 0.28f * flutter[i] + 0.22f * Mathf.Sin(2f * Mathf.PI * beat * t), 0.08f, 1.4f);
                samples[i] = (howl * 0.8f + hiss[i] * 0.16f) * grip;
            }
            return Finished(Thicker(samples, 1.7f), 0.95f);
        }

        static float[] TireSkid(int seed)
        {
            int length = Mathf.RoundToInt(SkidSeconds * SampleRate);
            var random = new System.Random(seed);
            float[] jitter = Wander(length, 8f, random);
            float[] roar = NarrowNoise(length, 480f, 1100f, random);
            float[] flutter = Wander(length, 28f, random);
            float tone = Whole(730f, SkidSeconds), slow = Whole(1f, SkidSeconds), beat = Whole(5.5f, SkidSeconds), chatter = Whole(20.5f, SkidSeconds);
            float[] samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float a = 2f * Mathf.PI * tone * t + 3f * jitter[i] + 35f / slow * Mathf.Sin(2f * Mathf.PI * slow * t);
                float howl = Mathf.Sin(a) + 0.25f * Mathf.Sin(2f * a + 0.3f) + 0.08f * Mathf.Sin(3f * a + 0.9f);
                float grip = Mathf.Clamp(0.45f + 0.3f * flutter[i]
                    + 0.25f * Mathf.Sin(2f * Mathf.PI * beat * t) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * chatter * t)), 0.05f, 1.5f);
                samples[i] = (howl * 0.75f + roar[i] * 0.24f) * grip;
            }
            return Finished(Thicker(samples, 1.8f), 0.95f);
        }

        static float[] TireScrub(int seed)
        {
            int length = Mathf.RoundToInt(ScrubSeconds * SampleRate);
            var random = new System.Random(seed);
            float[] grain = NarrowNoise(length, 420f, 1300f, random);
            float[] jitter = Wander(length, 5f, random);
            float[] swell = Wander(length, 10f, random);
            float tone = Whole(880f, ScrubSeconds), breath = Whole(3.5f, ScrubSeconds);
            float[] samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float whine = Mathf.Sin(2f * Mathf.PI * tone * t + 5f * jitter[i]);
                float level = Mathf.Clamp(0.7f + 0.2f * swell[i] + 0.1f * Mathf.Sin(2f * Mathf.PI * breath * t), 0.2f, 1.4f);
                samples[i] = (grain[i] * 0.8f + whine * 0.35f) * level;
            }
            return Finished(Thicker(samples, 1.5f), 0.95f);
        }

        static float[] TireChirp(int seed)
        {
            var random = new System.Random(seed);
            float seconds = 0.2f;
            int length = Mathf.RoundToInt(seconds * SampleRate);
            float[] scrape = NarrowNoise(length, 650f, 1500f, random);
            float[] samples = new float[length];
            double phase = 0.0;
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / SampleRate;
                float hz = Mathf.Lerp(1180f, 920f, t / seconds);
                phase += 2.0 * System.Math.PI * hz / SampleRate;
                float envelope = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t / 0.06f) * Mathf.Clamp01((seconds - t) / 0.02f);
                samples[i] = (Mathf.Sin((float)phase) + 0.15f * Mathf.Sin(2f * (float)phase) + scrape[i] * 0.25f) * envelope;
            }
            return Finished(Thicker(samples, 1.6f), 0.95f);
        }

        // soft clip keeps the flutter's shape but sounds denser
        static float[] Thicker(float[] samples, float drive)
        {
            float peak = 1e-6f;
            foreach (float value in samples) peak = Mathf.Max(peak, Mathf.Abs(value));
            for (int i = 0; i < samples.Length; i++) samples[i] = (float)System.Math.Tanh(drive * samples[i] / peak);
            return samples;
        }

        // DC removed and scaled to the peak, off the main thread
        static float[] Finished(float[] samples, float peakLevel)
        {
            float mean = 0f;
            foreach (float s in samples) mean += s;
            mean /= samples.Length;
            float peak = 0.0001f;
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] -= mean;
                peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
            }
            for (int i = 0; i < samples.Length; i++) samples[i] *= peakLevel / peak;
            return samples;
        }

        static AudioClip ToClip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

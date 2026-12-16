using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// Recorded engine loops (Resources/EngineRec/&lt;folder&gt;, from ArtSource/Sfx/EngineRec/prepare_engine_loops.py):
    /// the car's own folder, else its engine type's. Two rows by rpm from idle (on and off throttle), each loop levelled alone
    /// </summary>
    public sealed class EngineRecording
    {
        public sealed class Loop
        {
            public float rpm;
            public float[] samples;
            public int rate;
        }

        public Loop[] onThrottle, offThrottle;
        public float idleRpm, redlineRpm;
        public int cylinders;

        // the type packs' engines, for a folder without engine.txt: redline and cylinders, the synth follows these
        static (float redline, int cylinders) Engine(EngineSound sound) => sound switch
        {
            EngineSound.V8 => (6600f, 8),
            EngineSound.Diesel => (4300f, 4),
            EngineSound.Buzzy => (6000f, 4),
            EngineSound.V10 => (7000f, 12),
            EngineSound.Sport => (6500f, 6),
            _ => (6500f, 4),
        };

        static readonly Dictionary<string, EngineRecording> cache = new();

        /// <summary>Main thread only. The car's own folder if it is there, else the type's; null for electric.</summary>
        public static EngineRecording For(EngineSound sound, string folder = null)
        {
            if (sound == EngineSound.Electric) return null;
            return (string.IsNullOrEmpty(folder) ? null : Cached(folder, sound)) ?? Cached(sound.ToString().ToLowerInvariant(), sound);
        }

        static EngineRecording Cached(string folder, EngineSound sound)
        {
            if (cache.TryGetValue(folder, out var known)) return known;
            var made = Load(folder, sound);
            cache[folder] = made;
            return made;
        }

        static EngineRecording Load(string folder, EngineSound sound)
        {
            var clips = Resources.LoadAll<AudioClip>("EngineRec/" + folder);
            if (clips.Length == 0) return null;
            var (redline, cylinders) = Engine(sound);
            // engine.txt, written by the prep script from the take's notes: "redline 6600" and "cylinders 8"
            var info = Resources.Load<TextAsset>("EngineRec/" + folder + "/engine");
            // "seam 1": the prep script already flattened the seam (loops made after 2026-12-16)
            bool seamFlat = false;
            if (info)
                foreach (var line in info.text.Split('\n'))
                {
                    var parts = line.Trim().Split(' ');
                    if (parts.Length != 2 || !float.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out float value)) continue;
                    if (parts[0] == "redline") redline = value;
                    else if (parts[0] == "cylinders") cylinders = Mathf.Clamp(Mathf.RoundToInt(value), 1, 12);
                    else if (parts[0] == "seam") seamFlat = value > 0f;
                }
            Loop idle = null;
            var on = new List<Loop>();
            var off = new List<Loop>();
            foreach (var clip in clips)
            {
                int cut = clip.name.IndexOf('_');
                if (cut < 0 || !float.TryParse(clip.name.Substring(cut + 1), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out float rpm)) continue;
                if (clip.loadState != AudioDataLoadState.Loaded && !clip.LoadAudioData()) continue;
                var samples = new float[clip.samples * clip.channels];
                if (!clip.GetData(samples, 0)) continue;
                if (clip.channels > 1)
                {
                    var mono = new float[clip.samples];
                    for (int i = 0; i < mono.Length; i++) mono[i] = samples[i * clip.channels];
                    samples = mono;
                }
                if (!seamFlat) FlattenSeam(samples, clip.frequency, rpm);
                var loop = new Loop { rpm = rpm, samples = samples, rate = clip.frequency };
                switch (clip.name.Substring(0, cut))
                {
                    case "idle": idle = loop; break;
                    case "load": on.Add(loop); break;
                    case "off": off.Add(loop); break;
                }
            }
            if (idle == null || on.Count == 0) return null;
            on.Sort((a, b) => a.rpm.CompareTo(b.rpm));
            off.Sort((a, b) => a.rpm.CompareTo(b.rpm));
            // the idle take is thin (throttle shut, engine-sim): it sits only in the off row, and the on row's lowest
            // take is pitched down to idle under it, which gives the idle its body
            if (off.Count == 0 || idle.rpm < off[0].rpm) off.Insert(0, idle);
            return new EngineRecording
            {
                onThrottle = on.ToArray(),
                offThrottle = off.ToArray(),
                idleRpm = idle.rpm,
                redlineRpm = redline,
                cylinders = cylinders,
            };
        }

        // the prep script's seam fade (its FADE_SECONDS) was equal power, which suits unrelated sounds; head and tail here are
        // the same engine at the same point of its cycle, so the fade swelled (up to +3 dB) once every lap of the loop.
        // How alike they are is read from two cycles in a row, and the fade's head is taken down by that much
        const float SeamFadeSeconds = 0.06f;

        static void FlattenSeam(float[] s, int rate, float rpm)
        {
            int fade = Mathf.RoundToInt(SeamFadeSeconds * rate);
            int cycle = Mathf.RoundToInt(120f / Mathf.Max(rpm, 100f) * rate);
            int window = Mathf.Min(rate / 2, s.Length - fade - cycle);
            if (fade < 2 || cycle < 1 || window < cycle) return;
            double ab = 0, aa = 0, bb = 0;
            for (int i = fade; i < fade + window; i++)
            {
                double a = s[i], b = s[i + cycle];
                ab += a * b;
                aa += a * a;
                bb += b * b;
            }
            if (aa <= 0 || bb <= 0) return;
            float alike = Mathf.Clamp01((float)(ab / System.Math.Sqrt(aa * bb)));
            if (alike <= 0.01f) return;
            for (int i = 0; i < fade; i++)
            {
                float t = (float)i / fade * Mathf.PI * 0.5f;
                s[i] /= Mathf.Sqrt(1f + 2f * alike * Mathf.Sin(t) * Mathf.Cos(t));
            }
        }

        /// <summary>Playback state for one car: its own read position in every loop.</summary>
        public sealed class Player
        {
            public readonly EngineRecording bank;
            readonly double[] onPos, offPos;

            public Player(EngineRecording bank)
            {
                this.bank = bank;
                onPos = new double[bank.onThrottle.Length];
                offPos = new double[bank.offThrottle.Length];
                // cars of the same type shouldn't play in step
                var random = new System.Random();
                for (int i = 0; i < onPos.Length; i++) onPos[i] = random.NextDouble() * bank.onThrottle[i].samples.Length;
                for (int i = 0; i < offPos.Length; i++) offPos[i] = random.NextDouble() * bank.offThrottle[i].samples.Length;
            }

            /// <summary>One output sample at this rpm. pitch: extra playback rate (car depth); outRate: output sample rate.</summary>
            public float Sample(float rpm, float load, float pitch, float outRate)
            {
                float on = Row(bank.onThrottle, onPos, rpm, pitch, outRate);
                float off = Row(bank.offThrottle, offPos, rpm, pitch, outRate);
                // equal power, the two takes aren't in phase
                float t = load * Mathf.PI * 0.5f;
                return on * Mathf.Sin(t) + off * Mathf.Cos(t);
            }

            // the two loops either side of the rpm, each resampled to it, crossfaded with equal power
            static float Row(Loop[] row, double[] pos, float rpm, float pitch, float outRate)
            {
                int hi = 0;
                while (hi < row.Length && row[hi].rpm < rpm) hi++;
                if (hi == 0) return Read(row[0], ref pos[0], rpm, pitch, outRate);
                if (hi == row.Length) return Read(row[hi - 1], ref pos[hi - 1], rpm, pitch, outRate);
                int lo = hi - 1;
                float t = Mathf.InverseLerp(row[lo].rpm, row[hi].rpm, rpm) * Mathf.PI * 0.5f;
                return Read(row[lo], ref pos[lo], rpm, pitch, outRate) * Mathf.Cos(t)
                       + Read(row[hi], ref pos[hi], rpm, pitch, outRate) * Mathf.Sin(t);
            }

            /// <summary>Every read position back to a valid place (after a bad sample: a NaN position never recovers)</summary>
            public void Reset()
            {
                for (int i = 0; i < onPos.Length; i++) onPos[i] = 0.0;
                for (int i = 0; i < offPos.Length; i++) offPos[i] = 0.0;
            }

            static float Read(Loop loop, ref double pos, float rpm, float pitch, float outRate)
            {
                var s = loop.samples;
                int n = s.Length;
                // NaN fails it too: one bad rpm or pitch used to leave the position NaN, every read after it out of range
                if (!(pos >= 0.0 && pos < n)) pos = 0.0;
                int i = (int)pos;
                float f = (float)(pos - i);
                float x = s[i] + (s[(i + 1) % n] - s[i]) * f;
                // past the last take the top loop is pitched up, not further than this
                float speed = Mathf.Clamp(rpm / loop.rpm, 0.4f, 1.5f) * pitch * loop.rate / outRate;
                if (float.IsFinite(speed) && speed > 0f) pos += speed;
                if (pos >= n) pos -= n;
                return x;
            }
        }
    }
}

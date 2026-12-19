using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using UnityEngine;

namespace CarParty.Cameras.Studio
{
    /// <summary>What the game sounds like, written to a 16-bit wav on a thread of its own while a film is made. Kept to the film's
    /// clock: where no sound came (the ear moved to another camera, a hitch) there is silence, so the rest stays in step</summary>
    public sealed class FilmSound
    {
        const int HeaderBytes = 44;
        const float MaxGap = 0.15f; // s behind the clock before silence fills it

        readonly int rate;
        readonly BlockingCollection<short[]> blocks = new(512);
        readonly Thread writer;
        readonly object gate = new();
        int channels;
        long frames; // per channel, handed to the writer

        public string Path { get; }
        public bool HasSound => Interlocked.Read(ref frames) > 0;

        public FilmSound(string path, int sampleRate)
        {
            Path = path;
            rate = sampleRate;
            writer = new Thread(Write) { IsBackground = true, Name = "FilmSound" };
            writer.Start();
        }

        /// <summary>From the audio thread: a block of the mix, interleaved.</summary>
        public void Push(float[] data, int count)
        {
            if (count <= 0) return;
            var block = new short[data.Length];
            for (int i = 0; i < data.Length; i++) block[i] = (short)(Mathf.Clamp(data[i], -1f, 1f) * short.MaxValue);
            lock (gate)
            {
                if (blocks.IsAddingCompleted) return;
                if (channels == 0) channels = count;
                // the speakers changed in the middle of the film: the first layout is the file's
                if (count != channels) return;
                // the disk fell behind: lost here, filled with silence later
                if (blocks.TryAdd(block)) frames += data.Length / count;
            }
        }

        /// <summary>From the main thread: the film is <paramref name="seconds"/> long by now.</summary>
        public void KeepUp(float seconds)
        {
            lock (gate)
            {
                if (blocks.IsAddingCompleted || channels == 0 && seconds < MaxGap) return;
                long behind = (long)(seconds * (double)rate) - frames;
                if (behind < MaxGap * rate) return;
                if (channels == 0) channels = 2;
                if (blocks.TryAdd(new short[behind * channels])) frames += behind;
            }
        }

        /// <summary>No more sound; <see cref="Finish"/> waits for the file.</summary>
        public void End()
        {
            lock (gate)
                if (!blocks.IsAddingCompleted) blocks.CompleteAdding();
        }

        /// <summary>Off the main thread: true when the wav is whole.</summary>
        public bool Finish(int milliseconds) => writer.Join(milliseconds) && !failed && HasSound;

        bool failed;

        void Write()
        {
            try
            {
                using var file = File.Create(Path);
                using var w = new BinaryWriter(file);
                w.Write(new byte[HeaderBytes]);
                foreach (var block in blocks.GetConsumingEnumerable())
                {
                    var bytes = new byte[block.Length * 2];
                    Buffer.BlockCopy(block, 0, bytes, 0, bytes.Length);
                    w.Write(bytes);
                }
                int data = (int)(file.Length - HeaderBytes);
                int n = Mathf.Max(1, channels);
                file.Position = 0;
                w.Write(0x46464952);            // "RIFF"
                w.Write(data + HeaderBytes - 8);
                w.Write(0x45564157);            // "WAVE"
                w.Write(0x20746D66);            // "fmt "
                w.Write(16);
                w.Write((short)1);
                w.Write((short)n);
                w.Write(rate);
                w.Write(rate * n * 2);
                w.Write((short)(n * 2));
                w.Write((short)16);
                w.Write(0x61746164);            // "data"
                w.Write(data);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                failed = true;
                End();
            }
        }
    }

    /// <summary>On the AudioListener while a film is made: hands the finished mix to <see cref="FilmSound"/>.</summary>
    public sealed class FilmSoundTap : MonoBehaviour
    {
        public volatile FilmSound Sound;

        void OnAudioFilterRead(float[] data, int channels) => Sound?.Push(data, channels);
    }
}

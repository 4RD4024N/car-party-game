using System.Diagnostics;
using System.IO;
using CarParty.Cameras.Studio;
using NUnit.Framework;

namespace CarParty.Tests
{
    public class FilmSoundTests
    {
        static string Folder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "carparty film sound");
            Directory.CreateDirectory(folder);
            return folder;
        }

        // a second and a half of tone in stereo, then nothing until three seconds
        static string Record()
        {
            string path = Path.Combine(Folder(), "sound.wav");
            var sound = new FilmSound(path, 48000);
            var block = new float[2048];
            for (int n = 0; n < 72; n++)
            {
                for (int i = 0; i < block.Length; i++) block[i] = UnityEngine.Mathf.Sin((n * 1024 + i / 2) * 0.06f) * 0.5f;
                sound.Push(block, 2);
            }
            sound.KeepUp(3f);
            sound.End();
            Assert.IsTrue(sound.Finish(5000));
            return path;
        }

        [Test]
        public void Wav_IsAsLongAsTheFilm_WithSilenceWhereNoSoundCame()
        {
            var bytes = File.ReadAllBytes(Record());
            Assert.AreEqual(44 + 3 * 48000 * 4, bytes.Length);
            Assert.AreEqual((byte)'R', bytes[0]);
            Assert.AreEqual(2, System.BitConverter.ToInt16(bytes, 22));
            Assert.AreEqual(48000, System.BitConverter.ToInt32(bytes, 24));
            Assert.AreEqual(bytes.Length - 44, System.BitConverter.ToInt32(bytes, 40));
            Assert.AreEqual(0, System.BitConverter.ToInt16(bytes, bytes.Length - 2));
        }

        [Test]
        public void Film_GetsTheSound()
        {
            if (!StudioRecorder.Available) Assert.Ignore("no ffmpeg here");
            string wav = Record(), film = Path.Combine(Folder(), "film.mp4"), target = film + ".part";
            Run($"-nostdin -y -loglevel error -f lavfi -i color=c=red:s=64x64:r=30:d=2 -c:v libx264 -pix_fmt yuv420p \"{film}\"");
            Run(StudioRecorder.SoundArguments(film, wav, target));
            Assert.Greater(new FileInfo(target).Length, new FileInfo(film).Length);
            // fails unless there is an audio stream to take
            Run($"-nostdin -loglevel error -i \"{target}\" -map 0:v:0 -map 0:a:0 -f null -");
        }

        static void Run(string arguments)
        {
            using var p = Process.Start(new ProcessStartInfo { FileName = StudioRecorder.Ffmpeg, Arguments = arguments, UseShellExecute = false, CreateNoWindow = true });
            Assert.IsTrue(p.WaitForExit(20000));
            Assert.AreEqual(0, p.ExitCode);
        }
    }
}

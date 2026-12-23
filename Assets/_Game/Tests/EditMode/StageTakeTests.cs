using System.Collections.Generic;
using System.IO;
using CarParty.Cameras.Studio;
using CarParty.Cars;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class StageTakeTests
    {
        static StageTake Drive(int steps = 50)
        {
            var samples = new StageSample[steps];
            for (int i = 0; i < steps; i++)
                samples[i] = new StageSample
                {
                    Time = i * 0.02f, Position = new Vector3(0f, 0f, i), Velocity = Vector3.forward * 50f, Rotation = Quaternion.Euler(0f, i, 0f),
                    Input = new CarInputState(1f, 0.5f, i > 25, false),
                };
            return new StageTake(samples, 0.6f, CarHandling.Drift);
        }

        static List<StagePart> RoundTrip(params StagePart[] parts)
        {
            using var stream = new MemoryStream();
            StageFile.Write(stream, parts);
            stream.Position = 0;
            return StageFile.Read(stream);
        }

        [Test]
        public void At_GoesBetweenSteps_AndHoldsTheEnds()
        {
            var take = Drive();
            Assert.AreEqual(10.5f, take.At(0.21f).Position.z, 0.01f);
            Assert.AreEqual(0f, take.At(-5f).Position.z);
            Assert.AreEqual(49f, take.At(99f).Position.z);
        }

        [Test]
        public void At_ARespawn_IsNotFlownAcross()
        {
            var take = Drive();
            for (int i = 25; i < take.Samples.Length; i++) take.Samples[i].Position.x = 500f;
            Assert.AreEqual(0f, take.At(24.5f * 0.02f).Position.x);
            Assert.AreEqual(500f, take.At(25.5f * 0.02f).Position.x);
        }

        [Test]
        public void File_KeepsDrivesSpotsAndLooks_AndASharedTakeOnce()
        {
            var take = Drive();
            var look = new CarVisuals.Look { model = 3, rimColor = -1, hat = 2, color = Color.red, finish = PaintFinish.Matte, plate = "34FB2026" };
            var read = RoundTrip(new StagePart { Take = take, Delay = 1.5f, Look = look }, new StagePart { Take = take },
                new StagePart { Position = new Vector3(1f, 2f, 3f), Rotation = Quaternion.Euler(0f, 90f, 0f), RideHeight = 0.5f });
            Assert.AreEqual(3, read.Count);
            Assert.AreSame(read[0].Take, read[1].Take);
            Assert.AreEqual(take.Duration, read[0].Take.Duration);
            Assert.AreEqual(CarHandling.Drift, read[0].Take.Handling);
            Assert.IsTrue(read[0].Take.Samples[30].Input.Equals(take.Samples[30].Input));
            Assert.AreEqual(1.5f, read[0].Delay);
            Assert.AreEqual(look, read[0].Look);
            Assert.IsNull(read[2].Take);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), read[2].Position);
        }

        [Test]
        public void File_KeepsTheHour()
        {
            using var stream = new MemoryStream();
            StageFile.Write(stream, new StagePart[0], 2);
            stream.Position = 0;
            Assert.AreEqual(0, StageFile.Read(stream, out int hour).Count);
            Assert.AreEqual(2, hour);
        }

        [Test]
        public void File_CutShort_IsRefused()
        {
            using var stream = new MemoryStream();
            StageFile.Write(stream, new[] { new StagePart { Take = Drive() } });
            using var cut = new MemoryStream(stream.ToArray(), 0, (int)stream.Length / 2);
            Assert.Throws<EndOfStreamException>(() => StageFile.Read(cut));
        }
    }
}

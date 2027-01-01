using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CarParty.Cars;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>
    /// The road setup (<see cref="SimCarProfile.Plant"/>) beside the same car without it: every car by its physics alone on a flat
    /// plain, no play mode. Numbers go to Recordings/CarBalance/planted.txt.
    /// </summary>
    public class PlantedHandlingTests
    {
        const string Folder = "Recordings/CarBalance";
        const float Dt = CarBench.Dt;

        struct Feel
        {
            public float zeroToHundred, stop, slowG, fastG, fastSlide, heldG, heldSlide, catchTime, catchSwing, brakeTurn, brakeSlide, keysSlide, flickSlide, turnIn, tilt, handSlide;
        }

        static Feel Measure(CarModelLibrary.Entry entry, bool planted)
        {
            var feel = new Feel();
            void Run(Action<CarBench.Rig> drive)
            {
                using var rig = new CarBench.Rig(entry, planted);
                drive(rig);
                feel.tilt = Mathf.Max(feel.tilt, rig.tilt);
            }
            Run(rig =>
            {
                while (rig.time < 15f && rig.Speed < 100f / 3.6f) rig.Step(1f, 0f);
                feel.zeroToHundred = rig.time;
            });
            Run(rig =>
            {
                rig.Launch(100f / 3.6f);
                while (rig.time < 8f && rig.Speed > 0.6f)
                {
                    rig.Step(-1f, 0f);
                    feel.stop += rig.FlatSpeed * Dt;
                }
            });
            // the wheel held: 80 and 120 km/h
            Run(rig =>
            {
                rig.Launch(22f);
                while (rig.time < 1f) rig.Step(rig.FlatSpeed < 22f ? 0.6f : 0f, 1f);
                while (rig.time < 2.5f) feel.slowG += rig.Step(rig.FlatSpeed < 22f ? 0.6f : 0f, 1f) * Dt / 1.5f;
            });
            Run(rig =>
            {
                rig.Launch(33f);
                while (rig.time < 0.7f) rig.Step(1f, 1f);
                while (rig.time < 1.2f)
                {
                    feel.fastG += rig.Step(1f, 1f) * Dt / 0.5f;
                    feel.fastSlide = Mathf.Max(feel.fastSlide, rig.Slide);
                }
            });
            // 120 km/h, 8 degrees sideways, the wheel straight: what holds the car while nobody steers
            Run(rig =>
            {
                rig.Launch(33f, 8f);
                while (rig.time < 0.1f) feel.heldG += Mathf.Abs(rig.Step(0f, 0f)) * Dt / 0.1f;
                while (rig.time < 1.5f) { rig.Step(0f, 0f); if (rig.time > 0.3f) feel.heldSlide = Mathf.Max(feel.heldSlide, rig.Slide); }
            });
            // 100 km/h, 22 degrees sideways, opposite lock until it is straight: how long, and how far it swings over
            Run(rig =>
            {
                rig.Launch(28f, 22f);
                feel.catchTime = 3f;
                bool caught = false;
                while (rig.time < 3f)
                {
                    rig.Step(0.3f, caught ? 0f : -1f);
                    if (!caught && rig.SignedSlide < 6f) { caught = true; feel.catchTime = rig.time; }
                    if (caught) feel.catchSwing = Mathf.Max(feel.catchSwing, -rig.SignedSlide);
                }
            });
            // 110 km/h, full brake and full wheel for a second: how far it comes round
            Run(rig =>
            {
                rig.Launch(30f);
                float from = rig.Heading;
                while (rig.time < 1f)
                {
                    rig.Step(-1f, 1f);
                    feel.brakeSlide = Mathf.Max(feel.brakeSlide, rig.Slide);
                }
                feel.brakeTurn = Mathf.DeltaAngle(from, rig.Heading);
            });
            Run(rig =>
            {
                rig.Launch(25f);
                while (rig.time < 2.5f)
                {
                    rig.Step(1f, 1f);
                    feel.keysSlide = Mathf.Max(feel.keysSlide, rig.Slide);
                }
            });
            Run(rig =>
            {
                rig.Launch(30f);
                while (rig.time < 3f)
                {
                    rig.Step(1f, rig.time < 0.6f ? 1f : rig.time < 1.3f ? -1f : 0f);
                    feel.flickSlide = Mathf.Max(feel.flickSlide, rig.Slide);
                }
            });
            // 65 km/h, the handbrake pulled into a bend: the rear still goes when asked
            Run(rig =>
            {
                rig.Launch(18f);
                while (rig.time < 1f)
                {
                    rig.Step(0f, 1f, true);
                    feel.handSlide = Mathf.Max(feel.handSlide, rig.Slide);
                }
            });
            Run(rig =>
            {
                rig.Launch(25f);
                var yaws = new List<float>();
                while (rig.time < 1.2f)
                {
                    rig.Step(rig.FlatSpeed < 25f ? 0.5f : 0f, 1f);
                    yaws.Add(rig.Yaw);
                }
                float most = yaws.Max();
                feel.turnIn = (yaws.FindIndex(y => y >= most * 0.67f) + 1) * Dt;
            });
            return feel;
        }

        [Test]
        public void HoldsTheRoadAndStops()
        {
            var text = new StringBuilder("car                 0-100 | stop m | 80 held g | 120 held g slide | 120 let go g slide | caught s swing | brake+wheel deg slide | keys slide | flick | turn-in | tilt | handbrake slide\n");
            var pairs = new List<(string name, Feel was, Feel now)>();
            CarBench.OnPlain(library =>
            {
                for (int i = 0; i < library.Count; i++) pairs.Add((library[i].displayName, Measure(library[i], false), Measure(library[i], true)));
            });
            string Line(string name, Feel f) => string.Format(CultureInfo.InvariantCulture,
                "{0,-18} {1,6:0.00} | {2,6:0.0} | {3,9:0.00} | {4,10:0.00} {5,5:0} | {6,12:0.00} {7,5:0} | {8,8:0.00} {9,5:0} | {10,15:0} {11,5:0} | {12,10:0} | {13,5:0} | {14,7:0.00} | {15,4:0} | {16,4:0}\n",
                name, f.zeroToHundred, f.stop, f.slowG, f.fastG, f.fastSlide, f.heldG, f.heldSlide, f.catchTime, f.catchSwing, f.brakeTurn, f.brakeSlide, f.keysSlide, f.flickSlide, f.turnIn, f.tilt, f.handSlide);
            foreach (var (name, was, now) in pairs) text.Append(Line(name, was)).Append(Line("  planted", now));
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "planted.txt"), text.ToString());
            TestContext.WriteLine(text);

            var wrong = new StringBuilder();
            foreach (var (name, was, now) in pairs)
            {
                void Check(bool right, string what) { if (!right) wrong.Append(name).Append(": ").Append(what).Append('\n'); }
                Check(now.stop < was.stop * 0.8f, "should stop much shorter");
                Check(now.heldG > was.heldG * 1.2f, "should hold with the wheel let go");
                Check(now.slowG > was.slowG * 0.85f && now.slowG < was.slowG * 1.35f, "should take about the same bend");
                Check(now.keysSlide < Mathf.Max(15f, was.keysSlide + 2f), "looser with everything held");
                Check(now.handSlide > 15f, "the handbrake should still bring the rear round");
                Check(Mathf.Abs(now.zeroToHundred - was.zeroToHundred) < 0.35f, "should pull away as before");
                Check(now.tilt < 20f, "tips over");
            }
            Assert.That(wrong.ToString(), Is.Empty);
        }

        // CarHandling.Agile goes on top (bomb carrier, king): the most grip a car ever has
        [Test]
        public void TheAgileOnesStayOnTheirWheels()
        {
            var wrong = new StringBuilder();
            CarBench.OnPlain(library =>
            {
                for (int i = 0; i < library.Count; i++)
                    foreach (float speed in new[] { 15f, 25f, 35f })
                    {
                        using var rig = new CarBench.Rig(library[i], true, p =>
                        {
                            p.tireFriction *= 1.25f;
                            p.steeredWheelGrip *= 1.1f;
                            p.steerLateralAccel *= 1.4f;
                            p.yawRateLowSpeed *= 1.3f;
                            p.yawRateHighSpeed *= 1.45f;
                            p.corneringAssist += 0.25f;
                        });
                        rig.Launch(speed);
                        while (rig.time < 3f) rig.Step(1f, rig.time < 1.2f ? 1f : -1f);
                        if (rig.tilt > 25f) wrong.Append(library[i].displayName).Append($" at {speed * 3.6f:0} km/h leans {rig.tilt:0}\n");
                    }
            });
            Assert.That(wrong.ToString(), Is.Empty);
        }
    }
}

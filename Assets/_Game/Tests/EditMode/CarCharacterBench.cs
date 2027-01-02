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
    /// How far apart the cars drive (<see cref="RoadCharacter"/>), and that none of them wins every race for it: each car's ways in a bend,
    /// and the best lap it can do of one twisting course. Table: Recordings/CarBalance/character.txt.
    /// </summary>
    public class CarCharacterBench
    {
        const float Dt = CarBench.Dt;
        static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Recordings/CarBalance"));

        public struct Ways
        {
            public string name;
            /// <summary>g in a held bend at 80 and 120 km/h.</summary>
            public float slowG, fastG;
            /// <summary>Degrees the front tyres slip more than the rear ones in it: + the nose runs wide, - the tail does.</summary>
            public float push;
            /// <summary>Full gas in a 65 km/h bend: turning rate against the same bend without, and the slide it ends in.</summary>
            public float gasTurn, gasSlide;
            /// <summary>The gas let go in a 100 km/h bend: turning rate against before, and the slide.</summary>
            public float liftTurn, liftSlide;
            /// <summary>s until the car turns; the lean of its body (degrees); m from 100 to 0; s to 100.</summary>
            public float answer, lean, stop, zeroToHundred;
            public float lap, lapPace, lapSlide;

            public override string ToString() => string.Format(CultureInfo.InvariantCulture,
                "{0,-12} {1,5:0.00} {2,5:0.00} | {3,5:0.0} | {4,5:0} {5,4:0} | {6,5:0} {7,4:0} | {8,5:0.00} {9,5:0.0} | {10,5:0.0} {11,5:0.00} | {12,6:0.00} {13,4:0.00} {14,3:0}",
                name, slowG, fastG, push, gasTurn, gasSlide, liftTurn, liftSlide, answer, lean, stop, zeroToHundred, lap, lapPace, lapSlide);
        }

        public const string Header = "car            80g  120g |  push | gas: turn% slide | lift: turn% slide | answer lean | stop  0-100 |    lap pace slide";

        public static Ways Measure(CarModelLibrary.Entry entry)
        {
            var ways = new Ways { name = entry.displayName };
            void Run(Action<CarBench.Rig> drive) { using var rig = new CarBench.Rig(entry, true); drive(rig); }
            static float Hold(CarBench.Rig rig, float speed) => rig.FlatSpeed < speed ? 0.6f : 0.15f;

            Run(rig =>
            {
                while (rig.time < 15f && rig.Speed < 100f / 3.6f) rig.Step(1f, 0f);
                ways.zeroToHundred = rig.time;
            });
            Run(rig =>
            {
                rig.Launch(100f / 3.6f);
                while (rig.time < 8f && rig.Speed > 0.6f) { rig.Step(-1f, 0f); ways.stop += rig.FlatSpeed * Dt; }
            });
            Run(rig =>
            {
                rig.Launch(22f);
                var yaws = new List<float>();
                while (rig.time < 1f) { rig.Step(Hold(rig, 22f), 1f); yaws.Add(rig.Yaw); }
                float settled = yaws.Skip(yaws.Count - 10).Average();
                ways.answer = (yaws.FindIndex(y => y >= settled * 0.7f) + 1) * Dt;
                while (rig.time < 2f)
                {
                    ways.slowG += rig.Step(Hold(rig, 22f), 1f) * Dt;
                    ways.lean = Mathf.Max(ways.lean, Vector3.Angle(rig.car.transform.up, Vector3.up));
                    float front = 0f, rear = 0f;
                    foreach (var wheel in rig.sim.Wheels) if (wheel.IsSteerable) front += Mathf.Abs(wheel.SlipAngle) / 2f; else rear += Mathf.Abs(wheel.SlipAngle) / 2f;
                    ways.push += (front - rear) * Dt;
                }
            });
            Run(rig =>
            {
                rig.Launch(33f);
                while (rig.time < 0.7f) rig.Step(Hold(rig, 33f), 1f);
                while (rig.time < 1.4f) ways.fastG += rig.Step(Hold(rig, 33f), 1f) * Dt / 0.7f;
            });
            Run(rig =>
            {
                rig.Launch(18f);
                while (rig.time < 1f) rig.Step(Hold(rig, 18f), 1f);
                float before = rig.Yaw * rig.FlatSpeed;
                while (rig.time < 2.2f) { rig.Step(1f, 1f); ways.gasSlide = Mathf.Max(ways.gasSlide, rig.Slide); }
                ways.gasTurn = (rig.Yaw * rig.FlatSpeed / before - 1f) * 100f;
            });
            Run(rig =>
            {
                rig.Launch(28f);
                while (rig.time < 1f) rig.Step(Hold(rig, 28f), 0.8f);
                float before = rig.Yaw, most = 0f;
                while (rig.time < 1.8f) { rig.Step(0f, 0.8f); most = Mathf.Max(most, rig.Yaw); ways.liftSlide = Mathf.Max(ways.liftSlide, rig.Slide); }
                ways.liftTurn = (most / before - 1f) * 100f;
            });
            return ways;
        }

        // ---- the lap ----

        const float Spacing = 1f;
        static List<Vector3> line;
        static List<float> radius;

        static void LayCourse()
        {
            if (line != null) return;
            line = new List<Vector3>();
            radius = new List<float>();
            Vector3 at = CarBench.Origin;
            float heading = 0f;
            void Go(float length, float turn)
            {
                int steps = Mathf.RoundToInt(length / Spacing);
                for (int i = 0; i < steps; i++)
                {
                    line.Add(at);
                    radius.Add(turn == 0f ? float.MaxValue : length / (Mathf.Abs(turn) * Mathf.Deg2Rad));
                    heading += turn / steps;
                    at += Quaternion.Euler(0f, heading, 0f) * Vector3.forward * Spacing;
                }
            }
            void Bend(float r, float turn) => Go(r * Mathf.Abs(turn) * Mathf.Deg2Rad, turn);
            Go(110f, 0f); Bend(18f, -150f); Go(70f, 0f); Bend(30f, 90f); Bend(30f, -90f); Go(140f, 0f);
            Bend(75f, 90f); Go(60f, 0f); Bend(45f, 120f); Go(50f, 0f); Bend(24f, -90f); Go(170f, 0f);
        }

        /// <summary>The best of a few laps, each braking later and carrying more into the bends, that stay on a 10 m road.</summary>
        public static void Lap(CarModelLibrary.Entry entry, ref Ways ways)
        {
            LayCourse();
            ways.lap = float.MaxValue;
            foreach (float pace in new[] { 0.76f, 0.86f, 0.96f, 1.06f })
            {
                float time = Drive(entry, ways, pace, out float slide);
                if (time < ways.lap) (ways.lap, ways.lapPace, ways.lapSlide) = (time, pace, slide);
            }
        }

        static float Drive(CarModelLibrary.Entry entry, Ways ways, float pace, out float slide)
        {
            slide = 0f;
            float brakes = 27.8f * 27.8f / (2f * ways.stop) * 0.8f * pace;
            var limit = new float[line.Count];
            for (int i = line.Count - 1; i >= 0; i--)
            {
                float g = (radius[i] < 60f ? ways.slowG : ways.fastG) * 9.81f;
                limit[i] = radius[i] > 1e6f ? 90f : Mathf.Sqrt(g * pace * radius[i]);
                if (i < line.Count - 1) limit[i] = Mathf.Min(limit[i], Mathf.Sqrt(limit[i + 1] * limit[i + 1] + 2f * brakes * Spacing));
            }
            using var rig = new CarBench.Rig(entry, true);
            // a car that answers late is turned in early
            float early = 0.42f + Mathf.Max(0f, ways.answer - 0.18f) * 1.5f;
            int at = 0;
            while (rig.time < 60f)
            {
                Vector3 here = rig.body.position;
                here.y = line[0].y;
                while (at < line.Count - 2 && (line[at + 1] - here).sqrMagnitude <= (line[at] - here).sqrMagnitude) at++;
                if (at >= line.Count - 3) return rig.time;
                if ((line[at] - here).magnitude > 5f) return float.MaxValue;
                float speed = rig.FlatSpeed;
                int ahead = Mathf.Min(line.Count - 1, at + Mathf.RoundToInt(Mathf.Clamp(speed * early, 5f, 22f)));
                Vector3 way = rig.body.linearVelocity;
                way.y = 0f;
                if (way.magnitude < 3f) way = rig.car.transform.forward;
                // by where it is going as much as where it points: on opposite lock when the tail is out, as a player would
                Vector3 nose = Vector3.Slerp(rig.car.transform.forward, way.normalized, 0.5f);
                float steer = Mathf.Clamp(Vector3.SignedAngle(nose, line[ahead] - here, Vector3.up) / (11f * Mathf.Max(1f, ways.answer / 0.18f)), -1f, 1f);
                float over = speed - limit[Mathf.Min(line.Count - 1, at + Mathf.RoundToInt(speed * 0.06f))];
                float gas = over > 0.6f ? -Mathf.Clamp01(over * 0.5f) : over > 0f ? 0f : Mathf.Clamp01(-over * 0.8f);
                if (rig.Slide > 12f && gas > 0f) gas *= 0.4f;
                slide = Mathf.Max(slide, rig.Slide);
                rig.Step(gas, steer);
            }
            return float.MaxValue;
        }

        public static string Table(IEnumerable<Ways> cars)
        {
            var all = cars.ToList();
            var text = new StringBuilder(Header).Append('\n');
            foreach (var w in all) text.Append(w).Append('\n');
            return text.ToString();
        }

        [Test]
        public void EachCarHasItsOwnWay_AndNoneOwnsTheRoad()
        {
            var cars = new Dictionary<string, Ways>();
            CarBench.OnPlain(library =>
            {
                for (int i = 0; i < library.Count; i++)
                {
                    var ways = Measure(library[i]);
                    Lap(library[i], ref ways);
                    cars[ways.name] = ways;
                }
            });
            Directory.CreateDirectory(Folder);
            string table = Table(cars.Values);
            File.WriteAllText(Path.Combine(Folder, "character.txt"), table);
            TestContext.WriteLine(table);

            var wrong = new StringBuilder();
            void Check(bool right, string what) { if (!right) wrong.Append(what).Append('\n'); }
            foreach (var w in cars.Values)
            {
                Check(w.gasSlide < 40f, $"{w.name} goes round on full gas in a slow bend ({w.gasSlide:0})");
                Check(w.liftSlide < 25f, $"{w.name} goes round when the gas is let go ({w.liftSlide:0})");
                Check(w.lap < 60f, $"{w.name} cannot be driven round the course");
            }
            foreach (string name in new[] { "Mk5", "Misket", "Afacan" }) Check(cars[name].gasTurn < 0f, $"front-driven {name} should run wide on the gas");
            foreach (string name in new[] { "Korsan", "Yağız", "Doru", "S13" }) Check(cars[name].gasTurn > 15f, $"{name} should tuck in on the gas");
            foreach (string name in new[] { "992", "Samyeli", "Afacan" }) Check(cars[name].liftTurn > 40f, $"{name}'s tail should help it round off the gas");
            foreach (string name in new[] { "L300", "Kervan", "Tufan", "Yörük" })
            {
                Check(cars[name].liftTurn < 32f, $"heavy {name} should stay calm off the gas");
                Check(cars[name].answer > cars["Misket"].answer + 0.07f, $"heavy {name} should answer later than the Misket");
            }
            foreach (string name in new[] { "Formula", "Küheylan", "Countach" }) Check(cars[name].fastG > cars[name].slowG * 1.08f, $"{name} should grip more with speed");
            float[] laps = cars.Values.Select(w => w.lap).ToArray(), grips = cars.Values.Select(w => w.fastG).ToArray();
            Check(grips.Max() > grips.Min() * 1.35f, "the cars take a fast bend too much alike");
            Check(laps.Max() < laps.Min() * 1.18f, $"too far apart on a lap: {laps.Min():0.0} to {laps.Max():0.0} s");
            Assert.That(wrong.ToString(), Is.Empty);
        }
    }
}

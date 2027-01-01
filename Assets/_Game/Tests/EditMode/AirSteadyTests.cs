using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CarParty.Cars;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    /// <summary>
    /// Cars thrown off the ground, as elsewhere and as in the races (<see cref="AirSteady"/>): ramps, a bank, weapons, and lying on the
    /// roof. By the physics alone: CarController's kerb limits, keys in the air and 3 s flip are not in it. Recordings/CarBalance/air.txt.
    /// </summary>
    public class AirSteadyTests
    {
        static readonly string[] Cars = { "Mk5", "L300", "Misket", "Korsan", "Formula", "Bozkır" };

        sealed class Tally
        {
            public int runs, over, stuck;
            public float peak, air, most;
            public float back; // s until it is on its wheels for good, summed (8 at most)
        }

        static void Fly(CarBench.Rig rig, AirSteady steady, Tally tally, float throttle = 1f)
        {
            float rest = CarBench.Origin.y, top = 0f, air = 0f, good = 0f, upright = 8f;
            bool wentOver = false;
            float floor = rig.body.worldCenterOfMass.y - rest;
            for (float t = 0f; t < 8f; t += CarBench.Dt)
            {
                rig.before = () => steady?.Step(rig.body, rig.sim.GroundedCount, 0f, 1f, ~0, CarBench.Dt);
                rig.Step(throttle, 0f);
                float up = rig.car.transform.up.y;
                top = Mathf.Max(top, rig.body.worldCenterOfMass.y - rest - floor);
                if (rig.sim.GroundedCount == 0) air += CarBench.Dt;
                wentOver |= up < 0.3f;
                good = up > 0.8f && rig.sim.GroundedCount >= 3 ? good + CarBench.Dt : 0f;
                if (good == 0f) upright = 8f;
                else if (upright == 8f) upright = t;
                // off the obstacle, down and driving: nothing more to see
                if (t > 2f && good > 1f) break;
            }
            tally.runs++;
            if (wentOver) tally.over++;
            if (upright >= 7.5f) tally.stuck++;
            tally.peak += top;
            tally.most = Mathf.Max(tally.most, top);
            tally.air += air;
            tally.back += upright;
        }

        static GameObject Wedge(float length, float height, float width, float side, float ahead)
        {
            float w = width * 0.5f;
            var mesh = new Mesh
            {
                vertices = new Vector3[] { new(-w, 0, 0), new(w, 0, 0), new(-w, height, length), new(w, height, length), new(-w, 0, length), new(w, 0, length) },
                triangles = new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5, 0, 4, 2, 1, 3, 5, 0, 1, 4, 1, 5, 4 },
            };
            mesh.RecalculateNormals();
            var wedge = new GameObject("Wedge") { hideFlags = HideFlags.DontSave };
            wedge.transform.position = CarBench.Origin + new Vector3(side, 0f, ahead);
            var hull = wedge.AddComponent<MeshCollider>();
            hull.convex = true;
            hull.sharedMesh = mesh;
            return wedge;
        }

        // as CarController.ApplyBlast
        static void Blast(CarBench.Rig rig, Vector3 local, Vector3 push, float keep, bool weighed)
        {
            if (weighed) push *= AirSteady.MassShare(rig.body.mass);
            rig.body.linearVelocity = rig.body.linearVelocity * keep + push;
            Vector3 arm = rig.car.transform.TransformPoint(local) - rig.body.worldCenterOfMass;
            Vector3 up = rig.car.transform.up, spin = Vector3.ClampMagnitude(Vector3.Cross(arm, push) * 0.12f, 4f);
            Vector3 yaw = up * Vector3.Dot(spin, up);
            rig.body.angularVelocity += yaw + Vector3.ClampMagnitude(spin - yaw, 1.4f);
        }

        static Dictionary<string, Tally> Measure(bool steady)
        {
            var found = new Dictionary<string, Tally>();
            CarBench.OnPlain(library =>
            {
                for (int i = 0; i < library.Count; i++)
                {
                    var entry = library[i];
                    if (Array.IndexOf(Cars, entry.displayName) < 0) continue;
                    void Run(string what, Action<CarBench.Rig> start, GameObject ground = null, float throttle = 1f)
                    {
                        if (!found.TryGetValue(what, out var tally)) found[what] = tally = new Tally();
                        try
                        {
                            using var rig = new CarBench.Rig(entry, true);
                            start(rig);
                            Fly(rig, steady ? new AirSteady() : null, tally, throttle);
                        }
                        finally { if (ground) Object.DestroyImmediate(ground); }
                    }
                    foreach (float speed in new[] { 25f, 35f, 45f })
                    {
                        Run("combat ramp", r => r.Launch(speed), Wedge(8f, 1.4f, 9f, 0f, 15f));
                        Run("ramp, one side", r => r.Launch(speed), Wedge(8f, 1.4f, 4f, 2.1f, 15f));
                        Run("steep bank", r => r.Launch(speed), Wedge(5f, 2.3f, 30f, 0f, 15f));
                        Run("bank, one side", r => r.Launch(speed), Wedge(5f, 2.3f, 6f, 3.1f, 15f));
                    }
                    var random = new System.Random(7);
                    float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
                    for (int n = 0; n < 8; n++)
                    {
                        float speed = R(15f, 32f), angle = R(0f, Mathf.PI * 2f);
                        var at = new Vector3(R(-0.9f, 0.9f), 0.1f, R(-2f, 2f));
                        var away = new Vector3(-at.x, 0f, -at.z).normalized;
                        Run("mine", r => { r.Launch(speed); Blast(r, at, away * (steady ? 3.5f : 3f) + Vector3.up * (steady ? 5.8f : 9f), 0.45f, steady); });
                        var side = new Vector3(Mathf.Cos(angle) * 0.9f, R(0.3f, 0.8f), Mathf.Sin(angle) * 2f);
                        var along = new Vector3(-side.x, 0f, -side.z).normalized;
                        Run("rocket", r => { r.Launch(speed); Blast(r, side, along * (steady ? 7f : 6f) + Vector3.up * (steady ? 4.8f : 7f), 0.5f, steady); });
                        Run("leader rocket", r =>
                        {
                            r.Launch(speed);
                            Blast(r, side, along * (steady ? 7f : 6f) + Vector3.up * (steady ? 4.8f : 7f), 0.5f, steady);
                            r.body.linearVelocity = r.body.linearVelocity * 0.25f + Vector3.up * (steady ? 3.5f : 5f);
                        });
                    }
                    foreach (float roll in new[] { 90f, 150f, 180f, -100f })
                        Run("lying over, 50 km/h", r =>
                        {
                            r.body.position += Vector3.up * 1.2f;
                            r.body.rotation = Quaternion.Euler(0f, 0f, roll);
                            r.car.transform.SetPositionAndRotation(r.body.position, r.body.rotation);
                            Physics.SyncTransforms();
                            r.Launch(14f);
                        });
                }
            });
            return found;
        }

        [Test]
        public void RacesKeepCarsLowAndOnTheirWheels()
        {
            var was = Measure(false);
            var now = Measure(true);
            var text = new StringBuilder("                      runs | went over | still over at 8 s | height m (most) | s in the air | s until it drives\n");
            string Line(string name, Tally t) => string.Format(CultureInfo.InvariantCulture, "{0,-22} {1,3} | {2,9} | {3,17} | {4,8:0.0} ({5:0.0}) | {6,12:0.0} | {7,8:0.0}\n",
                name, t.runs, t.over, t.stuck, t.peak / t.runs, t.most, t.air / t.runs, t.back / t.runs);
            foreach (var pair in was) text.Append(Line(pair.Key, pair.Value)).Append(Line("  races", now[pair.Key]));
            Directory.CreateDirectory("Recordings/CarBalance");
            File.WriteAllText("Recordings/CarBalance/air.txt", text.ToString());
            TestContext.WriteLine(text);
            foreach (var pair in now)
            {
                Assert.That(pair.Value.stuck, Is.EqualTo(0), $"{pair.Key}: every car drives on");
                if (pair.Key.StartsWith("lying")) continue;
                // half a car up a 2.3 m bank at 160 km/h rolls, and should
                if (pair.Key != "bank, one side")
                    Assert.That(pair.Value.over, Is.LessThanOrEqualTo(pair.Value.runs / 4), $"{pair.Key}: few go over");
                Assert.That(pair.Value.peak, Is.LessThan(was[pair.Key].peak), $"{pair.Key}: lower");
            }
        }
    }
}

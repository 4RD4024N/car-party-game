using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The stunt course put together from pieces: no step or gap at a join, never through itself, one seed one course, and jumps that come down on road.</summary>
    public class StuntCourseTests
    {
        const int Seeds = 60;

        static IEnumerable<StuntPiece> Samples()
        {
            foreach (int side in new[] { -1, 1 })
            {
                yield return StuntPieceKit.Bend(side * 45f, 95f, 22f);
                yield return StuntPieceKit.Bend(side * 185f, 45f, 35f);
                yield return StuntPieceKit.Hill(110f, side * 14f);
                yield return StuntPieceKit.Loop(40f, 21f, side * 18.5f);
                yield return StuntPieceKit.Loop(48f, 24f, side * 20.5f);
                yield return StuntPieceKit.Helix(side * 360f, 50f, 33f, side * 17.5f);
                yield return StuntPieceKit.Helix(side * 450f, 60f, 28f, side * 22f);
                yield return StuntPieceKit.Tube(140f, side * 70f, side * 9f);
            }
            var dice = new System.Random(5);
            for (int i = 0; i < 3; i++)
            {
                foreach (string name in StuntPieceKit.ObstacleNames) yield return StuntPieceKit.Obstacles(name, dice);
            }
            yield return StuntPieceKit.Straight(60f, pad: true);
            yield return StuntPieceKit.Tube(200f, 0f, 0f);
            yield return StuntPieceKit.Jump(34f, 6.5f, 4f, 2.5f);
            yield return StuntPieceKit.Jump(42f, 7.5f, 4.5f, 4f);
        }

        [Test]
        public void Pieces_StartAtTheirEntry_EndAtTheirExit_AndHaveNoSteps()
        {
            foreach (var piece in Samples())
            {
                var first = piece.At(0f);
                Assert.Less(first.middle.magnitude, 0.001f, piece.Name);
                Assert.Less(Vector3.Angle(first.forward, Vector3.forward), 0.05f, piece.Name);
                Assert.Less(Vector3.Angle(first.up, Vector3.up), 0.05f, piece.Name);
                var last = piece.At(piece.Length);
                Assert.Less(Vector3.Distance(last.middle, piece.Exit.position), 0.002f, piece.Name);
                Assert.Less(Vector3.Angle(last.forward, piece.Exit.Turn * Vector3.forward), 0.1f, piece.Name);
                Assert.Less(Vector3.Angle(last.up, Vector3.up), 0.1f, piece.Name);
                Assert.AreEqual(0f, last.curl, 0.001f, piece.Name);
                foreach (var (from, to) in piece.Stretches())
                {
                    const float step = 0.25f;
                    var before = piece.At(from);
                    for (float u = from + step; u < to; u += step)
                    {
                        var here = piece.At(u);
                        Assert.AreEqual(step, Vector3.Distance(here.middle, before.middle), 0.06f, $"{piece.Name} at {u} m");
                        Assert.Less(Vector3.Angle(here.forward, before.forward), 1.2f, $"{piece.Name} at {u} m");
                        Assert.Less(Vector3.Angle(here.up, before.up), 1.2f, $"{piece.Name} at {u} m");
                        Assert.AreEqual(0f, Vector3.Dot(here.up, here.forward), 0.002f, $"{piece.Name} at {u} m");
                        // the way it faces is the way it goes
                        Assert.Less(Vector3.Angle(here.middle - before.middle, here.forward), 1.5f, $"{piece.Name} at {u} m");
                        before = here;
                    }
                }
            }
        }

        [Test]
        public void Pieces_MissThemselves()
        {
            foreach (var piece in Samples())
            {
                var room = StuntCourse.RoomOf(new StuntCourse.Placed(piece, new StuntJoint(Vector3.zero, 0f), 0f));
                foreach (var column in room) Assert.IsFalse(StuntCourse.Clashes(column, room), $"{piece.Name} runs through itself at {column.along} m");
            }
        }

        /// <summary>Whenever a car comes to moving obstacles there is a way past them all without stopping, and now and then without slowing at all.</summary>
        [Test]
        public void Hazards_AlwaysLeaveAWayThrough()
        {
            var dice = new System.Random(77);
            var stuck = new List<string>();
            for (int n = 0; n < 6; n++)
                foreach (string name in StuntPieceKit.ObstacleNames)
                {
                    var piece = StuntPieceKit.Obstacles(name, dice);
                    var run = new StuntHazardRun(Vector3.zero, Vector3.forward, piece.Length, piece.Hazards);
                    int tried = 0, never = 0, fast = 0;
                    for (float time = 0f; time < 30f; time += 0.5f)
                    {
                        tried++;
                        if (run.Way(10f, 0f, 28f, time, out _)) fast++;
                        if (!new[] { 28f, 24f, 20f, 16f, 12f }.Any(speed => run.Way(10f, 0f, speed, time, out _))) never++;
                    }
                    if (never > 0 || fast < tried * 0.2f)
                        stuck.Add($"{piece.Name} {n}: no way {never}, at speed {fast} of {tried}, at {string.Join(" ", piece.Hazards.Select(h => h.U.ToString("0")))}");
                }
            Assert.IsEmpty(stuck, string.Join("\n", stuck));
        }

        /// <summary>What is seen is what is reckoned with: the bodies stand where the maths says they block.</summary>
        [Test]
        public void Hazards_BlockWhereTheirBodiesAre()
        {
            var start = new Vector3(6900f, 300f, -500f);
            var course = new StuntCourse(1);
            var dice = new System.Random(9);
            foreach (string name in StuntPieceKit.ObstacleNames) course.Add(StuntPieceKit.Obstacles(name, dice));
            var track = StuntCourseRoad.Build("StuntHazardTest", start, course);
            try
            {
                Assert.AreEqual(StuntPieceKit.ObstacleNames.Length, track.Runs.Count);
                foreach (double time in new[] { 0.0, 1.3, 2.9, 7.7, 1234.5 })
                {
                    foreach (var mover in track.Movers) mover.Put(time);
                    Physics.SyncTransforms();
                    foreach (var run in track.Runs)
                        foreach (var hazard in run.Hazards)
                        {
                            // water and a disc have no body: they push by the same maths
                            if (hazard.Kind is StuntHazard.Sort.Jet or StuntHazard.Sort.Disc) continue;
                            for (float du = -6f; du <= 6f; du += 1f)
                                for (float x = -5f; x <= 5f; x += 1f)
                                {
                                    Vector3 at = run.Start + run.Forward * (hazard.U + du) + run.Right * x;
                                    string where = $"{hazard.Kind} at {du}, {x} m, {time} s";
                                    bool hit = hazard.Kind == StuntHazard.Sort.Door
                                        ? !Physics.Raycast(at + Vector3.up, Vector3.down, 1.1f, ~0, QueryTriggerInteraction.Ignore)
                                        : Physics.OverlapSphere(at + Vector3.up * 1.1f, 0.3f, ~0, QueryTriggerInteraction.Ignore).Any(c => c.GetComponentInParent<StuntHazardMover>() || c.name == StuntHazardShape.PostName);
                                    // what the maths calls free with a little to spare must be free; what it calls blocked at its heart must be there
                                    if (!hazard.Blocks(hazard.U + du, x, 0.45f, time)) Assert.IsFalse(hit, "not reckoned: " + where);
                                    else if (hazard.Kind != StuntHazard.Sort.Door && !(hazard.Kind == StuntHazard.Sort.Ram && Behind(hazard, x, time)) && hazard.Blocks(hazard.U + du, x, -0.35f, time)) Assert.IsTrue(hit, "nothing there: " + where);
                                }
                        }
                }
            }
            finally
            {
                Object.DestroyImmediate(track.Root.gameObject);
            }
        }

        /// <summary>Of twin gates one doorway always stands open, seldom both, and which one is not a plain to and fro.</summary>
        [Test]
        public void TwinGates_OneOpen_TheOtherShut()
        {
            var dice = new System.Random(3);
            foreach (var hazard in StuntPieceKit.Obstacles("gates", dice).Hazards)
            {
                int both = 0, looks = 0, stays = 0, last = 0;
                var sides = new HashSet<int>();
                for (double time = 0; time < 120; time += 0.05)
                {
                    float left = hazard.GateOpen(time, -1f), right = hazard.GateOpen(time, 1f);
                    Assert.Greater(Mathf.Max(left, right), 0.95f, $"both shut at {time} s");
                    looks++;
                    if (Mathf.Min(left, right) > 0.05f) both++;
                    // a doorway only shows green while it opens or stands open
                    foreach (float side in new[] { -1f, 1f })
                        if (hazard.GateOpen(time, side) < 0.95f && hazard.GateOpen(time + 0.05, side) <= hazard.GateOpen(time, side) && hazard.GateOpen(time + 0.1, side) < 0.95f && !hazard.Warns(time, side))
                            Assert.Greater(hazard.GateOpen(time + 0.2, side), hazard.GateOpen(time, side), $"green over a shut doorway at {time} s");
                }
                for (double time = hazard.Period * 0.5; time < 200; time += hazard.Period)
                {
                    int side = hazard.GateOpen(time, 1f) > hazard.GateOpen(time, -1f) ? 1 : -1;
                    sides.Add(side);
                    if (side == last) stays++;
                    last = side;
                }
                Assert.Less(both, looks * 0.3f);
                Assert.AreEqual(2, sides.Count);
                Assert.Greater(stays, 3);
            }
        }

        // behind a ram's head there is only its rod
        static bool Behind(StuntHazard ram, float x, double time) =>
            Mathf.Abs(x) > StuntPieceKit.Half - StuntHazard.RamStroke * ram.RamOut(time, Mathf.Sign(x)) - 0.4f;

        /// <summary>A car put back at any checkpoint stands on the road: not in a tube's wall, not in a bank, not where an obstacle comes.</summary>
        [Test]
        public void PutBackCars_StandOnTheRoad_ClearOfEverything()
        {
            var start = new Vector3(6900f, 300f, -500f);
            var problems = new List<string>();
            int tubes = 0;
            foreach (int seed in new[] { 11, 222, 3333, 5 })
            {
                var course = StuntAssembler.Build(seed);
                var track = StuntCourseRoad.Build("StuntPutBackTest", start, course);
                try
                {
                    Assert.AreEqual(track.Line.Count, track.LineRoom.Count);
                    for (int c = 1; c < track.Checkpoints.Count - 1; c++)
                    {
                        string name = course.Pieces[c - 1].piece.Name;
                        if (name == "tube") tubes++;
                        var spots = track.PutBack(c, 26f);
                        Assert.GreaterOrEqual(spots.Count, 4);
                        for (double time = 0; time < 8.0; time += name == "tube" ? 9.0 : 1.0)
                        {
                            foreach (var mover in track.Movers) mover.Put(time);
                            Physics.SyncTransforms();
                            for (int k = 0; k < spots.Count; k++)
                            {
                                Vector3 up = Vector3.up, at = spots[k].position;
                                string where = $"seed {seed}, after {name}, place {k} of {spots.Count}";
                                var hull = Physics.OverlapBox(at + up * 0.55f, new Vector3(0.95f, 0.5f, 2.2f), spots[k].rotation, ~0, QueryTriggerInteraction.Ignore);
                                if (hull.Length > 0) problems.Add($"{where}: in {hull[0].name}");
                                foreach (float x in new[] { -0.8f, 0.8f })
                                    foreach (float z in new[] { -1.4f, 1.4f })
                                    {
                                        bool on = Physics.Raycast(at + spots[k].rotation * new Vector3(x, 0.5f, z), Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore);
                                        if (!on || Mathf.Abs(hit.distance - 1.1f) > 0.35f) problems.Add($"{where}: a wheel {(on ? hit.distance - 1.1f : 99f):0.0} m off the road");
                                    }
                            }
                        }
                    }
                }
                finally
                {
                    Object.DestroyImmediate(track.Root.gameObject);
                }
            }
            Assert.Greater(tubes, 2);
            Assert.IsEmpty(problems, string.Join("\n", problems.Distinct().Take(20)));
        }


        [Test]
        public void Joints_OnlyMeetTheirLike()
        {
            var flat = new StuntJoint(Vector3.one, 90f);
            Assert.IsTrue(flat.Meets(new StuntJoint(Vector3.zero, 0f)));
            Assert.IsFalse(flat.Meets(new StuntJoint(Vector3.zero, 0f, pitch: 5f)));
            Assert.IsFalse(flat.Meets(new StuntJoint(Vector3.zero, 0f, bank: 10f)));
            Assert.IsFalse(flat.Meets(new StuntJoint(Vector3.zero, 0f, half: 4f)));
        }

        [Test]
        public void ManySeeds_MakeWholeCourses_ThatNeverRunThroughThemselves()
        {
            var lengths = new List<float>();
            for (int seed = 1; seed <= Seeds; seed++)
            {
                var course = StuntAssembler.Build(seed * 37);
                Assert.IsNotNull(course, $"seed {seed * 37}");
                lengths.Add(course.Length);
                Assert.That(course.Length, Is.InRange(3600f, 4500f), $"seed {seed * 37}");
                foreach (string name in new[] { "jump", "loop", "helix", "tube" })
                    Assert.IsTrue(course.Pieces.Any(p => p.piece.Name == name), $"seed {seed * 37} has no {name}");
                for (int i = 1; i < course.Pieces.Count; i++)
                {
                    var before = course.Pieces[i - 1];
                    var here = course.Pieces[i];
                    Assert.IsTrue(before.piece.Exit.Meets(here.piece.Entry));
                    Assert.Less(Vector3.Distance(before.At(before.piece.Length).middle, here.At(0f).middle), 0.005f, $"seed {seed * 37}, join {i}");
                    Assert.IsFalse(before.piece.Kind == StuntPiece.Sort.Stunt && here.piece.Kind == StuntPiece.Sort.Stunt, "a breather after every stunt");
                }
                foreach (var column in course.Room) Assert.IsFalse(StuntCourse.Clashes(column, course.Room), $"seed {seed * 37} at {column.along} m");
            }
            TestContext.WriteLine($"{lengths.Min():0}..{lengths.Max():0} m");
        }

        [Test]
        public void SameSeed_SameCourse_AnotherSeed_Another()
        {
            var a = StuntAssembler.Build(4242);
            var b = StuntAssembler.Build(4242);
            var c = StuntAssembler.Build(4243);
            Assert.AreEqual(a.Pieces.Count, b.Pieces.Count);
            for (int i = 0; i < a.Pieces.Count; i++)
            {
                Assert.AreEqual(a.Pieces[i].piece.Name, b.Pieces[i].piece.Name);
                Assert.AreEqual(a.Pieces[i].joint.position, b.Pieces[i].joint.position);
            }
            Assert.Greater(Vector3.Distance(a.End.position, c.End.position), 1f);
        }

        [Test]
        public void Jumps_ComeDownOnTheirSlope_AtEverySpeedTheyAreMadeFor()
        {
            for (float up = 6.5f; up <= 7.5f; up += 0.5f)
                for (float down = 4f; down <= 4.5f; down += 0.5f)
                    for (float drop = 2.5f; drop <= 4f; drop += 0.75f)
                    {
                        var piece = StuntPieceKit.Jump(38f, up, down, drop);
                        var lip = piece.At(piece.Gap - StuntPieceKit.LipEnd);
                        for (float speed = piece.Slowest; speed <= piece.Fastest; speed += 2f)
                        {
                            Vector3 p = lip.middle, v = lip.forward * speed;
                            float u = piece.Gap;
                            string which = $"up {up}, down {down}, drop {drop}, {speed} m/s";
                            const float dt = 0.005f;
                            for (float t = 0f; ; t += dt)
                            {
                                Assert.Less(t, 5f, which + ": never came down");
                                v += Vector3.down * 9.81f * dt;
                                p += v * dt;
                                while (u < piece.Length && piece.At(u).middle.z < p.z) u += 0.1f;
                                if (u <= piece.Gap)
                                {
                                    // still over nothing: well over where the road goes on
                                    Assert.Greater(p.y, piece.At(piece.Gap).middle.y - 0.01f, which + ": short");
                                    continue;
                                }
                                var on = piece.At(u);
                                if (p.y > on.middle.y) continue;
                                Assert.Less(-Vector3.Dot(v, on.up), 12.5f, which + ": hard landing");
                                Assert.Less(Vector3.Angle(on.forward, Vector3.ProjectOnPlane(on.forward, Vector3.up)), down + 0.1f);
                                Assert.Greater(Vector3.Angle(on.forward, Vector3.ProjectOnPlane(on.forward, Vector3.up)), down - 0.1f, which + ": past the slope");
                                Assert.Greater(p.z - piece.At(piece.Gap).middle.z, 5f, which + ": hardly over");
                                break;
                            }
                        }
                    }
        }

        [Test]
        public void Tube_ClosesOverTheCar_AndItsFloorNeverMoves()
        {
            var piece = StuntPieceKit.Tube(160f, 0f, 0f);
            var closed = piece.At(80f);
            Vector3 left = closed.On(-closed.Reach, out _), right = closed.On(closed.Reach, out var down);
            Assert.Less(Vector3.Distance(left, right), 0.02f);
            Assert.AreEqual(StuntSpot.TubeRadius * 2f, left.y, 0.02f);
            Assert.Less(down.y, -0.99f);
            for (float u = 0f; u <= 160f; u += 1f) Assert.AreEqual(0f, piece.At(u).On(0f, out _).y, 0.001f);
        }

        [Test]
        public void Built_TheRoadIsSolidAcrossEveryJoin_AndTheModeCanRaceOnIt()
        {
            var start = new Vector3(6900f, 300f, -500f);
            foreach (int seed in new[] { 11, 222, 3333 })
            {
                var course = StuntAssembler.Build(seed);
                var track = StuntCourseRoad.Build("StuntCourseTest", start, course);
                try
                {
                    Physics.SyncTransforms();
                    Assert.AreEqual(course.Pieces.Count + 1, track.Checkpoints.Count);
                    Assert.AreEqual(track.Line.Count, track.LineUp.Count);
                    Assert.AreEqual(track.Line.Count, track.LineSpeed.Count);
                    foreach (var placed in course.Pieces)
                        foreach (var (from, to) in placed.piece.Stretches())
                            for (float u = from + 0.05f; u < to; u += 0.37f)
                            {
                                var spot = placed.At(u);
                                foreach (float share in new[] { -0.93f, -0.4f, 0.01f, 0.4f, 0.93f })
                                {
                                    Vector3 on = start + spot.On(share * spot.Reach, out var normal);
                                    string where = $"seed {seed}, {placed.piece.Name} at {u:0.0} of {placed.piece.Length:0} m, {share} across";
                                    // the road and its doors, not what stands or rolls over it
                                    var hit = Physics.RaycastAll(on + normal, -normal, 2f, ~0, QueryTriggerInteraction.Ignore)
                                        .Where(h => h.collider.GetComponent<StuntSurface>()).OrderBy(h => h.distance).FirstOrDefault();
                                    Assert.IsTrue(hit.collider, "hole: " + where);
                                    // high on a tube's flaring mouth the edge runs outward fast: flat facets are further off the true curve there
                                    float close = Mathf.Abs(share * spot.Reach) > StuntPieceKit.Half ? 0.09f : placed.piece.Rolls ? 0.035f : 0.015f;
                                    Assert.AreEqual(1f, hit.distance, close, "step: " + where);
                                }
                            }
                }
                finally
                {
                    Object.DestroyImmediate(track.Root.gameObject);
                }
            }
        }
    }
}

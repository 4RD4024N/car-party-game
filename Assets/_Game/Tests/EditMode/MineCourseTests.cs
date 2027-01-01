using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CarParty.Modes;
using CarParty.Surfaces;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The recipes' minefields as they stand: room at the starts, floor all along, a closed border, a way through every round, holes that come out the same whichever way they are dug.</summary>
    public class MineCourseTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        const float Share = 0.45f;
        MineRaceMode mode;
        MineCourse course;

        void Build(int arena)
        {
            var roots = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Playground.unity", OpenSceneMode.Single).GetRootGameObjects();
            ArenaKit.EditorArt = roots.SelectMany(r => r.GetComponentsInChildren<PartyArt>(true)).First();
            mode = roots.SelectMany(r => r.GetComponentsInChildren<MineRaceMode>(true)).First();
            mode.SetMapChoice(arena);
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            mode.ShowMap();
            Physics.SyncTransforms();
            course = (MineCourse)typeof(MineRaceMode).GetField("field", Any).GetValue(mode);
            Assert.IsTrue(course, "the map didn't come up");
        }

        [TearDown]
        public void Leave()
        {
            ArenaKit.EditorArt = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static bool Floor(Vector3 at, out RaycastHit hit) => Physics.Raycast(at + Vector3.up * 1.6f, Vector3.down, out hit, 5f, ~0, QueryTriggerInteraction.Ignore);

        static void Clean(List<string> wrong) => Assert.IsEmpty(wrong, string.Join("\n", wrong.Distinct().Take(40)));

        [Test]
        public void Starts_StandFree([Values(0, 1, 2, 3)] int arena)
        {
            Build(arena);
            var wrong = new List<string>();
            var starts = Enumerable.Range(0, 24).Select(mode.GetSpawnPose).ToList();
            for (int i = 0; i < starts.Count; i++)
            {
                var (at, turn) = (starts[i].position, starts[i].rotation);
                if (!Floor(at, out var under)) { wrong.Add($"start {i}: no floor at {at:F0}"); continue; }
                if (Mathf.Abs(under.point.y - at.y) > 1.1f || under.normal.y < 0.96f) wrong.Add($"start {i}: floor {under.point.y - at.y:F2} m off, slope {under.normal.y:F2}");
                if (!under.collider.GetComponentInParent<DriveSurfaceTag>()) wrong.Add($"start {i}: {under.collider.name} doesn't say its ground");
                foreach (var c in Physics.OverlapBox(under.point + Vector3.up * 1.15f, new Vector3(1.1f, 0.7f, 2.4f), turn, ~0, QueryTriggerInteraction.Ignore)) wrong.Add($"start {i}: {c.name} in the way");
                for (int k = 0; k < i; k++)
                    if ((starts[k].position - at).magnitude < 4.3f) wrong.Add($"starts {k} and {i} are {(starts[k].position - at).magnitude:F1} m apart");
                foreach (float height in new[] { 0.9f, 3f, 6f })
                    for (int d = 0; d < 36; d++)
                        if (!Physics.Raycast(at + Vector3.up * height, Quaternion.Euler(0f, d * 10f + 3f, 0f) * Vector3.forward, 500f, ~0, QueryTriggerInteraction.Ignore))
                            wrong.Add($"open {height} m up from start {i}, bearing {d * 10 + 3}");
                var rest = course.Rest(i);
                if (!Floor(rest, out _) || !course.PastFinish(rest)) wrong.Add($"rest {i} isn't on the floor behind the line");
            }
            Clean(wrong);
        }

        [Test]
        public void Squares_LieOnGround_InsideTheBorder([Values(0, 1, 2, 3)] int arena)
        {
            Build(arena);
            var wrong = new List<string>();
            float steepest = 1f;
            for (int i = 0; i < course.Count; i++)
            {
                var at = course.Middle(i);
                if (!Floor(at, out var under)) { wrong.Add($"square {i}: nothing under {at:F0}"); continue; }
                if (!under.collider.GetComponentInParent<DriveSurfaceTag>()) wrong.Add($"square {i}: {under.collider.name} on it at {at:F0}");
                // a bridge lies over its ditch: no mine there
                if (Mathf.Abs(under.point.y - at.y) > 0.6f && course.ShareOf(i) > 0f) wrong.Add($"square {i}: {under.collider.name} {under.point.y - at.y:F2} m from the ground at {at:F0}");
                steepest = Mathf.Min(steepest, course.Normal(at).y);
                if (course.Outside(at) > -1f) wrong.Add($"square {i} touches the border at {at:F0}");
                if (course.CellAt(at) != i || course.Nearest(at) != i) wrong.Add($"square {i} isn't found at its own middle");
                foreach (var c in Physics.OverlapSphere(at + Vector3.up * 1.6f, 0.7f, ~0, QueryTriggerInteraction.Ignore))
                    if (!c.GetComponentInParent<DriveSurfaceTag>()) wrong.Add($"square {i}: {c.name} stands on it at {at:F0}");
                for (int d = 0; d < 12; d++)
                    if (LeadsOut(at, Quaternion.Euler(0f, d * 30f, 0f) * Vector3.forward)) wrong.Add($"no border from square {i}, {at:F0} towards {d * 30}");
            }
            Debug.Log($"[MineCourseTests] arena {arena}: {course.Count} squares, steepest {Mathf.Acos(steepest) * Mathf.Rad2Deg:F0} degrees");
            Assert.Greater(steepest, 0.82f, "too steep to drive");
            Clean(wrong);
        }

        // along the ground, at a bonnet's and at a jump's height
        bool LeadsOut(Vector3 at, Vector3 way)
        {
            foreach (float up in new[] { 0.9f, 4f })
                for (int k = 0; k < 120; k++)
                {
                    Vector3 from = course.OnGround(at + way * k) + Vector3.up * up, to = course.OnGround(at + way * (k + 1)) + Vector3.up * up;
                    if (Physics.Linecast(from, to, ~0, QueryTriggerInteraction.Ignore)) break;
                    if (course.Outside(to) > 3.5f) return true;
                }
            return false;
        }

        [Test]
        public void EveryRound_LeavesAWayThroughEachBranch([Values(0, 1, 2, 3)] int arena)
        {
            Build(arena);
            var wrong = new List<string>();
            int least = int.MaxValue, most = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var mines = course.LayMines(Share, seed);
                int count = mines.Count(m => m);
                (least, most) = (Mathf.Min(least, count), Mathf.Max(most, count));
                if (!mines.SequenceEqual(course.LayMines(Share, seed))) wrong.Add($"seed {seed} lays two different rounds");
                for (int i = 0; i < mines.Length; i++)
                    if (mines[i] && (course.Along(i) < 5f || course.Along(i) > course.Length - 5f)) wrong.Add($"seed {seed}: a mine on a line's doorstep");
                if (!Open(mines, w => w == 0)) wrong.Add($"seed {seed}: the main way is shut");
                for (int way = 1; way < course.Ways; way++)
                {
                    if (!OpenOver(mines, way)) wrong.Add($"seed {seed}: branch {way} is shut");
                }
            }
            Debug.Log($"[MineCourseTests] arena {arena}: {course.Ways} ways, {least}..{most} mines over {course.Length:F0} m");
            Assert.Greater(least, 60);
            Clean(wrong);
        }

        // from the start to the finish side by side, never over a mine and never over a way that is not allowed
        bool Open(bool[] mines, System.Func<int, bool> allowed) => Walk(mines, i => allowed(course.WayOf(i)), i => course.Along(i) < 0f, i => course.Along(i) > course.Length);

        // from one end of a branch to the other, on the branch alone
        bool OpenOver(bool[] mines, int way)
        {
            var on = Enumerable.Range(0, course.Count).Where(i => course.WayOf(i) == way).Select(course.Along).ToList();
            float from = on.Min() + 24f, to = on.Max() - 24f;
            return Walk(mines, i => course.WayOf(i) == way, i => course.Along(i) < from, i => course.Along(i) > to);
        }

        bool Walk(bool[] mines, System.Func<int, bool> allowed, System.Func<int, bool> first, System.Func<int, bool> last)
        {
            var seen = new bool[course.Count];
            var todo = new Queue<int>(Enumerable.Range(0, course.Count).Where(i => allowed(i) && !mines[i] && first(i)));
            foreach (int i in todo) seen[i] = true;
            while (todo.Count > 0)
            {
                int i = todo.Dequeue();
                if (last(i)) return true;
                foreach (var (x, z) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int j = course.Beside(i, x, z);
                    if (j < 0 || seen[j] || mines[j] || !allowed(j)) continue;
                    seen[j] = true;
                    todo.Enqueue(j);
                }
            }
            return false;
        }

        [Test]
        public void Holes_ComeOutTheSame_HoweverTheyAreDug([Values(0, 1, 2, 3)] int arena)
        {
            Build(arena);
            const int Seed = 77;
            var mines = course.LayMines(Share, Seed);
            var blown = Enumerable.Range(0, course.Count).Where(i => mines[i]).Take(40).ToList();
            var spots = blown.Select(i => course.MinePosition(i, Seed)).ToList();
            List<float> Heights() => spots.SelectMany(s => Enumerable.Range(-4, 9).Select(k => course.OnGround(s + new Vector3(k * 1.3f, 0f, k * 0.7f)).y)).ToList();
            var before = Heights();
            course.Dig(blown, new List<int>(), Seed);
            var together = Heights();
            Assert.Greater(before.Zip(together, (a, b) => a - b).Max(), 0.5f, "nothing was dug");
            course.Dig(new List<int>(), blown, Seed);
            var filled = Heights();
            for (int i = 0; i < before.Count; i++) Assert.AreEqual(before[i], filled[i], 1e-3f, "filled in, the ground isn't what it was");
            // one by one, the other way round, the first few under another seed that came too early
            for (int i = blown.Count - 1; i >= 0; i--) course.Dig(new List<int> { blown[i] }, new List<int>(), i > 30 ? 5 : Seed);
            var singly = Heights();
            for (int i = 0; i < singly.Count; i++) Assert.AreEqual(together[i], singly[i], 1e-3f, "the order changed the ground");
            Physics.SyncTransforms();
            foreach (var s in spots)
                Assert.IsTrue(Floor(s, out var hit) && Mathf.Abs(hit.point.y - course.OnGround(s).y) < 0.05f, $"the collider didn't follow the hole at {s:F0}");
        }

        [Test]
        public void Bots_FindTheFinish([Values(0, 1, 2, 3)] int arena)
        {
            Build(arena);
            var mined = new HashSet<int>(course.LayMines(Share, 9).Select((m, i) => (m, i)).Where(e => e.m).Select(e => e.i));
            var route = new MineRoute(course);
            foreach (int slot in new[] { 0, 7, 23 })
            {
                var at = course.Start(slot).position;
                int steps = 0, hits = 0;
                while (!course.PastFinish(at) && steps++ < 400)
                {
                    var to = route.Plan(at, 1f, _ => 0, mined, out bool _, out bool _);
                    at = course.OnGround(Vector3.MoveTowards(at, to, 5f));
                    if (mined.Contains(course.CellAt(at))) hits++;
                }
                Assert.IsTrue(course.PastFinish(at), $"from start {slot} it stops at {at:F0}");
                Debug.Log($"[MineCourseTests] arena {arena}, start {slot}: {steps} steps, {hits} on a mine");
            }
        }
    }
}

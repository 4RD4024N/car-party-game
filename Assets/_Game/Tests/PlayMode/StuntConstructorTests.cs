using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    /// <summary>The stunt track constructor: many seeds each make a whole track, the same twice for one seed, with no road through other road.</summary>
    public class StuntConstructorTests
    {
        const int Seeds = 40;
        static readonly Vector3 Origin = new(20000f, 300f, 20000f);

        [UnityTest]
        public IEnumerator ManySeeds_MakeTracksWithRoomOverEveryRoad()
        {
            var problems = new List<string>();
            var lengths = new List<int>();
            int forks = 0;
            for (int seed = 1; seed <= Seeds; seed++)
            {
                var track = StuntTrackConstructor.Build("ConstructorTest", Origin, seed * 37);
                if (track == null)
                {
                    problems.Add($"seed {seed * 37}: no track");
                    continue;
                }
                lengths.Add(track.Line.Count);
                if (track.SideLine.Count > 0) forks++;
                if (track.Checkpoints.Count < 16) problems.Add($"seed {seed * 37}: only {track.Checkpoints.Count - 1} checkpoints");
                if (track.Line.Count < 1900) problems.Add($"seed {seed * 37}: only {track.Line.Count} m");
                Physics.SyncTransforms();
                // above every point of road there is car-room: nothing of the road itself within 4.5 m along its up
                for (int i = 0; i < track.Line.Count; i += 2)
                {
                    Vector3 up = track.LineUp[i];
                    if (!Physics.Raycast(track.Line[i] + up * 0.4f, up, out var hit, 4.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!hit.collider.name.StartsWith("RoadCollider")) continue;
                    problems.Add($"seed {seed * 37}: road {hit.distance + 0.4f:F1} m over road at {i} m ({track.Line[i]:F0})");
                    break;
                }
                // and over a fork's other lane
                for (int i = 0; i < track.SideLine.Count; i += 2)
                {
                    if (!Physics.Raycast(track.SideLine[i] + Vector3.up * 0.4f, Vector3.up, out var hit, 4.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!hit.collider.name.StartsWith("RoadCollider")) continue;
                    problems.Add($"seed {seed * 37}: road {hit.distance + 0.4f:F1} m over a fork lane ({track.SideLine[i]:F0})");
                    break;
                }
                // the moving obstacles run a few steps
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                track.Dispose();
                Object.DestroyImmediate(track.Root.gameObject);
                yield return null;
            }
            Debug.Log($"[StuntConstructorTests] {lengths.Count} tracks, {lengths.DefaultIfEmpty().Min()}..{lengths.DefaultIfEmpty().Max()} m, {forks} with a fork");
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>A fork: both lanes meet the road again, the jump lane has road under it but over its gap, and no checkpoint
        /// is in either lane (a car taking the other one would never reach it).</summary>
        [UnityTest]
        public IEnumerator Fork_LanesMeetAndCountEitherWay()
        {
            foreach (float side in new[] { 1f, -1f })
            {
                var track = new StuntTrack("ForkTest", Origin, Vector3.forward);
                track.Straight(40f);
                int before = track.Line.Count;
                track.Split(side, 18f, 18f);
                int after = track.Line.Count;
                track.Straight(40f).Finish();
                Physics.SyncTransforms();

                Assert.AreEqual(4, track.Checkpoints.Count, "start, before the fork, where the lanes meet, the end");
                Assert.Greater(track.Checkpoints[2].lineIndex, after - 3, "nothing in between");
                Assert.Less(track.Checkpoints[1].lineIndex, before);
                Assert.Greater(track.SideLine.Count, 100, "the other lane");

                // road under the other lane all the way but where it flies (about 18 m)
                int open = 0;
                foreach (var p in track.SideLine)
                    if (!Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore)) open++;
                Assert.Less(open, 4, "the lane's points are all on road (the gap has none)");
                // and both lanes' ends are on the road where they meet
                Vector3 end = track.SideLine[^1];
                Assert.IsTrue(Physics.Raycast(end + Vector3.up * 0.5f + Vector3.forward * 3f, Vector3.down, 1.5f), "the jump lane runs onto the merge");
                Vector3 between = track.Line[after - 1];
                Assert.Less(Mathf.Abs(between.y - Origin.y), 0.05f, "level where the lanes meet");

                track.Dispose();
                Object.DestroyImmediate(track.Root.gameObject);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator SameSeed_SameTrack()
        {
            var a = StuntTrackConstructor.Build("ConstructorA", Origin, 4242);
            var b = StuntTrackConstructor.Build("ConstructorB", Origin, 4242);
            Assert.AreEqual(a.Line.Count, b.Line.Count, "same length");
            for (int i = 0; i < a.Line.Count; i += 25)
                Assert.Less(Vector3.Distance(a.Line[i], b.Line[i]), 0.01f, $"same road at {i} m");
            Object.DestroyImmediate(a.Root.gameObject);
            Object.DestroyImmediate(b.Root.gameObject);
            yield return null;
        }
    }
}

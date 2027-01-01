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
    /// <summary>The king's four places as they stand: room at both sides' starts, no way out, and roads that join the two kings and everything between.</summary>
    public class KingArenaTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        KingCarMode mode;

        static T Get<T>(object of, string name) =>
            (T)(of.GetType().GetProperty(name, Any)?.GetValue(of) ?? of.GetType().GetField(name, Any).GetValue(of));

        void Build(int arena)
        {
            var roots = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Playground.unity", OpenSceneMode.Single).GetRootGameObjects();
            ArenaKit.EditorArt = roots.SelectMany(r => r.GetComponentsInChildren<PartyArt>(true)).First();
            mode = roots.SelectMany(r => r.GetComponentsInChildren<KingCarMode>(true)).First();
            mode.SetMapChoice(arena);
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            mode.ShowMap();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void Leave()
        {
            ArenaKit.EditorArt = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static bool Floor(Vector3 at, out RaycastHit hit) => Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out hit, 4f, ~0, QueryTriggerInteraction.Ignore);

        [Test]
        public void Arena_IsClosed_AndHasRoom([Values(0, 1, 2, 3)] int arena)
        {
            Build(arena);
            var wrong = new List<string>();
            var center = Get<Vector3>(mode, "center");
            var starts = Get<Pose[]>(mode, "thrones").Concat(Get<Pose[][]>(mode, "guards").SelectMany(g => g)).ToList();
            Assert.AreEqual(18, starts.Count, "a king and eight guards to a side");
            float farthest = 0f;
            for (int i = 0; i < starts.Count; i++)
            {
                var (at, turn) = (starts[i].position, starts[i].rotation);
                if (!Floor(at, out var under)) wrong.Add($"start {i}: no floor at {at - center}");
                else if (under.point.y < at.y - 0.8f || under.normal.y < 0.98f) wrong.Add($"start {i}: floor {under.point.y - at.y:F2} m off, slope {under.normal.y:F2}");
                else if (!under.collider.GetComponentInParent<DriveSurfaceTag>()) wrong.Add($"start {i}: {under.collider.name} doesn't say its ground");
                foreach (var c in Physics.OverlapBox(at + Vector3.up * 0.75f, new Vector3(1.1f, 0.7f, 2.5f), turn, ~0, QueryTriggerInteraction.Ignore))
                    wrong.Add($"start {i}: {c.name} in the way at {at - center}");
                for (int k = 0; k < i; k++)
                    if ((starts[k].position - at).magnitude < 4f) wrong.Add($"starts {k} and {i} are {(starts[k].position - at).magnitude:F1} m apart");
                foreach (float height in new[] { 0.6f, 4.5f, 12f })
                    for (int d = 0; d < 36; d++)
                    {
                        var way = Quaternion.Euler(0f, d * 10f + 3f, 0f) * Vector3.forward;
                        if (!Physics.Raycast(at + Vector3.up * height, way, out var wall, 200f, ~0, QueryTriggerInteraction.Ignore))
                            wrong.Add($"open {height} m up from start {i}, bearing {d * 10 + 3}");
                        else farthest = Mathf.Max(farthest, Vector3.ProjectOnPlane(wall.point - center, Vector3.up).magnitude);
                    }
            }
            Debug.Log($"[KingArenaTests] arena {arena}: farthest wall {farthest:F0} m from the middle");
            Assert.IsEmpty(wrong.Distinct(), string.Join("\n", wrong.Distinct().Take(40)));
        }

        [Test]
        public void Arena_RoadsReachEverywhere([Values(0, 1, 2, 3)] int arena)
        {
            Build(arena);
            var center = Get<Vector3>(mode, "center");
            var graph = mode.Navigation;
            var nodes = Get<Vector3[]>(graph, "nodes");
            var links = Get<List<int>[]>(graph, "links");
            var wrong = new List<string>();
            foreach (var n in nodes)
                if (!Floor(n, out _)) wrong.Add($"road point {n - center:F1} hangs over nothing");
            var seen = new HashSet<int>();
            var groups = new List<List<int>>();
            for (int i = 0; i < nodes.Length; i++)
            {
                if (!seen.Add(i)) continue;
                var group = new List<int> { i };
                for (int k = 0; k < group.Count; k++)
                    foreach (int j in links[group[k]])
                        if (seen.Add(j)) group.Add(j);
                groups.Add(group);
            }
            foreach (var group in groups.OrderByDescending(g => g.Count).Skip(1))
                wrong.Add($"cut off: {string.Join(" ", group.Select(i => (nodes[i] - center).ToString("F0")))}");
            Debug.Log($"[KingArenaTests] arena {arena}: {nodes.Length} road points, {graph.LinkCount} links, {groups.Count} groups");
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }
    }
}

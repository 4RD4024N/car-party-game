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
    /// <summary>Medusa's maps as they stand: room at the starts, a way from every start to the goal, walls that hold, the gorgon in sight.</summary>
    public class RedLightArenaTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        RedLightMode mode;
        PartyMap map;

        static T Get<T>(object of, string name) =>
            (T)(of.GetType().GetProperty(name, Any)?.GetValue(of) ?? of.GetType().GetField(name, Any).GetValue(of));

        T Call<T>(string name, Vector3 at) => (T)typeof(RedLightMode).GetMethod(name, Any).Invoke(mode, new object[] { at });

        void Build(int arena)
        {
            var roots = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Playground.unity", OpenSceneMode.Single).GetRootGameObjects();
            ArenaKit.EditorArt = roots.SelectMany(r => r.GetComponentsInChildren<PartyArt>(true)).First();
            mode = roots.SelectMany(r => r.GetComponentsInChildren<RedLightMode>(true)).First();
            mode.SetMapChoice(arena);
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            mode.ShowMap();
            Physics.SyncTransforms();
            map = Get<PartyMap>(mode, "map");
            Assert.IsNotNull(map, "the map came up");
        }

        [TearDown]
        public void Leave()
        {
            ArenaKit.EditorArt = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static bool Floor(Vector3 at, out RaycastHit hit) => Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out hit, 4f, ~0, QueryTriggerInteraction.Ignore);

        [Test]
        public void Arena_StartsAreFree_AndBehindTheLine([Values(0, 1, 2, 3)] int arena)
        {
            Build(arena);
            var wrong = new List<string>();
            var center = Get<Vector3>(mode, "center");
            var starts = Enumerable.Range(0, 20).Select(mode.GetSpawnPose).ToList();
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
                if (Call<int>("RoutePercent", at) != 0) wrong.Add($"start {i} is {Call<int>("RoutePercent", at)}% of the way already");
                if (Call<bool>("OffRoute", at) || Call<bool>("PastFinish", at)) wrong.Add($"start {i} counts as off the road or over the goal");
            }
            Assert.IsEmpty(wrong.Distinct(), string.Join("\n", wrong.Distinct().Take(40)));
        }

        [Test]
        public void Arena_EveryStartLeadsToTheGoal([Values(0, 1, 2, 3)] int arena)
        {
            Build(arena);
            var center = Get<Vector3>(mode, "center");
            var graph = mode.Navigation;
            var nodes = Get<Vector3[]>(graph, "nodes");
            var links = Get<List<int>[]>(graph, "links");
            var wrong = new List<string>();
            var finish = mode.FinishPoint;
            Assert.IsTrue(Floor(finish, out _), "floor at the goal");
            Assert.IsTrue(Call<bool>("PastFinish", finish) && !Call<bool>("OffRoute", finish), "just past the goal counts");
            foreach (var n in nodes)
            {
                if (!Floor(n, out _)) wrong.Add($"road point {n - center:F1} hangs over nothing");
                if (Call<bool>("OffRoute", n)) wrong.Add($"road point {n - center:F1} counts as off the road");
            }
            int Near(Vector3 at) => Enumerable.Range(0, nodes.Length).OrderBy(i => (nodes[i] - at).sqrMagnitude).First();
            var reached = new List<int> { Near(finish) };
            var seen = new HashSet<int>(reached);
            for (int k = 0; k < reached.Count; k++)
                foreach (int j in links[reached[k]])
                    if (seen.Add(j)) reached.Add(j);
            for (int i = 0; i < 20; i++)
                if (!seen.Contains(Near(mode.GetSpawnPose(i).position))) wrong.Add($"no road from start {i} to the goal");
            Debug.Log($"[RedLightArenaTests] arena {arena}: {nodes.Length} road points, {reached.Count} joined to the goal, {Get<float>(mode, "RouteLength"):F0} m");
            Assert.IsEmpty(wrong, string.Join("\n", wrong.Take(40)));
        }

        /// <summary>From points up the road, at a car's height and over it: every way ends at something, except down the water of the sanctuary's gaps.</summary>
        [Test]
        public void Arena_IsClosed([Values(0, 1, 2, 3)] int arena)
        {
            Build(arena);
            var center = Get<Vector3>(mode, "center");
            var open = new List<string>();
            foreach (var n in map.Points("nav").Select(p => p.position))
                for (int d = 0; d < 24; d++)
                {
                    var way = Quaternion.Euler(0f, d * 15f + 4f, 0f) * Vector3.forward;
                    foreach (float height in new[] { 1.5f, 6f })
                        if (!Physics.Raycast(n + Vector3.up * height, way, 320f, ~0, QueryTriggerInteraction.Ignore))
                            open.Add($"{height} m over {n - center:F0}, bearing {d * 15 + 4}");
                }
            if (arena != 1) Assert.IsEmpty(open, $"{open.Count} ways out\n" + string.Join("\n", open.Take(20)));
            else Debug.Log($"[RedLightArenaTests] sanctuary: {open.Count} looks go out over the water");
        }

        [Test]
        public void Arena_SheIsThere_AndSeenFromTheLine([Values(0, 1, 2, 3)] int arena)
        {
            Build(arena);
            var head = map.Moving("head");
            Assert.IsNotNull(head, "her head");
            var look = Get<MedusaRig>(mode, "medusa");
            Assert.Less(Get<List<Material>>(look, "skins").Count, 4);
            Assert.AreEqual(3, Get<List<Material>>(look, "skins").Count, "stone, eyes and glare have materials of their own");
            Assert.Greater(Get<List<Material>>(look, "flames").Count, 0, "fires that change with her eyes");
            var stone = head.GetComponentsInChildren<MeshRenderer>().First(r => r.name.Contains("stone"));
            Assert.Greater(stone.bounds.size.y, 20f, "she is a giant");
            var way = map.Points("route").Select(p => p.position).ToArray();
            foreach (var at in new[] { way[0], way[way.Length / 2], way[^1] })
            {
                Vector3 from = at + Vector3.up * 3f, to = stone.bounds.center + Vector3.up * 4f;
                bool hidden = Physics.Linecast(from, to, out var hit, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(head) && !hit.collider.name.StartsWith("COL_");
                Debug.Log($"[RedLightArenaTests] arena {arena}: {(to - from).magnitude:F0} m to her, {(hidden ? "behind " + hit.collider.name : "in sight")}");
                if (at == way[0]) Assert.IsFalse(hidden, "seen from the start line");
            }
        }
    }
}

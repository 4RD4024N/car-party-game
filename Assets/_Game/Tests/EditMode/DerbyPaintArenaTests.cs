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
    /// <summary>The derby's four arenas and the paint war's four as they stand: room at the starts, tagged floor, no way out, the parts the modes move.</summary>
    public class DerbyPaintArenaTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        static T Get<T>(object of, string name) =>
            (T)(of.GetType().GetProperty(name, Any)?.GetValue(of) ?? of.GetType().GetField(name, Any).GetValue(of));

        static T Build<T>(int arena) where T : GameMode
        {
            var roots = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Playground.unity", OpenSceneMode.Single).GetRootGameObjects();
            ArenaKit.EditorArt = roots.SelectMany(r => r.GetComponentsInChildren<PartyArt>(true)).First();
            var mode = roots.SelectMany(r => r.GetComponentsInChildren<T>(true)).First();
            mode.SetMapChoice(arena);
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            mode.ShowMap();
            Physics.SyncTransforms();
            return mode;
        }

        [TearDown]
        public void Leave()
        {
            ArenaKit.EditorArt = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static bool Floor(Vector3 at, out RaycastHit hit) => Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out hit, 5f, ~0, QueryTriggerInteraction.Ignore);

        static void Starts(GameMode mode, List<Pose> starts, List<string> wrong, float slope = 0.98f)
        {
            var center = Get<Vector3>(mode, "center");
            for (int i = 0; i < starts.Count; i++)
            {
                var (at, turn) = (starts[i].position, starts[i].rotation);
                if (!Floor(at, out var under)) wrong.Add($"start {i}: no floor at {at - center}");
                else if (under.point.y < at.y - 1f || under.normal.y < slope) wrong.Add($"start {i}: floor {under.point.y - at.y:F2} m off, slope {under.normal.y:F2}");
                else if (!under.collider.GetComponentInParent<DriveSurfaceTag>()) wrong.Add($"start {i}: {under.collider.name} doesn't say its ground");
                foreach (var c in Physics.OverlapBox(at + Vector3.up * 0.9f, new Vector3(1.1f, 0.7f, 2.4f), turn, ~0, QueryTriggerInteraction.Ignore))
                    wrong.Add($"start {i}: {c.name} in the way at {at - center}");
                for (int k = 0; k < i; k++)
                    if ((starts[k].position - at).magnitude < 4f) wrong.Add($"starts {k} and {i} are {(starts[k].position - at).magnitude:F1} m apart");
                foreach (float height in new[] { 0.6f, 4.5f, 12f })
                    for (int d = 0; d < 36; d++)
                        if (!Physics.Raycast(at + Vector3.up * height, Quaternion.Euler(0f, d * 10f + 3f, 0f) * Vector3.forward, 250f, ~0, QueryTriggerInteraction.Ignore))
                            wrong.Add($"open {height} m up from start {i}, bearing {d * 10 + 3}");
            }
        }

        [Test]
        public void Derby_IsClosed_AndHasRoom([Values(0, 1, 2, 3)] int arena)
        {
            var mode = Build<DerbyMode>(arena);
            var wrong = new List<string>();
            Starts(mode, Enumerable.Range(0, 12).Select(mode.GetSpawnPose).ToList(), wrong, 0.96f);
            var map = Object.FindObjectsByType<PartyMap>().FirstOrDefault();
            Assert.IsTrue(map, "no map");
            if (arena == 1 && !map.Moving("pump")) wrong.Add("the wind pump has no wheel");
            if (arena == 2)
                for (int i = 0; i < 4; i++)
                    if (!map.Moving("lift" + i)) wrong.Add("no lift " + i);
            Assert.IsEmpty(wrong.Distinct(), string.Join("\n", wrong.Distinct().Take(40)));
        }

        [Test]
        public void Paint_StandsOnItsMask([Values(0, 1, 2, 3)] int arena)
        {
            var mode = Build<PaintMode>(arena);
            var wrong = new List<string>();
            var ring = typeof(PaintMode).GetMethod("SpawnPose", Any);
            Starts(mode, Enumerable.Range(0, 8).Select(i => (Pose)ring.Invoke(mode, new object[] { i, 8 })).ToList(), wrong);
            var blocked = typeof(PaintMode).GetMethod("CellBlocked", Any);
            int open = 0, covered = 0;
            for (int cell = 0; cell < PaintMode.ModelledCells * PaintMode.ModelledCells; cell++)
            {
                var at = mode.CellCenter(cell);
                if ((bool)blocked.Invoke(mode, new object[] { cell })) continue;
                open++;
                bool floor = Floor(at, out var hit) && Mathf.Abs(hit.point.y - at.y) < 0.05f && hit.collider.GetComponentInParent<DriveSurfaceTag>();
                if (!floor || Physics.CheckBox(at + Vector3.up * 1f, new Vector3(0.25f, 0.6f, 0.25f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                {
                    covered++;
                    // the rim's own cells may lie half under the bank; the field's may not
                    if (new Vector2(at.x - mode.Center.x, at.z - mode.Center.z).magnitude < 38f) wrong.Add($"cell {cell % 40},{cell / 40} at {at - mode.Center} can't be painted: {(hit.collider ? hit.collider.name : "nothing")}");
                }
            }
            Debug.Log($"[DerbyPaintArenaTests] paint {arena}: {open} open cells, {covered} of them under something");
            if (covered > open / 20) wrong.Add($"{covered} of {open} open cells are under something");
            Assert.IsEmpty(wrong, string.Join("\n", wrong.Take(40)));
        }
    }
}

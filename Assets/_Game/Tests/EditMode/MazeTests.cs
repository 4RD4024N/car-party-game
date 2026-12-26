using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The labyrinth without a round: how many stone doors the temple gets, and that no camera view sees over a wall.</summary>
    public class MazeTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        GameObject go;
        LabyrinthMode mode;

        [SetUp]
        public void Make()
        {
            go = new GameObject("maze");
            mode = go.AddComponent<LabyrinthMode>();
        }

        [TearDown]
        public void Clear()
        {
            CarParty.Fx.MazeSight.Hide();
            Object.DestroyImmediate(go);
        }

        T Get<T>(string field) => (T)typeof(LabyrinthMode).GetField(field, Any).GetValue(mode);

        // the look's numbers alone, nothing built
        void Look(int look)
        {
            mode.SetMapChoice(look);
            typeof(LabyrinthMode).GetMethod("ApplyMazeLibraryProfile", Any).Invoke(mode, null);
        }

        [Test]
        public void TempleHasFourDoorsARegion()
        {
            Look(2);
            for (int seed = 1; seed <= 40; seed++)
            {
                typeof(LabyrinthMode).GetMethod("GenerateTemplate", Any).Invoke(mode, new object[] { seed });
                var gates = Get<IEnumerable>("mazeTempleGates").Cast<object>().ToList();
                var doors = gates.Where(g => (bool)g.GetType().GetField("door").GetValue(g)).ToList();
                Assert.AreEqual(4, doors.Count, $"seed {seed}, {gates.Count} doorways");
                Assert.AreEqual(2, doors.Select(g => (int)g.GetType().GetField("set").GetValue(g)).Distinct().Count(), "both sets of doors");
                var way = Get<List<Vector2Int>>("templatePath");
                int onWay = doors.Count(g => way.Contains((Vector2Int)g.GetType().GetField("a").GetValue(g)) && way.Contains((Vector2Int)g.GetType().GetField("b").GetValue(g)));
                Assert.GreaterOrEqual(onWay, 1, $"seed {seed}: a door on the way out");
            }
        }

        [Test]
        public void NoViewLooksOverAWall([Values(0, 1, 2, 3)] int look, [Values] LabyrinthMode.MazeView view)
        {
            Look(look);
            typeof(LabyrinthMode).GetField("view", Any).SetValue(mode, view);
            typeof(LabyrinthMode).GetField("viewRead", Any).SetValue(mode, true);
            var car = new GameObject("car").transform;
            car.SetParent(go.transform);
            car.SetPositionAndRotation(mode.Center + new Vector3(10.5f, 0.1f, 3.5f), Quaternion.Euler(0f, 90f, 0f));
            Assert.IsTrue(mode.CameraPose(car, out var at, out _, out float fov));
            Assert.Less(at.y - mode.Center.y, Get<float>("wallHeight"));
            Assert.That(fov, Is.InRange(50f, 130f));
        }
    }
}

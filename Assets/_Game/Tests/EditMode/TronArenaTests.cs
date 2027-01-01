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
    /// <summary>The light trails' arenas as they stand: flat ground to the edge, free starts, a closed wall, and what kills is what is seen.</summary>
    public class TronArenaTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        TronMode mode;
        Vector3 center;

        static object Call(object of, string name, params object[] with)
        {
            // a base class keeps its private ones to itself
            for (var type = of.GetType(); type != null; type = type.BaseType)
                if (type.GetMethod(name, Any) is { } method) return method.Invoke(of, with);
            throw new System.MissingMethodException(name);
        }

        void Build(int arena)
        {
            var roots = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Playground.unity", OpenSceneMode.Single).GetRootGameObjects();
            ArenaKit.EditorArt = roots.SelectMany(r => r.GetComponentsInChildren<PartyArt>(true)).First();
            mode = roots.SelectMany(r => r.GetComponentsInChildren<TronMode>(true)).First();
            mode.SetMapChoice(arena);
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            mode.ShowMap();
            Physics.SyncTransforms();
            center = (Vector3)typeof(TronMode).GetField("center", Any).GetValue(mode);
        }

        [TearDown]
        public void Leave()
        {
            ArenaKit.EditorArt = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        bool Inside(Vector2 p, float edge) => !(bool)Call(mode, "PastEdge", p, edge);
        bool Deadly(Vector2 p) => (bool)Call(mode, "HitsObstacle", p, p);

        [Test]
        public void Floor_IsFlat_AndWhatKillsIsSolid([Values(0, 1, 2, 3)] int arena)
        {
            Build(arena);
            Assert.NotNull(Object.FindAnyObjectByType<PartyMap>(), "the map never loaded");
            var wrong = new List<string>();
            int solid = 0;
            for (float x = -89.5f; x < 90f; x += 1f)
                for (float z = -89.5f; z < 90f; z += 1f)
                {
                    var p = new Vector2(x, z);
                    if (!Inside(p, 90f)) continue;
                    if (!Physics.Raycast(center + new Vector3(x, 14f, z), Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        wrong.Add($"no floor at {p}");
                        continue;
                    }
                    float high = hit.point.y - center.y;
                    if (high < -0.05f) wrong.Add($"a hole {high:F2} m deep at {p}");
                    else if (high < 0.1f)
                    {
                        if (!hit.collider.GetComponentInParent<DriveSurfaceTag>()) wrong.Add($"{hit.collider.name} doesn't say its ground");
                    }
                    else
                    {
                        solid++;
                        if (!Deadly(p)) wrong.Add($"{hit.collider.name} stands at {p} and doesn't kill");
                    }
                }
            Debug.Log($"[TronArenaTests] arena {arena}: {solid} m2 of things on the floor");
            Assert.Greater(solid, 10, "nothing solid on the floor");
            // and the other way round: the middle of every shape stands on something solid
            foreach (var (name, at, _) in Object.FindAnyObjectByType<PartyMap>().Named("hit_"))
                if (!Physics.Raycast(center + new Vector3(at.x, 20f, at.z), Vector3.down, 19f, ~0, QueryTriggerInteraction.Ignore)) wrong.Add($"{name} at {at} kills and nothing stands there");
            Assert.IsEmpty(wrong.Distinct(), string.Join("\n", wrong.Distinct().Take(30)));
        }

        [Test]
        public void Starts_AreFree([Values(0, 1, 2, 3)] int arena)
        {
            Build(arena);
            var wrong = new List<string>();
            var map = typeof(TronMode).GetProperty("Current", Any).GetValue(mode);
            float shortest = 999f;
            for (int count = 1; count <= 12; count++)
                for (int rank = 0; rank < count; rank++)
                {
                    var pose = (Pose)Call(map, "SpawnPose", rank, count);
                    var p = new Vector2(pose.position.x - center.x, pose.position.z - center.z);
                    Vector3 ahead = pose.rotation * Vector3.forward;
                    if (!Inside(p, 80f)) wrong.Add($"{count} cars, {rank}: too near the edge");
                    foreach (var c in Physics.OverlapBox(pose.position + Vector3.up * 0.75f, new Vector3(1.2f, 0.7f, 2.6f), pose.rotation, ~0, QueryTriggerInteraction.Ignore))
                        wrong.Add($"{count} cars, {rank}: {c.name} in the way at {p}");
                    if (!Physics.Raycast(pose.position, Vector3.down, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore) || !hit.collider.GetComponentInParent<DriveSurfaceTag>())
                        wrong.Add($"{count} cars, {rank}: no ground at {p}");
                    float run = (float)Call(map, "RayToShapes", p, new Vector2(ahead.x, ahead.z), 60f);
                    shortest = Mathf.Min(shortest, run);
                    if (run < 30f) wrong.Add($"{count} cars, {rank}: only {run:F0} m to the first thing");
                }
            Debug.Log($"[TronArenaTests] arena {arena}: shortest free run from a start {shortest:F0} m");
            Assert.IsEmpty(wrong, string.Join("\n", wrong.Take(30)));
        }

        [Test]
        public void Wall_IsClosed([Values(0, 1, 2, 3)] int arena)
        {
            Build(arena);
            var wrong = new List<string>();
            foreach (float height in new[] { 0.6f, 6f, 16f })
                for (float d = 0.5f; d < 360f; d += 1f)
                {
                    var way = new Vector3(Mathf.Sin(d * Mathf.Deg2Rad), 0f, Mathf.Cos(d * Mathf.Deg2Rad));
                    // from just inside the edge, so nothing on the floor stands before it
                    float r = 60f;
                    while (Inside(new Vector2(way.x, way.z) * r, 89f)) r += 0.5f;
                    if (!Physics.Raycast(center + way * r + Vector3.up * height, way, out var wall, 12f, ~0, QueryTriggerInteraction.Ignore))
                        wrong.Add($"open at {d} degrees, {height} m up");
                    else if (Inside(new Vector2(wall.point.x - center.x, wall.point.z - center.z), 90f)) wrong.Add($"{wall.collider.name} stands inside the edge at {d}");
                }
            Assert.IsEmpty(wrong, string.Join("\n", wrong.Take(30)));
        }
    }
}

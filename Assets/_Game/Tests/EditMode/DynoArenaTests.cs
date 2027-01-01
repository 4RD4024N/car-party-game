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
    /// <summary>The dyno run's halls for every number of players: a whole station each, tagged floor under it, and a clear view from the seat to car and screen.</summary>
    public class DynoArenaTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        DynoMode mode;
        DynoHall hall;

        void Build(int theme, int count)
        {
            var roots = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Playground.unity", OpenSceneMode.Single).GetRootGameObjects();
            ArenaKit.EditorArt = roots.SelectMany(r => r.GetComponentsInChildren<PartyArt>(true)).First();
            mode = roots.SelectMany(r => r.GetComponentsInChildren<DynoMode>(true)).First();
            mode.SetMapChoice(theme);
            mode.ShowMap();
            typeof(DynoMode).GetMethod("EnsureHallCount", Any).Invoke(mode, new object[] { count });
            hall = mode.GetComponentInChildren<DynoHall>();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void Leave()
        {
            ArenaKit.EditorArt = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void Hall_FitsItsPlayers([Values(0, 1, 2, 3)] int theme, [Values(1, 2, 3, 4, 5, 6, 7, 8)] int count)
        {
            Build(theme, count);
            Assert.AreEqual(count, hall.Count);
            Assert.AreEqual(count, hall.Stations.Count);
            var center = hall.transform.position;
            var wrong = new List<string>();
            for (int i = 0; i < count; i++)
            {
                var s = hall.Stations[i];
                var bay = center + Vector3.right * DynoHall.BayX(i, count);
                if (!s.Hp || !s.Name || !s.Bar || !s.Peak || !s.Glow || !s.PeakGlow) wrong.Add($"bay {i}: no board");
                if (!s.Fan || !s.Fan.GetComponentInChildren<MeshRenderer>()) wrong.Add($"bay {i}: no fan");
                if (s.Drums.Length != 4 || s.Drums.Any(d => !d || !d.GetComponentInChildren<MeshRenderer>())) wrong.Add($"bay {i}: drums missing");
                foreach (var roller in new[] { s.Rear, s.Front })
                {
                    if (Mathf.Abs(roller.position.x - bay.x) > 0.01f) wrong.Add($"bay {i}: {roller.name} out of its bay");
                    var top = new Vector3(bay.x + 0.8f, center.y + 2f, roller.position.z);
                    if (!Physics.Raycast(top, Vector3.down, out var hit, 3f) || hit.collider.transform != roller || Mathf.Abs(hit.point.y - center.y - 0.61f) > 0.03f)
                        wrong.Add($"bay {i}: nothing holds a wheel at {roller.name}");
                }
                foreach (var at in new[] { new Vector3(0f, 1f, 0f), new Vector3(0f, 1f, -6f), new Vector3(1.9f, 1f, 3f) })
                    if (!Physics.Raycast(bay + at, Vector3.down, out var floor, 2f) || Mathf.Abs(floor.point.y - center.y) > 0.02f || !floor.collider.GetComponentInParent<DriveSurfaceTag>())
                        wrong.Add($"bay {i}: no tagged floor at {at}");
                foreach (var c in Physics.OverlapBox(bay + Vector3.up * 1.5f, new Vector3(1.05f, 0.7f, 2.5f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    wrong.Add($"bay {i}: {c.name} where the car stands");
            }
            foreach (var r in hall.GetComponentsInChildren<MeshRenderer>())
                if (r.sharedMaterials.Any(m => !m || !m.shader || !m.shader.isSupported)) wrong.Add($"{r.name}: no material");
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void Seat_SeesItsCarAndScreen([Values(0, 1, 2, 3)] int theme, [Values(1, 4, 8)] int count)
        {
            Build(theme, count);
            var solid = hall.GetComponentsInChildren<MeshRenderer>().Where(r => !r.transform.IsChildOf(hall.Screen) && r.sharedMaterial.renderQueue < 2900)
                .Select(r => (r, mesh: r.GetComponent<MeshFilter>())).Where(r => r.mesh && r.mesh.sharedMesh && r.mesh.sharedMesh.isReadable)
                .Select(r => (r.r, points: r.mesh.sharedMesh.vertices.Select(r.r.transform.TransformPoint).ToArray(), faces: r.mesh.sharedMesh.triangles)).ToList();
            var wrong = new List<string>();
            for (int bay = 0; bay < count; bay++)
            {
                hall.FaceBay(bay);
                hall.CameraPoses(bay, count, out var seat, out var seatAt, out _, out _, out float fov);
                var turn = Quaternion.Inverse(Quaternion.LookRotation(seatAt - seat));
                Vector2 half = hall.ScreenSize * 0.5f;
                var looks = new List<(string what, Vector3 at)> { ("the car", hall.transform.position + new Vector3(DynoHall.BayX(bay, count), 1.3f, -2f)) };
                foreach (float x in new[] { -0.9f, -0.6f, -0.3f, 0f, 0.3f, 0.6f, 0.9f })
                    foreach (float y in new[] { -0.9f, 0f, 0.9f })
                        looks.Add(($"the screen at {x}, {y}", hall.ScreenCenter + new Vector3(x * half.x, y * half.y, -0.05f)));
                foreach (var (what, at) in looks)
                {
                    var seen = turn * (at - seat);
                    float up = Mathf.Abs(Mathf.Atan2(seen.y, seen.z)) * Mathf.Rad2Deg, side = Mathf.Abs(Mathf.Atan2(seen.x, seen.z)) * Mathf.Rad2Deg;
                    // the narrowest window the game plays in is 4:3
                    float wide = Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 4f / 3f) * Mathf.Rad2Deg;
                    if (up > fov * 0.5f || side > wide) wrong.Add($"bay {bay}: {what} is out of the picture ({side:F0} across of {wide:F0}, {up:F0} up of {fov * 0.5f:F0})");
                    foreach (var (r, points, faces) in solid)
                        if (r.bounds.IntersectRay(new Ray(seat, at - seat), out float near) && near < (at - seat).magnitude && Hit(seat, at, points, faces, out var where))
                            wrong.Add($"bay {bay}: {r.name} before {what} at {where - hall.transform.position}");
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong.Take(20)));
        }

        static bool Hit(Vector3 from, Vector3 to, Vector3[] points, int[] faces, out Vector3 where)
        {
            Vector3 d = to - from;
            where = default;
            for (int i = 0; i < faces.Length; i += 3)
            {
                Vector3 a = points[faces[i]], e1 = points[faces[i + 1]] - a, e2 = points[faces[i + 2]] - a, p = Vector3.Cross(d, e2);
                float det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-9f) continue;
                Vector3 t = from - a, q = Vector3.Cross(t, e1);
                float u = Vector3.Dot(t, p) / det, v = Vector3.Dot(d, q) / det, s = Vector3.Dot(e2, q) / det;
                if (u < 0f || v < 0f || u + v > 1f || s < 0.01f || s > 0.99f) continue;
                where = from + d * s;
                return true;
            }
            return false;
        }

        [Test]
        public void Halls_AreFourPlaces_AndOneGivesWayToTheNext()
        {
            Assert.AreEqual(4, DynoHall.MapIds.Distinct().Count());
            Build(0, 3);
            Assert.AreEqual(4, mode.MapOptionCount);
            for (int theme = 1; theme < 4; theme++)
            {
                mode.SetMapChoice(theme);
                mode.ShowMap();
                Assert.AreEqual(1, mode.GetComponentsInChildren<DynoHall>(true).Length, "the hall before is gone");
            }
            mode.HideMap();
            Assert.IsEmpty(mode.GetComponentsInChildren<DynoHall>(true));
        }
    }
}

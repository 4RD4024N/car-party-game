#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using CarParty.Cars;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    /// <summary>The modelled arenas in the Playground: every sumo and race start stands on floor, the race gates sit on
    /// the road, the sweeper turns, the pitch is walled.</summary>
    public class ArenaTests
    {
        [UnitySetUp]
        public IEnumerator LoadPlayground()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            // The fixed maps live in scenes of their own (split off by the editor's upkeep) - each sumo island and
            // race track one, the room's park one - loaded with their rounds; these checks look at all of them at once.
            // Not the menu's ground: the session manager loads that one by itself offline.
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(i);
                if (!path.Contains("/Scenes/Maps/") || path.EndsWith("/Map_Ground.unity")) continue;
                yield return SceneManager.LoadSceneAsync(System.IO.Path.GetFileNameWithoutExtension(path), LoadSceneMode.Additive);
            }
            yield return null;
        }

        static CarController OfflineCar() => Object.FindFirstObjectByType<LocalCarDriver>().GetComponent<CarController>();

        [UnityTest]
        public IEnumerator EverySumoStart_StandsOnTheFloor()
        {
            // One set per island scene (the sumo's own: the crown's maps are sets too, in scenes of their own).
            var arenas = Object.FindObjectsByType<SumoArenaSet>().Where(s => s.gameObject.scene.name.StartsWith("Map_Sumo"))
                .SelectMany(s => s.Arenas).ToList();
            Assert.AreEqual(6, arenas.Count, "six sumo islands");
            var car = OfflineCar();
            foreach (var arena in arenas)
            {
                // Drawn for eight (ArtSource/Arenas/SUMO_8P_BLENDER_PROMPT.md).
                Assert.AreEqual(8, arena.spawns.Length, $"{arena.name}: eight starts");
                // Eight cars: the four marks, then the starts found between them.
                var starts = new System.Collections.Generic.List<Vector3>();
                for (int i = 0; i < 8; i++)
                {
                    var pose = arena.SpawnPose(i, 0.3f);
                    foreach (var other in starts)
                        Assert.Greater(Vector3.Distance(other, pose.position), 3f, $"{arena.name} start {i + 1}: apart from the others");
                    starts.Add(pose.position);
                    car.Teleport(pose.position, pose.rotation);
                    yield return new WaitForSeconds(1f);
                    Vector3 local = pose.position - (arena.center ? arena.center.position : Vector3.zero);
                    Assert.AreEqual(4, car.GroundedWheelCount,
                        $"{arena.name} start {i + 1} (at {local}, facing {pose.rotation.eulerAngles.y:0}°, now {car.transform.position - pose.position}): on four wheels");
                    Assert.Greater(car.transform.position.y, arena.FloorY - 1f, $"{arena.name} start {i + 1}: didn't fall");
                }
            }
        }

        [UnityTest]
        public IEnumerator EveryRaceTrack_StartsOnTheRoadWithItsGatesOnTheLine()
        {
            // One set per track scene (the race's own: the combat race's maps are scenes of their own too).
            var tracks = Object.FindObjectsByType<RaceTrackSet>().Where(s => s.gameObject.scene.name.StartsWith("Map_Race"))
                .SelectMany(s => s.Tracks).ToList();
            Assert.AreEqual(4, tracks.Count, "four race tracks");
            var car = OfflineCar();
            foreach (var track in tracks)
            {
                Assert.GreaterOrEqual(track.gates.Length, 10, $"{track.name}: enough gates"); // İskoç Yaylaları has 10
                Assert.Greater(track.path.Length, 100, $"{track.name}: the bots' centre line");
                for (int g = 0; g < track.gates.Length; g++)
                {
                    float off = track.path.Min(p => Vector3.Distance(p, track.gates[g].position));
                    Assert.Less(off, 6f, $"{track.name} gate {g}: on the centre line");
                    Assert.IsTrue(Physics.Raycast(track.gates[g].position + Vector3.up * 2f, Vector3.down, 4f), $"{track.name} gate {g}: road under it");

                    // Its pillars: off the road (past its edge, no road surface under them), nothing in them to hit.
                    float road = RaceTrackSet.RoadHalfWidth(track.gates[g]);
                    Assert.Greater(road, 4f, $"{track.name} gate {g}: the road measured");
                    int pillars = 0;
                    foreach (Transform part in track.gates[g])
                    {
                        if (part.name != "Pillar") continue;
                        pillars++;
                        Assert.Greater(Mathf.Abs(part.localPosition.x), road, $"{track.name} gate {g}: pillar past the road's edge");
                        Assert.IsEmpty(part.GetComponentsInChildren<Collider>(), $"{track.name} gate {g}: a pillar a car could hit");
                        var under = Physics.RaycastAll(part.position + Vector3.up * 3f, Vector3.down, 8f)
                            .Where(h => h.collider.name.StartsWith("ROAD_")).ToList();
                        Assert.IsEmpty(under, $"{track.name} gate {g}: pillar standing on the road " +
                            $"(gate at {track.gates[g].position}, road {road:F1} m, pillar at {part.position}, " +
                            $"under it {string.Join(", ", under.Select(h => $"{h.collider.name} y {h.point.y:F1}"))})");
                    }
                    Assert.AreEqual(2, pillars, $"{track.name} gate {g}: two pillars");
                }
                var starts = new System.Collections.Generic.List<Vector3>();
                for (int i = 0; i < 8; i++)
                {
                    var pose = track.SpawnPose(i, 0.3f);
                    foreach (var other in starts)
                        Assert.Greater(Vector3.Distance(other, pose.position), 3f, $"{track.name} start {i + 1}: apart from the others");
                    starts.Add(pose.position);
                    car.Teleport(pose.position, pose.rotation);
                    yield return new WaitForSeconds(1f);
                    Assert.AreEqual(4, car.GroundedWheelCount, $"{track.name} start {i + 1}: on four wheels");
                    Assert.Greater(car.transform.position.y, track.fallY, $"{track.name} start {i + 1}: didn't fall");
                }
            }
        }

        [UnityTest]
        public IEnumerator EveryLobbySpawn_StandsInTheLobbyPark()
        {
            var gm = Object.FindFirstObjectByType<CarParty.Core.GameManager>();
            var lobby = GameObject.Find("Lobby");
            Assert.IsNotNull(lobby, "the lobby park (Map_Lobby) is loaded");
            Assert.IsNotNull(GameObject.Find("LobbyBall"), "the lobby's kick-about ball");
            var car = OfflineCar();
            for (int slot = 0; slot < 8; slot++)
            {
                var pose = gm.GetSpawnPose(slot);
                Assert.Less(Vector3.Distance(pose.position, lobby.transform.position), 60f, $"slot {slot}: on the lobby's plaza");
                car.Teleport(pose.position, pose.rotation);
                yield return new WaitForSeconds(1f);
                Assert.AreEqual(4, car.GroundedWheelCount, $"slot {slot}: on four wheels");
                Assert.Less(Vector3.Distance(car.transform.position, pose.position), 2f, $"slot {slot}: stays put");
            }
        }

        [UnityTest]
        public IEnumerator Sweeper_Turns()
        {
            // The arena's sweeper, not the stunt tracks' faster ones.
            var rotator = Object.FindObjectsByType<Rotator>()
                .FirstOrDefault(r => !r.transform.root.name.StartsWith("StuntMap"));
            Assert.IsNotNull(rotator, "the cross arena has its sweeper");
            var body = rotator.GetComponent<Rigidbody>();
            yield return new WaitForFixedUpdate();
            float before = body.rotation.eulerAngles.y;
            // One second of physics steps (independent of how fast the frames come).
            int steps = Mathf.RoundToInt(1f / Time.fixedDeltaTime);
            for (int i = 0; i < steps; i++) yield return new WaitForFixedUpdate();
            float turned = Mathf.Abs(Mathf.DeltaAngle(before, body.rotation.eulerAngles.y));
            Assert.That(turned, Is.InRange(30f, 40f), "35° in a second of physics");
        }

        [UnityTest]
        public IEnumerator FootballStadium_KeepsTheBallIn()
        {
            var football = Object.FindFirstObjectByType<FootballMode>();
            Assert.IsNotNull(football.Field);
            Assert.AreEqual(35f, football.GoalLine, 0.5f, "goal lines at ±35 m");
            // A hard shot at a side wall comes back onto the pitch.
            var ball = GameObject.Find("Ball").GetComponent<Rigidbody>();
            ball.position = football.Field.TransformPoint(new Vector3(0f, 2f, 0f));
            ball.linearVelocity = football.Field.TransformDirection(new Vector3(0f, 6f, 30f));
            yield return new WaitForSeconds(3f);
            Vector3 local = football.Field.InverseTransformPoint(ball.position);
            Assert.Less(Mathf.Abs(local.z), 24.5f, "inside the side walls (±24 m)");
            Assert.Greater(local.y, -1f, "still on the pitch");
        }
    }
}
#endif

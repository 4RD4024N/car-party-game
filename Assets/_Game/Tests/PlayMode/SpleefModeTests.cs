#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Modes.Hud;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    public class SpleefModeTests
    {
        GameManager gm;
        SpleefMode mode;
        NetworkPlayer[] players;
        PartyModeNet Net => PartyModeNet.Instance;

        [UnitySetUp]
        public IEnumerator StartRound()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.StartSolo(3);
            yield return WaitFor(() => NetworkPlayer.All.Count == 4 && GameManager.Instance.IsSpawned, "players");
            gm = GameManager.Instance;
            gm.SelectMode(gm.Modes.ToList().FindIndex(m => m is SpleefMode));
            SetField(gm.Modes.First(m => m is SpleefMode), "onlyArena", 0);
            gm.RequestStartMatch();
            yield return WaitFor(() => gm.State == GameState.Playing, "round", 25f);
            mode = (SpleefMode)gm.Mode;
            players = NetworkPlayer.All.OrderBy(p => p.Slot).ToArray();
            // Exercise rules using explicit Tick calls, without bots or the match loop advancing underneath them.
            gm.enabled = false;
            foreach (var p in players)
            {
                p.SetInputEnabled(false);
                var bot = p.GetComponent<BotDriver>();
                if (bot) bot.enabled = false;
            }
            yield return new WaitForSeconds(1.1f); // Spawn teleport grace expires; suspension settles.
            mode.Tick(0f);
        }

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                yield return WaitFor(() => !NetworkManager.Singleton.IsListening, "shutdown");
            }
            SessionManager.LastError = null;
        }

        static IEnumerator WaitFor(Func<bool> predicate, string what, float timeout = 6f)
        {
            float until = Time.realtimeSinceStartup + timeout;
            while (!predicate())
            {
                if (Time.realtimeSinceStartup > until) Assert.Fail("Timed out: " + what);
                yield return null;
            }
        }

        void FinishRound() => typeof(GameManager).GetMethod("EndRound", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(gm, null);

        static void SetField(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        [Test]
        public void FourPlayers_SpawnAroundTheWholeRing()
        {
            var spots = players.Select(p => mode.GetSpawnPose(p.Slot).position).ToArray();
            Assert.AreEqual(4, spots.Select(mode.CellAt).Distinct().Count());
            Vector3 middle = spots.Aggregate(Vector3.zero, (sum, p) => sum + p) / spots.Length;
            float radius = Vector3.Distance(spots[0], middle);
            for (int i = 0; i < spots.Length; i++)
            {
                Assert.That(Vector3.Distance(spots[i], middle), Is.EqualTo(radius).Within(0.01f));
                Assert.That(Vector3.Dot((spots[i] - middle).normalized, (spots[(i + 1) % spots.Length] - middle).normalized), Is.EqualTo(0f).Within(0.01f));
            }
        }

        [Test]
        public void FourPlayerArena_IsCompactAndItsEdgesMatchTheReplicatedFloor()
        {
            Assert.AreEqual(13, mode.ArenaSide);
            Assert.AreEqual(169 + 81, Net.CellCount, "the upper floor, then the lower floor");
            Assert.AreEqual(0, mode.CellAt(mode.CellCenter(0)));
            Assert.AreEqual(168, mode.CellAt(mode.CellCenter(168)));
            Assert.AreEqual(-1, mode.CellAt(mode.CellCenter(0) - Vector3.right * 4.1f));
            Assert.AreEqual(-1, mode.CellAt(mode.CellCenter(168) + Vector3.forward * 4.1f));
        }

        [UnityTest]
        public IEnumerator MissingSlot_DoesNotLeaveAnEmptySector()
        {
            // A mid-round departure: the room's RemoveBot command is intentionally lobby-only.
            players[1].NetworkObject.Despawn(destroy: true);
            yield return WaitFor(() => NetworkPlayer.All.Count == 3, "bot leaves");
            var spots = NetworkPlayer.All.Select(p => mode.GetSpawnPose(p.Slot).position).ToArray();
            Assert.AreEqual(3, spots.Select(mode.CellAt).Distinct().Count());
            var bounds = new Bounds(spots[0], Vector3.zero);
            foreach (var p in spots) bounds.Encapsulate(p);
            Assert.Greater(bounds.size.x, 30f, "participants spread to both sides rather than preserving vacant slots");
            Assert.Greater(bounds.size.z, 30f);
        }

        [Test]
        public void TimeoutWithMultipleSurvivors_AwardsNobody()
        {
            mode.Tick(150f);
            Assert.IsTrue(mode.IsRoundOver);
            FinishRound();
            Assert.IsEmpty(gm.RoundWinners);
            Assert.IsTrue(players.All(p => p.Score == 0));
        }

        [UnityTest]
        public IEnumerator LastOutBeforeTheWinner_ScoresSecondPlace()
        {
            // Two fall together first, a third a moment later; the fourth stays on the floor and wins.
            foreach (var p in new[] { players[1], players[2] })
                p.Teleport(mode.CellCenter(mode.CellAt(p.transform.position)) - Vector3.up * 20f, Quaternion.identity);
            yield return new WaitForSeconds(1.1f);
            mode.Tick(0f);
            mode.TrackPlacings(1f);
            Assert.IsFalse(mode.IsRoundOver, "two still on the floor");
            players[3].Teleport(mode.CellCenter(mode.CellAt(players[3].transform.position)) - Vector3.up * 20f, Quaternion.identity);
            yield return new WaitForSeconds(1.1f);
            mode.Tick(0f);
            mode.TrackPlacings(1f);
            Assert.IsTrue(mode.IsRoundOver);
            FinishRound();
            Assert.AreEqual(GameManager.WinPoints, players[0].Score);
            Assert.AreEqual(GameManager.PlacePoints[0], players[3].Score, "out last of the rest: second place");
            Assert.AreEqual(0, players[1].Score, "a tie that reaches last place scores nothing");
            Assert.AreEqual(0, players[2].Score);
        }

        [UnityTest]
        public IEnumerator LastGroundedPlayer_WinsTheRound()
        {
            foreach (var p in players.Skip(1))
                p.Teleport(mode.CellCenter(mode.CellAt(p.transform.position)) - Vector3.up * 20f, Quaternion.identity);
            yield return new WaitForSeconds(1.1f);
            mode.Tick(0f);
            Assert.IsTrue(mode.IsRoundOver);
            FinishRound();
            Assert.AreEqual(GameManager.WinPoints, players[0].Score);
            Assert.AreEqual(1, gm.RoundWinners.Count());
            Assert.IsTrue(players.Skip(1).All(p => p.Score == 0));
        }

        [UnityTest]
        public IEnumerator EveryoneFallsTogether_IsADraw()
        {
            foreach (var p in players)
                p.Teleport(p.transform.position - Vector3.up * 20f, Quaternion.identity);
            yield return new WaitForSeconds(1.1f);
            mode.Tick(0f);
            Assert.IsTrue(mode.IsRoundOver);
            FinishRound();
            Assert.IsEmpty(gm.RoundWinners);
            Assert.IsTrue(players.All(p => p.Score == 0));
        }

        [UnityTest]
        public IEnumerator LastCarStillInTheAir_IsNotAnEarlyWinner()
        {
            foreach (var p in players.Skip(1))
                p.Teleport(p.transform.position - Vector3.up * 20f, Quaternion.identity);
            players[0].Teleport(players[0].transform.position + Vector3.right * 250f + Vector3.up * 30f, Quaternion.identity);
            players[0].Car.Body.useGravity = false;
            yield return new WaitForSeconds(1.1f);
            mode.Tick(0f);
            Assert.IsFalse(mode.IsRoundOver, "the remaining car has no ground and must finish falling");
            Assert.IsEmpty(mode.EndRound());
        }

        [Test]
        public void ShrinkPreview_DoesNotDamageTiles_AndHudShowsTheCollapseDeadline()
        {
            mode.Tick(32f);
            Assert.AreEqual(PartyModeNet.Solid, PartyModeNet.StateOf(Net.Cell(0)));
            AssertChip("hud.spleef.shrink", 3f);
            mode.Tick(3f);
            Assert.AreEqual(PartyModeNet.Warning, PartyModeNet.StateOf(Net.Cell(0)));
            AssertChip("hud.spleef.collapse", 4f);
            mode.Tick(4f);
            AssertChip("hud.spleef.shrink", 4f);
        }

        // The HUD's chip for the floor's next squeeze: its key and its seconds (as the chip shows them, rounded up).
        void AssertChip(string key, float seconds)
        {
            var objective = new HudObjective();
            mode.FillHudObjective(objective);
            var chip = objective.Chips.Find(c => c.Key == key);
            Assert.AreEqual(key, chip.Key, $"the {key} chip");
            Assert.AreEqual(seconds, Mathf.Ceil(chip.Seconds), $"{key}: seconds");
        }

        [UnityTest]
        public IEnumerator OuterRing_WarnsThenFalls_AndResultsPreserveIt()
        {
            SetField(mode, "shrinkWarning", 1f);
            mode.Tick(35f);
            Assert.AreEqual(PartyModeNet.Warning, PartyModeNet.StateOf(Net.Cell(0)));
            Assert.AreEqual(PartyModeNet.Solid, PartyModeNet.StateOf(Net.Cell(mode.ArenaSide + 1)), "next ring remains safe");
            Assert.That(Net.CellDeadline(0) - Net.ServerNow, Is.InRange(0.9, 1.01));
            yield return new WaitForSeconds(1.1f);
            mode.Tick(0f);
            Assert.AreEqual(PartyModeNet.Gone, PartyModeNet.StateOf(Net.Cell(0)));
            mode.Tick(8f);
            Assert.AreEqual(PartyModeNet.Warning, PartyModeNet.StateOf(Net.Cell(mode.ArenaSide + 1)), "next ring follows on schedule");
            mode.EndRound();
            Assert.AreEqual(PartyModeNet.Gone, PartyModeNet.StateOf(Net.Cell(0)), "result screen keeps the final board");
            mode.BeginRound(players);
            Assert.AreEqual(PartyModeNet.Solid, PartyModeNet.StateOf(Net.Cell(0)));
            Assert.AreEqual(0, Net.CellDeadline(0));
            Assert.AreEqual(PartyModeNet.Solid, PartyModeNet.StateOf(Net.Cell(mode.ArenaSide + 1)));
        }

        [UnityTest]
        public IEnumerator WarningArtMoves_CollisionWaitsForGone_AndResetRestoresBoth()
        {
            int index = mode.CellAt(players[0].transform.position);
            var cell = GameObject.Find($"Cell_{index % mode.ArenaSide}_{index / mode.ArenaSide}").transform;
            var panel = GameObject.Find($"CellVisual_{index}").transform;
            var collider = cell.GetComponent<Collider>();
            Vector3 original = cell.position;
            Net.WarnCell(index, Net.ServerNow + 2);
            yield return new WaitForSeconds(1.7f);
            Assert.IsTrue(collider.enabled);
            Assert.AreEqual(original, cell.position, "warning art must not move the physics surface");
            Assert.That(panel.position.y, Is.LessThan(original.y - 0.1f), "the failing visual panel sinks before collapse");
            Net.SetCell(index, PartyModeNet.MakeCell(PartyModeNet.Gone, 0));
            yield return null;
            yield return null;
            Assert.IsFalse(collider.enabled, "collision stops independently of the falling animation");
            Assert.IsFalse(panel.gameObject.activeSelf, "the whole slab gives way to its broken pieces");
            var shards = UnityEngine.Object.FindObjectsByType<Transform>().Where(t => t.name == "CellShard" && t.gameObject.activeSelf).ToList();
            Assert.That(shards.Count, Is.GreaterThan(4), "the cell breaks into pieces");
            yield return new WaitForSeconds(0.6f);
            Assert.That(shards.Min(t => t.position.y), Is.LessThan(original.y - 1f), "the pieces fall");
            yield return new WaitForSeconds(1.4f);
            Assert.IsTrue(shards.All(t => !t.gameObject.activeSelf), "the pieces are gone once they have fallen away");
            mode.BeginRound(players);
            yield return null;
            yield return null;
            Assert.IsTrue(collider.enabled);
            Assert.IsTrue(panel.gameObject.activeSelf);
            Assert.AreEqual(original, panel.position);
            Assert.That(Quaternion.Angle(Quaternion.identity, panel.rotation), Is.LessThan(0.01f));
        }

        [UnityTest]
        public IEnumerator CampingAndReentry_DoNotExtendTheDeadline()
        {
            var player = players[0];
            int start = mode.CellAt(player.transform.position);
            yield return new WaitForSeconds(3.1f);
            mode.Tick(0f);
            Assert.AreEqual(PartyModeNet.Warning, PartyModeNet.StateOf(Net.Cell(start)));
            double deadline = Net.CellDeadline(start);
            Assert.That(deadline - Net.ServerNow, Is.InRange(1.9, 2.01));
            player.Teleport(mode.CellCenter(start + 1) + Vector3.up * 0.6f, Quaternion.identity);
            mode.Tick(0f);
            player.Teleport(mode.CellCenter(start) + Vector3.up * 0.6f, Quaternion.identity);
            mode.Tick(0f);
            Assert.AreEqual(deadline, Net.CellDeadline(start));
            yield return new WaitForSeconds(2.1f);
            mode.Tick(0f);
            Assert.AreEqual(PartyModeNet.Gone, PartyModeNet.StateOf(Net.Cell(start)));
        }
    }
}
#endif

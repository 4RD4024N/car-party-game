#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    /// <summary>Kristal Mağara's two floors. Ignored until its hooks are in (the replicated list has just the one floor).</summary>
    public class SpleefCrystalTests
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        GameManager gm;
        SpleefMode mode;
        NetworkPlayer[] players;
        PartyModeNet Net => PartyModeNet.Instance;

        int UpperCells => mode.ArenaSide * mode.ArenaSide;

        [UnitySetUp]
        public IEnumerator StartRound()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.StartSolo(3);
            yield return WaitFor(() => NetworkPlayer.All.Count == 4 && GameManager.Instance.IsSpawned, "players");
            gm = GameManager.Instance;
            var spleef = gm.Modes.First(m => m is SpleefMode);
            typeof(SpleefMode).GetField("onlyArena", Any).SetValue(spleef, 0);
            gm.SelectMode(gm.Modes.ToList().IndexOf(spleef));
            gm.RequestStartMatch();
            yield return WaitFor(() => gm.State == GameState.Playing, "round", 25f);
            mode = (SpleefMode)gm.Mode;
            if (Net.CellCount == UpperCells) Assert.Ignore("Kristal Mağara's hooks are not in yet");
            players = NetworkPlayer.All.OrderBy(p => p.Slot).ToArray();
            gm.enabled = false;
            foreach (var p in players)
            {
                p.SetInputEnabled(false);
                var bot = p.GetComponent<BotDriver>();
                if (bot) bot.enabled = false;
            }
            yield return new WaitForSeconds(1.1f);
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

        [Test]
        public void TheFloorsLineUp_AndEveryLowerCellMapsBackToItself()
        {
            Assert.AreEqual(mode.TotalCells, Net.CellCount);
            Assert.AreEqual(9 * 9, mode.TotalCells - UpperCells, "four cars: a 13 floor over a 9 floor");
            float top = mode.CellCenter(0).y;
            for (int i = UpperCells; i < mode.TotalCells; i++)
            {
                Vector3 c = mode.CellCenter(i);
                Assert.That(c.y, Is.EqualTo(top - 9f).Within(0.001f));
                Assert.AreEqual(i, mode.CellAt(c + Vector3.up * 0.5f), "a lower cell by its place");
                Assert.GreaterOrEqual(mode.CellAt(new Vector3(c.x, top + 0.5f, c.z)), 0, "the upper floor covers the lower one");
            }
        }

        [UnityTest]
        public IEnumerator FallingThroughTheUpperFloor_LandsOnTheLowerAndStaysIn()
        {
            int lower = UpperCells + 40; // the lower floor's middle
            Vector3 c = mode.CellCenter(lower);
            int above = mode.CellAt(new Vector3(c.x, mode.CellCenter(0).y + 0.5f, c.z));
            Net.SetCell(above, PartyModeNet.MakeCell(PartyModeNet.Gone, 0));
            yield return null;
            yield return null;
            players[1].Teleport(new Vector3(c.x, mode.CellCenter(0).y + 1f, c.z), Quaternion.identity);
            yield return new WaitForSeconds(2.5f);
            mode.Tick(0f);
            Assert.IsTrue(players[1].IsInWorld, "the second life");
            Assert.That(players[1].transform.position.y, Is.EqualTo(c.y).Within(1.5f), "on the lower floor");
            Assert.AreEqual(lower, mode.CellAt(players[1].transform.position));
        }

        [UnityTest]
        public IEnumerator FallingOffTheLowerFloor_IsOut_AndPastTheFirstFloorIsNot()
        {
            Vector3 start = players[1].transform.position;
            players[1].Teleport(start + Vector3.down * 12f, Quaternion.identity); // past the old 8 m line, still above the new one
            players[1].Car.Body.useGravity = false;
            yield return new WaitForSeconds(1.1f);
            mode.Tick(0f);
            Assert.IsTrue(players[1].IsInWorld, "above the kill plane under the lower floor");
            players[1].Car.Body.useGravity = true;
            players[2].Teleport(players[2].transform.position + Vector3.down * 20f, Quaternion.identity);
            yield return new WaitForSeconds(1.1f);
            mode.Tick(0f);
            Assert.IsFalse(players[2].IsInWorld, "under the lower floor's kill plane");
        }

        [Test]
        public void TheLowerFloorCrumblesTwiceAsFast()
        {
            int lower = UpperCells + 40, upper = mode.CellAt(mode.CellCenter(UpperCells / 2));
            var crumble = typeof(SpleefMode).GetMethod("Crumble", Any);
            double now = Net.ServerNow;
            crumble.Invoke(mode, new object[] { lower, now, -1f });
            crumble.Invoke(mode, new object[] { upper, now, -1f });
            Assert.AreEqual(PartyModeNet.Warning, PartyModeNet.StateOf(Net.Cell(lower)));
            Assert.That(Net.CellDeadline(upper) - now, Is.EqualTo(2.0).Within(0.01));
            Assert.That(Net.CellDeadline(lower) - now, Is.EqualTo(1.0).Within(0.01));
        }

        [Test]
        public void TheLowerRingsCloseTwiceAsOften()
        {
            mode.Tick(35f);
            int corner = UpperCells;
            int side = 9;
            Assert.AreEqual(PartyModeNet.Warning, PartyModeNet.StateOf(Net.Cell(corner)));
            Assert.AreEqual(PartyModeNet.Solid, PartyModeNet.StateOf(Net.Cell(corner + side + 1)));
            mode.Tick(4f); // half the upper floor's 8 s
            Assert.AreEqual(PartyModeNet.Warning, PartyModeNet.StateOf(Net.Cell(corner + side + 1)));
            Assert.AreEqual(PartyModeNet.Solid, PartyModeNet.StateOf(Net.Cell(mode.ArenaSide + 1)), "the upper floor's next ring waits");
        }
    }
}
#endif

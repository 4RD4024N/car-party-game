using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    /// <summary>Each arena's <see cref="BotGrid"/> gets built, covers the starts and routes round fixed obstacles.</summary>
    public class BotMapTests
    {
        GameManager gm;

        IEnumerator StartSolo(int bots)
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.StartSolo(bots);
            yield return WaitUntil(() => NetworkPlayer.All.Count == bots + 1, 6f, "bots join");
            gm = GameManager.Instance;
        }

        IEnumerator Leave()
        {
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                yield return WaitUntil(() => !NetworkManager.Singleton.IsListening, 5f, "shutdown");
            }
        }

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
            BotDriver.UseMap = true;
            BotGrid.Clear();
            yield return Leave();
            SessionManager.LastError = null;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float timeout, string what)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Timed out waiting for {what}");
                yield return null;
            }
        }

        IEnumerator PlayMode(int index)
        {
            gm.SelectMode(index);
            gm.RequestStartMatch();
            yield return WaitUntil(() => gm.State == GameState.Playing, 25f, $"{gm.Modes[index].DisplayName} playing");
        }

        static List<int> MappedModes(GameManager gm) =>
            Enumerable.Range(0, gm.Modes.Count).Where(i => gm.Modes[i].BotsUseGrid && gm.Modes[i].Navigation == null).ToList();


        /// <summary>Report, run by name: spots with a drivable floor over another, per arena.</summary>
        [UnityTest, Explicit("a report, run by name")]
        [Timeout(900000)]
        public IEnumerator EveryArena_FloorsReport()
        {
            yield return StartSolo(1);
            var report = new List<string>();
            for (int index = 0; index < gm.Modes.Count; index++)
            {
                var mode = gm.Modes[index];
                yield return PlayMode(index);
                var area = mode.BotArea;
                var starts = Enumerable.Range(0, 8).Select(s => mode.GetSpawnPose(s).position).ToList();
                float t = Time.realtimeSinceStartup;
                var (cells, stacked, reachable) = BotGrid.Levels(area, starts);
                float ms = (Time.realtimeSinceStartup - t) * 1000f;
                string map = mode.Navigation != null ? "own road graph" : mode.BotsUseGrid ? "grid" : "no map";
                report.Add($"{mode.DisplayName,-20} ({map}): {area.size.x:F0}x{area.size.z:F0} m, {cells} spots with ground, " +
                           $"{stacked} with a floor over another ({100f * stacked / Mathf.Max(1, cells):F1}%), " +
                           $"{reachable} upper ones driven to ({100f * reachable / Mathf.Max(1, cells):F1}%) [{ms:F0} ms]");
                yield return Leave();
                yield return StartSolo(1);
            }
            Debug.Log("[BotMapTests] floors:\n" + string.Join("\n", report));
        }

        /// <summary>Measurement, run by name: stuck count of three bots per arena for 20 s, without and with the map.</summary>
        [UnityTest, Explicit("long: a measurement, run by name")]
        [Timeout(1800000)]
        public IEnumerator Bots_RunIntoThingsLessWithTheMap()
        {
            const float Seconds = 20f;
            yield return StartSolo(3);
            var modes = MappedModes(gm);
            var report = new List<string>();
            int totalWithout = 0, totalWith = 0;
            foreach (int index in modes)
            {
                string name = gm.Modes[index].DisplayName;
                var counts = new int[2];
                for (int run = 0; run < 2; run++)
                {
                    BotDriver.UseMap = run == 1;
                    BotGrid.Clear();
                    yield return PlayMode(index);
                    var bots = NetworkPlayer.All.Where(p => p.IsBot).Select(p => p.GetComponent<BotDriver>()).ToList();
                    var before = bots.Select(d => d.Unsticks).ToList();
                    float end = Time.realtimeSinceStartup + Seconds;
                    while (Time.realtimeSinceStartup < end && gm.State == GameState.Playing) yield return null;
                    counts[run] = bots.Select((d, i) => d ? d.Unsticks - before[i] : 0).Sum();
                    yield return Leave();
                    yield return StartSolo(3);
                }
                totalWithout += counts[0];
                totalWith += counts[1];
                report.Add($"{name}: without the map {counts[0]}, with it {counts[1]}");
            }
            Debug.Log($"[BotMapTests] stuck and backed out, 3 bots x {Seconds} s per mode:\n" + string.Join("\n", report) +
                      $"\nIn all: without {totalWithout}, with {totalWith}");
            Assert.LessOrEqual(totalWith, totalWithout, "the map does not make bots run into more things");
        }
    }
}

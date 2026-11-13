#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
    /// <summary>The vote between rounds, the eliminated's drones and the drift zones' shape, played with bots.</summary>
    public class RoundExtrasTests
    {
        GameManager gm;
        NetworkPlayer Local => NetworkPlayer.Local;

        IEnumerator StartSolo(int bots)
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.StartSolo(bots);
            yield return WaitUntil(() => NetworkPlayer.All.Count == bots + 1, 6f, "bots join");
            gm = GameManager.Instance;
        }

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                yield return WaitUntil(() => !NetworkManager.Singleton.IsListening, 5f, "shutdown");
            }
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

        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
        static T Property<T>(object owner, string name) => (T)owner.GetType().GetProperty(name, Hidden).GetValue(owner);

        // The round's clock runs out now.
        void EndTheRound() => typeof(GameMode).GetProperty(nameof(GameMode.TimeRemaining)).GetSetMethod(true).Invoke(gm.Mode, new object[] { 0f });

        void SetRules(Action<MatchRulesEdit> edit)
        {
            var rules = new MatchRulesEdit { Rules = gm.Rules };
            edit(rules);
            gm.SetRules(rules.Rules);
        }

        sealed class MatchRulesEdit { public MatchRules Rules; }

        void Only(params Type[] types)
        {
            gm.SetAllModes(false);
            var all = gm.Modes.ToList();
            foreach (var type in types) gm.ToggleMode(all.FindIndex(m => m.GetType() == type));
        }

        IEnumerator StartMatch()
        {
            yield return null;
            Assert.IsTrue(gm.CanStartMatch, "single player starts without readying up");
            gm.RequestStartMatch();
            yield return WaitUntil(() => gm.State == GameState.Playing, 40f, "playing");
        }

        [UnityTest]
        public IEnumerator Vote_ChoosesTheNextMode_AndLastPlacePicksTheTwist()
        {
            yield return StartSolo(3);
            Only(typeof(SumoMode), typeof(DerbyMode), typeof(TronMode), typeof(SpleefMode));
            yield return StartMatch();
            var first = gm.Mode;
            EndTheRound();
            yield return WaitUntil(() => gm.State == GameState.RoundEnd, 3f, "the round's end");
            yield return WaitUntil(() => gm.VoteOpen, GameManager.RoundShowSeconds + 3f, "the vote (after the round's sequence)");

            var vote = gm.Vote;
            var offered = Enumerable.Range(0, RoundVote.Choices).Select(vote.ModeAt).Where(i => i >= 0).Select(i => gm.Modes[i]).ToList();
            Assert.AreEqual(RoundVote.Choices, offered.Count, "three modes on offer");
            Assert.IsFalse(offered.Contains(first), "not the mode just played");
            Assert.AreNotEqual(GameManager.NoPlayer, vote.Picker, "someone picks the twist");
            Assert.AreEqual(NetworkPlayer.All.Min(p => p.Score), GameManager.FindPlayer(vote.Picker).Score, "the one furthest behind picks");

            // This machine's player has its say (a twist if it is the picker), the bots theirs: it closes early.
            gm.CastVote(1);
            yield return WaitUntil(() => gm.State == GameState.Countdown || gm.State == GameState.Loading, GameManager.VoteSeconds + 3f, "the vote closing");
            yield return WaitUntil(() => gm.State == GameState.Countdown, 40f, "the next round");

            Assert.IsTrue(offered.Contains(gm.Mode), $"the next mode was on the ballot, got {gm.Mode.DisplayName}");
            Assert.AreNotEqual(RoundMutator.None, gm.Mutator, "the picked twist is on the round");
            Assert.IsFalse(string.IsNullOrEmpty(gm.TwistBy), "and says who picked it");
            Assert.IsFalse(gm.VoteOpen, "the vote is closed");
        }

        [UnityTest]
        public IEnumerator Vote_Off_GoesStraightOn()
        {
            yield return StartSolo(1);
            SetRules(r => r.Rules.VoteRule = (byte)MatchRules.RoundVoteRule.Off);
            Only(typeof(SumoMode), typeof(DerbyMode), typeof(TronMode));
            yield return StartMatch();
            EndTheRound();
            yield return WaitUntil(() => gm.State == GameState.RoundEnd, 3f, "the round's end");
            Assert.That(gm.StateTimeRemaining, Is.GreaterThan(GameManager.RoundShowSeconds - 1f), "room for the round's sequence (A-01)");
            bool opened = false;
            float end = Time.realtimeSinceStartup + 60f;
            while (gm.State == GameState.RoundEnd && Time.realtimeSinceStartup < end)
            {
                opened |= gm.VoteOpen;
                yield return null;
            }
            Assert.IsFalse(opened, "no vote with the setting off");
            Assert.AreNotEqual(GameState.RoundEnd, gm.State, "the next round came");
        }

        [UnityTest]
        public IEnumerator Drone_TheEliminatedFlyAndDropOnTheCarsStillIn()
        {
            yield return StartSolo(3);
            Only(typeof(SumoMode));
            yield return StartMatch();
            Assert.IsTrue(gm.ChaosOpen, "drones over sumo");
            Assert.IsFalse(ChaosDrone.Instance.Flying, "not while still in the round");

            Local.Teleport(Local.transform.position + Vector3.down * 60f, Local.transform.rotation);
            yield return WaitUntil(() => !Local.IsInWorld, 5f, "out of the round");
            yield return WaitUntil(() => ChaosDrone.Instance.Flying, 2f, "flying");
            Assert.IsTrue(GameObject.Find("DroneAim"), "the aim's ring is on the ground");

            var victim = NetworkPlayer.All.First(p => p.IsBot && p.IsInWorld);
            var at = victim.transform.position;
            gm.RequestChaosStrike(at);
            yield return WaitUntil(() => GameObject.Find("Tyre"), 2f, "a tyre falling");
            float lifted = 0f;
            float end = Time.realtimeSinceStartup + GameManager.ChaosFallSeconds + 2f;
            while (Time.realtimeSinceStartup < end && gm.State == GameState.Playing)
            {
                if (victim.IsInWorld && victim.Car) lifted = Mathf.Max(lifted, victim.Car.Velocity.y);
                yield return null;
            }
            Assert.Greater(lifted, 2f, "the tyre threw the car up");

            // A second drop straight after is too soon.
            int before = Field<IList>(gm, "chaosStrikes").Count;
            gm.RequestChaosStrike(at);
            yield return null;
            yield return null;
            if (gm.State == GameState.Playing)
                Assert.AreEqual(before, Field<IList>(gm, "chaosStrikes").Count, "the host holds it to the cooldown");
        }

        [UnityTest]
        public IEnumerator Drone_Setting_Off_NobodyFlies()
        {
            yield return StartSolo(2);
            SetRules(r => r.Rules.NoChaos = true);
            Only(typeof(SumoMode));
            yield return StartMatch();
            Assert.IsFalse(gm.ChaosOpen);
            Local.Teleport(Local.transform.position + Vector3.down * 60f, Local.transform.rotation);
            yield return WaitUntil(() => !Local.IsInWorld, 5f, "out of the round");
            yield return null;
            yield return null;
            Assert.IsFalse(ChaosDrone.Instance.Flying, "the old spectator camera");
        }

        [UnityTest]
        public IEnumerator DriftZones_AreBandsAlongTheOutsideEdge()
        {
            yield return StartSolo(1);
            Only(typeof(DriftMode));
            yield return StartMatch();
            var mode = (DriftMode)gm.Mode;
            var course = Field<List<Vector3>>(mode, "course");
            float width = Property<float>(mode, "ActiveCourseWidth");
            float depth = Property<float>(mode, "ZoneDepth");
            int n = course.Count;
            Assert.IsTrue(GameObject.Find("DriftCourseMarks"), "the zones are painted");

            int runs = 0, inside = 0;
            bool wasIn = false;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = course[i], forward = (course[(i + 1) % n] - course[(i - 1 + n) % n]).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                Assert.IsFalse(mode.InZone(p), "the middle of the road is never in a zone");
                bool here = false;
                foreach (float side in new[] { -1f, 1f })
                {
                    if (mode.InZone(p + right * side * (width * 0.5f - 0.3f - depth * 0.5f))) here = true;
                    Assert.IsFalse(mode.InZone(p + right * side * (width * 0.5f - depth - 1.5f)), "nor further in than the zone reaches");
                }
                if (here)
                {
                    inside++;
                    if (!wasIn) runs++;
                }
                wasIn = here;
            }
            Debug.Log($"[RoundExtras] drift zones: {runs} runs over {inside} of {n} samples, depth {depth}");
            Assert.GreaterOrEqual(runs, 3, "a zone on several bends");
            Assert.Less(inside, n / 3, "they are short stretches of the road, not all of it");
        }
    }
}
#endif

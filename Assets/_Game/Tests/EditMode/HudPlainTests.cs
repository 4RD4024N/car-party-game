using System.Collections.Generic;
using System.Linq;
using CarParty.Modes.Hud;
using CarParty.Players;
using CarParty.UI.Hud;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The plain HUD's sums (docs/HUD_SIMPLIFY.md): which side a threat is drawn on, which rows are left, when words stop.</summary>
    public class HudPlainTests
    {
        [TestCase(0f, 0f, 20f, 0f)]
        [TestCase(20f, 0f, 0f, 90f)]
        [TestCase(0f, 5f, -20f, 180f)]
        [TestCase(-20f, 0f, 0f, 270f)]
        public void AThreatIsDrawnOnTheSideItComesFrom(float x, float y, float z, float bearing) =>
            Assert.That(HudThreat.Bearing(new Vector3(0f, -0.4f, 1f), Vector3.zero, new Vector3(x, y, z)), Is.EqualTo(bearing).Within(0.1f));

        [Test]
        public void NearerIsBolderAndFaster()
        {
            Assert.That(HudThreat.NearAt(200f), Is.EqualTo(0f));
            Assert.That(HudThreat.NearAt(4f), Is.EqualTo(1f));
            Assert.That(HudThreat.Interval(HudThreat.NearAt(20f)), Is.LessThan(HudThreat.Interval(HudThreat.NearAt(90f))));
        }

        [Test]
        public void OnlyTheNearestThreatsStay()
        {
            var all = new List<HudThreat> { new() { Near = 0.2f }, new() { Near = 0.9f }, new() { Near = 0.5f } };
            HudThreat.KeepNearest(all, 2);
            Assert.That(all.ConvertAll(t => t.Near), Is.EqualTo(new[] { 0.9f, 0.5f }));
        }

        static List<HudRankEntry> Field(int count)
        {
            var all = new List<HudRankEntry>();
            for (int i = 0; i < count; i++)
                all.Add(new HudRankEntry { Rank = i + 1, Team = -1, Kind = i == 0 ? HudValueKind.None : HudValueKind.GapSeconds, Value = i * 2f });
            return all;
        }

        [Test]
        public void EveryRowHasTheGapToTheCarAhead()
        {
            var all = Field(8);
            all[5] = new HudRankEntry { Rank = 6, Team = -1, Kind = HudValueKind.GapSeconds, Value = 8f }; // side by side with the fifth
            HudTower.Intervals(all);
            Assert.AreEqual("hud.tower.interval", all[0].ValueKey, "the leader's row names the column");
            Assert.That(all.GetRange(1, 7).ConvertAll(e => e.Value), Is.EqualTo(new[] { 2f, 2f, 2f, 2f, 0f, 4f, 2f }));
            foreach (var e in all.GetRange(1, 7)) Assert.That(HudFormat.Value(e), Does.StartWith("+"), "none is empty");
        }

        [Test]
        public void TheLeadersOwnStopIsNotInTheGapOfTwoOthers()
        {
            // the leader lost ten seconds on the road between the second and the third, who are half a second apart
            var all = Field(3);
            all[1] = new HudRankEntry { Rank = 2, Team = -1, Kind = HudValueKind.GapSeconds, Value = 2f, AheadKind = HudValueKind.GapSeconds, Ahead = 2f };
            all[2] = new HudRankEntry { Rank = 3, Team = -1, Kind = HudValueKind.GapSeconds, Value = 12.5f, AheadKind = HudValueKind.GapSeconds, Ahead = 0.5f };
            HudTower.Intervals(all);
            Assert.That(all.GetRange(1, 2).ConvertAll(e => e.Value), Is.EqualTo(new[] { 2f, 0.5f }));
        }

        [Test]
        public void SecondsAndMetresAreNotSubtracted()
        {
            var all = Field(3);
            all[2] = new HudRankEntry { Rank = 3, Team = -1, Kind = HudValueKind.GapMetres, Value = 120f };
            HudTower.Intervals(all);
            Assert.AreEqual(2f, all[1].Value);
            Assert.AreEqual(HudValueKind.None, all[2].Kind);
        }

        [Test]
        public void BehindAWinnerTheGapsGoOn()
        {
            var all = Field(3);
            all[0] = new HudRankEntry { Rank = 1, Team = -1, State = HudRankState.Finished, ValueKey = "hud.state.finished" };
            HudTower.Intervals(all);
            Assert.AreEqual("hud.state.finished", all[0].ValueKey);
            Assert.That(all.GetRange(1, 2).ConvertAll(e => e.Value), Is.EqualTo(new[] { 2f, 2f }));
        }

        [Test]
        public void AScoreKeepsItsOwnNumber()
        {
            var all = new List<HudRankEntry>();
            for (int i = 0; i < 5; i++) all.Add(new HudRankEntry { Rank = i + 1, Team = -1, Kind = HudValueKind.Count, Value = 100f - i * 10f });
            HudTower.Intervals(all);
            Assert.That(all.ConvertAll(e => e.Value), Is.EqualTo(new[] { 100f, 90f, 80f, 70f, 60f }));
            Assert.IsNull(all[0].ValueKey);
        }

        [Test]
        public void EveryLineTheHudKeepsQuietIsInTheTables()
        {
            foreach (string language in new[] { "tr", "en" })
            {
                string table = System.IO.File.ReadAllText($"Assets/_Game/Resources/Loc/{language}.json");
                foreach (string key in HudSay.Keys) Assert.That(table, Does.Contain($"\"{key}\":"), $"{key} in {language}");
            }
        }

        [Test]
        public void WhatASignTellsIsNotWritten()
        {
            Assert.IsTrue(HudSay.Sub(new HudText("hud.race.gate", 2f, 9f)).IsEmpty);
            Assert.IsTrue(HudSay.Main(new HudText("hud.elim.left", 5f)).IsEmpty);
            Assert.IsFalse(HudSay.Main(new HudText("hud.race.rank", 2f, 8f)).IsEmpty);
            Assert.IsFalse(HudSay.Shows(new HudChip(HudChipKind.Event, "hud.spleef.shrink", 20f)), "a countdown far from its end");
            Assert.IsTrue(HudSay.Shows(new HudChip(HudChipKind.Event, "hud.spleef.shrink", 4f)));
            Assert.IsFalse(HudSay.CenterSub(new HudText("hud.race.closing.sub", 12f)).IsEmpty, "a number stays");
        }

        [Test]
        public void APassCountsOnceItHolds()
        {
            var place = new PlaceWatch();
            Assert.AreEqual(0, place.Step(3, 8, 0f));
            Assert.AreEqual(0, place.Step(2, 8, 1f), "side by side");
            Assert.AreEqual(0, place.Step(3, 8, 1.1f));
            Assert.AreEqual(0, place.Step(3, 8, 5f), "it came to nothing");
            place.Step(2, 8, 6f);
            Assert.AreEqual(1, place.Step(2, 8, 6f + PlaceWatch.Hold), "got by");
            Assert.AreEqual(1, place.Step(2, 8, 7f));
            Assert.AreEqual(0, place.Step(3, 8, 7.1f), "taken back: no mark that says otherwise");
            Assert.AreEqual(-1, place.Step(3, 8, 7.1f + PlaceWatch.Hold));
            Assert.AreEqual(0, place.Step(3, 8, 7.2f + PlaceWatch.Hold + PlaceWatch.ShownFor), "for a moment");
            place.Step(4, 8, 12f);
            Assert.AreEqual(-1, place.Step(4, 8, 12f + PlaceWatch.Hold), "another went by");
            Assert.AreEqual(0, place.Step(3, 7, 20f), "somebody left");
            Assert.AreEqual(0, place.Step(3, 7, 21f));
        }

        [Test]
        public void ALapIsNamedAfterTheGreatestThingItBeat()
        {
            Assert.AreEqual(LapRecord.None, LapRecords.Of(60f, -1f, -1f, 0f, out _), "the first lap ever");
            Assert.AreEqual(LapRecord.None, LapRecords.Of(60f, 59f, 61f, 58f, out _), "slower than its own best");
            Assert.AreEqual(LapRecord.Own, LapRecords.Of(60f, 61.5f, 58f, 55f, out float gain));
            Assert.AreEqual(1.5f, gain, 0.001f);
            Assert.AreEqual(LapRecord.Race, LapRecords.Of(57f, 61f, 58f, 55f, out _));
            Assert.AreEqual(LapRecord.Track, LapRecords.Of(54f, 61f, 58f, 55f, out gain));
            Assert.AreEqual(1f, gain, 0.001f, "over the record, not over the last lap");
            Assert.AreEqual(LapRecord.Track, LapRecords.Of(53.5f, 54f, 58f, 55f, out gain));
            Assert.AreEqual(0.5f, gain, 0.001f, "the record fell a lap ago");
        }

        [Test]
        public void EverySignsWordsAreInBothLanguages()
        {
            foreach (string lang in new[] { "tr", "en" })
            {
                string table = Resources.Load<TextAsset>("Loc/" + lang).text;
                foreach (string key in new[] { "hud.sign.park", "hud.sign.contested", "hud.sign.still", "hud.sign.drive", "hud.sign.fast", "hud.cops.bust.you",
                             "hud.cops.bust.cop", "hud.cops.load", "hud.night.task", "ui.watch.player", "ui.watch.drone.wait", "ui.watch.drone.ready", "ui.watch.bet", "ui.watch.bet.placed" })
                    StringAssert.Contains("\"" + key + "\"", table, lang);
            }
        }

        [Test]
        public void SignsKeepWithinTheScreenLayerAndClearThemselves()
        {
            var layer = new HudSigns();
            bool Eye(Vector3 world, out Vector2 at, out float metre)
            {
                at = new Vector2(world.x, world.y);
                metre = 100f;
                return world.z > 0f;
            }
            int Shown() => layer.Children().Count(c => c.style.display == UnityEngine.UIElements.DisplayStyle.Flex);
            var signs = new List<HudSign>
            {
                new() { Icon = HudIcon.Parking, Own = true, Share = 0.5f },
                new() { Icon = HudIcon.Crown, Position = new Vector3(1f, 1f, 5f), Share = 0.5f },
                new() { Icon = HudIcon.Handcuffs, Position = new Vector3(1f, 1f, -5f), Share = 0.5f }, // behind the camera
            };
            layer.Refresh(signs, Vector2.zero, Eye, 1f);
            Assert.AreEqual(2, Shown());
            layer.Clear();
            Assert.AreEqual(0, Shown());
        }

        [Test]
        public void WordsComeWithASignTheFirstTimesOnly()
        {
            bool before = ProfilePrefs.Trying;
            var hints = Core.GameSettings.Hints;
            Core.GameSettings.Hints = Core.HintWords.FirstTimes;
            ProfilePrefs.Trying = true;
            try
            {
                string key = "CarParty.HudTaught.test";
                ProfilePrefs.SetInt(key, 0);
                Assert.IsTrue(HudTeach.Words("test"));
                Assert.IsTrue(HudTeach.Words("test"), "the same meeting");
                Assert.That(ProfilePrefs.GetInt(key, 0), Is.EqualTo(1), "counted once");
                ProfilePrefs.SetInt("CarParty.HudTaught.test2", HudTeach.Times);
                Assert.IsFalse(HudTeach.Words("test2"));
                Core.GameSettings.Hints = Core.HintWords.Always;
                Assert.IsTrue(HudTeach.Words("test2"), "asked for always");
                Core.GameSettings.Hints = Core.HintWords.Off;
                Assert.IsFalse(HudTeach.Words("test3"), "asked for never");
                Assert.That(ProfilePrefs.GetInt("CarParty.HudTaught.test3", 0), Is.EqualTo(0), "not counted while off");
            }
            finally
            {
                Core.GameSettings.Hints = hints;
                if (!before) ProfilePrefs.Trying = false;
            }
        }
    }
}

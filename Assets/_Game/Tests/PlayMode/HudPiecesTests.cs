using System.Collections.Generic;
using System.Linq;
using CarParty.Modes.Hud;
using CarParty.UI.Hud;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.Tests
{
    /// <summary>The shared HUD pieces (H-03): eight cars apart on the progress strip, slots, one event at a time.</summary>
    public class HudPiecesTests
    {
        [Test]
        public void ProgressStrip_EightBunchedCarsStayApart()
        {
            var strip = new HudProgressStrip();
            var dots = new List<HudProgressStrip.Dot>();
            HudDemo.FillProgress(dots); // eight cars in bunches of two and three
            strip.Refresh(dots);
            var shown = strip.Query(className: "progress-dot").ToList();
            Assert.AreEqual(8, shown.Count);

            // Any two closer than a dot's width along the line are on different lanes.
            var placed = shown.Select(d => (left: d.style.left.value.value, top: d.style.top.value.value)).OrderBy(d => d.left).ToList();
            for (int i = 1; i < placed.Count; i++)
                if (placed[i].left - placed[i - 1].left < 2f) // percent of the line, about a dot
                    Assert.AreNotEqual(placed[i - 1].top, placed[i].top, $"dots {i - 1} and {i} on top of each other");
            Assert.AreEqual(1, shown.Count(d => d.ClassListContains("progress-dot--local")), "the local car marked");
        }

        [Test]
        public void Slots_NoneMeansNoPlate()
        {
            var slots = new HudSlots();
            slots.Refresh(new List<HudSlot>());
            Assert.AreEqual(DisplayStyle.None, slots.style.display.value);
            var data = new List<HudSlot>();
            HudDemo.FillSlots(data);
            slots.Refresh(data);
            Assert.AreEqual(DisplayStyle.Flex, slots.style.display.value);
            Assert.AreEqual(2, slots.Query(className: "hud-slot").ToList().Count(s => s.style.display.value != DisplayStyle.None));
            // Never an icon alone: each card carries its name under the square.
            var names = slots.Query<Label>(className: "hud-slot-name").ToList().Where(l => l.style.display.value != DisplayStyle.None).ToList();
            Assert.AreEqual(2, names.Count, "a name under each slot");
            Assert.IsTrue(names.All(l => !string.IsNullOrEmpty(l.text)), "the names are filled");
        }

        [Test]
        public void Center_OneEventAtATime()
        {
            var center = new HudCenter();
            center.Push(new HudText("hud.race.wrongway"));
            center.Push(new HudText("hud.race.finallap.big"));
            center.Tick();
            Assert.IsTrue(center.Busy, "the first one shows");
            center.Tick();
            Assert.IsTrue(center.Busy, "the second waits its turn");
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using CarParty.Modes.Hud;
using CarParty.UI.Hud;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.Tests
{
    /// <summary>The shared HUD pieces (H-03): slots, one event at a time.</summary>
    public class HudPiecesTests
    {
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

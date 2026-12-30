using System.Collections.Generic;
using System.Linq;
using CarParty.Localization;
using CarParty.Players;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class PaintCatalogTests
    {
        [Test]
        public void SavedPaintsKeepTheirColour()
        {
            for (int i = 0; i < NetworkPlayer.SlotColors.Length; i++) Assert.AreEqual(NetworkPlayer.SlotColors[i], PaintCatalog.Colors[i]);
            Assert.AreEqual(new Color(0.086f, 0.118f, 0.18f), PaintCatalog.Colors[8]);
            Assert.AreEqual(new Color(0.88f, 0.66f, 0.12f), PaintCatalog.Colors[15]);
        }

        [Test]
        public void EveryPaintFitsTheNetworkAndIsListedOnce()
        {
            Assert.LessOrEqual(PaintCatalog.Count, sbyte.MaxValue);
            CollectionAssert.AreEquivalent(Enumerable.Range(0, PaintCatalog.Count), PaintCatalog.Order);
        }

        [Test]
        public void CodesRunFromOneInEveryFamily()
        {
            foreach (PaintFamily family in System.Enum.GetValues(typeof(PaintFamily)))
            {
                var numbers = PaintCatalog.Order.Where(i => PaintCatalog.Paints[i].Family == family).Select(i => PaintCatalog.Paints[i].Number).ToArray();
                Assert.IsNotEmpty(numbers, family.ToString());
                CollectionAssert.AreEqual(Enumerable.Range(1, numbers.Length), numbers, family.ToString());
            }
            Assert.AreEqual("R04", PaintCatalog.Paints[18].Code);
            Assert.AreEqual("#B8121A", PaintCatalog.Paints[18].Hex);
        }

        [Test]
        public void NoTwoPaintsShareAColourOrAName()
        {
            var colours = new HashSet<string>();
            var names = new HashSet<string>();
            for (int i = 0; i < PaintCatalog.Count; i++)
            {
                Assert.IsTrue(Loc.Has("color." + i), "color." + i);
                Assert.IsTrue(colours.Add(PaintCatalog.Paints[i].Hex), PaintCatalog.Paints[i].Hex);
                Assert.IsTrue(names.Add(PlayerProfile.ColorName(i)), PlayerProfile.ColorName(i));
            }
            foreach (PaintFamily family in System.Enum.GetValues(typeof(PaintFamily))) Assert.IsTrue(Loc.Has(PaintCatalog.FamilyKey(family)));
        }
    }
}

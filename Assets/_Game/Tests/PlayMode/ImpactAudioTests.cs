using CarParty.Audio;
using CarParty.Impact;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>What a hit sounds like (docs/IMPACT_TASKS.md CS-02), a scrape's state (CF-02) and a hit's feel (CD-01).</summary>
    public class ImpactAudioTests
    {
        readonly ImpactAudio.Layer[] layers = new ImpactAudio.Layer[ImpactAudio.MaxLayers];

        static ImpactEvent Hit(ImpactSurface surface, ImpactOther other, float speed, float equivalent) => new()
        {
            point = Vector3.zero, normal = Vector3.back, speed = speed, equivalent = equivalent, surface = surface, other = other,
        };

        static bool IsBody(AudioClip clip) =>
            SoundBank.SameSound(clip, SoundBank.Tap) || SoundBank.SameSound(clip, SoundBank.Bump) || SoundBank.SameSound(clip, SoundBank.Clank)
            || SoundBank.SameSound(clip, SoundBank.Crunch) || SoundBank.SameSound(clip, SoundBank.Thud) || clip == SoundBank.Glass;

        [Test]
        public void Cone_NeverThumps()
        {
            foreach (float speed in new[] { 3f, 8f, 15f, 25f, 40f })
            {
                var e = Hit(ImpactSurface.Plastic, ImpactOther.Prop, speed, ImpactEvent.EquivalentSpeed(speed, 800f, 3f));
                int n = ImpactAudio.Layers(e, layers);
                Assert.Greater(n, 0, $"{speed} m/s: silent");
                for (int i = 0; i < n; i++)
                {
                    Assert.IsFalse(IsBody(layers[i].clip), $"{speed} m/s: a body layer ({layers[i].clip.name}) on a cone");
                    Assert.IsTrue(ImpactAudio.IsTakeOf(layers[i].clip, ImpactSound.Plastic), $"{speed} m/s: {layers[i].clip.name}");
                }
            }
        }

        [Test]
        public void Wall_IsTheOldCrashAndTheWallsOwnSound()
        {
            var e = Hit(ImpactSurface.Concrete, ImpactOther.World, 25f, 25f);
            int n = ImpactAudio.Layers(e, layers);
            var body = new (AudioClip, float)[5];
            int b = SoundBank.ImpactLayers(25f, body);
            // Every old layer, as loud as before.
            for (int j = 0; j < b; j++)
            {
                bool found = false;
                for (int i = 0; i < n; i++)
                    if (SoundBank.SameSound(layers[i].clip, body[j].Item1) && Mathf.Approximately(layers[i].volume, body[j].Item2)) found = true;
                Assert.IsTrue(found, $"old layer {body[j].Item1.name} missing or quieter");
            }
            bool concrete = false, gravel = false;
            for (int i = 0; i < n; i++)
            {
                concrete |= ImpactAudio.IsTakeOf(layers[i].clip, ImpactSound.Concrete);
                gravel |= ImpactAudio.IsTakeOf(layers[i].clip, ImpactSound.Gravel);
            }
            Assert.IsTrue(concrete && gravel, "the wall's own crack and grit");
        }

        [Test]
        public void CarOnCarAndWeapons_SoundAsBefore()
        {
            var body = new (AudioClip, float)[5];
            foreach (var e in new[] { Hit(ImpactSurface.MetalCar, ImpactOther.Car, 12f, 12f), ImpactEvent.Legacy(Vector3.zero, 12f) })
            {
                int n = ImpactAudio.Layers(e, layers);
                int b = SoundBank.ImpactLayers(12f, body);
                Assert.AreEqual(b, n);
                for (int i = 0; i < n; i++)
                {
                    Assert.IsTrue(SoundBank.SameSound(body[i].Item1, layers[i].clip), $"{body[i].Item1.name} / {layers[i].clip.name}");
                    Assert.AreEqual(body[i].Item2, layers[i].volume, 1e-4f);
                }
            }
        }

        [Test]
        public void EachMaterial_HasItsOwnSound()
        {
            var expected = new (ImpactSurface surface, ImpactSound sound)[]
            {
                (ImpactSurface.MetalBarrier, ImpactSound.Metal), (ImpactSurface.Concrete, ImpactSound.Concrete),
                (ImpactSurface.Wood, ImpactSound.Wood), (ImpactSurface.Plastic, ImpactSound.Plastic),
                (ImpactSurface.Rubber, ImpactSound.Rubber), (ImpactSurface.Soft, ImpactSound.Soft), (ImpactSurface.Glass, ImpactSound.Glass),
            };
            foreach (var (surface, sound) in expected)
            {
                int n = ImpactAudio.Layers(Hit(surface, ImpactOther.World, 6f, 3f), layers);
                Assert.Greater(n, 0, surface.ToString());
                Assert.IsTrue(ImpactAudio.IsTakeOf(layers[0].clip, sound), $"{surface}: {layers[0].clip.name}");
                for (int i = 0; i < n; i++) Assert.IsFalse(IsBody(layers[i].clip), $"{surface}: a touch has no body");
            }
            // Hard wood splits.
            int w = ImpactAudio.Layers(Hit(ImpactSurface.Wood, ImpactOther.World, 15f, 15f), layers);
            bool crack = false;
            for (int i = 0; i < w; i++) crack |= ImpactAudio.IsTakeOf(layers[i].clip, ImpactSound.WoodCrack);
            Assert.IsTrue(crack);
        }

        [Test]
        public void Takes_DifferAndLighterSingsHigher()
        {
            for (int i = 0; i < SoundBank.ImpactVariants; i++)
                for (int j = i + 1; j < SoundBank.ImpactVariants; j++)
                    Assert.AreNotEqual(SoundBank.ImpactClip(ImpactSound.Wood, i), SoundBank.ImpactClip(ImpactSound.Wood, j));
            // Never the same take twice running.
            AudioClip last = null;
            for (int k = 0; k < 30; k++)
            {
                ImpactAudio.Layers(Hit(ImpactSurface.Rubber, ImpactOther.World, 6f, 3f), layers);
                Assert.AreNotEqual(last, layers[0].clip);
                last = layers[0].clip;
            }
            var cone = Hit(ImpactSurface.Plastic, ImpactOther.Prop, 20f, ImpactEvent.EquivalentSpeed(20f, 800f, 3f));
            var crate = Hit(ImpactSurface.Wood, ImpactOther.Prop, 20f, ImpactEvent.EquivalentSpeed(20f, 800f, 25f));
            Assert.Greater(ImpactAudio.MassPitch(cone), ImpactAudio.MassPitch(crate));
            Assert.AreEqual(1f, ImpactAudio.MassPitch(Hit(ImpactSurface.Concrete, ImpactOther.World, 20f, 20f)));
        }

        [Test]
        public void Scrape_StateFitsInAByte()
        {
            foreach (ImpactSurface surface in System.Enum.GetValues(typeof(ImpactSurface)))
                foreach (ImpactZone zone in System.Enum.GetValues(typeof(ImpactZone)))
                    for (int level = 1; level <= 3; level++)
                    {
                        Assert.IsTrue(CarScrape.Unpack(CarScrape.Pack(level, surface, zone), out int l, out var s, out var z));
                        Assert.AreEqual((level, surface, zone), (l, s, z));
                    }
            Assert.IsFalse(CarScrape.Unpack(0, out _, out _, out _));
            Assert.IsFalse(CarScrape.Unpack(0xFF, out _, out _, out _)); // side 7: not known
            Assert.AreEqual(1, CarScrape.LevelOf(0.2f));
            Assert.AreEqual(2, CarScrape.LevelOf(0.5f));
            Assert.AreEqual(3, CarScrape.LevelOf(0.8f));
            // Hotter the faster, and the harder pressed; never past 1.
            Assert.Less(CarScrape.HeatOf(5f), CarScrape.HeatOf(15f));
            Assert.Less(CarScrape.HeatOf(15f, 0.1f), CarScrape.HeatOf(15f, 1.5f));
            Assert.AreEqual(1f, CarScrape.HeatOf(60f, 3f));
            Assert.AreEqual(0f, CarScrape.HeatOf(1f));
            // More sparks the hotter; none off the soft things.
            Assert.Greater(CarScrape.EmitRate(ImpactSurface.MetalBarrier, ImpactZone.Left, 0.9f),
                CarScrape.EmitRate(ImpactSurface.MetalBarrier, ImpactZone.Left, 0.2f));
            Assert.Greater(CarScrape.EmitRate(ImpactSurface.MetalBarrier, ImpactZone.Left, 0.5f), CarScrape.EmitRate(ImpactSurface.Concrete, ImpactZone.Left, 0.5f));
            Assert.Greater(CarScrape.EmitRate(ImpactSurface.Plastic, ImpactZone.Roof, 0.3f), 0f); // the roof on the road
            Assert.AreEqual(0f, CarScrape.EmitRate(ImpactSurface.Plastic, ImpactZone.Left, 1f));
            Assert.AreEqual(0f, CarScrape.EmitRate(ImpactSurface.Soft, ImpactZone.Right, 1f));
            Assert.IsNull(CarScrape.ClipOf(ImpactSurface.Soft, ImpactZone.Left));
            Assert.AreEqual(SoundBank.ScrapeMetal, CarScrape.ClipOf(ImpactSurface.MetalBarrier, ImpactZone.Left));
            // Two bands for each scrape sound, both loops, all distinct.
            foreach (ScrapeSound sound in System.Enum.GetValues(typeof(ScrapeSound)))
            {
                var slow = SoundBank.ScrapeClip(sound, false);
                var fast = SoundBank.ScrapeClip(sound, true);
                Assert.IsNotNull(slow);
                Assert.IsNotNull(fast);
                Assert.AreNotEqual(slow, fast);
            }
        }

        [Test]
        public void Feel_TouchShakesNothing()
        {
            Assert.AreEqual(0f, ImpactFeel.Shake(Hit(ImpactSurface.Plastic, ImpactOther.Prop, 20f, 1f)));
            Assert.Greater(ImpactFeel.Shake(Hit(ImpactSurface.Concrete, ImpactOther.World, 25f, 25f)), 0.9f);
        }
    }
}

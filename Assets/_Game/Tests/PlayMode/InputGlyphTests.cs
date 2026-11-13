using System.Collections;
using System.Linq;
using CarParty.Controls;
using CarParty.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace CarParty.Tests
{
    /// <summary>Key hints by action (G-01): the device in use picks key caps or glyphs, a rebound key shows rebound.</summary>
    public class InputGlyphTests
    {
        InputActionAsset asset;

        [TearDown]
        public void TearDown()
        {
            InputDeviceWatcher.Use(InputScheme.Keyboard);
            InputGlyphs.Register(null);
            if (asset) Object.Destroy(asset);
        }

        [Test]
        public void Keyboard_ShowsKeyCaps()
        {
            InputDeviceWatcher.Use(InputScheme.Keyboard);
            var boost = InputGlyphs.For("Boost").Single();
            Assert.AreEqual("SHIFT", boost.Text);
            Assert.IsNull(boost.Image);
            Assert.AreEqual("WASD", InputGlyphs.Label("Drive"));
            Assert.AreEqual("J/L", InputGlyphs.Label("Signals"));
        }

        [Test]
        public void Pads_ShowTheirOwnGlyphs()
        {
            InputDeviceWatcher.Use(InputScheme.Xbox);
            var boost = InputGlyphs.For("Boost").Single();
            Assert.AreEqual("A", boost.Text);
            Assert.IsNotNull(boost.Image, "Glyphs/xbox/buttonSouth");

            InputDeviceWatcher.Use(InputScheme.PlayStation);
            boost = InputGlyphs.For("Boost").Single();
            Assert.AreEqual("✕", boost.Text);
            Assert.IsNotNull(boost.Image, "Glyphs/playstation/buttonSouth");

            InputDeviceWatcher.Use(InputScheme.SteamDeck);
            Assert.IsNotNull(InputGlyphs.For("Reset").Single().Image, "Glyphs/steamdeck/select");

            // Nothing on the pad for it yet: the key, rather than nothing.
            Assert.AreEqual("B", InputGlyphs.Label("LookBack"));
        }

        [Test]
        public void ReboundKey_ShowsAsRebound()
        {
            asset = ScriptableObject.CreateInstance<InputActionAsset>();
            var map = asset.AddActionMap("Car");
            var boost = map.AddAction("Boost");
            boost.AddBinding("<Keyboard>/leftShift", groups: "KeyboardLeft");
            boost.AddBinding("<Gamepad>/buttonSouth", groups: "Gamepad");
            InputGlyphs.Register(asset);

            InputDeviceWatcher.Use(InputScheme.Keyboard);
            Assert.AreEqual("SHIFT", InputGlyphs.Label("Boost"));
            boost.ApplyBindingOverride(0, "<Keyboard>/v");
            Assert.AreEqual("V", InputGlyphs.Label("Boost"));

            InputDeviceWatcher.Use(InputScheme.Xbox);
            boost.ApplyBindingOverride(1, "<Gamepad>/rightShoulder");
            Assert.AreEqual("RB", InputGlyphs.Label("Boost"));
        }

        [UnityTest]
        public IEnumerator GlyphText_RedrawsOnDeviceChange()
        {
            InputDeviceWatcher.Use(InputScheme.Keyboard);
            var text = new GlyphText("{Boost}: Boost   ·   {Reset}: Başa dön");
            Assert.AreEqual(2, text.Query<Label>(className: "key-cap").ToList().Count, "two key caps");
            Assert.AreEqual(0, text.Query(className: "glyph").ToList().Count);
            Assert.AreEqual("Boost", text.Query<Label>(className: "glyph-label").First().text);

            InputDeviceWatcher.Use(InputScheme.Xbox);
            yield return null; // redrawn once per input update
            yield return null;
            Assert.AreEqual(2, text.Query(className: "glyph").ToList().Count, "two glyphs");
            Assert.AreEqual(0, text.Query<Label>(className: "key-cap").ToList().Count);
        }
    }
}

using System.Collections.Generic;
using CarParty.Localization;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace CarParty.Tests
{
    /// <summary>The localisation tables (L-01): placeholders, plurals, numbers, the pseudo-language, missing keys.</summary>
    public class LocTests
    {
        const string Tr = @"{
  ""@font"": """",
  ""feed.bomb"": ""{player} bombayı {target} oyuncusuna geçirdi"",
  ""hud.gate"": ""KAPI {0}/{1}"",
  ""hud.left.one"": ""{n} KALDI"",
  ""hud.left.other"": ""{n} KALDI"",
  ""hint.boost"": ""{Boost}: Boost"",
  ""braces"": ""{{sabit}}"",
  ""only.tr"": ""Yalnızca Türkçe"",
  ""unit.seconds"": ""{v} sn"",
  ""unit.metres"": ""{v} m"",
  ""line"": ""Satır\nİkinci \""tırnak\"" ç""
}";

        const string En = @"{
  ""feed.bomb"": ""{target} got the bomb from {player}"",
  ""hud.gate"": ""GATE {0}/{1}"",
  ""hud.left.one"": ""{n} CAR LEFT"",
  ""hud.left.other"": ""{n} CARS LEFT"",
  ""hint.boost"": ""{Boost}: Boost"",
  ""unit.seconds"": ""{v} s"",
  ""unit.metres"": ""{v} m""
}";

        static void Use(string language) =>
            Loc.UseTablesForTesting(new Dictionary<string, string> { ["tr"] = Tr, ["en"] = En }, language);

        [TearDown]
        public void TearDown() => Loc.ResetForTesting();

        [Test]
        public void NamedPlaceholders_FollowEachLanguagesOrder()
        {
            Use("tr");
            Assert.AreEqual("Vites bombayı Turbo oyuncusuna geçirdi", Loc.T("feed.bomb", ("player", "Vites"), ("target", "Turbo")));
            Use("en");
            Assert.AreEqual("Turbo got the bomb from Vites", Loc.T("feed.bomb", ("player", "Vites"), ("target", "Turbo")));
        }

        [Test]
        public void PositionalPlaceholders_AndBraces()
        {
            Use("tr");
            Assert.AreEqual("KAPI 2/9", Loc.T("hud.gate", 2, 9));
            Assert.AreEqual("{sabit}", Loc.T("braces"));
            Assert.AreEqual("Satır\nİkinci \"tırnak\" ç", Loc.T("line"));
        }

        [Test]
        public void ActionPlaceholder_IsTheGlyphSystems()
        {
            Use("en");
            Assert.AreEqual("{Boost}: Boost", Loc.T("hint.boost"), "left as written when nothing draws actions");
            Loc.ActionText = action => action == "Boost" ? "Shift" : null;
            Assert.AreEqual("Shift: Boost", Loc.T("hint.boost"));
        }

        [Test]
        public void Plurals_ByLanguage()
        {
            Use("en");
            Assert.AreEqual("1 CAR LEFT", Loc.Plural("hud.left", 1));
            Assert.AreEqual("5 CARS LEFT", Loc.Plural("hud.left", 5));
            Use("tr");
            Assert.AreEqual("5 KALDI", Loc.Plural("hud.left", 5));

            Assert.AreEqual(LocPlural.One, LocPlural.Category("ru", 21));
            Assert.AreEqual(LocPlural.Few, LocPlural.Category("ru", 3));
            Assert.AreEqual(LocPlural.Many, LocPlural.Category("ru", 12));
            Assert.AreEqual(LocPlural.Few, LocPlural.Category("pl", 24));
            Assert.AreEqual(LocPlural.Other, LocPlural.Category("ja", 1));
            Assert.AreEqual(LocPlural.One, LocPlural.Category("fr", 0));
        }

        [Test]
        public void Numbers_FollowTheCulture()
        {
            Use("tr");
            Assert.AreEqual("4.250", Loc.Number(4250));
            Assert.AreEqual("1,2 sn", Loc.Seconds(1.2, 1));
            Assert.AreEqual("4.250", Loc.T("hud.gate", 4250, 1).Substring(5, 5));
            Use("en");
            Assert.AreEqual("4,250", Loc.Number(4250));
            Assert.AreEqual("1.2 s", Loc.Seconds(1.2, 1));
            Assert.AreEqual("120 m", Loc.Distance(120));
            Assert.AreEqual("4:22", Loc.Clock(262));
            Assert.AreEqual("0:09", Loc.Clock(8.2));
        }

        [Test]
        public void MissingKey_ShowsItself()
        {
            Use("en");
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Missing key 'only.tr'"));
            Assert.AreEqual("⟦only.tr⟧", Loc.T("only.tr"));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Missing key 'nowhere'"));
            Assert.AreEqual("⟦nowhere⟧", Loc.T("nowhere"));
            Assert.AreEqual("⟦nowhere⟧", Loc.T("nowhere"), "warned once only");
        }

        [Test]
        public void Pseudo_StretchesAndAccents_KeepsPlaceholders()
        {
            Use(Loc.Pseudo);
            string text = Loc.T("hud.gate", 2, 9);
            StringAssert.StartsWith("[", text);
            StringAssert.EndsWith("]", text);
            StringAssert.Contains("2/9", text);
            Assert.Greater(text.Length, "GATE 2/9".Length + 2);
            Assert.AreNotEqual("GATE", text.Substring(1, 4), "accented");
            Assert.AreEqual("[Ýéš~~]", Loc.Stretch("Yes"));
            StringAssert.Contains("Yalnızca", Loc.T("only.tr"), "Turkish where English has nothing");
        }

        [Test]
        public void BoundLabel_FollowsTheLanguage()
        {
            Use("tr");
            var label = Loc.Bind(new Label(), () => Loc.T("hud.gate", 1, 3));
            Assert.AreEqual("KAPI 1/3", label.text);
            Loc.SetLanguage("en", save: false);
            Assert.AreEqual("GATE 1/3", label.text);
            Loc.Bind(label, "hud.gate");
            Assert.AreEqual("GATE {0}/{1}", label.text, "binding again replaces the text");
        }

        [Test]
        public void Table_RejectsNonStrings()
        {
            Assert.Throws<System.FormatException>(() => LocTable.Parse("{ \"a\": 1 }"));
            Assert.Throws<System.FormatException>(() => LocTable.Parse("{ \"a\": \"x\", \"a\": \"y\" }"));
            Assert.AreEqual(0, LocTable.Parse("{}").Count);
        }

        [Test]
        public void RealTables_HaveTheSameKeys()
        {
            var tr = LocTable.Parse(Resources.Load<TextAsset>("Loc/tr").text, "tr");
            var en = LocTable.Parse(Resources.Load<TextAsset>("Loc/en").text, "en");
            foreach (var key in tr.Keys) Assert.IsTrue(en.TryGet(key, out _), $"en.json lacks '{key}'");
            foreach (var key in en.Keys) Assert.IsTrue(tr.TryGet(key, out _), $"tr.json lacks '{key}' (Turkish is the source)");
        }
    }
}

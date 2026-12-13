using System.Linq;
using CarParty.Cars;
using CarParty.Dev;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CarParty.Tests
{
    public class DriveLabValuesTests
    {
        CarModelLibrary library;
        GameObject go;
        CarController car;
        DriveLabValues lab;

        static DriveLabValues.Param Find(string key) => DriveLabValues.Params.First(p => p.Key == key);

        [SetUp]
        public void SetUp()
        {
            library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset");
            go = new GameObject("LabCar", typeof(Rigidbody));
            car = go.AddComponent<CarController>();
            lab = new DriveLabValues(car, library);
            lab.SetModel(0);
        }

        [TearDown]
        public void TearDown()
        {
            lab.ResetAll();
            Object.DestroyImmediate(go);
        }

        [Test]
        public void StockValuesFitTheSliders()
        {
            for (int i = 0; i < library.Count; i++)
            {
                lab.SetModel(i);
                foreach (var p in DriveLabValues.Params)
                    Assert.That(lab.Stock(p), Is.InRange(p.min, p.max), $"{library[i].displayName} {p.Key}");
            }
        }

        [Test]
        public void ChangesReachTheCarAndLeaveTheLibraryAlone()
        {
            var power = Find("powerScale");
            float before = library[0].tuning.powerScale;
            lab.Set(power, 2.5f);
            Assert.That(car.Tuning.powerScale, Is.EqualTo(2.5f));
            Assert.That(library[0].tuning.powerScale, Is.EqualTo(before));
            lab.Compare(false);
            Assert.That(car.Tuning.powerScale, Is.EqualTo(before), "old");
            lab.Compare(true);
            Assert.That(car.Tuning.powerScale, Is.EqualTo(2.5f), "new again");
        }

        [Test]
        public void EachCarKeepsItsOwnChangesAndTheyComeBackFromTheFile()
        {
            lab.Set(Find("powerScale"), 2.5f);
            lab.Set(Find("yawAssist"), 3f);
            lab.Set(Find("Bounce"), 2f);
            lab.SetModel(1);
            Assert.That(lab.Edited(Find("powerScale")), Is.False);
            Assert.That(car.BaseProfile.yawAssist, Is.EqualTo(3f), "shared by every car");
            string text = lab.Write();

            lab.ResetAll();
            Assert.That(CrashFeel.Bounce, Is.EqualTo(1f));
            lab.Read(text);
            lab.SetModel(0);
            Assert.That(car.Tuning.powerScale, Is.EqualTo(2.5f));
            Assert.That(car.BaseProfile.yawAssist, Is.EqualTo(3f));
            Assert.That(CrashFeel.Bounce, Is.EqualTo(2f));
        }
    }
}

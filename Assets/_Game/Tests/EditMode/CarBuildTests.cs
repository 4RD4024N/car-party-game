using System;
using CarParty.Cars;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>What makes a car joining the room cheap: its body built once for its whole look, percentiles without a sort.</summary>
    public class CarBuildTests
    {
        [Test]
        public void OrderStatFindsWhatASortWould()
        {
            var random = new System.Random(2);
            for (int round = 0; round < 200; round++)
            {
                var values = new float[1 + random.Next(300)];
                // many equal values too
                for (int i = 0; i < values.Length; i++) values[i] = round % 2 == 0 ? (float)random.NextDouble() : random.Next(5);
                var sorted = (float[])values.Clone();
                Array.Sort(sorted);
                int place = random.Next(values.Length);
                Assert.AreEqual(sorted[place], OrderStat.At(values, place));
            }
        }

        [Test]
        public void AWholeLookBuildsTheBodyOnce()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
            var go = UnityEngine.Object.Instantiate(prefab);
            try
            {
                var car = go.GetComponent<CarVisuals>();
                int model = car.Model == 0 ? 1 : 0, before = car.BodyVersion;
                var look = new CarVisuals.Look { model = model, color = Color.red, finish = PaintFinish.Metallic, rimColor = 2, hat = 1, kit = car.Kit };
                car.SetLook(look);
                Assert.AreEqual(before + 1, car.BodyVersion);
                Assert.AreEqual(model, car.Model);
                Assert.AreEqual(Color.red, car.Color);
                Assert.AreEqual(PaintFinish.Metallic, car.Finish);
                Assert.AreEqual(2, car.RimColor);
                Assert.AreEqual(1, car.Hat);
                look.color = Color.blue;
                car.SetLook(look);
                car.SetLook(look);
                Assert.AreEqual(before + 1, car.BodyVersion, "a new colour needs no new body");
                Assert.AreEqual(Color.blue, car.Color);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}

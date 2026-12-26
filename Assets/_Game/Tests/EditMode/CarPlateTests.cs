using System.Linq;
using CarParty.Cars;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CarParty.Tests
{
    public class CarPlateTests
    {
        [TestCase("34 abc-123", false, "34ABC123")]
        [TestCase("işığöüç", true, "İŞIĞÖÜÇ")]
        [TestCase("drift", false, "DRIFT")]
        [TestCase("drift", true, "DRİFT")]
        [TestCase("José_ñ", false, "JOSEN")]
        [TestCase("12345678901234", false, "1234567890")]
        [TestCase("<b>!? 🚗", false, "B")]
        [TestCase("", false, "")]
        [TestCase(null, false, "")]
        public void OnlyLettersAndDigitsAtMostTen(string typed, bool turkish, string plate)
        {
            Assert.AreEqual(plate, CarPlate.Clean(typed, turkish));
            Assert.AreEqual(plate, CarPlate.Clean(plate), "the host cleans it again");
        }

        [Test]
        public void AnEmptyPlateShowsTheName()
        {
            Assert.AreEqual("ARDA", CarPlate.Shown("", "Arda"));
            Assert.AreEqual("34FB", CarPlate.Shown("34FB", "Arda"));
        }

        [Test]
        public void TheLibraryKeepsWhatTheModelsGive()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset");
            for (int i = 0; i < library.Count; i++)
            {
                var entry = library[i];
                string old = entry.model.name + ": the library is older than the model or CarPlate's heights, run the car upkeep";
                var spots = CarPlate.SpotsOf(entry);
                Assert.AreEqual(spots.Length, entry.plateSpots.Length, old);
                for (int k = 0; k < spots.Length; k++)
                {
                    Assert.Less((spots[k].position - entry.plateSpots[k].position).magnitude * entry.scale, 0.002f, old);
                    Assert.AreEqual(spots[k].node ?? "", entry.plateSpots[k].node ?? "", old);
                }
                var outline = CarVisuals.StockOutline(entry);
                Assert.AreEqual(outline.Length, entry.hullOutline.Length, old);
                for (int k = 0; k < outline.Length; k++) Assert.Less((outline[k] - entry.hullOutline[k]).magnitude, 0.002f, old);
            }
        }

        [Test]
        public void EveryCarWearsBothAndANewTextDoesNotRebuildIt()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
            var go = Object.Instantiate(prefab);
            try
            {
                var car = go.GetComponent<CarVisuals>();
                for (int i = 0; i < library.Count; i++)
                {
                    string name = library[i].model.name;
                    car.SetLook(new CarVisuals.Look { model = i, color = Color.red, rimColor = -1, hat = -1, plate = "ABC" });
                    var plates = go.GetComponentsInChildren<MeshFilter>().Where(f => f.name is CarPlate.FrontName or CarPlate.RearName).ToArray();
                    if (!CarPlate.Wears(library[i]))
                    {
                        Assert.IsEmpty(plates, name);
                        continue;
                    }
                    Assert.AreEqual(2, plates.Length, name);
                    foreach (var plate in plates)
                    {
                        float way = plate.name == CarPlate.FrontName ? 1f : -1f;
                        Assert.Greater(plate.transform.position.z * way, 1f, name);
                        Assert.Greater(plate.transform.forward.z * way, 0.4f, name + " faces out");
                        Assert.AreEqual(0f, plate.transform.right.y, 0.01f, name + " is level");
                    }
                    // the front one as a car that takes dents has it: a mesh of its own
                    var own = plates[0].sharedMesh = Object.Instantiate(plates[0].sharedMesh);
                    var before = own.uv;
                    car.SetPlate("XYZ7");
                    Assert.AreSame(own, plates[0].sharedMesh);
                    CollectionAssert.AreEqual(CarPlate.MeshOf("XYZ7").uv, own.uv);
                    CollectionAssert.AreNotEqual(before, own.uv);
                    Assert.AreSame(CarPlate.MeshOf("XYZ7"), plates[1].sharedMesh);
                    Object.DestroyImmediate(own);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}

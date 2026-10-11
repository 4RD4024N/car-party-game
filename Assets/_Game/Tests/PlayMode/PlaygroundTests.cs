#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using CarParty.Cars;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    public class PlaygroundTests
    {
        [UnityTest]
        public IEnumerator Playground_SettlesWithPlayerReadyToDrive()
        {
            yield return SceneManager.LoadSceneAsync("Playground");

            var crates = GameObject.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)
                .Where(r => r.name == "Crate").ToArray();
            float topCrateHeight = crates.Max(c => c.position.y);

            yield return new WaitForSeconds(2f);

            var cars = GameObject.FindObjectsByType<CarController>(FindObjectsSortMode.None);
            Assert.AreEqual(3, cars.Length, "player + two parked cars");
            foreach (var car in cars)
                Assert.AreEqual(4, car.GroundedWheelCount, $"{car.name} should rest on four wheels");

            var player = GameObject.Find("Player");
            Assert.IsNotNull(player.GetComponent<LocalCarDriver>());
            Assert.IsTrue(player.GetComponent<CarInput>().enabled, "player input is live");

            Assert.AreEqual(topCrateHeight, crates.Max(c => c.position.y), 0.1f, "crate pyramid should stay stacked");
        }
    }
}
#endif

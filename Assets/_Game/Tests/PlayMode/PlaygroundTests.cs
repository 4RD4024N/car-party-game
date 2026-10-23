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
            // The menu's ground is a scene of its own (Map_Ground), loaded by the session manager while offline.
            float end = Time.realtimeSinceStartup + 15f;
            while (!SceneManager.GetSceneByName("Map_Ground").isLoaded)
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("Timed out waiting for the menu's ground");
                yield return null;
            }

            yield return new WaitForSeconds(2f);

            var driver = Object.FindFirstObjectByType<LocalCarDriver>();
            Assert.IsNotNull(driver, "the offline player's car");
            var car = driver.GetComponent<CarController>();
            Assert.AreEqual(4, car.GroundedWheelCount, "the player's car rests on four wheels");
            Assert.Less(car.Body.linearVelocity.magnitude, 0.2f, "and stands still");
            Assert.Less(Vector3.Angle(car.transform.up, Vector3.up), 2f, "level");
            Assert.IsTrue(car.GetComponent<CarInput>().enabled, "player input is live");

            // Whatever loose props the ground has stay where they settled.
            var props = Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)
                .Where(r => !r.isKinematic && !r.GetComponent<CarController>()).ToArray();
            var before = props.Select(r => r.position).ToArray();
            yield return new WaitForSeconds(1f);
            for (int i = 0; i < props.Length; i++)
                if (props[i])
                    Assert.Less(Vector3.Distance(before[i], props[i].position), 0.1f, $"{props[i].name} stays put");
        }
    }
}
#endif

using CarParty.Cars;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CarParty.Tests
{
    public class SteeringSetupTests
    {
        [Test]
        public void CarPrefabHasTheCurrentSteering()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
            var profile = new SerializedObject(prefab.GetComponent<CarController>()).FindProperty("simProfile");
            var defaults = new SimCarProfile();
            Assert.That(profile.FindPropertyRelative("steerRateRise").floatValue, Is.EqualTo(defaults.steerRateRise));
            Assert.That(profile.FindPropertyRelative("steerResponse").floatValue, Is.EqualTo(defaults.steerResponse));
        }
    }
}

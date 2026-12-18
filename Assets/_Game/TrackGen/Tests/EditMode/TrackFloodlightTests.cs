using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.TrackGen.Tests
{
    public class TrackFloodlightTests
    {
        readonly List<GameObject> made = new();
        int lit;

        [SetUp] public void Keep() => lit = TrackFloodlight.LitLamps;

        [TearDown]
        public void Clear()
        {
            TrackFloodlight.LitLamps = lit;
            foreach (var go in made) Object.DestroyImmediate(go);
            made.Clear();
        }

        TrackFloodlight Mast(Vector3 at)
        {
            var go = new GameObject("mast");
            made.Add(go);
            go.transform.position = at;
            var lamp = new GameObject("lamp").AddComponent<Light>();
            lamp.transform.SetParent(go.transform, false);
            lamp.transform.localPosition = Vector3.up * 26f;
            lamp.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var flood = go.AddComponent<TrackFloodlight>();
            flood.Set(lamp, 1000f, 80f, 340f);
            return flood;
        }

        [Test]
        public void OnlyTheBudget_LightsUp_NearestAheadFirst()
        {
            TrackFloodlight.LitLamps = 3;
            var masts = Enumerable.Range(-4, 12).Select(i => Mast(new Vector3(0f, 0f, i * 50f + 25f))).ToList();
            var camera = new GameObject("camera").transform;
            made.Add(camera.gameObject);
            foreach (var m in masts) m.Show(1f, Vector3.Distance(camera.position, m.transform.position));
            TrackFloodlight.PickLit(masts, camera);
            foreach (var m in masts) m.FadeLight(1f);

            var on = masts.Where(m => m.Lamp.enabled).Select(m => m.transform.position.z).OrderBy(z => z).ToArray();
            Assert.AreEqual(3, on.Length);
            Assert.AreEqual(-25f, on[0], 0.1f); // its pool still reaches into view
            Assert.AreEqual(75f, on[2], 0.1f);
        }

        [Test]
        public void ALampLeavingTheBudget_FadesRatherThanSwitches()
        {
            TrackFloodlight.LitLamps = 0;
            var mast = Mast(Vector3.zero);
            mast.Show(1f, 10f);
            float full = mast.Lamp.intensity;
            TrackFloodlight.PickLit(new[] { mast }, mast.transform);
            mast.FadeLight(0.4f);
            Assert.IsTrue(mast.Lamp.enabled);
            Assert.Less(mast.Lamp.intensity, full);
            mast.FadeLight(1f);
            Assert.IsFalse(mast.Lamp.enabled);
        }
    }
}

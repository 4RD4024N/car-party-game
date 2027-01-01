#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    public class DynoSceneTests
    {
        [UnityTest]
        public IEnumerator DynoHalls_ArrangeEveryPlayerCountAndMirrorTheirRoom([Values(0, 1, 2, 3)] int theme)
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            var hall = DynoHall.Build(theme, null, new Vector3(0f, 300f, 400f));
            foreach (int count in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 3, 1, 4 })
            {
                hall.Arrange(count);
                yield return null;
                Assert.AreEqual(count, hall.Stations.Count);
                Assert.AreEqual(count * 2, hall.GetComponentsInChildren<CapsuleCollider>().Length, "the last count's stations are gone");
                for (int i = 0; i < count; i++)
                    Assert.That(hall.Stations[i].Fan.position.x, Is.EqualTo((i - (count - 1) * 0.5f) * 4.6f).Within(0.01f));
                hall.FaceBay(count - 1);
                Assert.That(hall.ScreenCenter.x, Is.EqualTo((count - 1) * 2.3f).Within(0.01f), "the screen hangs before the player's own bay");
            }
            yield return new WaitForSeconds(1.5f);
            var mirror = hall.GetComponentInChildren<ReflectionProbe>();
            Assert.IsNotNull(mirror.texture, "the room is in its floor and the cars' paint");
            Assert.IsTrue(hall.GetComponentsInChildren<MeshRenderer>().All(r => r.sharedMaterial && r.sharedMaterial.shader.isSupported));
            Object.Destroy(hall.gameObject);
            yield return null;
        }
    }
}
#endif

using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Impact;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The same hits give the same damage on a car that stands elsewhere (another player's screen).</summary>
    public class CarDamageSyncTests
    {
        readonly List<GameObject> made = new();

        [TearDown]
        public void CleanUp()
        {
            foreach (var go in made)
                if (go) Object.DestroyImmediate(go);
            made.Clear();
        }

        CarDamage Car(Vector3 at, Quaternion turned)
        {
            var root = new GameObject("SyncCar");
            made.Add(root);
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);
            foreach (var (name, place, size) in new[]
                     {
                         ("body", Vector3.zero, new Vector3(1.8f, 1.2f, 4.4f)),
                         ("body_panel_door_L", new Vector3(-0.92f, 0f, 0f), new Vector3(0.06f, 0.8f, 1.1f)),
                         ("body_panel_bonnet", new Vector3(0f, 0.6f, 1.6f), new Vector3(1.4f, 0.06f, 1f)),
                     })
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                part.name = name;
                part.transform.SetParent(body, false);
                part.transform.localPosition = place;
                part.transform.localScale = size;
            }
            root.transform.SetPositionAndRotation(at, turned);
            var damage = root.AddComponent<CarDamage>();
            damage.Bind(body, new string[0]);
            return damage;
        }

        static ImpactEvent On(CarDamage car, Vector3 point, Vector3 normal, float speed) => new()
        {
            point = car.transform.TransformPoint(point), normal = car.transform.TransformDirection(normal),
            speed = speed, equivalent = speed, surface = ImpactSurface.Concrete,
        };

        static readonly (Vector3 point, Vector3 normal, float speed)[] Crashes =
        {
            (new Vector3(-0.9f, 0.1f, 0.2f), Vector3.right, 12f), (new Vector3(0.2f, 0.2f, 2.1f), Vector3.back, 15f),
            (new Vector3(0.8f, 0f, -1f), Vector3.left, 9f),
        };

        static float Apart(CarDamage a, CarDamage b)
        {
            var fa = a.GetComponentsInChildren<MeshFilter>(true);
            var fb = b.GetComponentsInChildren<MeshFilter>(true);
            Assert.AreEqual(fa.Length, fb.Length);
            float most = 0f;
            for (int i = 0; i < fa.Length; i++)
            {
                Vector3[] va = fa[i].sharedMesh.vertices, vb = fb[i].sharedMesh.vertices;
                for (int k = 0; k < va.Length; k++) most = Mathf.Max(most, Vector3.Distance(va[k], vb[k]));
            }
            return most;
        }

        [Test]
        public void HitsInCarSpace_DentAlike()
        {
            var here = Car(new Vector3(3f, 0f, 5f), Quaternion.identity);
            var there = Car(new Vector3(-20f, 1f, 9f), Quaternion.Euler(2f, 130f, 0f));
            var whole = Car(Vector3.zero, Quaternion.identity);
            foreach (var (point, normal, speed) in Crashes)
            {
                here.Hit(On(here, point, normal, speed));
                there.Hit(On(there, point, normal, speed));
            }
            Assert.Greater(Apart(here, whole), 0.02f, "the hits dent");
            Assert.Less(Apart(here, there), 0.002f);
        }

        [Test]
        public void OthersCar_LosesPiecesOnlyWithItsOwner()
        {
            var there = Car(Vector3.zero, Quaternion.identity);
            there.FollowsOwner = true;
            for (int i = 0; i < 12; i++) there.Hit(On(there, Crashes[0].point, Crashes[0].normal, 20f));
            Assert.AreEqual(0u, there.LostPieces, "not from its own reckoning");
        }

        [Test]
        public void LateJoiner_SeesTheSameDents()
        {
            var here = Car(new Vector3(3f, 0f, 5f), Quaternion.Euler(0f, 40f, 0f));
            here.FollowsOwner = true; // the pieces are the owner's word; here only the dents
            foreach (var (point, normal, speed) in Crashes) here.Hit(On(here, point, normal, speed));
            Assert.AreEqual(Crashes.Length, here.Taken.Length);
            var late = Car(new Vector3(50f, 0f, 0f), Quaternion.identity);
            late.FollowsOwner = true;
            late.CatchUp(here.Taken, 0, 60f);
            Assert.Less(Apart(here, late), 0.005f);
            Assert.AreEqual(Crashes.Length, late.Taken.Length);
            Assert.IsFalse(late.Quiet);
            here.Repair();
            Assert.AreEqual(0, here.Taken.Length, "a mended car has nothing to tell");
        }
    }
}

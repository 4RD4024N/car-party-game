using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CarParty.Cars;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The cars' small shows: the creature's jaw, a part coming onto the car, the drop after a respawn.</summary>
    public class CarShowTests
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

        GameObject go;
        CarVisuals visuals;
        CarController car;

        static object Get(object of, string name) => of.GetType().GetField(name, Hidden).GetValue(of);
        static void Set(object of, string name, object value) => of.GetType().GetField(name, Hidden).SetValue(of, value);
        static object Call(object of, string name, params object[] with) => of.GetType().GetMethod(name, Hidden).Invoke(of, with);

        [SetUp]
        public void Make()
        {
            go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab"));
            visuals = go.GetComponent<CarVisuals>();
            car = go.GetComponent<CarController>();
        }

        [TearDown]
        public void Drop() => Object.DestroyImmediate(go);

        Transform Body => (Transform)Get(visuals, "body");

        void Wear(int model, CarParts parts = default) =>
            visuals.SetLook(new CarVisuals.Look { model = model, color = Color.red, rimColor = -1, hat = -1, parts = parts });

        static List<Vector3> Points(Transform of) => of.GetComponentsInChildren<MeshFilter>(true)
            .SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v))).ToList();

        [Test]
        public void TheCreaturesJawOpensDownwardAboutItsHinge()
        {
            int model = Enumerable.Range(0, visuals.Library.Count).First(i => visuals.Library[i].model && visuals.Library[i].model.name == "creature");
            Wear(model);
            var nodes = Body.GetComponentsInChildren<Transform>(true);
            var jaw = nodes.Single(t => t.name == "body_jaw");
            var strings = nodes.Single(t => t.name == "body_strings");
            var shut = Points(jaw);
            float stringsTop = Points(strings).Max(p => p.y), stringsEnd = Points(strings).Min(p => p.y);

            CreatureMotion.Bind(go, visuals.Library[model], Body);
            var motion = go.GetComponent<CreatureMotion>();
            Set(motion, "gape", 17f);
            Call(motion, "PoseJaw");
            var open = Points(jaw);
            int tip = Enumerable.Range(0, shut.Count).OrderByDescending(i => shut[i].z).First();
            int back = Enumerable.Range(0, shut.Count).OrderBy(i => shut[i].z).First();
            Assert.Greater(shut[tip].z, 1f, "the jaw is at the car's front");
            Assert.That(open[tip].y - shut[tip].y, Is.InRange(-0.35f, -0.08f), "its front goes down");
            Assert.Less((open[back] - shut[back]).magnitude, (open[tip] - shut[tip]).magnitude * 0.7f, "it turns about its rear");
            Assert.AreEqual(stringsTop, Points(strings).Max(p => p.y), 0.03f, "the strings hang on above");
            Assert.Less(Points(strings).Min(p => p.y), stringsEnd - 0.05f, "and stretch down with the jaw");

            Set(motion, "gape", 0f);
            Call(motion, "PoseJaw");
            var again = Points(jaw);
            Assert.Less(Enumerable.Range(0, shut.Count).Max(i => (again[i] - shut[i]).magnitude), 0.001f, "shut, it is where it was modelled");
        }

        [Test]
        public void ACarThatDropsInLandsOnceAndComesToRest([Values(0.007f, 0.016f, 0.05f)] float dt)
        {
            Wear(0);
            Set(car, "shownAt", go.transform.position);
            int landed = 0;
            car.DroppedIn += (_, speed) => { landed++; Assert.Greater(speed, 2f); };
            car.DropIn(0.7f);
            float lowest = 0f, height = 0.7f;
            for (float t = 0f; t < 4f; t += dt)
            {
                Call(car, "StepShow", dt);
                float now = (float)Get(car, "dropHeight");
                Assert.LessOrEqual(now, height);
                height = now;
                lowest = Mathf.Min(lowest, (float)Get(car, "heave"));
            }
            Assert.AreEqual(1, landed);
            Assert.AreEqual(0f, height);
            Assert.Less(lowest, -0.01f, "it sinks into its springs");
            Assert.GreaterOrEqual(lowest, -0.0601f);
            Assert.AreEqual(0f, (float)Get(car, "heave"));
        }

        [Test]
        public void EveryPartFittedStandsOffTheCarAndGoesBackToItsPlace()
        {
            int tried = 0;
            var still = new List<string>();
            for (int i = 0; i < visuals.Library.Count; i++)
            {
                var entry = visuals.Library[i];
                foreach (var part in entry.parts)
                {
                    var parts = new CarParts(part.id);
                    Wear(i, parts);
                    Set(car, "leanBody", Body);
                    if (!go.TryGetComponent(out PartFit fit)) fit = go.AddComponent<PartFit>();
                    Call(fit, "Begin", car, entry, default(CarParts), parts, false);
                    var pieces = (IList)Get(fit, "pieces");
                    string what = entry.model.name + " " + part.id;
                    if (pieces.Count == 0) { still.Add(what); continue; }
                    var nodes = Body.GetComponentsInChildren<Transform>(true);
                    var home = nodes.Select(t => t.localToWorldMatrix).ToArray();
                    Call(fit, "LateUpdate");
                    Assert.IsTrue(nodes.Where((t, n) => t.localToWorldMatrix != home[n]).Any(), what + ": nothing moved");
                    Call(fit, "PutBack");
                    for (int n = 0; n < nodes.Length; n++)
                        Assert.IsTrue(nodes[n].localToWorldMatrix == home[n], $"{what}: {nodes[n].name} did not go back");
                    tried++;
                }
            }
            Debug.Log($"[CarShow] {tried} parts come on, {still.Count} have nothing to show: {string.Join(", ", still)}");
            Assert.Greater(tried, 0);
            Assert.Less(still.Count, tried / 10, "parts whose nodes are not found on the car: " + string.Join(", ", still));
        }
    }
}

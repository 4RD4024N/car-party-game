using System.Text;
using CarParty.Cars;
using CarParty.Fx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The light and the bubble a car wears: neither may show what is no part of it, nor leave a part of it out.</summary>
    public class CarShellTests
    {
        [Test]
        public void TheNeonsPoolIsNoPartOfTheCar()
        {
            var car = new GameObject("car");
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var pool = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Material solid = null, glow = null;
            try
            {
                body.transform.SetParent(car.transform, false);
                pool.transform.SetParent(car.transform, false);
                pool.transform.localScale = new Vector3(4f, 2f, 7f);
                body.GetComponent<MeshRenderer>().sharedMaterial = solid = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                pool.GetComponent<MeshRenderer>().sharedMaterial = glow = new Material(Shader.Find("Hidden/CarParty/Neon Glow"));
                Assert.IsTrue(CarShell.Solid(body.GetComponent<MeshRenderer>()));
                Assert.IsFalse(CarShell.Solid(pool.GetComponent<MeshRenderer>()));
                Assert.IsTrue(CarShell.TryBounds(car.transform, "Kit_", out var bounds));
                Assert.AreEqual(1f, bounds.size.z, 1e-3f);
            }
            finally
            {
                Object.DestroyImmediate(car);
                Object.DestroyImmediate(solid);
                Object.DestroyImmediate(glow);
            }
        }

        [Test]
        public void EveryCarStandsInsideItsShield()
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset");
            var log = new StringBuilder();
            for (int i = 0; i < library.Count; i++)
            {
                var car = Object.Instantiate(library[i].model);
                try
                {
                    Assert.IsTrue(CarShell.TryBounds(car.transform, "Kit_", out var body), library[i].model.name);
                    var half = FxShieldBubble.Around(body.size) * 0.5f;
                    float furthest = 0f, before = 0f;
                    foreach (var filter in car.GetComponentsInChildren<MeshFilter>())
                    {
                        if (!filter.sharedMesh || !CarShell.Solid(filter.GetComponent<MeshRenderer>())) continue;
                        var toCar = car.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                        foreach (var v in filter.sharedMesh.vertices)
                        {
                            var p = toCar.MultiplyPoint3x4(v);
                            var now = p - body.center;
                            furthest = Mathf.Max(furthest, new Vector3(now.x / half.x, now.y / half.y, now.z / half.z).magnitude);
                            before = Mathf.Max(before, new Vector3(p.x / 2.3f, (p.y - 0.7f) / 1.5f, p.z / 3f).magnitude);
                        }
                    }
                    log.AppendLine($"{library[i].model.name}: body {body.size}, bubble {half * 2f}, reaches {furthest:0.00} (one size: {before:0.00})");
                    Assert.Less(furthest, 1f, library[i].model.name);
                }
                finally
                {
                    Object.DestroyImmediate(car);
                }
            }
            Debug.Log(log);
        }
    }
}

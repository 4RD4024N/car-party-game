using System.Collections.Generic;
using System.Linq;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The one floor both cell modes are laid with: whatever the shape, a cell is found where it lies, sides are shared both ways, and no wheel finds a slot.</summary>
    public class CellFloorTests
    {
        static IEnumerable<CellFloor> Floors() => new CellFloor[]
        {
            new SquareFloor(13, 8f), new SquareFloor(17, 6.5f), new SquareFloor(10, 5.32f, 0.4f, 45f), new HexFloor(17, 6f), new HexRowFloor(10, 5.4f), new HexDiscFloor(5.3f, 5.4f),
        };

        [Test]
        public void EveryCell_IsFoundWhereItLies()
        {
            foreach (var floor in Floors())
                for (int i = 0; i < floor.Count; i++)
                {
                    Assert.AreEqual(i, floor.At(floor.Middle(i)), floor.GetType().Name);
                    Assert.AreEqual(i, floor.Nearest(floor.Middle(i)), floor.GetType().Name);
                    Assert.IsTrue(floor.Contains(floor.Middle(i)));
                }
        }

        [Test]
        public void PastTheEdge_ThereIsNoCell_OnlyANearestOne()
        {
            foreach (var floor in Floors())
            {
                Vector3 past = new(floor.Half * 3f, 0f, floor.Half * 2f);
                Assert.AreEqual(-1, floor.At(past), floor.GetType().Name);
                Assert.That(floor.Nearest(past), Is.InRange(0, floor.Count - 1));
            }
        }

        [Test]
        public void CellsBesideEachOther_AreOnePitchApart_BothWays()
        {
            foreach (var floor in Floors())
            {
                for (int i = 0; i < floor.Count; i++)
                {
                    Assert.That(floor.Beside(i).Length, Is.InRange(1, floor.Sides));
                    foreach (int n in floor.Beside(i))
                    {
                        Assert.AreEqual(floor.Pitch, Vector3.Distance(floor.Middle(i), floor.Middle(n)), 1e-3f, floor.GetType().Name);
                        Assert.AreEqual(1, floor.Steps(i, n));
                        CollectionAssert.Contains(floor.Beside(n), i);
                    }
                }
                Assert.IsTrue(Enumerable.Range(0, floor.Count).Any(i => floor.Beside(i).Length == floor.Sides));
                Assert.AreEqual(0, Enumerable.Range(0, floor.Count).Min(floor.RingOf));
            }
        }

        [Test]
        public void LaidCells_LeaveNoSlotForAWheel()
        {
            foreach (var floor in Floors())
            {
                var root = new GameObject("CellFloorTest").transform;
                try
                {
                    Vector3 far = new(5000f, 0f, 5000f);
                    int middle = floor.Nearest(Vector3.zero);
                    foreach (int i in floor.Beside(middle).Append(middle)) floor.Lay(root, "Cell", far + floor.Middle(i), 1f, Color.grey, floor is SquareFloor { Gap: > 0.1f } ? Quaternion.Euler(0f, 45f, 0f) : null);
                    Physics.SyncTransforms();
                    foreach (int i in floor.Beside(middle))
                        for (float t = 0f; t <= 1f; t += 0.004f)
                        {
                            Vector3 at = far + Vector3.Lerp(floor.Middle(middle), floor.Middle(i), t) + Vector3.up * 2f;
                            Assert.IsTrue(Physics.Raycast(at, Vector3.down, out var hit, 3f), $"a slot in {floor.GetType().Name} at {t}");
                            Assert.AreEqual(0.5f, hit.point.y, 0.03f);
                        }
                }
                finally
                {
                    Object.DestroyImmediate(root.gameObject);
                }
            }
        }
    }
}

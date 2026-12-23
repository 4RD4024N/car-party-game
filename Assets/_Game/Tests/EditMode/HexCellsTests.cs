using System.Linq;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The six-sided floor: every cell is found where it stands, its neighbours share its sides, and its collider leaves no slot for a wheel.</summary>
    public class HexCellsTests
    {
        const float Pitch = 6f;

        [TestCase(7, 37)]
        [TestCase(17, 217)]
        [TestCase(29, 631)]
        public void Count_AndBack(int across, int count)
        {
            Assert.AreEqual(count, HexCells.Count(across));
            Assert.AreEqual(across, HexCells.AcrossFor(count));
            Assert.AreEqual(-1, HexCells.AcrossFor(count + 1));
        }

        [Test]
        public void EveryCell_IsFoundAcrossItsWholeFace_AndNotPastTheEdge()
        {
            const int across = 17;
            for (int i = 0; i < HexCells.Count(across); i++)
            {
                Vector3 middle = HexCells.Middle(i, Pitch);
                Assert.AreEqual(i, HexCells.At(middle, Pitch, across));
                foreach (var corner in HexCells.Corners)
                    Assert.AreEqual(i, HexCells.At(middle + new Vector3(corner.x, 0f, corner.y * HexCells.Along) * (Pitch * 0.98f), Pitch, across));
            }
            Assert.AreEqual(-1, HexCells.At(Vector3.right * (across * Pitch * 0.5f + 0.1f), Pitch, across));
        }

        [Test]
        public void Neighbours_AreOnePitchAway_AndMutual()
        {
            const int across = 17;
            for (int i = 0; i < HexCells.Count(across); i++)
            {
                var beside = HexCells.Beside(i, across);
                Assert.AreEqual(HexCells.RingOf(i) < across / 2, beside.Length == 6, "six inside, fewer at the edge");
                foreach (int n in beside)
                {
                    Assert.AreEqual(Pitch, Vector3.Distance(HexCells.Middle(i, Pitch), HexCells.Middle(n, Pitch)), 1e-3f);
                    Assert.AreEqual(1, HexCells.Distance(i, n));
                    CollectionAssert.Contains(HexCells.Beside(n, across), i);
                }
            }
        }

        [Test]
        public void Colliders_LeaveNoSeamForAWheel()
        {
            const float flat = Pitch - 0.08f;
            var root = new GameObject("HexSeamTest");
            try
            {
                Vector3 far = new(5000f, 0f, 5000f);
                foreach (int i in Enumerable.Range(0, 7))
                {
                    var cell = new GameObject("Cell");
                    cell.transform.SetParent(root.transform);
                    cell.transform.position = far + HexCells.Middle(i, Pitch);
                    cell.transform.localScale = new Vector3(flat, 1f, flat * HexCells.Along);
                    HexCells.Collide(cell, flat, Pitch);
                }
                Physics.SyncTransforms();
                for (float turn = 0f; turn < 360f; turn += 7f)
                    for (float r = 0f; r < 6.9f; r += 0.01f)
                    {
                        Vector3 at = far + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * r;
                        Assert.IsTrue(Physics.Raycast(at + Vector3.up * 2f, Vector3.down, out var hit, 3f), $"a slot at {turn} deg, {r} m");
                        Assert.AreEqual(0.5f, hit.point.y, 0.01f);
                    }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}

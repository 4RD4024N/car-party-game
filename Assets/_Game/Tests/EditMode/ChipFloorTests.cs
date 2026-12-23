using System.Collections.Generic;
using System.Linq;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The two-metre grid the bots find their way on fills a Spleef floor's blocks exactly.</summary>
    public class ChipFloorTests
    {
        static IEnumerable<ChipFloor> Floors()
        {
            foreach (int across in new[] { 17, 21, 25, 29 }) yield return new ChipFloor(new HexFloor(across, 6f), 3);
            yield return new ChipFloor(new SquareFloor(17, 6.5f), 3);
            yield return new ChipFloor(new SquareFloor(13, 8f), 4);
        }

        static float Area(Vector2[] ring)
        {
            float sum = 0f;
            for (int k = 0; k < ring.Length; k++)
            {
                Vector2 a = ring[k], b = ring[(k + 1) % ring.Length];
                sum += a.x * b.y - a.y * b.x;
            }
            return sum * 0.5f;
        }

        [Test]
        public void Pieces_FillTheBlocksExactly()
        {
            foreach (var floor in Floors())
            {
                float block = floor.Blocks.Pitch * floor.Blocks.Pitch * (floor.Blocks.Hex ? 0.8660254f : 1f), all = 0f;
                for (int i = 0; i < floor.Count; i++) all += Area(floor.Outline(i));
                Assert.AreEqual(1f, all / (block * floor.Blocks.Count), 1e-3f, $"{floor.Blocks.GetType().Name} {floor.Blocks.Across}");
            }
        }

        [Test]
        public void EveryPointOfTheFloor_HasItsPiece_AndNoneOutside()
        {
            foreach (var floor in Floors())
            {
                float reach = floor.Blocks.Half * 1.2f;
                var random = new System.Random(5);
                for (int n = 0; n < 20000; n++)
                {
                    var at = new Vector3((float)(random.NextDouble() * 2 - 1) * reach, 0f, (float)(random.NextDouble() * 2 - 1) * reach);
                    int block = floor.Blocks.At(at), chip = floor.At(at);
                    // right on the outline rounding may go either way
                    if (block >= 0 != chip >= 0)
                    {
                        bool edge = false;
                        for (int k = 0; k < 8; k++) edge |= floor.Blocks.At(at + Quaternion.Euler(0f, 45f * k, 0f) * Vector3.forward * 0.01f) >= 0 != block >= 0;
                        Assert.IsTrue(edge, $"{floor.Blocks.GetType().Name} {at}");
                    }
                }
            }
        }

        [Test]
        public void PiecesGoWithTheBlockTheyAreIn_AndNeighboursKnowEachOther()
        {
            foreach (var floor in Floors())
            {
                Assert.AreEqual(floor.Count, Enumerable.Range(0, floor.Blocks.Count).Sum(b => floor.Of(b).Length));
                for (int i = 0; i < floor.Count; i++)
                {
                    CollectionAssert.Contains(floor.Of(floor.BlockOf(i)), i);
                    Assert.Less((floor.Middle(i) - floor.Blocks.Middle(floor.BlockOf(i))).magnitude, floor.Blocks.Pitch * 0.71f);
                    foreach (int next in floor.Beside(i)) CollectionAssert.Contains(floor.Beside(next), i);
                }
            }
        }
    }
}

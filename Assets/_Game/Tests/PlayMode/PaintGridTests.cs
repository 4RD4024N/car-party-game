#if UNITY_EDITOR
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The paint war's fine floor on its own: what a footprint paints, what never takes paint, and the rows a client is put right with.</summary>
    public class PaintGridTests
    {
        const int Side = PaintMode.FineSide;
        const float Texel = 0.5f, HalfWidth = 1f, HalfLength = 2.25f;

        static PaintGrid Floor() => new(Side, Texel);

        static float Area(PaintGrid grid, int paint) => grid.Counts[paint] * Texel * Texel;

        // a car at this heading, a physics step at a time
        static float Drive(PaintGrid grid, Vector2 from, float yawDegrees, float distance, float step, byte paint)
        {
            float yaw = yawDegrees * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
            grid.StampRect(from.x, from.y, dir.x, dir.y, HalfWidth, HalfLength, paint);
            float before = Area(grid, paint);
            Vector2 at = from;
            for (float d = step; d <= distance + 1e-4f; d += step)
            {
                Vector2 next = from + dir * d;
                grid.StampSweep(at.x, at.y, yaw, next.x, next.y, yaw, HalfWidth, HalfLength, paint);
                at = next;
            }
            return Area(grid, paint) - before;
        }

        [Test]
        public void AStraightDrive_PaintsAStripAsWideAsTheFootprint()
        {
            // 0.5 m texels: one strip is a texel row more or less wide than the footprint, by where it lies on the grid; over a few lanes it is the footprint's
            foreach (float yaw in new[] { 0f, 90f, 30f, 45f, 117f })
            {
                float sum = 0f;
                for (int lane = 0; lane < 8; lane++)
                {
                    var grid = Floor();
                    float area = Drive(grid, new Vector2(40.1f + lane * 0.13f, 40.3f - lane * 0.07f), yaw, 30f, 0.4f, 1);
                    Assert.AreEqual(2f * HalfWidth * 30f, area, 30f * 2f * HalfWidth * 0.15f, $"width x distance at {yaw} degrees, lane {lane}");
                    sum += area;
                }
                Assert.AreEqual(2f * HalfWidth * 30f, sum / 8f, 30f * 2f * HalfWidth * 0.05f, $"width x distance at {yaw} degrees");
            }
        }

        [Test]
        public void AFastCar_LeavesNoGaps()
        {
            // sideways at 150 m/s: 3 m a step, more than the footprint is wide
            var slow = Floor();
            var fast = Floor();
            slow.StampRect(30f, 50.1f, 0f, 1f, HalfWidth, HalfLength, 2);
            fast.StampRect(30f, 50.1f, 0f, 1f, HalfWidth, HalfLength, 2);
            for (int i = 0; i < 10; i++)
            {
                fast.StampSweep(30f + i * 3f, 50.1f, 0f, 33f + i * 3f, 50.1f, 0f, HalfWidth, HalfLength, 2);
                for (int k = 0; k < 30; k++)
                    slow.StampSweep(30f + i * 3f + k * 0.1f, 50.1f, 0f, 30f + i * 3f + (k + 1) * 0.1f, 50.1f, 0f, HalfWidth, HalfLength, 2);
            }
            Assert.AreEqual(slow.Counts[2], fast.Counts[2], "the same floor in big steps as in small ones");
            Assert.AreEqual(30f * 2f * HalfLength + 2f * HalfWidth * 2f * HalfLength, Area(fast, 2), 8f);
        }

        [Test]
        public void SolidCells_TakeNoPaint_AndTheCountsAddUp()
        {
            var mask = new byte[PaintMode.ModelledCells * PaintMode.ModelledCells];
            // cell (10, 10) solid: 30..33 m both ways
            mask[10 * PaintMode.ModelledCells + 10] = 1;
            var grid = Floor();
            grid.SetMask(mask, PaintMode.ModelledCells, PaintMode.TexelsPerCell, 1);
            int cell = PaintMode.TexelsPerCell * PaintMode.TexelsPerCell;
            Assert.AreEqual(Side * Side - cell, grid.Paintable);
            grid.StampDisc(31.5f, 31.5f, 6f, 3);
            Assert.AreEqual(0, grid.AtPoint(31.5f, 31.5f), "under the solid thing");
            Assert.AreEqual(3, grid.AtPoint(28f, 31.5f), "beside it");
            Assert.AreEqual(Mathf.PI * 36f - 9f, Area(grid, 3), 3f, "a disc in metres, less the solid cell");
            grid.StampRect(28f, 31.5f, 0f, 1f, HalfWidth, HalfLength, 4);
            Assert.AreEqual(4, grid.AtPoint(28f, 31.5f), "painted over");
            int sum = 0;
            foreach (int count in grid.Counts) sum += count;
            Assert.AreEqual(grid.Paintable, sum, "every paintable texel is somebody's or bare");
        }

        [Test]
        public void Rows_CarryTheHostsFloorToAClient()
        {
            var host = Floor();
            var client = Floor();
            client.TrackStamps = true;
            Drive(host, new Vector2(20f, 20f), 30f, 60f, 0.4f, 1);
            Drive(host, new Vector2(100f, 20f), -40f, 70f, 0.4f, 5);
            host.StampDisc(60f, 80f, 15f, 8);
            // noise no run-length does well on: those rows go two texels a byte
            var random = new System.Random(7);
            for (int z = 195; z < 210; z++)
            for (int x = 0; x < Side; x++)
                host.StampRect((x + 0.5f) * Texel, (z + 0.5f) * Texel, 0f, 1f, 0.1f, 0.1f, (byte)random.Next(0, 9));
            // the client is wrong somewhere, and painted a spot just now that the host has not seen
            client.StampDisc(10f, 110f, 4f, 2);
            for (int i = 0; i < 100; i++) client.NextTick();
            client.StampRect(60f, 80f, 0f, 1f, HalfWidth, HalfLength, 3);

            var buffer = new byte[host.EncodedMax(PartyModeNet.MaxPaintRows)];
            int bytes = 0, raw = 0;
            void Send(int hold)
            {
                bytes = 0;
                for (int row = 0; row < Side; row += 15)
                {
                    int length = host.Encode(row, 15, buffer);
                    Assert.LessOrEqual(length, host.EncodedMax(15));
                    if (buffer[0] == 0) raw++;
                    bytes += length;
                    Assert.IsTrue(client.Decode(row, 15, buffer, length, hold), $"rows from {row}");
                }
            }
            Send(50);
            Assert.AreEqual(1, raw, "only the noisy rows went raw");
            Assert.Less(bytes, 8000, "a whole floor of strips, a splash and a band of noise: a few KB, not the 29 KB of half a byte a texel");
            Assert.AreEqual(0, client.AtPoint(10f, 110f), "what the host never had is gone");
            Assert.AreEqual(3, client.AtPoint(60f, 80f), "fresh paint outlasts the rows");
            Assert.AreEqual(1, client.AtPoint(20f, 20f));
            for (int i = 0; i < 60; i++) client.NextTick();
            Send(50);
            for (int z = 0; z < Side; z++)
            for (int x = 0; x < Side; x++)
                if (host.At(x, z) != client.At(x, z)) Assert.Fail($"texel {x},{z}: host {host.At(x, z)}, client {client.At(x, z)}");
            CollectionAssert.AreEqual(host.Counts, client.Counts);

            Assert.IsFalse(client.Decode(0, 15, new byte[] { 1, 1 }, 2, 0), "half a run");
            Assert.IsFalse(client.Decode(0, 15, new byte[] { 1, 12, 200 }, 3, 0), "no such paint");
            Assert.IsFalse(client.Decode(230, 15, buffer, 3, 0), "past the floor");
        }
    }
}
#endif

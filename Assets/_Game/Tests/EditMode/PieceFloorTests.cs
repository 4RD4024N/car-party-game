using System.Collections.Generic;
using System.Linq;
using CarParty.Modes;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The tyre-sized pieces a Spleef floor breaks into, and that every machine takes the same ones out of the few bytes the host sends.</summary>
    public class PieceFloorTests
    {
        static IEnumerable<PieceFloor> Floors()
        {
            foreach (int across in new[] { 17, 29 }) yield return new PieceFloor(new HexFloor(across, 6f), 8);
            yield return new PieceFloor(new SquareFloor(25, 6.5f), 9);
            yield return new PieceFloor(new SquareFloor(25, 8f), 9);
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
        public void Pieces_FillABlockExactly_AndFitTheNet()
        {
            foreach (var floor in Floors())
            {
                float all = 0f;
                for (int k = 0; k < floor.Per; k++) all += Area(floor.Outline(k));
                Assert.AreEqual(floor.Blocks.Pitch * floor.Blocks.Pitch * (floor.Blocks.Hex ? 0.8660254f : 1f), all, 1e-2f);
                Assert.LessOrEqual(floor.Per, 128);
            }
        }

        [Test]
        public void EveryPiece_IsUnderItsOwnMiddle_AndNeighboursKnowEachOther()
        {
            foreach (var floor in Floors())
                for (int i = 0; i < floor.Count; i++)
                {
                    Vector2 inside = Vector2.zero;
                    foreach (var p in floor.Outline(i)) inside += p / floor.Outline(i).Length;
                    Assert.AreEqual(i, floor.At(floor.Blocks.Middle(floor.BlockOf(i)) + new Vector3(inside.x, 0f, inside.y)));
                    for (int e = 0; e < floor.Outline(i).Length; e++)
                    {
                        int next = floor.Past(i, e);
                        if (next < 0) continue;
                        bool back = false;
                        for (int k = 0; k < floor.Outline(next).Length; k++) back |= floor.Past(next, k) == i;
                        Assert.IsTrue(back, $"{i} and {next}");
                    }
                }
        }

        [Test]
        public void ThePartsOfACutPiece_GoTogether()
        {
            foreach (var floor in Floors())
            {
                var field = new FloorField();
                field.Reset(floor, 0);
                for (int k = 0; k < 30; k++) field.GoRound(new Vector3(k * 1.3f - 20f, 0f, k * 0.7f - 10f), 2.1f, 2f + k * 0.1f);
                field.GoRing(1, 9f);
                field.GoBlock(floor.Blocks.Count / 2, 12f);
                var went = new Dictionary<Vector2Int, float>();
                int parts = 0;
                for (int i = 0; i < floor.Count; i++)
                {
                    if (!went.TryAdd(floor.Place(i), field.Due(i))) parts++;
                    Assert.AreEqual(went[floor.Place(i)], field.Due(i), $"piece {i}");
                }
                Assert.Greater(parts, 0);
            }
        }

        static int Send(FloorField from, FloorField to, bool everything = false)
        {
            using var writer = new FastBufferWriter(1024, Allocator.Temp, 1 << 20);
            if (everything) from.WriteField(writer);
            else
            {
                from.WriteDelta(writer);
                from.ResetDirty();
            }
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            if (everything) to.ReadField(reader);
            else to.ReadDelta(reader, false);
            Assert.AreEqual(reader.Length, reader.Position, "all of it read");
            return writer.Length;
        }

        static int Differ(FloorField a, FloorField b, float now)
        {
            int n = 0;
            for (int i = 0; i < a.Count; i++)
                if (a.Gone(i, now) != b.Gone(i, now)) n++;
            return n;
        }

        [Test]
        public void ARoundOfEightCars_IsTheSameOnEveryMachine_InFewBytes()
        {
            foreach (var floor in Floors())
            {
                FloorField host = new(), client = new(), late = new();
                // each machine lays its own floor
                var theirs = new PieceFloor(floor.Blocks, floor.Split);
                host.Reset(floor, 5.0);
                host.GoBlock(3, 0f);
                int carved = Enumerable.Range(0, floor.Count).First(i => floor.Owner(i) == 3);
                Send(host, client);
                client.Bind(theirs);
                Assert.AreEqual(5.0, client.Start);
                Assert.IsTrue(client.Gone(carved, 0f));
                var random = new System.Random(7);
                var at = new Vector3[8];
                long bytes = 0;
                float t = 0f;
                for (int step = 0; step < 720; step++)
                {
                    t = step / 12f;
                    for (int c = 0; c < 8; c++)
                    {
                        // 9.6 m/s, a round every 0.8 m
                        at[c] += Quaternion.Euler(0f, c * 45f + step * (c - 3.5f) * 2f, 0f) * Vector3.forward * 0.8f;
                        if (at[c].magnitude > floor.Blocks.Half * 0.8f) at[c] *= -0.7f;
                        host.GoRound(at[c], 0.9f, t + 2f);
                    }
                    if (step % 3 == 0) host.Verify(t, 2);
                    if (step == 500) host.GoRing(0, t + 4f);
                    if (step == 510) host.GoBlock(floor.Blocks.Count / 2, t + 3f);
                    if (host.IsDirty()) bytes += Send(host, client);
                }
                Assert.AreEqual(0, Differ(host, client, t));
                Assert.AreEqual(0, Differ(host, client, t + 5f));
                float each = bytes / 60f;
                Debug.Log($"[CarParty] {floor.Blocks.GetType().Name} {floor.Count} pieces, eight cars: {each:F0} B/s to a client");
                Assert.Less(each, 1500f);
                Send(host, late, true);
                late.Bind(theirs);
                Assert.AreEqual(0, Differ(host, late, t), "one who joins late");
                Assert.AreEqual(0, Differ(host, late, t + 5f), "what was still to go too");
            }
        }

        [Test]
        public void AMistake_IsPutRight_ByTheNextRoundsOfTruth()
        {
            var floor = new PieceFloor(new HexFloor(17, 6f), 8);
            FloorField host = new(), client = new();
            host.Reset(floor, 0);
            Send(host, client);
            client.Bind(new PieceFloor(floor.Blocks, 8));
            for (int i = 0; i < 20; i++) host.GoRound(new Vector3(i, 0f, 0f), 2.1f, 1f);
            Send(host, client);
            for (int i = 0; i < floor.Count; i += 5)
                if (!host.Solid(i)) client.Put(i, i % 2 == 0 ? FloorField.Never : 50f);
            Assert.Greater(Differ(host, client, 3f), 0);
            for (int k = 0; k < 40; k++)
            {
                host.Verify(3f + k * 0.25f, 2);
                Send(host, client);
            }
            Assert.AreEqual(0, Differ(host, client, 14f));
        }
    }
}

using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// When each of a floor's tens of thousands of small pieces goes. The host never sends pieces: it sends what happened ("a car passed here, that goes at this moment", 8 bytes) and
    /// every machine works out the same pieces from it; a piece is gone once its moment has passed, no second message. In turn the host sends
    /// blocks as they really are, so whatever a client may have got wrong is put right by itself.
    /// </summary>
    public sealed class FloorField : NetworkVariableBase
    {
        public const float Never = 1e9f;
        // a tick is 20 ms; pieces of one event go within this many seconds of each other
        const float Tick = 0.02f, Spread = 0.22f;
        // so long ago that nobody sees it fall
        public const float Long = 10f;
        const byte Disc = 0, Block = 1, Ring = 2, Truth = 3;
        struct Event
        {
            public byte kind;
            // disc: x and z (cm); block, ring, truth: its number
            public short a, b;
            // disc: decimetres
            public byte reach;
            public ushort at;
            // truth: a bit per piece that is gone
            public ulong low, high;
        }

        PieceFloor floor;
        float[] due = Array.Empty<float>();
        bool[] touched = Array.Empty<bool>();
        // whole centimetres, so that every machine's sum comes out the same
        int[] cmX = Array.Empty<int>(), cmZ = Array.Empty<int>();
        double start;
        int count;
        // host: not sent yet; what a joining client still has to be told besides the blocks; client: all it was told, for a floor built (again) later
        readonly List<Event> fresh = new(), recent = new(), heard = new();
        bool whole;
        int nextTruth;
        float clock;

        /// <summary>Pieces that got their moment since the view last looked; it clears the list</summary>
        public readonly List<int> Changed = new();
        /// <summary>Goes up when the floor is made whole</summary>
        public int Version { get; private set; }
        /// <summary>Bytes the host wrote in changes (tests)</summary>
        public long Written { get; private set; }

        public int Count => count;
        public double Start => start;
        public bool Ready => floor != null && floor.Count == count;
        /// <summary>Seconds since the start at which a piece goes; <see cref="Never"/>: it stays</summary>
        public float Due(int piece) => piece >= 0 && piece < due.Length ? due[piece] : Never;
        public bool Solid(int piece) => Due(piece) >= Never;
        public bool Gone(int piece, float now) => Due(piece) <= now;

        /// <summary>Host, or the editor by itself: a whole floor from this moment on</summary>
        public void Reset(PieceFloor pieces, double now)
        {
            count = pieces.Count;
            start = now;
            clock = 0f;
            fresh.Clear();
            recent.Clear();
            heard.Clear();
            nextTruth = 0;
            whole = true;
            floor = null;
            Take(pieces);
            SetDirty(true);
        }

        /// <summary>Every machine: the floor as built here; what came before it is worked out now</summary>
        public void Bind(PieceFloor pieces)
        {
            if (floor == pieces || pieces == null || count == 0 || pieces.Count != count) return;
            Take(pieces);
            foreach (var e in heard) Apply(e);
        }

        void Take(PieceFloor pieces)
        {
            if (floor == null || cmX.Length != pieces.Count || floor != pieces)
            {
                cmX = new int[pieces.Count];
                cmZ = new int[pieces.Count];
                for (int i = 0; i < cmX.Length; i++)
                {
                    var cm = pieces.Centimetres(i);
                    cmX[i] = cm.x;
                    cmZ[i] = cm.y;
                }
            }
            floor = pieces;
            due = new float[pieces.Count];
            Array.Fill(due, Never);
            // not told: every machine knows the outline
            for (int i = 0; i < due.Length; i++)
                if (pieces.Missing(i)) due[i] = -Long;
            touched = new bool[pieces.Blocks.Count];
            Changed.Clear();
            Version++;
        }

        // ---- host ----

        /// <summary>The pieces whose middles lie within reach of the point go at the moment (seconds since the start)</summary>
        public void GoRound(Vector3 local, float reach, float at) => Raise(new Event
        {
            kind = Disc, a = (short)Mathf.Clamp(Mathf.RoundToInt(local.x * 100f), short.MinValue, short.MaxValue), b = (short)Mathf.Clamp(Mathf.RoundToInt(local.z * 100f), short.MinValue, short.MaxValue),
            reach = (byte)Mathf.Clamp(Mathf.RoundToInt(reach * 10f), 1, 255), at = Ticks(at),
        });

        public void GoBlock(int block, float at) => Raise(new Event { kind = Block, a = (short)block, at = Ticks(at) });
        public void GoRing(int ring, float at) => Raise(new Event { kind = Ring, a = (short)ring, at = Ticks(at) });

        static ushort Ticks(float at) => (ushort)Mathf.Clamp(Mathf.RoundToInt(at / Tick), 0, ushort.MaxValue);

        void Raise(Event e)
        {
            // over a hole there is nothing to tell
            if (Apply(e) == 0) return;
            fresh.Add(e);
            recent.Add(e);
            if (!IsDirty()) SetDirty(true);
        }

        /// <summary>Host, now and then: the next few broken blocks as they are</summary>
        public void Verify(float now, int blocks)
        {
            clock = now;
            recent.RemoveAll(e => e.at * Tick + Spread < now - 0.5f);
            if (!Ready || touched.Length == 0) return;
            for (int looked = 0; looked < touched.Length && blocks > 0; looked++)
            {
                int block = nextTruth;
                nextTruth = (nextTruth + 1) % touched.Length;
                if (!touched[block]) continue;
                fresh.Add(Picture(block, now));
                blocks--;
                if (!IsDirty()) SetDirty(true);
            }
        }

        Event Picture(int block, float now)
        {
            var e = new Event { kind = Truth, a = (short)block, at = Ticks(now) };
            float at = e.at * Tick;
            for (int k = 0; k < floor.Per; k++)
            {
                if (due[block * floor.Per + k] > at) continue;
                if (k < 64) e.low |= 1ul << k;
                else e.high |= 1ul << k - 64;
            }
            return e;
        }

        // ---- every machine ----

        int Apply(in Event e)
        {
            int n = 0, per = floor.Per;
            float at = e.at * Tick;
            switch (e.kind)
            {
                case Disc:
                    int reach = e.reach * 10, far = Mathf.CeilToInt(floor.Blocks.Pitch * 75f) + reach;
                    for (int block = 0; block < touched.Length; block++)
                    {
                        // the block's first piece is no further from its middle than this
                        int first = block * per;
                        if (Math.Abs(cmX[first] - e.a) > far * 2 || Math.Abs(cmZ[first] - e.b) > far * 2) continue;
                        for (int i = first; i < first + per; i++)
                        {
                            int x = cmX[i] - e.a, z = cmZ[i] - e.b;
                            if (x * x + z * z <= reach * reach && Goes(i, at)) n++;
                        }
                    }
                    break;
                case Block:
                    if (e.a < 0 || e.a >= touched.Length) break;
                    n = GoesWith(e.a, at);
                    foreach (int next in floor.Blocks.Beside(e.a))
                        for (int i = next * per; i < (next + 1) * per; i++)
                            if (floor.Owner(i) == e.a && Goes(i, at)) n++;
                    break;
                case Ring:
                    for (int i = 0; i < due.Length; i++)
                        if (floor.Blocks.RingOf(floor.Owner(i)) == e.a && Goes(i, at)) n++;
                    break;
                case Truth:
                    if (e.a < 0 || e.a >= touched.Length) break;
                    for (int k = 0; k < per; k++)
                    {
                        int i = e.a * per + k;
                        bool gone = ((k < 64 ? e.low >> k : e.high >> (k - 64)) & 1ul) == 1ul;
                        if (gone && due[i] > at) Put(i, at - Long);
                        // still there on the host, though here it went well before
                        else if (!gone && due[i] < at - 0.1f) Put(i, Never);
                    }
                    break;
            }
            return n;
        }

        int GoesWith(int block, float at)
        {
            int n = 0;
            for (int i = block * floor.Per; i < (block + 1) * floor.Per; i++)
                if (floor.Owner(i) == block && Goes(i, at)) n++;
            return n;
        }

        bool Goes(int piece, float at)
        {
            if (due[piece] < Never) return false;
            // at 0: never there in this round
            Put(piece, at <= 0f ? -Long : at + Spread * floor.Own01(piece));
            return true;
        }

        /// <summary>One piece by itself (the editor's stills)</summary>
        public void Put(int piece, float at)
        {
            due[piece] = at;
            touched[piece / floor.Per] = true;
            Changed.Add(piece);
        }

        // ---- the wire ----

        public override void ResetDirty()
        {
            base.ResetDirty();
            fresh.Clear();
            whole = false;
        }

        public override void WriteField(FastBufferWriter writer)
        {
            writer.WriteValueSafe(count);
            writer.WriteValueSafe(start);
            int blocks = 0;
            foreach (bool t in touched)
                if (t) blocks++;
            writer.WriteValueSafe((ushort)(blocks + recent.Count));
            for (int b = 0; b < touched.Length; b++)
                if (touched[b]) Write(writer, Picture(b, clock));
            foreach (var e in recent) Write(writer, e);
        }

        public override void ReadField(FastBufferReader reader)
        {
            reader.ReadValueSafe(out int pieces);
            reader.ReadValueSafe(out double from);
            count = pieces;
            start = from;
            heard.Clear();
            var here = floor;
            floor = null;
            Changed.Clear();
            ReadEvents(reader);
            Bind(here);
        }

        public override void WriteDelta(FastBufferWriter writer)
        {
            int before = writer.Length;
            writer.WriteValueSafe(whole);
            if (whole) WriteField(writer);
            else
            {
                writer.WriteValueSafe((ushort)fresh.Count);
                foreach (var e in fresh) Write(writer, e);
            }
            Written += writer.Length - before;
        }

        public override void ReadDelta(FastBufferReader reader, bool keepDirtyDelta)
        {
            reader.ReadValueSafe(out bool all);
            if (all) ReadField(reader);
            else ReadEvents(reader);
        }

        void ReadEvents(FastBufferReader reader)
        {
            reader.ReadValueSafe(out ushort n);
            for (int i = 0; i < n; i++)
            {
                var e = Read(reader);
                // the rounds of truth come again by themselves
                if (e.kind != Truth || !Ready) heard.Add(e);
                if (Ready) Apply(e);
            }
        }

        // a disc 8 bytes, a block or a ring 5, a block's truth 5 and a bit per piece
        void Write(FastBufferWriter writer, in Event e)
        {
            writer.WriteValueSafe(e.kind);
            writer.WriteValueSafe(e.a);
            writer.WriteValueSafe(e.at);
            if (e.kind == Disc)
            {
                writer.WriteValueSafe(e.b);
                writer.WriteValueSafe(e.reach);
            }
            if (e.kind != Truth) return;
            writer.WriteValueSafe(e.low);
            writer.WriteValueSafe(e.high);
        }

        static Event Read(FastBufferReader reader)
        {
            var e = new Event();
            reader.ReadValueSafe(out e.kind);
            reader.ReadValueSafe(out e.a);
            reader.ReadValueSafe(out e.at);
            if (e.kind == Disc)
            {
                reader.ReadValueSafe(out e.b);
                reader.ReadValueSafe(out e.reach);
            }
            if (e.kind != Truth) return e;
            reader.ReadValueSafe(out e.low);
            reader.ReadValueSafe(out e.high);
            return e;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A stunt course worked out from a seed: its pieces end to end, in metres from the start. Plain maths, the same on every machine.</summary>
    public sealed class StuntCourse
    {
        public readonly struct Placed
        {
            public readonly StuntPiece piece;
            public readonly StuntJoint joint;
            /// <summary>Metres of road before it.</summary>
            public readonly float along;

            public Placed(StuntPiece piece, StuntJoint joint, float along)
            {
                this.piece = piece;
                this.joint = joint;
                this.along = along;
            }

            public StuntSpot At(float u) => piece.At(u).From(joint);
        }

        /// <summary>The room a bit of road takes: road, car and camera over it, as an upright column.</summary>
        public readonly struct Column
        {
            public readonly float x, z, radius, low, high, along;

            public Column(float x, float z, float radius, float low, float high, float along)
            {
                this.x = x;
                this.z = z;
                this.radius = radius;
                this.low = low;
                this.high = high;
                this.along = along;
            }

            public bool Hits(in Column other)
            {
                if (low > other.high || other.low > high) return false;
                float dx = x - other.x, dz = z - other.z, apart = radius + other.radius;
                return dx * dx + dz * dz < apart * apart;
            }
        }

        // room over the road (car and camera), under it, and past its rails (m)
        const float Over = 6f, Under = 1.5f, Beside = 1.4f, Every = 2f;
        /// <summary>Road this near along (m) may touch: it is the same bit of road.</summary>
        public const float Neighbours = 45f;

        public readonly int Seed;
        public readonly List<Placed> Pieces = new();
        public readonly List<Column> Room = new();
        public StuntJoint End { get; private set; } = new(Vector3.zero, 0f);
        public float Length { get; private set; }

        public StuntCourse(int seed) => Seed = seed;

        public void Add(StuntPiece piece)
        {
            var placed = new Placed(piece, End, Length);
            Pieces.Add(placed);
            Room.AddRange(RoomOf(placed));
            Length += piece.Length;
            End = End.Then(piece.Exit);
        }

        public void TakeBack()
        {
            var last = Pieces[^1];
            Pieces.RemoveAt(Pieces.Count - 1);
            Room.RemoveAll(c => c.along >= last.along);
            Length = last.along;
            End = last.joint;
        }

        /// <summary>Its room, or only every so many columns of its road: for a quick look whether it fits at all.</summary>
        public static List<Column> RoomOf(Placed placed, int every = 1)
        {
            var room = new List<Column>();
            var piece = placed.piece;
            foreach (var (from, to) in piece.Stretches())
            {
                if (from > 0f && every == 1)
                {
                    // the air a jump goes through: from the lip up and over, down to the slope
                    Vector3 lip = placed.At(piece.Gap - StuntPieceKit.LipEnd).middle, on = placed.At(from).middle;
                    float wide = StuntPieceKit.Half + Beside;
                    int steps = Mathf.CeilToInt(Vector3.Distance(lip, on) / Every);
                    for (int i = 1; i < steps; i++)
                    {
                        Vector3 p = Vector3.Lerp(lip, on, i / (float)steps);
                        room.Add(new Column(p.x, p.z, wide, p.y - Under, p.y + Over * 2f, placed.along + from));
                    }
                }
                int count = Mathf.Max(1, Mathf.CeilToInt((to - from) / Every));
                for (int i = every - 1; i < count; i += every)
                {
                    float u = Mathf.Lerp(from, to, i / (float)count);
                    room.Add(ColumnAt(placed.At(u), placed.along + u, piece));
                }
            }
            return room;
        }

        static Column ColumnAt(in StuntSpot spot, float along, StuntPiece piece)
        {
            // a tube's own height over the road; on a jump's slope cars are still well up in the air, but nothing is laid that near either
            float tall = Mathf.Max(Mathf.Max(Over, piece.Above), spot.curl > 0.4f ? StuntSpot.TubeRadius * 2f + 1f : 0f), wide = spot.half + Beside + piece.Beside, deep = Under + piece.Below;
            Vector3 right = spot.Right * wide, up = spot.up;
            Vector3 heart = spot.middle + up * ((tall - deep) * 0.5f);
            float low = float.MaxValue, high = float.MinValue, radius = 0f;
            for (int corner = 0; corner < 4; corner++)
            {
                Vector3 p = spot.middle + ((corner & 1) == 0 ? right : -right) + up * ((corner & 2) == 0 ? tall : -deep);
                low = Mathf.Min(low, p.y);
                high = Mathf.Max(high, p.y);
                radius = Mathf.Max(radius, new Vector2(p.x - heart.x, p.z - heart.z).magnitude);
            }
            return new Column(heart.x, heart.z, radius, low, high, along);
        }

        /// <summary>Whether a column of road added now would go through road already there.</summary>
        public static bool Clashes(in Column column, List<Column> room)
        {
            foreach (var other in room)
                if (Mathf.Abs(column.along - other.along) > Neighbours && column.Hits(other)) return true;
            return false;
        }
    }

    /// <summary>Puts a stunt course together: breather, stunt, breather, stunt, never through itself, every kind of stunt before any comes again (docs/StuntCourse.md).</summary>
    public static class StuntAssembler
    {
        const float TargetLength = 3700f, Opening = 75f, Closing = 60f;
        const float MaxOut = 470f, MaxUp = 92f, MaxDown = 28f;
        const int Tries = 30, Attempts = 40, MaxBacktracks = 24, MinStunts = 6, MinHazards = 5, DeckHazards = 6;

        /// <summary>The course for a seed; a seed that would not work out takes the next one along, the same everywhere.</summary>
        public static StuntCourse Build(int seed)
        {
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                var course = Compose(seed + attempt * 7919);
                if (course != null) return course;
            }
            return null;
        }

        static float Range(System.Random dice, float min, float max) => min + (float)dice.NextDouble() * (max - min);
        static float Side(System.Random dice) => dice.NextDouble() < 0.5 ? -1f : 1f;

        static StuntCourse Compose(int seed)
        {
            var dice = new System.Random(seed);
            var course = new StuntCourse(seed);
            var deck = new List<string>();
            int backtracks = 0;
            course.Add(StuntPieceKit.Straight(Opening));
            while (course.Length < TargetLength)
            {
                bool stunt = course.Pieces[^1].piece.Kind == StuntPiece.Sort.Calm && course.Pieces.Count > 1;
                if (stunt ? AddStunt(dice, course, deck) : AddCalm(dice, course)) continue;
                if (backtracks++ >= MaxBacktracks) return null;
                for (int k = 0; k < 2 && course.Pieces.Count > 1; k++)
                {
                    var last = course.Pieces[^1].piece;
                    if (last.Kind == StuntPiece.Sort.Stunt) deck.Add(last.Name);
                    course.TakeBack();
                }
            }
            if (!TryAdd(course, StuntPieceKit.Straight(Closing))) return null;
            foreach (string name in Stunts)
                if (!course.Pieces.Exists(p => p.piece.Name == name)) return null;
            int kinds = 0;
            foreach (string name in Obstacles)
                if (course.Pieces.Exists(p => p.piece.Name == name)) kinds++;
            if (kinds < MinHazards) return null;
            return course.Pieces.FindAll(p => p.piece.Kind == StuntPiece.Sort.Stunt).Count >= MinStunts ? course : null;
        }

        static readonly string[] Stunts = { "jump", "loop", "helix", "tube" };
        // a deck holds some of the obstacle pieces, those not on the course yet, so no two courses have the same ones
        static string[] Obstacles => StuntPieceKit.ObstacleNames;

        static bool AddStunt(System.Random dice, StuntCourse course, List<string> deck)
        {
            // the next off the shuffled deck that fits here; a new deck is only opened once this one is dealt out
            if (deck.Count == 0)
            {
                deck.AddRange(Stunts);
                var left = new List<string>(Obstacles);
                left.RemoveAll(name => course.Pieces.Exists(p => p.piece.Name == name));
                for (int k = 0; k < DeckHazards && left.Count > 0; k++)
                {
                    int pick = dice.Next(left.Count);
                    deck.Add(left[pick]);
                    left.RemoveAt(pick);
                }
                for (int i = deck.Count - 1; i > 0; i--)
                {
                    int j = dice.Next(i + 1);
                    (deck[i], deck[j]) = (deck[j], deck[i]);
                }
            }
            for (int i = 0; i < deck.Count; i++)
                for (int t = 0; t < Tries; t++)
                {
                    if (!TryAdd(course, Draw(deck[i], dice, course))) continue;
                    deck.RemoveAt(i);
                    return true;
                }
            return false;
        }

        static bool AddCalm(System.Random dice, StuntCourse course)
        {
            for (int t = 0; t < Tries; t++)
            {
                double roll = dice.NextDouble();
                string name = roll < 0.58 ? "bend" : roll < 0.76 ? "hairpin" : roll < 0.92 ? "hill" : "boost";
                if (TryAdd(course, Draw(name, dice, course))) return true;
            }
            return false;
        }

        static StuntPiece Draw(string name, System.Random dice, StuntCourse course)
        {
            float height = course.End.position.y, progress = Mathf.Clamp01(course.Length / TargetLength);
            float climb = height > 26f ? -1f : height < 6f ? 1f : Side(dice);
            float Turn()
            {
                Vector3 home = -course.End.position;
                home.y = 0f;
                float homeward = Vector3.Dot(course.End.Turn * Vector3.right, home) >= 0f ? 1f : -1f;
                return dice.NextDouble() < Mathf.Lerp(0.5f, 0.95f, home.magnitude / 260f) ? homeward : -homeward;
            }
            // wide at first, tighter toward the finish
            float tight = 1f - 0.22f * progress;
            if (Array.IndexOf(Obstacles, name) >= 0) return StuntPieceKit.Obstacles(name, dice);
            switch (name)
            {
                case "bend":
                    return StuntPieceKit.Bend(Turn() * Range(dice, 45f, 110f), Range(dice, 68f, 95f) * tight, Range(dice, 22f, 30f));
                case "hairpin":
                    return StuntPieceKit.Bend(Turn() * Range(dice, 150f, 185f), Range(dice, 56f, 66f) * tight, Range(dice, 30f, 35f));
                case "hill":
                    return StuntPieceKit.Hill(Range(dice, 110f, 140f), climb * Range(dice, 8f, 14f));
                case "boost":
                    return StuntPieceKit.Straight(Range(dice, 55f, 75f), pad: true);
                case "jump":
                    return StuntPieceKit.Jump(Range(dice, 34f, 42f), Range(dice, 6.5f, 7.5f), Range(dice, 4f, 4.5f), Range(dice, 2.5f, 4f));
                case "loop":
                    return StuntPieceKit.Loop(Range(dice, 40f, 48f), Range(dice, 21f, 24f), Side(dice) * Range(dice, 18.5f, 20.5f));
                case "helix":
                    float turns = dice.NextDouble() < 0.5 ? 1f : 1.25f;
                    return StuntPieceKit.Helix(Turn() * 360f * turns, Range(dice, 50f, 60f), Range(dice, 28f, 33f), climb * Range(dice, 17.5f, 20f) * turns);
                default:
                    return StuntPieceKit.Tube(Range(dice, 140f, 200f), Turn() * Range(dice, 0f, 70f), climb * Range(dice, 0f, 9f));
            }
        }

        static bool Fits(StuntCourse course, StuntCourse.Placed placed, int every)
        {
            foreach (var column in StuntCourse.RoomOf(placed, every))
            {
                if (column.x * column.x + column.z * column.z > MaxOut * MaxOut || column.high > MaxUp || column.low < -MaxDown) return false;
                if (StuntCourse.Clashes(column, course.Room)) return false;
            }
            return true;
        }

        static bool TryAdd(StuntCourse course, StuntPiece piece)
        {
            if (!course.End.Meets(piece.Entry)) return false;
            var placed = new StuntCourse.Placed(piece, course.End, course.Length);
            if (!Fits(course, placed, 8) || !Fits(course, placed, 1)) return false;
            course.Add(piece);
            return true;
        }
    }
}

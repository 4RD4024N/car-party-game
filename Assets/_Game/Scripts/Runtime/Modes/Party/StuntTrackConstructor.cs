using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Puts a stunt track together from a catalogue of sections, differently for every seed and the same on every machine.
    /// Each section is tried first on a <see cref="StuntTrack.Plan"/>: one that would run through road already laid, leave the
    /// sky the map has, or climb or sink too far is passed over for another. Too few sections fitting starts again on the next seed.
    /// </summary>
    public static class StuntTrackConstructor
    {
        const int MinSections = 14, MaxSections = 24;
        const float TargetLength = 2700f;
        const float OpeningLength = 55f, ClosingLength = 45f;
        // two stretches of road closer than this across (m) and this in height clash, unless they are this near along the road
        const float Clearance = 16f, Headroom = 11f, Neighbours = 45f;
        // how far from the start the road may go (the sky and cloud reach about 440 m), climb and sink
        const float MaxRadius = 380f, MaxRise = 70f, MaxSink = 60f;
        const int TriesPerSection = 40, Attempts = 12, MaxBacktracks = 16;

        /// <summary>What a section is shaped by when it is drawn: how high the road is above the start and how far out it is,
        /// so climbs and bends turn back before the road runs out of sky.</summary>
        readonly struct Situation
        {
            public readonly float Height;
            readonly float homeSide, distance;

            public Situation(StuntTrack plan, Vector3 start)
            {
                Height = plan.End.y - start.y;
                Vector3 home = start - plan.End;
                home.y = 0f;
                distance = home.magnitude;
                homeSide = Vector3.Dot(Vector3.Cross(Vector3.up, plan.Heading), home) >= 0f ? 1f : -1f;
            }

            /// <summary>Up (+1) or down (-1) for a section that climbs either way: back toward the start's height once well off it.</summary>
            public float Climb(System.Random rng) => Height > 18f ? -1f : Height < -18f ? 1f : rng.NextDouble() < 0.5 ? -1f : 1f;

            /// <summary>Right (+1) or left (-1) for a bend: mostly back toward the start once far out, either way near it.</summary>
            public float Turn(System.Random rng)
            {
                double homeward = distance > 200f ? 0.85 : distance > 120f ? 0.65 : 0.5;
                return rng.NextDouble() < homeward ? homeSide : -homeSide;
            }
        }

        /// <summary>What a section asks of a driver: a breather, something in the way, or a stunt.</summary>
        enum Kind { Calm, Obstacle, Stunt }

        sealed class Section
        {
            public readonly string Name;
            public readonly float Weight;
            public readonly Kind Kind;
            public readonly Func<System.Random, Situation, Action<StuntTrack>> Draw;

            public Section(string name, float weight, Kind kind, Func<System.Random, Situation, Action<StuntTrack>> draw)
            {
                Name = name;
                Weight = weight;
                Kind = kind;
                Draw = draw;
            }
        }

        static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);
        static int Range(System.Random rng, int min, int maxInclusive) => rng.Next(min, maxInclusive + 1);
        static float Side(System.Random rng) => rng.NextDouble() < 0.5 ? -1f : 1f;

        // every section draws its numbers once, so the plan and the real track get the same piece; stunts bring their own run-up
        static readonly Section[] Catalogue =
        {
            new("bend", 3f, Kind.Calm, (r, s) =>
            {
                float degrees = s.Turn(r) * Range(r, 60f, 120f), radius = Range(r, 34f, 50f), bank = Range(r, 28f, 42f);
                return t => t.Turn(degrees, radius, bank);
            }),
            new("hairpin", 1.2f, Kind.Calm, (r, s) =>
            {
                float side = s.Turn(r), radius = Range(r, 32f, 40f), bank = Range(r, 40f, 50f);
                return t => t.Straight(18f).Turn(side * 180f, radius, bank).Straight(18f);
            }),
            new("hill", 1.4f, Kind.Calm, (r, s) =>
            {
                float length = Range(r, 50f, 70f), rise = s.Climb(r) * Range(r, 8f, 14f);
                return t => t.Hill(length, rise);
            }),
            new("helix", 1f, Kind.Stunt, (r, s) =>
            {
                float turns = 1.25f + 0.25f * Range(r, 0, 3);
                float degrees = s.Turn(r) * 360f * turns, radius = Range(r, 34f, 42f), bank = Range(r, 32f, 40f);
                float rise = s.Climb(r) * Range(r, 14f, 17f) * turns;
                return t => t.Straight(20f).Helix(degrees, radius, rise, bank).Straight(20f);
            }),
            new("chicane", 1.4f, Kind.Calm, (r, s) =>
            {
                float length = Range(r, 60f, 80f), offset = Side(r) * Range(r, 8f, 14f);
                return t => t.Chicane(length, offset);
            }),
            new("waveturn", 1.2f, Kind.Calm, (r, s) =>
            {
                float degrees = s.Turn(r) * Range(r, 70f, 110f), radius = Range(r, 45f, 60f), height = Range(r, 2f, 3.2f);
                int humps = Range(r, 2, 3);
                return t => t.WaveTurn(degrees, radius, humps, height);
            }),
            new("waves", 1f, Kind.Calm, (r, s) =>
            {
                float length = Range(r, 70f, 90f), height = Range(r, 1.5f, 2.2f);
                int count = Range(r, 3, 4);
                return t => t.Waves(length, count, height);
            }),
            new("slalom", 0.9f, Kind.Calm, (r, s) =>
            {
                float length = Range(r, 150f, 200f), sway = Range(r, 8f, 11f), bank = Range(r, 25f, 35f);
                return t => t.Slalom(length, sway, 2, bank);
            }),
            new("wallride", 1f, Kind.Stunt, (r, s) =>
            {
                float length = Range(r, 60f, 75f), roll = Range(r, 78f, 86f), side = Side(r);
                return t => t.Straight(16f).WallRide(length, roll, side).Straight(16f);
            }),
            new("loop", 1f, Kind.Stunt, (r, s) =>
            {
                float runUp = Range(r, 40f, 46f), radius = Range(r, 14f, 15.5f), sideways = Side(r) * Range(r, 16f, 18f);
                return t => t.BoostStraight(runUp).Loop(radius, sideways).Straight(28f);
            }),
            new("corkscrew", 0.8f, Kind.Stunt, (r, s) =>
            {
                float length = Range(r, 110f, 140f), radius = Range(r, 9f, 11f), side = Side(r);
                return t => t.BoostStraight(44f).Corkscrew(length, radius, side).Straight(28f);
            }),
            new("jump", 1.2f, Kind.Stunt, (r, s) =>
            {
                float runUp = Range(r, 34f, 42f), ramp = Range(r, 16f, 18f), angle = Range(r, 20f, 23f);
                float gap = Range(r, 18f, 26f), drop = Range(r, 4f, 7f), landing = Range(r, 32f, 36f);
                return t => t.BoostStraight(runUp).Jump(ramp, angle, gap, drop, landing).Straight(16f);
            }),
            new("stepup", 0.8f, Kind.Stunt, (r, s) =>
            {
                float gap = Range(r, 10f, 14f), rise = Range(r, 1.5f, 3f);
                return t => t.BoostStraight(44f).Jump(18f, 24f, gap, -rise, 32f).Straight(16f);
            }),
            new("drop", 0.8f, Kind.Stunt, (r, s) =>
            {
                // a cliff: nothing to fall down to once low already
                if (s.Height < -25f) return null;
                float gap = Range(r, 14f, 20f), drop = Range(r, 10f, 16f);
                return t => t.Straight(24f).Jump(10f, 4f, gap, drop, 40f).Straight(10f);
            }),
            new("funnel", 0.7f, Kind.Stunt, (r, s) =>
            {
                float degrees = s.Turn(r) * Range(r, 270f, 360f), rise = s.Climb(r) * Range(r, 12f, 16f);
                return t => t.Funnel(degrees, 46f, 24f, 45f, rise).Straight(20f);
            }),
            new("sweepers", 0.9f, Kind.Obstacle, (r, s) =>
            {
                float length = Range(r, 55f, 70f);
                int count = Range(r, 1, 2);
                return t => t.Straight(length, sweepers: count);
            }),
            new("shuttles", 0.9f, Kind.Obstacle, (r, s) =>
            {
                float length = Range(r, 60f, 75f), period = Range(r, 2.8f, 3.6f);
                int count = Range(r, 2, 3);
                return t => t.Shuttles(length, count, period);
            }),
            new("hammers", 0.9f, Kind.Obstacle, (r, s) =>
            {
                float length = Range(r, 70f, 85f);
                int count = Range(r, 2, 3);
                return t => t.Hammers(length, count);
            }),
            new("bollards", 0.7f, Kind.Obstacle, (r, s) =>
            {
                float length = Range(r, 55f, 65f);
                int rows = Range(r, 3, 4);
                return t => t.Bollards(length, rows);
            }),
            new("arches", 0.8f, Kind.Calm, (r, s) =>
            {
                float length = Range(r, 60f, 80f);
                int count = Range(r, 3, 5);
                return t => t.Arches(length, count);
            }),
            new("split", 1f, Kind.Stunt, (r, s) =>
            {
                float side = Side(r), gap = Range(r, 14f, 20f), wide = Range(r, 14f, 22f);
                return t => t.Straight(12f).Split(side, gap, wide);
            }),
        };

        /// <summary>The track for seed, its start at start heading +Z; null if no seed near it would make one (try another map).</summary>
        public static StuntTrack Build(string name, Vector3 start, int seed)
        {
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                var recipe = Compose(start, seed + attempt * 7919, out var names);
                if (recipe == null) continue;
                var track = new StuntTrack(name, start, Vector3.forward);
                foreach (var piece in recipe) piece(track);
                Debug.Log($"[CarParty] Stunt constructor, seed {seed + attempt * 7919}: {string.Join(", ", names)} ({track.Line.Count} m, {track.Checkpoints.Count - 1} checkpoints)");
                return track.Finish();
            }
            return null;
        }

        // the pieces in order, opening and closing straights included; null if too few sections fit
        static List<Action<StuntTrack>> Compose(Vector3 start, int seed, out List<string> names)
        {
            var rng = new System.Random(seed);
            var laidOut = new List<(string name, Action<StuntTrack> piece)> { (null, t => t.Straight(OpeningLength)) };
            var used = new Dictionary<string, int>();
            StuntTrack plan = null;
            Laid laid = null;
            // the plan and the road laid worked out again from the pieces kept (after taking some back)
            void Replay()
            {
                plan = StuntTrack.Plan(start, Vector3.forward);
                laid = new Laid();
                foreach (var (_, piece) in laidOut) Lay(plan, laid, piece);
            }
            void TakeBack()
            {
                var name = laidOut[^1].name;
                laidOut.RemoveAt(laidOut.Count - 1);
                used[name]--;
            }
            int Sections() => laidOut.Count - 1;
            Replay();

            int backtracks = 0;
            while (Sections() < MaxSections && laid.Length < TargetLength)
            {
                if (TryPlace(rng, start, plan, laid, laidOut, used)) continue;
                // stuck: take the last one or two back and go another way
                if (Sections() == 0 || backtracks++ >= MaxBacktracks) break;
                for (int k = 0; k < 2 && Sections() > 0; k++) TakeBack();
                Replay();
            }

            Action<StuntTrack> closing = t => t.Straight(ClosingLength);
            while (Sections() >= MinSections && !Fits(plan, closing, laid, start))
            {
                TakeBack();
                Replay();
            }
            names = laidOut.Skip(1).Select(e => e.name).ToList();
            if (Sections() < MinSections)
            {
                Debug.Log($"[CarParty] Stunt constructor, seed {seed}: gave up after {string.Join(", ", names)} ({laid.Length:F0} m, end {plan.End - start:F0})");
                return null;
            }
            laidOut.Add((null, closing));
            return laidOut.Select(e => e.piece).ToList();
        }

        static bool TryPlace(System.Random rng, Vector3 start, StuntTrack plan, Laid laid, List<(string name, Action<StuntTrack> piece)> laidOut,
            Dictionary<string, int> used)
        {
            string last = laidOut[^1].name;
            float progress = laid.Length / TargetLength;
            for (int attempt = 0; attempt < TriesPerSection; attempt++)
            {
                var section = Pick(rng, last, used, progress);
                var piece = section.Draw(rng, new Situation(plan, start));
                if (piece == null || !Fits(plan, piece, laid, start)) continue;
                Lay(plan, laid, piece);
                laidOut.Add((section.Name, piece));
                used[section.Name] = used.GetValueOrDefault(section.Name) + 1;
                return true;
            }
            return false;
        }

        static readonly Dictionary<string, Section> ByName = Catalogue.ToDictionary(s => s.Name);

        // weighted draw, never the last section again, each one rarer the more it is already in
        static Section Pick(System.Random rng, string last, Dictionary<string, int> used, float progress)
        {
            Kind? lastKind = last != null ? ByName[last].Kind : null;
            float total = 0f;
            foreach (var s in Catalogue) total += Chance(s, last, lastKind, used, progress);
            float roll = (float)rng.NextDouble() * total;
            foreach (var s in Catalogue)
            {
                roll -= Chance(s, last, lastKind, used, progress);
                if (roll <= 0f) return s;
            }
            return Catalogue[0];
        }

        // the flow: a breather after every stunt, never two obstacles running, an easy start, and more stunts the nearer the finish
        static float Chance(Section s, string last, Kind? lastKind, Dictionary<string, int> used, float progress)
        {
            if (s.Name == last) return 0f;
            if (lastKind == Kind.Stunt && s.Kind == Kind.Stunt) return 0f;
            if (lastKind == Kind.Obstacle && s.Kind == Kind.Obstacle) return 0f;
            float weight = s.Weight / (1f + 1.5f * used.GetValueOrDefault(s.Name));
            if (lastKind == null && s.Kind != Kind.Calm) weight *= 0.25f;
            if (s.Kind == Kind.Stunt) weight *= Mathf.Lerp(0.7f, 1.6f, Mathf.Clamp01(progress));
            return weight;
        }

        static bool Fits(StuntTrack plan, Action<StuntTrack> piece, Laid laid, Vector3 start)
        {
            var trial = StuntTrack.Plan(plan.End, plan.Heading);
            piece(trial);
            float along = laid.Length;
            Vector3 previous = trial.Line[0];
            foreach (var p in Filled(trial.Line))
            {
                along += Vector3.Distance(previous, p);
                previous = p;
                if (!Clear(p, along, laid, start)) return false;
            }
            // a fork's other lane, about as far along as the lane beside it
            along = laid.Length;
            foreach (var p in Filled(trial.SideLine))
            {
                along += SideStep;
                if (!Clear(p, along, laid, start)) return false;
            }
            return true;
        }

        const float SideStep = 1f;

        static bool Clear(Vector3 p, float along, Laid laid, Vector3 start)
        {
            Vector2 flat = new(p.x - start.x, p.z - start.z);
            if (flat.sqrMagnitude > MaxRadius * MaxRadius) return false;
            if (p.y - start.y > MaxRise || start.y - p.y > MaxSink) return false;
            return !laid.Clashes(p, along);
        }

        static void Lay(StuntTrack plan, Laid laid, Action<StuntTrack> piece)
        {
            int from = plan.Line.Count, sideFrom = plan.SideLine.Count;
            float along = laid.Length;
            piece(plan);
            var points = plan.Line.GetRange(from, plan.Line.Count - from);
            if (from > 0) points.Insert(0, plan.Line[from - 1]);
            foreach (var p in Filled(points)) laid.Add(p);
            foreach (var p in Filled(plan.SideLine.GetRange(sideFrom, plan.SideLine.Count - sideFrom)))
            {
                along += SideStep;
                laid.AddBeside(p, along);
            }
        }

        // the road's points with the air over a jump's gap filled in, so nothing is laid through where cars fly
        static IEnumerable<Vector3> Filled(List<Vector3> line)
        {
            for (int i = 0; i < line.Count; i++)
            {
                if (i > 0)
                {
                    float gap = Vector3.Distance(line[i - 1], line[i]);
                    int steps = Mathf.FloorToInt(gap / 2f);
                    for (int k = 1; k < steps; k++) yield return Vector3.Lerp(line[i - 1], line[i], k / (float)steps);
                }
                yield return line[i];
            }
        }

        /// <summary>The road laid so far, in cells for quick asking, each point with how far along the road it is.</summary>
        sealed class Laid
        {
            const float Cell = Clearance;
            readonly Dictionary<(int, int), List<(Vector3 point, float along)>> cells = new();
            Vector3 last;
            bool any;

            public float Length { get; private set; }

            public void Add(Vector3 p)
            {
                if (any) Length += Vector3.Distance(last, p);
                last = p;
                any = true;
                var key = Key(p);
                if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<(Vector3, float)>();
                list.Add((p, Length));
            }

            /// <summary>A point of road off the line (a fork's other lane), along the road about as far as along.</summary>
            public void AddBeside(Vector3 p, float along)
            {
                var key = Key(p);
                if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<(Vector3, float)>();
                list.Add((p, along));
            }

            public bool Clashes(Vector3 p, float along)
            {
                var (cx, cz) = Key(p);
                for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!cells.TryGetValue((cx + dx, cz + dz), out var list)) continue;
                    foreach (var (q, at) in list)
                    {
                        if (along - at < Neighbours) continue;
                        if (Mathf.Abs(q.y - p.y) >= Headroom) continue;
                        float x = q.x - p.x, z = q.z - p.z;
                        if (x * x + z * z < Clearance * Clearance) return true;
                    }
                }
                return false;
            }

            static (int, int) Key(Vector3 p) => (Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
        }
    }
}

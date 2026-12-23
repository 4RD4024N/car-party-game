using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The minefield's squares along a winding strip: where each one lies, and which hide mines. Plain data in the strip's own space (start at -z), the same on every machine.</summary>
    [Serializable]
    public sealed class MineLane
    {
        public int columns = 6, rows = 100;
        [Tooltip("Side of a square (m).")]
        public float cell = 5f;
        [Tooltip("How far the strip swings to either side (m), and how long one swing is (m).")]
        public float bend = 13f, bendLength = 270f;
        [Tooltip("Where along its swings the strip starts (radians).")]
        public float bendPhase;

        public const int RiskRows = 8; // 40 m at the default square
        // the strip runs straight this far in from either line, and is swinging fully this much further on
        const float StraightEnds = 12f, BendIn = 75f;

        public float HalfWidth => columns * cell * 0.5f;
        public float HalfLength => rows * cell * 0.5f;
        public int Count => columns * rows;
        public int RiskSections => (rows + RiskRows - 1) / RiskRows;

        /// <summary>How far the strip's middle is to the side at <paramref name="z"/>.</summary>
        public float Shift(float z)
        {
            float inside = Mathf.Clamp01((HalfLength - StraightEnds - Mathf.Abs(z)) / BendIn);
            if (inside <= 0f) return 0f;
            float a = z * Mathf.PI * 2f / Mathf.Max(60f, bendLength) + bendPhase;
            return inside * inside * (3f - 2f * inside) * bend * (0.78f * Mathf.Sin(a) + 0.22f * Mathf.Sin(a * 2.3f + 1.7f));
        }

        /// <summary>The way on at <paramref name="z"/>.</summary>
        public Quaternion Facing(float z) => Quaternion.LookRotation(new Vector3(Shift(z + 1f) - Shift(z - 1f), 0f, 2f));

        public Vector3 Middle(int index)
        {
            int c = index % columns, r = index / columns;
            float z = (r + 0.5f) * cell - HalfLength;
            return new Vector3((c + 0.5f) * cell - HalfWidth + Shift(z), 0f, z);
        }

        /// <summary>The square under a point of the strip's space, -1 off it.</summary>
        public int CellAt(Vector3 local)
        {
            int c = Mathf.FloorToInt((local.x - Shift(local.z) + HalfWidth) / cell), r = Mathf.FloorToInt((local.z + HalfLength) / cell);
            return c < 0 || r < 0 || c >= columns || r >= rows ? -1 : r * columns + c;
        }

        /// <summary>Where in its square a mine lies, by the round's seed.</summary>
        public Vector3 MineSpot(int index, int seed)
        {
            uint h = unchecked((uint)index * 747796405u + (uint)seed * 2891336453u + 277803737u);
            h ^= h >> 16; h = unchecked(h * 2246822519u); h ^= h >> 13;
            float x = ((h & 65535u) / 65535f - 0.5f) * cell * 0.7f;
            h ^= h >> 15; h = unchecked(h * 3266489917u); h ^= h >> 16;
            float z = ((h & 65535u) / 65535f - 0.5f) * cell * 0.7f;
            return Middle(index) + new Vector3(x, 0f, z);
        }

        /// <summary>0..1 by the round's seed, a square and a purpose: every machine draws the same.</summary>
        public static float Chance(int index, int seed, uint salt)
        {
            uint h = unchecked((uint)index * 747796405u + (uint)seed * 2891336453u + salt * 277803737u);
            h ^= h >> 16; h = unchecked(h * 2246822519u); h ^= h >> 13;
            h = unchecked(h * 3266489917u); h ^= h >> 16;
            return (h & 0x00ffffffu) / 16777215f;
        }

        /// <summary>1 few mines .. 3 many: every three stretches hold one of each.</summary>
        public static int RiskLevel(int section, int seed)
        {
            if (section == 0) return 1;
            int group = (section - 1) / 3, slot = (section - 1) % 3;
            return 1 + (slot + Mathf.Min(2, Mathf.FloorToInt(Chance(group, seed, 90) * 3f))) % 3;
        }

        /// <summary>Two winding safe ways, mines under a share of the rest (none in the first two rows and the last).</summary>
        public bool[] LayMines(float share, int seed)
        {
            var random = new System.Random(seed);
            var mines = new bool[Count];
            var safe = new bool[Count];
            for (int way = 0; way < 2; way++)
            {
                int c = random.Next(columns);
                for (int r = 0; r < rows; r++)
                {
                    safe[r * columns + c] = true;
                    double roll = random.NextDouble();
                    int next = Mathf.Clamp(c + (roll < 0.25 ? -1 : roll > 0.75 ? 1 : 0), 0, columns - 1);
                    if (next != c) safe[r * columns + next] = true;
                    c = next;
                }
            }
            // an exact quota per stretch, not a roll per square
            for (int section = 0; section < RiskSections; section++)
            {
                int start = section * RiskRows, end = Mathf.Min(rows, start + RiskRows), usable = 0;
                var free = new List<int>();
                for (int r = Mathf.Max(2, start); r < Mathf.Min(end, rows - 1); r++)
                {
                    usable++;
                    for (int c = 0; c < columns; c++)
                        if (!safe[r * columns + c]) free.Add(r * columns + c);
                }
                for (int i = free.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (free[i], free[j]) = (free[j], free[i]);
                }
                int quota = Mathf.Min(free.Count, Mathf.RoundToInt(usable * columns * share * RiskLevel(section, seed) / 3f));
                for (int i = 0; i < quota; i++) mines[free[i]] = true;
            }
            return mines;
        }
    }
}

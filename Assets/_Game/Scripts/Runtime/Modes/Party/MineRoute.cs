using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A bot's next point across a minefield: over the fewest squares nobody has crossed yet, round the mines it knows of, always further along.</summary>
    public sealed class MineRoute
    {
        const float Ahead = 48f, MinedCost = 40f, BlownCost = 0.3f, SideStepCost = 1.2f, EdgeCost = 2f, OffCost = 50f;

        readonly MineField field;
        readonly int[] order;
        readonly float[] along;
        readonly bool[] edge;
        readonly float[] cost;
        readonly int[] from, seen;
        int stamp;

        public MineRoute(MineField field)
        {
            this.field = field;
            int count = field.Count;
            along = new float[count];
            order = new int[count];
            edge = new bool[count];
            cost = new float[count];
            from = new int[count];
            seen = new int[count];
            for (int i = 0; i < count; i++)
            {
                along[i] = field.Along(i);
                order[i] = i;
                edge[i] = field.Beside(i, -1, 0) < 0 || field.Beside(i, 1, 0) < 0;
            }
            Array.Sort((float[])along.Clone(), order);
        }

        /// <param name="state">What everyone knows of a square: 0 untouched, 1 crossed, 2 blown.</param>
        /// <param name="sure">Over squares known to be free.</param>
        /// <param name="straight">Two squares the same way: room for speed.</param>
        public Vector3 Plan(Vector3 position, float untouched, Func<int, byte> state, HashSet<int> mined, out bool sure, out bool straight)
        {
            sure = straight = false;
            int here = field.CellAt(position);
            if (here < 0)
            {
                here = field.Nearest(position);
                if (here < 0 || field.PastFinish(position)) return field.Onward(position);
                var back = field.Middle(here);
                if ((back - position).sqrMagnitude > 16f) return back;
            }
            stamp++;
            (seen[here], cost[here], from[here]) = (stamp, 0f, -1);
            float horizon = along[here] + Ahead, furthest = along[here];
            int first = Array.BinarySearch(order, here, Comparer<int>.Create((a, b) => along[a].CompareTo(along[b])));
            while (first > 0 && along[order[first - 1]] >= along[here]) first--;
            for (int k = first; k < order.Length && along[order[k]] <= horizon; k++)
                if (seen[order[k]] == stamp) Reach(order[k]);

            int end = -1;
            float best = float.MaxValue;
            for (int k = first; k < order.Length && along[order[k]] <= horizon; k++)
            {
                int a = order[k];
                if (a == here || seen[a] != stamp || along[a] < furthest - 5f || cost[a] >= best) continue;
                (best, end) = (cost[a], a);
            }
            if (end < 0) return field.Onward(position);

            int one = end, two = -1;
            while (from[one] != here && from[one] >= 0) (two, one) = (one, from[one]);
            Vector3 middle = field.Middle(one), step = middle - field.Middle(here);
            if (two >= 0) straight = (field.Middle(two) - middle - step).sqrMagnitude < 4f;
            sure = state(one) != 0 && (!straight || state(two) != 0);
            return straight ? field.Middle(two) : middle;

            float Square(int i)
            {
                byte known = state(i);
                float price = known == 2 ? BlownCost : mined.Contains(i) ? MinedCost : known == 0 ? untouched : 0f;
                return edge[i] ? price + EdgeCost : price;
            }

            void Reach(int a)
            {
                for (int up = -1; up <= 1; up++)
                for (int across = -1; across <= 1; across++)
                {
                    int b = field.Beside(a, across, up);
                    if (b < 0 || b == a || along[b] <= along[a] || along[b] > horizon) continue;
                    float total = cost[a] + Square(b);
                    if (up != 0 && across != 0)
                    {
                        // over a corner: the safer of the two squares beside it
                        int p = field.Beside(a, across, 0), q = field.Beside(a, 0, up);
                        total += SideStepCost + Mathf.Min(p < 0 ? OffCost : Square(p), q < 0 ? OffCost : Square(q));
                    }
                    if (seen[b] == stamp && cost[b] <= total) continue;
                    (seen[b], cost[b], from[b]) = (stamp, total, a);
                    furthest = Mathf.Max(furthest, along[b]);
                }
            }
        }
    }
}

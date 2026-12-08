using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>A power-up box's place (local to the generator).</summary>
    public struct PickupSpot
    {
        public Vector3 position;
        public bool reward;    // alone and worth the risk
        public bool airborne;  // hangs where it is (over a crest)
    }

    /// <summary>A boost pad lying on the road (local to the generator).</summary>
    public struct BoostPadSpot
    {
        public Vector3 position, forward, up;
        public float halfLength, halfWidth;
    }

    /// <summary>What the combat race gets from the map beyond gates and grid: boxes, pads and the road's corridor.</summary>
    public class RaceExtras
    {
        public readonly List<PickupSpot> spots = new();
        public readonly List<BoostPadSpot> pads = new();
        /// <summary>Stretches where the planner puts no boxes or pads of its own (m along the lap): squeezes, jumps.</summary>
        public readonly List<(float from, float to)> blocked = new();
        public Vector3[] corridor;
        public float[] corridorHalfWidth;
    }

    /// <summary>A piece that places boxes or pads of its own, or keeps the planner's off its stretch.</summary>
    public interface IPieceRaceData
    {
        void Contribute(CombatPlan plan, PieceSpan span, RaceExtras into);
    }

    /// <summary>
    /// Boxes: the pieces' own first (rows in combat zones, a reward before each squeeze, one over each crest), then rows to
    /// fill any longer gap, clear of the start, squeezes and landings. Pads: the pieces' own, then the exits of a few bends
    /// that open onto a straight. The corridor: the road's middle and half width every couple of samples.
    /// </summary>
    public static class RaceExtrasPlanner
    {
        public const float StartClearance = 90f;
        public const float MaxGap = 250f;
        const float FillSpacing = 180f;
        const float MinSpotGap = 70f;
        // rows closer than this along the lap read as one long run of boxes: the lesser is dropped (2026-12-08)
        public const float MinRowGap = 70f;
        const float PadSpacing = 500f;
        const int MaxBendPads = 4;

        /// <summary>Metres of a stretch that are blocked (no boxes may go there).</summary>
        public static float BlockedWithin(CombatPlan plan, RaceExtras extras, float from, float to)
        {
            float blocked = 0f;
            for (float a = from; a < to; a += 2f)
                if (Blocked(plan, extras, a)) blocked += 2f;
            return blocked;
        }

        public static RaceExtras Plan(CombatPlan plan)
        {
            var extras = new RaceExtras();
            foreach (var span in plan.pieces)
                if (CombatPieces.Get(span.piece) is IPieceRaceData piece) piece.Contribute(plan, span, extras);
            SpreadRows(plan, extras);
            FillRows(plan, extras);
            BendPads(plan, extras);
            Corridor(plan, extras);
            return extras;
        }

        /// <summary>Boxes come in rows of this many across the road, everywhere.</summary>
        public const int RowSize = 3;

        /// <summary>A row of boxes across the road at a distance along the lap; <paramref name="lift"/> &gt; 0 hangs it in the air.</summary>
        public static void AddRow(CombatPlan plan, RaceExtras into, float along, bool reward = false, float lift = 0f) =>
            AddRowAt(into, plan.samples[plan.SampleAt(along)], reward, lift);

        /// <summary>A row of boxes across the road at one of its cross-sections.</summary>
        public static void AddRowAt(RaceExtras into, TrackSample s, bool reward, float lift)
        {
            float left = -s.widthLeft + 1.5f, right = s.widthRight - 1.5f;
            float spacing = Mathf.Min(4.5f, (right - left) / (RowSize - 1));
            float middle = 0.5f * (left + right);
            for (int k = 0; k < RowSize; k++)
            {
                float lateral = middle + (k - 0.5f * (RowSize - 1)) * spacing;
                into.spots.Add(new PickupSpot { position = s.PointAt(lateral) + s.up * lift, reward = reward, airborne = lift > 0f });
            }
        }

        /// <summary>A row of boxes between two offsets across the road (a ramp's lane), hung <paramref name="lift"/> m up.</summary>
        public static void AddRowAcross(CombatPlan plan, RaceExtras into, float along, float from, float to, float lift, bool reward)
        {
            int i = plan.SampleAt(along);
            var s = plan.samples[i];
            for (int k = 0; k < RowSize; k++)
            {
                float lateral = Mathf.Lerp(from, to, (k + 0.5f) / RowSize);
                into.spots.Add(new PickupSpot { position = s.PointAt(lateral) + s.up * lift, reward = reward, airborne = lift > 0f });
            }
        }

        public static void AddPad(CombatPlan plan, RaceExtras into, float along)
        {
            int i = plan.SampleAt(along);
            var s = plan.samples[i];
            float line = plan.analysis?.racingLineOffset != null ? plan.analysis.racingLineOffset[i] : 0f;
            float room = Mathf.Min(s.widthLeft, s.widthRight) - 2.5f;
            into.pads.Add(new BoostPadSpot
            {
                position = s.PointAt(Mathf.Clamp(line, -room, room)) + s.up * 0.03f,
                forward = s.tangent,
                up = s.up,
                halfLength = 3.2f,
                halfWidth = 2.2f,
            });
        }

        static bool Blocked(CombatPlan plan, RaceExtras extras, float along)
        {
            float fromStart = Mathf.Min(Mathf.Repeat(along, plan.length), plan.length - Mathf.Repeat(along, plan.length));
            if (fromStart < StartClearance) return true;
            foreach (var (from, to) in extras.blocked)
                if (Mathf.Repeat(along - from, plan.length) <= to - from) return true;
            return false;
        }

        // the pieces' rows kept apart: of two too close, the one over a jump or a reward stays, then the earlier
        static void SpreadRows(CombatPlan plan, RaceExtras extras)
        {
            var rows = new List<(int start, float along, int rank)>();
            for (int i = 0; i + RowSize <= extras.spots.Count; i += RowSize)
            {
                var spot = extras.spots[i];
                rows.Add((i, Along(plan, spot.position), spot.airborne ? 2 : spot.reward ? 1 : 0));
            }
            if (rows.Count < 2) return;
            var order = new List<int>();
            for (int k = 0; k < rows.Count; k++) order.Add(k);
            order.Sort((x, y) => rows[y].rank != rows[x].rank ? rows[y].rank.CompareTo(rows[x].rank) : rows[x].along.CompareTo(rows[y].along));
            var kept = new List<float>();
            var keep = new bool[rows.Count];
            foreach (int k in order)
            {
                bool near = false;
                foreach (float a in kept)
                    if (Mathf.Abs(Mathf.DeltaAngle(0f, (rows[k].along - a) / plan.length * 360f)) / 360f * plan.length < MinRowGap) near = true;
                if (near) continue;
                keep[k] = true;
                kept.Add(rows[k].along);
            }
            var spots = new List<PickupSpot>();
            for (int k = 0; k < rows.Count; k++)
                if (keep[k]) spots.AddRange(extras.spots.GetRange(rows[k].start, RowSize));
            extras.spots.Clear();
            extras.spots.AddRange(spots);
        }

        static bool FarFromRows(CombatPlan plan, List<float> rows, float along)
        {
            foreach (float a in rows)
                if (Mathf.Abs(Mathf.DeltaAngle(0f, (along - a) / plan.length * 360f)) / 360f * plan.length < MinRowGap) return false;
            return true;
        }

        static void FillRows(CombatPlan plan, RaceExtras extras)
        {
            var added = new List<float>();
            var taken = new List<float>();
            foreach (var spot in extras.spots) taken.Add(Along(plan, spot.position));
            taken.Add(StartClearance - MinSpotGap);
            taken.Add(plan.length - StartClearance + MinSpotGap);
            taken.Sort();
            for (int k = 0; k + 1 < taken.Count; k++)
            {
                float gapFrom = taken[k], gapTo = taken[k + 1];
                if (gapTo - gapFrom <= MaxGap) continue;
                int rows = Mathf.CeilToInt((gapTo - gapFrom) / FillSpacing) - 1;
                float step = (gapTo - gapFrom) / (rows + 1);
                for (int r = 1; r <= rows; r++)
                {
                    float along = gapFrom + r * step;
                    // clear of a stretch boxes may not go on, and of the rows already set down in this gap (two that both
                    // slid off one canyon used to land on its exit together)
                    bool Open(float a) => !Blocked(plan, extras, a) && FarFromRows(plan, added, a);
                    // slide off a blocked stretch, a little at a time, either way, as far as the gap allows
                    float reach = Mathf.Max(r * step, (rows + 1 - r) * step) - MinSpotGap;
                    for (float shift = 0f; shift < reach; shift += 10f)
                    {
                        float later = along + shift, earlier = along - shift;
                        if (later < gapTo - MinSpotGap && Open(later)) { along = later; break; }
                        if (earlier > gapFrom + MinSpotGap && Open(earlier)) { along = earlier; break; }
                    }
                    if (!Open(along)) continue;
                    AddRow(plan, extras, along);
                    added.Add(along);
                }
            }
        }

        static void BendPads(CombatPlan plan, RaceExtras extras)
        {
            var corners = plan.analysis?.corners;
            if (corners == null) return;
            var placed = new List<float>();
            foreach (var pad in extras.pads) placed.Add(Along(plan, pad.position));
            int added = 0;
            foreach (var corner in corners)
            {
                if (added >= MaxBendPads) break;
                float exit = plan.samples[corner.exit].distance + 8f;
                if (Blocked(plan, extras, exit) || Blocked(plan, extras, exit + 40f)) continue;
                if (PieceTools.MaxCurvature(plan, exit, exit + 50f) > 1f / 150f) continue;
                bool near = false;
                foreach (float p in placed)
                    if (Mathf.Abs(Mathf.DeltaAngle(0f, (p - exit) / plan.length * 360f)) / 360f * plan.length < PadSpacing) near = true;
                if (near) continue;
                AddPad(plan, extras, exit);
                placed.Add(exit);
                added++;
            }
        }

        static void Corridor(CombatPlan plan, RaceExtras extras)
        {
            var points = new List<Vector3>();
            var halves = new List<float>();
            for (int i = 0; i < plan.samples.Length; i += 2)
            {
                var s = plan.samples[i];
                float left = s.widthLeft + plan.left[i].shoulder, right = s.widthRight + plan.right[i].shoulder;
                // the middle of the road, so both sides are measured from it
                points.Add(s.PointAt(0.5f * (right - left)));
                halves.Add(0.5f * (left + right));
            }
            extras.corridor = points.ToArray();
            extras.corridorHalfWidth = halves.ToArray();
        }

        /// <summary>Distance along the lap of the sample nearest a point.</summary>
        public static float Along(CombatPlan plan, Vector3 position)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < plan.samples.Length; i++)
            {
                float d = (plan.samples[i].position - position).sqrMagnitude;
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = i;
            }
            return plan.samples[best].distance;
        }
    }
}

using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The road of the red light's <b>Lale Bahçeleri</b>, in the mode's coordinates: (x, z) from its centre, s in metres
    /// along the road (0 the start line, 360 the finish; a straight run-up before it and a run-out after it). An S over a
    /// straight canal (x = 0, 10 m wide): up the west bank, over bridge 1, up the east bank, back over bridge 2, up the
    /// west bank to the mill. Every leg stands well clear of the others, so the nearest point of the road is always the
    /// right one and a position alone says how far along a car is.
    /// </summary>
    public static class RedLightTulipRoute
    {
        public const float Finish = 360f, RunUp = 34f, RunOut = 30f;
        public const float RoadHalf = 11f, BridgeHalf = 2.75f, BridgeReach = 7f, FunnelReach = 16f;
        public const float CanalHalf = 5f;
        const float Radius = 24f, Crossing = 32f;

        /// <summary>The bridges' z (both span the canal along x, their middle at x = 0).</summary>
        public static readonly float[] BridgeZ = { -31f, 42f };
        /// <summary>The bridges' middles along the road.</summary>
        public static readonly float[] BridgeS = new float[2];

        struct Piece
        {
            public bool Arc;
            public Vector2 Start, Centre;
            public float Yaw, Turn, S0, Length;
        }

        static readonly Piece[] Pieces = Make();

        static Vector2 Heading(float yaw) => new(Mathf.Sin(yaw), Mathf.Cos(yaw));
        static Vector2 RightOf(float yaw) => new(Mathf.Cos(yaw), -Mathf.Sin(yaw));

        static Piece[] Make()
        {
            float arc = Mathf.PI * 0.5f * Radius;
            // Line, right, crossing, left, line, left, crossing, right, line: 65 + 25 + 55.2 m of straight road.
            float[] lengths = { RunUp + 65f, arc, Crossing, arc, 25f, arc, Crossing, arc, 0f };
            float[] turns = { 0f, 1f, 0f, -1f, 0f, -1f, 0f, 1f, 0f };
            float sum = -RunUp;
            for (int i = 0; i < 8; i++) sum += lengths[i];
            lengths[8] = Finish + RunOut - sum;

            var pieces = new Piece[9];
            Vector2 at = new(-40f, -120f - RunUp);
            float yaw = 0f, s = -RunUp;
            int bridge = 0;
            for (int i = 0; i < pieces.Length; i++)
            {
                var p = new Piece { Arc = turns[i] != 0f, Start = at, Yaw = yaw, Turn = turns[i], S0 = s, Length = lengths[i] };
                if (p.Arc)
                {
                    p.Centre = at + RightOf(yaw) * (p.Turn * Radius);
                    float end = yaw + p.Turn * Mathf.PI * 0.5f;
                    at = p.Centre - RightOf(end) * (p.Turn * Radius);
                    yaw = end;
                }
                else
                {
                    at += Heading(yaw) * p.Length;
                    if (i == 2 || i == 6) BridgeS[bridge++] = s + Crossing * 0.5f;
                }
                s += p.Length;
                pieces[i] = p;
            }
            return pieces;
        }

        static int PieceAt(float s)
        {
            for (int i = 0; i < Pieces.Length - 1; i++)
                if (s < Pieces[i].S0 + Pieces[i].Length) return i;
            return Pieces.Length - 1;
        }

        static void At(in Piece p, float u, out Vector2 position, out float yaw)
        {
            if (!p.Arc)
            {
                yaw = p.Yaw;
                position = p.Start + Heading(yaw) * u;
                return;
            }
            yaw = p.Yaw + p.Turn * u / Radius;
            position = p.Centre - RightOf(yaw) * (p.Turn * Radius);
        }

        /// <summary>The road's middle at s (beyond its ends, straight on).</summary>
        public static Vector2 Position(float s)
        {
            var p = Pieces[PieceAt(s)];
            At(p, s - p.S0, out Vector2 position, out _);
            return position;
        }

        /// <summary>The road's direction at s, radians clockwise from +z.</summary>
        public static float YawRadians(float s)
        {
            var p = Pieces[PieceAt(s)];
            At(p, s - p.S0, out _, out float yaw);
            return yaw;
        }

        public static float YawDegrees(float s) => YawRadians(s) * Mathf.Rad2Deg;
        public static Vector2 Forward(float s) => Heading(YawRadians(s));
        public static Vector2 Right(float s) => RightOf(YawRadians(s));

        /// <summary>A point of the road: <paramref name="lateral"/> metres to the right of the middle at s.</summary>
        public static Vector2 Point(float s, float lateral) => Position(s) + Right(s) * lateral;

        /// <summary>How far along the road a point is, and how far to the right of its middle.</summary>
        public static void Locate(Vector2 point, out float s, out float lateral)
        {
            float best = float.MaxValue;
            s = 0f;
            lateral = 0f;
            for (int i = 0; i < Pieces.Length; i++)
            {
                var p = Pieces[i];
                float u;
                if (p.Arc)
                {
                    Vector2 v = point - p.Centre;
                    if (v.sqrMagnitude < 1e-4f) continue;
                    float angle = Mathf.Atan2(p.Turn * v.y, -p.Turn * v.x);
                    float delta = Mathf.Repeat(angle - p.Yaw + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;
                    u = Mathf.Clamp(delta * p.Turn * Radius, 0f, p.Length);
                }
                else
                {
                    u = Vector2.Dot(point - p.Start, Heading(p.Yaw));
                    if (i > 0) u = Mathf.Max(u, 0f);
                    if (i < Pieces.Length - 1) u = Mathf.Min(u, p.Length);
                }
                At(p, u, out Vector2 q, out float yaw);
                float d = (point - q).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                s = p.S0 + u;
                lateral = Vector2.Dot(point - q, RightOf(yaw));
            }
        }

        /// <summary>The road's half width at s: 11 m, closing in over 9 m to the single lane of each bridge.</summary>
        public static float HalfWidth(float s)
        {
            float d = FunnelReach;
            foreach (float b in BridgeS) d = Mathf.Min(d, Mathf.Abs(s - b));
            return d <= BridgeReach ? BridgeHalf : Mathf.Lerp(BridgeHalf, RoadHalf, (d - BridgeReach) / (FunnelReach - BridgeReach));
        }

        /// <summary>On a bridge's deck (no road surface or fence of its own there).</summary>
        public static bool OnBridge(float s)
        {
            foreach (float b in BridgeS)
                if (Mathf.Abs(s - b) < BridgeReach) return true;
            return false;
        }

        /// <summary>Metres to the next bend or bridge funnel ahead (0: in one).</summary>
        public static float ToSlowZone(float s)
        {
            float best = float.MaxValue;
            foreach (var p in Pieces)
                if (p.Arc) best = Mathf.Min(best, Ahead(s, p.S0, p.S0 + p.Length));
            foreach (float b in BridgeS)
                best = Mathf.Min(best, Ahead(s, b - FunnelReach, b + FunnelReach));
            return best;
        }

        static float Ahead(float s, float from, float to) => s < from ? from - s : s <= to ? 0f : float.MaxValue;

        /// <summary>
        /// The pieces of the side line of a fence: the s of each joint, closely on a bend's inside... and the side of the
        /// bend it is on: +1 the bend turns right, -1 left, 0 a straight.
        /// </summary>
        public static int PieceCount => Pieces.Length;

        public static void PieceSpan(int index, out float from, out float to, out float turn)
        {
            var p = Pieces[index];
            from = p.S0;
            to = p.S0 + p.Length;
            turn = p.Turn;
        }
    }
}

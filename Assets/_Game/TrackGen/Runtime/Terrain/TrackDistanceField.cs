using System;
using UnityEngine;

namespace CarParty.TrackGen
{
    [Serializable]
    public class TrackTerrainSettings
    {
        public bool enabled = true;

        [Tooltip("Ground beyond the track's outermost barrier on every side (m).")]
        [Range(20f, 600f)] public float margin = 160f;

        [Tooltip("Heightmap samples per side (a power of two plus one).")]
        public HeightmapResolution resolution = HeightmapResolution._513;

        [Header("Shape near the track")]
        [Tooltip("Level ground past the barrier before the land starts to rise or fall (m).")]
        [Range(0f, 20f)] public float platform = 4f;

        [Tooltip("Over this much ground past the platform the land blends from the track's height to the hills (m).")]
        [Range(5f, 200f)] public float blend = 60f;

        [Tooltip("Steepest bank of cut or fill next to the track (rise over run).")]
        [Range(0.1f, 2f)] public float maxSlope = 0.7f;

        [Tooltip("Under the middle of the road the ground sits this far below it, so it never shows through (m). Towards the " +
                 "edges and under the kerbs it rises to a few centimetres below, so no trough shows beside them.")]
        [Range(0.05f, 2f)] public float sinkUnderTrack = 0.3f;

        [Tooltip("The grass beside the road (the verge) and round the barriers is the land itself: one ground from the kerb out " +
                 "to the hills, with its grass growing to the kerb. Off: the road mesh draws the verge as a strip of its own.")]
        public bool terrainVerges = true;

        [Header("Hills")]
        public int seed = 1;
        [Range(0f, 120f)] public float amplitude = 28f;
        [Tooltip("Size of the biggest hills (m).")]
        [Range(50f, 2000f)] public float scale = 420f;
        [Range(1, 8)] public int octaves = 4;
        [Range(0.1f, 0.9f)] public float persistence = 0.48f;
        [Range(1.5f, 3f)] public float lacunarity = 2.1f;

        [Tooltip("Lift the hills (+) or sink them (−) relative to the track's average height (m).")]
        [Range(-60f, 60f)] public float heightOffset = 6f;

        [Tooltip("Rain on the banks beside the track (0: none, 1: heavy): rills and gullies down them, soil fanned out at " +
                 "their feet. The road, its bands and the strip behind the barriers are never touched.")]
        [Range(0f, 1f)] public float erosion = 0.6f;

        [Header("Painting")]
        [Tooltip("Grass, dirt, rock: grass everywhere, dirt by the barriers, rock on steep ground. Empty: placeholders (editor).")]
        public TerrainLayer[] layers = Array.Empty<TerrainLayer>();

        [Tooltip("Ground steeper than this is rock (degrees).")]
        [Range(10f, 70f)] public float rockSlope = 32f;

        [Tooltip("Worn ground this far either side of the barrier line (m): the strip a mower cannot reach.")]
        [Range(0f, 10f)] public float dirtAroundBarrier = 1.2f;

        [Header("Bridges")]
        [Tooltip("Where the road runs this far above the ground it gets a deck and piers (m).")]
        [Range(1f, 10f)] public float bridgeAbove = 2.5f;

        [Range(5f, 40f)] public float pierSpacing = 14f;
    }

    public enum HeightmapResolution
    {
        _129 = 129,
        _257 = 257,
        _513 = 513,
        _1025 = 1025,
    }

    /// <summary>
    /// For every point of a horizontal grid, the nearest stretch of track and where the point lies relative to it: sideways
    /// offset, how far past that side's barrier, and the height of the track's surface there. The land is shaped from it.
    /// <para>
    /// Searching samples per point would be (cells × samples); instead each segment between two samples stamps the cells in
    /// its own reach, projecting each onto the segment, and a cell keeps the best claim. Where two stretches both claim a
    /// cell inside their barriers (one road over another), the lower one wins: the ground belongs to the lower road and the
    /// upper one becomes a bridge.
    /// </para>
    /// </summary>
    public class TrackDistanceField
    {
        public struct Cell
        {
            public int segment;     // the segment's first sample, -1: nothing in reach
            public float t;         // along it, 0..1
            public float lateral;   // sideways from the centre line (m, + right)
            public float beyond;    // past that side's barrier (m, negative inside it)
            public float surfaceY;  // the track's surface height there (at the barrier foot when outside)
            public float pastRoad;  // past that side's road edge (m, negative on the road)
            public BandType band;   // what the track is made of there (None past its last band: the barrier gap and beyond)

            // The nearest claim from another part of the track (further along it than OtherPart), or segment2 -1: where two
            // parts of the track run near each other (the legs of a hairpin), the land between them is a blend of both banks.
            public int segment2;
            public float beyond2, surfaceY2;
        }

        /// <summary>Claims from stretches this far apart along the track are other parts of it (m).</summary>
        public const float OtherPart = 60f;

        public readonly int resolution;
        public readonly Vector2 origin;     // grid point (0,0), local x/z
        public readonly Vector2 size;       // extent covered, local x/z
        public readonly Cell[] cells;        // [z * resolution + x]

        public TrackDistanceField(int resolution, Vector2 origin, Vector2 size)
        {
            this.resolution = resolution;
            this.origin = origin;
            this.size = size;
            cells = new Cell[resolution * resolution];
            for (int i = 0; i < cells.Length; i++) cells[i].segment = cells[i].segment2 = -1;
        }

        public Vector2 PointOf(int x, int z) => origin + new Vector2(size.x * x / (resolution - 1), size.y * z / (resolution - 1));

        public ref Cell At(int x, int z) => ref cells[z * resolution + x];

        /// <summary>The field for a track, stamping every cell up to <paramref name="reach"/> metres past the barriers.</summary>
        public static TrackDistanceField Build(TrackLine line, CrossSection[] sections, int resolution, Vector2 origin, Vector2 size,
            float reach)
        {
            var field = new TrackDistanceField(resolution, origin, size);
            int n = line.Count;
            int segments = line.closed ? n : n - 1;
            float stepX = size.x / (resolution - 1), stepZ = size.y / (resolution - 1);
            var samples = line.samples;

            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % n;
                var a = samples[i];
                var b = samples[j];
                var sa = sections[i];
                var sb = sections[j];
                Vector2 p0 = new(a.position.x, a.position.z), p1 = new(b.position.x, b.position.z);
                Vector2 d = p1 - p0;
                float len2 = Mathf.Max(1e-6f, d.sqrMagnitude);

                float extent = Mathf.Max(Outer(a, sa, false), Outer(a, sa, true), Outer(b, sb, false), Outer(b, sb, true)) + reach;
                Vector2 min = Vector2.Min(p0, p1) - Vector2.one * extent, max = Vector2.Max(p0, p1) + Vector2.one * extent;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((min.x - origin.x) / stepX));
                int x1 = Mathf.Min(resolution - 1, Mathf.CeilToInt((max.x - origin.x) / stepX));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((min.y - origin.y) / stepZ));
                int z1 = Mathf.Min(resolution - 1, Mathf.CeilToInt((max.y - origin.y) / stepZ));

                // Horizontal right at either end, and how much the banked surface rises per horizontal metre to the right.
                Horizontal(a.right, out var ra, out float slopeA);
                Horizontal(b.right, out var rb, out float slopeB);

                // The box around a segment is mostly ground beside its neighbours: a cheap check of how far along the segment
                // a cell projects throws those out before any real work (the end allowance below, at the widest).
                float segmentLength = Mathf.Sqrt(len2);
                float endSlack = (0.6f * segmentLength + 0.06f * extent + 0.5f) / segmentLength;

                // How far along the segment a cell projects is linear in x along a row: s = sx·x + s0(z). So each row's
                // cells beside the segment are one x interval, found by a division, and only those are visited.
                float sMin = -endSlack, sMax = 1f + endSlack;
                float sx = d.x * stepX / len2;
                for (int z = z0; z <= z1; z++)
                {
                    float rowZ = origin.y + z * stepZ;
                    float s0 = ((origin.x - p0.x) * d.x + (rowZ - p0.y) * d.y) / len2;
                    int xa = x0, xb = x1;
                    if (Mathf.Abs(sx) < 1e-9f)
                    {
                        if (s0 < sMin || s0 > sMax) continue;
                    }
                    else
                    {
                        float ea = (sMin - s0) / sx, eb = (sMax - s0) / sx;
                        if (ea > eb) (ea, eb) = (eb, ea);
                        xa = Mathf.Max(x0, Mathf.FloorToInt(ea));
                        xb = Mathf.Min(x1, Mathf.CeilToInt(eb));
                    }
                    for (int x = xa; x <= xb; x++)
                    {
                        Vector2 q = new(origin.x + x * stepX, rowZ);
                        float raw = Vector2.Dot(q - p0, d) / len2;
                        if (raw < sMin || raw > sMax) continue;
                        float t = Mathf.Clamp01(raw);
                        Vector2 c = p0 + d * t;
                        Vector2 right = Vector2.Lerp(ra, rb, t).normalized;
                        float lateral = Vector2.Dot(q - c, right);
                        // A point off the segment's end belongs to the neighbouring segment, unless it is in the wedge between
                        // the two on the outside of a bend, which widens with distance from the road (samples turn ≤ a few
                        // degrees apart: tan 3° ≈ 0.05).
                        float alongOff = (q - c - right * lateral).magnitude;
                        if (alongOff > 0.6f * Mathf.Sqrt(len2) + 0.06f * Mathf.Abs(lateral) + 0.5f) continue;
    
                        bool onRight = lateral >= 0f;
                        float barrier = Mathf.Lerp(Outer(a, sa, onRight), Outer(b, sb, onRight), t);
                        float beyond = Mathf.Abs(lateral) - barrier;
                        if (beyond > reach) continue;
    
                        float y = Mathf.Lerp(a.position.y, b.position.y, t);
                        float slope = Mathf.Lerp(slopeA, slopeB, t);
                        float onSurface = Mathf.Clamp(lateral, -barrier, barrier); // outside: the barrier foot
                        float surfaceY = y + slope * onSurface;
                        float road = onRight ? Mathf.Lerp(a.widthRight, b.widthRight, t) : Mathf.Lerp(a.widthLeft, b.widthLeft, t);
                        float pastRoad = Mathf.Abs(lateral) - road;
                        var band = BandOf(pastRoad, t < 0.5f ? sa.Side(onRight) : sb.Side(onRight));
    
                        ref var cell = ref field.At(x, z);
                        if (cell.segment >= 0 && !Better(beyond, surfaceY, cell.beyond, cell.surfaceY))
                        {
                            // Not the nearest, but maybe the nearest of another part of the track.
                            if (line.Separation(i, cell.segment) > OtherPart && (cell.segment2 < 0 || beyond < cell.beyond2))
                            {
                                cell.segment2 = i;
                                cell.beyond2 = beyond;
                                cell.surfaceY2 = surfaceY;
                            }
                            continue;
                        }
                        if (cell.segment >= 0)
                        {
                            // The old nearest is now the runner-up if it belongs to another part; a claim of the new nearest's
                            // own part as runner-up would no longer be another part.
                            if (line.Separation(i, cell.segment) > OtherPart)
                            {
                                if (cell.segment2 < 0 || cell.beyond < cell.beyond2 || line.Separation(i, cell.segment2) <= OtherPart)
                                {
                                    cell.segment2 = cell.segment;
                                    cell.beyond2 = cell.beyond;
                                    cell.surfaceY2 = cell.surfaceY;
                                }
                            }
                            else if (cell.segment2 >= 0 && line.Separation(i, cell.segment2) <= OtherPart)
                                cell.segment2 = -1;
                        }
                        cell.segment = i;
                        cell.t = t;
                        cell.lateral = lateral;
                        cell.beyond = beyond;
                        cell.surfaceY = surfaceY;
                        cell.pastRoad = pastRoad;
                        cell.band = band;
                    }
                }
            }
            return field;
        }

        /// <summary>The band at <paramref name="pastRoad"/> metres past the road's edge (negative: on the road).</summary>
        public static BandType BandOf(float pastRoad, SideBands side)
        {
            if (pastRoad <= 0f) return pastRoad > -side.line ? BandType.EdgeLine : BandType.Asphalt;
            if (pastRoad <= side.kerb) return BandType.Kerb;
            if (pastRoad <= side.kerb + side.grass) return BandType.Grass;
            if (pastRoad <= side.Beyond && side.outerType != BandType.None) return side.outerType;
            return BandType.None;
        }

        /// <summary>From the centre line to the barrier on one side (m).</summary>
        public static float Outer(TrackSample s, CrossSection section, bool right)
        {
            var side = section.Side(right);
            return (right ? s.widthRight : s.widthLeft) + side.Beyond + side.barrierGap;
        }

        // Both inside their barriers: the lower road keeps the ground. Otherwise: the one the point is nearer to (less beyond).
        static bool Better(float beyond, float y, float oldBeyond, float oldY)
        {
            if (beyond <= 0f && oldBeyond <= 0f) return y < oldY - 0.01f || (Mathf.Abs(y - oldY) <= 0.01f && beyond < oldBeyond);
            return beyond < oldBeyond;
        }

        static void Horizontal(Vector3 right, out Vector2 direction, out float rise)
        {
            var flat = new Vector2(right.x, right.z);
            float run = flat.magnitude;
            direction = run > 1e-5f ? flat / run : Vector2.right;
            rise = run > 1e-5f ? right.y / run : 0f;
        }
    }
}

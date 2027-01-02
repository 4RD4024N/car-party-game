using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>A flat local-space rectangle carved into the terrain (for a paddock, pit lane, or drift pad) kept clear of hills, grass, trees and trackside props.</summary>
    [Serializable]
    public struct TerrainFlatZone
    {
        public Vector2 center;
        public Vector2 size;
        public float height;
        [Min(0.5f)] public float blend;
        [Min(0f)] public float sink;
        [Tooltip("Turned about the vertical (degrees, clockwise seen from above): size.y then runs along this heading.")]
        public float yaw;

        public float DistanceTo(Vector2 p)
        {
            Vector2 half = size * 0.5f;
            Vector2 d = p - center;
            if (yaw != 0f)
            {
                // into the zone's own axes: x across, y along its heading
                float a = yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                d = new Vector2(d.x * c - d.y * s, d.x * s + d.y * c);
            }
            float dx = Mathf.Max(0f, Mathf.Abs(d.x) - half.x);
            float dz = Mathf.Max(0f, Mathf.Abs(d.y) - half.y);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }

    [Serializable]
    public class TrackTerrainSettings
    {
        public bool enabled = true;

        [Tooltip("Flat rectangular pads carved into the terrain and kept clear of trees, grass and trackside props (e.g. pit paddock, drift area).")]
        public List<TerrainFlatZone> flatZones = new();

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

        [Header("Coast")]
        [Tooltip("The land falls away by this much towards one side (m): the sea there, land everywhere else. 0: no coast.")]
        [Range(0f, 60f)] public float coastDrop;
        [Tooltip("The side the sea is on, as a heading (degrees, 0 = +z, 90 = +x).")]
        [Range(0f, 360f)] public float coastHeading = 200f;
        [Tooltip("Where the fall starts, from the land's middle towards the coast (-1..1 of half the land).")]
        [Range(-1f, 1f)] public float coastStart = 0.15f;
        [Tooltip("Over how much of half the land it falls (0..1).")]
        [Range(0.05f, 1f)] public float coastWidth = 0.35f;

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

        /// <summary>Reshapes the land near the road after the usual banks are made (null: none). Set in code by other generators, never saved.</summary>
        [NonSerialized] public ITerrainShaper shaper;

        /// <summary>A copy with these pads as well as its own (the definition's list is left alone).</summary>
        public TrackTerrainSettings WithFlatZones(IEnumerable<TerrainFlatZone> more)
        {
            var copy = (TrackTerrainSettings)MemberwiseClone();
            copy.flatZones = new List<TerrainFlatZone>(flatZones ?? new List<TerrainFlatZone>());
            copy.flatZones.AddRange(more);
            return copy;
        }
    }

    /// <summary>Last say over the land's heights near the road: runs after the banks, smoothing, rain and flat zones.</summary>
    public interface ITerrainShaper
    {
        void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hills);
        /// <summary>The level pads (the pit's among them) are laid once more on what it shaped.</summary>
        bool KeepsPads => false;
    }

    public enum HeightmapResolution
    {
        _129 = 129,
        _257 = 257,
        _513 = 513,
        _1025 = 1025,
    }

    /// <summary>
    /// Per grid cell: the nearest stretch of track, sideways offset, distance past the barrier and surface height.
    /// Each segment stamps the cells in its reach instead of every cell searching all samples.
    /// Where two roads claim a cell inside their barriers the lower wins and the upper becomes a bridge.
    /// </summary>
    public class TrackDistanceField
    {
        public struct Cell
        {
            public int segment;
            public float t;
            public float lateral;   // m, + right
            public float beyond;    // past the barrier, m, negative inside
            public float surfaceY;
            public float pastRoad;  // past the road edge, m, negative on the road
            public BandType band;

            // runner-up claim from another part of the track (hairpin legs), -1 if none; their banks blend
            public int segment2;
            public float beyond2, surfaceY2;
        }

        // claims this far apart along the track count as other parts, m
        public const float OtherPart = 60f;

        public readonly int resolution;
        public readonly Vector2 origin;
        public readonly Vector2 size;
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

        public static TrackDistanceField Build(TrackLine line, CrossSection[] sections, int resolution, Vector2 origin, Vector2 size,
            float reach)
        {
            var field = new TrackDistanceField(resolution, origin, size);
            int n = line.Count;
            int segments = line.closed ? n : n - 1;
            float stepX = size.x / (resolution - 1), stepZ = size.y / (resolution - 1);
            var samples = line.samples;

            // a stretch of rows per core, each stamped by every segment in the lap's order: the same claims win as in one pass
            Rows.Bands(resolution, (zFrom, zTo) =>
            {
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
                    int z0 = Mathf.Max(zFrom, Mathf.FloorToInt((min.y - origin.y) / stepZ));
                    int z1 = Mathf.Min(zTo - 1, Mathf.CeilToInt((max.y - origin.y) / stepZ));
                    if (z0 > z1) continue;

                    Horizontal(a.right, out var ra, out float slopeA);
                    Horizontal(b.right, out var rb, out float slopeB);

                    float segmentLength = Mathf.Sqrt(len2);
                    float endSlack = (0.6f * segmentLength + 0.06f * extent + 0.5f) / segmentLength;

                    // projection is linear in x along a row (s = sx·x + s0(z)), so each row's cells are one interval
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
                            // off the end is the neighbour's, except in the outer-bend wedge (tan 3° ≈ 0.05)
                            float alongOff = (q - c - right * lateral).magnitude;
                            if (alongOff > 0.6f * Mathf.Sqrt(len2) + 0.06f * Mathf.Abs(lateral) + 0.5f) continue;

                            bool onRight = lateral >= 0f;
                            float barrier = Mathf.Lerp(Outer(a, sa, onRight), Outer(b, sb, onRight), t);
                            float beyond = Mathf.Abs(lateral) - barrier;
                            if (beyond > reach) continue;

                            // along the segment's line even just off its ends (a cell claimed a little before or after it):
                            // clamped, a steep road's land became a staircase of the samples' heights, a lip at every step
                            float y = Mathf.LerpUnclamped(a.position.y, b.position.y, raw);
                            float slope = Mathf.Lerp(slopeA, slopeB, t);
                            float onSurface = Mathf.Clamp(lateral, -barrier, barrier);
                            float surfaceY = y + slope * onSurface;
                            float road = onRight ? Mathf.Lerp(a.widthRight, b.widthRight, t) : Mathf.Lerp(a.widthLeft, b.widthLeft, t);
                            float pastRoad = Mathf.Abs(lateral) - road;
                            var band = BandOf(pastRoad, t < 0.5f ? sa.Side(onRight) : sb.Side(onRight));

                            ref var cell = ref field.At(x, z);
                            if (cell.segment >= 0 && !Better(beyond, surfaceY, cell.beyond, cell.surfaceY))
                            {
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
                                // old nearest becomes runner-up only if it is another part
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
            });
            return field;
        }

        public static BandType BandOf(float pastRoad, SideBands side)
        {
            if (pastRoad <= 0f) return pastRoad > -side.line ? BandType.EdgeLine : BandType.Asphalt;
            if (pastRoad <= side.kerb) return BandType.Kerb;
            if (pastRoad <= side.kerb + side.grass) return BandType.Grass;
            if (pastRoad <= side.Beyond && side.outerType != BandType.None) return side.outerType;
            return BandType.None;
        }

        public static float Outer(TrackSample s, CrossSection section, bool right)
        {
            var side = section.Side(right);
            return (right ? s.widthRight : s.widthLeft) + side.Beyond + side.barrierGap;
        }

        // inside both barriers the lower road wins, otherwise the nearer (less beyond)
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

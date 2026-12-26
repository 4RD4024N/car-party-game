using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Decides what lies either side of the road at every sample: edge line and grass everywhere, kerbs at corners,
    /// run-off (gravel or asphalt) sized by entry speed. Widths are blended and kept inside the bend radius.
    /// </summary>
    public static class BandAssigner
    {
        const float MinOuter = 1.2f;

        public static CrossSection[] Assign(TrackLine line, TrackAnalysis analysis, TrackBandSettings settings)
        {
            int n = line.Count;
            var sections = new CrossSection[n];
            if (n == 0) return sections;

            // per side: 0 left, 1 right
            var kerb = new[] { new float[n], new float[n] };
            var outer = new[] { new float[n], new float[n] };
            // asphalt run-off comes from the deepest corner there and is never blended, so kinds switch cleanly
            var outerAsphalt = new[] { new bool[n], new bool[n] };
            if (settings.pavedApron > 0f)
                for (int s = 0; s < 2; s++)
                for (int i = 0; i < n; i++)
                {
                    outer[s][i] = settings.pavedApron;
                    outerAsphalt[s][i] = true;
                }

            if (analysis?.corners != null)
            {
                foreach (var corner in analysis.corners)
                {
                    int inside = corner.direction > 0 ? 1 : 0;
                    int outside = 1 - inside;

                    if (corner.turnDegrees >= settings.kerbMinTurn && settings.kerbWidth > 0f)
                    {
                        float half = Mathf.Max(10f, corner.length * settings.insideKerbSpan);
                        Stamp(line, kerb[inside], corner.apex, half, half, settings.kerbWidth, 0f);
                        float toExit = line.Forward(corner.apex, corner.exit);
                        Stamp(line, kerb[outside], corner.apex, 5f, toExit + settings.exitKerbExtra, settings.kerbWidth, 0f);
                    }

                    // a car leaves the road at about its entry speed
                    float entrySpeed = analysis.speed != null ? analysis.speed[corner.entry] : corner.apexSpeed;
                    float depth = Mathf.Clamp(settings.runoffPerSpeedSquared * entrySpeed * entrySpeed, settings.runoffMin,
                        settings.runoffMax);
                    // cars go off on the outside from about halfway into the corner to past its exit
                    float before = 0.5f * line.Forward(corner.entry, corner.apex) + settings.runoffLead;
                    float after = line.Forward(corner.apex, corner.exit) + settings.runoffTrail;
                    bool asphalt = corner.apexSpeed > settings.asphaltRunoffAboveSpeed;
                    Stamp(line, outer[outside], corner.apex, before, after, depth, settings.blendLength, outerAsphalt[outside], asphalt);
                }
            }

            var stamped = new[] { System.Array.ConvertAll(outer[0], w => w > 0f), System.Array.ConvertAll(outer[1], w => w > 0f) };

            // kerbs blend over a few metres, the rest over blendLength
            for (int s = 0; s < 2; s++)
            {
                kerb[s] = line.Smooth(kerb[s], Mathf.Min(4f, settings.blendLength));
                outer[s] = line.Smooth(outer[s], settings.blendLength);
                ExtendKind(line, outer[s], stamped[s], outerAsphalt[s]);
            }

            var smoothCurvature = analysis?.smoothedCurvature;
            for (int i = 0; i < n; i++)
            {
                var sample = line.samples[i];
                float k = smoothCurvature != null ? smoothCurvature[i] : sample.curvature;
                for (int s = 0; s < 2; s++)
                {
                    var side = new SideBands
                    {
                        line = Mathf.Min(settings.edgeLineWidth, (s == 0 ? sample.widthLeft : sample.widthRight) * 0.5f),
                        kerb = kerb[s][i] < 0.05f ? 0f : kerb[s][i],
                        grass = settings.grassWidth,
                        outer = outer[s][i] < 0.25f ? 0f : outer[s][i],
                        barrierGap = settings.barrierGap,
                    };
                    side.outerType = side.outer <= 0f ? BandType.None
                        : outerAsphalt[s][i] ? BandType.Runoff : BandType.Gravel;

                    // a run-off narrower than this is a long needle beside the verge: the verge takes its room, the barrier stays put
                    if (settings.pavedApron <= 0f && side.outer > 0f && side.outer < MinOuter)
                    {
                        side.grass += side.outer;
                        side.outer = 0f;
                        side.outerType = BandType.None;
                    }

                    // inside of a bend: keep everything within a share of the radius
                    bool isInside = (s == 1 && k > 0f) || (s == 0 && k < 0f);
                    if (isInside && Mathf.Abs(k) > 1e-5f)
                    {
                        float road = s == 0 ? sample.widthLeft : sample.widthRight;
                        float room = Mathf.Max(0f, settings.insideRadiusShare / Mathf.Abs(k) - road - side.barrierGap);
                        ShrinkInto(ref side, room);
                    }

                    if (s == 0) sections[i].left = side;
                    else sections[i].right = side;
                }
            }

            ResolveNeighbours(line, sections);
            return sections;
        }

        /// <summary>Smoothing carries a run-off's end past where it was stamped: that tail is of the same kind as the run-off it belongs to.</summary>
        static void ExtendKind(TrackLine line, float[] width, bool[] stamped, bool[] asphalt)
        {
            int n = line.Count;
            for (int i = 0; i < n; i++)
            {
                if (stamped[i] || width[i] <= 0f) continue;
                for (int k = 1; k < n; k++)
                {
                    int ahead = line.closed ? line.Wrap(i + k) : Mathf.Min(i + k, n - 1), behind = line.closed ? line.Wrap(i - k) : Mathf.Max(i - k, 0);
                    int from = stamped[ahead] ? ahead : stamped[behind] ? behind : -1;
                    if (from < 0) continue;
                    asphalt[i] = asphalt[from];
                    break;
                }
            }
        }

        /// <summary>
        /// Where bands would reach another stretch of road (hairpin legs), both give way so the barrier stands halfway between.
        /// Stretches more than 10 m apart in height (a bridge) are left alone.
        /// </summary>
        static void ResolveNeighbours(TrackLine line, CrossSection[] sections)
        {
            int n = line.Count;
            var samples = line.samples;
            const float Cell = 12f, Step = 1f, LevelGap = 10f;
            var grid = new Dictionary<Vector2Int, List<int>>();
            float maxRoad = 0f;
            for (int i = 0; i < n; i++)
            {
                var key = new Vector2Int(Mathf.FloorToInt(samples[i].position.x / Cell), Mathf.FloorToInt(samples[i].position.z / Cell));
                if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<int>();
                list.Add(i);
                maxRoad = Mathf.Max(maxRoad, Mathf.Max(samples[i].widthLeft, samples[i].widthRight));
            }

            for (int i = 0; i < n; i++)
            {
                var s = samples[i];
                for (int side = 0; side < 2; side++)
                {
                    bool right = side == 1;
                    var bands = right ? sections[i].right : sections[i].left;
                    float road = right ? s.widthRight : s.widthLeft;
                    float reach = road + bands.Beyond + bands.barrierGap;
                    for (float x = road + Step; x <= reach + Step * 0.5f; x += Step)
                    {
                        Vector3 p = s.PointAt(right ? x : -x);
                        if (!OnOtherRoad(line, grid, Cell, maxRoad, i, p, LevelGap)) continue;
                        // this side gets half the gap, less its barrier gap and the barrier's thickness (they stand back to back)
                        const float BarrierBody = 1.3f; // two rows of tyres
                        float gap = x - road;
                        float room = Mathf.Max(0f, gap * 0.5f - bands.barrierGap - BarrierBody);
                        ShrinkInto(ref bands, room);
                        if (right) sections[i].right = bands;
                        else sections[i].left = bands;
                        break;
                    }
                }
            }
        }

        static bool OnOtherRoad(TrackLine line, Dictionary<Vector2Int, List<int>> grid, float cell, float maxRoad, int self,
            Vector3 p, float levelGap)
        {
            var c = new Vector2Int(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.z / cell));
            int span = Mathf.CeilToInt(maxRoad / cell) + 1;
            for (int dx = -span; dx <= span; dx++)
            for (int dz = -span; dz <= span; dz++)
            {
                if (!grid.TryGetValue(new Vector2Int(c.x + dx, c.y + dz), out var list)) continue;
                foreach (int j in list)
                {
                    var o = line.samples[j];
                    Vector3 d = p - o.position;
                    if (Mathf.Abs(d.y) > levelGap) continue;
                    float reachOther = Mathf.Max(o.widthLeft, o.widthRight);
                    if (line.Separation(self, j) < 3f * (reachOther + 20f)) continue;
                    float along = Vector3.Dot(d, o.tangent);
                    if (Mathf.Abs(along) > 3f) continue;
                    float lateral = Vector3.Dot(d, o.right);
                    if (lateral >= -o.widthLeft && lateral <= o.widthRight) return true;
                }
            }
            return false;
        }

        /// <summary>Shrinks outer band first, then grass, then kerb, until everything fits in <paramref name="room"/>.</summary>
        static void ShrinkInto(ref SideBands side, float room)
        {
            float excess = side.Beyond - room;
            if (excess <= 0f) return;
            float cut = Mathf.Min(side.outer, excess);
            side.outer -= cut;
            excess -= cut;
            if (side.outer <= 0f) side.outerType = BandType.None;
            cut = Mathf.Min(side.grass, excess);
            side.grass -= cut;
            excess -= cut;
            side.kerb = Mathf.Max(0f, side.kerb - excess);
        }

        /// <summary>
        /// Writes <paramref name="value"/> from <paramref name="before"/> m behind to <paramref name="after"/> m ahead of
        /// sample <paramref name="centre"/>, tapering over <paramref name="taper"/> m. Keeps the larger; where the new one wins,
        /// <paramref name="owner"/> takes <paramref name="ownerValue"/>.
        /// </summary>
        static void Stamp(TrackLine line, float[] target, int centre, float before, float after, float value, float taper,
            bool[] owner = null, bool ownerValue = false)
        {
            int n = line.Count;
            Put(centre, 0f);
            float d = 0f;
            for (int k = 1; k < n; k++)
            {
                int i = centre + k;
                if (!line.closed && i >= n) break;
                d += line.Gap(line.Wrap(i - 1));
                if (d > after + taper || (line.closed && k > n / 2)) break;
                Put(line.Wrap(i), d - after);
            }
            d = 0f;
            for (int k = 1; k < n; k++)
            {
                int i = centre - k;
                if (!line.closed && i < 0) break;
                d += line.Gap(line.Wrap(i));
                if (d > before + taper || (line.closed && k >= n - n / 2)) break;
                Put(line.Wrap(i), d - before);
            }

            // past: metres beyond the span's end (<= 0 inside)
            void Put(int i, float past)
            {
                float w = past <= 0f ? 1f : taper > 0f ? 1f - Mathf.SmoothStep(0f, 1f, past / taper) : 0f;
                float v = value * w;
                if (v <= target[i]) return;
                target[i] = v;
                if (owner != null) owner[i] = ownerValue;
            }
        }
    }
}

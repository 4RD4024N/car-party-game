using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>The pit lane beside the start straight: where it runs, how wide, where the wall opens.</summary>
    public class PitPlan
    {
        public bool right;
        /// <summary>Samples from the entry to the exit, in driving order.</summary>
        public int[] samples;
        /// <summary>Per sample: the lane's near and far edge, sideways from the centre line (m, outward).</summary>
        public float[] inner, outer;
        /// <summary>Per sample: 0 where the lane leaves or joins the track, 1 along its full-width middle.</summary>
        public float[] blend;
        /// <summary>Along the pit from its entry (m).</summary>
        public float[] along;
        public float length;
        /// <summary>The fast lane's line, past the wall and the engineers' apron (m, outward).</summary>
        public float lineOffset;
        /// <summary>The garages' fronts (m, outward).</summary>
        public float frontOffset;
        /// <summary>The lane's side of the pit wall (m, outward).</summary>
        public float wallOffset;
        public float lineWidth = 0.3f;
        /// <summary>Last sample of the entry merge, first of the exit merge.</summary>
        public int entryEnd, exitStart;
        /// <summary>Per sample: the track's barrier line on the pit's side (m, outward).</summary>
        public float[] barrierLine;
        /// <summary>The lane's own outer wall runs from wallFrom to middleFrom and from middleTo to wallTo (where it crosses the barrier line).</summary>
        public int wallFrom, wallTo;
        /// <summary>The full-width stretch: <see cref="samples"/>[middleFrom..middleTo].</summary>
        public int middleFrom, middleTo;
        public bool level;
        public float height;
        public BarrierGap entryGap, exitGap;
        /// <summary>Flattened ground under it all, in pieces along the pit so it follows a straight that climbs.</summary>
        public List<TerrainFlatZone> zones = new();

        public IEnumerable<BarrierGap> Gaps
        {
            get
            {
                yield return entryGap;
                yield return exitGap;
            }
        }

        /// <summary>A point beside sample <paramref name="k"/> of the pit, <paramref name="offset"/> m out on its side, level.</summary>
        public Vector3 Point(TrackLine line, int k, float offset)
        {
            var s = line.samples[samples[k]];
            return s.position + Outward(s) * offset;
        }

        public Vector3 Outward(in TrackSample s) => Vector3.ProjectOnPlane(right ? s.right : -s.right, Vector3.up).normalized;

        /// <summary>The pit's own forward at sample <paramref name="k"/>, level.</summary>
        public Vector3 Forward(TrackLine line, int k) => Vector3.ProjectOnPlane(line.samples[samples[k]].tangent, Vector3.up).normalized;
    }

    public struct MastPlacement
    {
        public Pose pose;      // foot; forward faces the road
        public float toRoad;   // horizontal distance from the foot to the road's centre line (m)
        public int sample;
        public bool lit;       // carries one of the real lights
    }

    public struct VenueThing
    {
        public Pose pose;
        public int index;      // which of the prefabs
        public int ring;       // city: 0 low, 1 mid, 2 high
    }

    /// <summary>Where a venue's pit lane, floodlights, skyline and moored yachts go; plain data, deterministic.</summary>
    public static class VenuePlanner
    {
        const float StraightCurvature = 1f / 400f;
        const float ConcreteBody = 0.6f;
        // the barrier gives way this much before the lane's edge reaches its line (m)
        const float CrossMargin = 1.5f;

        /// <param name="minMiddle">The full-width stretch must be at least this long (m): room for the garages.</param>
        public static PitPlan PlanPit(TrackLine line, CrossSection[] sections, TrackPitSettings pit, float minMiddle, List<TrackIssue> issues)
        {
            if (pit == null || !pit.enabled || !line.closed || sections == null || line.Count < 8) return null;
            var all = line.samples;
            int n = line.Count;

            bool right = pit.side switch
            {
                PitSide.Left => false,
                PitSide.Right => true,
                _ => (TotalTurn(line) > 0f) == (pit.side == PitSide.Inside), // turning right overall: the inside is on the right
            };

            // round the chosen point, up to half the pit's length each way, stopping before bends too tight to follow
            float maxCurvature = 1f / Mathf.Max(1f, pit.minRadius);
            int centre = TracksidePlanner.SampleAtDistance(line, Mathf.Repeat(pit.at, line.length));
            float half = pit.length * 0.5f;
            var back = new List<int>();
            var ahead = new List<int>();
            float d = 0f;
            for (int i = centre; back.Count < n / 3;)
            {
                int prev = line.Wrap(i - 1);
                if (Mathf.Abs(all[prev].curvature) > maxCurvature) break;
                d += line.Gap(prev);
                if (d > half) break;
                back.Add(prev);
                i = prev;
            }
            d = 0f;
            for (int i = centre; ahead.Count < n / 3;)
            {
                int next = line.Wrap(i + 1);
                if (Mathf.Abs(all[next].curvature) > maxCurvature) break;
                d += line.Gap(i);
                if (d > half) break;
                ahead.Add(next);
                i = next;
            }
            back.Reverse();
            var order = new List<int>(back) { centre };
            order.AddRange(ahead);

            int count = order.Count;
            var along = new float[count];
            for (int k = 1; k < count; k++) along[k] = along[k - 1] + line.Gap(order[k - 1]);
            float length = along[count - 1];
            // a short stretch squeezes the nose and the merge alike to leave the garages their room
            float merge = pit.merge, nose = pit.nose;
            float room = (length - Mathf.Max(minMiddle, length * 0.45f)) * 0.5f;
            if (merge + nose > room && room > 0f)
            {
                float scale = room / (merge + nose);
                merge *= scale;
                nose *= scale;
            }
            if (length - 2f * (merge + nose) < minMiddle - 0.5f || merge < 15f)
            {
                issues?.Add(new TrackIssue(TrackIssueSeverity.Warning, order[0], order[count - 1],
                    $"No pit lane: only {length:0} m of track gentle enough for it there, it needs {2f * (pit.merge + pit.nose) + minMiddle:0} m."));
                return null;
            }

            var plan = new PitPlan { right = right, samples = order.ToArray(), along = along, length = length, lineWidth = pit.lineWidth };
            var roadEdge = new float[count];
            var barrierLine = new float[count];
            float wall = 0f;
            for (int k = 0; k < count; k++)
            {
                var s = all[order[k]];
                var side = sections[order[k]].Side(right);
                roadEdge[k] = right ? s.widthRight : s.widthLeft;
                barrierLine[k] = roadEdge[k] + side.Beyond + side.barrierGap;
                wall = Mathf.Max(wall, barrierLine[k] + ConcreteBody);
            }
            plan.lineOffset = wall + pit.wallApron;
            float fullOuter = plan.lineOffset + pit.laneWidth;
            plan.frontOffset = fullOuter;
            plan.wallOffset = wall;

            plan.inner = new float[count];
            plan.outer = new float[count];
            plan.blend = new float[count];
            plan.middleFrom = -1;
            int entryEnd = 0, exitStart = count - 1;
            for (int k = 0; k < count; k++)
            {
                // first the nose: the lane grows out of the road's edge from nothing, a long thin point beside it; then the merge,
                // a cubic (Hermite) spline sideways that leaves the road edge parallel and arrives behind the wall parallel
                float end = Mathf.Min(along[k], length - along[k]);
                float grow = Mathf.SmoothStep(0f, 1f, end / Mathf.Max(1f, nose));
                float w = Mathf.SmoothStep(0f, 1f, (end - nose) / merge);
                plan.blend[k] = w;
                plan.inner[k] = Mathf.Lerp(roadEdge[k], wall, w);
                plan.outer[k] = Mathf.Lerp(roadEdge[k] + pit.mouthWidth * grow, fullOuter, w);
                if (w >= 0.999f)
                {
                    if (plan.middleFrom < 0) plan.middleFrom = k;
                    plan.middleTo = k;
                }
                // the wall stands where the lane has swung out behind it
                if (w < 0.95f && along[k] < length * 0.5f) entryEnd = k;
                if (w < 0.95f && along[k] > length * 0.5f && exitStart == count - 1) exitStart = k;
            }
            if (plan.middleFrom < 0)
            {
                plan.middleFrom = count / 2;
                plan.middleTo = count / 2;
            }
            // the track's barrier opens only where the lane crosses its line; before and after that it stands, and the lane's own
            // wall carries on from where it ends, so nothing is left open
            int crossIn = 0, crossOut = count - 1;
            while (crossIn < entryEnd && plan.outer[crossIn] < barrierLine[crossIn] - CrossMargin) crossIn++;
            while (crossOut > exitStart && plan.outer[crossOut] < barrierLine[crossOut] - CrossMargin) crossOut--;
            plan.barrierLine = barrierLine;
            // the lane's wall starts a little before the barrier ends, on its line, so the two overlap
            plan.wallFrom = Mathf.Max(0, crossIn - 2);
            plan.wallTo = Mathf.Min(count - 1, crossOut + 2);
            plan.entryGap = new BarrierGap { right = right, startDistance = all[order[crossIn]].distance, endDistance = all[order[entryEnd]].distance };
            plan.exitGap = new BarrierGap { right = right, startDistance = all[order[exitStart]].distance, endDistance = all[order[crossOut]].distance };
            plan.entryEnd = entryEnd;
            plan.exitStart = exitStart;

            float minY = float.MaxValue, maxY = float.MinValue, sumY = 0f;
            foreach (int i in order)
            {
                minY = Mathf.Min(minY, all[i].position.y);
                maxY = Mathf.Max(maxY, all[i].position.y);
                sumY += all[i].position.y;
            }
            plan.height = sumY / count;
            plan.level = maxY - minY < 0.6f;
            return plan;
        }

        /// <summary>Pads under the lane and, when <paramref name="buildingDepth"/> is set, the buildings behind it, in pieces along the pit so they follow its height.</summary>
        public static void Level(TrackLine line, CrossSection[] sections, PitPlan plan, float buildingDepth)
        {
            if (plan == null) return;
            plan.zones.Clear();
            const float Piece = 16f;
            int count = plan.samples.Length;
            int pieces = Mathf.Max(1, Mathf.CeilToInt(plan.length / Piece));
            for (int p = 0; p < pieces; p++)
            {
                float a = (p + 0.5f) * plan.length / pieces;
                int k = 0;
                while (k < count - 1 && plan.along[k + 1] < a) k++;
                var s = line.samples[plan.samples[k]];
                float lo = (plan.right ? s.widthRight : s.widthLeft) + 0.5f;
                bool middle = k >= plan.middleFrom && k <= plan.middleTo;
                float hi = (middle || plan.blend[k] > 0.5f ? plan.frontOffset + buildingDepth : plan.outer[k]) + 6f;
                var centre = plan.Point(line, k, (lo + hi) * 0.5f);
                var forward = plan.Forward(line, k);
                plan.zones.Add(new TerrainFlatZone
                {
                    center = new Vector2(centre.x, centre.z),
                    size = new Vector2(hi - lo, plan.length / pieces + (p == 0 || p == pieces - 1 ? 12f : 2f)),
                    height = s.position.y,
                    blend = 20f,
                    sink = 0.05f,
                    yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg,
                });
            }
        }

        /// <summary>No kerbs on the pit's side where the lane leaves and joins the road: the white line marks it instead.</summary>
        public static void ClearKerbs(PitPlan plan, CrossSection[] sections)
        {
            if (plan == null) return;
            for (int k = 0; k < plan.samples.Length; k++)
            {
                if (plan.blend[k] >= 0.999f) continue;
                int i = plan.samples[k];
                if (plan.right) sections[i].right.kerb = 0f;
                else sections[i].left.kerb = 0f;
            }
        }

        /// <summary>Signed sum of the turning round the lap: positive when the track turns right overall (clockwise).</summary>
        public static float TotalTurn(TrackLine line)
        {
            float turn = 0f;
            for (int i = 0; i < line.Count; i++) turn += line.samples[i].curvature * line.Gap(i);
            return turn;
        }

        /// <summary>Marks the pit's ground (lane, garages and a margin) taken, so stands, posts, masts and trees keep off.</summary>
        public static void Claim(TrackLine line, PitPlan plan, float garageDepth, Occupancy occupancy)
        {
            if (plan == null) return;
            float far = plan.frontOffset + garageDepth + 4f;
            for (int k = 0; k < plan.samples.Length; k += 2)
                for (float o = plan.inner[k]; o <= (k >= plan.middleFrom && k <= plan.middleTo ? far : plan.outer[k]) + 2f; o += 3f)
                {
                    var p = plan.Point(line, k, o);
                    occupancy.Add(new Vector2(p.x, p.z), 2.5f);
                }
        }

        public static List<MastPlacement> PlanMasts(TrackLine line, CrossSection[] sections, TrackTerrainBuilder land,
            VenueFloodlights settings, float gravelDepth, Occupancy occupancy)
        {
            var masts = new List<MastPlacement>();
            if (settings == null || !settings.enabled || !settings.mast || sections == null) return masts;
            float step = settings.bothSides ? settings.spacing * 0.5f : settings.spacing;
            int index = 0;
            for (float d = step * 0.5f; d < line.length - step * 0.25f; d += step, index++)
            {
                int at = TracksidePlanner.SampleAtDistance(line, d);
                bool first = index % 2 == 0;
                foreach (bool right in new[] { first, !first })
                {
                    var pose = TracksidePlanner.Beside(line, sections, at, right, settings.gap, gravelDepth, faceRoad: true);
                    var p = new Vector2(pose.position.x, pose.position.z);
                    if (!TracksidePlanner.FreeGround(line, land.field, at, p, 1f) || land.InFlatZone(p, 4f) || !occupancy.Free(p, 2.5f))
                        continue;
                    occupancy.Add(p, 3f);
                    var s = line.samples[at];
                    float toRoad = new Vector2(s.position.x - p.x, s.position.z - p.y).magnitude;
                    masts.Add(new MastPlacement { pose = TracksidePlanner.Grounded(pose, land), toRoad = toRoad, sample = at });
                    break;
                }
            }
            // the real lights spread evenly over the masts
            int lights = Mathf.Min(settings.realLights, masts.Count);
            for (int k = 0; k < lights; k++)
            {
                int m = Mathf.Min(masts.Count - 1, Mathf.RoundToInt((k + 0.5f) * masts.Count / lights - 0.5f));
                var mast = masts[m];
                mast.lit = true;
                masts[m] = mast;
            }
            return masts;
        }

        /// <summary>Towers spaced round the land's edge, facing in.</summary>
        public static List<VenueThing> PlanSkyline(TrackTerrainBuilder land, int kinds, int count, int seed)
        {
            var things = new List<VenueThing>();
            if (kinds <= 0 || count <= 0) return things;
            var random = new System.Random(seed * 31 + 5);
            Vector2 origin = land.Origin, size = land.Size;
            const float Inset = 35f, Apart = 70f;
            Vector2 centre = origin + size * 0.5f;
            float perimeter = 2f * (size.x + size.y - 4f * Inset);
            for (int tries = 0; tries < count * 12 && things.Count < count; tries++)
            {
                float t = (float)random.NextDouble() * perimeter;
                float w = size.x - 2f * Inset, h = size.y - 2f * Inset;
                Vector2 p = t < w ? new Vector2(t, 0f)
                    : t < w + h ? new Vector2(w, t - w)
                    : t < 2f * w + h ? new Vector2(2f * w + h - t, h)
                    : new Vector2(0f, perimeter - t);
                p += origin + Vector2.one * Inset;
                int kind = random.Next(kinds);
                if (things.Exists(o => (new Vector2(o.pose.position.x, o.pose.position.z) - p).sqrMagnitude < Apart * Apart)) continue;
                var toCentre = centre - p;
                float yaw = Mathf.Atan2(toCentre.x, toCentre.y) * Mathf.Rad2Deg + (float)random.NextDouble() * 30f - 15f;
                things.Add(new VenueThing
                {
                    pose = new Pose(new Vector3(p.x, land.GroundAt(p.x, p.y), p.y), Quaternion.Euler(0f, yaw, 0f)),
                    index = kind,
                });
            }
            return things;
        }

        /// <summary>
        /// A town on a street grid round the circuit: low buildings nearest, blocks further out, towers furthest; in districts,
        /// on dry, gentle ground, clear of the track and of everything placed before.
        /// </summary>
        /// <param name="radii">Per ring, per prefab: the room it needs (m).</param>
        public static List<VenueThing> PlanCity(TrackLine line, TrackTerrainBuilder land, VenueCity city, float[][] radii, float? waterY,
            float gridYaw, int seed, Occupancy occupancy)
        {
            var things = new List<VenueThing>();
            if (city == null || !city.enabled || radii == null) return things;
            var random = new System.Random(seed * 13 + 7);
            float px = (float)random.NextDouble() * 5000f, pz = (float)random.NextDouble() * 5000f;
            var track = new List<Vector2>();
            for (int i = 0; i < line.Count; i += 3) track.Add(new Vector2(line.samples[i].position.x, line.samples[i].position.z));
            Vector2 origin = land.Origin, size = land.Size, centre = origin + size * 0.5f;
            float a = gridYaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            float lot = Mathf.Max(10f, city.lot);
            int span = Mathf.CeilToInt(Mathf.Max(size.x, size.y) * 0.75f / lot);
            for (int gz = -span; gz <= span && things.Count < city.max; gz++)
            for (int gx = -span; gx <= span && things.Count < city.max; gx++)
            {
                // every random number drawn each time, so a rejection never shifts the later ones
                double keep = random.NextDouble(), pick = random.NextDouble(), turn = random.NextDouble();
                var local = new Vector2(gx * lot, gz * lot);
                var p = centre + new Vector2(local.x * c + local.y * s, -local.x * s + local.y * c);
                if (p.x < origin.x + 25f || p.y < origin.y + 25f || p.x > origin.x + size.x - 25f || p.y > origin.y + size.y - 25f) continue;
                if (keep > city.density || Mathf.PerlinNoise(p.x / city.patchScale + px, p.y / city.patchScale + pz) < city.patchiness) continue;
                float nearest = float.MaxValue;
                foreach (var t in track) nearest = Mathf.Min(nearest, (t - p).sqrMagnitude);
                nearest = Mathf.Sqrt(nearest);
                if (nearest < city.clearance) continue;
                int ring = nearest >= city.highFrom ? 2 : nearest >= city.midFrom ? 1 : 0;
                while (ring > 0 && (radii[ring] == null || radii[ring].Length == 0)) ring--;
                if (radii[ring] == null || radii[ring].Length == 0) continue;
                int index = Mathf.Min(radii[ring].Length - 1, (int)(pick * radii[ring].Length));
                float r = radii[ring][index];
                if (!occupancy.Free(p, r) || land.SlopeAt(p.x, p.y) > 14f) continue;
                // dry under all of it
                float lowest = float.MaxValue;
                foreach (var o in new[] { Vector2.zero, new Vector2(r, 0f), new Vector2(-r, 0f), new Vector2(0f, r), new Vector2(0f, -r) } )
                    lowest = Mathf.Min(lowest, land.GroundAt(p.x + o.x * 0.7f, p.y + o.y * 0.7f));
                if (waterY.HasValue && lowest < waterY.Value + 0.8f) continue;
                occupancy.Add(p, r);
                float yaw = gridYaw + 90f * (int)(turn * 4);
                things.Add(new VenueThing
                {
                    pose = new Pose(new Vector3(p.x, lowest - 0.05f, p.y), Quaternion.Euler(0f, yaw, 0f)),
                    index = index,
                    ring = ring,
                });
            }
            return things;
        }

        /// <summary>Boats on water at least a few metres deep, well clear of the barriers and of each other.</summary>
        public static List<VenueThing> PlanYachts(TrackTerrainBuilder land, float waterY, int count, int seed)
        {
            var things = new List<VenueThing>();
            if (count <= 0) return things;
            var random = new System.Random(seed * 17 + 9);
            var field = land.field;
            const float Apart = 26f, Clear = 30f;
            for (int tries = 0; tries < count * 200 && things.Count < count; tries++)
            {
                var p = field.origin + new Vector2((float)random.NextDouble() * field.size.x, (float)random.NextDouble() * field.size.y);
                if (land.GroundAt(p.x, p.y) > waterY - 1.5f) continue;
                int x = Mathf.RoundToInt((p.x - field.origin.x) / field.size.x * (field.resolution - 1));
                int z = Mathf.RoundToInt((p.y - field.origin.y) / field.size.y * (field.resolution - 1));
                var cell = field.At(x, z);
                if (cell.segment >= 0 && cell.beyond < Clear) continue;
                if (things.Exists(o => (new Vector2(o.pose.position.x, o.pose.position.z) - p).sqrMagnitude < Apart * Apart)) continue;
                things.Add(new VenueThing
                {
                    pose = new Pose(new Vector3(p.x, waterY, p.y), Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f)),
                });
            }
            return things;
        }
    }

    /// <summary>The pit lane's surface: asphalt submesh 0, painted lines submesh 1; UVs in metres.</summary>
    public static class VenueMeshBuilder
    {
        const float Lift = 0.02f;
        /// <summary>The lane's outer wall, front to back (m).</summary>
        public const float WallThick = 0.45f;

        public static Mesh PitLane(TrackLine line, PitPlan plan, string name)
        {
            var m = new MeshData();
            int count = plan.samples.Length;
            m.Submesh(0);
            for (int k = 0; k < count; k++)
            {
                var a = plan.Point(line, k, plan.inner[k]) + Vector3.up * Lift;
                var b = plan.Point(line, k, plan.outer[k]) + Vector3.up * Lift;
                m.Add(a, Vector3.up, new Vector2(plan.inner[k], plan.along[k]));
                m.Add(b, Vector3.up, new Vector2(plan.outer[k], plan.along[k]));
                if (k > 0)
                {
                    int i = m.vertices.Count - 4;
                    m.Quad(i, i + 1, i + 3, i + 2);
                }
            }
            m.Submesh(1);
            // the fast lane's line, and the working lane's edge in front of the garages
            Strip(m, line, plan, k => plan.lineOffset, plan.middleFrom, plan.middleTo, plan.lineWidth);
            Strip(m, line, plan, k => plan.frontOffset - 0.6f, plan.middleFrom, plan.middleTo, plan.lineWidth);
            // through the merges: a solid white line along the lane's edge on the track's side, from the road edge out to the wall
            Strip(m, line, plan, k => plan.inner[k] + plan.lineWidth * 0.5f, 0, Mathf.Min(plan.entryEnd + 1, count - 1), plan.lineWidth);
            Strip(m, line, plan, k => plan.inner[k] + plan.lineWidth * 0.5f, Mathf.Max(0, plan.exitStart - 1), count - 1, plan.lineWidth);
            // and its outer edge, so the mouth reads as a lane of its own
            Strip(m, line, plan, k => plan.outer[k] - plan.lineWidth * 0.5f, 0, plan.middleFrom, plan.lineWidth);
            Strip(m, line, plan, k => plan.outer[k] - plan.lineWidth * 0.5f, plan.middleTo, count - 1, plan.lineWidth);
            return m.ToMesh(name);
        }

        static void Strip(MeshData m, TrackLine line, PitPlan plan, System.Func<int, float> offset, int from, int to, float width)
        {
            for (int k = from; k <= to; k++)
            {
                var a = plan.Point(line, k, offset(k) - width * 0.5f) + Vector3.up * (Lift + 0.006f);
                var b = plan.Point(line, k, offset(k) + width * 0.5f) + Vector3.up * (Lift + 0.006f);
                m.Add(a, Vector3.up, new Vector2(0f, plan.along[k]));
                m.Add(b, Vector3.up, new Vector2(1f, plan.along[k]));
                if (k > from)
                {
                    int i = m.vertices.Count - 4;
                    m.Quad(i, i + 1, i + 3, i + 2);
                }
            }
        }

        /// <summary>
        /// The lane's outer wall where it runs outside the track's barrier line (entry and exit), with the garages' fronts closed
        /// by a collider only: <paramref name="runs"/> the lines the walls stand on, for the modelled sections, <paramref name="collider"/>
        /// all of it, taller, so no car leaves the pit except back onto the track.
        /// </summary>
        public static void PitWalls(TrackLine line, PitPlan plan, float colliderHeight, out List<(Vector3[] feet, Vector3[] outward)> runs, out Mesh collider, string name)
        {
            runs = new List<(Vector3[], Vector3[])>();
            var solid = new MeshData();
            const float Below = 0.6f;
            foreach (var (from, to) in new[] { (plan.wallFrom, plan.middleFrom), (plan.middleTo, plan.wallTo) })
            {
                if (to <= from) continue;
                // never inside the track's barrier line: it takes over from the barrier where that ends
                float At(int k) => Mathf.Max(plan.outer[k] + 0.05f, plan.barrierLine[k]);
                var feet = new Vector3[to - from + 1];
                var outward = new Vector3[feet.Length];
                for (int k = from; k <= to; k++)
                {
                    feet[k - from] = plan.Point(line, k, At(k));
                    outward[k - from] = Vector3.ProjectOnPlane(plan.Outward(line.samples[plan.samples[k]]), Vector3.up).normalized;
                }
                runs.Add((feet, outward));
                WallStrip(solid, line, plan, from, to, At, WallThick, -Below, colliderHeight, true);
            }
            // in front of the garages: a car can drive into its box, not through the building
            if (plan.middleTo > plan.middleFrom)
                WallStrip(solid, line, plan, plan.middleFrom, plan.middleTo, k => plan.frontOffset + 1.5f, WallThick, -Below, colliderHeight, false);
            collider = solid.ToMesh(name);
        }

        static void WallStrip(MeshData m, TrackLine line, PitPlan plan, int from, int to, System.Func<int, float> offset, float thick,
            float bottom, float top, bool ends)
        {
            Vector3 P(int k, float o, float y) => plan.Point(line, k, o) + Vector3.up * y;
            for (int k = from; k < to; k++)
            {
                float o0 = offset(k), o1 = offset(k + 1);
                var inward0 = -plan.Outward(line.samples[plan.samples[k]]);
                Quad(m, P(k, o0, bottom), P(k + 1, o1, bottom), P(k + 1, o1, top), P(k, o0, top), inward0);
                Quad(m, P(k, o0 + thick, bottom), P(k + 1, o1 + thick, bottom), P(k + 1, o1 + thick, top), P(k, o0 + thick, top), -inward0);
                Quad(m, P(k, o0, top), P(k + 1, o1, top), P(k + 1, o1 + thick, top), P(k, o0 + thick, top), Vector3.up);
            }
            if (!ends) return;
            foreach (int k in new[] { from, to })
            {
                var forward = plan.Forward(line, k) * (k == from ? -1f : 1f);
                float o = offset(k);
                Quad(m, P(k, o, bottom), P(k, o + thick, bottom), P(k, o + thick, top), P(k, o, top), forward);
            }
        }

        static void Quad(MeshData m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int v = m.vertices.Count;
            m.Add(a, normal, new Vector2(0f, 0f));
            m.Add(b, normal, new Vector2(1f, 0f));
            m.Add(c, normal, new Vector2(1f, 1f));
            m.Add(d, normal, new Vector2(0f, 1f));
            m.Quad(v, v + 1, v + 2, v + 3);
        }

        /// <summary>A catch fence on top of a barrier run, its top leaning over the track: posts, base plates and the top tube
        /// (submesh 0) and the mesh between them (submesh 1, UVs in metres).</summary>
        public static Mesh Fence(TrackLine line, CrossSection[] sections, BarrierRun run, TrackBarrierSettings barriers, float gravelDepth,
            VenueFences fences, string name)
        {
            var feet = new List<Vector3>();
            var outward = new List<Vector3>();
            for (int i = run.from; ; i = line.Wrap(i + 1))
            {
                var s = line.samples[i];
                feet.Add(BarrierPlanner.FootAt(s, sections[i], run.right, gravelDepth));
                outward.Add(Vector3.ProjectOnPlane(run.right ? s.right : -s.right, Vector3.up).normalized);
                if (i == run.to || feet.Count > line.Count) break;
            }
            return Fence(feet.ToArray(), outward.ToArray(), run.type == BarrierType.Concrete ? barriers.concreteHeight : barriers.armcoHeight, fences.height,
                fences.postSpacing, run.type == BarrierType.Concrete, name);
        }

        /// <summary>The fence over a barrier's foot line; <paramref name="onWall"/>: bolted on a wall's top, else posts of its own from the ground.</summary>
        public static Mesh Fence(Vector3[] feet, Vector3[] outward, float wallTop, float height, float postSpacing, bool onWall, string name)
        {
            const float Stand = 0.25f, Lean = 0.45f;
            var m = new MeshData();
            m.Submesh(1);
            var along = BarrierMeshBuilder.Along(feet);
            int last = feet.Length - 1;
            var kept = BarrierMeshBuilder.Kept(feet, outward, 0, last);
            float knee = height * 0.8f;
            var profile = new[] { new Vector2(Stand - 0.05f, wallTop), new Vector2(Stand - 0.05f, wallTop + knee), new Vector2(Stand - 0.05f - Lean, wallTop + height) };
            // the net: metres up along itself
            int first = m.vertices.Count;
            float over = Vector2.Distance(profile[1], profile[2]);
            foreach (int k in kept)
                for (int j = 0; j < 3; j++)
                    m.Add(feet[k] + outward[k] * profile[j].x + Vector3.up * profile[j].y, -outward[k], new Vector2(along[k], j == 0 ? 0f : j == 1 ? knee : knee + over));
            for (int k = 0; k < kept.Count - 1; k++)
            for (int j = 0; j < 2; j++)
            {
                int i = first + k * 3 + j;
                m.Quad(i, i + 1, i + 4, i + 3);
            }
            m.Submesh(0);
            // the tube along the top: a three-sided strip is round enough
            var tip = profile[2];
            foreach (var (a, b) in new[] { (new Vector2(-0.035f, -0.02f), new Vector2(0f, 0.04f)), (new Vector2(0f, 0.04f), new Vector2(0.035f, -0.02f)), (new Vector2(0.035f, -0.02f), new Vector2(-0.035f, -0.02f)) })
                BarrierMeshBuilder.Sweep(m, feet, outward, along, kept, tip + a, tip + b);
            int posts = Mathf.Max(1, Mathf.RoundToInt(along[last] / postSpacing));
            for (int p = 0; p <= posts; p++)
            {
                BarrierMeshBuilder.At(feet, outward, along, 0, last, along[last] * p / posts, out var foot, out var o, out var forward);
                Vector3 P(float back, float y) => foot + o * back + Vector3.up * y;
                Beam(m, P(Stand, onWall ? wallTop : -0.2f), P(Stand, wallTop + knee + 0.03f), forward, 0.07f, 0.12f);
                Beam(m, P(Stand, wallTop + knee), P(Stand - Lean, wallTop + height), forward, 0.06f, 0.09f);
                if (onWall) m.Box(P(Stand, wallTop - 0.005f), forward, o, new Vector3(0.2f, 0.035f, 0.17f));
            }
            return m.ToMesh(name);
        }

        /// <summary>A square bar from a to b: <paramref name="wide"/> across <paramref name="side"/>, <paramref name="deep"/> the other way, its far end closed.</summary>
        internal static void Beam(MeshData m, Vector3 a, Vector3 b, Vector3 side, float wide, float deep)
        {
            var way = (b - a).normalized;
            side = Vector3.ProjectOnPlane(side, way).normalized;
            var other = Vector3.Cross(way, side);
            Vector3 x = side * wide * 0.5f, y = other * deep * 0.5f;
            float length = Vector3.Distance(a, b);
            foreach (var (n, u, size) in new[] { (x, y, deep), (-x, y, deep), (y, x, wide), (-y, x, wide) })
            {
                int v = m.vertices.Count;
                var normal = n.normalized;
                m.Add(a + n - u, normal, new Vector2(0f, 0f));
                m.Add(a + n + u, normal, new Vector2(0f, size));
                m.Add(b + n + u, normal, new Vector2(length, size));
                m.Add(b + n - u, normal, new Vector2(length, 0f));
                m.Quad(v, v + 1, v + 2, v + 3);
            }
            int c = m.vertices.Count;
            m.Add(b - x - y, way, Vector2.zero);
            m.Add(b - x + y, way, new Vector2(0f, deep));
            m.Add(b + x + y, way, new Vector2(wide, deep));
            m.Add(b + x - y, way, new Vector2(wide, 0f));
            m.Quad(c, c + 1, c + 2, c + 3);
        }

        /// <summary>A subdivided square of water, <paramref name="size"/> across, its corner at the origin, so vertex swell and fog animate smoothly.</summary>
        public static Mesh Water(Vector2 size, string name)
        {
            var m = new MeshData();
            int nx = Mathf.Clamp(Mathf.RoundToInt(size.x / 24f), 8, 64);
            int nz = Mathf.Clamp(Mathf.RoundToInt(size.y / 24f), 8, 64);
            for (int z = 0; z <= nz; z++)
            {
                float pz = size.y * z / nz;
                for (int x = 0; x <= nx; x++)
                {
                    float px = size.x * x / nx;
                    m.Add(new Vector3(px, 0f, pz), Vector3.up, new Vector2(px, pz));
                }
            }
            int row = nx + 1;
            for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int a = z * row + x;
                m.Quad(a, a + 1, a + row + 1, a + row);
            }
            return m.ToMesh(name);
        }
    }
}

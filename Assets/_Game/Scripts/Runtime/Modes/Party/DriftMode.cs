using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The drift king: a big asphalt park in the sky with a winding marked course, every car in a drift setup for the
    /// round (<see cref="CarHandling.Drift"/>: rear-biased, more power and lock, a slide held on the throttle), the
    /// course walled on both sides. Points come while the car slides on the course - more the faster and the wider the
    /// angle - into a combo whose multiplier grows with every flick from one side to the other (up to x5), twice as fast
    /// in the drift zones painted along the outside edge of the corners. A combo is kept once the car straightens up for a moment; a crash (the
    /// walls too) or a spin loses it. A tandem - sliding within a few metres of a rival who is sliding too - makes the
    /// combo grow half as fast again. The most points at the end wins.
    /// <para>
    /// The points are counted where the car is simulated (<see cref="DriftRun"/>): each player's own machine, which
    /// reports them to the host (<see cref="NetworkPlayer.ReportToMode"/>, checked for plausible growth); the host counts
    /// its bots.
    /// </para>
    /// </summary>
    public class DriftMode : GameMode
    {
        [Header("Park")]
        [SerializeField] Vector3 center = new(-1400f, 300f, -2600f);
        [SerializeField] Vector2 halfSize = new(152f, 118f);
        [SerializeField] float courseWidth = 18f;
        [SerializeField] float zoneRadius = 9f;
        [Tooltip("Always this map (its scene's name, e.g. Map_Drift_Airfield), to try one out; empty: another each time.")]
        [SerializeField] string onlyMap = string.Empty;

        // The course's middle line through these (a closed Catmull-Rom curve), from the park's middle; driven in order.
        static readonly Vector2[] Controls =
        {
            new(-118f, -80f), new(-20f, -88f), new(70f, -84f), new(118f, -62f), new(128f, -22f), new(104f, 4f), new(66f, 0f),
            new(34f, -26f), new(2f, -34f), new(-22f, -12f), new(-14f, 26f), new(26f, 40f), new(70f, 40f), new(112f, 56f),
            new(118f, 88f), new(80f, 98f), new(-10f, 94f), new(-70f, 96f), new(-118f, 78f), new(-126f, 44f), new(-110f, 12f),
            new(-126f, -22f), new(-134f, -52f),
        };

        // On a drift map (the port, the canyon, the tea gardens, the airfield) the course is the one its scene was built round
        // (DriftCourses); without a scene, the park's own (Controls).
        DriftCourse Course => HasMapSceneSet ? DriftCourses.ForScene(MapScene) ?? DriftCourses.Port : null;
        float ActiveCourseWidth => Course?.Width ?? courseWidth;
        float ActiveZoneRadius => Course?.ZoneRadius ?? zoneRadius;
        float ActiveStartDistance => Course?.StartDistance ?? 120f;
        float ActiveGridSpacing => Course?.GridSpacing ?? 1f;

        static readonly Color Tarmac = new(0.16f, 0.16f, 0.18f);
        static readonly Color CourseTarmac = new(0.24f, 0.24f, 0.27f);
        static readonly Color Line = new(0.92f, 0.92f, 0.9f);
        static readonly Color CurbRed = new(0.85f, 0.15f, 0.12f);
        static readonly Color ZoneColor = new(1f, 0.72f, 0.1f);
        static readonly Color TyreWall = new(0.08f, 0.08f, 0.09f);

        // The course (every machine alike): samples of the middle line, their distance along it, the zones.
        List<Vector3> course;
        List<float> along;
        float courseLength;
        readonly List<DriftZone> zones = new();

        // A clipping zone, as on a real drift course: a long rectangle painted along the outer edge of a bend, following
        // it. Count segments of the middle line from sample First; Side is which way (of the line's right) the outside is.
        readonly struct DriftZone
        {
            public readonly int First, Count;
            public readonly float Side;
            public readonly Vector3 Middle, Outward;

            public DriftZone(int first, int count, float side, Vector3 middle, Vector3 outward)
            {
                First = first;
                Count = count;
                Side = side;
                Middle = middle;
                Outward = outward;
            }
        }

        // How far a zone reaches in from the edge of the road, and how long it runs along it.
        float ZoneDepth => Mathf.Min(ActiveZoneRadius * 0.85f, ActiveCourseWidth * 0.42f);
        float ZoneLength => ActiveZoneRadius * 3f;
        const float ZoneEdgeInset = 0.3f;   // the paint stops short of the barrier
        const float ZoneLineWidth = 0.5f;
        const float ZoneHeightTolerance = 6f; // a road passing over or under is not in the zone
        const float ZoneSegmentOverlap = 1.2f; // the wedges between straight segments on the outside of the arc

        // Host
        readonly Dictionary<NetworkPlayer, DriftRun> botRuns = new();
        readonly Dictionary<NetworkPlayer, (int banked, int combo, float at)> reports = new();
        readonly Dictionary<NetworkPlayer, int> botCursor = new();
        readonly Dictionary<NetworkPlayer, float> tandemSeconds = new(); // for the title, estimated here for every car
        bool playing;

        /// <summary>Tandem: a rival sliding within this many metres of a sliding car speeds its combo up (see <see cref="DriftRun.TandemBonus"/>).</summary>
        public const float TandemRange = 8f;
        // A rival's slide is read off its visible motion (its body is moved by the network here, reporting no velocity):
        // fast enough, and its nose this far off the way it is going (short of a spin).
        const float TandemMinSpeed = 6f, TandemMinAngle = 12f, TandemMaxAngle = 110f;
        const float TeleportJump = 20f; // a bigger step between frames is a teleport, not motion

        // Every machine: each car's motion from its position frame to frame (proxies alike), for the tandem check.
        readonly Dictionary<NetworkPlayer, (Vector3 lastPos, Vector3 velocity)> motion = new();
        readonly List<NetworkPlayer> staleMotion = new();
        int motionFrame = -1;

        // Every machine: this player's own run.
        readonly DriftRun localRun = new();
        CarController localCar;
        float nextReport;

        Transform root;
        readonly List<Object> madeForMap = new();

        public Vector3 Center => center;

        public override string DisplayName => "DRİFT KRALI";
        public override bool AllowsMutators => false; // its own drift setup is the game
        // Each map scene's name on screen (an unknown scene: none).
        static readonly Dictionary<string, string> MapNames = new()
        {
            { DriftCourses.PortScene, "Liman" },
            { DriftCourses.CanyonScene, "Kızıl Kanyon" },
            { DriftCourses.PassScene, Fx.DriftTeaDrizzle.MapName },
            { DriftAirCourse.SceneName, "Terk Edilmiş Havalimanı" },
        };

        /// <summary>This round's map's name (empty for an unknown one, or the park), the port's with its time of day.</summary>
        public string MapName
        {
            get
            {
                if (!MapNames.TryGetValue(MapScene ?? string.Empty, out var name)) return string.Empty;
                return Course is { HasNight: true } ? name + (Night ? " (gece)" : " (gündüz)") : name;
            }
        }

        string MapPrefix => string.IsNullOrEmpty(MapName) ? string.Empty : MapName + ": ";
        string MapTag => string.IsNullOrEmpty(MapName) ? string.Empty : MapName + "   ·   ";

        public override string RecordKey => "drift";
        public override string RecordName => "En iyi drift puanı";
        public override string RecordUnit => "puan";

        // Each one's points (its ModeValue at the bell).
        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p))
            {
                yield return ("Drift Kralı", "drift puanı", p, p.ModeValue);
                if (tandemSeconds.TryGetValue(p, out float seconds) && seconds > 0f) yield return ("Tandem", "saniye", p, seconds);
            }
        }
        public override string Instructions => MapPrefix +
            "Space ile arkayı kaydır, gazla driftte kal, kontra ile tut! Kayarken puan toplanır; sağdan sola (ya da soldan sağa) geçtikçe çarpan artar, viraj dışındaki sarı dikdörtgenlerde 2 kat, kayan bir rakibin dibinde (tandem) 1,5 kat. Duvara çarpar ya da dönersen kombo gider.";
        public override bool IsRoundOver => TimeRemaining <= 0f;

        protected override bool BuildsMap => true;
        protected override bool BuildsOverScene => HasMapSceneSet;

        /// <summary>
        /// Which drift map this round (the one in <see cref="onlyMap"/>, or another than last time, see
        /// <see cref="GameMode.PickMapChoice"/>), and for the port by night or by day: the host tosses a coin each time
        /// the port comes up and keeps it while the map stays up, so every machine - told with the map - agrees round
        /// after round. The night rides in the number: a map's index plus the map count for its night.
        /// </summary>
        public override int PickMapChoice()
        {
            if (!HasMapSceneSet) return 0;
            int count = Mathf.Max(1, MapSceneCount);
            int scene = -1;
            if (!string.IsNullOrEmpty(onlyMap))
                for (int i = 0; i < MapSceneCount && scene < 0; i++)
                    if (MapSceneAt(i) == onlyMap) scene = i;
            if (scene < 0) scene = base.PickMapChoice();
            // The same map staying up keeps its time of day (it is not loaded or built again to show another).
            if (MapShown && SceneIndexFor(MapChoice) == scene) return MapChoice;
            var course = DriftCourses.ForScene(MapSceneAt(scene)) ?? DriftCourses.Port;
            bool night = course.HasNight && UnityEngine.Random.value < 0.5f;
            return scene + (night ? count : 0);
        }

        protected override int SceneIndexFor(int choice) => choice % Mathf.Max(1, MapSceneCount);

        /// <summary>Every machine: this round's map is at night (only the port has a night).</summary>
        public bool Night => HasMapSceneSet && (Course?.HasNight ?? false) && MapChoice >= Mathf.Max(1, MapSceneCount);

        protected override void BuildMap()
        {
            if (HasMapSceneSet)
            {
                Fx.PortDaylight.Night = Night;
                BuildCourseMarks();
            }
            else BuildPark();
        }

        protected override void ClearMap()
        {
            Fx.PortDaylight.Night = false;
            if (root) Destroy(root.gameObject);
            root = null;
            // Built with the map, not shared: gone with it.
            foreach (var made in madeForMap) if (made) Destroy(made);
            madeForMap.Clear();
        }

        // ================= The course (every machine) =================

        // Which map the course was laid for: a round on another map lays it again.
        string courseFor;

        void EnsureCourse()
        {
            string key = HasMapSceneSet ? MapScene : "park";
            if (course != null && courseFor == key) return;
            courseFor = key;
            zones.Clear();
            course = new List<Vector3>();
            if (HasMapSceneSet)
                foreach (var p in Course.Line3(3f)) course.Add(center + p);
            else
            {
                int n = Controls.Length;
                for (int i = 0; i < n; i++)
                {
                    Vector2 p0 = Controls[(i - 1 + n) % n], p1 = Controls[i], p2 = Controls[(i + 1) % n], p3 = Controls[(i + 2) % n];
                    int steps = Mathf.Max(4, Mathf.RoundToInt(Vector2.Distance(p1, p2) / 3f));
                    for (int s = 0; s < steps; s++)
                    {
                        Vector2 p = CatmullRom(p0, p1, p2, p3, s / (float)steps);
                        course.Add(center + new Vector3(p.x, 0f, p.y));
                    }
                }
            }
            along = new List<float> { 0f };
            for (int i = 1; i < course.Count; i++) along.Add(along[i - 1] + Vector3.Distance(course[i - 1], course[i]));
            courseLength = along[along.Count - 1] + Vector3.Distance(course[course.Count - 1], course[0]);

            // A drift zone along the outside of each of the tightest bends (not two on one bend).
            float spacing = courseLength / course.Count;
            int halfSegments = Mathf.Max(2, Mathf.RoundToInt(ZoneLength * 0.5f / spacing));
            var bends = new List<(int index, float turn)>();
            for (int i = 0; i < course.Count; i++) bends.Add((i, Turn(i, 6)));
            foreach (var (index, turn) in bends.OrderByDescending(b => b.turn))
            {
                if (zones.Count >= 5 || turn < 25f) break;
                Vector3 outside = -Inward(index);
                Vector3 at = course[index] + outside * (ActiveCourseWidth * 0.5f - ZoneEdgeInset - ZoneDepth * 0.5f);
                if (zones.Any(z => Vector3.Distance(z.Middle, at) < 60f)) continue;
                float side = Vector3.Dot(outside, Vector3.Cross(Vector3.up, Direction(index))) >= 0f ? 1f : -1f;
                int first = (index - halfSegments + course.Count) % course.Count;
                zones.Add(new DriftZone(first, halfSegments * 2, side, at, outside));
            }
        }

        static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }

        Vector3 Direction(int i) => (course[(i + 1) % course.Count] - course[i]).normalized;

        // How far the line turns over the samples either side of i (degrees).
        float Turn(int i, int span)
        {
            int n = course.Count;
            return Vector3.Angle(course[i] - course[(i - span + n) % n], course[(i + span) % n] - course[i]);
        }

        // Toward the inside of the bend at sample i (sideways, flat).
        Vector3 Inward(int i)
        {
            int n = course.Count;
            Vector3 a = Direction((i - 4 + n) % n), b = Direction((i + 4) % n);
            Vector3 right = Vector3.Cross(Vector3.up, Direction(i));
            return Vector3.Dot(b - a, right) >= 0f ? right : -right;
        }

        /// <summary>The point <paramref name="distance"/> metres along the course and its heading.</summary>
        Pose PointAlong(float distance)
        {
            distance = Mathf.Repeat(distance, courseLength);
            int found = along.BinarySearch(distance);
            int i = found >= 0 ? found : Mathf.Max(0, ~found - 1);
            int next = (i + 1) % course.Count;
            float span = Mathf.Max(0.01f, (next == 0 ? courseLength : along[next]) - along[i]);
            Vector3 p = Vector3.Lerp(course[i], course[next], (distance - along[i]) / span);
            return new Pose(p, ArenaKit.Flat(course[next] - course[i]));
        }

        int Nearest(Vector3 position, int from = -1, int window = 0)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            int n = course.Count;
            int count = from < 0 ? n : window;
            for (int k = 0; k < count; k++)
            {
                int i = from < 0 ? k : (from + k) % n;
                float d = (course[i] - position).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best;
        }

        public bool InZone(Vector3 position)
        {
            if (course == null) return false;
            int n = course.Count;
            float outer = ActiveCourseWidth * 0.5f + 1f, inner = ActiveCourseWidth * 0.5f - ZoneEdgeInset - ZoneDepth;
            foreach (var zone in zones)
                for (int s = 0; s < zone.Count; s++)
                {
                    Vector3 a = course[(zone.First + s) % n], b = course[(zone.First + s + 1) % n];
                    if (Mathf.Abs(position.y - a.y) > ZoneHeightTolerance) continue;
                    Vector3 direction = b - a;
                    direction.y = 0f;
                    float length = direction.magnitude;
                    if (length < 0.01f) continue;
                    direction /= length;
                    Vector3 offset = position - a;
                    offset.y = 0f;
                    float along = Vector3.Dot(offset, direction);
                    if (along < -ZoneSegmentOverlap || along > length + ZoneSegmentOverlap) continue;
                    float lateral = Vector3.Dot(offset, Vector3.Cross(Vector3.up, direction)) * zone.Side;
                    if (lateral >= inner && lateral <= outer) return true;
                }
            return false;
        }

        // The map's road, barriers and land come with its scene (built around the same line by the editor). Only the
        // scoring-zone markings are made here.
        void BuildCourseMarks()
        {
            EnsureCourse();
            root = ArenaKit.Root("DriftCourseMarks");
            var marks = new FlatMarks();
            AddZoneMarks(marks, 0.08f);
            marks.Build(root);
        }

        // Each zone's paint on the road, in straight pieces following the bend: a solid line down its outer and inner
        // sides, one across each end, zebra bars between them and a big 2X in the middle, reading the way the cars come.
        void AddZoneMarks(FlatMarks marks, float lift)
        {
            int n = course.Count;
            float depth = ZoneDepth;
            float outer = ActiveCourseWidth * 0.5f - ZoneEdgeInset;
            float middle = outer - depth * 0.5f;
            float bar = depth - ZoneLineWidth * 2f;
            foreach (var zone in zones)
            {
                for (int s = 0; s < zone.Count; s++)
                {
                    Vector3 a = course[(zone.First + s) % n], b = course[(zone.First + s + 1) % n];
                    Vector3 mid = (a + b) * 0.5f + Vector3.up * lift;
                    Vector3 forward = (b - a).normalized;
                    Vector3 side = Vector3.Cross(Vector3.up, forward) * zone.Side;
                    float yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
                    float length = Vector3.Distance(a, b);
                    marks.Add(ZoneColor, mid + side * (outer - ZoneLineWidth * 0.5f), ZoneLineWidth, length + 0.5f, yaw);
                    marks.Add(ZoneColor, mid + side * (outer - depth + ZoneLineWidth * 0.5f), ZoneLineWidth, length + 0.5f, yaw);
                    if (s == 0) marks.Add(ZoneColor, a + Vector3.up * lift + side * middle, depth, ZoneLineWidth, yaw);
                    if (s == zone.Count - 1) marks.Add(ZoneColor, b + Vector3.up * lift + side * middle, depth, ZoneLineWidth, yaw);
                    // The zebra, clear of the 2X in the middle.
                    bool underText = s == zone.Count / 2 - 1 || s == zone.Count / 2;
                    if (s % 2 == 0 && !underText) marks.Add(ZoneColor, mid + side * middle, bar, length * 0.6f, yaw);
                }
                int centre = (zone.First + zone.Count / 2) % n;
                Vector3 heading = Direction(centre);
                AddTwoX(marks, zone.Middle + Vector3.up * (course[centre].y - zone.Middle.y + lift), heading,
                    Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg);
            }
        }

        // "2X" in painted bars, flat on the road (world text would show through the barriers).
        static void AddTwoX(FlatMarks marks, Vector3 at, Vector3 forward, float yaw)
        {
            const float Height = 3f, Width = 1.5f, Stroke = 0.38f, Gap = 0.5f;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            void Bar(float x, float z, float sizeX, float sizeZ, float turn = 0f) =>
                marks.Add(Line, at + right * x + forward * z, sizeX, sizeZ, yaw + turn);

            float two = -(Width + Gap) * 0.5f, cross = -two;
            Bar(two, Height * 0.5f - Stroke * 0.5f, Width, Stroke);
            Bar(two + Width * 0.5f - Stroke * 0.5f, Height * 0.25f, Stroke, Height * 0.5f);
            Bar(two, 0f, Width, Stroke);
            Bar(two - Width * 0.5f + Stroke * 0.5f, -Height * 0.25f, Stroke, Height * 0.5f);
            Bar(two, -Height * 0.5f + Stroke * 0.5f, Width, Stroke);
            float slant = Mathf.Atan2(Width - Stroke, Height) * Mathf.Rad2Deg;
            float length = new Vector2(Width, Height).magnitude;
            Bar(cross, 0f, Stroke, length, slant);
            Bar(cross, 0f, Stroke, length, -slant);
        }

        void BuildPark()
        {
            EnsureCourse();
            root = ArenaKit.Root("DriftPark");
            ArenaKit.Box(root, "Floor", center - Vector3.up * 0.5f, new Vector3(halfSize.x * 2f, 1f, halfSize.y * 2f), Tarmac, art: "DriftFloor");

            var marks = new FlatMarks();
            int n = course.Count;
            float half = courseWidth * 0.5f;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = course[i], b = course[(i + 1) % n];
                Vector3 mid = (a + b) * 0.5f;
                float yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
                float length = Vector3.Distance(a, b) + 0.6f;
                Vector3 right = Vector3.Cross(Vector3.up, (b - a).normalized);
                marks.Add(CourseTarmac, mid + Vector3.up * 0.01f, courseWidth, length, yaw);
                // Kerbs, red and white, on the inside of the bends; a white line along every edge.
                bool bend = Turn(i, 5) > 14f;
                Vector3 inward = Inward(i);
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 edge = mid + right * side * half;
                    bool inside = Vector3.Dot(right * side, inward) > 0f;
                    if (bend && inside)
                        marks.Add(i % 2 == 0 ? CurbRed : Line, edge + right * side * 0.4f + Vector3.up * 0.03f, 1.6f, length, yaw);
                    else
                        marks.Add(Line, edge + Vector3.up * 0.02f, 0.35f, length, yaw);
                }
            }
            // The start line across the course, chequered.
            var start = PointAlong(ActiveStartDistance);
            Vector3 startRight = start.rotation * Vector3.right;
            for (int k = 0; k < 12; k++)
                for (int row = 0; row < 2; row++)
                    marks.Add((k + row) % 2 == 0 ? Color.white : Color.black,
                        start.position + startRight * ((k + 0.5f) * courseWidth / 12f - half) + start.rotation * Vector3.forward * (row * 1.2f) + Vector3.up * 0.03f,
                        courseWidth / 12f, 1.2f, start.rotation.eulerAngles.y);
            // The zones: painted along the outer edge, a glowing post beyond it.
            AddZoneMarks(marks, 0.04f);
            foreach (var zone in zones)
            {
                Vector3 post = zone.Middle + zone.Outward * (ZoneEdgeInset + ZoneDepth * 0.5f + 6f);
                ArenaKit.Cylinder(root, "ZonePost", post + Vector3.up * 3f, 0.7f, 6f, new Color(0.2f, 0.2f, 0.22f), art: "DriftZonePost");
                var light = ArenaKit.Cylinder(root, "ZoneLight", post + Vector3.up * 6.6f, 1.8f, 1.2f, ZoneColor);
                var glow = ArenaKit.Glow(ZoneColor, 2.5f);
                madeForMap.Add(glow);
                light.GetComponent<Renderer>().sharedMaterial = glow;
                ArenaKit.Label(root, "ZoneLabel", post + Vector3.up * 8.6f, ArenaKit.Flat(post - zone.Middle), "2X", 0.8f, ZoneColor);
            }
            marks.Build(root);

            // Tyre walls round the park; cones in rows outside the course for colour (they stop nothing).
            for (int s = 0; s < 4; s++)
            {
                bool alongX = s % 2 == 0;
                float sign = s < 2 ? 1f : -1f;
                Vector3 mid = center + (alongX ? new Vector3(0f, 0.7f, sign * (halfSize.y + 0.8f)) : new Vector3(sign * (halfSize.x + 0.8f), 0.7f, 0f));
                Vector3 size = alongX ? new Vector3(halfSize.x * 2f + 3.2f, 1.4f, 1.6f) : new Vector3(1.6f, 1.4f, halfSize.y * 2f);
                ArenaKit.LongBox(root, "TyreWall", mid, size, TyreWall, "DriftTyreWall");
            }
            Barriers();
            var random = new System.Random(77);
            for (int k = 0; k < 60; k++)
            {
                int i = random.Next(n);
                Vector3 right = Vector3.Cross(Vector3.up, Direction(i));
                Vector3 p = course[i] + right * ((random.Next(2) == 0 ? -1f : 1f) * (half + 3f + (float)random.NextDouble() * 4f));
                if (Mathf.Abs(p.x - center.x) > halfSize.x - 3f || Mathf.Abs(p.z - center.z) > halfSize.y - 3f) continue;
                if (course.Any(c => (c - p).sqrMagnitude < (half + 2f) * (half + 2f))) continue;
                ArenaKit.Cylinder(root, "Cone", p + Vector3.up * 0.4f, 0.5f, 0.8f, new Color(1f, 0.45f, 0.1f), art: "DriftCone");
            }
        }

        const float BarrierHeight = 1.1f, BarrierThickness = 0.8f;
        static readonly Color BarrierRed = new(0.8f, 0.12f, 0.1f), BarrierWhite = new(0.9f, 0.9f, 0.88f);

        // A low wall along both edges of the course, the whole way round, red and white in turns: nobody leaves the
        // course. One mesh (and its collider) per colour.
        void Barriers()
        {
            var parts = new Dictionary<Color, (List<Vector3> vertices, List<int> triangles)>
            {
                [BarrierRed] = (new List<Vector3>(), new List<int>()),
                [BarrierWhite] = (new List<Vector3>(), new List<int>()),
            };
            int n = course.Count;
            float half = courseWidth * 0.5f + 0.4f;
            Vector3 up = Vector3.up * BarrierHeight;
            Vector3 Edge(int i, float side, float offset)
            {
                Vector3 direction = (course[(i + 1) % n] - course[(i - 1 + n) % n]).normalized;
                return course[i] + Vector3.Cross(Vector3.up, direction) * side * offset;
            }
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    var (vertices, triangles) = parts[(i / 3) % 2 == 0 ? BarrierRed : BarrierWhite];
                    Vector3 a = Edge(i, side, half), b = Edge(j, side, half);
                    Vector3 a2 = Edge(i, side, half + BarrierThickness), b2 = Edge(j, side, half + BarrierThickness);
                    Vector3 toCourse = (course[i] - a).normalized;
                    Quad(vertices, triangles, a, b, b + up, a + up, toCourse);       // the face toward the course
                    Quad(vertices, triangles, a2, b2, b2 + up, a2 + up, -toCourse); // the back
                    Quad(vertices, triangles, a + up, b + up, b2 + up, a2 + up, Vector3.up);
                }
            }
            foreach (var (color, (vertices, triangles)) in parts)
            {
                var mesh = new Mesh { name = "DriftBarrier", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                madeForMap.Add(mesh);
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var go = new GameObject("DriftBarrier");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = ArenaKit.Lit(color);
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        // Four corners of a flat face, wound so that it faces along normal.
        static void Quad(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f) (b, d) = (d, b);
            int first = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        /// <summary>On the course's tarmac (between the barriers), where drifting scores.</summary>
        public bool OnCourse(Vector3 position)
        {
            if (course == null) return false;
            Vector3 d = course[Nearest(position)] - position;
            d.y = 0f;
            float half = ActiveCourseWidth * 0.5f + 0.5f;
            return d.sqrMagnitude < half * half;
        }

        // ================= Round (host) =================

        public override Pose GetSpawnPose(int slot)
        {
            EnsureCourse();
            int i = Mathf.Abs(slot);
            float spacingScale = ActiveGridSpacing;
            var at = PointAlong(ActiveStartDistance - (6f + (i / 2) * 9f) * spacingScale);
            Vector3 right = at.rotation * Vector3.right;
            return new Pose(at.position + right * ((i % 2 == 0 ? -1f : 1f) * ActiveCourseWidth * 0.22f) + Vector3.up * 0.6f, at.rotation);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            EnsureCourse();
            playing = false;
            foreach (var run in botRuns.Values) run.Detach();
            botRuns.Clear();
            reports.Clear();
            botCursor.Clear();
            tandemSeconds.Clear();
            motion.Clear();
            foreach (var p in players)
            {
                if (!p) continue;
                p.SetHandling(CarHandling.DriftMode);
                if (p.IsBot && p.Car)
                {
                    var run = new DriftRun();
                    run.Attach(p.Car);
                    botRuns[p] = run;
                }
            }
        }

        public override void OnPlayingStarted() => playing = true;

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            if (!playing) return;
            TrackMotion();
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                if (p.transform.position.y < center.y - 10f && !p.TeleportPending)
                {
                    PlaceAtSpawn(p);
                    continue;
                }
                bool tandem = InTandem(p);
                // The title: seconds in a tandem, read off the visible motion for every car alike (the host sees them
                // all; the players' own machines report nothing of it).
                if (tandem && SlidingVisibly(p))
                {
                    tandemSeconds.TryGetValue(p, out float seconds);
                    tandemSeconds[p] = seconds + deltaTime;
                }
                if (!botRuns.TryGetValue(p, out var run) || !p.Car) continue;
                run.Step(p.Car, deltaTime, InZone(p.transform.position), OnCourse(p.transform.position), tandem);
                p.SetModeValue((int)(run.Banked + run.Combo));
            }
        }

        // ================= Tandem (every machine) =================

        // Each car in the world: how it moved since last frame, smoothed a little (a proxy is stepped by the network,
        // its own body reporting no velocity). Once a frame, whoever asks first (the host's Tick, this machine's Update).
        void TrackMotion()
        {
            if (motionFrame == Time.frameCount) return;
            motionFrame = Time.frameCount;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.IsInWorld) continue;
                Vector3 position = p.transform.position;
                if (motion.TryGetValue(p, out var m))
                {
                    Vector3 step = position - m.lastPos;
                    Vector3 velocity = step.sqrMagnitude > TeleportJump * TeleportJump ? Vector3.zero
                        : Vector3.Lerp(m.velocity, step / dt, 0.5f);
                    motion[p] = (position, velocity);
                }
                else motion[p] = (position, Vector3.zero);
            }
            // Gone (left, or out of the world): forgotten, so a car coming back starts from a stand.
            staleMotion.Clear();
            foreach (var p in motion.Keys)
                if (!p || !p.IsInWorld) staleMotion.Add(p);
            foreach (var p in staleMotion) motion.Remove(p);
        }

        /// <summary>Any machine: <paramref name="player"/>'s car is sliding, as far as its visible motion tells.</summary>
        public bool SlidingVisibly(NetworkPlayer player)
        {
            if (!player || !motion.TryGetValue(player, out var m)) return false;
            Vector3 velocity = m.velocity;
            velocity.y = 0f;
            if (velocity.magnitude < TandemMinSpeed) return false;
            Vector3 forward = player.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) return false;
            float angle = Vector3.Angle(forward, velocity);
            return angle >= TandemMinAngle && angle < TandemMaxAngle;
        }

        /// <summary>Any machine: a rival of <paramref name="player"/> is sliding within <see cref="TandemRange"/> of it.</summary>
        public bool InTandem(NetworkPlayer player)
        {
            if (!player) return false;
            Vector3 at = player.transform.position;
            foreach (var other in NetworkPlayer.All)
            {
                if (!other || other == player || !other.IsInWorld) continue;
                Vector3 to = other.transform.position - at;
                to.y = 0f;
                if (to.sqrMagnitude > TandemRange * TandemRange) continue;
                if (SlidingVisibly(other)) return true;
            }
            return false;
        }

        /// <summary>Host: a player's machine reports its banked points and the combo going now.</summary>
        public override void OnPlayerReport(NetworkPlayer player, int banked, int combo)
        {
            if (!playing || player.IsBot) return;
            float now = Time.time;
            reports.TryGetValue(player, out var last);
            // Nothing like a real drift scores faster than this (a zone and a tandem together at the top multiplier,
            // see DriftRun.MaxRate): a report claiming more is held to it.
            float since = last.at > 0f ? now - last.at : 1f;
            // Only the time really gone by: reports sent in a burst get nothing extra (the totals are cumulative, so a
            // report held back by the network is made up by the next).
            float cap = DriftRun.MaxRate * Mathf.Clamp(since, 0f, 2f);
            int kept = Mathf.Clamp(banked, last.banked, last.banked + (int)cap + Mathf.Max(0, last.combo));
            // The drift going now grows no faster either (a combo claimed out of nothing, then banked, is held too).
            int live = Mathf.Clamp(combo, 0, Mathf.Min(last.combo + (int)cap, (int)(DriftRun.MaxRate * 30f)));
            reports[player] = (kept, live, now);
            player.SetModeValue(kept + live); // the drift going now shows too (and goes again if it is lost)
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (!playing || !player.IsInWorld) return;
            EnsureCourse();
            var at = PointAlong(along[Nearest(player.transform.position)]);
            player.Teleport(at.position + Vector3.up * 0.6f, at.rotation);
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            if (botRuns.TryGetValue(player, out var run)) run.Detach();
            botRuns.Remove(player);
            reports.Remove(player);
            motion.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            var totals = new Dictionary<NetworkPlayer, int>();
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p))
            {
                // The drift going at the bell counts too.
                int total = botRuns.TryGetValue(p, out var run) ? (int)(run.Banked + run.Combo)
                    : reports.TryGetValue(p, out var report) ? report.banked + report.combo : p.ModeValue;
                totals[p] = total;
                p.SetModeValue(total);
            }
            foreach (var r in botRuns.Values) r.Detach();
            botRuns.Clear();
            int best = totals.Count > 0 ? totals.Values.Max() : 0;
            return best > 0 ? totals.Where(t => t.Value == best).Select(t => t.Key).ToList() : new List<NetworkPlayer>();
        }

        // The places behind the winner: the points drifted.
        public override float Placing(NetworkPlayer player) => player ? player.ModeValue : 0f;

        // ================= This machine's own run =================

        void Update()
        {
            var gm = GameManager.Instance;
            var local = NetworkPlayer.Local;
            bool playingHere = gm && gm.IsSpawned && gm.Mode == this && gm.State == GameState.Playing && local && local.IsInWorld && local.Car;
            if (!playingHere)
            {
                if (gm && gm.State != GameState.Playing && gm.State != GameState.RoundEnd) ResetLocal();
                return;
            }
            if (localCar != local.Car)
            {
                ResetLocal();
                localCar = local.Car;
                localRun.Attach(localCar);
            }
            EnsureCourse();
            TrackMotion();
            localRun.Step(localCar, Time.deltaTime, InZone(localCar.transform.position), OnCourse(localCar.transform.position), InTandem(local));
            if (Time.time >= nextReport)
            {
                nextReport = Time.time + 0.3f;
                local.ReportToMode((int)localRun.Banked, (int)localRun.Combo);
            }
        }

        void ResetLocal()
        {
            if (localCar) localRun.Detach();
            localCar = null;
            localRun.Reset();
        }

        // ================= The HUD as data (every machine; task M-08) =================
        // Each car's points (banked and the drift going now, as the host holds them) are its ModeValue. The local car's
        // own run (localRun) is counted here, on its own machine: the combo plate (UI/Hud/Modes/PointsHud) reads it every
        // refresh through HudCombo, and its banking and losing come as middle events.

        /// <summary>The local car's drift going now, for the combo plate.</summary>
        public struct ComboView
        {
            /// <summary>The combo's points, and its multiplier (x1 .. x5).</summary>
            public int Combo, Chain;
            /// <summary>In a drift zone (2X), in a tandem (x1.5).</summary>
            public bool Zone, Tandem;
            /// <summary>0..1 of the way to the combo being banked (driving straight); 0 while sliding.</summary>
            public float Bank;
            /// <summary>The last combo banked, and how long ago; how long ago one was lost (and whether by a spin).</summary>
            public int LastBanked;
            public float SinceBanked, SinceLost;
            public bool LostBySpin;
        }

        /// <summary>How long the plate stays on after a combo is banked or lost (green / red).</summary>
        public const float ComboAfter = 0.9f;

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1;
        float hudBankedAt = -10f, hudLostAt = -10f;

        public override HudArchetype HudLayout => HudArchetype.Points;

        /// <summary>This machine: the local car's combo now; false when there is none to show (not sliding, nothing just banked or lost).</summary>
        public bool HudCombo(out ComboView view)
        {
            view = default;
            var gm = GameManager.Instance;
            if (!gm || gm.Mode != this || gm.State != GameState.Playing || !NetworkPlayer.Local) return false;
            float now = Time.time;
            view.Combo = (int)localRun.Combo;
            view.Chain = localRun.Chain;
            view.Zone = localRun.InZone;
            view.Tandem = localRun.InTandem;
            view.Bank = localRun.BankProgress;
            view.LastBanked = (int)localRun.LastBanked;
            view.SinceBanked = now - localRun.BankedAt;
            view.SinceLost = now - localRun.LostAt;
            view.LostBySpin = localRun.LostBySpin;
            return view.Combo > 0 || view.SinceBanked < ComboAfter || view.SinceLost < ComboAfter;
        }

        // The local car's points: the host's count, or its own run if that is ahead (the reports go every 0.3 s).
        int Mine(NetworkPlayer p) => p == NetworkPlayer.Local ? Mathf.Max(p.ModeValue, (int)(localRun.Banked + localRun.Combo)) : p ? p.ModeValue : 0;

        List<NetworkPlayer> HudOrder()
        {
            if (hudOrderFrame == Time.frameCount) return hudOrder;
            hudOrderFrame = Time.frameCount;
            hudOrder.Clear();
            hudOrder.AddRange(NetworkPlayer.All.Where(p => p).OrderByDescending(p => p.ModeValue));
            return hudOrder;
        }

        int PlaceOf(NetworkPlayer p)
        {
            int mine = Mine(p);
            return 1 + NetworkPlayer.All.Count(o => o && o != p && o.ModeValue > mine);
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            // The local combo banked or lost: once, in the middle.
            if (localRun.BankedAt > hudBankedAt)
            {
                hudBankedAt = localRun.BankedAt;
                if (!quiet && localRun.LastBanked >= 1f)
                    HudEvents.Raise(HudEvent.Center(new HudText("hud.drift.banked", Mathf.Floor(localRun.LastBanked)), new HudText("hud.drift.banked.sub")));
            }
            if (localRun.LostAt > hudLostAt)
            {
                hudLostAt = localRun.LostAt;
                if (!quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.drift.lost"), new HudText(localRun.LostBySpin ? "hud.drift.lost.spin" : "hud.drift.lost.crash")));
            }
            var order = HudOrder();
            var leader = order.Count > 0 && order[0].ModeValue > 0 && (order.Count == 1 || order[1].ModeValue < order[0].ModeValue) ? order[0] : null;
            if (hud.LeaderChanged(leader) && !quiet) HudEvents.Raise(HudEvent.Feed(HudIcon.Crown, leader));
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            var order = HudOrder();
            int i = order.IndexOf(player);
            while (i > 0 && order[i - 1].ModeValue == player.ModeValue) i--;
            entry.Rank = i + 1;
            entry.Kind = HudValueKind.Count;
            entry.Value = player.ModeValue;
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            if (MapNames.ContainsKey(MapScene ?? string.Empty)) into.MapKey = "map." + MapScene;
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            int place = PlaceOf(local);
            into.Main = new HudText("hud.drift.points", Mine(local));
            into.Sub = new HudText("hud.race.rank", place, NetworkPlayer.All.Count(p => p));
            into.Trend = hud.Trend(place);
        }

        /// <summary>Points with a dot every three digits (12.400).</summary>
        static string Points(int value)
        {
            string digits = Mathf.Abs(value).ToString();
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % 3 == 0) text.Append('.');
                text.Append(digits[i]);
            }
            return (value < 0 ? "-" : string.Empty) + text;
        }

        // ================= Bots (host) =================

        /// <summary>Bots: metres of course for one swing of their weave down the straights (left and back right).</summary>
        const float WeaveLength = 46f;

        // Bots: round the course, slower into the bends, sliding through them. Their line is not the middle one: in a
        // bend it keeps to the inside (the slide carries the car out toward the outer barrier), and down the straights
        // it weaves from one side to the other, so the slide is flicked from side to side for the multiplier rather
        // than held one way until the next bend. Each bot weaves in its own rhythm.
        // No map of the arena for bots: the course is the route, taken sideways.
        public override bool BotsUseGrid => false;

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!playing || course == null) return BotGoal.None;
            Vector3 position = bot.transform.position;
            int cursor = botCursor.TryGetValue(bot, out int c) && (course[c] - position).sqrMagnitude < 40f * 40f
                ? Nearest(position, c, 20) : Nearest(position);
            botCursor[bot] = cursor;
            float speed = bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f;
            float here = along[cursor];
            float look = HasMapSceneSet ? Mathf.Clamp(speed * 0.45f, 5f, 10f) : Mathf.Clamp(speed * 0.8f, 12f, 24f);
            var target = PointAlong(here + look);
            float turn = Turn((cursor + Mathf.RoundToInt(Mathf.Clamp(speed, 8f, 24f) / 3f)) % course.Count, 6);
            int ahead = (cursor + Mathf.RoundToInt(look / 3f)) % course.Count; // the samples are about 3 m apart
            Vector3 right = target.rotation * Vector3.right;
            float weave = Mathf.Sin((here + look) * Mathf.PI * 2f / WeaveLength + bot.Slot * 1.7f) * ActiveCourseWidth * 0.2f;
            float inside = Vector3.Dot(Inward(ahead), right) * ActiveCourseWidth * 0.15f;
            float lateral = Mathf.Lerp(weave, inside, Mathf.InverseLerp(10f, 28f, turn));
            float wanted = (HasMapSceneSet ? Mathf.Lerp(18f, 9f, Mathf.InverseLerp(10f, 60f, turn))
                : Mathf.Lerp(26f, 14f, Mathf.InverseLerp(10f, 60f, turn))) * Mathf.Lerp(0.9f, 1.1f, Aggression(bot));
            // A bump loses the combo: round the others. The boost only to get going again (a slide can't hold it).
            var goal = BotGoal.DriveTo(target.position + right * lateral, wanted, boost: speed < 14f && turn < 8f).AvoidingCars();
            // The port's corners are tight (down to a hairpin) and walled: enter those under control rather than kicking
            // the rear out directly into the outside barrier. The longer straights can still be driven as drift sections.
            return HasMapSceneSet && turn > 10f ? goal : goal.Drifting();
        }

        public override bool BotsMindTheEdge => false; // walled all round
    }

    /// <summary>
    /// One car's drift scoring for the drift king, counted where the car is simulated: while it slides on the course
    /// (fast enough, at an angle, wheels down) points flow into the combo; the multiplier grows each time the slide is
    /// flicked from one side to the other (right to left, left to right) without letting the combo go; straight for a
    /// moment, the combo is banked; a crash (or a spin past sideways) loses it.
    /// </summary>
    public sealed class DriftRun
    {
        /// <summary>The highest multiplier.</summary>
        public const int MaxChain = 5;
        /// <summary>The combo grows this much faster in a tandem (a rival sliding alongside, see <see cref="DriftMode.TandemRange"/>).</summary>
        public const float TandemBonus = 1.5f;
        /// <summary>The most points a second any drift can make - a zone and a tandem together at the top multiplier (the host holds reports to it).</summary>
        public const float MaxRate = 45f * 6f * MaxChain * 2f * TandemBonus;
        const float MinSpeed = 7f, MinAngle = 12f, SpinAngle = 110f, BankAfter = 1.1f;
        /// <summary>
        /// Seconds a slide must hold one side before a flick out of it counts: a wiggle of the wheel at the edge of a
        /// slide is no change of direction.
        /// </summary>
        const float MinSideTime = 0.35f;

        public float Banked { get; private set; }
        public float Combo { get; private set; }
        public float LastBanked { get; private set; }
        public float BankedAt { get; private set; } = -10f;
        public float LostAt { get; private set; } = -10f;
        public bool LostBySpin { get; private set; }
        public bool InZone { get; private set; }
        /// <summary>A rival is sliding alongside: the combo grows <see cref="TandemBonus"/> times as fast while this car slides.</summary>
        public bool InTandem { get; private set; }
        /// <summary>The combo's multiplier: x1, and one more for every change of side in the slide, up to x5.</summary>
        public int Chain => 1 + Mathf.Min(MaxChain - 1, switches);
        /// <summary>0..1 of the way to the combo going now being banked (straight for a moment); 0 while sliding or with none.</summary>
        public float BankProgress => Combo > 0f ? Mathf.Clamp01(gapTime / BankAfter) : 0f;

        float gapTime, sideTime;
        int switches, side; // side: which way the tail is out (1 / -1), 0 before the combo's first slide
        CarController attached;

        public void Attach(CarController car)
        {
            Detach();
            attached = car;
            if (car) car.Bumped += OnBumped;
        }

        public void Detach()
        {
            if (attached) attached.Bumped -= OnBumped;
            attached = null;
        }

        public void Reset()
        {
            Banked = Combo = LastBanked = gapTime = sideTime = 0f;
            switches = side = 0;
            InZone = InTandem = false;
            BankedAt = LostAt = -10f;
        }

        void OnBumped(CarController other, float impact)
        {
            if (impact > 4.5f) Lose(false);
        }

        public void Step(CarController car, float dt, bool inZone, bool onCourse, bool tandem = false)
        {
            InZone = inZone;
            InTandem = tandem;
            Vector3 velocity = car.Velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            Vector3 forward = car.transform.forward;
            forward.y = 0f;
            float angle = speed > 1f && forward.sqrMagnitude > 0.01f ? Vector3.Angle(forward, velocity) : 0f;
            if (Combo > 0f && angle > SpinAngle && speed > 4f)
            {
                Lose(true);
                return;
            }
            bool sliding = car.IsInWorld && onCourse && speed > MinSpeed && angle > MinAngle && angle < SpinAngle && car.GroundedWheelCount >= 2;
            if (sliding)
            {
                gapTime = 0f;
                // The tail out the other way than the last slide of this combo, held a moment on that side: a flick,
                // one more on the multiplier.
                int now = Vector3.Cross(forward, velocity).y >= 0f ? 1 : -1;
                if (side != 0 && now != side)
                {
                    if (sideTime >= MinSideTime) switches++;
                    sideTime = 0f;
                }
                side = now;
                sideTime += dt;
                float rate = Mathf.Min(speed, 45f) * Mathf.Sin(Mathf.Min(angle, 90f) * Mathf.Deg2Rad) * 6f;
                Combo += rate * Chain * (inZone ? 2f : 1f) * (tandem ? TandemBonus : 1f) * dt;
            }
            else if (Combo > 0f)
            {
                gapTime += dt;
                if (gapTime > BankAfter) Bank();
            }
            else
            {
                switches = side = 0;
                sideTime = 0f;
            }
        }

        void Bank()
        {
            LastBanked = Combo;
            BankedAt = Time.time;
            Banked += Combo;
            Combo = gapTime = sideTime = 0f;
            switches = side = 0;
        }

        void Lose(bool spin)
        {
            if (Combo > 0f)
            {
                LostAt = Time.time;
                LostBySpin = spin;
            }
            Combo = gapTime = sideTime = 0f;
            switches = side = 0;
        }
    }
}

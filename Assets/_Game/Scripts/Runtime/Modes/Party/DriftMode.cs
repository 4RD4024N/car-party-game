using CarParty.Localization;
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
    /// Drift king: cars get <see cref="CarHandling.Drift"/> and score sliding on a walled course; most points wins.
    /// Points are counted where the car is simulated (<see cref="DriftRun"/>) and reported to the host
    /// (<see cref="NetworkPlayer.ReportToMode"/>, checked for plausible growth); the host counts its bots.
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

        // closed Catmull-Rom control points from the park's middle, driven in order
        static readonly Vector2[] Controls =
        {
            new(-118f, -80f), new(-20f, -88f), new(70f, -84f), new(118f, -62f), new(128f, -22f), new(104f, 4f), new(66f, 0f),
            new(34f, -26f), new(2f, -34f), new(-22f, -12f), new(-14f, 26f), new(26f, 40f), new(70f, 40f), new(112f, 56f),
            new(118f, 88f), new(80f, 98f), new(-10f, 94f), new(-70f, 96f), new(-118f, 78f), new(-126f, 44f), new(-110f, 12f),
            new(-126f, -22f), new(-134f, -52f),
        };

        // a drift map scene brings its own course (DriftCourses); without one, the park's Controls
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

        List<Vector3> course;
        List<float> along;
        float courseLength;
        readonly List<DriftZone> zones = new();

        // clipping zone: Count segments from sample First along the outer edge; Side is which way (of the line's right) is outside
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

        float ZoneDepth => Mathf.Min(ActiveZoneRadius * 0.85f, ActiveCourseWidth * 0.42f);
        float ZoneLength => ActiveZoneRadius * 3f;
        const float ZoneEdgeInset = 0.3f;
        const float ZoneLineWidth = 0.5f;
        const float ZoneHeightTolerance = 6f; // a road passing over or under is not in the zone
        const float ZoneSegmentOverlap = 1.2f;

        readonly Dictionary<NetworkPlayer, DriftRun> botRuns = new();
        readonly Dictionary<NetworkPlayer, (int banked, int combo, float at)> reports = new();
        readonly Dictionary<NetworkPlayer, int> botCursor = new();
        readonly Dictionary<NetworkPlayer, float> tandemSeconds = new();
        bool playing;

        // a rival sliding this close speeds the combo up (see DriftRun.TandemBonus)
        public const float TandemRange = 8f;
        // a rival's slide is read off its visible motion (the network moves its body, no velocity): fast enough, nose off its heading but short of a spin
        const float TandemMinSpeed = 6f, TandemMinAngle = 12f, TandemMaxAngle = 110f;
        const float TeleportJump = 20f; // bigger steps are teleports

        readonly Dictionary<NetworkPlayer, (Vector3 lastPos, Vector3 velocity)> motion = new();
        readonly List<NetworkPlayer> staleMotion = new();
        int motionFrame = -1;

        readonly DriftRun localRun = new();
        CarController localCar;
        float nextReport;

        Transform root;
        readonly List<Object> madeForMap = new();

        public Vector3 Center => center;

        public override string DisplayName => Loc.T("mode.drift.name");
        public override bool AllowsMutators => false;
        static readonly Dictionary<string, string> MapNames = new()
        {
            { DriftCourses.PortScene, "Liman" },
            { DriftCourses.CanyonScene, "Kızıl Kanyon" },
            { DriftCourses.PassScene, Fx.DriftTeaDrizzle.MapName },
            { DriftAirCourse.SceneName, "Terk Edilmiş Havalimanı" },
        };

        public string MapName
        {
            get
            {
                if (!MapNames.ContainsKey(MapScene ?? string.Empty)) return string.Empty;
                string name = Loc.T("map." + MapScene);
                return Course is { HasNight: true } ? Loc.T(Night ? "mode.drift.map.night" : "mode.drift.map.day", ("a", name)) : name;
            }
        }

        public override string RecordKey => "drift";
        public override string RecordName => Loc.T("mode.drift.record");
        public override string RecordUnit => Loc.T("mode.drift.record.unit");

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p))
            {
                yield return ("feat.drift.points", "featunit.drift.points", p, p.ModeValue);
                if (tandemSeconds.TryGetValue(p, out float seconds) && seconds > 0f) yield return ("feat.drift.tandem", "featunit.drift.tandem", p, seconds);
            }
        }
        public override string Instructions => Loc.T("mode.drift.rules");
        public override bool IsRoundOver => TimeRemaining <= 0f;

        protected override bool BuildsMap => true;
        protected override bool BuildsOverScene => HasMapSceneSet;

        // night rides in the number: map index plus the map count; the host tosses a coin each time the port comes up
        public override int PickMapChoice()
        {
            if (!HasMapSceneSet) return 0;
            int scene = -1;
            if (!string.IsNullOrEmpty(onlyMap))
                for (int i = 0; i < MapSceneCount && scene < 0; i++)
                    if (MapSceneAt(i) == onlyMap) scene = i;
            if (scene < 0) scene = base.PickMapChoice();
            return MapChoiceForOption(scene);
        }

        public override int MapChoiceForOption(int option)
        {
            if (!HasMapSceneSet) return 0;
            // a map that stays up keeps its time of day
            if (MapShown && SceneIndexFor(MapChoice) == option) return MapChoice;
            var course = DriftCourses.ForScene(MapSceneAt(option)) ?? DriftCourses.Port;
            bool night = course.HasNight && UnityEngine.Random.value < 0.5f;
            return option + (night ? Mathf.Max(1, MapSceneCount) : 0);
        }

        protected override int SceneIndexFor(int choice) => choice % Mathf.Max(1, MapSceneCount);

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
            foreach (var made in madeForMap) if (made) Destroy(made);
            madeForMap.Clear();
        }

        // map the course was laid for; another map lays it again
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

            // zones on the tightest bends, one per bend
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

        float Turn(int i, int span)
        {
            int n = course.Count;
            return Vector3.Angle(course[i] - course[(i - span + n) % n], course[(i + span) % n] - course[i]);
        }

        Vector3 Inward(int i)
        {
            int n = course.Count;
            Vector3 a = Direction((i - 4 + n) % n), b = Direction((i + 4) % n);
            Vector3 right = Vector3.Cross(Vector3.up, Direction(i));
            return Vector3.Dot(b - a, right) >= 0f ? right : -right;
        }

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

        // road, barriers and land come with the scene; only the scoring-zone markings are made here
        void BuildCourseMarks()
        {
            EnsureCourse();
            root = ArenaKit.Root("DriftCourseMarks");
            var marks = new FlatMarks();
            AddZoneMarks(marks, 0.08f);
            marks.Build(root);
        }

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
                    // zebra bars stay clear of the 2X
                    bool underText = s == zone.Count / 2 - 1 || s == zone.Count / 2;
                    if (s % 2 == 0 && !underText) marks.Add(ZoneColor, mid + side * middle, bar, length * 0.6f, yaw);
                }
                int centre = (zone.First + zone.Count / 2) % n;
                Vector3 heading = Direction(centre);
                AddTwoX(marks, zone.Middle + Vector3.up * (course[centre].y - zone.Middle.y + lift), heading,
                    Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg);
            }
        }

        // painted bars: world text would show through the barriers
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
            var start = PointAlong(ActiveStartDistance);
            Vector3 startRight = start.rotation * Vector3.right;
            for (int k = 0; k < 12; k++)
                for (int row = 0; row < 2; row++)
                    marks.Add((k + row) % 2 == 0 ? Color.white : Color.black,
                        start.position + startRight * ((k + 0.5f) * courseWidth / 12f - half) + start.rotation * Vector3.forward * (row * 1.2f) + Vector3.up * 0.03f,
                        courseWidth / 12f, 1.2f, start.rotation.eulerAngles.y);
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

            // cones are decoration only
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

        // one mesh and collider per colour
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
                    Quad(vertices, triangles, a, b, b + up, a + up, toCourse);
                    Quad(vertices, triangles, a2, b2, b2 + up, a2 + up, -toCourse);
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

        // wound so the face looks along normal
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

        public bool OnCourse(Vector3 position)
        {
            if (course == null) return false;
            Vector3 d = course[Nearest(position)] - position;
            d.y = 0f;
            float half = ActiveCourseWidth * 0.5f + 0.5f;
            return d.sqrMagnitude < half * half;
        }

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
                // tandem seconds come from visible motion, which only the host sees for every car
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

        // per-car motion since last frame, smoothed (proxies are stepped by the network with no velocity); runs once a frame for whoever asks first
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
            // forget cars that left so a returning one starts from a stand
            staleMotion.Clear();
            foreach (var p in motion.Keys)
                if (!p || !p.IsInWorld) staleMotion.Add(p);
            foreach (var p in staleMotion) motion.Remove(p);
        }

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

        public override void OnPlayerReport(NetworkPlayer player, int banked, int combo)
        {
            if (!playing || player.IsBot) return;
            float now = Time.time;
            reports.TryGetValue(player, out var last);
            // reports claiming more than DriftRun.MaxRate are clamped
            float since = last.at > 0f ? now - last.at : 1f;
            // only elapsed time counts, so bursts gain nothing; totals are cumulative so a delayed report is made up by the next
            float cap = DriftRun.MaxRate * Mathf.Clamp(since, 0f, 2f);
            int kept = Mathf.Clamp(banked, last.banked, last.banked + (int)cap + Mathf.Max(0, last.combo));
            int live = Mathf.Clamp(combo, 0, Mathf.Min(last.combo + (int)cap, (int)(DriftRun.MaxRate * 30f)));
            reports[player] = (kept, live, now);
            player.SetModeValue(kept + live);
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

        public override float Placing(NetworkPlayer player) => player ? player.ModeValue : 0f;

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

        // ModeValue holds each car's points; the local run is counted on this machine and read by UI/Hud/Modes/PointsHud via HudCombo

        public struct ComboView
        {
            public int Combo, Chain;
            public bool Zone, Tandem;
            public float Bank;
            public int LastBanked;
            public float SinceBanked, SinceLost;
            public bool LostBySpin;
        }

        public const float ComboAfter = 0.9f;

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1;
        float hudBankedAt = -10f, hudLostAt = -10f;

        public override HudArchetype HudLayout => HudArchetype.Points;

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

        // own run can be ahead of the host's count (reports go every 0.3 s)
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

        // metres of course per weave swing
        const float WeaveLength = 46f;

        // bots keep inside in bends (the slide carries them out) and weave on straights so the slide flicks for the multiplier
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
            int ahead = (cursor + Mathf.RoundToInt(look / 3f)) % course.Count;
            Vector3 right = target.rotation * Vector3.right;
            float weave = Mathf.Sin((here + look) * Mathf.PI * 2f / WeaveLength + bot.Slot * 1.7f) * ActiveCourseWidth * 0.2f;
            float inside = Vector3.Dot(Inward(ahead), right) * ActiveCourseWidth * 0.15f;
            float lateral = Mathf.Lerp(weave, inside, Mathf.InverseLerp(10f, 28f, turn));
            float wanted = (HasMapSceneSet ? Mathf.Lerp(18f, 9f, Mathf.InverseLerp(10f, 60f, turn))
                : Mathf.Lerp(26f, 14f, Mathf.InverseLerp(10f, 60f, turn))) * Mathf.Lerp(0.9f, 1.1f, Aggression(bot));
            // boost only to get going again, a slide can't hold it
            var goal = BotGoal.DriveTo(target.position + right * lateral, wanted, boost: speed < 14f && turn < 8f).AvoidingCars();
            // tight walled port corners: enter under control instead of kicking the rear into the barrier
            return HasMapSceneSet && turn > 10f ? goal : goal.Drifting();
        }

        public override bool BotsMindTheEdge => false;
    }

    /// <summary>One car's drift combo, counted where the car is simulated: flicks raise the multiplier, straight banks it, a crash or spin loses it.</summary>
    public sealed class DriftRun
    {
        public const int MaxChain = 5;
        public const float TandemBonus = 1.5f;
        // most points a second: zone and tandem at the top multiplier (the host clamps reports to it)
        public const float MaxRate = 45f * 6f * MaxChain * 2f * TandemBonus;
        const float MinSpeed = 7f, MinAngle = 12f, SpinAngle = 110f, BankAfter = 1.1f;
        // seconds a slide must hold one side before a flick counts, so wheel wiggles don't
        const float MinSideTime = 0.35f;

        public float Banked { get; private set; }
        public float Combo { get; private set; }
        public float LastBanked { get; private set; }
        public float BankedAt { get; private set; } = -10f;
        public float LostAt { get; private set; } = -10f;
        public bool LostBySpin { get; private set; }
        public bool InZone { get; private set; }
        public bool InTandem { get; private set; }
        public int Chain => 1 + Mathf.Min(MaxChain - 1, switches);
        public float BankProgress => Combo > 0f ? Mathf.Clamp01(gapTime / BankAfter) : 0f;

        float gapTime, sideTime;
        int switches, side; // side: tail direction 1 / -1, 0 before the first slide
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
                // tail out the other way than the last slide: a flick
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

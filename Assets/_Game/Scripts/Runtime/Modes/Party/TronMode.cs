using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Tron with cars: a dark square arena in the sky, every car leaving a wall of light behind it in its own colour.
    /// Touch any wall - someone's trail, your own older one, the arena's edge - and you blow up and are out; your trail
    /// goes with you. Slow down too long and your light goes out too. The last car running scores; if the time runs out,
    /// everyone still running does.
    /// <para>
    /// The trails are the host's: points every couple of metres (<see cref="PartyModeNet"/> trail points) that every
    /// machine draws as glowing ribbons. Whether a car hit one is judged on the host from the car's path between frames
    /// (no colliders: nobody bounces off a wall that is about to kill them).
    /// </para>
    /// </summary>
    public class TronMode : GameMode
    {
        [Header("Arena")]
        [SerializeField] Vector3 center = new(-2600f, 300f, -2600f);
        [SerializeField] float half = 90f;
        [SerializeField] float wallHeight = 1.8f;

        [Header("Rules")]
        [Tooltip("A trail point every this many metres.")]
        [SerializeField] float pointSpacing = 2f;
        [Tooltip("The trail starts this far behind the car's middle, the nose that hits is this far ahead of it.")]
        [SerializeField] float tailBehind = 2.3f;
        [SerializeField] float noseAhead = 2.1f;
        [Tooltip("Slower than this (m/s) for slowSeconds puts the light out.")]
        [SerializeField] float slowSpeed = 5f;
        [SerializeField] float slowSeconds = 3f;

        const float GridCell = 8f;
        const float HitRadius = 0.75f;
        const float BotLook = 45f;

        static readonly Color Floor = new(0.03f, 0.035f, 0.06f);
        static readonly Color GridLine = new(0.1f, 0.45f, 0.6f);
        static readonly Color Edge = new(0.3f, 0.9f, 1f);

        sealed class Runner
        {
            public NetworkPlayer player;
            public int owner, seq;
            public Vector2 lastPoint, lastNose;
            public bool hasPoint, hasNose;
            public float slowFor;
        }

        struct Segment
        {
            public Vector2 a, b;
            public int owner, seq;
        }

        // Host
        readonly List<Runner> alive = new();
        readonly List<Segment> segments = new();
        readonly Dictionary<long, List<int>> grid = new();
        readonly HashSet<int> deadOwners = new();
        int startingPlayers, stamp;
        int[] stamps = new int[1024];
        bool playing;
        float playStart;

        // Every machine
        Transform root;
        sealed class Ribbon
        {
            public readonly List<Vector3> points = new();
            public readonly List<bool> breaks = new();
            public GameObject go;
            public Mesh mesh;
            public Material material;
            public bool dirty;
            public Color color;
        }
        readonly Dictionary<int, Ribbon> ribbons = new();
        int processed;
        float localSlowFor;

        public Vector3 Center => center;

        public override string DisplayName => "TRON";
        public override string Instructions =>
            "Arkanda ışık duvarı bırakırsın! Hiçbir duvara (kendininkine de) değme, rakiplerin önünü kes. Yavaşlarsan ışığın söner. Son kalan kazanır.";

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (playing && (alive.Count == 0 || (startingPlayers > 1 && alive.Count <= 1)));

        public override string Status => $"Hayatta: {alive.Count}   ·   {Seconds(TimeRemaining)} sn";

        protected override bool BuildsMap => true;
        protected override void BuildMap() => BuildArena();

        public override bool BotsMindTheEdge => false; // the edge is a wall of light, handled below

        protected override void ClearMap()
        {
            ClearRibbons();
            if (root) Destroy(root.gameObject);
            root = null;
        }

        // ================= Arena (every machine) =================

        void BuildArena()
        {
            root = ArenaKit.Root("TronArena");
            ArenaKit.Box(root, "Floor", center - Vector3.up * 0.5f, new Vector3(half * 2f + 6f, 1f, half * 2f + 6f), Floor);
            var marks = new FlatMarks();
            for (float t = -half; t <= half + 0.01f; t += 10f)
            {
                marks.Add(GridLine, center + new Vector3(t, 0.02f, 0f), 0.15f, half * 2f);
                marks.Add(GridLine, center + new Vector3(0f, 0.021f, t), half * 2f, 0.15f);
            }
            marks.Build(root);
            // The edge: a glowing wall all round (deadly, like the trails), a solid one just outside that stops a car.
            var glow = ArenaKit.Fade(new Color(Edge.r, Edge.g, Edge.b, 0.75f));
            for (int s = 0; s < 4; s++)
            {
                bool alongX = s % 2 == 0;
                float sign = s < 2 ? 1f : -1f;
                Vector3 offset = alongX ? new Vector3(0f, 0f, sign * half) : new Vector3(sign * half, 0f, 0f);
                Vector3 size = alongX ? new Vector3(half * 2f, wallHeight, 0.25f) : new Vector3(0.25f, wallHeight, half * 2f);
                var wall = ArenaKit.Box(root, "EdgeLight", center + offset + Vector3.up * wallHeight * 0.5f, size, Edge, collider: false);
                wall.GetComponent<Renderer>().sharedMaterial = glow;
                Vector3 solid = alongX ? new Vector3(half * 2f + 6f, 3f, 1f) : new Vector3(1f, 3f, half * 2f + 6f);
                ArenaKit.Box(root, "EdgeWall", center + offset * ((half + 2.5f) / half) + Vector3.up * 1.5f, solid, Floor);
            }
        }

        void Update()
        {
            if (!root) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool mine = net && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            if (!mine)
            {
                if (ribbons.Count > 0) ClearRibbons();
                return;
            }
            int count = net.TrailCount;
            if (count < processed) ClearRibbons(); // a new round's trails
            for (int i = processed; i < count; i++)
            {
                var point = net.Trail(i);
                if (!ribbons.TryGetValue(point.Owner, out var ribbon)) ribbons[point.Owner] = ribbon = NewRibbon();
                ribbon.points.Add(center + point.Local);
                ribbon.breaks.Add(point.Break || ribbon.points.Count == 1);
                ribbon.dirty = true;
            }
            processed = count;
            foreach (var (owner, ribbon) in ribbons)
            {
                var player = NetworkPlayer.All.FirstOrDefault(p => p && p.Slot == owner);
                bool shown = player && player.IsInWorld;
                if (ribbon.go.activeSelf != shown) ribbon.go.SetActive(shown);
                if (player && player.Color != ribbon.color)
                {
                    ribbon.color = player.Color;
                    ArenaKit.SetColor(ribbon.material, new Color(ribbon.color.r, ribbon.color.g, ribbon.color.b, 0.78f));
                }
                if (ribbon.dirty) Rebuild(ribbon);
            }

            // This player's own warning: too slow puts the light out (the host judges; this only warns).
            var local = NetworkPlayer.Local;
            if (gm.State == GameState.Playing && local && local.IsInWorld && local.Car)
            {
                Vector3 v = local.Car.Velocity;
                v.y = 0f;
                localSlowFor = local.InputEnabled && v.magnitude < slowSpeed ? localSlowFor + Time.deltaTime : 0f;
            }
            else localSlowFor = 0f;
        }

        Ribbon NewRibbon()
        {
            var ribbon = new Ribbon { mesh = new Mesh { name = "TronTrail" }, material = ArenaKit.Fade(new Color(1f, 1f, 1f, 0.78f)) };
            ribbon.go = new GameObject("TronTrail");
            ribbon.go.transform.SetParent(root, false);
            ribbon.go.AddComponent<MeshFilter>().sharedMesh = ribbon.mesh;
            var renderer = ribbon.go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ribbon.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ribbon;
        }

        // A wall of light along the points: a quad between every two that are joined, seen from both sides.
        void Rebuild(Ribbon ribbon)
        {
            ribbon.dirty = false;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var p = ribbon.points;
            for (int i = 1; i < p.Count; i++)
            {
                if (ribbon.breaks[i]) continue;
                int v = vertices.Count;
                vertices.Add(p[i - 1]);
                vertices.Add(p[i - 1] + Vector3.up * wallHeight);
                vertices.Add(p[i] + Vector3.up * wallHeight);
                vertices.Add(p[i]);
                triangles.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3, v, v + 2, v + 1, v, v + 3, v + 2 });
            }
            ribbon.mesh.Clear();
            ribbon.mesh.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            ribbon.mesh.SetVertices(vertices);
            ribbon.mesh.SetTriangles(triangles, 0);
            ribbon.mesh.RecalculateNormals();
            ribbon.mesh.RecalculateBounds();
        }

        void ClearRibbons()
        {
            foreach (var ribbon in ribbons.Values)
            {
                if (ribbon.go) Destroy(ribbon.go);
                if (ribbon.mesh) Destroy(ribbon.mesh);
                if (ribbon.material) Destroy(ribbon.material);
            }
            ribbons.Clear();
            processed = 0;
        }

        // ================= Round (host) =================

        public override Pose GetSpawnPose(int slot)
        {
            var players = NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot).ToList();
            int count = Mathf.Max(1, players.Count);
            int rank = Mathf.Max(0, players.FindIndex(p => p.Slot == slot));
            float angle = rank / (float)count * Mathf.PI * 2f;
            Vector3 out_ = new(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            Vector3 position = center + out_ * (count == 1 ? 0f : half * 0.62f) + Vector3.up * 0.6f;
            // Facing in, turned aside a little: nobody drives head-on into the one across.
            return new Pose(position, ArenaKit.Flat(Quaternion.Euler(0f, 35f, 0f) * -out_));
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            alive.Clear();
            segments.Clear();
            grid.Clear();
            deadOwners.Clear();
            botPlans.Clear();
            playing = false;
            int rank = 0;
            foreach (var p in players.Where(p => p).OrderBy(p => p.Slot))
            {
                alive.Add(new Runner { player = p, owner = p.Slot });
                p.SetTeamColor(NetworkPlayer.SlotColors[rank % NetworkPlayer.SlotColors.Length]);
                rank++;
            }
            startingPlayers = alive.Count;
            var net = PartyModeNet.Instance;
            if (net) net.ClearTrail();
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            playStart = Time.time;
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var net = PartyModeNet.Instance;
            if (!playing || !net) return;
            for (int n = alive.Count - 1; n >= 0; n--)
            {
                var runner = alive[n];
                var p = runner.player;
                if (!p)
                {
                    alive.RemoveAt(n);
                    continue;
                }
                if (Fell(p, center.y - 8f))
                {
                    Crash(runner);
                    continue;
                }
                if (p.TeleportPending || !p.IsInWorld) continue;
                Vector3 position = p.transform.position - center;
                Vector3 forward = p.transform.forward;
                forward.y = 0f;
                forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
                Vector2 middle = new(position.x, position.z);
                Vector2 nose = middle + new Vector2(forward.x, forward.z) * noseAhead;
                Vector2 tail = middle - new Vector2(forward.x, forward.z) * tailBehind;

                // The edge, then the trails: along the nose's path since the last frame, and the car's own middle.
                bool hit = Mathf.Abs(nose.x) > half - 0.4f || Mathf.Abs(nose.y) > half - 0.4f;
                if (!hit)
                {
                    Vector2 from = runner.hasNose && (runner.lastNose - nose).sqrMagnitude < 100f ? runner.lastNose : nose;
                    hit = HitsTrail(from, nose, runner) || HitsTrail(middle, middle, runner);
                }
                runner.lastNose = nose;
                runner.hasNose = true;
                if (hit)
                {
                    Crash(runner);
                    continue;
                }

                // Lay the trail behind it (a jump of more than a few metres - a teleport - starts a new run).
                if (!runner.hasPoint) AddPoint(net, runner, tail, true);
                else
                {
                    float d = Vector2.Distance(tail, runner.lastPoint);
                    if (d >= pointSpacing) AddPoint(net, runner, tail, d > 12f);
                }

                Vector3 velocity = p.Car ? p.Car.Velocity : Vector3.zero;
                velocity.y = 0f;
                runner.slowFor = Time.time - playStart > 3f && velocity.magnitude < slowSpeed ? runner.slowFor + deltaTime : 0f;
                if (runner.slowFor > slowSeconds)
                {
                    Crash(runner);
                    continue;
                }
                p.SetModeValue(Mathf.RoundToInt(runner.seq * pointSpacing));
            }
        }

        void AddPoint(PartyModeNet net, Runner runner, Vector2 at, bool newRun)
        {
            net.AddTrailPoint(TrailPoint.At(runner.owner, new Vector3(at.x, 0f, at.y), newRun));
            if (!newRun && runner.hasPoint)
            {
                int index = segments.Count;
                segments.Add(new Segment { a = runner.lastPoint, b = at, owner = runner.owner, seq = runner.seq });
                foreach (long key in Keys(Vector2.Min(runner.lastPoint, at), Vector2.Max(runner.lastPoint, at)))
                {
                    if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<int>();
                    list.Add(index);
                }
                runner.seq++;
            }
            runner.lastPoint = at;
            runner.hasPoint = true;
        }

        static IEnumerable<long> Keys(Vector2 min, Vector2 max)
        {
            int x0 = Mathf.FloorToInt(min.x / GridCell), x1 = Mathf.FloorToInt(max.x / GridCell);
            int z0 = Mathf.FloorToInt(min.y / GridCell), z1 = Mathf.FloorToInt(max.y / GridCell);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                    yield return ((long)x << 32) ^ (uint)z;
        }

        // The segments near a box, each once (live owners only; not this runner's newest two, just laid behind it).
        void Nearby(Vector2 min, Vector2 max, Runner runner, List<int> into)
        {
            into.Clear();
            stamp++;
            if (stamps.Length < segments.Count) System.Array.Resize(ref stamps, segments.Count * 2);
            foreach (long key in Keys(min, max))
            {
                if (!grid.TryGetValue(key, out var list)) continue;
                foreach (int i in list)
                {
                    if (stamps[i] == stamp) continue;
                    stamps[i] = stamp;
                    var s = segments[i];
                    if (deadOwners.Contains(s.owner)) continue;
                    if (runner != null && s.owner == runner.owner && s.seq >= runner.seq - 2) continue;
                    into.Add(i);
                }
            }
        }

        readonly List<int> near = new();

        bool HitsTrail(Vector2 from, Vector2 to, Runner runner)
        {
            Vector2 pad = Vector2.one * (HitRadius + 0.1f);
            Nearby(Vector2.Min(from, to) - pad, Vector2.Max(from, to) + pad, runner, near);
            foreach (int i in near)
            {
                var s = segments[i];
                if (DistanceToSegment(to, s.a, s.b) < HitRadius) return true;
                if (from != to && Crosses(from, to, s.a, s.b)) return true;
            }
            return false;
        }

        static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static bool Crosses(Vector2 p, Vector2 p2, Vector2 q, Vector2 q2)
        {
            Vector2 r = p2 - p, s = q2 - q;
            float denominator = Cross(r, s);
            if (Mathf.Abs(denominator) < 1e-6f) return false;
            float t = Cross(q - p, s) / denominator, u = Cross(q - p, r) / denominator;
            return t >= 0f && t <= 1f && u >= 0f && u <= 1f;
        }

        // How far along a ray from p (direction d, normalised) until a trail or the edge, up to `reach`.
        float FreeDistance(Vector2 p, Vector2 d, float reach, Runner runner)
        {
            float best = reach;
            // The edge.
            if (d.x > 1e-4f) best = Mathf.Min(best, (half - 1f - p.x) / d.x);
            if (d.x < -1e-4f) best = Mathf.Min(best, (-half + 1f - p.x) / d.x);
            if (d.y > 1e-4f) best = Mathf.Min(best, (half - 1f - p.y) / d.y);
            if (d.y < -1e-4f) best = Mathf.Min(best, (-half + 1f - p.y) / d.y);
            Vector2 end = p + d * reach;
            Vector2 pad = Vector2.one * 2f;
            Nearby(Vector2.Min(p, end) - pad, Vector2.Max(p, end) + pad, runner, near);
            Vector2 side = new Vector2(-d.y, d.x) * 1.1f; // a car's half width either side
            foreach (int i in near)
            {
                var s = segments[i];
                foreach (Vector2 offset in new[] { Vector2.zero, side, -side })
                {
                    float t = RayHit(p + offset, d, s.a, s.b);
                    if (t >= 0f && t < best) best = t;
                }
            }
            return Mathf.Max(0f, best);
        }

        static float RayHit(Vector2 p, Vector2 d, Vector2 a, Vector2 b)
        {
            Vector2 s = b - a;
            float denominator = Cross(d, s);
            if (Mathf.Abs(denominator) < 1e-6f) return -1f;
            float t = Cross(a - p, s) / denominator, u = Cross(a - p, d) / denominator;
            return t >= 0f && u >= 0f && u <= 1f ? t : -1f;
        }

        void Crash(Runner runner)
        {
            var p = runner.player;
            alive.Remove(runner);
            deadOwners.Add(runner.owner);
            var net = PartyModeNet.Instance;
            if (net && p) net.Boom(p.transform.position + Vector3.up * 0.6f, 4f);
            if (p) p.SetInWorld(false);
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            var runner = alive.FirstOrDefault(r => r.player == player);
            if (runner != null)
            {
                alive.Remove(runner);
                deadOwners.Add(runner.owner);
            }
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            return alive.Where(r => r.player && r.player.IsInWorld).Select(r => r.player).ToList();
        }

        // ================= HUD (every machine) =================

        public override (string main, string sub) CenterText(NetworkPlayer local)
        {
            var gm = GameManager.Instance;
            if (!gm || gm.Mode != this || gm.State != GameState.Playing || !local || !local.IsInWorld) return base.CenterText(local);
            if (localSlowFor > 0.8f)
                return ("<color=#FF5A3A>YAVAŞLAMA!</color>", $"Işığın sönüyor   {Mathf.Max(0f, slowSeconds - localSlowFor):0.0} sn");
            return base.CenterText(local);
        }

        public override string DescribeForPlayer(NetworkPlayer player) =>
            player.IsInWorld ? $"İzin: {player.ModeValue} m   ·   Hiçbir duvara değme, rakiplerin önünü kes!" : "Elendin! Diğerlerini izle.";

        // ================= Bots (host) =================

        readonly Dictionary<NetworkPlayer, (BotGoal goal, float until)> botPlans = new();

        // Bots: feel ahead along a fan of headings for the one with the most room, the bolder ones leaning toward cutting
        // across the nearest rival's path; slower when the room runs short.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!playing) return BotGoal.None;
            var runner = alive.FirstOrDefault(r => r.player == bot);
            if (runner == null) return BotGoal.None;
            if (botPlans.TryGetValue(bot, out var plan) && Time.time < plan.until) return plan.goal;

            Vector3 position = bot.transform.position - center;
            Vector3 forward = bot.transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            Vector2 heading = new(forward.x, forward.z);
            Vector2 nose = new Vector2(position.x, position.z) + heading * noseAhead;
            float boldness = Aggression(bot);

            // Where to cut in: just ahead of the nearest rival.
            Vector2? cut = null;
            var rival = alive.Where(r => r != runner && r.player).OrderBy(r => (r.player.transform.position - bot.transform.position).sqrMagnitude).FirstOrDefault();
            if (rival != null)
            {
                Vector3 rp = rival.player.transform.position - center + (rival.player.Car ? rival.player.Car.Velocity : Vector3.zero) * 0.8f;
                Vector2 to = new Vector2(rp.x, rp.z) - nose;
                if (to.magnitude < 50f) cut = to.normalized;
            }

            float bestScore = float.MinValue, bestFree = 0f;
            Vector2 bestDirection = heading;
            for (int k = -6; k <= 6; k++)
            {
                float angle = k * 15f;
                Vector2 d = Rotate(heading, angle);
                float free = FreeDistance(nose, d, BotLook, runner);
                float score = free - Mathf.Abs(angle) * 0.05f;
                if (cut.HasValue) score += 10f * boldness * Mathf.Max(0f, Vector2.Dot(d, cut.Value));
                if (free < 6f) score -= 30f; // a wall right there
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDirection = d;
                    bestFree = free;
                }
            }
            Vector2 target = nose + bestDirection * 20f;
            float speed = Mathf.Clamp(bestFree * 0.7f, slowSpeed + 4f, Mathf.Lerp(18f, 26f, boldness));
            var goal = BotGoal.DriveTo(center + new Vector3(target.x, 0f, target.y), speed, boost: bestFree > 35f && boldness > 0.5f);
            botPlans[bot] = (goal, Time.time + 0.12f);
            return goal;
        }

        static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = -degrees * Mathf.Deg2Rad; // positive: to the right, as a yaw
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}

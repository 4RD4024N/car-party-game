using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using CarParty.Localization;

namespace CarParty.Modes
{
    /// <summary>Tron with cars: every car leaves a light wall; touching any wall takes you out, last car running scores. Hits are judged on the host from the car's path</summary>
    public partial class TronMode : GameMode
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
        [Tooltip("Seconds a piece of trail lasts before it is gone (its last TrailFade seconds it fades and sinks away).")]
        [SerializeField] float trailLife = 10f;
        [Header("Closing in")]
        [Tooltip("Seconds into the round before the edge starts closing in.")]
        [SerializeField] float shrinkAfter = 30f;
        [Tooltip("Seconds it takes to close in all the way.")]
        [SerializeField] float shrinkTime = 60f;
        [Tooltip("How far the edge stays from the middle at the end (m).")]
        [SerializeField] float minHalf = 25f;

        const float GridCell = 8f;
        const float TrailFade = 2f;        // s of see-through fade and sink at the end of a piece's life
        const byte ShrinkPhase = 7;        // timed phase on PartyModeNet for the edge closing in
        const float HitRadius = 0.75f;
        const float BotLook = 45f;
        // horn trail cut: no trail for CutSeconds, once per CutCooldown, plus a bit of boost
        const float CutSeconds = 3f;
        const float CutCooldown = 12f;
        const float CutBoost = 0.35f;
        internal const string CutBadge = "KESİK";
        const float BotCutRoom = 12f;      // m: a bot cuts when its whole fan is walled in closer than this

        static readonly Color Floor = new(0.03f, 0.035f, 0.06f);
        static readonly Color GridLine = new(0.05f, 0.2f, 0.27f);
        static readonly Color Edge = new(0.3f, 0.9f, 1f);

        sealed class Runner
        {
            public NetworkPlayer player;
            public int owner, seq;
            public Vector2 lastPoint, lastNose;
            public bool hasPoint, hasNose;
            public float slowFor;
            // trail cut: no-trail-until, next allowed cut, horn last frame (rising edge cuts), badge it replaces
            public float cutUntil = -1f, cutReadyAt;
            public bool prevHorn, cutShown;
            public string badgeBefore = string.Empty;
        }

        struct Segment
        {
            public Vector2 a, b;
            public int owner, seq;
            public double laidAt; // newer end's lay time: it goes when trailLife old
        }

        readonly List<Runner> alive = new();
        readonly List<Segment> segments = new();
        readonly Dictionary<long, List<int>> grid = new();
        readonly HashSet<int> deadOwners = new();
        // last ones out together (head on, or into the edge in one frame) share the round
        readonly List<NetworkPlayer> outTogether = new();
        readonly List<NetworkPlayer> outThisTick = new();
        int startingPlayers, stamp;
        int[] stamps = new int[1024];
        bool playing;
        float playStart;

        Transform root;
        sealed class Ribbon
        {
            public readonly List<Vector3> points = new();
            public readonly List<bool> breaks = new();
            public readonly List<float> laidAt = new();
            public readonly List<float> along = new();
            public GameObject go;
            public Mesh mesh;
            // live tip from the newest point to the car's tail, drawn from the car as this machine sees it: smooth growth, no network delay
            public Mesh tipMesh;
            public Vector3 lastSide = Vector3.right;
            public MeshRenderer tipRenderer;
            public Material material;
            // dirty: a new piece to show; fading: only its old end wears away
            public bool dirty, fading;
            public float fadeAt;
            public Color color;
            // the light left in it, 1: whole
            public float lit = 1f;
        }
        readonly Dictionary<int, Ribbon> ribbons = new();
        int processed;
        float localSlowFor;
        // local cut cooldown, read off the host's badge: turning to CutBadge starts it
        float localCutReadyAt;
        bool localCutSeen;

        public Vector3 Center => center;

        public override string DisplayName => Loc.T("mode.tron.name");
        public override ChaosKind Chaos => ChaosKind.Tyre;

        // trail laid by each car (ModeValue, metres); crashed cars keep it until the next round
        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            if (Players == null) yield break;
            foreach (var p in Players)
                if (p && p.ModeValue > 0) yield return ("feat.tron.trail", "featunit.tron.trail", p, p.ModeValue);
        }

        // calm on purpose: long neon-on-black rounds tire the eyes when pushed harder
        public override ScreenGrade Grade => Current.Grade ?? new ScreenGrade
        {
            Temperature = -18f, Tint = 3f, Saturation = 4f, Contrast = 8f, Exposure = -0.15f, Vignette = 0.12f,
            Filter = new Color(0.94f, 0.98f, 1.04f),
        };
        public override string Instructions =>
            Loc.T("mode.tron.rules") + (Current.TipKey is { } tip ? " " + Loc.T(tip) : string.Empty);

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (playing && (alive.Count == 0 || (startingPlayers > 1 && alive.Count <= 1)));

        /// <summary>How far the deadly edge is from the middle now: <see cref="half"/>, then closing in to minHalf.</summary>
        float EdgeHalf => Mathf.Lerp(half, minHalf, ShrinkProgress);

        float ShrinkProgress
        {
            get
            {
                var net = PartyModeNet.Instance;
                if (!net || !net.IsSpawned || net.Phase != ShrinkPhase) return 0f;
                float elapsed = shrinkAfter + shrinkTime - net.PhaseRemaining;
                return Mathf.Clamp01((elapsed - shrinkAfter) / Mathf.Max(1f, shrinkTime));
            }
        }

        bool Closing => ShrinkProgress > 0f && ShrinkProgress < 1f;

        double Now
        {
            get
            {
                var net = PartyModeNet.Instance;
                return net ? net.ServerNow : 0;
            }
        }

        protected override bool BuildsMap => true;
        protected override void BuildMap()
        {
            shownEdge = -1f;
            BuildArena();
        }

        public override bool BotsMindTheEdge => false;

        protected override void ClearMap()
        {
            ClearRibbons();
            if (root) Destroy(root.gameObject);
            root = null;
            map?.Dispose();
            if (edgeGlow) Destroy(edgeGlow);
            edgeGlow = null;
        }

        void BuildArena()
        {
            root = ArenaKit.Root("TronArena");
            Current.Build();
            if (Current.OwnEdge) return;
            Color tint = Current.EdgeColor;
            // a wall of light (Resources/Shaders/TronEdge.shader); the plain see-through glow without it
            var edgeShader = Shader.Find("CarParty/Tron Edge");
            edgeLit = edgeShader && edgeShader.isSupported;
            if (edgeLit)
            {
                edgeGlow = new Material(edgeShader) { name = "TronEdge" };
                edgeGlow.SetColor(EdgeColorId, tint);
                edgeGlow.SetFloat(EdgeBaseId, center.y);
                edgeGlow.SetFloat(EdgeHeightId, wallHeight);
            }
            else edgeGlow = ArenaKit.Fade(new Color(tint.r, tint.g, tint.b, 0.75f));
            for (int s = 0; s < 4; s++)
            {
                bool alongX = s % 2 == 0;
                float sign = s < 2 ? 1f : -1f;
                Vector3 offset = alongX ? new Vector3(0f, 0f, sign * half) : new Vector3(sign * half, 0f, 0f);
                Vector3 size = alongX ? new Vector3(half * 2f, wallHeight, 0.25f) : new Vector3(0.25f, wallHeight, half * 2f);
                var wall = ArenaKit.Box(root, "EdgeLight", center + offset + Vector3.up * wallHeight * 0.5f, size, tint, collider: false);
                wall.GetComponent<Renderer>().sharedMaterial = edgeGlow;
                edgeWalls[s] = wall.transform;
                Vector3 solid = alongX ? new Vector3(half * 2f + 6f, 3f, 1f) : new Vector3(1f, 3f, half * 2f + 6f);
                ArenaKit.LongBox(root, "EdgeWall", center + offset * ((half + 2.5f) / half) + Vector3.up * 1.5f, solid, Floor, "TronEdgeWall");
                Vector3 shellSize = alongX ? new Vector3(half * 2f + 8f, 12f, 1f) : new Vector3(1f, 12f, half * 2f + 8f);
                var shell = ArenaKit.Box(root, "Shell", center + offset * ((half + 3.5f) / half) + Vector3.up * 6f, shellSize, Floor);
                shell.GetComponent<Renderer>().enabled = false;
            }
        }

        readonly Transform[] edgeWalls = new Transform[4];
        Material edgeGlow;
        bool edgeLit;
        float shownEdge = -1f;
        static readonly int EdgeColorId = Shader.PropertyToID("_Color"), EdgeWarnId = Shader.PropertyToID("_Warn"),
            EdgeBaseId = Shader.PropertyToID("_BaseY"), EdgeHeightId = Shader.PropertyToID("_Height");

        void ShowEdge()
        {
            float edge = EdgeHalf;
            if (Current.OwnEdge)
            {
                Current.ShowEdge(edge, Closing);
                return;
            }
            if (!Mathf.Approximately(edge, shownEdge))
            {
                shownEdge = edge;
                for (int s = 0; s < 4; s++)
                {
                    if (!edgeWalls[s]) continue;
                    bool alongX = s % 2 == 0;
                    float sign = s < 2 ? 1f : -1f;
                    Vector3 offset = alongX ? new Vector3(0f, 0f, sign * edge) : new Vector3(sign * edge, 0f, 0f);
                    edgeWalls[s].position = center + offset + Vector3.up * wallHeight * 0.5f;
                    edgeWalls[s].localScale = alongX ? new Vector3(edge * 2f, wallHeight, 0.25f) : new Vector3(0.25f, wallHeight, edge * 2f);
                }
            }
            if (!edgeGlow) return;
            float warn = Closing ? 0.5f + 0.5f * Mathf.Sin(Time.time * 3f) : 0f;
            if (edgeLit)
            {
                edgeGlow.SetColor(EdgeColorId, Current.EdgeColor);
                edgeGlow.SetFloat(EdgeWarnId, warn);
                return;
            }
            var color = Color.Lerp(Current.EdgeColor, new Color(1f, 0.25f, 0.2f), warn);
            ArenaKit.SetGlow(edgeGlow, new Color(color.r, color.g, color.b, 0.75f), 1.2f);
        }

        void Update()
        {
            if (!root) return;
            ShowEdge();
            Current.Frame();
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool mine = net && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            if (!mine)
            {
                if (ribbons.Count > 0) ClearRibbons();
                return;
            }
            int count = net.TrailCount;
            if (count < processed) ClearRibbons();
            for (int i = processed; i < count; i++)
            {
                var point = net.Trail(i);
                if (!ribbons.TryGetValue(point.Owner, out var ribbon)) ribbons[point.Owner] = ribbon = NewRibbon();
                var at = center + point.Local;
                ribbon.along.Add(ribbon.points.Count > 0 ? ribbon.along[^1] + Vector3.Distance(ribbon.points[^1], at) : 0f);
                ribbon.points.Add(at);
                ribbon.breaks.Add(point.Break || ribbon.points.Count == 1);
                ribbon.laidAt.Add(point.LaidAt);
                ribbon.dirty = true;
            }
            processed = count;
            double now = Now;
            foreach (var (owner, ribbon) in ribbons)
            {
                WearAway(ribbon, now);
                NetworkPlayer player = null;
                foreach (var p in NetworkPlayer.All)
                    if (p && p.Slot == owner) { player = p; break; }
                bool shown = player && player.IsInWorld;
                if (ribbon.go.activeSelf != shown) ribbon.go.SetActive(shown);
                float lit = player && player == NetworkPlayer.Local ? OwnLight() : 1f;
                if (player && (player.Color != ribbon.color || Mathf.Abs(lit - ribbon.lit) > 0.01f))
                {
                    ribbon.color = player.Color;
                    ribbon.lit = lit;
                    var shine = new Color(ribbon.color.r * lit, ribbon.color.g * lit, ribbon.color.b * lit, ribbon.color.a);
                    if (ribbon.material.HasProperty(TrailColorId)) ribbon.material.SetColor(TrailColorId, shine);
                    else ArenaKit.SetGlow(ribbon.material, new Color(shine.r, shine.g, shine.b, 0.78f), 1.35f);
                }
                // a new piece shows at once, the old end's slow fade 30 times a second; a hidden trail waits until it shows
                if (shown && (ribbon.dirty || ribbon.fading && Time.time >= ribbon.fadeAt)) Rebuild(ribbon, now);
                UpdateTip(ribbon, shown ? player : null, gm.State == GameState.Playing);
            }

            // own warning: too slow puts the light out (the host judges)
            var local = NetworkPlayer.Local;
            if (gm.State == GameState.Playing && local && local.IsInWorld && local.Car)
            {
                Vector3 v = local.Car.Velocity;
                v.y = 0f;
                localSlowFor = local.InputEnabled && v.magnitude < slowSpeed ? localSlowFor + Time.deltaTime : 0f;
            }
            else localSlowFor = 0f;

            if (gm.State != GameState.Playing) localCutReadyAt = 0f;
            bool cutShown = local && local.Badge == CutBadge;
            if (cutShown && !localCutSeen) localCutReadyAt = Time.time + CutCooldown;
            localCutSeen = cutShown;
        }

        Ribbon NewRibbon()
        {
            if (!trailShader) trailShader = Shader.Find("CarParty/Tron Trail");
            var material = trailShader ? new Material(trailShader) { name = "TronTrail" } : ArenaKit.Fade(new Color(1f, 1f, 1f, 0.78f));
            var ribbon = new Ribbon { mesh = new Mesh { name = "TronTrail" }, material = material };
            ribbon.go = new GameObject("TronTrail");
            ribbon.go.transform.SetParent(root, false);
            ribbon.go.AddComponent<MeshFilter>().sharedMesh = ribbon.mesh;
            var renderer = ribbon.go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ribbon.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var tip = new GameObject("TronTrailTip");
            tip.transform.SetParent(ribbon.go.transform, false);
            ribbon.tipMesh = new Mesh { name = "TronTrailTip" };
            ribbon.tipMesh.MarkDynamic();
            tip.AddComponent<MeshFilter>().sharedMesh = ribbon.tipMesh;
            ribbon.tipRenderer = tip.AddComponent<MeshRenderer>();
            ribbon.tipRenderer.sharedMaterial = ribbon.material;
            ribbon.tipRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ribbon.tipRenderer.enabled = false;
            return ribbon;
        }

        static readonly int TrailColorId = Shader.PropertyToID("_Color"), HeadPosId = Shader.PropertyToID("_HeadPos");
        static Shader trailShader;

        // live tip from the newest point to the car's tail; not while cutting, before the round, or after a teleport
        void UpdateTip(Ribbon ribbon, NetworkPlayer player, bool playing)
        {
            bool laying = playing && player && player.Badge != CutBadge && ribbon.points.Count > 0;
            bool show = false;
            Vector3 from = default, to = default;
            if (laying)
            {
                from = ribbon.points[^1];
                Vector3 forward = player.transform.forward;
                forward.y = 0f;
                forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
                to = player.transform.position - forward * tailBehind;
                to.y = from.y;
                float d = Vector3.Distance(from, to);
                // remote cars are drawn slightly in the past, so the host's newest point can be ahead: no tip then
                show = d > 0.02f && d < pointSpacing * 4f && Vector3.Dot(to - from, forward) > 0f;
                // the shader's forming front follows the tail whenever a trail is laid, tip drawn or not (switching it off flashed the fresh end to full height)
                // otherwise (cut, crash, round over) it stays put so the end keeps its shape
                ribbon.material.SetVector(HeadPosId, new Vector4(to.x, to.y, to.z, 1f));
            }
            if (ribbon.tipRenderer.enabled != show) ribbon.tipRenderer.enabled = show;
            if (!show) return;
            Vector3 tipSide = Side(to - from);
            band.Clear();
            AddBand(band, from, to, ribbon.lastSide, tipSide, ribbon.along[^1], ribbon.along[^1] + Vector3.Distance(from, to),
                wallHeight, Color.white, false, false);
            band.ApplyTo(ribbon.tipMesh);
        }

        void WearAway(Ribbon ribbon, double now)
        {
            int gone = 0;
            while (gone + 1 < ribbon.points.Count && now - ribbon.laidAt[gone + 1] > trailLife) gone++;
            if (gone > 0)
            {
                ribbon.fading = true;
                ribbon.points.RemoveRange(0, gone);
                ribbon.breaks.RemoveRange(0, gone);
                ribbon.laidAt.RemoveRange(0, gone);
                ribbon.along.RemoveRange(0, gone);
                ribbon.breaks[0] = true;
            }
            if (ribbon.laidAt.Count > 1 && now - ribbon.laidAt[1] > trailLife - TrailFade) ribbon.fading = true;
        }

        float TrailLeft(double laidAt, double now) => Mathf.Clamp01((float)(trailLife - (now - laidAt)) / TrailFade);

        // a quad between every two joined points, double-sided; a dying piece is lower and fainter (vertex alpha), a gone one is left out
        void Rebuild(Ribbon ribbon, double now)
        {
            ribbon.dirty = ribbon.fading = false;
            ribbon.fadeAt = Time.time + 1f / 30f;
            var p = ribbon.points;
            // per-point sideways direction: mean of the pieces either side, so the band bends instead of splitting
            sides.Clear();
            for (int i = 0; i < p.Count; i++)
            {
                bool joinedBack = i > 0 && !ribbon.breaks[i];
                bool joinedOn = i + 1 < p.Count && !ribbon.breaks[i + 1];
                Vector3 dir = (joinedOn ? (p[i + 1] - p[i]).normalized : Vector3.zero) + (joinedBack ? (p[i] - p[i - 1]).normalized : Vector3.zero);
                sides.Add(Side(dir));
            }
            ribbon.lastSide = p.Count > 0 ? sides[^1] : Vector3.right;

            band.Clear();
            for (int i = 1; i < p.Count; i++)
            {
                if (ribbon.breaks[i]) continue;
                float left = TrailLeft(ribbon.laidAt[i], now);
                if (left <= 0.01f) continue;
                // closed ends where a run starts or stops before a gap, not at the newest end
                bool capStart = ribbon.breaks[i - 1] || i == 1;
                bool capEnd = i + 1 < p.Count && ribbon.breaks[i + 1];
                AddBand(band, p[i - 1], p[i], sides[i - 1], sides[i], ribbon.along[i - 1], ribbon.along[i],
                    wallHeight * left, new Color(1f, 1f, 1f, left), capStart, capEnd);
            }
            band.ApplyTo(ribbon.mesh);
        }


        const float TrailThickness = 0.3f;

        sealed class BandMesh
        {
            public readonly List<Vector3> vertices = new();
            public readonly List<Color> colors = new();
            public readonly List<Vector2> uvs = new();   // x: metres along, y: up the side or across the top
            public readonly List<Vector2> faces = new(); // x: 0 side or end, 1 top
            public readonly List<int> triangles = new();

            public void Clear()
            {
                vertices.Clear(); colors.Clear(); uvs.Clear(); faces.Clear(); triangles.Clear();
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, float face, Color color)
            {
                int v = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
                for (int k = 0; k < 4; k++) { colors.Add(color); faces.Add(new Vector2(face, 0f)); }
                triangles.Add(v); triangles.Add(v + 1); triangles.Add(v + 2);
                triangles.Add(v); triangles.Add(v + 2); triangles.Add(v + 3);
            }

            public void ApplyTo(Mesh mesh)
            {
                mesh.Clear();
                mesh.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetUVs(0, uvs);
                mesh.SetUVs(1, faces);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                var bounds = mesh.bounds;
                bounds.Expand(new Vector3(0f, 0.6f, 0f)); // the shader waves the top
                mesh.bounds = bounds;
            }
        }

        readonly BandMesh band = new();
        readonly List<Vector3> sides = new();

        static Vector3 Side(Vector3 along)
        {
            along.y = 0f;
            return along.sqrMagnitude < 1e-6f ? Vector3.right : Vector3.Cross(Vector3.up, along.normalized);
        }

        // one piece of band a to b (sa, sb: sideways dirs), cut into TrailWaveStep steps so the shader can wave the top
        // drawn double-sided with a depth pre-pass, so winding doesn't matter
        const float TrailWaveStep = 0.5f;

        static void AddBand(BandMesh m, Vector3 a, Vector3 b, Vector3 sa, Vector3 sb, float ua, float ub, float height,
            Color color, bool capStart, bool capEnd)
        {
            float w = TrailThickness * 0.5f;
            Vector3 up = Vector3.up * height;
            int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(a, b) / TrailWaveStep), 1, 32);
            Vector3 p0 = a, s0 = sa;
            float u0 = ua;
            for (int k = 1; k <= steps; k++)
            {
                float f = k / (float)steps;
                Vector3 p1 = Vector3.Lerp(a, b, f);
                Vector3 s1 = Vector3.Lerp(sa, sb, f);
                s1 = s1.sqrMagnitude > 1e-6f ? s1.normalized : sb;
                float u1 = Mathf.Lerp(ua, ub, f);
                Vector3 al = p0 - s0 * w, ar = p0 + s0 * w, bl = p1 - s1 * w, br = p1 + s1 * w;
                m.Quad(al, al + up, bl + up, bl, new(u0, 0f), new(u0, 1f), new(u1, 1f), new(u1, 0f), 0f, color);
                m.Quad(ar, ar + up, br + up, br, new(u0, 0f), new(u0, 1f), new(u1, 1f), new(u1, 0f), 0f, color);
                m.Quad(al + up, ar + up, br + up, bl + up, new(u0, 0f), new(u0, 1f), new(u1, 1f), new(u1, 0f), 1f, color);
                p0 = p1; s0 = s1; u0 = u1;
            }
            Vector3 cl = a - sa * w, cr = a + sa * w, el = b - sb * w, er = b + sb * w;
            if (capStart) m.Quad(cl, cl + up, cr + up, cr, new(ua, 0f), new(ua, 1f), new(ua, 1f), new(ua, 0f), 0f, color);
            if (capEnd) m.Quad(el, el + up, er + up, er, new(ub, 0f), new(ub, 1f), new(ub, 1f), new(ub, 0f), 0f, color);
        }

        void ClearRibbons()
        {
            foreach (var ribbon in ribbons.Values)
            {
                if (ribbon.go) Destroy(ribbon.go);
                if (ribbon.mesh) Destroy(ribbon.mesh);
                if (ribbon.tipMesh) Destroy(ribbon.tipMesh);
                if (ribbon.material) Destroy(ribbon.material);
            }
            ribbons.Clear();
            processed = 0;
        }

        public override Pose GetSpawnPose(int slot)
        {
            var players = NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot).ToList();
            int count = Mathf.Max(1, players.Count);
            int rank = Mathf.Max(0, players.FindIndex(p => p.Slot == slot));
            // obstacle arenas turn the starts clear of them
            if (Current.SpawnPose(rank, count) is { } own) return own;
            float angle = rank / (float)count * Mathf.PI * 2f;
            Vector3 out_ = new(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            Vector3 position = center + out_ * (count == 1 ? 0f : half * 0.62f) + Vector3.up * 0.6f;
            // facing in, turned aside a bit: nobody drives head-on at the car opposite
            return new Pose(position, ArenaKit.Flat(Quaternion.Euler(0f, 35f, 0f) * -out_));
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            alive.Clear();
            segments.Clear();
            grid.Clear();
            deadOwners.Clear();
            outTogether.Clear();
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
            if (net)
            {
                net.ClearTrail();
                net.SetPhase(0, 0f);
            }
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            playStart = Time.time;
            var net = PartyModeNet.Instance;
            if (net) net.SetPhase(ShrinkPhase, shrinkAfter + shrinkTime);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var net = PartyModeNet.Instance;
            if (!playing || !net) return;
            outThisTick.Clear();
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

                // edge, then trails: along the nose's path since last frame, and the car's middle
                float edge = EdgeHalf;
                bool hit = PastEdge(nose, edge - 0.4f) || HitsObstacle(nose, middle);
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

                // trail cut: horn rising edge (bots ask via GetBotGoal); no trail while cutting, the next point starts a new run
                bool horn = p.InputState.Horn;
                if (horn && !runner.prevHorn && !p.IsBot) TryCut(runner);
                runner.prevHorn = horn;
                bool cutting = Time.time < runner.cutUntil;
                if (!cutting && runner.cutShown) EndCut(runner);

                // lay the trail; a jump over a few metres (teleport) starts a new run
                if (cutting) runner.hasPoint = false;
                else if (!runner.hasPoint) AddPoint(net, runner, tail, true);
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
            if (alive.Count == 0 && startingPlayers > 1 && outThisTick.Count > 0 && outTogether.Count == 0)
                outTogether.AddRange(outThisTick);
        }

        void AddPoint(PartyModeNet net, Runner runner, Vector2 at, bool newRun)
        {
            double now = net.ServerNow;
            net.AddTrailPoint(TrailPoint.At(runner.owner, new Vector3(at.x, 0f, at.y), newRun, now));
            if (!newRun && runner.hasPoint)
            {
                int index = segments.Count;
                segments.Add(new Segment { a = runner.lastPoint, b = at, owner = runner.owner, seq = runner.seq, laidAt = now });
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

        /// <summary>Host: cuts this runner's trail if allowed (cooldown). True when it did.</summary>
        bool TryCut(Runner runner)
        {
            var p = runner.player;
            if (!playing || !p || Time.time < runner.cutReadyAt) return false;
            runner.cutReadyAt = Time.time + CutCooldown;
            runner.cutUntil = Time.time + CutSeconds;
            if (!runner.cutShown) runner.badgeBefore = p.Badge;
            runner.cutShown = true;
            p.SetBadge(CutBadge);
            p.AddBoost(CutBoost);
            Debug.Log($"[CarParty] Tron: {p.DisplayName} cut their trail for {CutSeconds:0} s.");
            return true;
        }

        // host: cut over (or runner out), the replaced badge goes back
        void EndCut(Runner runner)
        {
            if (!runner.cutShown) return;
            runner.cutShown = false;
            if (runner.player) runner.player.SetBadge(runner.badgeBefore);
        }

        static IEnumerable<long> Keys(Vector2 min, Vector2 max)
        {
            int x0 = Mathf.FloorToInt(min.x / GridCell), x1 = Mathf.FloorToInt(max.x / GridCell);
            int z0 = Mathf.FloorToInt(min.y / GridCell), z1 = Mathf.FloorToInt(max.y / GridCell);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                    yield return ((long)x << 32) ^ (uint)z;
        }

        // segments near a box, each once (live owners only, not the runner's newest two)
        void Nearby(Vector2 min, Vector2 max, Runner runner, List<int> into)
        {
            into.Clear();
            stamp++;
            double now = Now;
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
                    if (now - s.laidAt > trailLife) continue;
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

        /// <summary>Bots: the fastest a car gets here (boosting), so a piece counted gone by then is gone at any speed</summary>
        const float BotFastest = 30f;
        const float FadeMargin = 0.8f;

        // free distance along a ray from p (d normalised) to a trail or the edge, up to reach; trail that sinks before the car arrives doesn't count
        float FreeDistance(Vector2 p, Vector2 d, float reach, Runner runner)
        {
            double now = Now;
            float best = reach;
            // edge where it is now, a bit inside while it closes in
            float edge = EdgeHalf - (Closing ? 4f : 0f);
            best = RayFree(p, d, edge - 1f, best);
            Vector2 end = p + d * reach;
            Vector2 pad = Vector2.one * 2f;
            Nearby(Vector2.Min(p, end) - pad, Vector2.Max(p, end) + pad, runner, near);
            Vector2 side = new Vector2(-d.y, d.x) * 1.1f;
            foreach (int i in near)
            {
                var s = segments[i];
                foreach (Vector2 offset in new[] { Vector2.zero, side, -side })
                {
                    float t = RayHit(p + offset, d, s.a, s.b);
                    if (t < 0f || t >= best) continue;
                    if (now - s.laidAt + t / BotFastest > trailLife - FadeMargin) continue;
                    best = t;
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
            EndCut(runner);
            alive.Remove(runner);
            deadOwners.Add(runner.owner);
            if (p) outThisTick.Add(p);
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
            var net = PartyModeNet.Instance;
            if (net) net.SetPhase(0, 0f);
            foreach (var runner in alive) EndCut(runner);
            var winners = alive.Where(r => r.player && r.player.IsInWorld).Select(r => r.player).ToList();
            return winners.Count > 0 ? winners : outTogether.Where(p => p).ToList();
        }


        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudFell = new();

        public override HudArchetype HudLayout => HudArchetype.Elimination;
        public override string HudMetricKey => "hud.metric.trail";

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            hudFell.Clear();
            hud.ObserveFalls(hudFell);
            if (!quiet) RaceHudKit.RaiseFalls(hudFell, HudIcon.Trail);
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            hud.EliminationRow(ref entry);
            entry.Kind = HudValueKind.Metres;
            entry.Value = player.ModeValue;
            if (player.Badge == CutBadge) entry.Badge = HudIcon.Trail;
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = "map.tron." + Arena;
            into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.derby.left", Value = RaceHudKit.Standing, Team = -1 });
            if (Closing) into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.tron.closing"));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            hud.EliminationPlate(local, into);
            if (local && local.IsInWorld) into.Sub = new HudText("hud.tron.trail", local.ModeValue);
        }

        public override void FillHudSlots(NetworkPlayer local, List<HudSlot> into)
        {
            if (!local || !local.IsInWorld) return;
            var cut = HudSlot.Make(HudIcon.Trail, "Horn", "hud.tron.cut");
            bool cutting = local.Badge == CutBadge;
            float cooling = localCutReadyAt - Time.time;
            cut.Cooldown = cutting ? 0f : Mathf.Clamp01(cooling / CutCooldown);
            cut.Lit = cutting || cooling <= 0f;
            into.Add(cut);
            if (PlainHud || localSlowFor <= 0.3f) return; // the ring by the car, and the trail's own light
            var slow = HudSlot.Make(HudIcon.Speed, null, "hud.tron.slow");
            slow.Cooldown = Mathf.Clamp01(1f - localSlowFor / Mathf.Max(0.1f, slowSeconds));
            into.Add(slow);
        }

        /// <summary>The own trail as it goes out for driving too slow: darker, and beating harder the nearer the end.</summary>
        float OwnLight()
        {
            float out01 = Mathf.InverseLerp(0.3f, slowSeconds, localSlowFor);
            if (out01 <= 0f) return 1f;
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(8f, 20f, out01)) * GraphicsOptions.Shake.Value;
            return Mathf.Lerp(1f, 0.12f + 0.3f * beat, Mathf.Clamp01(out01 * 1.6f));
        }

        public override void FillHudSigns(NetworkPlayer local, List<HudSign> into)
        {
            if (!local || !local.IsInWorld || localSlowFor <= 0.3f) return;
            into.Add(new HudSign { Icon = HudIcon.Speed, Own = true, Look = HudSignLook.Danger, Share = 1f - localSlowFor / Mathf.Max(0.1f, slowSeconds), Words = "hud.sign.fast" });
        }

        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            if (!local || !local.IsInWorld || localSlowFor <= 0.8f) return default;
            return (new HudText("hud.tron.slow.big"), new HudText("hud.tron.slow.sub", Mathf.Ceil(Mathf.Max(0f, slowSeconds - localSlowFor) * 10f) / 10f));
        }

        readonly Dictionary<NetworkPlayer, (BotGoal goal, float until)> botPlans = new();

        // bots feel ahead along a fan of headings for the most room, bolder ones lean toward cutting across the nearest rival; slower when room runs short
        public override bool BotsUseGrid => false;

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

            // cut in across the nearest rival's way where it will be, only when level or ahead (from behind it's a chase into its trail)
            Vector2? cut = null;
            var rival = alive.Where(r => r != runner && r.player).OrderBy(r => (r.player.transform.position - bot.transform.position).sqrMagnitude).FirstOrDefault();
            if (rival != null)
            {
                Vector3 rivalAt = rival.player.transform.position;
                Vector3 velocity = rival.player.Car ? rival.player.Car.Velocity : Vector3.zero;
                float gap = Vector3.Distance(rivalAt, bot.transform.position);
                float ownSpeed = Mathf.Max(6f, bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f);
                Vector3 rp = rivalAt - center + velocity * Mathf.Clamp(gap / ownSpeed + 0.6f, 0.8f, 2.5f);
                Vector2 to = new Vector2(rp.x, rp.z) - nose;
                bool level = Vector3.Dot(rival.player.transform.forward, bot.transform.position - rivalAt) > -4f;
                if (to.magnitude < 50f && level) cut = to.normalized;
            }

            // near the edge, more so while it closes in: head for the middle, running along it leaves no way out
            float edge = EdgeHalf;
            float room = RoomToEdge(nose, edge);
            float pull = Mathf.InverseLerp(Closing ? 30f : 14f, 4f, room) * (Closing ? 16f : 8f);
            Vector2 inward = nose.sqrMagnitude > 1f ? -nose.normalized : heading;

            float bestScore = float.MinValue, bestFree = 0f, mostRoom = 0f;
            Vector2 bestDirection = heading;
            for (int k = -6; k <= 6; k++)
            {
                float angle = k * 15f;
                Vector2 d = Rotate(heading, angle);
                float free = FreeDistance(nose, d, BotLook, runner);
                mostRoom = Mathf.Max(mostRoom, free);
                float score = free - Mathf.Abs(angle) * 0.05f;
                score += pull * Vector2.Dot(d, inward);
                if (cut.HasValue) score += 18f * boldness * Mathf.Max(0f, Vector2.Dot(d, cut.Value));
                if (free < 6f) score -= 30f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDirection = d;
                    bestFree = free;
                }
            }
            // walled in everywhere: cut the trail (same rule as the horn) and drive straight on through the gap
            if (mostRoom < BotCutRoom) TryCut(runner);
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

using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The metro arena's moving parts (BombMode.Arena.Metro.cs builds them and hands them over), on every machine:
    /// <list type="bullet">
    /// <item>The trains: the host books one through a trench as the arena hazard (<see cref="TrainKind"/>: A = trench
    /// sign, direction, speed); every machine reads it off <see cref="PartyModeNet.Hazard"/> and runs the same timetable
    /// on the server clock - 3 s of bells, flashing lights, gates down and the drawbridges up, then the train (a
    /// kinematic solid) from one tunnel to the other, then the bridges down. Each trench remembers its own train, so
    /// one still finishing is not cut off when the next is booked for the other.</item>
    /// <item>The host throws whoever is in the train's lane out onto the platform ahead of it (and puts anyone still in
    /// its way, or riding it, there outright): nobody is crushed.</item>
    /// <item>Looks only: split-flap boards flipping, escalator steps, pigeons that take off when a car comes close.</item>
    /// </list>
    /// </summary>
    public class BombMetroRig : MonoBehaviour
    {
        /// <summary>The arena hazard's kind for a train (a value the shared hazard view does not draw).</summary>
        public const byte TrainKind = 183;
        public const float WarnSeconds = 3f;
        const float TrainHalf = 20f;
        /// <summary>From the middle to a train's middle when it is just inside its tunnel.</summary>
        public const float Run = 92f;
        /// <summary>Where a train waits (far inside a tunnel), from the middle along X.</summary>
        public const float ParkX = 130f;
        const float LaneHalf = 2.5f, LaneMid = 27.5f, DeckUp = 84f, ArmUp = 82f;
        const float RaiseFrom = -2.2f, RaiseFor = 1.2f, LowerFor = 1.4f;

        /// <summary>Seconds a train takes from one tunnel to the other.</summary>
        public static float PassSeconds(float speed) => 2f * Run / Mathf.Max(1f, speed);

        sealed class Trench
        {
            public int sign;
            public Rigidbody train;
            public Renderer[] looks;
            public float laneZ, trainY;
            public readonly List<(Rigidbody body, Quaternion rest)> decks = new();
            public readonly List<(Transform arm, Quaternion down)> arms = new();
            public readonly List<Renderer> lamps = new();
            public readonly List<Vector3> bells = new();
            public readonly List<(Renderer red, Renderer green, Vector3 at)> portals = new();
            public readonly List<Light> glows = new();
            // The train booked for it.
            public ushort id;
            public bool booked;
            public double startsAt;
            public float duration, speed;
            public int dir;
            public float lastT = float.NegativeInfinity, nextBell, nextClank;
            // Host: who was thrown out by this train already.
            public readonly HashSet<NetworkPlayer> thrown = new();
        }

        readonly Trench[] trenches = { new() { sign = 1 }, new() { sign = -1 } };
        Vector3 center;
        Material lampOn, lampOff, greenOn;

        Trench Of(int sign) => trenches[sign > 0 ? 0 : 1];

        public void Begin(Vector3 middle)
        {
            center = middle;
            lampOn = ArenaKit.Glow(new Color(1f, 0.12f, 0.06f), 4f);
            lampOff = ArenaKit.Lit(new Color(0.25f, 0.05f, 0.04f));
            greenOn = ArenaKit.Glow(new Color(0.2f, 1f, 0.35f), 3f);
        }

        // ================= Built by the arena =================

        public void AddTrain(int sign, Rigidbody body, float laneZ, float y)
        {
            var t = Of(sign);
            t.train = body;
            t.laneZ = laneZ;
            t.trainY = y;
            t.looks = body.GetComponentsInChildren<Renderer>();
            ShowTrain(t, false);
        }

        public void AddDeck(int sign, Transform pivot, GameObject deck)
        {
            var body = pivot.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            Of(sign).decks.Add((body, pivot.rotation));
        }

        public void AddCrossingSignal(int sign, Vector3 bell, List<Vector3> lamps, Transform arm)
        {
            var t = Of(sign);
            t.bells.Add(bell);
            foreach (var at in lamps) t.lamps.Add(Bulb(at, 0.22f, lampOff));
            t.arms.Add((arm, arm.rotation));
            arm.rotation = arm.rotation * Quaternion.Euler(-ArmUp, 0f, 0f);
            if (t.glows.Count < 3)
            {
                var light = new GameObject("CrossingGlow").AddComponent<Light>();
                light.transform.SetParent(transform, false);
                light.transform.position = bell + Vector3.up * 0.6f;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.15f, 0.08f);
                light.range = 14f;
                light.intensity = 0f;
                light.shadows = LightShadows.None;
                light.enabled = false;
                t.glows.Add(light);
            }
        }

        public void AddPortal(int sign, Transform model, Vector3 face, Quaternion turn, bool mirror)
        {
            var m = Matrix4x4.TRS(face, turn, mirror ? new Vector3(1f, 1f, -1f) : Vector3.one);
            Vector3 red = m.MultiplyPoint3x4(new Vector3(0.34f, 5.75f, -0.85f));
            Vector3 green = m.MultiplyPoint3x4(new Vector3(0.34f, 5.05f, -0.85f));
            Of(sign).portals.Add((Bulb(red, 0.4f, lampOff), Bulb(green, 0.4f, greenOn), face));
        }

        Renderer Bulb(Vector3 at, float size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Lamp";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            go.transform.localScale = Vector3.one * size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        // ---------- Escalators ----------

        sealed class Escalator
        {
            public Vector3 a, b;
            public float dir;
            public Transform[] steps;
        }

        readonly List<Escalator> escalators = new();

        public void AddEscalator(Vector3 low, Vector3 high, float dir, Transform parent)
        {
            var e = new Escalator { a = low, b = high, dir = dir, steps = new Transform[16] };
            var turn = Quaternion.LookRotation(high - low, Vector3.up);
            for (int i = 0; i < e.steps.Length; i++)
            {
                var step = ArenaKit.Box(parent, "EscalatorStep", low, new Vector3(1.0f, 0.05f, 0.42f), new Color(0.71f, 0.74f, 0.77f), turn, collider: false);
                step.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                e.steps[i] = step.transform;
            }
            escalators.Add(e);
        }

        // ---------- Boards ----------

        sealed class Board
        {
            public readonly List<TextMesh[]> rows = new(); // per face: four rows
            public readonly List<TextMesh> clocks = new();
            public readonly List<Transform[]> flaps = new();
            public readonly string[] shown = new string[4];
            public readonly float[] flipAt = { -9f, -9f, -9f, -9f };
            public readonly string[] pending = new string[4];
            public float next;
            public int offset;
        }

        readonly List<Board> boards = new();
        static readonly string[] Destinations =
        {
            "KADIKÖY", "TAKSİM", "KIZILAY", "ÜSKÜDAR", "BEŞİKTAŞ", "ULUS", "BORNOVA", "HALKAPINAR", "AŞTİ", "OTOGAR", "HAVALİMANI",
            "SAHİL", "STADYUM", "ÜNİVERSİTE", "LİMAN", "ÇARŞI",
        };
        static readonly Color Amber = new(1f, 0.7f, 0.15f);

        public void AddBoard(Vector3 middle, Quaternion turn, bool twoFaced, Transform parent)
        {
            var board = new Board { next = Random.Range(1f, 5f), offset = Random.Range(0, Destinations.Length) };
            foreach (float side in twoFaced ? new[] { 1f, -1f } : new[] { 1f })
            {
                // The face toward local +z (side 1) or -z: a viewer there looks back across it.
                var face = turn * Quaternion.Euler(0f, side > 0 ? 180f : 0f, 0f);
                Vector3 Local(float x, float y) => middle + turn * new Vector3(side > 0 ? -x : x, y, side * 0.222f);
                var rows = new TextMesh[4];
                var flaps = new Transform[4];
                for (int r = 0; r < 4; r++)
                {
                    float y = -0.75f + 0.13f + (3 - r) * 0.27f + 0.11f;
                    rows[r] = ArenaKit.Label(parent, "BoardRow", Local(-2.78f, y), face, "", 0.033f, Amber);
                    rows[r].anchor = TextAnchor.MiddleLeft;
                    rows[r].alignment = TextAlignment.Left;
                    var flap = ArenaKit.Box(parent, "Flap", Local(0f, y) + turn * new Vector3(0f, 0f, side * 0.01f), new Vector3(5.72f, 0.21f, 0.015f),
                        new Color(0.16f, 0.16f, 0.18f), turn, collider: false);
                    flap.GetComponent<Renderer>().enabled = false;
                    flap.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    flaps[r] = flap.transform;
                }
                var title = ArenaKit.LabelKey(parent, "BoardTitle", Local(-2.78f, -0.75f + 1.315f), face, "sign.metro.departures", 0.026f, new Color(0.08f, 0.08f, 0.1f));
                title.anchor = TextAnchor.MiddleLeft;
                var clock = ArenaKit.Label(parent, "BoardClock", Local(2.35f, -0.75f + 1.315f), face, "", 0.026f, new Color(0.08f, 0.08f, 0.1f));
                board.rows.Add(rows);
                board.flaps.Add(flaps);
                board.clocks.Add(clock);
            }
            boards.Add(board);
        }

        // ---------- The glass roof ----------

        public void BuildGlassRoof(Transform parent, float girderY)
        {
            // Over the girders' top chords (the girder model's: 0.45 + 4.1 (1 - (z/72)^2) + 0.41 over its foot).
            const int nz = 24;
            float[] xs = { -72f, -64f, -48f, -32f, -16f, 0f, 16f, 32f, 48f, 64f, 72f };
            float Top(float z) => girderY + 0.45f + 4.1f * (1f - (z / 72f) * (z / 72f)) + 0.45f;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i < xs.Length - 1; i++)
                for (int k = 0; k < nz; k++)
                {
                    float z0 = -71f + 142f * k / nz, z1 = -71f + 142f * (k + 1) / nz;
                    int f = vertices.Count;
                    vertices.Add(center + new Vector3(xs[i], Top(z0), z0));
                    vertices.Add(center + new Vector3(xs[i + 1], Top(z0), z0));
                    vertices.Add(center + new Vector3(xs[i + 1], Top(z1), z1));
                    vertices.Add(center + new Vector3(xs[i], Top(z1), z1));
                    // Both ways round: seen from under it and from over it.
                    triangles.AddRange(new[] { f, f + 2, f + 1, f, f + 3, f + 2, f, f + 1, f + 2, f, f + 2, f + 3 });
                }
            var mesh = new Mesh { name = "MetroGlass" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var glass = new GameObject("GlassRoof");
            glass.transform.SetParent(parent, false);
            glass.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = glass.AddComponent<MeshRenderer>();
            r.sharedMaterial = ArenaKit.Fade(new Color(0.55f, 0.75f, 0.95f, 0.13f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Glazing bars across the bays.
            var steel = new Color(0.19f, 0.28f, 0.36f);
            for (int k = 0; k <= nz; k++)
            {
                float z = -71f + 142f * k / nz;
                var bar = ArenaKit.Box(parent, "GlazingBar", center + new Vector3(0f, Top(z) - 0.08f, z), new Vector3(144f, 0.14f, 0.14f), steel, collider: false);
                bar.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // ---------- Pigeons ----------

        sealed class Pigeon
        {
            public Transform body;
            public Vector3 home, at, from, to;
            public float yaw, flyStart, flyTime, until, nextHop, peck;
            public int state; // 0 on the ground, 1 flying, 2 perched
        }

        readonly List<Pigeon> pigeons = new();
        readonly List<Vector3> perches = new();

        public void AddPigeons(Vector3 home, int count, Transform parent)
        {
            for (int i = 0; i < count; i++)
            {
                var holder = new GameObject("Pigeon").transform;
                holder.SetParent(parent, false);
                holder.localScale = Vector3.one * 1.5f;
                var model = ArenaKit.Model(holder, "BombMetroPigeon");
                if (model) model.transform.localPosition = new Vector3(0f, 0.146f, 0f);
                else
                {
                    var blob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(blob.GetComponent<Collider>());
                    blob.transform.SetParent(holder, false);
                    blob.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                    blob.transform.localScale = new Vector3(0.17f, 0.2f, 0.36f);
                    blob.GetComponent<Renderer>().sharedMaterial = ArenaKit.Lit(new Color(0.56f, 0.58f, 0.61f));
                }
                Vector2 spot = Random.insideUnitCircle * 3f;
                var p = new Pigeon { body = holder, home = home, at = home + new Vector3(spot.x, 0f, spot.y), yaw = Random.Range(0f, 360f), nextHop = Random.Range(1f, 4f) };
                pigeons.Add(p);
            }
        }

        public void AddPerch(Vector3 at) => perches.Add(at);

        // ================= Every frame =================

        void Update()
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool round = net && net.IsSpawned && gm && gm.IsSpawned && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            double now = net ? net.ServerNow : 0;
            if (round)
            {
                var h = net.Hazard;
                if (h.Kind == TrainKind)
                {
                    var t = Of(h.A.x > 0f ? 1 : -1);
                    if (!t.booked || t.id != h.Id)
                    {
                        t.booked = true;
                        t.id = h.Id;
                        t.startsAt = h.StartsAt;
                        t.duration = h.Duration;
                        t.dir = h.A.y >= 0f ? 1 : -1;
                        t.speed = h.A.z;
                        t.thrown.Clear();
                        t.lastT = float.NegativeInfinity;
                    }
                }
            }
            else
                foreach (var t in trenches) t.booked = false;

            foreach (var t in trenches) Signals(t, Clock(t, now));
            Escalators();
            Boards(now);
            Pigeons();
        }

        // Seconds since this trench's train left its tunnel (negative in the warning), or a long way off with none.
        static float Clock(Trench t, double now) => t.booked ? (float)(now - t.startsAt) : -1000f;

        void Signals(Trench t, float s)
        {
            bool warn = s >= -WarnSeconds && s <= t.duration + 0.5f;
            bool on = warn && Mathf.Repeat(Time.time * 2.5f, 1f) < 0.5f;
            for (int i = 0; i < t.lamps.Count; i++)
            {
                bool lit = warn && ((i / 2) % 2 == 0 ? on : !on);
                var m = lit ? lampOn : lampOff;
                if (t.lamps[i] && t.lamps[i].sharedMaterial != m) t.lamps[i].sharedMaterial = m;
            }
            foreach (var g in t.glows)
            {
                g.enabled = warn;
                g.intensity = on ? 6f : 1.5f;
            }
            bool stop = t.booked && s >= -WarnSeconds && s <= t.duration;
            foreach (var (red, green, _) in t.portals)
            {
                if (red) red.sharedMaterial = stop ? lampOn : lampOff;
                if (green) green.enabled = !stop;
            }
            // Gates: down over the first 0.8 s of the warning, up once the bridges are down again.
            float down;
            if (s < -WarnSeconds) down = 0f;
            else if (s < -WarnSeconds + 0.8f) down = (s + WarnSeconds) / 0.8f;
            else if (s < t.duration + LowerFor) down = 1f;
            else down = 1f - Mathf.Clamp01((s - t.duration - LowerFor) / 1f);
            foreach (var (arm, rest) in t.arms)
                if (arm) arm.rotation = rest * Quaternion.Euler(-ArmUp * (1f - Smooth(down)), 0f, 0f);

            // Bells through the warning, from the crossing nearest the listener; the horn as it leaves the tunnel; the
            // wheels' clatter on the way through.
            var cam = Camera.main;
            Vector3 ear = cam ? cam.transform.position : center;
            if (warn && s < 0.6f && Time.time >= t.nextBell && t.bells.Count > 0)
            {
                t.nextBell = Time.time + 0.5f;
                Vector3 best = t.bells[0];
                foreach (var b in t.bells)
                    if ((b - ear).sqrMagnitude < (best - ear).sqrMagnitude) best = b;
                SoundBank.PlayAt(SoundBank.Ding, best, 0.75f);
            }
            if (t.lastT < 0f && s >= 0f && s < 1f)
                SoundBank.PlayBig(SoundBank.TrainHorn, center + new Vector3(-t.dir * 70f, 0f, t.laneZ - center.z), 1f, 25f, 300f);
            float x = TrainX(t, s);
            if (s > 0f && s < t.duration && Mathf.Abs(x) < 85f && Time.time >= t.nextClank)
            {
                t.nextClank = Time.time + 0.32f;
                SoundBank.PlayAt(SoundBank.Clank, new Vector3(center.x + x, t.trainY, t.laneZ), 0.3f);
            }
            t.lastT = s;
        }

        static float Smooth(float u)
        {
            u = Mathf.Clamp01(u);
            return u * u * (3f - 2f * u);
        }

        // The train's middle along X (from the arena's middle) at this time.
        static float TrainX(Trench t, float s)
        {
            if (!t.booked || s < 0f || s > t.duration) return ParkX;
            return -t.dir * Run + t.dir * t.speed * s;
        }

        static float DeckAngle(Trench t, float s)
        {
            if (!t.booked) return 0f;
            if (s < RaiseFrom) return 0f;
            if (s < RaiseFrom + RaiseFor) return DeckUp * Smooth((s - RaiseFrom) / RaiseFor);
            if (s < t.duration) return DeckUp;
            if (s < t.duration + LowerFor) return DeckUp * (1f - Smooth((s - t.duration) / LowerFor));
            return 0f;
        }

        // ================= Physics: trains, bridges, the host's shove =================

        void FixedUpdate()
        {
            var net = PartyModeNet.Instance;
            double now = net ? net.ServerNow : 0;
            bool host = NetworkManager.Singleton && NetworkManager.Singleton.IsServer;
            foreach (var t in trenches)
            {
                float s = Clock(t, now);
                if (t.train)
                {
                    float x = TrainX(t, s);
                    var target = new Vector3(center.x + x, t.trainY, t.laneZ);
                    if ((t.train.position - target).sqrMagnitude > 25f) t.train.position = target;
                    else t.train.MovePosition(target);
                    bool visible = Mathf.Abs(x) < 70f + TrainHalf + 0.5f;
                    ShowTrain(t, visible);
                }
                float angle = DeckAngle(t, s);
                foreach (var (body, rest) in t.decks)
                    if (body) body.MoveRotation(rest * Quaternion.Euler(-angle, 0f, 0f));
                if (host && t.booked && s >= -0.3f && s <= t.duration) Shove(t, TrainX(t, Mathf.Max(0f, s)));
            }
        }

        void ShowTrain(Trench t, bool shown)
        {
            if (t.looks == null) return;
            foreach (var r in t.looks)
            {
                if (!r) continue;
                // The plain box shows only where no model dressed it.
                bool want = shown && (r.name != "TrainBody" || r.transform.childCount == 0);
                if (r.enabled != want) r.enabled = want;
            }
        }

        // Host: anyone in the train's lane (or on it) ahead of it is thrown out onto the platform beside the lane; anyone
        // still in its way when it arrives, or riding it, is put there outright.
        void Shove(Trench t, float trainX)
        {
            Vector3 outward = new(0f, 0f, t.sign);
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.IsInWorld || p.TeleportPending) continue;
                Vector3 local = p.transform.position - center;
                float dz = Mathf.Abs(local.z - t.sign * LaneMid);
                // Down in the lane (a car in the car lane beside it is clear of it), or up on the train's roof.
                bool inTrench = local.y < -1.2f && local.y > -6f && dz < 2.8f;
                bool onRoof = local.y > 0.8f && local.y < 3.2f && dz < 1.7f;
                if (!inTrench && !onRoof) continue;
                float rel = (local.x - trainX) * t.dir;  // + ahead of the train's middle
                float ahead = rel - TrainHalf;
                if (inTrench && ahead > 0f && ahead < 10f && !t.thrown.Contains(p))
                {
                    t.thrown.Add(p);
                    // From the hall side of the lane and a little behind: up and out over the outer edge.
                    Vector3 blast = p.transform.position - outward * 3f - new Vector3(t.dir, 0f, 0f) * 1.5f;
                    blast.y = p.transform.position.y - 0.5f;
                    Blasts.Strike(p, blast, 7.5f, 10f, 0.15f);
                    p.PlayHitEverywhere(p.transform.position + Vector3.up, 6f);
                    continue;
                }
                if (ahead < 1.5f && rel > -TrainHalf - 1.5f)
                {
                    float x = Mathf.Clamp(local.x, -64f, 64f);
                    foreach (float cx in new[] { -40f, 0f, 40f })
                        if (Mathf.Abs(x - cx) < 7.5f) x = cx + (x >= cx ? 7.5f : -7.5f);
                    Vector3 spot = center + new Vector3(x, 0.8f, t.sign * 33.2f);
                    p.Teleport(spot, Quaternion.LookRotation(new Vector3(t.dir, 0f, 0f)));
                    p.PlayHitEverywhere(spot + Vector3.up, 6f);
                }
            }
        }

        // ================= Looks =================

        void Escalators()
        {
            foreach (var e in escalators)
            {
                float length = Vector3.Distance(e.a, e.b);
                float phase = Time.time * 0.55f / Mathf.Max(1f, length) * e.dir;
                for (int i = 0; i < e.steps.Length; i++)
                {
                    if (!e.steps[i]) continue;
                    float f = Mathf.Repeat(i / (float)e.steps.Length + phase, 1f);
                    e.steps[i].position = Vector3.Lerp(e.a, e.b, f);
                }
            }
        }

        void Boards(double now)
        {
            int minutes = 23 * 60 + 48 + (int)(Time.time / 20f);
            string clock = $"{(minutes / 60) % 24:00}:{minutes % 60:00}";
            foreach (var b in boards)
            {
                // Row 0 is the next train: a warning while one is coming, else the north and south lines' next stops.
                string first = null;
                foreach (var t in trenches)
                {
                    float s = Clock(t, now);
                    if (s >= -WarnSeconds && s <= t.duration) first = t.sign > 0 ? "KUZEY HATTI   TREN GELİYOR!" : "GÜNEY HATTI   TREN GELİYOR!";
                }
                if (Time.time >= b.next)
                {
                    b.next = Time.time + Random.Range(5f, 9f);
                    b.offset = (b.offset + 1) % Destinations.Length;
                }
                for (int r = 0; r < 4; r++)
                {
                    string want = r == 0 && first != null ? first
                        : $"{Destinations[(b.offset + r * 3) % Destinations.Length],-12}   {(r + b.offset) % 9 + 1} dk";
                    if (want != b.pending[r])
                    {
                        b.pending[r] = want;
                        b.flipAt[r] = Time.time + r * 0.08f;
                    }
                    float u = (Time.time - b.flipAt[r]) / 0.45f;
                    bool flipping = u >= 0f && u < 1f;
                    if (u >= 0.5f && b.shown[r] != b.pending[r])
                    {
                        b.shown[r] = b.pending[r];
                        foreach (var face in b.rows)
                            if (face[r]) face[r].text = b.shown[r];
                    }
                    foreach (var flaps in b.flaps)
                    {
                        var flap = flaps[r];
                        if (!flap) continue;
                        var rend = flap.GetComponent<Renderer>();
                        if (rend.enabled != flipping) rend.enabled = flipping;
                        if (flipping) flap.localScale = new Vector3(5.72f, 0.21f * Mathf.Abs(Mathf.Cos(u * Mathf.PI * 4f)) + 0.01f, 0.015f);
                    }
                }
                foreach (var c in b.clocks)
                    if (c && c.text != clock) c.text = clock;
            }
        }

        float nextLook;
        readonly List<Vector3> cars = new();

        void Pigeons()
        {
            if (pigeons.Count == 0) return;
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 0.2f;
                cars.Clear();
                foreach (var p in NetworkPlayer.All)
                    if (p && p.IsInWorld) cars.Add(p.transform.position);
            }
            foreach (var p in pigeons)
            {
                if (!p.body) continue;
                switch (p.state)
                {
                    case 0:
                        if (Near(p.at, 8f) && perches.Count > 0)
                        {
                            Fly(p, perches[Random.Range(0, perches.Count)] + new Vector3(Random.Range(-1.5f, 1.5f), 0f, Random.Range(-1.5f, 1.5f)));
                            break;
                        }
                        if (Time.time >= p.nextHop)
                        {
                            p.nextHop = Time.time + Random.Range(1.5f, 4.5f);
                            p.yaw += Random.Range(-70f, 70f);
                            Vector3 hop = Quaternion.Euler(0f, p.yaw, 0f) * Vector3.forward * Random.Range(0.2f, 0.6f);
                            Vector3 next = p.at + hop;
                            if ((next - p.home).sqrMagnitude < 25f) p.at = next;
                            p.peck = Time.time;
                        }
                        float since = Time.time - p.peck;
                        float pitch = since > 0.6f && since < 1.4f ? Mathf.Sin((since - 0.6f) * Mathf.PI * 2.5f) * 35f : 0f;
                        p.body.SetPositionAndRotation(p.at, Quaternion.Euler(Mathf.Max(0f, pitch), p.yaw, 0f));
                        break;
                    case 1:
                        float u = (Time.time - p.flyStart) / p.flyTime;
                        if (u >= 1f)
                        {
                            p.at = p.to;
                            p.state = p.to.y > p.home.y + 1f ? 2 : 0;
                            p.until = Time.time + Random.Range(7f, 14f);
                            p.body.localScale = Vector3.one * 1.5f;
                            break;
                        }
                        Vector3 at = Vector3.Lerp(p.from, p.to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 3f;
                        p.body.SetPositionAndRotation(at, Quaternion.Euler(-10f, p.yaw, 0f));
                        float flap = Mathf.Sin(Time.time * 40f);
                        p.body.localScale = new Vector3(1.5f + flap * 0.6f, 1.5f - flap * 0.2f, 1.5f);
                        break;
                    default:
                        p.body.SetPositionAndRotation(p.at, Quaternion.Euler(0f, p.yaw, 0f));
                        if (Time.time >= p.until && !Near(p.home, 10f))
                        {
                            Vector2 spot = Random.insideUnitCircle * 3f;
                            Fly(p, p.home + new Vector3(spot.x, 0f, spot.y));
                        }
                        break;
                }
            }
        }

        bool Near(Vector3 at, float reach)
        {
            foreach (var c in cars)
                if ((c - at).sqrMagnitude < reach * reach) return true;
            return false;
        }

        static void Fly(Pigeon p, Vector3 to)
        {
            p.from = p.at;
            p.to = to;
            p.state = 1;
            p.flyStart = Time.time;
            p.flyTime = Mathf.Max(0.8f, Vector3.Distance(p.from, to) / 8f);
            Vector3 d = to - p.from;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) p.yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }
    }
}

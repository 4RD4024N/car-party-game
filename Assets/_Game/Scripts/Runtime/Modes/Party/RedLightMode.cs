using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Red light, green light with cars: a long walled road in the sky (a straight strip or another arena's own route, see
    /// the .Arenas part), a giant traffic light over the finish and a watcher beyond it. On green everyone races for the finish; amber warns that red is coming; on red nobody may
    /// move. A car still moving once red has properly started (a short grace for braking and for the network) is struck
    /// by a beam and sent back to the start, and so is one creeping on slowly over one red. Now and then an amber turns
    /// back to green (a fake-out). Hay bales on the way make you steer. The first car over the finish scores;
    /// the others get a little longer to come in, and if nobody makes it the one furthest along wins.
    /// <para>
    /// The light is the host's (<see cref="PartyModeNet.SetPhase"/>); whether a car moved is judged on the host from
    /// the speed it sees (the owner's own for its cars, the replicated motion for the others).
    /// </para>
    /// </summary>
    public partial class RedLightMode : GameMode
    {
        [Header("Strip")]
        [SerializeField] Vector3 center = new(-2600f, 300f, -1400f);
        [SerializeField] int lanes = 8;
        [SerializeField] float laneWidth = 5f;
        [SerializeField] float length = 360f;

        [Header("Light")]
        [SerializeField] Vector2 greenSeconds = new(2.2f, 6f);
        [SerializeField] float amberSeconds = 1.5f;
        [SerializeField] Vector2 redSeconds = new(2.5f, 4.5f);
        [Tooltip("Seconds into red before moving counts (braking, the network's delay).")]
        [SerializeField] float grace = 0.4f;
        [Tooltip("Moving faster than this on red (m/s) for a moment is caught.")]
        [SerializeField] float stillSpeed = 1.6f;
        [Tooltip("Rolling further than this (m) over one red, however slowly, is caught too: no creeping up on red.")]
        [SerializeField] float creepDistance = 1.8f;
        [Tooltip("The chance that an amber turns back to green instead of red (never twice in a row).")]
        [SerializeField, Range(0f, 1f)] float fakeOutChance = 0.25f;
        [SerializeField] float caughtStall = 1.4f;
        [Tooltip("Seconds the others get to finish once the first car is in.")]
        [SerializeField] float afterFirst = 15f;

        public const int Idle = 0, Green = 1, Amber = 2, Red = 3;

        /// <summary>The phase's pick on a green that came straight after an amber (the watcher only pretended).</summary>
        const int FakeOut = 1;

        static readonly Color Asphalt = new(0.2f, 0.2f, 0.23f);
        static readonly Color Paint = new(0.93f, 0.93f, 0.9f);
        static readonly Color Wall = new(0.84f, 0.3f, 0.42f);
        static readonly Color Straw = new(0.86f, 0.72f, 0.36f);
        static readonly Color Housing = new(0.12f, 0.12f, 0.14f);
        static readonly Color GreenLamp = new(0.25f, 1f, 0.4f);
        static readonly Color AmberLamp = new(1f, 0.78f, 0.15f);
        static readonly Color RedLamp = new(1f, 0.18f, 0.12f);

        float HalfWidth => lanes * laneWidth * 0.5f;
        // The last yellow quarter line each car has passed (0: none yet): where it is put back when caught.
        readonly Dictionary<NetworkPlayer, int> reachedQuarter = new();
        float HalfLength => length * 0.5f;

        // Host
        readonly List<NetworkPlayer> finished = new();
        readonly Dictionary<NetworkPlayer, float> movingFor = new();
        readonly Dictionary<NetworkPlayer, float> stalledUntil = new();
        readonly Dictionary<NetworkPlayer, int> caughtCount = new();
        // Where each car stood when the watcher started looking this red: rolling far from it is moving, however slowly.
        readonly Dictionary<NetworkPlayer, Vector3> redAnchor = new();
        float phaseEndsAt, phaseStartedAt;
        int phase;
        bool playing, lastAmberFaked;

        // Every machine
        Transform root, head;
        Material[] lamps;
        Material railMaterial, eyeMaterial;
        int shownPhase = -1;
        float headYaw;

        /// <summary>A point just past the finish line, in the middle.</summary>
        public Vector3 FinishPoint => Arena switch
        {
            TulipArena => TulipFinishPoint,
            SiteArena => center + RedLightSiteDeckRoute.Point(RedLightSiteDeckRoute.Length + 8f, 0f),
            MuseumArena => MuseumRoute.FinishPoint,
            _ => center + new Vector3(0f, 0f, HalfLength + 8f),
        };

        public override string DisplayName => "KIRMIZI IŞIK";

        // A sunny playground: warm, a touch more colour.
        public override ScreenGrade Grade => Arena switch
        {
            SiteArena => SiteDeckGrade,
            MuseumArena => MuseumGrade,
            _ => new ScreenGrade { Temperature = 10f, Saturation = 10f, Contrast = 4f, Filter = Color.white },
        };
        public override string Instructions =>
            ArenaName + ": Yeşilde bas gaza, sarıda yavaşla, kırmızıda KIPIRDAMA! Kırmızıda hareket eden (yavaşça sürünen de) geçtiği son sarı çizgiye döner. Sarı bazen yeşile döner. Bitişe ilk varan kazanır.";

        // Who got over the line, and how far up the strip everyone stood at the end (ModeValue: 0..100 %, see Tick).
        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in finished)
                if (p) yield return ("Bitirici", "bitiş", p, 1f);
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p && p.ModeValue > 0))
                yield return ("Yol Alan", "% yol", p, p.ModeValue);
        }

        public override bool IsRoundOver
        {
            get
            {
                if (TimeRemaining <= 0f) return true;
                if (!playing) return false;
                var racing = (Players ?? new List<NetworkPlayer>()).Where(p => p && p.IsInWorld).ToList();
                return racing.Count > 0 && racing.All(finished.Contains);
            }
        }

        protected override bool BuildsMap => true;

        protected override void ClearMap()
        {
            if (root) Destroy(root.gameObject);
            if (lamps != null) foreach (var m in lamps) if (m) Destroy(m);
            if (railMaterial) Destroy(railMaterial);
            if (eyeMaterial) Destroy(eyeMaterial);
            root = head = null;
            lamps = null;
            shownPhase = -1;
        }

        // ================= The strip (every machine) =================

        float LaneX(int lane) => (lane + 0.5f) * laneWidth - HalfWidth;

        void BuildStrip()
        {
            root = ArenaKit.Root("RedLightStrip");
            float total = length + 70f;
            ArenaKit.Box(root, "Floor", center + new Vector3(0f, -0.5f, 5f), new Vector3(HalfWidth * 2f + 2f, 1f, total), Asphalt, art: "RedLightFloor");
            var marks = new FlatMarks();
            for (int lane = 1; lane < lanes; lane++)
                for (float z = -HalfLength; z < HalfLength; z += 10f)
                    marks.Add(Paint, center + new Vector3(lane * laneWidth - HalfWidth, 0.02f, z + 2.5f), 0.18f, 5f);
            marks.Add(Paint, center + new Vector3(0f, 0.02f, -HalfLength), HalfWidth * 2f, 0.8f);
            for (int k = 0; k < lanes * 2; k++)
                for (int row = 0; row < 2; row++)
                    marks.Add((k + row) % 2 == 0 ? Color.white : Color.black,
                        center + new Vector3((k + 0.5f) * laneWidth * 0.5f - HalfWidth, 0.03f, HalfLength + (row + 0.5f) * 1.25f), laneWidth * 0.5f, 1.25f);
            // A painted mark every quarter of the way.
            for (int q = 1; q < 4; q++)
                marks.Add(new Color(0.95f, 0.8f, 0.2f), center + new Vector3(0f, 0.025f, -HalfLength + q * length / 4f), HalfWidth * 2f, 0.4f);
            marks.Build(root);

            // Walls the whole way, a light rail on each that shows the light from anywhere on the strip.
            railMaterial = ArenaKit.Fade(GreenLamp);
            foreach (float s in new[] { -1f, 1f })
            {
                ArenaKit.Box(root, "Wall", center + new Vector3(s * (HalfWidth + 0.6f), 1.2f, 5f), new Vector3(1.2f, 2.4f, total), Wall, art: "RedLightWall");
                var rail = ArenaKit.Box(root, "LightRail", center + new Vector3(s * (HalfWidth + 0.6f), 2.55f, 5f), new Vector3(0.7f, 0.3f, total), Color.white, collider: false);
                rail.GetComponent<Renderer>().sharedMaterial = railMaterial;
            }
            ArenaKit.LongBox(root, "EndWall", center + new Vector3(0f, 1.2f, -HalfLength - 30.6f), new Vector3(HalfWidth * 2f + 2.4f, 2.4f, 1.2f), Wall, "RedLightWall");
            ArenaKit.LongBox(root, "EndWall", center + new Vector3(0f, 1.2f, HalfLength + 40.6f), new Vector3(HalfWidth * 2f + 2.4f, 2.4f, 1.2f), Wall, "RedLightWall");

            // Hay bales on the way: the same on every machine.
            var random = new System.Random(5309);
            for (int i = 0; i < 22; i++)
            {
                float x = ((float)random.NextDouble() * 2f - 1f) * (HalfWidth - 4f);
                float z = -HalfLength + 40f + (float)random.NextDouble() * (length - 70f);
                var bale = ArenaKit.Cylinder(root, "HayBale", center + new Vector3(x, 1.1f, z), 2.2f, 2.6f, Straw, collider: true, art: "RedLightHayBale");
                bale.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            }

            // The light over the finish: a gantry, a housing facing the cars, three lamps.
            float gz = HalfLength + 2f;
            foreach (float s in new[] { -1f, 1f })
                ArenaKit.Box(root, "GantryPost", center + new Vector3(s * (HalfWidth + 1.5f), 6f, gz), new Vector3(1.2f, 12f, 1.2f), Housing, art: "RedLightGantryPost");
            ArenaKit.LongBox(root, "Gantry", center + new Vector3(0f, 12.5f, gz), new Vector3(HalfWidth * 2f + 5f, 1.2f, 1.2f), Housing, "RedLightGantry");
            // Turned round: its front (the model's +Z) toward the cars coming up the strip.
            ArenaKit.Box(root, "LightHousing", center + new Vector3(0f, 19f, gz), new Vector3(5f, 13f, 2f), Housing, Quaternion.Euler(0f, 180f, 0f),
                collider: false, art: "RedLightHousing");
            lamps = new Material[3];
            Color[] off = { RedLamp, AmberLamp, GreenLamp };
            for (int k = 0; k < 3; k++)
            {
                lamps[k] = ArenaKit.Fade(off[k]);
                var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(lamp.GetComponent<Collider>());
                lamp.name = "Lamp";
                lamp.transform.SetParent(root, false);
                lamp.transform.position = center + new Vector3(0f, 23f - k * 4f, gz - 1.1f);
                lamp.transform.localScale = new Vector3(3.2f, 3.2f, 1.2f);
                var renderer = lamp.GetComponent<Renderer>();
                renderer.sharedMaterial = lamps[k];
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // The watcher beyond the finish: it turns its back on green and looks down the strip on red.
            Vector3 foot = center + new Vector3(0f, 0f, HalfLength + 70f);
            ArenaKit.Box(root, "WatcherStand", foot + Vector3.up * 1f, new Vector3(16f, 2f, 16f), Housing, art: "RedLightStand");
            var body = ArenaKit.Cylinder(root, "WatcherBody", foot + Vector3.up * 10f, 7f, 16f, new Color(0.95f, 0.55f, 0.15f), art: "RedLightWatcherBody");
            body.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // its front (the model's +Z) down the strip, to the cars
            if (!ArenaKit.HasModel("RedLightWatcherBody"))
                ArenaKit.Cylinder(root, "WatcherCollar", foot + Vector3.up * 17.6f, 8f, 1f, new Color(0.98f, 0.85f, 0.25f));
            head = new GameObject("WatcherHead").transform;
            head.SetParent(root, false);
            head.position = foot + Vector3.up * 22f;
            var skull = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(skull.GetComponent<Collider>());
            skull.transform.SetParent(head, false);
            skull.transform.localScale = Vector3.one * 8f;
            skull.GetComponent<Renderer>().sharedMaterial = ArenaKit.Lit(new Color(0.98f, 0.86f, 0.74f));
            // The modelled head (face and hair, its face down the head's -Z) where there is one; the eyes stay the game's.
            bool headModelled = ArenaKit.Dress(skull, "RedLightWatcherHead");
            var hair = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(hair.GetComponent<Collider>());
            hair.transform.SetParent(head, false);
            hair.transform.localPosition = new Vector3(0f, 1.4f, 0.9f);
            hair.transform.localScale = new Vector3(8.4f, 6.4f, 7.6f);
            hair.GetComponent<Renderer>().sharedMaterial = ArenaKit.Lit(new Color(0.1f, 0.08f, 0.07f));
            hair.GetComponent<Renderer>().enabled = !headModelled;
            eyeMaterial = ArenaKit.Fade(RedLamp);
            foreach (float s in new[] { -1f, 1f })
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(eye.GetComponent<Collider>());
                eye.transform.SetParent(head, false);
                // The face looks down -Z (at the cars) when the head is turned round to them.
                eye.transform.localPosition = new Vector3(s * 1.6f, 0.3f, -3.7f);
                eye.transform.localScale = new Vector3(1.4f, 1.6f, 0.6f);
                eye.GetComponent<Renderer>().sharedMaterial = eyeMaterial;
            }
            headYaw = 180f;
            head.rotation = Quaternion.Euler(0f, headYaw, 0f);
            Checkpoints();
        }

        // Every machine: the lamps, the rails and the watcher follow the host's light; a sound as it changes.
        void Update()
        {
            if (!root) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool mine = net && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            int now = mine && gm.State == GameState.Playing ? net.Phase : Idle;
            if (now != shownPhase)
            {
                if (shownPhase >= 0 && mine)
                {
                    if (now == Green) SoundBank.Play2D(SoundBank.Go, 0.7f);
                    else if (now == Amber) SoundBank.Play2D(SoundBank.Beep, 0.8f);
                    else if (now == Red) SoundBank.Play2D(SoundBank.Siren, 0.45f);
                }
                shownPhase = now;
                ArenaKit.SetColor(lamps[0], Lamp(RedLamp, now == Red));
                ArenaKit.SetColor(lamps[1], Lamp(AmberLamp, now == Amber));
                ArenaKit.SetColor(lamps[2], Lamp(GreenLamp, now == Green || now == Idle));
                ArenaKit.SetColor(railMaterial, now == Red ? RedLamp : now == Amber ? AmberLamp : GreenLamp);
                ArenaKit.SetColor(eyeMaterial, new Color(RedLamp.r, RedLamp.g, RedLamp.b, now == Red ? 1f : 0.15f));
            }
            // Its back to the cars on green, its face on amber (turning) and red.
            float wantYaw = now is Amber or Red ? 0f : 180f;
            headYaw = Mathf.MoveTowards(headYaw, wantYaw, (now == Amber ? 220f : 360f) * Time.deltaTime);
            if (head) head.rotation = Quaternion.Euler(0f, headYaw, 0f);
        }

        static Color Lamp(Color color, bool on) => on ? color : new Color(color.r * 0.25f, color.g * 0.25f, color.b * 0.25f, 0.9f);

        // ================= Round (host) =================

        public override Pose GetSpawnPose(int slot)
        {
            if (Arena == TulipArena) return TulipSpawnPose(slot);
            if (Arena == SiteArena) return SiteDeckSpawn(slot);
            if (Arena == MuseumArena) return MuseumRoute.SpawnPose(slot);
            int i = Mathf.Abs(slot);
            float x = LaneX(i % lanes);
            float z = -HalfLength - 6f - (i / lanes) * 7f;
            return new Pose(center + new Vector3(x, 0.6f, z), Quaternion.identity);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            finished.Clear();
            movingFor.Clear();
            stalledUntil.Clear();
            caughtCount.Clear();
            redAnchor.Clear();
            reachedQuarter.Clear();
            playing = false;
            lastAmberFaked = false;
            SetLight(Idle, 0f);
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            SetLight(Green, Random.Range(greenSeconds.y * 0.8f, greenSeconds.y * 1.2f)); // a good long first run
        }

        void SetLight(int value, float seconds, int picked = 0)
        {
            phase = value;
            phaseStartedAt = Time.time;
            phaseEndsAt = Time.time + seconds;
            var net = PartyModeNet.Instance;
            if (net) net.SetPhase(value, seconds, picked);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            if (!playing) return;
            float now = Time.time;
            if (now >= phaseEndsAt)
            {
                if (phase == Green) SetLight(Amber, amberSeconds);
                else if (phase == Amber)
                {
                    // Now and then the watcher only pretends: the amber goes back to green. Amber itself is never judged,
                    // so braking for it costs a little time and nothing more; whoever keeps the gas down gambles.
                    lastAmberFaked = !lastAmberFaked && Random.value < fakeOutChance;
                    if (lastAmberFaked) SetLight(Green, Random.Range(greenSeconds.x, greenSeconds.y), FakeOut);
                    else SetLight(Red, Random.Range(redSeconds.x, redSeconds.y));
                }
                else SetLight(Green, Random.Range(greenSeconds.x, greenSeconds.y));
            }
            bool watching = phase == Red && now - phaseStartedAt >= grace;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                if (stalledUntil.TryGetValue(p, out float until))
                {
                    if (now < until) continue;
                    stalledUntil.Remove(p);
                    p.SetInputEnabled(true);
                }
                if (p.TeleportPending || finished.Contains(p))
                {
                    redAnchor.Remove(p); // measured afresh from where it lands
                    continue;
                }
                if (OffRoute(p.transform.position))
                {
                    SendBack(p, false);
                    continue;
                }
                if (PastFinish(p))
                {
                    finished.Add(p);
                    p.SetModeValue(100);
                    if (finished.Count == 1) TimeRemaining = Mathf.Min(TimeRemaining, afterFirst);
                    continue;
                }
                p.SetModeValue(RoutePercent(p));
                int passed = RouteCheckpoint(p);
                if (passed > reachedQuarter.GetValueOrDefault(p)) reachedQuarter[p] = passed;

                if (!watching)
                {
                    movingFor[p] = 0f;
                    redAnchor.Remove(p);
                    continue;
                }
                Vector3 velocity = p.Car ? p.Car.Velocity : Vector3.zero;
                velocity.y = 0f;
                float moving = movingFor.GetValueOrDefault(p);
                moving = velocity.magnitude > stillSpeed ? moving + deltaTime : Mathf.Max(0f, moving - deltaTime * 2f);
                movingFor[p] = moving;
                // Creeping under the speed limit still adds up: a few metres over one red is moving. A little settling
                // (the last of the braking, the network's smoothing) stays well inside the allowance.
                Vector3 position = p.transform.position;
                if (!redAnchor.TryGetValue(p, out Vector3 anchor)) redAnchor[p] = anchor = position;
                Vector3 crept = position - anchor;
                crept.y = 0f;
                if (moving > 0.15f || crept.sqrMagnitude > creepDistance * creepDistance) SendBack(p, true);
            }
        }

        // Caught moving on red (a beam strikes the car) or off the strip: back to the last checkpoint it passed (the
        // yellow quarter lines; the start before the first), held there a moment.
        void SendBack(NetworkPlayer p, bool caught)
        {
            var net = PartyModeNet.Instance;
            if (caught && net) net.Splash(PartyModeNet.SplashZap, p.transform.position, 3f);
            caughtCount[p] = caughtCount.GetValueOrDefault(p) + (caught ? 1 : 0);
            movingFor[p] = 0f;
            redAnchor.Remove(p);
            int quarter = reachedQuarter.GetValueOrDefault(p);
            if (quarter > 0) PutAtCheckpoint(p, quarter);
            else PlaceAtSpawn(p);
            p.SetModeValue(Arena == MuseumArena ? RedLightMuseumLayout.CheckpointPercent(quarter) : quarter * 25);
            p.SetInputEnabled(false);
            stalledUntil[p] = Time.time + caughtStall;
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            finished.Remove(player);
            movingFor.Remove(player);
            stalledUntil.Remove(player);
            caughtCount.Remove(player);
            redAnchor.Remove(player);
            reachedQuarter.Remove(player);
            botReaction.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            foreach (var p in stalledUntil.Keys.Where(p => p)) p.SetInputEnabled(true);
            stalledUntil.Clear();
            SetLight(Idle, 0f);
            if (finished.Count > 0) return new List<NetworkPlayer> { finished[0] };
            var all = (Players ?? new List<NetworkPlayer>()).Where(p => p).ToList();
            int best = all.Count > 0 ? all.Max(p => p.ModeValue) : 0;
            return best > 0 ? all.Where(p => p.ModeValue == best).ToList() : new List<NetworkPlayer>();
        }

        // The places behind the winner: the ones in, in the order they came in, then the rest by how far down the lane.
        public override float Placing(NetworkPlayer player)
        {
            int through = finished.IndexOf(player);
            return through >= 0 ? 1000f - through : player ? player.ModeValue : 0f;
        }

        // ================= The HUD as data (every machine, replicated state only; task M-01) =================
        // How far along the route each car is, as a share, is its ModeValue (100: over the line); the light is the
        // PartyModeNet's phase; a car caught is held by the host, which every machine sees as its input going off.

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1;
        int hudLastPhase = -1;
        float hudStalledAt = -1f;

        public override HudArchetype HudLayout => HudArchetype.Race;

        /// <summary>
        /// Any machine: the light as the HUD shows it (its copy of the lamp up top, the screen's edge in its colour):
        /// <see cref="Green"/>, <see cref="Amber"/>, <see cref="Red"/>, or <see cref="Idle"/> outside a round.
        /// </summary>
        public int HudLight
        {
            get
            {
                var net = PartyModeNet.Instance;
                var gm = GameManager.Instance;
                return net && gm && gm.Mode == this && gm.State == GameState.Playing ? net.Phase : Idle;
            }
        }

        static bool Over(NetworkPlayer p) => p && p.ModeValue >= 100;

        List<NetworkPlayer> HudOrder()
        {
            if (hudOrderFrame == Time.frameCount) return hudOrder;
            hudOrderFrame = Time.frameCount;
            hudOrder.Clear();
            hudOrder.AddRange(NetworkPlayer.All.Where(Over).OrderBy(p => hud.DoneAt(p) < 0f ? float.MaxValue : hud.DoneAt(p)));
            hudOrder.AddRange(NetworkPlayer.All.Where(p => p && p.IsInWorld && !Over(p)).OrderByDescending(p => p.ModeValue));
            return hudOrder;
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            if (quiet)
            {
                hudStalledAt = -1f;
                hudLastPhase = -1;
            }
            var local = NetworkPlayer.Local;
            var net = PartyModeNet.Instance;
            // The watcher only pretended: an amber gone back to green.
            int phase = net ? net.Phase : Idle;
            if (!quiet && hudLastPhase == Amber && phase == Green && net.Pick == FakeOut && local && !Over(local))
                HudEvents.Raise(HudEvent.Center(new HudText("hud.redlight.fakeout"), new HudText("hud.redlight.fakeout.sub")));
            hudLastPhase = phase;

            bool anyOver = NetworkPlayer.All.Any(p => hud.DoneAt(p) >= 0f);
            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                bool over = Over(p);
                bool newlyOver = over && hud.DoneAt(p) < 0f;
                hud.MarkDone(p, over);
                if (newlyOver && !quiet)
                {
                    HudEvents.Raise(HudEvent.Feed(HudIcon.Finish, p));
                    if (!anyOver && p != local && local && !Over(local))
                        HudEvents.Raise(HudEvent.Center(new HudText("hud.race.firstin", player: p),
                            new HudText("hud.race.closing.sub", Mathf.Ceil(GameManager.Instance.RoundTimeRemaining))));
                    anyOver = true;
                }
                if (!hud.Stalled(p) || quiet || !p.IsInWorld) continue;
                // Caught moving on red (or off the route): back to its last checkpoint, held a moment (caughtStall).
                HudEvents.Raise(HudEvent.Feed(HudIcon.TrafficLight, p));
                if (p != local) continue;
                hudStalledAt = Time.time;
                HudEvents.Raise(HudEvent.Center(new HudText("hud.redlight.caught"), new HudText("hud.redlight.caught.sub")));
            }
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            var order = HudOrder();
            int index = order.IndexOf(player);
            if (Over(player))
            {
                entry.Rank = index + 1;
                entry.State = HudRankState.Finished;
                entry.Progress = 1f;
                float at = hud.DoneAt(player);
                if (at >= 0f)
                {
                    entry.Kind = HudValueKind.Seconds;
                    entry.Value = at;
                }
                else entry.ValueKey = "hud.state.finished";
                return entry;
            }
            if (!player.IsInWorld)
            {
                entry.State = HudRankState.Watching;
                return entry;
            }
            int first = index;
            while (first > 0 && !Over(order[first - 1]) && order[first - 1].ModeValue == player.ModeValue) first--;
            entry.Rank = first + 1;
            entry.Kind = HudValueKind.Metres;
            entry.Value = player.ModeValue / 100f * length;
            entry.Progress = Mathf.Clamp01(player.ModeValue / 100f);
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = "map.redlight." + Arena;
            var gm = GameManager.Instance;
            if (gm && NetworkPlayer.All.Any(Over))
                into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.race.closing", gm.RoundTimeRemaining));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            var order = HudOrder();
            int rank = order.IndexOf(local) + 1;
            if (Over(local))
            {
                into.Main = rank == 1 ? new HudText("hud.race.won") : new HudText("hud.race.finished", rank);
                into.Done = true;
                into.Sub = new HudText("hud.race.watch");
                return;
            }
            into.Main = new HudText("hud.race.rank", rank, order.Count);
            into.Sub = new HudText("hud.race.metresleft", Mathf.Ceil((100 - local.ModeValue) / 100f * length));
            into.Trend = hud.Trend(rank);
        }

        // Held after being caught: the stop as a slot running down (the same seconds on every machine).
        public override void FillHudSlots(NetworkPlayer local, List<HudSlot> into)
        {
            if (!local || local.InputEnabled || hudStalledAt < 0f) return;
            float left = 1f - (Time.time - hudStalledAt) / Mathf.Max(0.1f, caughtStall);
            if (left <= 0f) return;
            var slot = HudSlot.Make(HudIcon.TrafficLight, null, "hud.redlight.caught");
            slot.Cooldown = Mathf.Clamp01(left);
            into.Add(slot);
        }

        // The light itself is the lamp up top and the screen's edge (RaceHud); the middle has the moment that matters:
        // red, with the seconds it lasts, and amber's warning. Nothing once over the line.
        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            var net = PartyModeNet.Instance;
            if (!local || !net || Over(local) || HudLight == Idle) return default;
            return net.Phase switch
            {
                Red => (new HudText("hud.redlight.freeze"), new HudText("hud.redlight.freeze.sub", Mathf.Ceil(net.PhaseRemaining * 10f) / 10f)),
                Amber => (default, new HudText("hud.redlight.slow")),
                _ => default,
            };
        }

        // ================= Bots (host) =================

        readonly Dictionary<NetworkPlayer, float> botReaction = new();
        readonly HashSet<NetworkPlayer> botStopping = new();
        int botReactionPhase = -1;
        float botReactionAt;

        // Bots: race up their lane on green (the bolder ones faster), and stop on amber - after a reaction time that is
        // longer for the reckless ones, or sooner where they would not stop in time - and the reckless ones now and then
        // are still rolling when red comes.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!playing || finished.Contains(bot)) return BotGoal.None;
            if (botReactionPhase != phase)
            {
                botReactionPhase = phase;
                botReactionAt = Time.time;
                botReaction.Clear();
                botStopping.Clear();
            }
            float boldness = Aggression(bot);
            if (!botReaction.TryGetValue(bot, out float reaction))
                botReaction[bot] = reaction = (Random.Range(0.1f, 0.25f) + boldness * Random.Range(0.15f, 0.6f)) * BotDriver.ReactionScale;
            Vector3 position = bot.transform.position;
            // On amber it keeps going only while it could still stop before the watcher looks: the careful ones keep a
            // margin, the reckless ones cut it too fine (and now and then are caught).
            float speed = bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f;
            float untilWatched = phaseEndsAt - Time.time + grace;
            bool canStillStop = untilWatched > speed / 8f * Mathf.Lerp(1.4f, 0.8f, boldness);
            bool go = phase == Green || (phase == Amber && !botStopping.Contains(bot) && Time.time - botReactionAt < reaction && canStillStop);
            if (phase == Amber && !go) botStopping.Add(bot); // once braking, it stays braked for this amber
            if (!go) return BotGoal.DriveTo(position + bot.transform.forward * 0.5f, 0f);
            if (Arena == TulipArena) return TulipBotDrive(position, boldness, reaction);
            // Flat out early in the green (amber can't come yet); after that only as fast as it can still stop from
            // in the amber's time (the bold ones chance it a good deal faster).
            bool early = phase == Green && Time.time - botReactionAt < greenSeconds.x - 0.6f;
            float stoppable = 8f * Mathf.Max(0.5f, amberSeconds + grace - reaction) * Mathf.Lerp(1.1f, 1.6f, boldness);
            float pace = Mathf.Lerp(15f, 27f, boldness);
            if (Arena == SiteArena) return SiteDeckBotGoal(bot, early ? pace + 3f : Mathf.Min(pace, stoppable), early && boldness > 0.4f);
            Vector3 local = position - center;
            float x = Mathf.Clamp(local.x, -HalfWidth + 3f, HalfWidth - 3f);
            Vector3 ahead = Arena == MuseumArena ? MuseumBotAhead(bot) : center + new Vector3(x, 0f, Mathf.Min(local.z + 35f, HalfLength + 20f));
            return BotGoal.DriveTo(ahead, early ? pace + 3f : Mathf.Min(pace, stoppable), boost: early && boldness > 0.4f).AvoidingCars();
        }
    }
}

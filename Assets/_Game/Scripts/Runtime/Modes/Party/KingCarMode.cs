using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The king's car: two teams, Kırmızı and Mavi (sizes set in the room, <see cref="MatchRules.KingRed"/>), each with a
    /// king - one of its cars, crowned, a different one every round. Any car touching the other team's king catches it
    /// and wins the round for its team; the rest of each team guards its own king and hunts the other. Each king starts in
    /// its castle at one end of a courtyard of hedges and walls. When the time runs out with both kings free, nobody
    /// scores. A king handles better than the rest (more grip, a sharper turn) to dodge with; a king who leaves hands
    /// the crown to a team-mate, and only a team with nobody left loses that way. Everyone's line tells how far off the
    /// other king is (the king's also the nearest enemy).
    /// <para>
    /// Teams and kings are badges, which every machine sees: the crowns over the kings are each machine's own.
    /// </para>
    /// </summary>
    public class KingCarMode : GameMode
    {
        public const string RedBadge = "KIRMIZI", BlueBadge = "MAVİ", KingSuffix = " KRAL";

        [Header("Courtyard")]
        [SerializeField] Vector3 center = new(-2400f, 300f, 1300f);

        [Header("Rules")]
        [Tooltip("How close (m) a car's hull must come to the enemy king's to catch it: a touch.")]
        [SerializeField] float catchReach = 0.4f;

        const float HalfX = 60f, HalfZ = 85f;
        static readonly Color32 Red = new(215, 40, 30, 255), Blue = new(35, 80, 230, 255);
        static readonly Color Stone = new(0.55f, 0.52f, 0.47f);
        static readonly Color Grass = new(0.3f, 0.48f, 0.22f);
        static readonly Color Hedge = new(0.18f, 0.36f, 0.16f);
        static readonly Color Gold = new(1f, 0.8f, 0.2f);

        Transform root;

        // Host
        readonly HashSet<NetworkPlayer> red = new();
        NetworkPlayer redKing, blueKing;
        NetworkPlayer catcher; // who caught the other king this round, for the match's titles
        int roundNumber;
        int winner; // 0 none yet, 1 Kırmızı, 2 Mavi
        bool playing, bothKings;

        // Every machine: the crowns.
        readonly Dictionary<NetworkPlayer, GameObject> crowns = new();

        public override string DisplayName => "KRAL ARABASI";
        public override bool PlaysInTeams => true;
        public override string Instructions => "Kralını koru, karşı takımın kralına dokun! Taçlı araba kraldır; kralı yakalanan takım kaybeder.";
        public override bool IsRoundOver => TimeRemaining <= 0f || winner != 0 || (playing && bothKings && (!redKing || !blueKing));

        public override string Status => winner switch
        {
            1 => "Mavi kral yakalandı! KIRMIZI kazandı",
            2 => "Kırmızı kral yakalandı! MAVİ kazandı",
            _ => $"Kralını koru, onlarınkini yakala   ·   {Seconds(TimeRemaining)} sn",
        };

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            if (catcher) yield return ("Kral Avcısı", "yakalama", catcher, 1f);
        }

        protected override bool BuildsMap => true;
        protected override void BuildMap() => BuildCourtyard();

        protected override void ClearMap()
        {
            foreach (var crown in crowns.Values) if (crown) Destroy(crown);
            crowns.Clear();
            if (root) Destroy(root.gameObject);
            root = null;
            navigation = null;
        }

        // ================= Bot roads =================

        BotNavGraph navigation;

        // Points round the walls and hedges: in each castle, through its gate, round its outside, the gaps in the
        // hedge rows and either side of the statue and the flank walls. Built once the courtyard stands.
        public override BotNavGraph Navigation
        {
            get
            {
                if (navigation != null || !root) return navigation;
                Physics.SyncTransforms();
                var points = new List<Vector3> { At(-25f, 0f, 0.5f), At(25f, 0f, 0.5f), At(-50f, 0f, 0.5f), At(50f, 0f, 0.5f) };
                foreach (float s in new[] { -1f, 1f })
                {
                    foreach (var (x, z) in new[]
                             {
                                 (0f, 74f), (-12f, 70f), (12f, 70f), (-12f, 79f), (12f, 79f), // inside the castle
                                 (0f, 66f), (0f, 56f), // the gate, in and out
                                 (-30f, 56f), (30f, 56f), (-40f, 74f), (40f, 74f), (-50f, 45f), (50f, 45f), // round its outside
                                 (-15f, 30f), (15f, 30f), (0f, 30f), (0f, 42f), (-50f, 20f), (50f, 20f), // the hedge rows' gap
                                 (-18f, 12f), (18f, 12f), (0f, 20f), // round the middle hedge
                             })
                        points.Add(At(x, s * z, 0.5f));
                }
                return navigation = new BotNavGraph(points);
            }
        }

        // ================= Roles =================

        public static bool IsRed(NetworkPlayer p) => p && p.Badge.StartsWith(RedBadge);
        public static bool IsBlue(NetworkPlayer p) => p && p.Badge.StartsWith(BlueBadge);
        public static bool IsKing(NetworkPlayer p) => p && p.Badge.EndsWith(KingSuffix);
        static bool SameTeam(NetworkPlayer a, NetworkPlayer b) => (IsRed(a) && IsRed(b)) || (IsBlue(a) && IsBlue(b));

        // ================= The courtyard (every machine) =================

        Vector3 At(float x, float z, float y = 0f) => center + new Vector3(x, y, z);

        void BuildCourtyard()
        {
            root = ArenaKit.Root("KingCourtyard");
            ArenaKit.Box(root, "Floor", At(0f, 0f, -0.5f), new Vector3(HalfX * 2f + 4f, 1f, HalfZ * 2f + 4f), Grass, art: "KingFloor");
            // The outer wall.
            Wall(At(-HalfX - 0.75f, 0f), HalfZ * 2f + 3f, true);
            Wall(At(HalfX + 0.75f, 0f), HalfZ * 2f + 3f, true);
            Wall(At(0f, -HalfZ - 0.75f), HalfX * 2f + 3f, false);
            Wall(At(0f, HalfZ + 0.75f), HalfX * 2f + 3f, false);

            // A castle at each end: side walls, a front wall with a gate, a tower at each front corner, banners.
            foreach (float s in new[] { -1f, 1f })
            {
                float front = s * (HalfZ - 23f), back = s * HalfZ;
                Wall(At(-20f, (front + back) * 0.5f), 23f, true);
                Wall(At(20f, (front + back) * 0.5f), 23f, true);
                Wall(At(-13.5f, front), 13f, false);
                Wall(At(13.5f, front), 13f, false);
                foreach (float x in new[] { -20f, 20f })
                    ArenaKit.Box(root, "Tower", At(x, front, 6f), new Vector3(6f, 12f, 6f), Stone, art: "KingTower");
                ArenaKit.Box(root, "Gate", At(0f, front, 7f), new Vector3(14f, 2f, 2f), Stone, Quaternion.LookRotation(new Vector3(0f, 0f, -s)),
                    collider: false, art: "KingGate");
                string banner = s < 0f ? "KingBannerRed" : "KingBannerBlue";
                Color color = s < 0f ? (Color)Red : Blue;
                foreach (float x in new[] { -10f, 10f })
                    ArenaKit.Box(root, "Banner", At(x, front - s * 0.9f, 3.5f), new Vector3(2f, 4f, 0.2f), color,
                        Quaternion.LookRotation(new Vector3(0f, 0f, -s)), collider: false, art: banner);
                ArenaKit.Box(root, "Throne", At(0f, back - s * 4f, 1.25f), new Vector3(3f, 2.5f, 2f), Gold, Quaternion.LookRotation(new Vector3(0f, 0f, -s)),
                    art: "KingThrone");
            }

            // The field between: rows of hedges with gaps, low walls on the flanks, a statue in the middle.
            foreach (float z in new[] { -30f, 30f })
                foreach (float x in new[] { -40f, 40f })
                    HedgeRow(At(x, z), 26f, false);
            foreach (float z in new[] { -12f, 12f })
                HedgeRow(At(0f, z), 16f, false);
            foreach (float x in new[] { -38f, 38f })
                Wall(At(x, 0f), 22f, true, 2.4f);
            ArenaKit.Box(root, "Statue", At(0f, 0f, 3f), new Vector3(3f, 6f, 3f), Stone, art: "KingStatue");
            foreach (var (x, z) in new[] { (-25f, -50f), (25f, -50f), (-25f, 50f), (25f, 50f), (-50f, -12f), (50f, 12f) })
                ArenaKit.Box(root, "Pillar", At(x, z, 2f), new Vector3(1.4f, 4f, 1.4f), Stone, art: "KingPillar");
        }

        void Wall(Vector3 middle, float length, bool alongZ, float height = 6f)
        {
            var size = new Vector3(1.5f, height, length);
            var turn = alongZ ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            ArenaKit.Box(root, "Wall", middle + Vector3.up * height * 0.5f, size, Stone, turn, art: "KingWall");
        }

        void HedgeRow(Vector3 middle, float length, bool alongZ)
        {
            var turn = alongZ ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            ArenaKit.Box(root, "Hedge", middle + Vector3.up * 1f, new Vector3(1.5f, 2f, length), Hedge, turn, art: "KingHedge");
        }

        // Every machine: a crown over each king.
        void Update()
        {
            if (!root) return;
            var gm = GameManager.Instance;
            bool round = gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            foreach (var p in NetworkPlayer.All)
            {
                bool want = round && IsKing(p) && p.IsInWorld;
                crowns.TryGetValue(p, out var crown);
                if (want && !crown) crowns[p] = Crown(p);
                else if (!want && crown)
                {
                    Destroy(crown);
                    crowns.Remove(p);
                }
                else if (want) crown.transform.localRotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
            }
            foreach (var gone in crowns.Keys.Where(k => !k).ToList()) crowns.Remove(gone);
        }

        static GameObject Crown(NetworkPlayer p)
        {
            var crown = new GameObject("KingCrown");
            crown.transform.SetParent(p.transform, false);
            crown.transform.localPosition = Vector3.up * 2.4f;
            if (!ArenaKit.Model(crown.transform, "KingCrown"))
            {
                ArenaKit.Cylinder(crown.transform, "CrownBand", crown.transform.position + Vector3.up * 0.25f, 1.2f, 0.5f, Gold);
                for (int i = 0; i < 5; i++)
                {
                    var turn = Quaternion.Euler(0f, i * 72f, 0f);
                    ArenaKit.Box(crown.transform, "CrownPoint", crown.transform.position + Vector3.up * 0.7f + turn * Vector3.forward * 0.5f,
                        new Vector3(0.22f, 0.5f, 0.22f), Gold, turn * Quaternion.Euler(45f, 0f, 0f), collider: false);
                }
            }
            foreach (var r in crown.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return crown;
        }

        // ================= Round (host) =================

        public override void PrepareRound()
        {
            var players = NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot).ToList();
            int size = GameManager.Instance ? GameManager.Instance.Rules.KingRedCount(players.Count) : (players.Count + 1) / 2;
            red.Clear();
            foreach (var p in Teams.FirstTeam(players, size)) red.Add(p);
            var reds = players.Where(p => red.Contains(p)).ToList();
            var blues = players.Where(p => !red.Contains(p)).ToList();
            redKing = reds.Count > 0 ? reds[roundNumber % reds.Count] : null;
            blueKing = blues.Count > 0 ? blues[roundNumber % blues.Count] : null;
            roundNumber++;
        }

        public override Pose GetSpawnPose(int slot)
        {
            var player = NetworkPlayer.All.FirstOrDefault(p => p.Slot == slot);
            bool isRed = player ? red.Contains(player) : slot % 2 == 0;
            float s = isRed ? -1f : 1f;
            var facing = Quaternion.LookRotation(new Vector3(0f, 0f, -s));
            if (player && (player == redKing || player == blueKing))
                return new Pose(At(0f, s * (HalfZ - 12f), 0.6f), facing);
            var team = NetworkPlayer.All.Where(p => p && red.Contains(p) == isRed && p != redKing && p != blueKing);
            int index = player ? Teams.IndexInTeam(team, player) : Mathf.Abs(slot);
            float x = (index % 6 - 2.5f) * 6f;
            float z = s * (HalfZ - 30f - (index / 6) * 7f);
            return new Pose(At(x, z, 0.6f), facing);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            winner = 0;
            catcher = null;
            playing = false;
            bothKings = redKing && blueKing;
            foreach (var p in players)
            {
                if (!p) continue;
                bool isRed = red.Contains(p);
                bool king = p == redKing || p == blueKing;
                p.SetBadge((isRed ? RedBadge : BlueBadge) + (king ? KingSuffix : string.Empty));
                p.SetTeamColor(isRed ? Red : Blue);
                p.SetHandlingBoost(king);
            }
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            NetworkPlayer.CarsCollided += OnCarsCollided;
        }

        void OnDisable() => NetworkPlayer.CarsCollided -= OnCarsCollided;

        void OnCarsCollided(NetworkPlayer victim, NetworkPlayer by, float byInto, float victimInto)
        {
            var gm = GameManager.Instance;
            if (!playing || winner != 0 || !gm || gm.Mode != this || gm.State != GameState.Playing) return;
            Touched(victim, by);
        }

        // A touch between two cars of different teams: a king touched is caught (the faster of two kings is the catcher).
        void Touched(NetworkPlayer a, NetworkPlayer b)
        {
            if (!a || !b || SameTeam(a, b) || winner != 0) return;
            bool aKing = a == redKing || a == blueKing, bKing = b == redKing || b == blueKing;
            if (!aKing && !bKing) return;
            NetworkPlayer caught = aKing && bKing ? Slower(a, b) : aKing ? a : b;
            catcher = caught == a ? b : a;
            winner = caught == redKing ? 2 : 1;
            caught.PlayHitEverywhere(caught.transform.position + Vector3.up, 20f);
        }

        static NetworkPlayer Slower(NetworkPlayer a, NetworkPlayer b)
        {
            float sa = a.Car ? Mathf.Abs(a.Car.ForwardSpeed) : 0f, sb = b.Car ? Mathf.Abs(b.Car.ForwardSpeed) : 0f;
            return sa <= sb ? a : b;
        }

        static readonly Collider[] Near = new Collider[24];

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            if (!playing || winner != 0) return;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || p.TeleportPending) continue;
                if (p.transform.position.y < center.y - 10f) PlaceAtSpawn(p);
            }
            // A touch on a king, from the host's own view (the crash reports cover the hard hits).
            foreach (var king in new[] { redKing, blueKing })
            {
                if (!king || !king.IsInWorld) continue;
                if (!king.Car) continue;
                // The king's whole body (roof and all), a little grown.
                var (middle, extents, rotation) = king.Car.BodyBox(catchReach);
                int count = Physics.OverlapBoxNonAlloc(middle, extents, Near, rotation, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var body = Near[i].attachedRigidbody;
                    var other = body ? body.GetComponent<NetworkPlayer>() : null;
                    if (other && other != king && other.IsInWorld && !SameTeam(other, king)) Touched(king, other);
                }
            }
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (!playing || !player.IsInWorld) return;
            var position = player.transform.position;
            player.Teleport(new Vector3(position.x, center.y + 0.8f, position.z), ArenaKit.Flat(player.transform.forward));
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            bool wasRed = red.Contains(player);
            red.Remove(player);
            if (player == redKing) redKing = NewKing(wasRed, player);
            if (player == blueKing) blueKing = NewKing(wasRed, player);
        }

        // A king left: the crown goes to the team-mate nearest its castle (nobody left: null, and the team loses).
        NetworkPlayer NewKing(bool isRed, NetworkPlayer gone)
        {
            if (Players == null || winner != 0) return null;
            Vector3 castle = At(0f, (isRed ? -1f : 1f) * (HalfZ - 12f));
            var heir = Players.Where(p => p && p != gone && p.IsInWorld && red.Contains(p) == isRed)
                .OrderBy(p => (p.transform.position - castle).sqrMagnitude).FirstOrDefault();
            if (!heir) return null;
            heir.SetBadge((isRed ? RedBadge : BlueBadge) + KingSuffix);
            heir.SetHandlingBoost(true);
            return heir;
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            var all = (Players ?? new List<NetworkPlayer>()).Where(p => p).ToList();
            // A king who left with nobody to take the crown loses it for its team.
            if (winner == 0 && bothKings && TimeRemaining > 0f)
            {
                if (!redKing && blueKing) winner = 2;
                else if (!blueKing && redKing) winner = 1;
            }
            var winners = winner == 1 ? all.Where(p => red.Contains(p)).ToList()
                : winner == 2 ? all.Where(p => !red.Contains(p)).ToList()
                : new List<NetworkPlayer>();
            foreach (var p in all)
            {
                p.SetBadge(string.Empty);
                p.SetTeamColor();
                p.SetHandlingBoost(false);
            }
            return winners;
        }

        // ================= Bots =================

        // A king runs from the enemies near it, where there is room and toward its guards, keeping to its own half. The
        // rest share the work by the moment: every enemy that comes within reach of their king is met by the free
        // team-mate nearest it (of two or more, one always keeps attacking), one of three or more waits by the king as
        // its escort, and the others go for the enemy king.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!playing || winner != 0) return BotGoal.None;
            bool isRed = red.Contains(bot);
            var ownKing = isRed ? redKing : blueKing;
            var enemyKing = isRed ? blueKing : redKing;
            var enemies = Players.Where(p => p && p.IsInWorld && red.Contains(p) != isRed).ToList();
            Vector3 position = bot.transform.position;
            if (bot == ownKing) return KingRuns(bot, isRed, enemies);

            var team = Players.Where(p => p && p.IsInWorld && red.Contains(p) == isRed && p != ownKing).OrderBy(p => p.Slot).ToList();
            if (ownKing && ownKing.IsInWorld && team.Contains(bot))
            {
                Vector3 king = ownKing.transform.position;
                var threats = enemies.Where(e => Flat(e.transform.position - king).magnitude < ThreatReach)
                    .OrderBy(e => Flat(e.transform.position - king).sqrMagnitude).ToList();
                int guards = Mathf.Min(threats.Count, team.Count >= 2 ? team.Count - 1 : team.Count);
                var free = new List<NetworkPlayer>(team);
                for (int i = 0; i < guards; i++)
                {
                    var threat = threats[i];
                    var guard = free.OrderBy(p => Flat(p.transform.position - threat.transform.position).sqrMagnitude).First();
                    free.Remove(guard);
                    if (guard == bot) return Guard(bot, king, threat);
                }
                // Nobody near yet: with three or more, the one nearest the king waits by it, on the field's side.
                if (guards == 0 && team.Count >= 3 && free.OrderBy(p => Flat(p.transform.position - king).sqrMagnitude).First() == bot)
                    return BotGoal.DriveTo(king + Flat(center - king).normalized * 9f, 0f);
            }
            if (enemyKing && enemyKing.IsInWorld)
            {
                // From several sides, not in single file: spread out by slot while far, closing in together.
                Vector3 meet = Intercept(bot, enemyKing, 1.5f);
                Vector3 to = Flat(meet - position);
                if (to.magnitude > 25f)
                    meet += Vector3.Cross(Vector3.up, to.normalized) * ((bot.Slot % 3) - 1) * 12f;
                return BotGoal.DriveTo(meet, 26f, boost: true);
            }
            return BotGoal.None;
        }

        // How near the king (m) an enemy is a threat to it, for the guards and the king itself.
        const float ThreatReach = 35f;

        // A guard: in the threat's way, nearer the king than the threat; once it closes on the king, rammed off its line.
        BotGoal Guard(NetworkPlayer bot, Vector3 king, NetworkPlayer threat)
        {
            float near = Flat(threat.transform.position - king).magnitude;
            if (near < 30f) return BotGoal.DriveTo(Intercept(bot, threat, 1.2f), 30f, boost: true);
            return BotGoal.DriveTo(Vector3.Lerp(king, threat.transform.position, 0.35f), 0f);
        }

        // The best of twelve headings: away from the enemies near (the nearer, the more), with room to keep going, near a
        // team-mate, not over into the enemy half. Nobody near: it sits where it is, in its castle.
        BotGoal KingRuns(NetworkPlayer bot, bool isRed, List<NetworkPlayer> enemies)
        {
            Vector3 position = bot.transform.position;
            Vector3 push = Vector3.zero;
            float nearest = float.MaxValue;
            foreach (var e in enemies)
            {
                Vector3 off = Flat(position - e.transform.position);
                float d = off.magnitude;
                nearest = Mathf.Min(nearest, d);
                if (d > 0.1f && d < 40f) push += off / d * ((40f - d) / 40f);
            }
            if (nearest > ThreatReach) return BotGoal.None;
            Vector3 away = push.sqrMagnitude > 0.001f ? push.normalized : Flat(bot.transform.forward).normalized;
            var mates = Players.Where(p => p && p != bot && p.IsInWorld && red.Contains(p) == isRed).ToList();
            float s = isRed ? -1f : 1f;
            Vector3 best = position + away * 15f;
            float bestScore = float.MinValue;
            for (int k = 0; k < 12; k++)
            {
                Vector3 d = Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward;
                float room = Room(position, d, 22f);
                Vector3 spot = position + d * Mathf.Clamp(room - 3f, 5f, 18f);
                float score = Vector3.Dot(d, away) * 2f + room * 0.06f - (room < 7f ? 2.5f : 0f);
                if ((spot.z - center.z) * s < -5f) score -= 1.5f;
                if (mates.Any(m => Flat(m.transform.position - spot).sqrMagnitude < 15f * 15f)) score += 0.8f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = spot;
                }
            }
            return BotGoal.DriveTo(best, 26f, boost: nearest < 25f);
        }

        // How far a car could drive from a point along a heading before a wall or a hedge (cars don't count).
        static readonly RaycastHit[] RoomHits = new RaycastHit[16];

        static float Room(Vector3 from, Vector3 direction, float reach)
        {
            int count = Physics.SphereCastNonAlloc(from + Vector3.up * 1.2f, 0.9f, direction, RoomHits, reach, ~0, QueryTriggerInteraction.Ignore);
            float best = reach;
            for (int i = 0; i < count; i++)
            {
                var hit = RoomHits[i];
                if (hit.rigidbody || hit.distance <= 0f) continue;
                best = Mathf.Min(best, hit.distance);
            }
            return best;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        public override string DescribeForPlayer(NetworkPlayer player)
        {
            if (!IsRed(player) && !IsBlue(player)) return string.Empty;
            // From the badges every machine sees: how far the other king is (the king: also the nearest enemy).
            Vector3 position = player.transform.position;
            float enemyKing = float.MaxValue, enemy = float.MaxValue;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.IsInWorld || (!IsRed(p) && !IsBlue(p)) || SameTeam(p, player)) continue;
                float d = Flat(p.transform.position - position).magnitude;
                enemy = Mathf.Min(enemy, d);
                if (IsKing(p)) enemyKing = Mathf.Min(enemyKing, d);
            }
            string kingHint = enemyKing < float.MaxValue ? $"   ·   Karşı kral {Mathf.RoundToInt(enemyKing)} m" : string.Empty;
            if (IsKing(player))
                return "Sen KRALSIN! Karşı takımdan kimse sana dokunmasın"
                       + (enemy < float.MaxValue ? $"   ·   En yakın rakip {Mathf.RoundToInt(enemy)} m" : string.Empty) + kingHint;
            return "Taçlı arabalar kral: kendi kralını koru, karşı kralı yakala" + kingHint;
        }

        // How near (m) an enemy must be for the king's own screen to shout at it.
        const float WarnReach = 15f;

        // The king, with an enemy about to reach it: a warning to run (from the badges and positions every machine sees).
        public override (string main, string sub) CenterText(NetworkPlayer local)
        {
            var gm = GameManager.Instance;
            if (!gm || !local || gm.Mode != this || gm.State != GameState.Playing || !IsKing(local) || !local.IsInWorld)
                return (string.Empty, string.Empty);
            float nearest = float.MaxValue;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || p == local || !p.IsInWorld || (!IsRed(p) && !IsBlue(p)) || SameTeam(p, local)) continue;
                nearest = Mathf.Min(nearest, Flat(p.transform.position - local.transform.position).magnitude);
            }
            return nearest < WarnReach ? ("KAÇ!", $"Rakip {Mathf.RoundToInt(nearest)} m yakında") : (string.Empty, string.Empty);
        }
    }
}

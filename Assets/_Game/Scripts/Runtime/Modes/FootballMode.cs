using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Networking;
using CarParty.Modes.Hud;
using CarParty.Players;
using Unity.Netcode.Components;
using CarParty.Localization;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Car football: two teams of the host's chosen sizes (<see cref="MatchRules.FootballRed"/>), one big
    /// host-simulated ball.
    /// Each team defends the goal of its colour: Kırmızı's is at -X, Mavi's at +X.
    /// The first team to <see cref="goalsToWin"/> goals wins the round, or the one ahead when the time runs out (level:
    /// nobody). After a goal that does not end it, everyone goes back to their half and waits a moment, the ball on the
    /// spot, for the kick-off.
    /// <para>
    /// The last minute: from <see cref="NarrowFrom"/> seconds left the goals narrow to <see cref="NarrowTo"/> of their
    /// width by the end (the posts slide in on every machine), and at <see cref="SecondBallAt"/> a second ball comes up
    /// onto the spot (a scene object parked under the pitch, see <see cref="ball2"/>); both count for goals, the one
    /// that scored going back to the spot. A boosting car's hard hit sets a ball on fire (<see cref="FireSpeed"/>): the
    /// first other car it touches is knocked away.
    /// </para>
    /// </summary>
    public class FootballMode : GameMode
    {
        public const string RedTeam = "KIRMIZI";
        public const string BlueTeam = "MAVİ";

        [SerializeField] Transform field;
        [SerializeField] Rigidbody ball;
        [Tooltip("The second ball of the last minute, parked under the pitch until then (an older scene without one: " +
                 "no second ball).")]
        [SerializeField] Rigidbody ball2;
        [Tooltip("Distance from the field centre to each goal line along X.")]
        [SerializeField] float goalLine = 22f;
        [SerializeField] float goalHalfWidth = 4f;
        [SerializeField] float goalHeight = 4f;
        [Tooltip("How far past the goal line (in the frame's units) a ball can still score; 0: no limit (a map with play " +
                 "behind its goals sets it while it is loaded, see FootballIceRink).")]
        [SerializeField] float goalDepth = 0f;
        [SerializeField] float ballOutHeight = -6f;
        [Tooltip("Goals that win the round (or the most when the time runs out).")]
        [SerializeField] int goalsToWin = 2;
        [Tooltip("Seconds everyone waits in their half after a goal before the kick-off.")]
        [SerializeField] float kickoffPause = 2.5f;
        [Tooltip("Always this pitch (its scene's name, e.g. Map_Football_Volcano), to try one out; empty: another each time.")]
        [SerializeField] string onlyMap = string.Empty;

        // ================= The pitches =================

        // The map scenes whose names the tables have ("map." + scene; an unknown scene: plain football).
        static readonly HashSet<string> MapScenes = new()
        {
            "Map_Football", "Map_Football_Beach", "Map_Football_Street", "Map_Football_Volcano", "Map_Football_Fjord",
        };

        /// <summary>This round's pitch's name in this machine's language (empty for an unknown one).</summary>
        public string MapName => MapScenes.Contains(MapScene ?? string.Empty) ? Loc.T("map." + MapScene) : string.Empty;

        /// <summary>Host, before a round: the pitch set in <see cref="onlyMap"/>, or another than last time.</summary>
        public override int PickMapChoice()
        {
            if (!string.IsNullOrEmpty(onlyMap))
                for (int i = 0; i < MapSceneCount; i++)
                    if (MapSceneAt(i) == onlyMap) return i;
            return base.PickMapChoice();
        }

        // ================= The last minute =================

        /// <summary>Seconds left when the second ball comes into play.</summary>
        public const float SecondBallAt = 45f;
        /// <summary>Seconds left when the goals start narrowing, linearly to <see cref="NarrowTo"/> of their width at 0.</summary>
        public const float NarrowFrom = 60f;
        /// <summary>The goal mouth's half width at the end, as a share of the full one.</summary>
        public const float NarrowTo = 0.6f;
        // How far under the pitch's centre the second ball waits out of play (where the builder parked it).
        const float SecondBallParkDepth = 30f;
        // How long the second ball's arrival stays on everyone's line.
        const float SecondBallShown = 3f;
        // The sliding goal posts under the pitch frame (built by PrototypeBuilder.BuildFootballStadium), by name, and
        // the side of the mouth each stands on (the sign of its local Z). An older scene without them: no sliding.
        static readonly (string name, float z)[] GoalPostNames =
        {
            ("GoalPostRedLeft", -1f), ("GoalPostRedRight", 1f), ("GoalPostBlueLeft", -1f), ("GoalPostBlueRight", 1f),
        };

        // ================= Fire shots =================

        /// <summary>A boosting car's hit that leaves the ball at least this fast (m/s) sets it on fire.</summary>
        public const float FireSpeed = 22f;
        /// <summary>How long a ball burns (s) unless it touches another car first, which puts it out.</summary>
        public const float FireSeconds = 2.5f;
        // The ball's speed must have risen this much (m/s) within FireWindow seconds: a hit, not a long run-up.
        const float FireJump = 8f;
        const float FireWindow = 0.3f;
        // A boosting car on the ball up to this long before the jump is the shooter (a proxy's speed lags the touch).
        const float FireTouchGrace = 0.35f;
        // The knock a burning ball gives the first other car: m/s away from it along the ground, and up; the hit's size.
        const float FirePush = 14f;
        const float FireLift = 4f;
        const float FireHitImpact = 16f;
        static readonly Color FireColor = new(1f, 0.45f, 0.08f);
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        /// <summary>
        /// What each ball carries. Host: its last toucher (the scorer). Every machine, from replicated state (the
        /// proxy's velocity, who boosts): its speed lately and the boosting car last on it, so a fire shot is found on
        /// each machine alike; its fire and the tint showing it.
        /// </summary>
        class BallState
        {
            public readonly Rigidbody Body;
            public readonly NetworkProp Prop;
            public readonly Renderer[] Renderers;
            public NetworkPlayer LastTouch;
            public readonly Queue<(float time, float speed)> Speeds = new();
            public NetworkPlayer BoostToucher;
            public float BoostTouchedAt = float.NegativeInfinity;
            public NetworkPlayer Shooter;
            public float FireUntil;
            public bool Tinted;

            public BallState(Rigidbody body)
            {
                Body = body;
                Prop = body.GetComponent<NetworkProp>();
                Renderers = body.GetComponentsInChildren<Renderer>(true);
            }

            public bool OnFire => Time.time < FireUntil;
            /// <summary>The ball's world velocity: the body's on the host, the proxy's estimate elsewhere.</summary>
            public Vector3 Velocity => Prop ? Prop.Velocity : Body.linearVelocity;
            /// <summary>How far from the ball's middle a car's body counts as touching it.</summary>
            public float Reach => Body.transform.lossyScale.x * 0.5f + TouchSlack;
        }

        // Host: the last team to score (and until when its goal is on everyone's line), the score, and the kick-off wait.
        string scoringTeam;
        float goalShownUntil;
        int redGoals, blueGoals;
        // Whether each team started the round with anyone in it: a team that had players and has none left (all gone
        // mid-round) ends the round, won by the team still on the pitch.
        bool hadRed, hadBlue;
        bool kickoff;
        float kickoffAt;
        // Host: the ball that scored last, put on the spot again at the kick-off.
        Rigidbody kickoffBall;
        // Host: the second ball is in play (the last minute), and until when its arrival is on everyone's line.
        bool secondBallIn;
        float secondBallShownUntil;
        // Host, for bots: who plays the ball for each team, kept until another is clearly nearer (no flip-flopping).
        readonly Dictionary<string, NetworkPlayer> strikers = new();
        // Host: this round's Kırmızı (everyone else plays for Mavi).
        HashSet<NetworkPlayer> red = new();
        // Host: each car's goals this round (a goal is the last toucher's when it plays for the team that scored; for
        // the match's titles).
        readonly Dictionary<NetworkPlayer, int> goals = new();
        // Every machine: the balls' states (made again when the map's balls change), the fire tint, the sliding posts
        // found under the pitch frame they were looked up in, and the frame Tick last ran (the host, while it does).
        BallState first, second;
        MaterialPropertyBlock fireBlock;
        Transform postsField;
        readonly List<(Transform post, float z)> posts = new();
        int lastTickFrame = -10;
        // How far from the ball's middle a car's body counts as touching it (the ball's radius, from its scale, plus a little).
        const float TouchSlack = 0.6f;

        /// <summary>The pitch's frame: centre at the kick-off spot, +X toward Mavi's goal.</summary>
        public Transform Field => field;
        public float GoalLine => goalLine;

        public override string DisplayName => Loc.T("mode.football.name");
        public override bool PlaysInTeams => true;
        public override string Instructions => Loc.Plural("mode.football.rules", GoalsToWin);
        public override bool IsRoundOver => redGoals >= GoalsToWin || blueGoals >= GoalsToWin || TimeRemaining <= 0f || TeamGone != null;

        // Host: the team that started the round and has nobody left (null: both still there, or neither ever was).
        string TeamGone
        {
            get
            {
                if (Players == null || !hadRed || !hadBlue) return null;
                bool anyRed = false, anyBlue = false;
                foreach (var p in Players)
                {
                    if (!p) continue;
                    if (TeamOf(p) == RedTeam) anyRed = true;
                    else anyBlue = true;
                }
                return !anyRed && anyBlue ? RedTeam : !anyBlue && anyRed ? BlueTeam : null;
            }
        }

        /// <summary>This mode's own goals to win a round (the room's settings may ask for another number).</summary>
        public int OwnGoalsToWin => Mathf.Max(1, goalsToWin);

        // The host's goals to win the round (the room's settings), or this mode's own.
        int GoalsToWin => GameManager.Instance ? GameManager.Instance.Rules.GoalsValue(Mathf.Max(1, goalsToWin)) : Mathf.Max(1, goalsToWin);

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, count) in goals)
                if (p && count > 0) yield return ("feat.football.goals", "featunit.football.goals", p, count);
        }

        /// <summary>
        /// The goal mouth's half width with <paramref name="timeLeft"/> seconds to play: the full one until
        /// <see cref="NarrowFrom"/>, then narrowing to <see cref="NarrowTo"/> of it by the end.
        /// </summary>
        public float GoalHalfWidthAt(float timeLeft) =>
            goalHalfWidth * Mathf.Lerp(1f, NarrowTo, 1f - Mathf.Clamp01(timeLeft / NarrowFrom));

        // Host: the goal mouth's half width now (the goal check, the bots' aim).
        float HalfWidthNow => GoalHalfWidthAt(TimeRemaining);

        /// <summary>Host: the player's team this round; any machine during a round, from the badge.</summary>
        public string TeamOf(NetworkPlayer player)
        {
            if (red.Count > 0) return red.Contains(player) ? RedTeam : BlueTeam;
            return player.Badge == BlueTeam ? BlueTeam : player.Badge == RedTeam ? RedTeam : player.Slot % 2 == 0 ? RedTeam : BlueTeam;
        }

        // Host, before anyone is placed: the teams, by the host's settings.
        public override void PrepareRound()
        {
            var players = NetworkPlayer.All;
            var gm = GameManager.Instance;
            int size = gm ? gm.Rules.FootballRedCount(players.Count) : (players.Count + 1) / 2;
            red = Teams.FirstTeam(players, size);
        }

        // Each team on its own half: its start marks first, then rows behind them toward its own goal.
        public override Pose GetSpawnPose(int slot)
        {
            var player = NetworkPlayer.All.FirstOrDefault(p => p.Slot == slot);
            if (!player || !field || spawnPoints.Length == 0) return base.GetSpawnPose(slot);
            bool isRed = TeamOf(player) == RedTeam;
            // Kırmızı defends the goal at -X: its half is the -X side.
            var marks = spawnPoints.Where(s => s && (field.InverseTransformPoint(s.position).x < 0f) == isRed).ToList();
            if (marks.Count == 0) return base.GetSpawnPose(slot);
            var team = NetworkPlayer.All.Where(p => (TeamOf(p) == RedTeam) == isRed);
            return SpawnSpots.Among(marks, Teams.IndexInTeam(team, player), 0f);
        }

        // Host, for bots: the ball a bot plays - the nearer of the two while the second is in.
        Rigidbody BallFor(NetworkPlayer bot)
        {
            if (!secondBallIn || !ball2) return ball;
            Vector3 at = bot.transform.position;
            return (ball2.position - at).sqrMagnitude < (ball.position - at).sqrMagnitude ? ball2 : ball;
        }

        // Bots get round behind the ball (on the side away from the goal they attack), then drive it in.
        // Kırmızı attacks Mavi's goal at +X, Mavi Kırmızı's at -X.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!ball || !field || kickoff) return BotGoal.None;
            var played = BallFor(bot);
            string team = TeamOf(bot);
            float side = team == RedTeam ? 1f : -1f;
            Vector3 goal = field.TransformPoint(new Vector3(side * (goalLine + 1f), 0f, 0f));
            Vector3 ownGoal = field.TransformPoint(new Vector3(-side * goalLine, 0f, 0f));
            // Where the ball is going, not where it is: further ahead the longer the bot takes to get there.
            Vector3 rolling = played.linearVelocity;
            rolling.y = 0f;
            float toBall = Vector3.Distance(bot.transform.position, played.position);
            float ownSpeed = bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f;
            Vector3 b = played.position + rolling * Mathf.Clamp(toBall / Mathf.Max(8f, ownSpeed + 4f), 0.2f, 1.2f);
            // Roles: the team's nearest to the ball plays it; of the rest, the one nearest its own goal guards it
            // (between the ball and the goal), the others wait behind the ball to one side for a rebound.
            var mates = Players.Where(p => p && p.IsInWorld && TeamOf(p) == team).ToList();
            var striker = mates.OrderBy(p => (p.transform.position - b).sqrMagnitude).FirstOrDefault();
            // The one playing it keeps it unless another is clearly (5 m) nearer the ball.
            if (strikers.TryGetValue(team, out var current) && current && current != striker && mates.Contains(current) && striker
                && Vector3.Distance(current.transform.position, b) < Vector3.Distance(striker.transform.position, b) + 5f)
                striker = current;
            strikers[team] = striker;
            if (mates.Count > 1 && striker != bot)
            {
                var keeper = mates.Where(p => p != striker).OrderBy(p => (p.transform.position - ownGoal).sqrMagnitude).First();
                Vector3 fromGoal = b - ownGoal;
                fromGoal.y = 0f;
                if (keeper == bot) return Keep(bot, b, ownGoal, fromGoal, rolling);
                Vector3 attack = goal - b;
                attack.y = 0f;
                // The first of the rest takes their striker out (the one of theirs nearest the ball), from our goal's
                // side; any more wait by the far post of the goal we attack, for a rebound.
                var supporters = mates.Where(p => p != striker && p != keeper).OrderBy(p => p.Slot).ToList();
                var theirs = Players.Where(p => p && p.IsInWorld && TeamOf(p) != team)
                    .OrderBy(p => (p.transform.position - b).sqrMagnitude).FirstOrDefault();
                if (theirs && supporters.FirstOrDefault() == bot)
                    return BotGoal.DriveTo(Intercept(bot, theirs, 1f), 26f, boost: true);
                Vector3 across = Vector3.Cross(Vector3.up, attack.normalized) * (bot.Slot % 2 == 0 ? 1f : -1f);
                return BotGoal.DriveTo(goal - attack.normalized * 8f + across * HalfWidthNow, 18f);
            }
            Vector3 toGoal = goal - b;
            toGoal.y = 0f;
            Vector3 dir = toGoal.normalized;
            Vector3 fromBall = bot.transform.position - b;
            fromBall.y = 0f;
            float behind = -Vector3.Dot(fromBall, dir);
            Vector3 approachDir = -fromBall.normalized;
            float angle = Vector3.Angle(approachDir, dir);
            // Lined up behind the ball toward their goal (or nearly, close to it): boost through it - a boosting hit
            // that hard sets the ball on fire (FireSpeed).
            if (behind > 1.5f && (angle < 30f || (angle < 45f && fromBall.magnitude < 12f)))
                return BotGoal.DriveTo(b + dir * 3f, 26f, boost: true);
            Vector3 lateral = Vector3.Cross(Vector3.up, dir);
            Vector3 spot = b - dir * 6f;
            // On the wrong side: go round the ball, not through it toward our own goal.
            if (behind < 1.5f) spot += lateral * (Vector3.Dot(fromBall, lateral) >= 0f ? 5f : -5f);
            return BotGoal.DriveTo(spot, 22f, boost: fromBall.magnitude > 20f);
        }

        // The keeper: on the line from its goal to the ball, a few metres out, waiting (inside the posts' width); the ball
        // coming close, it drives through it from the goal's side to clear it; caught on the wrong side of the ball, it
        // gets back past it wide, not through it into its own net.
        BotGoal Keep(NetworkPlayer bot, Vector3 b, Vector3 ownGoal, Vector3 fromGoal, Vector3 rolling)
        {
            Vector3 position = bot.transform.position;
            Vector3 toGoal = ownGoal - b;
            toGoal.y = 0f;
            Vector3 fromBall = position - b;
            fromBall.y = 0f;
            bool goalSide = Vector3.Dot(fromBall, toGoal.normalized) > 1f;
            float halfWidth = HalfWidthNow;
            if (!goalSide)
            {
                Vector3 lateral = Vector3.Cross(Vector3.up, toGoal.normalized);
                float sideOf = Vector3.Dot(fromBall, lateral) >= 0f ? 1f : -1f;
                return BotGoal.DriveTo(ownGoal - toGoal.normalized * 3f + lateral * sideOf * (halfWidth + 3f), 22f, boost: true);
            }
            // Close, or coming at the goal fast: out to it and clear it.
            bool shot = Vector3.Dot(rolling, toGoal.normalized) > 6f;
            if (fromGoal.magnitude < 20f || shot) return BotGoal.DriveTo(b, 24f, boost: true);
            Vector3 spot = ownGoal + fromGoal.normalized * Mathf.Min(8f, fromGoal.magnitude * 0.3f);
            Vector3 local = field.InverseTransformPoint(spot);
            local.z = Mathf.Clamp(local.z, -halfWidth, halfWidth);
            return BotGoal.DriveTo(field.TransformPoint(local), 0f);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            scoringTeam = null;
            goalShownUntil = 0f;
            secondBallShownUntil = 0f;
            redGoals = blueGoals = 0;
            hadRed = players.Any(p => p && TeamOf(p) == RedTeam);
            hadBlue = players.Any(p => p && TeamOf(p) == BlueTeam);
            kickoff = false;
            kickoffBall = null;
            strikers.Clear();
            goals.Clear();
            foreach (var p in players)
            {
                p.SetBadge(TeamOf(p));
                p.SetTeamColor(TeamOf(p) == RedTeam ? NetworkPlayer.SlotColors[0] : NetworkPlayer.SlotColors[1]);
            }
            if (ball) PutOut(Track(ref first, ball));
            ResetBall(ball);
            ParkSecondBall();
            PublishScore();
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            lastTickFrame = Time.frameCount;
            if (!field || !ball) return;
            // A car out of the stadium (through a seam, flung over the stand) and falling: back on its kick-off spot.
            foreach (var p in Players)
                if (p && p.IsInWorld && !p.TeleportPending && field.InverseTransformPoint(p.transform.position).y < ballOutHeight * 2f) PlaceAtSpawn(p);
            if (kickoff)
            {
                if (Time.time < kickoffAt) return;
                // The kick-off: the ball that scored on the spot again (whatever nudged it), everyone off.
                kickoff = false;
                ResetBall(kickoffBall ? kickoffBall : ball);
                foreach (var p in Players) if (p && p.IsInWorld) p.SetInputEnabled(true);
                return;
            }
            // The last minute: the second ball up onto the spot (none wired: it stays a one-ball game).
            if (ball2 && !secondBallIn && TimeRemaining <= SecondBallAt)
            {
                secondBallIn = true;
                secondBallShownUntil = Time.time + SecondBallShown;
                ReleaseSecondBall();
                Debug.Log("[CarParty] Football: the second ball is in play.");
            }
            if (Play(Track(ref first, ball))) return;
            if (secondBallIn && ball2) Play(Track(ref second, ball2));
        }

        // Host: one ball's turn - fallen out below the pitch: back on the spot; its touches and its fire; in a goal
        // mouth past the line: a goal. True when it scored (the round may be over, or the kick-off wait on).
        bool Play(BallState s)
        {
            Vector3 local = field.InverseTransformPoint(s.Body.position);
            if (local.y < ballOutHeight)
            {
                PutOut(s);
                ResetBall(s.Body);
                return false;
            }
            NoteTouch(s);
            UpdateFire(s, host: true);

            bool inGoalMouth = Mathf.Abs(local.z) < HalfWidthNow && local.y < goalHeight;
            if (!inGoalMouth) return false;
            // Behind a goal (a rink with play round the back): never a goal from there.
            if (goalDepth > 0f && Mathf.Abs(local.x) > goalLine + goalDepth) return false;
            if (local.x > goalLine + 0.8f) Score(RedTeam, s);
            else if (local.x < -goalLine - 0.8f) Score(BlueTeam, s);
            else return false;
            return true;
        }

        // Host: the car whose body is on the ball now (the nearest, with several) is the last to have touched it.
        void NoteTouch(BallState s)
        {
            if (Players == null) return;
            float reach = s.Reach;
            NetworkPlayer nearest = null;
            float best = reach;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                float d = Blasts.BodyDistance(p, s.Body.position);
                if (d > best) continue;
                best = d;
                nearest = p;
            }
            if (nearest) s.LastTouch = nearest;
        }

        void Score(string team, BallState s)
        {
            scoringTeam = team;
            goalShownUntil = Time.time + 3f;
            if (team == RedTeam) redGoals++;
            else blueGoals++;
            // The scorer: the last one on the ball, when it plays for the side that scored (an own goal is nobody's).
            if (s.LastTouch && TeamOf(s.LastTouch) == team) goals[s.LastTouch] = goals.GetValueOrDefault(s.LastTouch) + 1;
            PublishScore();
            s.LastTouch = null;
            if (GameManager.Instance) GameManager.Instance.Celebrate(s.Body.position);
            PutOut(s);
            if (IsRoundOver) return;
            // Not the last: back to the halves, the ball that scored on the spot (the other stays where it is), a
            // moment's wait for the kick-off.
            ResetBall(s.Body);
            kickoffBall = s.Body;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                PlaceAtSpawn(p);
                p.SetInputEnabled(false);
            }
            kickoff = true;
            kickoffAt = Time.time + kickoffPause;
        }

        void ResetBall(Rigidbody b)
        {
            if (!b || !field) return;
            var position = field.position + Vector3.up * 2f;
            b.linearVelocity = Vector3.zero;
            b.angularVelocity = Vector3.zero;
            b.position = position;
            b.transform.position = position;
            TeleportNet(b, position);
        }

        // Host: the second ball down under the pitch, still and out of play, until the last minute.
        void ParkSecondBall()
        {
            secondBallIn = false;
            if (!ball2 || !field) return;
            PutOut(Track(ref second, ball2));
            var position = field.position + Vector3.down * SecondBallParkDepth;
            if (!ball2.isKinematic)
            {
                ball2.linearVelocity = Vector3.zero;
                ball2.angularVelocity = Vector3.zero;
            }
            ball2.isKinematic = true;
            ball2.useGravity = false;
            ball2.position = position;
            ball2.transform.position = position;
            TeleportNet(ball2, position);
        }

        // Host: the second ball simulated again and up on the spot.
        void ReleaseSecondBall()
        {
            ball2.isKinematic = false;
            ball2.useGravity = true;
            ResetBall(ball2);
        }

        static void TeleportNet(Rigidbody b, Vector3 position)
        {
            if (b.TryGetComponent(out NetworkTransform networkTransform) && networkTransform.IsSpawned)
                networkTransform.Teleport(position, Quaternion.identity, b.transform.localScale);
        }

        // ================= Fire shots (every machine) =================

        // The state of a ball, made again when the map's ball changes (the map loaded afresh); null without a ball.
        static BallState Track(ref BallState state, Rigidbody body)
        {
            if (!body) return null;
            if (state == null || state.Body != body) state = new BallState(body);
            return state;
        }

        // Every machine (the host from Tick, the others from Update, by the same rule from replicated state): a boosting
        // car on the ball whose speed then jumps to FireSpeed sets it on fire; the first other car it touches puts it
        // out - knocked away by the host.
        void UpdateFire(BallState s, bool host)
        {
            if (s == null) return;
            float now = Time.time;
            NetworkPlayer nearest = null;
            float best = s.Reach;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.IsInWorld) continue;
                float d = Blasts.BodyDistance(p, s.Body.position);
                if (d > best) continue;
                best = d;
                nearest = p;
            }
            if (nearest && nearest.IsBoosting)
            {
                s.BoostToucher = nearest;
                s.BoostTouchedAt = now;
            }

            float speed = s.Velocity.magnitude;
            s.Speeds.Enqueue((now, speed));
            while (s.Speeds.Count > 0 && now - s.Speeds.Peek().time > FireWindow) s.Speeds.Dequeue();
            float lowest = speed;
            foreach (var (_, v) in s.Speeds) lowest = Mathf.Min(lowest, v);

            if (s.OnFire)
            {
                if (nearest && nearest != s.Shooter)
                {
                    if (host)
                    {
                        Blasts.Strike(nearest, s.Body.position, FirePush, FireLift, 1f);
                        nearest.PlayHitEverywhere(Blasts.HullPoint(nearest, s.Body.position), FireHitImpact);
                        Debug.Log($"[CarParty] Football: the burning ball knocked {nearest.name} away.");
                    }
                    PutOut(s);
                }
            }
            else if (speed >= FireSpeed && speed - lowest >= FireJump && s.BoostToucher && now - s.BoostTouchedAt <= FireTouchGrace)
            {
                s.Shooter = s.BoostToucher;
                s.FireUntil = now + FireSeconds;
                Tint(s, true);
                if (host) Debug.Log($"[CarParty] Football: fire shot by {s.Shooter.name} at {speed:0} m/s.");
            }
            if (!s.OnFire && s.Tinted) Tint(s, false);
        }

        // The ball's fire out and its shot forgotten (a reset, a goal, the knock).
        void PutOut(BallState s)
        {
            if (s == null) return;
            s.Shooter = null;
            s.FireUntil = 0f;
            s.BoostToucher = null;
            s.Speeds.Clear();
            if (s.Tinted) Tint(s, false);
        }

        // The ball's look: orange and glowing while on fire, its own again after.
        void Tint(BallState s, bool on)
        {
            s.Tinted = on;
            fireBlock ??= new MaterialPropertyBlock();
            foreach (var r in s.Renderers)
            {
                if (!r) continue;
                if (!on)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }
                r.GetPropertyBlock(fireBlock);
                fireBlock.SetColor(BaseColorId, FireColor);
                fireBlock.SetColor(EmissionColorId, FireColor * 2f);
                r.SetPropertyBlock(fireBlock);
            }
        }

        // ================= Presentation (every machine) =================

        void Update()
        {
            var gm = GameManager.Instance;
            bool playing = gm && gm.Mode == this && gm.State == GameState.Playing && field;
            if (field) UpdatePosts(playing ? GoalHalfWidthAt(gm.RoundTimeRemaining) : goalHalfWidth);
            // The host finds the fire shots in Tick, with the knock; the others here, for the look.
            bool hosting = Time.frameCount - lastTickFrame <= 1;
            if (!playing)
            {
                // Between rounds: no ball burns (a client's tint would otherwise outlast the round).
                if (first != null && first.Tinted) Tint(first, false);
                if (second != null && second.Tinted) Tint(second, false);
                return;
            }
            if (hosting) return;
            if (ball) UpdateFire(Track(ref first, ball), host: false);
            // The second ball is in play once it is up from under the pitch (the host alone knows the time it came).
            if (ball2 && field.InverseTransformPoint(ball2.position).y > ballOutHeight) UpdateFire(Track(ref second, ball2), host: false);
        }

        // The sliding posts (found under the pitch frame by name, when the scene has them) at the mouth's edges now.
        void UpdatePosts(float halfWidth)
        {
            if (postsField != field)
            {
                postsField = field;
                posts.Clear();
                foreach (var (name, z) in GoalPostNames)
                {
                    var post = field.Find(name);
                    if (post) posts.Add((post, z));
                }
            }
            foreach (var (post, z) in posts)
            {
                if (!post) continue;
                Vector3 local = post.localPosition;
                local.z = z * halfWidth;
                post.localPosition = local;
            }
        }

        // A car gone mid-round: off its team and out of the bots' roles; the lists it may still sit in are read with
        // null checks (EndRound, GetBotGoal), and a kick-off wait runs on for whoever is left.
        public override void OnPlayerLeft(NetworkPlayer player)
        {
            red.Remove(player);
            foreach (var state in new[] { first, second })
            {
                if (state == null) continue;
                if (state.LastTouch == player) state.LastTouch = null;
                if (state.BoostToucher == player) state.BoostToucher = null;
                if (state.Shooter == player) state.Shooter = null;
            }
            foreach (var team in strikers.Where(s => s.Value == player).Select(s => s.Key).ToList()) strikers.Remove(team);
        }

        public override List<NetworkPlayer> EndRound()
        {
            kickoff = false;
            kickoffBall = null;
            if (ball) PutOut(Track(ref first, ball));
            ParkSecondBall();
            // A team that walked off loses whatever the score: the round goes to the one still on the pitch.
            string gone = TeamGone;
            string winner = gone == RedTeam ? BlueTeam : gone == BlueTeam ? RedTeam
                : redGoals > blueGoals ? RedTeam : blueGoals > redGoals ? BlueTeam : null;
            var winners = winner == null || Players == null
                ? new List<NetworkPlayer>()
                : Players.Where(p => p && TeamOf(p) == winner).ToList();
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p))
            {
                p.SetBadge(string.Empty);
                p.SetTeamColor();
            }
            red.Clear();
            return winners;
        }

        // ================= The HUD as data (every machine, replicated state only; task M-06) =================
        // The score is the host's; it reaches every machine through the cars' ModeValue - each car's team's goals, plus
        // a hundred for each goal of its own (PublishScore) - and the teams through their badges. The balls are on
        // every machine (their proxies), their fire found on each alike; the last minute's goals narrowing and second
        // ball follow the round's clock.

        const int OwnGoalUnit = 100;

        readonly RaceHudKit hud = new();
        readonly int[] hudGoals = { -1, -1 };
        bool hudNarrow, hudSecond;

        public override HudArchetype HudLayout => HudArchetype.Team;
        public override string HudMetricKey => "hud.metric.goals";

        // Host: the score onto every car, for every machine's HUD.
        void PublishScore()
        {
            if (Players == null) return;
            foreach (var p in Players)
                if (p) p.SetModeValue((TeamOf(p) == RedTeam ? redGoals : blueGoals) + OwnGoalUnit * goals.GetValueOrDefault(p));
        }

        static int HudTeam(NetworkPlayer p) => !p ? -1 : p.Badge == RedTeam ? 0 : p.Badge == BlueTeam ? 1 : -1;
        static int OwnGoals(NetworkPlayer p) => p ? p.ModeValue / OwnGoalUnit : 0;

        /// <summary>Any machine: a team's goals this round (0 Kırmızı, 1 Mavi), from its cars.</summary>
        static int TeamGoals(int team)
        {
            int goalsNow = 0;
            foreach (var p in NetworkPlayer.All)
                if (HudTeam(p) == team) goalsNow = Mathf.Max(goalsNow, p.ModeValue % OwnGoalUnit);
            return goalsNow;
        }

        static float ClockLeft
        {
            get
            {
                var gm = GameManager.Instance;
                return gm && gm.State == GameState.Playing ? gm.RoundTimeRemaining : float.MaxValue;
            }
        }

        // The balls in play on this machine: the first always, the second once it is up from under the pitch.
        bool SecondBallUp => ball2 && field && field.InverseTransformPoint(ball2.position).y > ballOutHeight;

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            for (int team = 0; team < 2; team++)
            {
                int now = TeamGoals(team);
                if (!quiet && hudGoals[team] >= 0 && now > hudGoals[team])
                {
                    // The scorer: the car of that team whose own goals just went up (an own goal is nobody's).
                    NetworkPlayer scorer = null;
                    foreach (var p in NetworkPlayer.All)
                        if (HudTeam(p) == team && hud.Changed(p, OwnGoals(p), out int was) && OwnGoals(p) > was) scorer = p;
                    HudEvents.Raise(HudEvent.Center(new HudText("hud.football.goal"),
                        scorer ? new HudText("hud.football.goal.by", player: scorer) : new HudText(team == 0 ? "hud.team.red" : "hud.team.blue")));
                    if (scorer) HudEvents.Raise(HudEvent.Feed(HudIcon.Ball, scorer));
                }
                hudGoals[team] = now;
            }
            foreach (var p in NetworkPlayer.All)
                if (p) hud.Changed(p, OwnGoals(p), out _);
            bool narrow = ClockLeft <= NarrowFrom, secondIn = ClockLeft <= SecondBallAt && ball2;
            if (narrow && !hudNarrow && !quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.football.narrow")));
            if (secondIn && !hudSecond && !quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.football.secondball")));
            hudNarrow = narrow;
            hudSecond = secondIn;
        }

        // The tower: grouped by team; each car's own goals as its value.
        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            entry.Team = HudTeam(player);
            if (OwnGoals(player) > 0)
            {
                entry.Kind = HudValueKind.Count;
                entry.Value = OwnGoals(player);
                entry.Badge = HudIcon.Ball;
            }
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            if (MapScenes.Contains(MapScene ?? string.Empty)) into.MapKey = "map." + MapScene;
            into.Counters.Add(new HudCounter { Icon = HudIcon.Ball, Key = "hud.team.score.red", Value = TeamGoals(0), Team = 0 });
            into.Counters.Add(new HudCounter { Icon = HudIcon.Ball, Key = "hud.team.score.blue", Value = TeamGoals(1), Team = 1 });
            if (GoalsToWin <= 1) into.Chips.Add(new HudChip(HudChipKind.Mutator, "hud.football.golden"));
            if (ClockLeft <= NarrowFrom) into.Chips.Add(new HudChip(HudChipKind.Event, "hud.football.narrow.chip"));
            if (ClockLeft <= SecondBallAt && ball2) into.Chips.Add(new HudChip(HudChipKind.Event, "hud.football.secondball.chip"));
            if ((first != null && first.OnFire) || (second != null && second.OnFire && SecondBallUp))
                into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.football.fire"));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            int team = HudTeam(local);
            if (team < 0) return;
            into.Main = new HudText(team == 0 ? "hud.team.red" : "hud.team.blue");
            into.Sub = new HudText(team == 0 ? "hud.football.attack.blue" : "hud.football.attack.red");
        }

        // The ball (both in the last minute), burning ones marked.
        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            if (!local || !local.IsInWorld || !ball) return;
            into.Add(new HudArrow
            {
                Icon = first != null && first.OnFire ? HudIcon.Explosion : HudIcon.Ball,
                Position = ball.position,
                Team = -1,
                Primary = true,
                OnScreen = false,
            });
            if (!SecondBallUp) return;
            into.Add(new HudArrow
            {
                Icon = second != null && second.OnFire ? HudIcon.Explosion : HudIcon.Ball,
                Position = ball2.position,
                Team = -1,
                Primary = false,
                OnScreen = false,
            });
        }
    }
}

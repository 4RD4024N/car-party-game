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
    /// <summary>Car football: two teams, one big host-simulated ball; the last minute narrows the goals and adds a second ball</summary>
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

        static readonly HashSet<string> MapScenes = new()
        {
            "Map_Football", "Map_Football_Beach", "Map_Football_Street", "Map_Football_Volcano", "Map_Football_Fjord",
        };

        public string MapName => MapScenes.Contains(MapScene ?? string.Empty) ? Loc.T("map." + MapScene) : string.Empty;

        public override int PickMapChoice()
        {
            if (!string.IsNullOrEmpty(onlyMap))
                for (int i = 0; i < MapSceneCount; i++)
                    if (MapSceneAt(i) == onlyMap) return i;
            return base.PickMapChoice();
        }

        /// <summary>Seconds left when the second ball comes into play.</summary>
        public const float SecondBallAt = 45f;
        /// <summary>Seconds left when the goals start narrowing, linearly to <see cref="NarrowTo"/> of their width at 0.</summary>
        public const float NarrowFrom = 60f;
        /// <summary>The goal mouth's half width at the end, as a share of the full one.</summary>
        public const float NarrowTo = 0.6f;
        // how far under the pitch's centre the second ball waits (where the builder parked it)
        const float SecondBallParkDepth = 30f;
        const float SecondBallShown = 3f;
        // sliding goal posts under the pitch frame, by name, and the side each stands on (sign of local Z); older scenes: no sliding
        static readonly (string name, float z)[] GoalPostNames =
        {
            ("GoalPostRedLeft", -1f), ("GoalPostRedRight", 1f), ("GoalPostBlueLeft", -1f), ("GoalPostBlueRight", 1f),
        };

        /// <summary>A boosting car's hit that leaves the ball at least this fast (m/s) sets it on fire.</summary>
        public const float FireSpeed = 22f;
        /// <summary>How long a ball burns (s) unless it touches another car first, which puts it out.</summary>
        public const float FireSeconds = 2.5f;
        // ball speed must rise this much (m/s) within FireWindow seconds: a hit, not a long run-up
        const float FireJump = 8f;
        const float FireWindow = 0.3f;
        // a boosting car on the ball this long before the jump is the shooter (a proxy speed lags the touch)
        const float FireTouchGrace = 0.35f;
        // knock on the first other car: m/s away along the ground, and up; the hit's size
        const float FirePush = 14f;
        const float FireLift = 4f;
        const float FireHitImpact = 16f;
        static readonly Color FireColor = new(1f, 0.45f, 0.08f);
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        /// <summary>Per ball: last toucher (host), recent speed and last booster (every machine, to find fire shots), fire and its tint</summary>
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
            public Vector3 Velocity => Prop ? Prop.Velocity : Body.linearVelocity;
            public float Reach => Body.transform.lossyScale.x * 0.5f + TouchSlack;
        }

        string scoringTeam;
        float goalShownUntil;
        int redGoals, blueGoals;
        // a team that had players and has none left ends the round, won by the team still on the pitch
        bool hadRed, hadBlue;
        bool kickoff;
        float kickoffAt;
        Rigidbody kickoffBall;
        bool secondBallIn;
        float secondBallShownUntil;
        // Host, for bots: who plays the ball for each team, kept until another is clearly nearer (no flip-flopping).
        readonly Dictionary<string, NetworkPlayer> strikers = new();
        HashSet<NetworkPlayer> red = new();
        readonly Dictionary<NetworkPlayer, int> goals = new();
        BallState first, second;
        MaterialPropertyBlock fireBlock;
        Transform postsField;
        readonly List<(Transform post, float z)> posts = new();
        int lastTickFrame = -10;
        // the ball's radius from its scale, plus a little
        const float TouchSlack = 0.6f;

        /// <summary>The pitch's frame: centre at the kick-off spot, +X toward Mavi's goal.</summary>
        public Transform Field => field;
        public float GoalLine => goalLine;

        public override string DisplayName => Loc.T("mode.football.name");
        public override bool PlaysInTeams => true;
        public override string Instructions => Loc.Plural("mode.football.rules", GoalsToWin);
        public override bool IsRoundOver => redGoals >= GoalsToWin || blueGoals >= GoalsToWin || TimeRemaining <= 0f || TeamGone != null;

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

        int GoalsToWin => GameManager.Instance ? GameManager.Instance.Rules.GoalsValue(Mathf.Max(1, goalsToWin)) : Mathf.Max(1, goalsToWin);

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, count) in goals)
                if (p && count > 0) yield return ("feat.football.goals", "featunit.football.goals", p, count);
        }

        /// <summary>Goal mouth half width with timeLeft seconds to play: full until NarrowFrom, then narrowing to NarrowTo by the end</summary>
        public float GoalHalfWidthAt(float timeLeft) =>
            goalHalfWidth * Mathf.Lerp(1f, NarrowTo, 1f - Mathf.Clamp01(timeLeft / NarrowFrom));

        float HalfWidthNow => GoalHalfWidthAt(TimeRemaining);

        /// <summary>Host: the player's team this round; any machine during a round, from the badge.</summary>
        public string TeamOf(NetworkPlayer player)
        {
            if (red.Count > 0) return red.Contains(player) ? RedTeam : BlueTeam;
            return player.Badge == BlueTeam ? BlueTeam : player.Badge == RedTeam ? RedTeam : player.Slot % 2 == 0 ? RedTeam : BlueTeam;
        }

        public override void PrepareRound()
        {
            var players = NetworkPlayer.All;
            var gm = GameManager.Instance;
            int size = gm ? gm.Rules.FootballRedCount(players.Count) : (players.Count + 1) / 2;
            red = Teams.FirstTeam(players, size);
        }

        public override Pose GetSpawnPose(int slot)
        {
            var player = NetworkPlayer.All.FirstOrDefault(p => p.Slot == slot);
            if (!player || !field || spawnPoints.Length == 0) return base.GetSpawnPose(slot);
            bool isRed = TeamOf(player) == RedTeam;
            var marks = spawnPoints.Where(s => s && (field.InverseTransformPoint(s.position).x < 0f) == isRed).ToList();
            if (marks.Count == 0) return base.GetSpawnPose(slot);
            var team = NetworkPlayer.All.Where(p => (TeamOf(p) == RedTeam) == isRed);
            return SpawnSpots.Among(marks, Teams.IndexInTeam(team, player), 0f);
        }

        Rigidbody BallFor(NetworkPlayer bot)
        {
            if (!secondBallIn || !ball2) return ball;
            Vector3 at = bot.transform.position;
            return (ball2.position - at).sqrMagnitude < (ball.position - at).sqrMagnitude ? ball2 : ball;
        }

        // bots get round behind the ball, then drive it in; Kırmızı attacks +X, Mavi -X
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!ball || !field || kickoff) return BotGoal.None;
            var played = BallFor(bot);
            string team = TeamOf(bot);
            float side = team == RedTeam ? 1f : -1f;
            Vector3 goal = field.TransformPoint(new Vector3(side * (goalLine + 1f), 0f, 0f));
            Vector3 ownGoal = field.TransformPoint(new Vector3(-side * goalLine, 0f, 0f));
            Vector3 rolling = played.linearVelocity;
            rolling.y = 0f;
            float toBall = Vector3.Distance(bot.transform.position, played.position);
            float ownSpeed = bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f;
            Vector3 b = played.position + rolling * Mathf.Clamp(toBall / Mathf.Max(8f, ownSpeed + 4f), 0.2f, 1.2f);
            // the nearest to the ball plays it, the nearest to its own goal guards, the rest wait behind for a rebound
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
                // first of the rest takes their striker out; any more wait by the far post for a rebound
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
            // lined up behind the ball: boost through it (a boosting hit that hard sets it on fire)
            if (behind > 1.5f && (angle < 30f || (angle < 45f && fromBall.magnitude < 12f)))
                return BotGoal.DriveTo(b + dir * 3f, 26f, boost: true);
            Vector3 lateral = Vector3.Cross(Vector3.up, dir);
            Vector3 spot = b - dir * 6f;
            if (behind < 1.5f) spot += lateral * (Vector3.Dot(fromBall, lateral) >= 0f ? 5f : -5f);
            return BotGoal.DriveTo(spot, 22f, boost: fromBall.magnitude > 20f);
        }

        // keeper: waits on the line from goal to ball inside the posts, drives through the ball to clear it, never into its own net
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
            // a car out of the stadium and falling: back on its kick-off spot
            foreach (var p in Players)
                if (p && p.IsInWorld && !p.TeleportPending && field.InverseTransformPoint(p.transform.position).y < ballOutHeight * 2f) PlaceAtSpawn(p);
            if (kickoff)
            {
                if (Time.time < kickoffAt) return;
                kickoff = false;
                ResetBall(kickoffBall ? kickoffBall : ball);
                foreach (var p in Players) if (p && p.IsInWorld) p.SetInputEnabled(true);
                return;
            }
            // last minute: second ball up onto the spot (none wired: stays a one-ball game)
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

        // one ball's turn: below the pitch: back on the spot; touches and fire; past the line in a goal mouth: a goal (true when scored)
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
            // behind a goal (a rink with play round the back): never a goal from there
            if (goalDepth > 0f && Mathf.Abs(local.x) > goalLine + goalDepth) return false;
            if (local.x > goalLine + 0.8f) Score(RedTeam, s);
            else if (local.x < -goalLine - 0.8f) Score(BlueTeam, s);
            else return false;
            return true;
        }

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
            // the scorer: the last on the ball when it plays for the scoring side (an own goal is nobody's)
            if (s.LastTouch && TeamOf(s.LastTouch) == team) goals[s.LastTouch] = goals.GetValueOrDefault(s.LastTouch) + 1;
            PublishScore();
            s.LastTouch = null;
            if (GameManager.Instance) GameManager.Instance.Celebrate(s.Body.position);
            PutOut(s);
            if (IsRoundOver) return;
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

        static BallState Track(ref BallState state, Rigidbody body)
        {
            if (!body) return null;
            if (state == null || state.Body != body) state = new BallState(body);
            return state;
        }

        // a boosting car on the ball whose speed jumps to FireSpeed sets it on fire; the next other car it touches puts it out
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

        void PutOut(BallState s)
        {
            if (s == null) return;
            s.Shooter = null;
            s.FireUntil = 0f;
            s.BoostToucher = null;
            s.Speeds.Clear();
            if (s.Tinted) Tint(s, false);
        }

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

        void Update()
        {
            var gm = GameManager.Instance;
            bool playing = gm && gm.Mode == this && gm.State == GameState.Playing && field;
            if (field) UpdatePosts(playing ? GoalHalfWidthAt(gm.RoundTimeRemaining) : goalHalfWidth);
            // the host finds fire shots in Tick, with the knock; the others here, for the look
            bool hosting = Time.frameCount - lastTickFrame <= 1;
            if (!playing)
            {
                // between rounds no ball burns (a client's tint would outlast the round)
                if (first != null && first.Tinted) Tint(first, false);
                if (second != null && second.Tinted) Tint(second, false);
                return;
            }
            if (hosting) return;
            if (ball) UpdateFire(Track(ref first, ball), host: false);
            if (ball2 && field.InverseTransformPoint(ball2.position).y > ballOutHeight) UpdateFire(Track(ref second, ball2), host: false);
        }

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

        // a car gone mid-round leaves its team and the bots' roles; lists it may still sit in are null-checked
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

        // HUD data from replicated state only: score via the cars' ModeValue (team goals plus a hundred per own goal)

        const int OwnGoalUnit = 100;

        readonly RaceHudKit hud = new();
        readonly int[] hudGoals = { -1, -1 };
        bool hudNarrow, hudSecond;

        public override HudArchetype HudLayout => HudArchetype.Team;
        public override string HudMetricKey => "hud.metric.goals";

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

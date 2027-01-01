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
    /// <summary>Car football: two teams, one big host-simulated ball; a hard boosted hit sets it on fire</summary>
    public class FootballMode : GameMode
    {
        public const string RedTeam = "KIRMIZI";
        public const string BlueTeam = "MAVİ";

        [SerializeField] Transform field;
        [SerializeField] Rigidbody ball;
        [Tooltip("Distance from the field centre to each goal line along X.")]
        [SerializeField] float goalLine = 22f;
        [SerializeField] float goalHalfWidth = 4f;
        [SerializeField] float goalHeight = 4f;
        [Tooltip("How far past the goal line (in the frame's units) a ball can still score; 0: no limit.")]
        [SerializeField] float goalDepth = 0f;
        [SerializeField] float ballOutHeight = -6f;
        [Tooltip("Goals that win the round (or the most when the time runs out).")]
        [SerializeField] int goalsToWin = 2;
        [Tooltip("Seconds everyone waits in their half after a goal before the kick-off.")]
        [SerializeField] float kickoffPause = 2.5f;
        [Tooltip("Always this pitch (its scene's name, e.g. Map_Pitch_Beach), to try one out; empty: another each time.")]
        [SerializeField] string onlyMap = string.Empty;

        static readonly HashSet<string> MapScenes = new()
        {
            "Map_Pitch_Stadium", "Map_Pitch_Beach", "Map_Pitch_Street", "Map_Pitch_Fjord",
        };

        public string MapName => MapScenes.Contains(MapScene ?? string.Empty) ? Loc.T("map." + MapScene) : string.Empty;

        public override int PickMapChoice()
        {
            if (!string.IsNullOrEmpty(onlyMap))
                for (int i = 0; i < MapSceneCount; i++)
                    if (MapSceneAt(i) == onlyMap) return i;
            return base.PickMapChoice();
        }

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

        /// <summary>The ball's play: last toucher (host), recent speed and last booster (every machine, to find fire shots), fire and its tint</summary>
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
        // Host, for bots: who plays the ball for each team, kept until another is clearly nearer (no flip-flopping).
        readonly Dictionary<string, NetworkPlayer> strikers = new();
        HashSet<NetworkPlayer> red = new();
        readonly Dictionary<NetworkPlayer, int> goals = new();
        BallState played;
        // goals the stands have seen this round, -1: none watched yet
        int cheered = -1;
        MaterialPropertyBlock fireBlock;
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

        // bots get round behind the ball, then drive it in; Kırmızı attacks +X, Mavi -X
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!ball || !field || kickoff) return BotGoal.None;
            string team = TeamOf(bot);
            float side = team == RedTeam ? 1f : -1f;
            Vector3 goal = field.TransformPoint(new Vector3(side * (goalLine + 1f), 0f, 0f));
            Vector3 ownGoal = field.TransformPoint(new Vector3(-side * goalLine, 0f, 0f));
            Vector3 rolling = ball.linearVelocity;
            rolling.y = 0f;
            float toBall = Vector3.Distance(bot.transform.position, ball.position);
            float ownSpeed = bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f;
            Vector3 b = ball.position + rolling * Mathf.Clamp(toBall / Mathf.Max(8f, ownSpeed + 4f), 0.2f, 1.2f);
            // the nearest to the ball plays it, the nearest to its own goal guards, the rest wait behind for a rebound
            var mates = Players.Where(p => p && p.IsInWorld && TeamOf(p) == team).ToList();
            var striker = mates.OrderBy(p => (p.transform.position - b).sqrMagnitude).FirstOrDefault();
            // keeps the role unless another is 5 m nearer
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
                return BotGoal.DriveTo(goal - attack.normalized * 8f + across * goalHalfWidth, 18f);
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
            if (!goalSide)
            {
                Vector3 lateral = Vector3.Cross(Vector3.up, toGoal.normalized);
                float sideOf = Vector3.Dot(fromBall, lateral) >= 0f ? 1f : -1f;
                return BotGoal.DriveTo(ownGoal - toGoal.normalized * 3f + lateral * sideOf * (goalHalfWidth + 3f), 22f, boost: true);
            }
            bool shot = Vector3.Dot(rolling, toGoal.normalized) > 6f;
            if (fromGoal.magnitude < 20f || shot) return BotGoal.DriveTo(b, 24f, boost: true);
            Vector3 spot = ownGoal + fromGoal.normalized * Mathf.Min(8f, fromGoal.magnitude * 0.3f);
            Vector3 local = field.InverseTransformPoint(spot);
            local.z = Mathf.Clamp(local.z, -goalHalfWidth, goalHalfWidth);
            return BotGoal.DriveTo(field.TransformPoint(local), 0f);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            scoringTeam = null;
            goalShownUntil = 0f;
            redGoals = blueGoals = 0;
            hadRed = players.Any(p => p && TeamOf(p) == RedTeam);
            hadBlue = players.Any(p => p && TeamOf(p) == BlueTeam);
            kickoff = false;
            strikers.Clear();
            goals.Clear();
            foreach (var p in players)
            {
                p.SetBadge(TeamOf(p));
                p.SetTeamColor(TeamOf(p) == RedTeam ? NetworkPlayer.SlotColors[0] : NetworkPlayer.SlotColors[1]);
                // quicker to turn and pull away, the ball is the hard part (a drift twist keeps its own)
                if (NetworkPlayer.RoundHandling == Cars.CarHandling.Normal) p.SetHandling(Cars.CarHandling.Football);
            }
            PutOut(Played());
            ResetBall();
            PublishScore();
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            lastTickFrame = Time.frameCount;
            if (Players == null || !field || !ball) return;
            // a car out of the stadium and falling: back on its kick-off spot
            foreach (var p in Players)
                if (p && p.IsInWorld && !p.TeleportPending && field.InverseTransformPoint(p.transform.position).y < ballOutHeight * 2f) PlaceAtSpawn(p);
            if (kickoff)
            {
                if (Time.time < kickoffAt) return;
                kickoff = false;
                ResetBall();
                foreach (var p in Players) if (p && p.IsInWorld) p.SetInputEnabled(true);
                return;
            }
            // below the pitch: back on the spot; touches and fire; past the line in a goal mouth: a goal
            var s = Played();
            Vector3 local = field.InverseTransformPoint(ball.position);
            if (local.y < ballOutHeight)
            {
                PutOut(s);
                ResetBall();
                return;
            }
            NoteTouch(s);
            UpdateFire(s, host: true);

            bool inGoalMouth = Mathf.Abs(local.z) < goalHalfWidth && local.y < goalHeight;
            if (!inGoalMouth) return;
            // behind a goal (a rink with play round the back): never a goal from there
            if (goalDepth > 0f && Mathf.Abs(local.x) > goalLine + goalDepth) return;
            if (local.x > goalLine + 0.8f) Score(RedTeam, s);
            else if (local.x < -goalLine - 0.8f) Score(BlueTeam, s);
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
            ResetBall();
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                PlaceAtSpawn(p);
                p.SetInputEnabled(false);
            }
            kickoff = true;
            kickoffAt = Time.time + kickoffPause;
        }

        void ResetBall()
        {
            if (!ball || !field) return;
            var position = field.position + Vector3.up * 2f;
            ball.linearVelocity = Vector3.zero;
            ball.angularVelocity = Vector3.zero;
            ball.position = position;
            ball.transform.position = position;
            if (ball.TryGetComponent(out NetworkTransform networkTransform) && networkTransform.IsSpawned)
                networkTransform.Teleport(position, Quaternion.identity, ball.transform.localScale);
        }

        // the ball's state, made anew when the map (and with it the ball) changes
        BallState Played()
        {
            if (!ball) return null;
            if (played == null || played.Body != ball) played = new BallState(ball);
            return played;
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

        static readonly int TailId = Shader.PropertyToID("_Tail");
        static readonly int BurnId = Shader.PropertyToID("_Burn");
        static Mesh flameMesh;
        Material flameMaterial;
        MaterialPropertyBlock flameBlock;
        Vector3 flameTail = Vector3.up;

        // the flames round a burning ball (CarParty/Fx Fireball): trailing behind its flight, rising when it slows
        void DrawFire(BallState s)
        {
            if (s == null || !s.OnFire || !s.Body) return;
            if (!flameMaterial)
            {
                var shader = Shader.Find("CarParty/Fx Fireball");
                if (!shader) return;
                flameMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (!flameMesh) flameMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            flameBlock ??= new MaterialPropertyBlock();
            float left = s.FireUntil - Time.time;
            float burn = Mathf.Clamp01((FireSeconds - left) / 0.12f) * Mathf.Clamp01(left / 0.4f);
            Vector3 velocity = s.Velocity;
            float speed = velocity.magnitude;
            Vector3 want = speed > 0.1f ? Vector3.Slerp(Vector3.up, -velocity / speed, Mathf.Clamp01(speed / 8f)) : Vector3.up;
            flameTail = Vector3.Slerp(flameTail, want, 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (flameTail.sqrMagnitude < 0.01f) flameTail = Vector3.up;
            float length = Mathf.Lerp(0.5f, 1.9f, Mathf.Clamp01(speed / (FireSpeed * 1.3f)));
            flameBlock.SetVector(TailId, new Vector4(flameTail.x, flameTail.y, flameTail.z, length));
            flameBlock.SetFloat(BurnId, burn);
            var place = Matrix4x4.TRS(s.Body.position, Quaternion.identity, Vector3.one * s.Body.transform.lossyScale.x);
            Graphics.DrawMesh(flameMesh, place, flameMaterial, s.Body.gameObject.layer, null, 0, flameBlock, false, false);
        }

        void OnDestroy()
        {
            if (flameMaterial) Destroy(flameMaterial);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            bool playing = gm && gm.Mode == this && gm.State == GameState.Playing && field;
            // the host finds fire shots in Tick, with the knock; the others here, for the look
            bool hosting = Time.frameCount - lastTickFrame <= 1;
            var crowd = PitchCrowd.Of(this);
            crowd.Breathe(playing);
            if (!playing)
            {
                cheered = -1;
                // between rounds the ball does not burn (a client's tint would outlast the round)
                if (played != null && played.Tinted) Tint(played, false);
                return;
            }
            if (!hosting) UpdateFire(Played(), host: false);
            DrawFire(Played());
            if (!ball) return;
            var s = Played();
            int goalsNow = TeamGoals(0) + TeamGoals(1);
            if (cheered >= 0 && goalsNow > cheered) crowd.Goal();
            cheered = goalsNow;
            crowd.Watch(field.InverseTransformPoint(s.Body.position), field.InverseTransformVector(s.Velocity), goalLine, goalHalfWidth, goalHeight);
            PressBall(s);
        }

        // a heavy ball leaves its track in grass and sand
        void PressBall(BallState s)
        {
            if (!Fx.GroundPress.On) return;
            var at = s.Body.position;
            float r = s.Body.transform.lossyScale.x * 0.5f;
            var under = Physics.Raycast(at, Vector3.down, out var hit, r + 0.12f, ~0, QueryTriggerInteraction.Ignore) ? Surfaces.DriveSurfaces.Of(hit) : null;
            if (under && under.sink > 0f) Fx.GroundPress.Touch(s.Body.transform, hit.point, Mathf.Min(0.45f, r * 0.3f), under);
        }

        // a car gone mid-round leaves its team and the bots' roles; lists it may still sit in are null-checked
        public override void OnPlayerLeft(NetworkPlayer player)
        {
            red.Remove(player);
            if (played != null)
            {
                if (played.LastTouch == player) played.LastTouch = null;
                if (played.BoostToucher == player) played.BoostToucher = null;
                if (played.Shooter == player) played.Shooter = null;
            }
            foreach (var team in strikers.Where(s => s.Value == player).Select(s => s.Key).ToList()) strikers.Remove(team);
        }

        public override List<NetworkPlayer> EndRound()
        {
            kickoff = false;
            PutOut(Played());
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
            if (played != null && played.OnFire) into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.football.fire"));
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
                Icon = played != null && played.OnFire ? HudIcon.Explosion : HudIcon.Ball,
                Position = ball.position,
                Team = -1,
                Primary = true,
                OnScreen = false,
            });
        }
    }
}

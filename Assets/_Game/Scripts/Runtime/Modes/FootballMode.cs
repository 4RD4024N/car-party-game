using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using Unity.Netcode.Components;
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
    /// </summary>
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
        [SerializeField] float ballOutHeight = -6f;
        [Tooltip("Goals that win the round (or the most when the time runs out).")]
        [SerializeField] int goalsToWin = 2;
        [Tooltip("Seconds everyone waits in their half after a goal before the kick-off.")]
        [SerializeField] float kickoffPause = 2.5f;

        // Host: the last team to score (and until when its goal is on everyone's line), the score, and the kick-off wait.
        string scoringTeam;
        float goalShownUntil;
        int redGoals, blueGoals;
        bool kickoff;
        float kickoffAt;
        // Host, for bots: who plays the ball for each team, kept until another is clearly nearer (no flip-flopping).
        readonly Dictionary<string, NetworkPlayer> strikers = new();
        // Host: this round's Kırmızı (everyone else plays for Mavi).
        HashSet<NetworkPlayer> red = new();
        // Host: the last car to touch the ball, and each one's goals this round (a goal is the last toucher's when it
        // plays for the team that scored; for the match's titles).
        NetworkPlayer lastTouch;
        readonly Dictionary<NetworkPlayer, int> goals = new();
        // How far from the ball's middle a car's body counts as touching it (the ball's radius, from its scale, plus a little).
        const float TouchSlack = 0.6f;

        /// <summary>The pitch's frame: centre at the kick-off spot, +X toward Mavi's goal.</summary>
        public Transform Field => field;
        public float GoalLine => goalLine;

        public override string DisplayName => "FUTBOL";
        public override bool PlaysInTeams => true;
        public override string Instructions => GoalsToWin <= 1
            ? "Topu rakip takımın rengindeki kaleye sok! İlk gol turu kazandırır."
            : $"Topu rakip takımın rengindeki kaleye sok! {GoalsToWin} gol atan takım turu kazanır.";
        public override bool IsRoundOver => redGoals >= GoalsToWin || blueGoals >= GoalsToWin || TimeRemaining <= 0f;

        /// <summary>This mode's own goals to win a round (the room's settings may ask for another number).</summary>
        public int OwnGoalsToWin => Mathf.Max(1, goalsToWin);

        // The host's goals to win the round (the room's settings), or this mode's own.
        int GoalsToWin => GameManager.Instance ? GameManager.Instance.Rules.GoalsValue(Mathf.Max(1, goalsToWin)) : Mathf.Max(1, goalsToWin);

        public override string Status => scoringTeam != null && Time.time < goalShownUntil
            ? $"GOOOL! {scoringTeam} attı!   KIRMIZI {redGoals} - {blueGoals} MAVİ"
            : $"KIRMIZI {redGoals} - {blueGoals} MAVİ   ·   {Seconds(TimeRemaining)} sn";

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, count) in goals)
                if (p && count > 0) yield return ("Golcü", "gol", p, count);
        }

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

        // Bots get round behind the ball (on the side away from the goal they attack), then drive it in.
        // Kırmızı attacks Mavi's goal at +X, Mavi Kırmızı's at -X.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!ball || !field || kickoff) return BotGoal.None;
            string team = TeamOf(bot);
            float side = team == RedTeam ? 1f : -1f;
            Vector3 goal = field.TransformPoint(new Vector3(side * (goalLine + 1f), 0f, 0f));
            Vector3 ownGoal = field.TransformPoint(new Vector3(-side * goalLine, 0f, 0f));
            // Where the ball is going, not where it is: further ahead the longer the bot takes to get there.
            Vector3 rolling = ball.linearVelocity;
            rolling.y = 0f;
            float toBall = Vector3.Distance(bot.transform.position, ball.position);
            float ownSpeed = bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f;
            Vector3 b = ball.position + rolling * Mathf.Clamp(toBall / Mathf.Max(8f, ownSpeed + 4f), 0.2f, 1.2f);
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
                return BotGoal.DriveTo(goal - attack.normalized * 8f + across * goalHalfWidth, 18f);
            }
            Vector3 toGoal = goal - b;
            toGoal.y = 0f;
            Vector3 dir = toGoal.normalized;
            Vector3 fromBall = bot.transform.position - b;
            fromBall.y = 0f;
            float behind = -Vector3.Dot(fromBall, dir);
            Vector3 approachDir = -fromBall.normalized;
            if (behind > 1.5f && Vector3.Angle(approachDir, dir) < 30f)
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
            if (!goalSide)
            {
                Vector3 lateral = Vector3.Cross(Vector3.up, toGoal.normalized);
                float sideOf = Vector3.Dot(fromBall, lateral) >= 0f ? 1f : -1f;
                return BotGoal.DriveTo(ownGoal - toGoal.normalized * 3f + lateral * sideOf * (goalHalfWidth + 3f), 22f, boost: true);
            }
            // Close, or coming at the goal fast: out to it and clear it.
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
            kickoff = false;
            strikers.Clear();
            lastTouch = null;
            goals.Clear();
            foreach (var p in players)
            {
                p.SetBadge(TeamOf(p));
                p.SetTeamColor(TeamOf(p) == RedTeam ? NetworkPlayer.SlotColors[0] : NetworkPlayer.SlotColors[1]);
            }
            ResetBall();
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            if (!field || !ball) return;
            if (kickoff)
            {
                if (Time.time < kickoffAt) return;
                // The kick-off: the ball on the spot again (whatever nudged it), everyone off.
                kickoff = false;
                ResetBall();
                foreach (var p in Players) if (p && p.IsInWorld) p.SetInputEnabled(true);
                return;
            }
            Vector3 local = field.InverseTransformPoint(ball.position);
            if (local.y < ballOutHeight)
            {
                ResetBall();
                return;
            }
            NoteTouch();

            bool inGoalMouth = Mathf.Abs(local.z) < goalHalfWidth && local.y < goalHeight;
            if (!inGoalMouth) return;
            if (local.x > goalLine + 0.8f) Score(RedTeam);
            else if (local.x < -goalLine - 0.8f) Score(BlueTeam);
        }

        // Host: the car whose body is on the ball now (the nearest, with several) is the last to have touched it.
        void NoteTouch()
        {
            if (Players == null) return;
            float reach = ball.transform.lossyScale.x * 0.5f + TouchSlack;
            NetworkPlayer nearest = null;
            float best = reach;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                float d = Blasts.BodyDistance(p, ball.position);
                if (d > best) continue;
                best = d;
                nearest = p;
            }
            if (nearest) lastTouch = nearest;
        }

        void Score(string team)
        {
            scoringTeam = team;
            goalShownUntil = Time.time + 3f;
            if (team == RedTeam) redGoals++;
            else blueGoals++;
            // The scorer: the last one on the ball, when it plays for the side that scored (an own goal is nobody's).
            if (lastTouch && TeamOf(lastTouch) == team) goals[lastTouch] = goals.GetValueOrDefault(lastTouch) + 1;
            lastTouch = null;
            if (GameManager.Instance) GameManager.Instance.Celebrate(ball.position);
            if (IsRoundOver) return;
            // Not the last: back to the halves, the ball on the spot, a moment's wait for the kick-off.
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
            var position = field.position + Vector3.up * 2f;
            ball.linearVelocity = Vector3.zero;
            ball.angularVelocity = Vector3.zero;
            ball.position = position;
            ball.transform.position = position;
            if (ball.TryGetComponent(out NetworkTransform networkTransform) && networkTransform.IsSpawned)
                networkTransform.Teleport(position, Quaternion.identity, ball.transform.localScale);
        }

        // A car gone mid-round: off its team and out of the bots' roles; the lists it may still sit in are read with
        // null checks (EndRound, GetBotGoal), and a kick-off wait runs on for whoever is left.
        public override void OnPlayerLeft(NetworkPlayer player)
        {
            red.Remove(player);
            if (lastTouch == player) lastTouch = null;
            foreach (var team in strikers.Where(s => s.Value == player).Select(s => s.Key).ToList()) strikers.Remove(team);
        }

        public override List<NetworkPlayer> EndRound()
        {
            kickoff = false;
            string winner = redGoals > blueGoals ? RedTeam : blueGoals > redGoals ? BlueTeam : null;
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

        public override string DescribeForPlayer(NetworkPlayer player) =>
            TeamOf(player) == RedTeam ? "Takımın: KIRMIZI   ·   MAVİ kaleye at" : "Takımın: MAVİ   ·   KIRMIZI kaleye at";
    }
}

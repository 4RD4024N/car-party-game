using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Car football: two teams by slot (even = Kırmızı, odd = Mavi), one big host-simulated ball.
    /// Each team defends the goal of its colour: Kırmızı's is at -X, Mavi's at +X.
    /// The first goal wins the round for the scoring team.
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

        string scoringTeam;

        /// <summary>The pitch's frame: centre at the kick-off spot, +X toward Mavi's goal.</summary>
        public Transform Field => field;
        public float GoalLine => goalLine;

        public override string DisplayName => "FUTBOL";
        public override string Instructions => "Topu rakip takımın rengindeki kaleye sok! İlk gol turu kazandırır.";
        public override bool IsRoundOver => scoringTeam != null || TimeRemaining <= 0f;

        public override string Status => scoringTeam != null
            ? $"GOOOL! {scoringTeam} takımı attı!"
            : $"KIRMIZI vs MAVİ   ·   {Seconds(TimeRemaining)} sn";

        public static string TeamOf(NetworkPlayer player) => player.Slot % 2 == 0 ? RedTeam : BlueTeam;

        // Bots get round behind the ball (on the side away from the goal they attack), then drive it in.
        // Kırmızı attacks Mavi's goal at +X, Mavi Kırmızı's at -X.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!ball) return BotGoal.None;
            float side = TeamOf(bot) == RedTeam ? 1f : -1f;
            Vector3 goal = field.TransformPoint(new Vector3(side * (goalLine + 1f), 0f, 0f));
            Vector3 b = ball.position;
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
            return BotGoal.DriveTo(spot, 14f);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            scoringTeam = null;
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
            Vector3 local = field.InverseTransformPoint(ball.position);
            if (local.y < ballOutHeight)
            {
                ResetBall();
                return;
            }

            bool inGoalMouth = Mathf.Abs(local.z) < goalHalfWidth && local.y < goalHeight;
            if (!inGoalMouth) return;
            if (local.x > goalLine + 0.8f) Score(RedTeam);
            else if (local.x < -goalLine - 0.8f) Score(BlueTeam);
        }

        void Score(string team)
        {
            scoringTeam = team;
            if (GameManager.Instance) GameManager.Instance.Celebrate(ball.position);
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

        public override List<NetworkPlayer> EndRound()
        {
            var winners = scoringTeam == null
                ? new List<NetworkPlayer>()
                : Players.Where(p => p && TeamOf(p) == scoringTeam).ToList();
            foreach (var p in Players.Where(p => p))
            {
                p.SetBadge(string.Empty);
                p.SetTeamColor();
            }
            return winners;
        }

        public override string DescribeForPlayer(NetworkPlayer player) =>
            TeamOf(player) == RedTeam ? "Takımın: KIRMIZI   ·   MAVİ kaleye at" : "Takımın: MAVİ   ·   KIRMIZI kaleye at";
    }
}

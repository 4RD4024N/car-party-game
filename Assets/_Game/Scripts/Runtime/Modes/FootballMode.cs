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

        public override string DisplayName => "FUTBOL";
        public override string Instructions => "Topu rakip takımın rengindeki kaleye sok! İlk gol turu kazandırır.";
        public override bool IsRoundOver => scoringTeam != null || TimeRemaining <= 0f;

        public override string Status => scoringTeam != null
            ? $"GOOOL! {scoringTeam} takımı attı!"
            : $"KIRMIZI vs MAVİ   ·   {Seconds(TimeRemaining)} sn";

        public static string TeamOf(NetworkPlayer player) => player.Slot % 2 == 0 ? RedTeam : BlueTeam;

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

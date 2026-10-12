using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Push everyone off the platform; the last car standing scores.</summary>
    public class SumoMode : GameMode
    {
        [SerializeField] float eliminationHeight = -3f;

        readonly List<NetworkPlayer> alive = new();
        int startingPlayers;

        public override string DisplayName => "SUMO";
        public override string Instructions => "Rakiplerini platformdan it! Ayakta kalan son araba kazanır.";
        public IReadOnlyList<NetworkPlayer> Alive => alive;
        public override string Status => $"Ayakta kalan: {alive.Count}   ·   {Seconds(TimeRemaining)} sn";

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (startingPlayers > 1 ? alive.Count <= 1 : alive.Count == 0);

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            alive.Clear();
            alive.AddRange(players);
            startingPlayers = players.Count;
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                var player = alive[i];
                if (!player)
                {
                    alive.RemoveAt(i);
                    continue;
                }
                if (player.transform.position.y >= eliminationHeight) continue;
                player.SetInWorld(false);
                alive.RemoveAt(i);
            }
        }

        public override void OnPlayerLeft(NetworkPlayer player) => alive.Remove(player);

        public override List<NetworkPlayer> EndRound() => new(alive);

        // Bots ram the nearest car, and pull back to the middle when they get near the edge.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            Vector3 center = SpawnCenter;
            float ring = 0f;
            foreach (var s in spawnPoints) ring += Flat(s.position - center).magnitude;
            ring = spawnPoints.Length > 0 ? ring / spawnPoints.Length : 10f;
            if (Flat(bot.transform.position - center).magnitude > ring + 2f) return BotGoal.DriveTo(center, 12f);
            var target = NearestOpponent(bot, alive.Contains);
            if (!target) return BotGoal.DriveTo(center, 0f);
            float distance = Vector3.Distance(target.transform.position, bot.transform.position);
            return BotGoal.DriveTo(target.transform.position, 28f, boost: distance < 18f);
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

    }
}

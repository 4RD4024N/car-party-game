using System.Collections.Generic;
using System.Linq;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Hold the ring in the middle of the platform: time only counts while you are the only car inside.
    /// First to <see cref="targetSeconds"/> (or the most time when the clock runs out) scores.
    /// Cars pushed off the platform come back after a short delay.
    /// </summary>
    public class KingOfTheHillMode : GameMode
    {
        [SerializeField] Transform hill;
        [SerializeField] float hillRadius = 4.5f;
        [SerializeField] float targetSeconds = 15f;
        [SerializeField] float fallHeight = -3f;
        [SerializeField] float respawnDelay = 1.5f;

        readonly Dictionary<NetworkPlayer, float> held = new();
        readonly Dictionary<NetworkPlayer, float> respawnAt = new();
        NetworkPlayer king;
        bool contested;

        public override string DisplayName => "TAÇ KAPMA";
        public override string Instructions => "Ortadaki halkada tek başına kal! Süresi dolan ilk kral kazanır.";

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || held.Values.Any(t => t >= targetSeconds) || (Players != null && Players.Count == 0);

        public override string Status
        {
            get
            {
                string crown = king ? $"Kral: {king.DisplayName}" : contested ? "Halka çekişmeli!" : "Halka boş";
                var leader = held.OrderByDescending(h => h.Value).FirstOrDefault();
                string lead = leader.Key ? $"   ·   Lider: {leader.Key.DisplayName} {leader.Value:0}/{targetSeconds:0}" : "";
                return $"{crown}{lead}   ·   {Seconds(TimeRemaining)} sn";
            }
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            held.Clear();
            respawnAt.Clear();
            foreach (var p in players) held[p] = 0f;
            king = null;
            contested = false;
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            HandleFalls();

            var inside = Players.Where(p => p && p.IsInWorld && InHill(p)).ToList();
            contested = inside.Count > 1;
            var newKing = inside.Count == 1 ? inside[0] : null;
            if (newKing != king)
            {
                if (king) king.SetBadge(string.Empty);
                if (newKing) newKing.SetBadge("KRAL");
                king = newKing;
            }

            if (!king) return;
            held[king] = held.GetValueOrDefault(king) + deltaTime;
            king.SetModeValue(Mathf.FloorToInt(held[king]));
        }

        bool InHill(NetworkPlayer p)
        {
            Vector3 offset = p.transform.position - hill.position;
            return new Vector2(offset.x, offset.z).magnitude <= hillRadius && Mathf.Abs(offset.y) < 2.5f;
        }

        void HandleFalls()
        {
            foreach (var p in Players)
            {
                if (!p) continue;
                if (respawnAt.TryGetValue(p, out float time))
                {
                    if (Time.time < time) continue;
                    respawnAt.Remove(p);
                    PlaceAtSpawn(p);
                    p.SetInWorld(true);
                }
                else if (p.IsInWorld && p.transform.position.y < fallHeight && !p.TeleportPending)
                {
                    p.SetInWorld(false);
                    respawnAt[p] = Time.time + respawnDelay;
                }
            }
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            held.Remove(player);
            respawnAt.Remove(player);
            if (king == player) king = null;
        }

        public override List<NetworkPlayer> EndRound()
        {
            if (king) king.SetBadge(string.Empty);
            king = null;
            float best = held.Count > 0 ? held.Values.Max() : 0f;
            if (best < 1f) return new List<NetworkPlayer>();
            return held.Where(h => h.Key && Mathf.Approximately(h.Value, best)).Select(h => h.Key).ToList();
        }

        public override string DescribeForPlayer(NetworkPlayer player) =>
            $"Halkada geçen süren: {player.ModeValue}/{targetSeconds:0} sn";
    }
}

using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Push everyone off the arena; the last car standing scores. Each round is played on one of the
    /// <see cref="SumoArenaSet"/>'s arenas (shapes, holes, levels, obstacles); falling below its floor eliminates.
    /// </summary>
    public class SumoMode : GameMode
    {
        [Tooltip("Without an arena set: eliminated below this height.")]
        [SerializeField] float eliminationHeight = -3f;
        [SerializeField] SumoArenaSet arenas;
        [Tooltip("Eliminated this far below the arena's floor.")]
        [SerializeField] float eliminationDepth = 3f;
        [SerializeField] float spawnLift = 0.3f;

        SumoArenaSet.Arena arena;

        readonly List<NetworkPlayer> alive = new();
        int startingPlayers;

        public override string DisplayName => "SUMO";
        public override string Instructions => "Rakiplerini platformdan it! Ayakta kalan son araba kazanır.";
        public IReadOnlyList<NetworkPlayer> Alive => alive;
        public override string Status => $"Ayakta kalan: {alive.Count}   ·   {Seconds(TimeRemaining)} sn";

        /// <summary>This round's arena (null without an arena set).</summary>
        public SumoArenaSet.Arena Arena => arena;

        float EliminationHeight => arena != null ? arena.FloorY - eliminationDepth : eliminationHeight;

        public override void PrepareRound()
        {
            if (arenas) arena = arenas.Pick(needHill: false);
        }

        public override Pose GetSpawnPose(int slot) => arena != null ? arena.SpawnPose(slot, spawnLift) : base.GetSpawnPose(slot);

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
                if (player.transform.position.y >= EliminationHeight) continue;
                player.SetInWorld(false);
                alive.RemoveAt(i);
            }
        }

        public override void OnPlayerLeft(NetworkPlayer player) => alive.Remove(player);

        public override List<NetworkPlayer> EndRound() => new(alive);

        // Bots ram the nearest car, but never drive at an edge: when there's no floor ahead (an edge, the donut's
        // hole, a gap between islands) they head back to the nearest start spot, which is always on solid ground.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            Vector3 position = bot.transform.position;
            Vector3 forward = Flat(bot.transform.forward).normalized;
            if (!FloorAt(position + forward * 6f)) return BotGoal.DriveTo(SafeSpot(position), 10f);
            var target = NearestOpponent(bot, alive.Contains);
            if (!target) return BotGoal.DriveTo(SafeSpot(position), 0f);
            Vector3 toTarget = Flat(target.transform.position - position);
            float distance = toTarget.magnitude;
            if (distance > 8f && !FloorAt(position + toTarget.normalized * 7f)) return BotGoal.DriveTo(SafeSpot(position), 12f);
            return BotGoal.DriveTo(target.transform.position, 28f, boost: distance < 18f);
        }

        // Solid, fixed ground under a point (props and cars don't count).
        bool FloorAt(Vector3 point)
        {
            float floor = arena != null ? arena.FloorY : EliminationHeight + 3f;
            var origin = new Vector3(point.x, Mathf.Max(point.y, floor) + 4f, point.z);
            return Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 7f + Mathf.Max(0f, point.y - floor), ~0,
                       QueryTriggerInteraction.Ignore)
                   && !hit.rigidbody && hit.point.y > floor - 0.5f;
        }

        Vector3 SafeSpot(Vector3 from)
        {
            var spots = arena != null ? arena.spawns : spawnPoints;
            Vector3 best = arena != null && arena.center ? arena.center.position : SpawnCenter;
            float bestDistance = float.MaxValue;
            foreach (var s in spots)
            {
                if (!s) continue;
                float d = Flat(s.position - from).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = s.position;
                }
            }
            return best;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

    }
}

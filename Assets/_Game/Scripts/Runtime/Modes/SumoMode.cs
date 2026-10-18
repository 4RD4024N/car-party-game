using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Push everyone off the arena; the last car standing scores. Each round is played on one of the
    /// <see cref="SumoArenaSet"/>'s arenas (shapes, holes, levels, obstacles); falling below its floor eliminates.
    /// With the host's team sumo (<see cref="MatchRules.SumoTeams"/>) it is Kırmızı against Mavi, in the sizes the
    /// host set: the last team with a car standing scores, every one of its players.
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

        public const string RedTeam = "KIRMIZI";
        public const string BlueTeam = "MAVİ";
        static readonly Color32 Red = new(230, 60, 50, 255);
        static readonly Color32 Blue = new(40, 120, 240, 255);

        readonly List<NetworkPlayer> alive = new();
        int startingPlayers;
        // Host, in team sumo: this round's Kırmızı and everyone in it (null: everyone for themselves).
        HashSet<NetworkPlayer> red;
        List<NetworkPlayer> everyone = new();

        bool TeamPlay => red != null;
        bool IsRed(NetworkPlayer p) => red != null && red.Contains(p);
        int RedAlive => alive.Count(IsRed);
        int BlueAlive => alive.Count - RedAlive;

        public override string DisplayName => "SUMO";
        public override string Instructions => GameManager.Instance && GameManager.Instance.Rules.SumoTeams
            ? "Takım sumo: rakip takımı platformdan it! Arabası ayakta kalan son takım kazanır."
            : "Rakiplerini platformdan it! Ayakta kalan son araba kazanır.";
        public IReadOnlyList<NetworkPlayer> Alive => alive;
        public override string Status => TeamPlay
            ? $"KIRMIZI {RedAlive}  -  {BlueAlive} MAVİ ayakta   ·   {Seconds(TimeRemaining)} sn"
            : $"Ayakta kalan: {alive.Count}   ·   {Seconds(TimeRemaining)} sn";

        /// <summary>This round's arena (null without an arena set).</summary>
        public SumoArenaSet.Arena Arena => arena;

        float EliminationHeight => arena != null ? arena.FloorY - eliminationDepth : eliminationHeight;

        public override void PrepareRound()
        {
            if (arenas) arena = arenas.Pick(needHill: false);
            var gm = GameManager.Instance;
            var players = NetworkPlayer.All;
            red = gm && gm.Rules.SumoTeams && players.Count >= 2 ? Teams.FirstTeam(players, gm.Rules.SumoRedCount(players.Count)) : null;
        }

        public override Pose GetSpawnPose(int slot) => arena != null ? arena.SpawnPose(slot, spawnLift) : base.GetSpawnPose(slot);

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (TeamPlay ? RedAlive == 0 || BlueAlive == 0
                : startingPlayers > 1 ? alive.Count <= 1 : alive.Count == 0);

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            alive.Clear();
            alive.AddRange(players);
            startingPlayers = players.Count;
            everyone = new List<NetworkPlayer>(players);
            if (!TeamPlay) return;
            foreach (var p in players)
            {
                p.SetTeamColor(IsRed(p) ? Red : Blue);
                p.SetBadge(IsRed(p) ? RedTeam : BlueTeam);
            }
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

        public override List<NetworkPlayer> EndRound()
        {
            if (!TeamPlay) return new List<NetworkPlayer>(alive);
            // The team with more cars standing - the only one left, or the stronger at the whistle - wins, every
            // player of it; as many each is a draw.
            int redLeft = RedAlive, blueLeft = BlueAlive;
            bool? redWins = redLeft > blueLeft ? true : blueLeft > redLeft ? false : null;
            var winners = redWins == null ? new List<NetworkPlayer>()
                : everyone.Where(p => p && IsRed(p) == redWins.Value).ToList();
            foreach (var p in everyone.Where(p => p))
            {
                p.SetBadge(string.Empty);
                p.SetTeamColor();
            }
            red = null;
            return winners;
        }

        // Bots ram the nearest car, but never drive at an edge: when there's no floor ahead (an edge, the donut's
        // hole, a gap between islands) they head back to the nearest start spot, which is always on solid ground.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            Vector3 position = bot.transform.position;
            Vector3 forward = Flat(bot.transform.forward).normalized;
            if (!FloorAt(position + forward * 6f)) return BotGoal.DriveTo(SafeSpot(position), 10f);
            bool botRed = IsRed(bot);
            var target = NearestOpponent(bot, p => alive.Contains(p) && (!TeamPlay || IsRed(p) != botRed));
            if (!target) return BotGoal.DriveTo(SafeSpot(position), 0f);
            // Where it will be, and the way out from the middle through it: hit it from the middle's side so the shove
            // drives it toward the drop, not along the edge or back into the middle.
            Vector3 meet = Intercept(bot, target, 1.2f);
            Vector3 outward = Flat(meet - ArenaMiddle);
            Vector3 toMeet = Flat(meet - position);
            float distance = toMeet.magnitude;
            outward = outward.sqrMagnitude > 1f ? outward.normalized : toMeet.normalized;
            // On the wrong side of it (between it and the drop, or level with it): round to its inside first - but
            // the reckless ones ram straight in.
            if (distance > 9f && Aggression(bot) < 0.75f && Vector3.Dot(-toMeet.normalized, -outward) < 0.2f)
            {
                Vector3 inside = meet - outward * 9f;
                if (FloorAt(inside)) return BotGoal.DriveTo(inside, 16f);
            }
            if (distance > 8f && !FloorAt(position + toMeet.normalized * 7f)) return BotGoal.DriveTo(SafeSpot(position), 12f);
            return BotGoal.DriveTo(meet + outward * 2f, 28f, boost: distance < 18f);
        }

        Vector3 ArenaMiddle => arena != null && arena.center ? arena.center.position : SpawnCenter;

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

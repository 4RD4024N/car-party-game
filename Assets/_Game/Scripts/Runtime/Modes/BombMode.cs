using System.Collections.Generic;
using System.Linq;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Hot potato with cars: one car carries a bomb with a fuse and passes it on by touching another car.
    /// When the fuse runs out the carrier explodes and is out; a new bomb goes to a random survivor.
    /// The carrier's car handles better (more grip, a sharper turn) so it can catch someone.
    /// The last car standing scores.
    /// </summary>
    public class BombMode : GameMode
    {
        [Tooltip("Seconds a new bomb's fuse lasts (random in this range).")]
        [SerializeField] Vector2 fuseSeconds = new(28f, 38f);
        [Tooltip("Car centres closer than this count as touching.")]
        [SerializeField] float passDistance = 3.8f;
        [Tooltip("The new carrier cannot hand the bomb straight back for this long.")]
        [SerializeField] float passCooldown = 1f;
        [SerializeField] float fallHeight = -5f;

        readonly List<NetworkPlayer> alive = new();
        NetworkPlayer carrier;
        float fuse;
        float lastPassTime;
        int startingPlayers;

        public override string DisplayName => "BOMBA";
        public override string Instructions => "Bombayı başkasına çarparak geçir! Süre bitince bomba kimdeyse patlar.";

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (startingPlayers > 1 ? alive.Count <= 1 : alive.Count == 0);

        public override string Status => carrier
            ? $"Bomba: {carrier.DisplayName}   ·   {Seconds(fuse)} sn   ·   Ayakta: {alive.Count}"
            : $"Ayakta: {alive.Count}";

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            alive.Clear();
            alive.AddRange(players);
            startingPlayers = players.Count;
            carrier = null;
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            alive.RemoveAll(p => !p);

            foreach (var p in alive.ToList())
                if (p.transform.position.y < fallHeight && !p.TeleportPending) Eliminate(p, explode: false);

            if (!carrier && alive.Count > 0) GiveBomb(alive[Random.Range(0, alive.Count)]);
            if (!carrier) return;

            fuse -= deltaTime;
            if (fuse <= 0f)
            {
                Eliminate(carrier, explode: true);
                return;
            }

            if (Time.time - lastPassTime < passCooldown) return;
            foreach (var other in alive)
            {
                if (other == carrier) continue;
                if (Vector3.Distance(other.transform.position, carrier.transform.position) > passDistance) continue;
                Pass(other);
                break;
            }
        }

        void GiveBomb(NetworkPlayer player)
        {
            fuse = Random.Range(fuseSeconds.x, fuseSeconds.y);
            carrier = player;
            carrier.SetBadge("BOMBA");
            carrier.SetHandlingBoost(true);
            lastPassTime = Time.time;
        }

        void Pass(NetworkPlayer to)
        {
            carrier.SetBadge(string.Empty);
            carrier.SetHandlingBoost(false);
            carrier = to;
            carrier.SetBadge("BOMBA");
            carrier.SetHandlingBoost(true);
            lastPassTime = Time.time;
        }

        void Eliminate(NetworkPlayer player, bool explode)
        {
            if (explode) player.PlayExplosion();
            player.SetBadge(string.Empty);
            player.SetHandlingBoost(false);
            player.SetInWorld(false);
            alive.Remove(player);
            if (carrier == player) carrier = null; // the next Tick hands a fresh bomb to a survivor
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            alive.Remove(player);
            if (carrier == player) carrier = null;
        }

        // The bomb carrier chases the nearest car; everyone else keeps away from it, circling the arena.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!alive.Contains(bot) || !carrier) return BotGoal.None;
            if (bot == carrier)
            {
                var target = NearestOpponent(bot, alive.Contains);
                return target ? BotGoal.DriveTo(target.transform.position, 30f, boost: true) : BotGoal.None;
            }
            Vector3 center = SpawnCenter;
            Vector3 away = bot.transform.position - carrier.transform.position;
            Vector3 out_ = bot.transform.position - center;
            away.y = out_.y = 0f;
            Vector3 heading = (away.normalized + out_.normalized * 0.6f).normalized;
            if (heading.sqrMagnitude < 0.01f) heading = Vector3.forward;
            return BotGoal.DriveTo(center + heading * 22f, 22f, boost: away.magnitude < 10f);
        }

        public override List<NetworkPlayer> EndRound()
        {
            if (carrier)
            {
                carrier.SetBadge(string.Empty);
                carrier.SetHandlingBoost(false);
            }
            carrier = null;
            return new List<NetworkPlayer>(alive); // the last survivor (or everyone left when time runs out)
        }

        public override string DescribeForPlayer(NetworkPlayer player) =>
            player.Badge == "BOMBA" ? "BOMBA SENDE! Birine çarp! (Aracın daha çevik)" : "Bombacıdan kaç!";
    }
}

using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Hot potato with cars: one car carries a bomb with a fuse and passes it on by touching another car.
    /// When the fuse runs out the carrier explodes and is out; a new bomb goes to a random survivor.
    /// The carrier's car handles better (more grip, a sharper turn) so it can catch someone.
    /// The last car standing scores.
    /// A pass is a touch seen on the host (the carrier's hull, a little enlarged) or a crash between the two reported by
    /// either car's own machine: a guest sees its hit first, and the host sees the guest's car a little in the past.
    /// </summary>
    public class BombMode : GameMode
    {
        [Tooltip("Seconds a new bomb's fuse lasts (random in this range).")]
        [SerializeField] Vector2 fuseSeconds = new(28f, 38f);
        [Tooltip("How far beyond the carrier's hull another car counts as touching it (on the host's view).")]
        [SerializeField] float passReach = 0.6f;
        [Tooltip("The new carrier cannot hand the bomb straight back for this long.")]
        [SerializeField] float passCooldown = 1f;
        [SerializeField] float fallHeight = -5f;

        readonly List<NetworkPlayer> alive = new();
        NetworkPlayer carrier;
        float fuse;
        float lastPassTime;
        int startingPlayers;
        bool playing;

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

        public override void OnPlayingStarted()
        {
            playing = true;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            NetworkPlayer.CarsCollided += OnCarsCollided;
        }

        void OnDisable() => NetworkPlayer.CarsCollided -= OnCarsCollided;

        // A crash reported between the carrier and another car passes the bomb, however soft.
        void OnCarsCollided(NetworkPlayer victim, NetworkPlayer by, float byInto, float victimInto)
        {
            var gm = GameManager.Instance;
            if (!playing || !carrier || !gm || gm.Mode != this || gm.State != GameState.Playing) return;
            if (Time.time - lastPassTime < passCooldown) return;
            if (victim == carrier && alive.Contains(by)) Pass(by);
            else if (by == carrier && alive.Contains(victim)) Pass(victim);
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
            var touched = Touching(carrier);
            if (touched) Pass(touched);
        }

        static readonly Collider[] Near = new Collider[24];

        // The nearest other live car within reach of the carrier's hull, on the host's view.
        NetworkPlayer Touching(NetworkPlayer from)
        {
            var hull = from.GetComponent<BoxCollider>();
            if (!hull) return null;
            var t = hull.transform;
            Vector3 middle = t.TransformPoint(hull.center);
            Vector3 extents = Vector3.Scale(hull.size * 0.5f, t.lossyScale) + Vector3.one * passReach;
            int count = Physics.OverlapBoxNonAlloc(middle, extents, Near, t.rotation, ~0, QueryTriggerInteraction.Ignore);
            NetworkPlayer nearest = null;
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var body = Near[i].attachedRigidbody;
                var p = body ? body.GetComponent<NetworkPlayer>() : null;
                if (!p || p == from || !alive.Contains(p) || !p.IsInWorld) continue;
                float d = (p.transform.position - middle).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = p;
                }
            }
            return nearest;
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
                return target ? BotGoal.DriveTo(Intercept(bot, target, 1.4f), 30f, boost: true) : BotGoal.None;
            }
            // The others: the best of eight headings - away from the carrier, off the line it is driving down when it
            // is close (a sidestep, not a straight run it will catch), and not far from the middle (no corners).
            Vector3 center = SpawnCenter;
            Vector3 position = bot.transform.position;
            Vector3 away = position - carrier.transform.position;
            away.y = 0f;
            float danger = away.magnitude;
            away = danger > 0.1f ? away / danger : Vector3.forward;
            Vector3 chasing = carrier.Car ? carrier.Car.Velocity : carrier.transform.forward;
            chasing.y = 0f;
            chasing = chasing.sqrMagnitude > 0.5f ? chasing.normalized : carrier.transform.forward;
            Vector3 best = position + away * 20f;
            float bestScore = float.MinValue;
            for (int k = 0; k < 8; k++)
            {
                Vector3 d = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward;
                Vector3 spot = position + d * 20f;
                Vector3 fromMiddle = spot - center;
                fromMiddle.y = 0f;
                float score = Vector3.Dot(d, away) * 2f - fromMiddle.magnitude * 0.06f
                              - (danger < 15f ? Mathf.Max(0f, Vector3.Dot(d, chasing)) * 1.5f : 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = spot;
                }
            }
            return BotGoal.DriveTo(best, danger < 25f ? 26f : 16f, boost: danger < 12f);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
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

using System;
using System.Collections.Generic;
using CarParty.Modes;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Core
{
    // The eliminated are not out of the game: in the modes that say so (GameMode.Chaos) anyone out of the round flies a
    // drone over it and drops something on the ones still in. The host decides what lands and what it does; every
    // machine draws it (ChaosDrone).
    public partial class GameManager
    {
        /// <summary>Seconds between one drone's drops.</summary>
        public const float ChaosCooldown = 12f;
        /// <summary>Seconds from the drop to the landing: the ring on the ground is the warning.</summary>
        public const float ChaosFallSeconds = 1.1f;
        /// <summary>Seconds an oil slick stays on the ground.</summary>
        public const float ChaosOilSeconds = 9f;

        const float ChaosCooldownSlack = 0.3f;  // a client's clock and the network's delay
        const float ChaosCreditSeconds = 6f;    // a car hit and out within this long: the drone's doing
        const float ChaosReach = 120f;          // a drop this far from every car is not a real one
        const float ChaosOilRespin = 2f;        // the same car spun again by the same slick
        const float BotDroneSendInterval = 0.2f;

        /// <summary>How far what is dropped reaches.</summary>
        public static float ChaosRadius(ChaosKind kind) => kind switch { ChaosKind.Oil => 5f, ChaosKind.Crack => 9f, _ => 5.5f };

        /// <summary>A drop's reach in the mode now being played (<see cref="GameMode.ChaosRadiusScale"/>).</summary>
        public static float ChaosRadiusNow(ChaosKind kind)
        {
            var mode = Instance ? Instance.Mode : null;
            return ChaosRadius(kind) * (mode ? mode.ChaosRadiusScale : 1f);
        }

        /// <summary>A drone just earned its owner a point (every machine).</summary>
        public static event Action<NetworkPlayer> ChaosScored;

        sealed class ChaosStrike
        {
            public NetworkPlayer by;
            public Vector3 at;
            public float landsAt;
            public ChaosKind kind;
        }

        sealed class ChaosSlick
        {
            public NetworkPlayer by;
            public Vector3 at;
            public float until;
            public readonly Dictionary<NetworkPlayer, float> lastHit = new();
        }

        // Server
        readonly Dictionary<ulong, float> chaosReadyAt = new();
        readonly List<ChaosStrike> chaosStrikes = new();
        readonly List<ChaosSlick> chaosSlicks = new();
        readonly Dictionary<NetworkPlayer, (NetworkPlayer by, float until)> chaosCredit = new();
        readonly List<NetworkPlayer> chaosCreditDone = new();
        readonly HashSet<ulong> chaosScoredThisRound = new();
        readonly Dictionary<ulong, (NetworkPlayer target, float nextStrike)> botDrones = new();
        float nextBotDroneSend;

        /// <summary>Drones fly over this round (the host's setting, a mode that has them, while it is played).</summary>
        public bool ChaosOpen => IsSpawned && State == GameState.Playing && !Rules.NoChaos && Mode && Mode.Chaos != ChaosKind.None;

        /// <summary><paramref name="player"/> is out of the round and may fly.</summary>
        public bool CanFlyDrone(NetworkPlayer player) => ChaosOpen && player && !player.IsInWorld;

        // ================= From the drone's machine =================

        /// <summary>Any machine: this machine's drone drops <paramref name="kind"/> at <paramref name="at"/>.</summary>
        public void RequestChaosStrike(Vector3 at, ChaosKind kind) => ChaosStrikeRpc(at, (byte)kind);

        /// <summary>Any machine: this machine's drone drops the mode's own (<see cref="GameMode.Chaos"/>) at <paramref name="at"/>.</summary>
        public void RequestChaosStrike(Vector3 at) => RequestChaosStrike(at, Mode ? Mode.Chaos : ChaosKind.None);

        /// <summary>Any machine: where this machine's drone is, for the others to see it.</summary>
        public void SendDronePosition(Vector3 position) => ChaosDroneRpc(position);

        [Rpc(SendTo.Server)]
        void ChaosStrikeRpc(Vector3 at, byte kind, RpcParams rpcParams = default)
        {
            var by = HumanOf(rpcParams.Receive.SenderClientId);
            if (!CanFlyDrone(by) || !Finite(at) || !NearSomeCar(at) || !Mode.ChaosAllows((ChaosKind)kind)) return;
            ServerChaosStrike(by, at, ChaosCooldownSlack, (ChaosKind)kind);
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
        void ChaosDroneRpc(Vector3 position, RpcParams rpcParams = default)
        {
            var by = HumanOf(rpcParams.Receive.SenderClientId);
            if (!CanFlyDrone(by) || !Finite(position)) return;
            ShowDroneEverywhere(by.NetworkObjectId, position);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
        void ChaosDroneShowRpc(ulong id, Vector3 position)
        {
            if (ChaosDrone.Instance) ChaosDrone.Instance.ShowDrone(id, position);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void ChaosDropRpc(Vector3 at, byte kind, ulong by)
        {
            if (ChaosDrone.Instance) ChaosDrone.Instance.ShowDrop(at, (ChaosKind)kind, by);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void ChaosScoredRpc(ulong by)
        {
            var player = FindPlayer(by);
            if (player) ChaosScored?.Invoke(player);
        }

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        bool NearSomeCar(Vector3 at)
        {
            foreach (var p in Players)
                if (p && p.IsInWorld && (p.transform.position - at).sqrMagnitude < ChaosReach * ChaosReach) return true;
            return false;
        }

        void ShowDroneEverywhere(ulong id, Vector3 position)
        {
            if (ChaosDrone.Instance) ChaosDrone.Instance.ShowDrone(id, position);
            ChaosDroneShowRpc(id, position);
        }

        // ================= The host's side =================

        void ServerChaosStrike(NetworkPlayer by, Vector3 at, float slack, ChaosKind kind)
        {
            ulong id = by.NetworkObjectId;
            float now = Time.time;
            if (chaosReadyAt.TryGetValue(id, out float ready) && now < ready - slack) return;
            chaosReadyAt[id] = now + Mode.ChaosCooldown;
            chaosStrikes.Add(new ChaosStrike { by = by, at = at, landsAt = now + ChaosFallSeconds, kind = kind });
            ChaosDropRpc(at, (byte)kind, id);
        }

        // Every frame of a round, after the mode's own tick (an elimination this frame still gives its point).
        void TickChaos()
        {
            if (!ChaosOpen) return;
            TickBotDrones();
            float now = Time.time;
            for (int i = chaosStrikes.Count - 1; i >= 0; i--)
            {
                if (now < chaosStrikes[i].landsAt) continue;
                var strike = chaosStrikes[i];
                chaosStrikes.RemoveAt(i);
                LandChaos(strike);
            }
            for (int i = chaosSlicks.Count - 1; i >= 0; i--)
            {
                if (now >= chaosSlicks[i].until) chaosSlicks.RemoveAt(i);
                else TickSlick(chaosSlicks[i], now);
            }
            CheckChaosCredit(now);
        }

        bool ChaosTarget(NetworkPlayer p) => p && p.IsInWorld && !p.TeleportPending && Mode.PlayedRound(p);

        void LandChaos(ChaosStrike strike)
        {
            float radius = ChaosRadiusNow(strike.kind);
            if (strike.kind == ChaosKind.Oil)
            {
                chaosSlicks.Add(new ChaosSlick { by = strike.by, at = strike.at, until = Time.time + ChaosOilSeconds });
                return;
            }
            if (strike.kind == ChaosKind.Crack) Mode.ChaosCrack(strike.at);
            foreach (var p in Players)
            {
                if (!ChaosTarget(p) || Blasts.BodyDistance(p, strike.at) > radius) continue;
                if (strike.kind == ChaosKind.Tyre)
                {
                    Blasts.Strike(p, strike.at, 7.5f, 3f, 0.7f);
                    p.PlayHitEverywhere(p.transform.position, 11f);
                }
                chaosCredit[p] = (strike.by, Time.time + ChaosCreditSeconds);
            }
        }

        void TickSlick(ChaosSlick slick, float now)
        {
            float radius = ChaosRadiusNow(ChaosKind.Oil);
            foreach (var p in Players)
            {
                if (!ChaosTarget(p) || Blasts.BodyDistance(p, slick.at) > radius) continue;
                if (slick.lastHit.TryGetValue(p, out float last) && now - last < ChaosOilRespin) continue;
                slick.lastHit[p] = now;
                p.Knock(Vector3.zero, (UnityEngine.Random.value < 0.5f ? -1f : 1f) * 3.2f, 0.8f);
                chaosCredit[p] = (slick.by, now + ChaosCreditSeconds);
            }
        }

        // A car a drone hit that went out soon after: a point for the drone, one a round at most - not against a
        // team-mate (so not in team rounds at all), nor in a final, nor for one who only came to watch.
        void CheckChaosCredit(float now)
        {
            chaosCreditDone.Clear();
            foreach (var (victim, credit) in chaosCredit)
            {
                if (!victim || now > credit.until)
                {
                    chaosCreditDone.Add(victim);
                    continue;
                }
                if (victim.IsInWorld) continue;
                chaosCreditDone.Add(victim);
                var by = credit.by;
                if (!by || by == victim || finalRound.Value || Mode.PlaysInTeams || !Mode.ChaosScores || !Mode.PlayedRound(by)) continue;
                if (!chaosScoredThisRound.Add(by.NetworkObjectId)) continue;
                by.SetScore(by.Score + 1);
                ChaosScoredRpc(by.NetworkObjectId);
            }
            foreach (var done in chaosCreditDone) chaosCredit.Remove(done);
        }

        // The bots out of the round fly too: each over a car it picks, dropping every so often just ahead of it.
        void TickBotDrones()
        {
            float now = Time.time;
            bool send = now >= nextBotDroneSend;
            if (send) nextBotDroneSend = now + BotDroneSendInterval;
            foreach (var bot in Players)
            {
                if (!bot || !bot.IsBot || bot.IsInWorld) continue;
                ulong id = bot.NetworkObjectId;
                botDrones.TryGetValue(id, out var drone);
                if (!ChaosTarget(drone.target))
                {
                    drone.target = RandomChaosTarget();
                    if (!drone.target) continue;
                }
                if (drone.nextStrike <= 0f) drone.nextStrike = now + UnityEngine.Random.Range(2f, 5f);
                var target = drone.target;
                if (send) ShowDroneEverywhere(id, target.transform.position + Vector3.up * ChaosDrone.Hover);
                if (now >= drone.nextStrike)
                {
                    drone.nextStrike = now + Mode.ChaosCooldown + UnityEngine.Random.Range(0f, 5f);
                    Vector3 lead = target.Car ? target.Car.Velocity * ChaosFallSeconds * 0.8f : Vector3.zero;
                    Vector2 miss = UnityEngine.Random.insideUnitCircle * 3f;
                    Vector3 at = target.transform.position + new Vector3(lead.x + miss.x, 0f, lead.z + miss.y);
                    float floorY = target.transform.position.y;
                    if (ChaosDrone.GroundAt(at, floorY, out float y)) at.y = y;
                    else at.y = floorY;
                    ServerChaosStrike(bot, at, 0f, Mode.Chaos);
                    drone.target = RandomChaosTarget();
                }
                botDrones[id] = drone;
            }
        }

        NetworkPlayer RandomChaosTarget()
        {
            NetworkPlayer pick = null;
            int seen = 0;
            foreach (var p in Players)
                if (ChaosTarget(p) && UnityEngine.Random.Range(0, ++seen) == 0) pick = p;
            return pick;
        }

        // Server: nothing of this round's drones carries over.
        void ClearChaos()
        {
            chaosReadyAt.Clear();
            chaosStrikes.Clear();
            chaosSlicks.Clear();
            chaosCredit.Clear();
            chaosScoredThisRound.Clear();
            botDrones.Clear();
        }
    }
}

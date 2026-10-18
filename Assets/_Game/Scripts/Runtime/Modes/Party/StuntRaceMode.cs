using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// GTA-style stunt races (Fall Guys with cars): sky tracks with wall rides, loops, banked turns and spirals, jumps
    /// over gaps and sweeping bars, a different map each round. Drive through every checkpoint (the ends of the
    /// pieces) to the finish; fall off or press reset and you start again at your last checkpoint. First to the finish
    /// scores; the round ends when everyone is through or the time is up.
    /// The tracks are built in code on every machine (<see cref="StuntTrack"/>); the host picks the map.
    /// </summary>
    public class StuntRaceMode : GameMode
    {
        [SerializeField] Vector3 firstMapStart = new(1500f, 300f, -500f);
        [SerializeField] float mapSpacing = 900f;
        [Tooltip("How close to a checkpoint counts as through it (m).")]
        [SerializeField] float checkpointRadius = 10f;
        [SerializeField] float fallBelowTrack = 30f;

        static readonly string[] MapNames = { "Gökyüzü Pisti", "Duvar Ustası", "Spiral Kule" };

        readonly List<StuntTrack> maps = new();
        int map;
        int lastMap = -1;
        readonly Dictionary<NetworkPlayer, int> reached = new();
        readonly List<NetworkPlayer> finished = new();
        bool roundStarted;

        /// <summary>This round's map: the host's pick, replicated for everyone else.</summary>
        int MapIndex
        {
            get
            {
                var net = PartyModeNet.Instance;
                return net && net.IsSpawned && !net.IsServer ? net.StuntMap : map;
            }
        }

        StuntTrack Track => maps.Count > 0 ? maps[Mathf.Clamp(MapIndex, 0, maps.Count - 1)] : null;
        string MapName => MapNames[Mathf.Clamp(MapIndex, 0, MapNames.Length - 1)];
        int Goal => Track != null ? Track.Checkpoints.Count - 1 : 0;

        /// <summary>This round's checkpoints, the start first and the finish last.</summary>
        public IReadOnlyList<StuntTrack.Checkpoint> Checkpoints => Track?.Checkpoints;

        public override string DisplayName => "AKROBASİ YARIŞI";
        public override string Instructions => $"{MapName}: duvarlarda sür, takla at, ilk bitişe ulaşan kazanır!";
        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (roundStarted && Players != null && Players.Where(p => p).All(p => finished.Contains(p)));

        public override string Status
        {
            get
            {
                var leader = reached.Where(r => r.Key).OrderByDescending(r => r.Value).FirstOrDefault();
                string lead = finished.Count > 0 ? $"Birinci: {finished[0].DisplayName}"
                    : leader.Key ? $"Önde: {leader.Key.DisplayName} {leader.Value}/{Goal}" : "";
                return $"{MapName}   ·   {lead}   ·   {Seconds(TimeRemaining)} sn";
            }
        }

        protected override bool BuildsMap => true;
        protected override void BuildMap() => BuildMaps();

        protected override void ClearMap()
        {
            foreach (var track in maps) if (track != null && track.Root) Destroy(track.Root.gameObject);
            maps.Clear();
        }

        // ================= Maps (every machine) =================

        void BuildMaps()
        {
            Vector3 Start(int i) => firstMapStart + Vector3.right * (mapSpacing * i);

            // 1. The basics: a hill, a banked turn, a wall ride, a jump, a loop.
            maps.Add(new StuntTrack("StuntMap_Sky", Start(0), Vector3.forward)
                .Straight(55f).Hill(60f, 10f).Turn(90f, 35f, 35f).WallRide(70f, 80f, 1f).Straight(30f)
                .Jump(16f, 20f, 18f, 4f, 32f).Straight(36f, sweepers: 1).Loop(14f).Straight(30f)
                .Turn(-90f, 40f, 40f).Hill(60f, -10f).Straight(40f).Finish());

            // 2. Walls: rides on both sides, a steep hairpin, a long jump, a loop, a last wall ride.
            maps.Add(new StuntTrack("StuntMap_Walls", Start(1), Vector3.forward)
                .Straight(45f).WallRide(60f, 85f, -1f).Straight(20f).WallRide(60f, 85f, 1f).Straight(20f)
                .Turn(180f, 30f, 60f).Straight(40f, sweepers: 2).Jump(16f, 24f, 24f, 6f, 34f).Loop(15f)
                .Straight(25f).Turn(-90f, 30f, 45f).WallRide(80f, 88f, -1f).Straight(40f).Finish());

            // 3. The tower: a climbing spiral, a big jump down, a sharp banked bend, a loop and a wall ride.
            maps.Add(new StuntTrack("StuntMap_Tower", Start(2), Vector3.forward)
                .Straight(45f).Turn(360f, 30f, 30f, 25f).Straight(30f).Jump(18f, 22f, 26f, 8f, 38f)
                .Turn(-120f, 35f, 50f).Straight(20f).Loop(16f).Hill(50f, -20f).WallRide(60f, 80f, 1f)
                .Turn(90f, 30f, 40f).Straight(36f, sweepers: 2).Finish());
        }

        // ================= Round (host) =================

        public override void PrepareRound()
        {
            // A different map from last time.
            map = maps.Count > 1 ? (lastMap + 1 + Random.Range(0, maps.Count - 1)) % maps.Count : 0;
            lastMap = map;
            var net = PartyModeNet.Instance;
            if (net) net.SetStuntMap(map);
        }

        public override Pose GetSpawnPose(int slot)
        {
            var track = Track;
            if (track == null) return base.GetSpawnPose(slot);
            var start = track.Checkpoints[0];
            int index = 0;
            var all = NetworkPlayer.All;
            for (int i = 0; i < all.Count; i++) if (all[i].Slot == slot) index = i;
            Vector3 forward = start.rotation * Vector3.forward;
            Vector3 right = start.rotation * Vector3.right;
            // A grid: four abreast, rows behind each other, all on the first straight.
            Vector3 position = start.position + forward * (24f - (index / 4) * 7f) + right * ((index % 4 - 1.5f) * 2.8f);
            return new Pose(position, start.rotation);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            reached.Clear();
            finished.Clear();
            roundStarted = false;
            foreach (var p in players)
            {
                reached[p] = 0;
                p.SetModeValue(0);
            }
        }

        public override void OnPlayingStarted() => roundStarted = true;

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var track = Track;
            if (track == null) return;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || p.TeleportPending || finished.Contains(p)) continue;
                int done = Mathf.Clamp(reached.GetValueOrDefault(p), 0, Goal);
                int next = Mathf.Min(Goal, done + 1);
                Vector3 position = p.transform.position;
                float segmentFloor = Mathf.Min(track.Checkpoints[done].position.y, track.Checkpoints[next].minY) - 0.6f;
                float killY = Mathf.Max(track.LowestY - fallBelowTrack, segmentFloor - 18f);
                if (position.y < killY)
                {
                    BackToCheckpoint(p);
                    continue;
                }
                if (done >= Goal || !ReachedCheckpoint(position, track.Checkpoints[next])) continue;
                reached[p] = next;
                p.SetModeValue(next);
                if (next < Goal) continue;
                finished.Add(p);
                p.SetBadge($"{finished.Count}.");
                if (finished.Count == 1 && GameManager.Instance) GameManager.Instance.Celebrate(position);
                p.SetInWorld(false);
            }
        }

        bool ReachedCheckpoint(Vector3 position, StuntTrack.Checkpoint cp)
        {
            Vector3 delta = position - cp.position;
            Vector3 forward = cp.rotation * Vector3.forward;
            Vector3 right = cp.rotation * Vector3.right;
            float longitudinal = Mathf.Abs(Vector3.Dot(delta, forward));
            float lateral = Mathf.Abs(Vector3.Dot(delta, right));
            float vertical = delta.y;
            return longitudinal <= checkpointRadius && lateral <= 9.5f && vertical >= -3.5f && vertical <= 11f;
        }

        void BackToCheckpoint(NetworkPlayer player)
        {
            var track = Track;
            int done = Mathf.Clamp(reached.GetValueOrDefault(player), 0, Goal);
            var checkpoint = track.Checkpoints[done];
            // The start grid for those still at the start, so they don't all land on one spot.
            if (done == 0)
            {
                PlaceAtSpawn(player);
                return;
            }
            int lane = Mathf.Abs(player.Slot) % 4;
            int row = Mathf.Abs(player.Slot) / 4;
            Vector3 forward = checkpoint.rotation * Vector3.forward;
            Vector3 right = checkpoint.rotation * Vector3.right;
            Vector3 spawnPos = checkpoint.position + right * ((lane - 1.5f) * 2.4f) - forward * (row * 5.5f);
            player.Teleport(spawnPos, checkpoint.rotation);
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (roundStarted && !finished.Contains(player)) BackToCheckpoint(player);
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            reached.Remove(player);
            finished.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            roundStarted = false;
            foreach (var p in finished) if (p) p.SetBadge(string.Empty);
            return finished.Where(p => p).Take(1).ToList();
        }

        // Bots drive the centre line within their active checkpoint segment, flat out.
        public override bool BotsMindTheEdge => false; // the gaps are jumped

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var track = Track;
            if (track == null || !roundStarted || finished.Contains(bot)) return BotGoal.None;
            var line = track.Line;
            int done = Mathf.Clamp(reached.GetValueOrDefault(bot), 0, Goal);
            int next = Mathf.Min(Goal, done + 1);
            int startIndex = Mathf.Max(0, track.Checkpoints[done].lineIndex - 2);
            int endIndex = Mathf.Min(line.Count - 1, track.Checkpoints[next].lineIndex + 4);

            Vector3 position = bot.transform.position;
            Vector3 botForward = bot.transform.forward;
            int nearest = startIndex;
            float best = float.MaxValue;
            for (int i = startIndex; i <= endIndex; i++)
            {
                if (i + 1 < line.Count)
                {
                    Vector3 segDir = (line[i + 1] - line[i]).normalized;
                    if (Vector3.Dot(botForward, segDir) < -0.4f) continue;
                }
                float d = (line[i] - position).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = i;
                }
            }
            var target = line[Mathf.Min(endIndex, nearest + 6)];
            return BotGoal.DriveTo(target, 34f, boost: true).AvoidingCars();
        }

        public override string DescribeForPlayer(NetworkPlayer player)
        {
            if (!player.IsInWorld && !string.IsNullOrEmpty(player.Badge))
                return $"{player.Badge} sırada bitirdin! Diğerlerini izle.";
            return $"Kontrol noktası {player.ModeValue}/{Goal}   ·   Düşersen ya da Backspace: son kontrol noktası";
        }
    }
}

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
    /// pieces) to the finish; fall off or press reset and you start again at your last checkpoint (on the flat road
    /// before it, to get up to speed). First to the finish scores; the others then get a last stretch of time, and the
    /// round ends when everyone is through or the time is up - with nobody through, the furthest along scores.
    /// The tracks are built in code on every machine (<see cref="StuntTrack"/>); the host picks the map.
    /// </summary>
    public class StuntRaceMode : GameMode
    {
        [SerializeField] Vector3 firstMapStart = new(1500f, 300f, -500f);
        [SerializeField] float mapSpacing = 900f;
        [Tooltip("How close to a checkpoint counts as through it (m).")]
        [SerializeField] float checkpointRadius = 10f;
        [SerializeField] float fallBelowTrack = 30f;
        [Tooltip("Seconds the others get to finish once the first car is in (only the first scores).")]
        [SerializeField] float afterFirst = 20f;
        [Tooltip("Put back at a checkpoint: this much flat road behind it to get up to speed on (m), where there is.")]
        [SerializeField] float respawnRunway = 26f;
        [Tooltip("Always this map (its number in the list), to try one out; -1: another each time.")]
        [SerializeField] int onlyMap = -1;

        static readonly string[] MapNames = { "Gökyüzü Pisti", "Duvar Ustası", "Spiral Kule", "Uçuş Hattı", "Yılan Yolu" };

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
                var leader = Players != null ? Standings(Players.Where(p => p && !finished.Contains(p))).FirstOrDefault() : null;
                string lead = finished.Count > 0 ? $"Birinci: {finished[0].DisplayName}"
                    : !leader ? ""
                    : TimeRemaining <= 0f ? $"Süre bitti! En önde: {leader.DisplayName}"
                    : $"Önde: {leader.DisplayName} {reached.GetValueOrDefault(leader)}/{Goal}";
                return $"{MapName}   ·   {lead}   ·   {Seconds(TimeRemaining)} sn";
            }
        }

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, count) in reached)
                if (p && count > 0) yield return ("Akrobat", "kontrol noktası", p, count);
        }

        protected override bool BuildsMap => true;
        protected override void BuildMap() => BuildMaps();

        protected override void ClearMap()
        {
            foreach (var track in maps)
            {
                if (track == null) continue;
                track.Dispose();
                if (track.Root) Destroy(track.Root.gameObject);
            }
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

            // 4. The flight line: speed pads into ever longer jumps, a banked chicane between, a drop, a loop to finish.
            maps.Add(new StuntTrack("StuntMap_Flight", Start(3), Vector3.forward)
                .Straight(40f).BoostStraight(36f).Jump(16f, 18f, 20f, 3f, 32f).BoostStraight(30f).Jump(18f, 22f, 28f, 6f, 36f)
                .Turn(60f, 32f, 35f).Turn(-120f, 32f, 40f).Turn(60f, 32f, 35f).Straight(20f).Hill(55f, -16f)
                .BoostStraight(34f).Jump(20f, 24f, 34f, 8f, 40f).Straight(20f, sweepers: 1).Loop(15f).Straight(30f)
                .Turn(-90f, 36f, 40f).BoostStraight(40f).Finish());

            // 5. The snake: rides from wall to wall, a climbing corkscrew of bends, speed pads into a double loop.
            maps.Add(new StuntTrack("StuntMap_Snake", Start(4), Vector3.forward)
                .Straight(40f).Turn(45f, 30f, 35f).WallRide(55f, 80f, -1f).Turn(-90f, 30f, 45f).WallRide(55f, 80f, 1f).Turn(45f, 30f, 35f)
                .Straight(20f, sweepers: 1).Turn(270f, 28f, 35f, 20f).Straight(24f).BoostStraight(36f).Loop(14f, 14f).Straight(16f)
                .BoostStraight(30f).Loop(15f, -14f).Straight(26f).Hill(50f, -18f).Jump(18f, 20f, 24f, 5f, 34f)
                .Turn(120f, 34f, 45f).BoostStraight(40f).Finish());
        }

        // ================= Round (host) =================

        public override void PrepareRound()
        {
            // A different map from last time (or the one asked for, to try it out).
            map = onlyMap >= 0 && maps.Count > 0 ? onlyMap % maps.Count
                : maps.Count > 1 ? (lastMap + 1 + Random.Range(0, maps.Count - 1)) % maps.Count : 0;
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
                // The point is decided: the rest get a last stretch to come in, not the whole clock (a bot hung on a
                // loop would hold everyone for minutes).
                if (finished.Count == 1) TimeRemaining = Mathf.Min(TimeRemaining, afterFirst);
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
            // Back along the road from it, as far as the road behind runs flat and unbroken (never back over a jump's
            // gap or up a wall ride): a car set down at a standstill right before a kicker or a loop could never make it.
            var line = track.Line;
            int index = checkpoint.lineIndex;
            int floor = Mathf.Max(0, track.Checkpoints[done - 1].lineIndex + 1);
            float back = 0f;
            while (index - 1 >= floor && index - 1 < track.LineUp.Count && back < respawnRunway)
            {
                float step = Vector3.Distance(line[index], line[index - 1]);
                if (step > 4f || track.LineUp[index - 1].y < 0.98f || Mathf.Abs(line[index - 1].y - checkpoint.position.y) > 4f) break;
                back += step;
                index--;
            }
            Vector3 along = index + 1 < line.Count ? line[index + 1] - line[index] : checkpoint.rotation * Vector3.forward;
            along.y = 0f;
            var rotation = along.sqrMagnitude > 0.01f ? Quaternion.LookRotation(along.normalized) : checkpoint.rotation;
            Vector3 forward = rotation * Vector3.forward;
            Vector3 right = rotation * Vector3.right;
            Vector3 origin = line[index] + Vector3.up * 0.6f;

            // The first free spot in a grid there (the player's own lane first), so cars put back together don't land
            // on one another: rows from the back of the free stretch up toward the checkpoint, as far as it reaches.
            int own = Mathf.Abs(player.Slot) % 4;
            int rows = Mathf.Clamp(Mathf.FloorToInt(back / 5.5f) + 1, 1, 3);
            Vector3 spawnPos = origin + right * ((own - 1.5f) * 2.4f);
            for (int k = 0; k < rows * 4; k++)
            {
                int lane = (own + k) % 4, row = k / 4;
                Vector3 spot = origin + right * ((lane - 1.5f) * 2.4f) + forward * (row * 5.5f);
                if (SpotTaken(player, spot)) continue;
                spawnPos = spot;
                break;
            }
            // A fresh tank too: whatever it fell with, it sets off again with its boost.
            player.Teleport(spawnPos, rotation, freshStart: true);
        }

        bool SpotTaken(NetworkPlayer player, Vector3 spot)
        {
            foreach (var p in Players)
                if (p && p != player && p.IsInWorld && (p.transform.position - spot).sqrMagnitude < 3.5f * 3.5f) return true;
            return false;
        }

        /// <summary>
        /// Any machine: the cars in race order - checkpoints reached (replicated as <see cref="NetworkPlayer.ModeValue"/>),
        /// then how far along the road to the next one.
        /// </summary>
        List<NetworkPlayer> Standings(IEnumerable<NetworkPlayer> racers)
        {
            var list = racers.Where(p => p).Select(p => (player: p, along: Progress(p))).ToList();
            list.Sort((a, b) => b.along.CompareTo(a.along));
            return list.Select(e => e.player).ToList();
        }

        /// <summary>The checkpoints a car has reached, plus the share (0 .. 1) of the road to the next one behind it.</summary>
        float Progress(NetworkPlayer p)
        {
            var track = Track;
            int done = p.ModeValue;
            if (track == null || done >= Goal || done < 0) return done;
            var line = track.Line;
            int from = track.Checkpoints[done].lineIndex, to = Mathf.Min(line.Count - 1, track.Checkpoints[done + 1].lineIndex);
            if (to <= from) return done;
            Vector3 position = p.transform.position;
            int nearest = from;
            float best = float.MaxValue;
            for (int i = from; i <= to; i++)
            {
                float d = (line[i] - position).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                nearest = i;
            }
            return done + (nearest - from) / (float)(to - from) * 0.999f;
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
            if (finished.Any(p => p)) return finished.Where(p => p).Take(1).ToList();
            // Time up with nobody through: the furthest along scores (checkpoints, then the road to the next one) - a
            // round that was raced has a winner. Nobody scores if nobody got past the first checkpoint.
            var leader = Players != null ? Standings(Players.Where(p => p)).FirstOrDefault() : null;
            return leader && reached.GetValueOrDefault(leader) > 0 ? new List<NetworkPlayer> { leader } : new List<NetworkPlayer>();
        }

        // The places behind the winner: the ones through in the order they came in, then the rest by how far they got
        // (past no checkpoint: nowhere).
        public override float Placing(NetworkPlayer player)
        {
            int through = finished.IndexOf(player);
            if (through >= 0) return 1000f - through;
            if (Players == null || reached.GetValueOrDefault(player) <= 0) return 0f;
            var standings = Standings(Players.Where(p => p && !finished.Contains(p)));
            int index = standings.IndexOf(player);
            return index < 0 ? 0f : standings.Count - index;
        }

        // Bots drive the centre line within their active checkpoint segment, flat out.
        public override bool BotsMindTheEdge => false; // the gaps are jumped

        // No map of the arena for bots: a course of ramps and gaps, driven gate to gate.
        public override bool BotsUseGrid => false;

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var track = Track;
            if (track == null || !roundStarted || finished.Contains(bot)) return BotGoal.None;
            var line = track.Line;
            int done = Mathf.Clamp(reached.GetValueOrDefault(bot), 0, Goal);
            int next = Mathf.Min(Goal, done + 1);
            // From a little behind the checkpoint reached (a bot put back stands on the runway before it).
            int startIndex = Mathf.Max(done > 0 ? track.Checkpoints[done - 1].lineIndex : 0, track.Checkpoints[done].lineIndex - Mathf.CeilToInt(36f / StuntTrack.SampleStep));
            int endIndex = Mathf.Min(line.Count - 1, track.Checkpoints[next].lineIndex + Mathf.CeilToInt(6f / StuntTrack.SampleStep));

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
            // Looking further ahead the faster it goes (a few metres at speed only weaves it into the rails).
            float pace = bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f;
            var target = line[Mathf.Min(endIndex, nearest + Mathf.CeilToInt(Mathf.Clamp(pace * 0.8f, 9f, 28f) / StuntTrack.SampleStep))];

            // Flat out, but braking in time for a tight banked bend ahead (it used to take every hairpin at full speed
            // into the rails): the slowest the road ahead allows, given the room left to slow down for it.
            const float MaxSpeed = 34f, Braking = 7f;
            float speed = bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f;
            float wanted = MaxSpeed, distance = 0f, clear = float.MaxValue;
            int look = Mathf.CeilToInt(Mathf.Max(30f, speed * 2f) / StuntTrack.SampleStep);
            for (int i = nearest; i < Mathf.Min(line.Count, track.LineSpeed.Count, nearest + look); i++)
            {
                if (i > nearest) distance += Vector3.Distance(line[i], line[i - 1]);
                float limit = track.LineSpeed[i];
                if (limit >= MaxSpeed) continue;
                wanted = Mathf.Min(wanted, Mathf.Sqrt(limit * limit + 2f * Braking * distance));
                clear = Mathf.Min(clear, distance);
            }
            // The boost (its tank waits after each use) for a long clear stretch, not a tap before every bend.
            return BotGoal.DriveTo(target, wanted, boost: wanted >= MaxSpeed - 0.5f && clear >= 50f).AvoidingCars();
        }

        public override string DescribeForPlayer(NetworkPlayer player)
        {
            if (!player.IsInWorld && !string.IsNullOrEmpty(player.Badge))
                return $"{player.Badge} sırada bitirdin! Diğerlerini izle.";
            // Where it stands: among those racing and those already through (the same on every machine).
            var standings = Standings(NetworkPlayer.All.Where(p => p && (p.IsInWorld || p.ModeValue >= Goal)));
            int rank = standings.IndexOf(player) + 1;
            string place = standings.Count > 1 && rank > 0 ? $"Sıra {rank}/{standings.Count}   ·   " : "";
            return $"{place}Kontrol noktası {player.ModeValue}/{Goal}   ·   Düşersen ya da Backspace: son kontrol noktası";
        }

        // The first car is in and the clock is cut short (afterFirst): the ones still racing see what is left to come
        // in, from replicated state (a finisher is out of the world with every checkpoint reached).
        public override (string main, string sub) CenterText(NetworkPlayer local)
        {
            var gm = GameManager.Instance;
            if (!gm || gm.Mode != this || gm.State != GameState.Playing || !local || !local.IsInWorld) return (string.Empty, string.Empty);
            int goal = Goal;
            if (goal <= 0 || !NetworkPlayer.All.Any(p => p && !p.IsInWorld && p.ModeValue >= goal)) return (string.Empty, string.Empty);
            return (Seconds(gm.RoundTimeRemaining), "Birinci bitirdi: sıran için bitişe yetiş!");
        }
    }
}

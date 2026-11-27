using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using CarParty.Localization;

namespace CarParty.Modes
{
    /// <summary>
    /// GTA-style stunt races (Fall Guys with cars): sky tracks with wall rides, loops, banked turns and spirals, jumps
    /// over gaps and sweeping bars, a different map each round. Drive through every checkpoint (the ends of the
    /// pieces) to the finish; fall off or press reset and you start again at your last checkpoint (on the flat road
    /// before it, to get up to speed). First to the finish scores; the others then get a last stretch of time, and the
    /// round ends when everyone is through or the time is up - with nobody through, the furthest along scores.
    /// The host picks the map (<see cref="PickMapChoice"/>); only that track is up, built in code on every machine
    /// (<see cref="StuntTrack"/>, and the themed tracks that extend it).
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
        [Tooltip("Always this map (0 Gökyüzü Pisti, 1 Aquapark Kaydırakları, 2 Saat Kulesi, 3 Rüzgâr Santrali, 4 Mini Bahçe), to try one out; -1: another each time.")]
        [SerializeField] int onlyMap = -1;

        static readonly string[] MapNames = { "Gökyüzü Pisti", "Aquapark Kaydırakları", "Saat Kulesi", "Rüzgâr Santrali", "Mini Bahçe" };

        // The track up now, this round's (each map is built only in its turn: their backdrops are far wider than mapSpacing).
        StuntTrack shownTrack;
        int lastMap = -1;
        readonly Dictionary<NetworkPlayer, int> reached = new();
        readonly List<NetworkPlayer> finished = new();
        bool roundStarted;

        protected override int CodeMapCount => MapNames.Length;

        /// <summary>This round's map (every machine alike, from the map choice).</summary>
        int MapIndex => Mathf.Abs(MapChoice) % MapNames.Length;

        StuntTrack Track => shownTrack;
        string MapName => MapNames[MapIndex];
        int Goal => Track != null ? Track.Checkpoints.Count - 1 : 0;

        /// <summary>This round's checkpoints, the start first and the finish last.</summary>
        public IReadOnlyList<StuntTrack.Checkpoint> Checkpoints => Track?.Checkpoints;

        public override string DisplayName => Loc.T("mode.stunt.name");
        public override string Instructions => Loc.T("mode.stunt.rules");
        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (roundStarted && Players != null && Players.Where(p => p).All(p => finished.Contains(p)));

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, count) in reached)
                if (p && count > 0) yield return ("feat.stunt.checkpoints", "featunit.stunt.checkpoints", p, count);
        }

        protected override bool BuildsMap => true;
        protected override void BuildMap() => shownTrack = BuildTrack(MapIndex);

        protected override void ClearMap()
        {
            if (shownTrack == null) return;
            shownTrack.Dispose();
            if (shownTrack.Root)
            {
                // Off now, not at the frame's end: its sky gives the light back before the next map's takes it.
                shownTrack.Root.gameObject.SetActive(false);
                Destroy(shownTrack.Root.gameObject);
            }
            shownTrack = null;
        }

        // ================= Maps (every machine) =================

        StuntTrack BuildTrack(int index)
        {
            Vector3 start = firstMapStart + Vector3.right * (mapSpacing * index);
            switch (index)
            {
                // 2. Aquapark: tube-slide wall rides, a funnel, a corkscrew and a slalom down three terraced pools.
                case 1: return StuntAquaTrack.Build(start);
                // 3. Saat Kulesi: a spiral round a clock tower, pendulum gates, turntables, a mainspring.
                case 2: return StuntClockTrack.Build("StuntMap_Tower", start);
                // 4. The wind farm: sea cliffs, turbines, jumps between cliff tops, a spiral round the giant turbine.
                case 3: return StuntWindTrack.Build("StuntMap_Flight", start);
                // 5. Mini Bahçe: the snake, longer, in a garden.
                case 4: return StuntGardenTrack.Build(start);
                // 1. The basics in the open sky: a hill, a banked turn, a wall ride, a jump, a loop.
                default:
                    return new StuntTrack("StuntMap_Sky", start, Vector3.forward)
                        .Straight(55f).Hill(60f, 10f).Turn(90f, 35f, 35f).WallRide(70f, 80f, 1f).Straight(30f)
                        .Jump(16f, 20f, 18f, 4f, 32f).Straight(36f, sweepers: 1).Loop(14f).Straight(30f)
                        .Turn(-90f, 40f, 40f).Hill(60f, -10f).Straight(40f).Finish();
            }
        }

        // ================= Round (host) =================

        /// <summary>Host, before a round: another map than last time (or the one asked for, to try it out).</summary>
        public override int PickMapChoice()
        {
            if (onlyMap >= 0) return onlyMap % MapNames.Length;
            int pick = Random.Range(0, lastMap >= 0 ? MapNames.Length - 1 : MapNames.Length);
            if (lastMap >= 0 && pick >= lastMap) pick++;
            lastMap = pick;
            return pick;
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

        // ================= The HUD as data (every machine, replicated state only; task M-01) =================
        // The checkpoints reached are every car's ModeValue; a car through is out of the world with all of them, its
        // place in its badge ("2."); the track is built on every machine. Nothing of the host's is read.

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1;
        int hudFalls;
        float hudSavedUntil;

        public override HudArchetype HudLayout => HudArchetype.Race;
        public override string HudMetricKey => "hud.metric.progress";

        /// <summary>Any machine: through the finish (out of the world with every checkpoint reached).</summary>
        bool Through(NetworkPlayer p) => p && Goal > 0 && p.ModeValue >= Goal && !p.IsInWorld;

        // The race order this frame: the ones through by their places, then those racing by how far along.
        List<NetworkPlayer> HudOrder()
        {
            if (hudOrderFrame == Time.frameCount) return hudOrder;
            hudOrderFrame = Time.frameCount;
            hudOrder.Clear();
            hudOrder.AddRange(NetworkPlayer.All.Where(Through).OrderBy(RaceHudKit.BadgePlace));
            hudOrder.AddRange(Standings(NetworkPlayer.All.Where(p => p && p.IsInWorld && !Through(p))));
            return hudOrder;
        }

        // A car through, the local car on to its next checkpoint or put back: once, as this machine sees it.
        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            // The first look at a round (joined late, too) only takes note: nothing "just" happened.
            bool quiet = hud.FreshRound;
            if (quiet)
            {
                hudFalls = 0;
                hudSavedUntil = 0f;
            }
            var local = NetworkPlayer.Local;
            int goal = Goal;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                bool through = Through(p);
                bool first = through && hud.DoneAt(p) < 0f && !NetworkPlayer.All.Any(o => o && o != p && hud.DoneAt(o) >= 0f);
                hud.MarkDone(p, through);
                if (first && !quiet && p != local && local && local.IsInWorld)
                    HudEvents.Raise(HudEvent.Center(new HudText("hud.race.firstin", player: p),
                        new HudText("hud.race.closing.sub", Mathf.Ceil(GameManager.Instance.RoundTimeRemaining))));
                if (!hud.Changed(p, p.ModeValue, out int before)) continue;
                if (p.ModeValue >= goal && before < goal && goal > 0) HudEvents.Raise(HudEvent.Feed(HudIcon.Finish, p));
                else if (p == local && p.ModeValue > before)
                {
                    hudSavedUntil = Time.time + 2.5f;
                    HudEvents.Raise(HudEvent.Center(new HudText("hud.stunt.checkpoint")));
                }
            }
            if (hud.TrackLocal(local) && !quiet && local.ModeValue < goal)
            {
                hudFalls++;
                HudEvents.Raise(HudEvent.Center(new HudText("hud.stunt.fell"), new HudText("hud.stunt.fell.sub")));
            }
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player || Goal <= 0) return entry;
            var order = HudOrder();
            entry.Rank = order.IndexOf(player) + 1;
            if (Through(player))
            {
                entry.State = HudRankState.Finished;
                entry.Progress = 1f;
                float at = hud.DoneAt(player);
                if (at >= 0f)
                {
                    entry.Kind = HudValueKind.Seconds;
                    entry.Value = at;
                }
                else entry.ValueKey = "hud.state.finished";
                return entry;
            }
            if (!player.IsInWorld)
            {
                entry.State = HudRankState.Watching;
                entry.Rank = 0;
                return entry;
            }
            entry.Kind = HudValueKind.Count;
            entry.Value = player.ModeValue;
            entry.Progress = Mathf.Clamp01(Progress(player) / Goal);
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = "map.stunt." + MapIndex;
            var local = NetworkPlayer.Local;
            if (local && Goal > 0 && !Through(local))
            {
                into.Counters.Add(new HudCounter { Icon = HudIcon.Gate, Key = "hud.stunt.cp", Value = local.ModeValue, Max = Goal, Team = -1 });
                if (hudFalls > 0)
                    into.Counters.Add(new HudCounter { Icon = HudIcon.Skull, Key = "hud.stunt.falls", Value = hudFalls, Team = -1 });
            }
            if (Time.time < hudSavedUntil) into.Chips.Add(new HudChip(HudChipKind.Event, "hud.stunt.saved"));
            // The first car is in: the clock is cut short for the rest (afterFirst).
            var gm = GameManager.Instance;
            if (gm && NetworkPlayer.All.Any(Through))
                into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.race.closing", gm.RoundTimeRemaining));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local || Goal <= 0) return;
            if (Through(local))
            {
                int place = RaceHudKit.BadgePlace(local);
                into.Main = place == 1 ? new HudText("hud.race.won") : new HudText("hud.race.finished", place);
                into.Done = true;
                into.Sub = new HudText("hud.race.watch");
                return;
            }
            var order = HudOrder();
            int rank = order.IndexOf(local) + 1;
            into.Main = new HudText("hud.race.rank", rank, order.Count);
            into.Sub = local.ModeValue + 1 >= Goal ? new HudText("hud.race.finishline")
                : new HudText("hud.stunt.next", local.ModeValue + 1, Goal);
            into.Trend = hud.Trend(rank);
            if (hud.StillFor > 3f) into.Hint = new HudText("hud.hint.checkpoint");
        }

        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            var track = Track;
            if (!local || track == null || Goal <= 0 || !local.IsInWorld || local.ModeValue >= Goal) return;
            int next = Mathf.Clamp(local.ModeValue + 1, 0, Goal);
            into.Add(new HudArrow
            {
                Icon = next == Goal ? HudIcon.Finish : HudIcon.Gate,
                Position = track.Checkpoints[next].position,
                Team = -1,
                Primary = true,
                OnScreen = true,
            });
        }
    }
}

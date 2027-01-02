using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using CarParty.Localization;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Laps through checkpoint gates in order on a <see cref="RaceTrackSet"/> track (or the gates given here); first across the start gate after the last lap wins.
    /// Progress replicates via <see cref="NetworkPlayer.ModeValue"/>; clients find the track by the gates nearest their car.
    /// <para>The race runs on until all are in or <see cref="afterFirst"/> runs out; finishers fly a <see cref="ChaosDrone"/> (ModeValue past the gates by place, <see cref="FinishedValue"/>).</para>
    /// </summary>
    public class RaceMode : GameMode
    {
        [Tooltip("Gates in driving order; the first one is the start / finish line. Used without a track set.")]
        [SerializeField] Transform[] checkpoints = Array.Empty<Transform>();
        [SerializeField] RaceTrackSet tracks;
        [Tooltip("Always this track (its scene's name, e.g. Map_Race_Summit), to try one out; empty: another each time.")]
        [SerializeField] string onlyTrack = string.Empty;
        [SerializeField] float checkpointRadius = 9f;
        [Tooltip("Laps of a round when the room leaves it to the mode (MatchRules.RaceLaps / CombatLaps: 0).")]
        [SerializeField, Min(1)] int laps = 2;
        [Tooltip("The round's clock is for one lap this long (m); a longer track's clock grows with it (never shrinks).")]
        [SerializeField] float clockLapLength = 3200f;
        [Tooltip("Without a track set: fallen off below this height.")]
        [SerializeField] float fallHeight = -5f;
        [SerializeField] float spawnLift = 0.3f;
        [Tooltip("Seconds the others still have to finish once the first car is in (the clock never grows for it).")]
        [SerializeField, Min(5f)] float afterFirst = 45f;
        [SerializeField] Renderer[] gateHighlights = Array.Empty<Renderer>();
        [SerializeField] Color nextGateColor = new(1f, 0.85f, 0.2f);
        [SerializeField] Color otherGateColor = new(0.35f, 0.35f, 0.4f);
        [SerializeField] Color passedGateColor = new(0.24f, 0.88f, 0.36f);

        readonly Dictionary<NetworkPlayer, int> progress = new();
        // host: where each car was at the last look, so a gate stepped over in one slow frame still counts
        readonly Dictionary<NetworkPlayer, Vector3> lastSeen = new();
        const float SteppedOver = 25f; // further than this between two looks is a teleport, not driving
        const int ReportGate = 1;
        const float LocalReportRetry = 1.5f;
        // local player: client-authoritative gate detection state
        bool hasLocalLastPos;
        Vector3 localLastPos;
        int localObservedMode = -1;
        int localReportedPassed = -1;
        float localReportAt;
        // bots: progress along the centre line, and since when it hasn't advanced
        readonly Dictionary<NetworkPlayer, int> pathCursor = new();
        readonly Dictionary<NetworkPlayer, (int best, float since)> botHeadway = new();
        /// <summary>Host: how much the road ahead of each bot turns (degrees, over its next couple of seconds).</summary>
        protected readonly Dictionary<NetworkPlayer, float> botTurn = new();
        const float BotStuckReset = 8f;
        // back at a gate: first free spot across it from the middle out (several cars resetting at once)
        static readonly float[] RespawnLanes = { 0f, -3.2f, 3.2f, -6.4f, 6.4f, -9.6f, 9.6f };
        static readonly Collider[] RespawnHits = new Collider[16];
        // own car: final lap flash and wrong-way warning
        int cueValue = -1;
        float finalLapUntil, wrongWayFor, stillFor;
        // own car: driven past the gate it was due at; the gate just passed lights green for a moment
        readonly RaceGateWatch gateWatch = new();
        const float GreenFor = 1.2f;
        int greenGate = -1;
        float greenUntil;
        int highlightedGreen = -1;
        // own plate: last place shown and until when the change arrow stays
        int hudShownRank;
        int hudTrend;
        float hudTrendUntil;
        float trackBest;
        // race order computed this frame (tower and plate ask in the same frame)
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1;
        RaceTrackSet.Track hudOrderTrack;
        readonly Dictionary<RaceTrackSet.Track, float> metresPerGate = new();
        // every machine: gaps in seconds and the running lap; host: when each car last went over the start line
        readonly RaceTiming timing = new();
        bool timingOn;
        readonly Dictionary<NetworkPlayer, float> lineAt = new();
        RaceTrackSet.Track track;
        NetworkPlayer winner;
        // host: cars in, in arrival order (first is the winner)
        readonly List<NetworkPlayer> finishers = new();
        // HUD's view of the race (a car coming in, once)
        readonly RaceHudKit hud = new();
        MaterialPropertyBlock block;
        RaceTrackSet.Track highlightedTrack;
        int highlighted = -2;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public override string DisplayName => Loc.T("mode.race.name");

        // the plain race only (the combat race is one too): best lap on each track
        bool Plain => GetType() == typeof(RaceMode);
        public override string RecordKey => Plain && !string.IsNullOrEmpty(MapScene) ? "race." + MapScene : null;
        public override string RecordName => Loc.T("mode.race.record", ("a", Loc.T("map." + MapScene)));
        public override string RecordKeyFor(int option) => Plain ? "race." + MapSceneAt(option) : null;
        public override string RecordNameFor(int option) => Loc.T("mode.race.record", ("a", MapOptionName(option)));
        public override int RecordCount => Plain ? MapOptionCount : 0;
        public override bool RecordLowerIsBetter => true;
        public override int RecordValue(NetworkPlayer player) => player && player.BestLap > 0f ? Mathf.RoundToInt(player.BestLap * 1000f) : 0;
        public override string FormatRecord(int value) => Loc.LapTime(value / 1000.0);
        public override string Instructions => Loc.Plural("mode.race.rules", Laps);
        // over when everyone racing is in, or the clock (cut short by the first finisher) runs out
        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (finishers.Count > 0 && Players != null && Players.Where(p => p).All(p => finishers.Contains(p)));

        // dropped from a drone riding with a racer: a tyre that knocks it. No oil: a slick from above on the racing line
        // was too much for those still racing
        public override ChaosKind Chaos => ChaosKind.Tyre;
        public override bool ChaosFollowsTarget => true;
        // small trouble for those behind, not their race ended
        public override float ChaosCooldown => 8f;
        // the drone aims by hand (ChaosDrone.Follow): the tyre is smaller than the arenas', so lay them on the racing line
        public override float ChaosRadiusScale => 0.66f;
        public override bool ChaosScores => false;

        /// <summary>ModeValue of the car that came in <paramref name="place"/> (0: winner): past every gate, higher the earlier.</summary>
        int FinishedValue(int place) => TotalGates + Mathf.Max(1, FinishSlots - place);
        const int FinishSlots = 64;

        // track scenes whose names the tables have ("map." + scene): every machine knows the scene before the host picks a track (clients never do)
        static readonly HashSet<string> TrackScenes = new()
        {
            "Map_Race_Summit", "Map_Race_Plains", "Map_Race_Forest", "Map_Race_Marina", "Map_Race_MarinaCoast",
            "Map_Race_DesertCanyon", "Map_Race_DesertDunes", "Map_Race_AirportTerminal", "Map_Race_AirportHangar",
            "Map_Combat_Gen_Meadow", "Map_Combat_Gen_Summit",
            "Map_Combat_Gen_Military", "Map_Combat_Gen_Jungle",
        };

        protected string TrackName => TrackScenes.Contains(MapScene ?? string.Empty) ? Loc.T("map." + MapScene) : string.Empty;

        protected override bool TossesHour => true;

        /// <summary>Host, before a round: the track set in <see cref="onlyTrack"/>, or another than last time.</summary>
        public override int PickMapChoice()
        {
            if (!string.IsNullOrEmpty(onlyTrack))
                for (int i = 0; i < MapSceneCount; i++)
                    if (MapSceneAt(i) == onlyTrack) return MapChoiceForOption(i);
            return MapChoiceForOption(base.PickMapChoice());
        }

        /// <summary>Host: this round's track (null without a track set).</summary>
        public RaceTrackSet.Track Track => track;
        public IReadOnlyList<Transform> Gates => GatesOf(track);
        /// <summary>Laps this round: the room's setting (<see cref="RulesLaps"/>) or the mode's own, read from replicated rules.</summary>
        public int Laps
        {
            get
            {
                var gm = GameManager.Instance;
                int set = gm ? RulesLaps(gm.Rules) : 0;
                return set > 0 ? Mathf.Clamp(set, MatchRules.MinLaps, MatchRules.MaxLaps) : OwnLaps;
            }
        }

        public int OwnLaps => Mathf.Max(1, laps);

        /// <summary>The room's laps for this mode (0: the mode's own).</summary>
        protected virtual int RulesLaps(MatchRules rules) => rules.RaceLaps;
        /// <summary>The mode's own distance beside a gate that still counts (m); 0: only through its arch.</summary>
        public virtual int OwnGateReach => 0;
        /// <summary>The room's setting for it (0: the mode's own).</summary>
        protected virtual byte RulesGate(MatchRules rules) => rules.RaceGate;
        /// <summary>Metres beside a gate that count this round, the same on every machine (replicated rules).</summary>
        public int GateReach => GameManager.Instance ? MatchRules.GateReach(RulesGate(GameManager.Instance.Rules), OwnGateReach) : OwnGateReach;
        /// <summary>Whether a car's way between two looks counts for a gate: through its arch, or by it as near as the room asks.</summary>
        bool Counts(RaceTrackSet.Track on, int gate, Vector3 from, Vector3 to)
        {
            int reach = GateReach;
            return reach > 0 ? on.CameByGate(gate, from, to, reach) : on.WentThroughGate(gate, from, to);
        }

        /// <summary>Gates to pass in total: every gate each lap, then the start gate once more to finish.</summary>
        public int TotalGates => TotalGatesOf(track);

        Transform[] GatesOf(RaceTrackSet.Track t) => t != null ? t.gates : checkpoints;
        int TotalGatesOf(RaceTrackSet.Track t) => Laps * GatesOf(t).Length + 1;
        float FallHeight => track != null ? track.fallY : fallHeight;

        int LapOf(int passed, int gateCount) => Mathf.Clamp((passed - 1) / Mathf.Max(1, gateCount) + 1, 1, Laps);

        // gates each car passed (kept through EndRound, cleared in BeginRound)
        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, passed) in progress)
                if (p && passed > 0) yield return ("feat.race.gates", "featunit.race.gates", p, passed);
        }

        public override void PrepareRound()
        {
            if (tracks) track = tracks.Pick();
        }

        public override Pose GetSpawnPose(int slot) => track != null ? track.SpawnPose(slot, spawnLift) : base.GetSpawnPose(slot);

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            progress.Clear();
            lastSeen.Clear();
            lineAt.Clear();
            pathCursor.Clear();
            botHeadway.Clear();
            botTurn.Clear();
            botBoosting.Clear();
            foreach (var p in players) progress[p] = 0;
            winner = null;
            finishers.Clear();
            // clock set for the mode's own laps on a clockLapLength lap: more laps or a longer track, proportionally more time
            TimeRemaining *= Laps / (float)OwnLaps;
            if (track != null && clockLapLength > 0f && track.path.Length > 2)
            {
                float length = 0f;
                for (int i = 0; i < track.path.Length; i++) length += Vector3.Distance(track.path[i], track.path[(i + 1) % track.path.Length]);
                TimeRemaining *= Mathf.Max(1f, length / clockLapLength);
            }
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var gates = GatesOf(track);
            foreach (var p in Players)
            {
                if (!p || finishers.Contains(p) || !p.IsInWorld) continue;
                if (p.transform.position.y < FallHeight && !p.TeleportPending)
                {
                    OnRespawnRequested(p);
                    continue;
                }
                // human players report their own gate crossings (client-authoritative); bots are checked on the host
                if (!p.IsBot) continue;

                int passed = progress.GetValueOrDefault(p);
                var gate = gates[passed % gates.Length];
                Vector3 here = p.transform.position;
                Vector3 before = lastSeen.TryGetValue(p, out var seen) && !p.TeleportPending && (seen - here).sqrMagnitude < SteppedOver * SteppedOver ? seen : here;
                lastSeen[p] = here;
                bool through = track != null
                    ? Counts(track, passed % gates.Length, before, here)
                    : Vector3.Distance(p.transform.position, gate.position) <= checkpointRadius;
                if (!through) continue;

                PassGate(p, gates);
            }
            UpdateSpeedHelp();
        }

        public override void OnPlayerReport(NetworkPlayer player, int a, int b)
        {
            if (a != ReportGate || !player || player.IsBot || !player.IsInWorld || finishers.Contains(player)) return;
            var gates = GatesOf(track);
            if (gates.Length == 0) return;
            int current = progress.GetValueOrDefault(player);
            if (b != current + 1) return;
            PassGate(player, gates);
        }

        void PassGate(NetworkPlayer p, Transform[] gates)
        {
            int passed = progress.GetValueOrDefault(p) + 1;
            var gate = gates[(passed - 1) % gates.Length];
            progress[p] = passed;
            if ((passed - 1) % gates.Length == 0) OverTheLine(p, gate);
            if (passed < TotalGates)
            {
                p.SetModeValue(passed);
                return;
            }
            // in: place kept, off the road, up in a drone over the rest
            finishers.Add(p);
            p.SetModeValue(FinishedValue(finishers.Count - 1));
            if (finishers.Count == 1)
            {
                winner = p;
                if (GameManager.Instance) GameManager.Instance.Celebrate(gate.position);
                // point decided: the rest get a last stretch, not the whole clock
                TimeRemaining = Mathf.Min(TimeRemaining, afterFirst);
            }
            p.SetInWorld(false);
        }

        /// <summary>Host: a car counted at the start gate; a lap ends there if it began one, and the next begins.</summary>
        void OverTheLine(NetworkPlayer p, Transform gate)
        {
            float at = RaceTiming.LineTime(gate, p.transform.position, p.Car ? p.Car.Velocity : Vector3.zero, Time.time);
            if (lineAt.TryGetValue(p, out float before)) p.SetLap(at - before);
            lineAt[p] = at;
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            int passed = progress.GetValueOrDefault(player);
            pathCursor.Remove(player);
            botHeadway.Remove(player);
            if (passed == 0)
            {
                PlaceAtSpawn(player);
                return;
            }
            var gates = GatesOf(track);
            var last = gates[(passed - 1) % gates.Length];
            // a modelled track's gates face along the road; the playground's are far apart on open ground
            Vector3 direction = track != null ? last.forward : gates[passed % gates.Length].position - last.position;
            direction = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (direction.sqrMagnitude < 0.01f) direction = last.forward;
            direction = Flat(direction).normalized;
            Vector3 spot = RespawnSpot(player, last, direction, (passed - 1) % gates.Length);
            player.Teleport(spot + Vector3.up * 0.6f, Quaternion.LookRotation(direction, Vector3.up));
        }

        /// <summary>Where across the gate a reset car goes: the middle, or the first free lane out to either side (on the road) if a car or mine is there.</summary>
        Vector3 RespawnSpot(NetworkPlayer player, Transform gate, Vector3 direction, int gateIndex)
        {
            Vector3 across = Vector3.Cross(Vector3.up, direction);
            float half = track != null && gateIndex < track.gateHalfWidths.Length ? track.gateHalfWidths[gateIndex] : 9f;
            float reach = Mathf.Max(0f, half - 2.5f);
            foreach (float offset in RespawnLanes)
            {
                if (Mathf.Abs(offset) > reach) continue;
                Vector3 spot = gate.position + across * offset;
                if (offset != 0f)
                {
                    // low enough to stay under the gate's banner; no road there: not a lane
                    if (!CombatRaceNet.GroundBelow(spot + Vector3.up * 1.5f, 5f, out float ground)) continue;
                    spot.y = ground;
                }
                if (!SpotTaken(player, spot)) return spot;
            }
            return gate.position;
        }

        /// <summary>Host: something already sits at <paramref name="spot"/> that a car put back there would land on (another car or a road obstacle like a fallen log).</summary>
        protected virtual bool SpotTaken(NetworkPlayer player, Vector3 spot)
        {
            if (Players != null)
                foreach (var p in Players)
                    if (p && p != player && p.IsInWorld && FlatDistance(p.transform.position, spot) < 4.5f) return true;
            int hits = Physics.OverlapSphereNonAlloc(spot + Vector3.up * 1.25f, 1.6f, RespawnHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                var c = RespawnHits[i];
                if (!c || c is TerrainCollider || c.attachedRigidbody || c.GetComponentInParent<Cars.CarController>()) continue;
                // ignore flat road/shoulder meshes at or below ground level; only real obstacles rising into the car body block respawn
                if (c.bounds.max.y <= spot.y + 0.35f) continue;
                return true;
            }
            return false;
        }

        /// <summary>Host: two cars trade places (combat race teleport): each takes the other's gates passed.</summary>
        protected void SwapProgress(NetworkPlayer a, NetworkPlayer b)
        {
            int pa = progress.GetValueOrDefault(a), pb = progress.GetValueOrDefault(b);
            progress[a] = pb;
            progress[b] = pa;
            a.SetModeValue(pb);
            b.SetModeValue(pa);
            foreach (var p in new[] { a, b })
            {
                pathCursor.Remove(p);
                botHeadway.Remove(p);
            }
            // the lap goes with the place: the one sent ahead has not driven it in no time
            bool hasA = lineAt.Remove(a, out float la), hasB = lineAt.Remove(b, out float lb);
            if (hasB) lineAt[a] = lb;
            if (hasA) lineAt[b] = la;
        }

        /// <summary>Every machine, told by the host: two cars traded places, so their times along the road trade too.</summary>
        public void SwapTiming(NetworkPlayer a, NetworkPlayer b) => timing.Swap(a, b);

        /// <summary>Host: metres along the road each racing car is behind the first racing car (that one 0); cars out of the world are not listed.</summary>
        protected void GapsBehindLeader(Dictionary<NetworkPlayer, float> into)
        {
            into.Clear();
            if (Players == null) return;
            float best = float.MinValue;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || finishers.Contains(p)) continue;
                float along = RaceProgress(track, progress.GetValueOrDefault(p), p.transform.position);
                into[p] = along;
                best = Mathf.Max(best, along);
            }
            if (into.Count == 0) return;
            float perGate = MetresPerGate(track);
            foreach (var p in into.Keys.ToList()) into[p] = Mathf.Max(0f, (best - into[p]) * perGate);
        }

        // host: the room's catch-up help (RaceCatchUp), a few times a second
        const float SpeedHelpInterval = 0.25f;
        readonly Dictionary<NetworkPlayer, float> leadGaps = new(), speedHelp = new();
        float speedHelpAt;

        void UpdateSpeedHelp()
        {
            if (Time.time < speedHelpAt) return;
            speedHelpAt = Time.time + SpeedHelpInterval;
            speedHelp.Clear();
            var gm = GameManager.Instance;
            // the winner is in: the places after it are driven for without
            if (gm && gm.Rules.CatchUp && finishers.Count == 0)
            {
                GapsBehindLeader(leadGaps);
                RaceCatchUp.Of(leadGaps, speedHelp);
            }
            foreach (var p in Players)
                if (p) p.SetSpeedHelp(speedHelp.GetValueOrDefault(p));
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            leadGaps.Remove(player);
            finishers.Remove(player);
            progress.Remove(player);
            lastSeen.Remove(player);
            lineAt.Remove(player);
            pathCursor.Remove(player);
            botHeadway.Remove(player);
            botTurn.Remove(player);
            botBoosting.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            if (Players != null)
                foreach (var p in Players) if (p) p.SetSpeedHelp();
            if (winner) return new List<NetworkPlayer> { winner };
        // time up: furthest scores (gates, then distance to the next), so a tie on gates still has one winner; none if nobody crossed the start
            var leader = Players != null ? Standings(track, Players).FirstOrDefault() : null;
            return leader && progress.GetValueOrDefault(leader) > 0 ? new List<NetworkPlayer> { leader } : new List<NetworkPlayer>();
        }

        // places behind the winner: finishers in arrival order, then the rest by standing when it ended (not past the start: nowhere)
        public override float Placing(NetworkPlayer player)
        {
            int place = finishers.IndexOf(player);
            if (place >= 0) return 10000f - place;
            if (Players == null || progress.GetValueOrDefault(player) <= 0) return 0f;
            var standings = Standings(track, Players);
            int index = standings.IndexOf(player);
            return index < 0 ? 0f : standings.Count - index;
        }

        // HUD data from replicated state only: gates passed are ModeValue, the track is the one nearest the local car, finish is ModeValue reaching the total

        public override HudArchetype HudLayout => HudArchetype.Race;

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            var shown = ShownTrack(player);
            var order = HudOrder(players, shown);
            entry.Rank = order.IndexOf(player) + 1;
            int totalGates = TotalGatesOf(shown);
            GapAhead(ref entry, order, shown);
            if (GatesOf(shown).Length > 0)
                entry.Progress = Mathf.Clamp01(RaceProgress(shown, player.ModeValue, player.transform.position) / totalGates);
            if (player.ModeValue >= totalGates && GatesOf(shown).Length > 0)
            {
                entry.State = HudRankState.Finished;
                entry.ValueKey = "hud.state.finished";
                // in behind the winner: by how much (too close for a tenth: just in)
                if (entry.Rank > 1 && timing.Gap(order[0], player, totalGates, out float lost) && lost >= 0.05f)
                {
                    entry.ValueKey = null;
                    entry.Kind = HudValueKind.GapSeconds;
                    entry.Value = lost;
                }
                return entry;
            }
            if (order.Count > 0 && order[0] != player && timing.Gap(order[0], player, totalGates, out float gap))
            {
                entry.Kind = HudValueKind.GapSeconds;
                entry.Value = gap;
                return entry;
            }
            // the leader was never seen where this car is (the grid, joined late): metres
            NetworkPlayer reference = null;
            foreach (var p in order)
                if (p.ModeValue < TotalGatesOf(shown))
                {
                    reference = p;
                    break;
                }
            if (reference && reference != player)
            {
                float behind = RaceProgress(shown, reference.ModeValue, reference.transform.position)
                               - RaceProgress(shown, player.ModeValue, player.transform.position);
                entry.Kind = HudValueKind.GapMetres;
                entry.Value = Mathf.Max(0f, behind * MetresPerGate(shown));
            }
            return entry;
        }

        // between the two cars themselves: what the leader lost on the road between them is not their gap
        void GapAhead(ref HudRankEntry entry, List<NetworkPlayer> order, RaceTrackSet.Track shown)
        {
            if (entry.Rank < 2) return;
            NetworkPlayer ahead = order[entry.Rank - 2], player = entry.Player;
            int total = TotalGatesOf(shown);
            if (timing.Gap(ahead, player, total, out float seconds))
            {
                entry.AheadKind = HudValueKind.GapSeconds;
                entry.Ahead = seconds;
            }
            else if (ahead.ModeValue < total)
            {
                float metres = RaceProgress(shown, ahead.ModeValue, ahead.transform.position)
                               - RaceProgress(shown, player.ModeValue, player.transform.position);
                entry.AheadKind = HudValueKind.GapMetres;
                entry.Ahead = Mathf.Max(0f, metres * MetresPerGate(shown));
            }
        }

        public override void FillHudObjective(HudObjective into)
        {
            if (!string.IsNullOrEmpty(MapScene)) into.MapKey = "map." + MapScene;
            var local = NetworkPlayer.Local;
            if (!local) return;
            var shown = ShownTrack(local);
            int gateCount = GatesOf(shown).Length;
            if (gateCount == 0) return;
            ObserveFinishes(local, shown);
            var gm = GameManager.Instance;
            if (gm && AnyFinished(shown))
                into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.race.closing", gm.RoundTimeRemaining));
            int passed = local.ModeValue;
            if (passed >= TotalGatesOf(shown)) return;
            int lap = LapOf(Mathf.Max(1, passed), gateCount);
            into.Counters.Add(new HudCounter { Icon = HudIcon.Lap, Key = "hud.race.lap", Value = lap, Max = Laps, Team = -1 });
            if (Laps > 1 && lap == Laps && passed > 0 && passed < TotalGatesOf(shown))
                into.Chips.Add(new HudChip(HudChipKind.Event, "hud.race.finallap"));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            var shown = ShownTrack(local);
            var gates = GatesOf(shown);
            if (gates.Length == 0) return;
            int passed = local.ModeValue;
            int total = TotalGatesOf(shown);
            var order = HudOrder(NetworkPlayer.All, shown);
            int rank = order.IndexOf(local) + 1;

            if (passed >= total)
            {
                into.Main = rank == 1 ? new HudText("hud.race.won") : new HudText("hud.race.finished", rank);
                into.Done = true;
                return;
            }
            into.Main = new HudText("hud.race.rank", rank, order.Count);
            // the start line has no number, the gates after it count from 1
            int due = passed % gates.Length;
            into.Sub = passed == total - 1 ? new HudText("hud.race.finishline")
                : due == 0 ? new HudText("hud.race.start")
                : new HudText("hud.race.gate", due, gates.Length - 1);

            // place won or lost: arrow for a moment
            if (hudShownRank > 0 && rank > 0 && rank != hudShownRank)
            {
                hudTrend = rank < hudShownRank ? 1 : -1;
                hudTrendUntil = Time.time + 1.5f;
            }
            hudShownRank = rank;
            into.Trend = Time.time < hudTrendUntil ? hudTrend : 0;

            // back on track only when it helps: turned round, or stuck a while
            if (gateWatch.Missed || wrongWayFor > (PlainHud ? 3f : 1.2f) || stillFor > 3f) into.Hint = new HudText("hud.hint.reset");
        }

        public override void FillHudLaps(NetworkPlayer local, HudLaps into)
        {
            if (!local) return;
            var shown = ShownTrack(local);
            int gateCount = GatesOf(shown).Length, total = TotalGatesOf(shown);
            if (gateCount == 0) return;
            into.On = true;
            into.TakeLaps(local);
            into.Track = trackBest;
            if (local.ModeValue < total) into.Running = timing.RunningLap(local);
            var order = HudOrder(NetworkPlayer.All, shown);
            int at = order.IndexOf(local);
            if (at < 0) return;
            if (at > 0 && timing.Gap(order[at - 1], local, total, out float ahead)) (into.Ahead, into.AheadGap) = (order[at - 1], ahead);
            if (at + 1 < order.Count && timing.Gap(local, order[at + 1], total, out float behind)) (into.Behind, into.BehindGap) = (order[at + 1], behind);
        }

        /// <summary>Every machine, per frame while the round runs: where every car is, for the gaps. Kept as it was at the round's end.</summary>
        void ObserveTiming(bool racing, GameState state, RaceTrackSet.Track shown)
        {
            bool running = racing && state == GameState.Playing;
            // kept through the round's end, gone before the next one's grid
            if (running && !timingOn || !racing || state is not (GameState.Playing or GameState.RoundEnd)) timing.Clear();
            if (running && !timingOn)
            {
                // the record to beat, read once: the new one is kept at the round's end (a twist's laps are not the track's)
                var gm = GameManager.Instance;
                trackBest = gm && gm.Mutator == RoundMutator.None && !string.IsNullOrEmpty(RecordKey) ? PlayerStats.Best(RecordKey) / 1000f : 0f;
            }
            timingOn = running;
            int gateCount = GatesOf(shown).Length;
            if (!running || gateCount == 0) return;
            int total = TotalGatesOf(shown);
            foreach (var p in NetworkPlayer.All)
                if (p && (p.IsInWorld || p.ModeValue >= total))
                    timing.Observe(p, p.ModeValue, gateCount, Mathf.Min(total, RaceProgress(shown, p.ModeValue, p.transform.position)), Time.time);
        }

        // the arches and the road show the way; only a gate driven past is pointed out, as it lies behind the car
        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            if (!local || !gateWatch.Missed) return;
            var shown = ShownTrack(local);
            var gates = GatesOf(shown);
            int passed = local.ModeValue, total = TotalGatesOf(shown);
            if (gates.Length == 0 || passed >= total) return;
            var gate = gates[passed % gates.Length];
            if (!gate) return;
            into.Add(new HudArrow
            {
                Icon = passed == total - 1 ? HudIcon.Finish : HudIcon.Gate,
                Position = gate.position,
                Team = -1,
                Primary = true,
                OnScreen = true,
            });
        }

        public override bool HudTurnBack(NetworkPlayer local) => local && !gateWatch.Missed && wrongWayFor > 1.2f;

        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            if (!local) return default;
            // before the wrong way: turning back for a missed gate is the right thing to do
            if (gateWatch.Missed) return (new HudText("hud.race.missed"), new HudText("hud.race.missed.sub"));
            if (wrongWayFor > 1.2f) return (new HudText("hud.race.wrongway"), new HudText("hud.race.wrongway.sub"));
            if (Time.time < finalLapUntil) return (new HudText("hud.race.finallap.big"), default);
            return default;
        }

        bool AnyFinished(RaceTrackSet.Track shown)
        {
            int total = TotalGatesOf(shown);
            foreach (var p in NetworkPlayer.All)
                if (p && p.ModeValue >= total) return true;
            return false;
        }

        /// <summary>Every machine, per frame: a car just in goes to the feed; the first in, in the middle with seconds left; the local car's finish and drone option.</summary>
        void ObserveFinishes(NetworkPlayer local, RaceTrackSet.Track shown)
        {
            if (!hud.Begin(this)) return;
            // first look at a round (joined late too) only takes note
            bool quiet = hud.FreshRound;
            int total = TotalGatesOf(shown);
            bool anyBefore = false;
            foreach (var p in NetworkPlayer.All)
                if (p && hud.DoneAt(p) >= 0f) anyBefore = true;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                bool newlyIn = p.ModeValue >= total && hud.DoneAt(p) < 0f;
                hud.MarkDone(p, p.ModeValue >= total);
                if (!newlyIn || quiet) continue;
                HudEvents.Raise(HudEvent.Feed(HudIcon.Finish, p));
                if (p == local)
                {
                    int rank = HudOrder(NetworkPlayer.All, shown).IndexOf(local) + 1;
                    bool drones = GameManager.Instance && GameManager.Instance.ChaosOpen;
                    HudEvents.Raise(HudEvent.Center(rank == 1 ? new HudText("hud.race.won") : new HudText("hud.race.finished", rank),
                        drones ? new HudText("hud.race.drone.sub") : default));
                }
                else if (!anyBefore && local.IsInWorld && local.ModeValue < total)
                {
                    HudEvents.Raise(HudEvent.Center(new HudText("hud.race.firstin", player: p),
                        new HudText("hud.race.closing.sub", Mathf.Ceil(GameManager.Instance.RoundTimeRemaining))));
                }
                anyBefore = true;
            }
        }

        // track as this machine sees it: the local car's, so one machine's tower rows share a track
        RaceTrackSet.Track ShownTrack(NetworkPlayer fallback) => PresentedTrack(NetworkPlayer.Local ? NetworkPlayer.Local : fallback);

        List<NetworkPlayer> HudOrder(IReadOnlyList<NetworkPlayer> players, RaceTrackSet.Track shown)
        {
            if (hudOrderFrame == Time.frameCount && hudOrderTrack == shown) return hudOrder;
            hudOrderFrame = Time.frameCount;
            hudOrderTrack = shown;
            hudOrder.Clear();
            if (players != null) hudOrder.AddRange(Standings(shown, players.Where(p => p)));
            return hudOrder;
        }

        // rough gate spacing, to turn a gap in gates into metres: centre line (or the gates' loop) over gate count
        float MetresPerGate(RaceTrackSet.Track t)
        {
            if (t != null && metresPerGate.TryGetValue(t, out float known)) return known;
            var gates = GatesOf(t);
            if (gates.Length == 0) return 0f;
            float length = 0f;
            if (t != null && t.path.Length >= 2)
                for (int i = 0; i < t.path.Length; i++) length += Vector3.Distance(t.path[i], t.path[(i + 1) % t.path.Length]);
            else
                for (int i = 0; i < gates.Length; i++)
                    if (gates[i] && gates[(i + 1) % gates.Length])
                        length += Vector3.Distance(gates[i].position, gates[(i + 1) % gates.Length].position);
            float per = length / gates.Length;
            if (t != null) metresPerGate[t] = per;
            return per;
        }

        /// <summary>Any machine: cars in race order, by gates passed (ModeValue), then distance along the road to the next gate.</summary>
        protected List<NetworkPlayer> Standings(RaceTrackSet.Track t, IEnumerable<NetworkPlayer> racers)
        {
            var list = racers.Where(p => p).Select(p => (player: p, along: RaceProgress(t, p.ModeValue, p.transform.position))).ToList();
            list.Sort((a, b) => b.along.CompareTo(a.along));
            return list.Select(e => e.player).ToList();
        }

        /// <summary>How far into the race a car is: gates passed plus the share (0..1) of the road to the next gate, along the centre line or by closeness.</summary>
        float RaceProgress(RaceTrackSet.Track t, int passed, Vector3 position)
        {
            var gates = GatesOf(t);
            if (gates.Length == 0 || passed >= TotalGatesOf(t)) return passed;
            if (t == null || t.path.Length < 2 || t.gatePathIndex.Length < gates.Length)
            {
                var gate = gates[passed % gates.Length];
                return gate ? passed + 0.999f / (1f + Vector3.Distance(position, gate.position) / 100f) : passed;
            }
            int n = t.path.Length, gateCount = gates.Length;
            int lastGate = t.gatePathIndex[(passed - 1 + gateCount) % gateCount];
            int leg = (t.gatePathIndex[passed % gateCount] - lastGate + n) % n;
            if (leg == 0) leg = n;
            int sinceGate = (ClosestOnLeg(t, passed, position) - lastGate + n) % n;
            return passed + Mathf.Clamp01(sinceGate / (float)leg) * 0.999f;
        }

        /// <summary>The track a player is racing on: the host's pick, or on a client the one nearest their car.</summary>
        RaceTrackSet.Track PresentedTrack(NetworkPlayer player)
        {
            if (track != null || !tracks || !player) return track;
            return tracks.Nearest(player.transform.position);
        }

        // tracks run on the ground between rails; a probe for drops would brake at every bend over a slope
        public override bool BotsMindTheEdge => false;

        protected float BotTurnAhead(NetworkPlayer bot) => botTurn.GetValueOrDefault(bot);

        public override bool BotsUseGrid => false;

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var gates = GatesOf(track);
            if (gates.Length == 0 || finishers.Contains(bot)) return BotGoal.None;
            int passed = progress.GetValueOrDefault(bot);
            if (track == null || track.path.Length < 2)
                return BotGoal.DriveTo(gates[passed % gates.Length].position, 24f, boost: true);
            return FollowPath(bot, passed);
        }

        // aim ahead along the centre line (further when faster), slow for bends
        BotGoal FollowPath(NetworkPlayer bot, int passed)
        {
            var path = track.path;
            int n = path.Length;
            Vector3 position = bot.transform.position;

            int cursor;
            if (!pathCursor.TryGetValue(bot, out cursor) || FlatDistance(path[cursor], position) > 30f)
                cursor = ClosestOnLeg(track, passed, position);
            for (int i = 0; i < 12 && FlatDistance(path[(cursor + 1) % n], position) < FlatDistance(path[cursor], position); i++)
                cursor = (cursor + 1) % n;
            pathCursor[bot] = cursor;

            // no headway for a while (hung on a rail, spun into a wall): back to the last gate like a player's reset
            // headway = gates passed + points driven since the last, not the raw path index (it drops to 0 wherever the path's first point lies)
            int gateCount = track.gates.Length;
            int lastGate = track.gatePathIndex[(passed - 1 + gateCount) % gateCount];
            int leg = (track.gatePathIndex[passed % gateCount] - lastGate + n) % n;
            if (leg == 0) leg = n;
            int sinceGate = (cursor - lastGate + n) % n;
            // further past the next gate than halfway round the lap means just short of the last gate (counted a little before its path point)
            if (sinceGate > leg + (n - leg) / 2) sinceGate -= n;
            int headway = passed * n + sinceGate;
            if (!botHeadway.TryGetValue(bot, out var record) || headway > record.best) botHeadway[bot] = (headway, Time.time);
            else if (Time.time - record.since > BotStuckReset && !bot.TeleportPending)
            {
                OnRespawnRequested(bot);
                return BotGoal.None;
            }

            // went past the next gate without it counting (shoved round it): back to the gate
            int beyond = sinceGate - leg;
            if (beyond > 3 && beyond < (n - leg) / 2)
                return BotGoal.DriveTo(track.gates[passed % gateCount].position, 10f);

            float speed = Mathf.Abs(bot.Car ? bot.Car.ForwardSpeed : 0f);
            int ahead = Mathf.Max(2, Mathf.CeilToInt(Mathf.Clamp(speed * 0.9f, 16f, 34f) / StepLength(cursor)));
            Vector3 target = path[(cursor + ahead) % n];

            int span = Mathf.Max(3, Mathf.CeilToInt(Mathf.Max(speed * 2.5f, 40f) / StepLength(cursor)));
            Vector3 from = Flat(path[(cursor + 1) % n] - path[cursor]);
            Vector3 to = Flat(path[(cursor + span) % n] - path[(cursor + span - 1) % n]);
            float turn = Vector3.Angle(from, to);
            botTurn[bot] = turn;
            float wanted = Mathf.Lerp(32f, 10f, Mathf.InverseLerp(15f, 120f, turn)) * Mathf.Lerp(0.95f, 1.08f, Aggression(bot));
            // boost (tank waits after each use): started only with a long straight ahead, held until a real bend
            int far = Mathf.Max(3, Mathf.CeilToInt(60f / StepLength(cursor)));
            float longTurn = Vector3.Angle(from, Flat(path[(cursor + far) % n] - path[(cursor + far - 1) % n]));
            bool boosting = botBoosting.Contains(bot);
            if (!boosting && longTurn < 20f && turn < 20f) botBoosting.Add(bot);
            else if (boosting && turn > 40f) botBoosting.Remove(bot);
            return Racecraft(bot, target, wanted, turn, botBoosting.Contains(bot));
        }

        readonly HashSet<NetworkPlayer> botBoosting = new();

        /// <summary>Bots race the others: tuck into a tow behind a car ahead on a straight, then pull out to the freer side and pass boosting. In bends or with nobody ahead, the racing line.</summary>
        BotGoal Racecraft(NetworkPlayer bot, Vector3 target, float wanted, float turn, bool boostOk)
        {
            var me = bot.Car;
            bool straight = turn < 25f;
            if (!me || !straight) return BotGoal.DriveTo(target, wanted, boost: false).AvoidingCars();

            Cars.CarController ahead = null;
            Vector3 aheadLocal = Vector3.zero;
            foreach (var other in Cars.CarController.All)
            {
                if (!other || other == me || !other.IsInWorld) continue;
                Vector3 local = bot.transform.InverseTransformPoint(other.transform.position);
                if (local.z < 3f || local.z > 30f || Mathf.Abs(local.x) > 6f || Mathf.Abs(local.y) > 3f) continue;
                if (ahead && local.z >= aheadLocal.z) continue;
                ahead = other;
                aheadLocal = local;
            }
            if (!ahead) return BotGoal.DriveTo(target, wanted, boost: boostOk).AvoidingCars();

            Vector3 right = bot.transform.right;
            // a wreck, not a tow (crawling, spun, far slower): no slipstream, tucking in would only ram it; pass on the freer side, off the boost
            Vector3 aheadVelocity = ahead.Velocity;
            float aheadSpeed = Vector3.Dot(aheadVelocity, Flat(bot.transform.forward).normalized);
            if (aheadSpeed < 14f || me.ForwardSpeed - aheadSpeed > 8f)
            {
                float clear = aheadLocal.x >= 0f ? -1f : 1f;
                return BotGoal.DriveTo(target + right * clear * 4.2f, wanted, boost: boostOk && me.ForwardSpeed > 12f).AvoidingCars();
            }
            if (aheadLocal.z > Mathf.Lerp(12f, 7f, Aggression(bot)) && me.Draft < 0.7f)
            {
                Vector3 tucked = target + right * (aheadLocal.x * 0.75f);
                return BotGoal.DriveTo(tucked, wanted + 4f, boost: false);
            }
            float side = aheadLocal.x >= 0f ? -1f : 1f;
            Vector3 pass = target + right * side * 3.8f;
            return BotGoal.DriveTo(pass, wanted + 6f, boost: boostOk).AvoidingCars();
        }

        /// <summary>The map's track set (null on maps that give gates by hand).</summary>
        protected RaceTrackSet TrackSet => tracks;

        /// <summary>Host: puts a car back on the road at the nearest point of its current leg, facing along it, stopped.
        /// It gains nothing (no gate is passed) and loses only the way back.</summary>
        protected void PutOnRoad(NetworkPlayer player)
        {
            if (!player || track == null || track.path.Length < 2 || track.gatePathIndex.Length < track.gates.Length)
            {
                OnRespawnRequested(player);
                return;
            }
            int passed = progress.GetValueOrDefault(player);
            if (passed == 0)
            {
                PlaceAtSpawn(player);
                return;
            }
            var path = track.path;
            int i = ClosestOnLeg(track, passed, player.transform.position);
            // before the gate it is due at, never just past it
            var due = track.gates[passed % track.gates.Length];
            int last = track.gatePathIndex[(passed - 1 + track.gates.Length) % track.gates.Length];
            for (int k = 0; k < 6 && due.InverseTransformPoint(path[i]).z is > -5f and < 20f && i != last; k++)
                i = (i - 1 + path.Length) % path.Length;
            Vector3 direction = Flat(path[(i + 1) % path.Length] - path[i]);
            if (direction.sqrMagnitude < 0.01f) direction = Flat(path[i] - path[(i - 1 + path.Length) % path.Length]);
            pathCursor.Remove(player);
            botHeadway.Remove(player);
            player.Teleport(path[i] + Vector3.up * 0.6f, Quaternion.LookRotation(direction.normalized, Vector3.up));
        }

        static int ClosestOnLeg(RaceTrackSet.Track t, int passed, Vector3 position) => t.ClosestOnLeg(passed, position);

        float StepLength(int i) => Mathf.Max(1f, Vector3.Distance(track.path[i], track.path[(i + 1) % track.path.Length]));

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        static float FlatDistance(Vector3 a, Vector3 b) => Flat(a - b).magnitude;

        void Start()
        {
            if (checkpoints.Length > 0) RaceTrackSet.LabelStart(checkpoints[0]);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            var local = NetworkPlayer.Local;
            bool racing = gm && gm.IsSpawned && gm.Mode == this && gm.State != GameState.Lobby && local;
            var shown = racing ? PresentedTrack(local) : null;
            var gates = GatesOf(shown);
            bool playing = racing && gm.State == GameState.Playing;
            CheckLocalGate(playing, local, shown);
            UpdateCues(playing, local, shown);
            ObserveTiming(racing, racing ? gm.State : GameState.Lobby, shown);
            int displayPassed = LocalDisplayPassed(local);
            int next = racing && gates.Length > 0 && displayPassed < TotalGatesOf(shown) ? displayPassed % gates.Length : -1;
            int green = racing && Time.time < greenUntil ? greenGate : -1;
            if (next == highlighted && shown == highlightedTrack && green == highlightedGreen) return;
            highlighted = next;
            highlightedTrack = shown;
            highlightedGreen = green;

            block ??= new MaterialPropertyBlock();
            Paint(gateHighlights, shown == null ? next : -1, shown == null ? green : -1);
            if (tracks)
                foreach (var t in tracks.Tracks)
                    Paint(t.banners, t == shown ? next : -1, t == shown ? green : -1);
        }

        /// <summary>Local machine: checks the player's own car against their next gate and reports crossings to the host.</summary>
        void CheckLocalGate(bool playing, NetworkPlayer local, RaceTrackSet.Track shown)
        {
            if (!playing || !local || !local.IsOwner || local.IsBot || !local.IsInWorld)
            {
                hasLocalLastPos = false;
                localObservedMode = -1;
                localReportedPassed = -1;
                return;
            }
            var gates = GatesOf(shown);
            int total = TotalGatesOf(shown);
            if (gates.Length == 0) return;

            int modeValue = local.ModeValue;
            if (modeValue != localObservedMode)
            {
                // host updated progress (normal advance or CombatRace swap): keep optimistic report only on an advance toward it
                bool advanced = localObservedMode >= 0 && modeValue > localObservedMode && modeValue <= localReportedPassed;
                localObservedMode = modeValue;
                if (!advanced) localReportedPassed = -1;
            }
            else if (localReportedPassed > modeValue && Time.unscaledTime - localReportAt > LocalReportRetry)
            {
                // the line is crossed only once: a report the host did not take (its word was on the way) is said again
                localReportAt = Time.unscaledTime;
                local.ReportToMode(ReportGate, modeValue + 1);
            }

            int passed = Mathf.Max(modeValue, localReportedPassed);
            if (passed >= total)
            {
                hasLocalLastPos = false;
                return;
            }

            Vector3 here = local.transform.position;
            Vector3 before = hasLocalLastPos && !local.TeleportPending && (localLastPos - here).sqrMagnitude < SteppedOver * SteppedOver ? localLastPos : here;
            localLastPos = here;
            hasLocalLastPos = true;

            int gateIndex = passed % gates.Length;
            bool through = shown != null
                ? Counts(shown, gateIndex, before, here)
                : Vector3.Distance(here, gates[gateIndex].position) <= checkpointRadius;
            if (!through) return;

            int nextPassed = passed + 1;
            localReportedPassed = nextPassed;
            localReportAt = Time.unscaledTime;
            local.ReportToMode(ReportGate, nextPassed);
        }

        int LocalDisplayPassed(NetworkPlayer local) => local ? Mathf.Max(local.ModeValue, localReportedPassed) : 0;

        /// <summary>Local car cues (see <see cref="HudCenter"/>): "SON TUR!" at the last lap's start, and a warning after driving against the road for a while.</summary>
        void UpdateCues(bool playing, NetworkPlayer local, RaceTrackSet.Track shown)
        {
            if (!playing)
            {
                cueValue = -1;
                finalLapUntil = wrongWayFor = stillFor = greenUntil = 0f;
                gateWatch.Clear();
                return;
            }
            int gateCount = GatesOf(shown).Length;
            int value = LocalDisplayPassed(local);
            if (gateCount > 0 && Laps > 1 && cueValue >= 0 && value > cueValue && value < TotalGatesOf(shown)
                && LapOf(value, gateCount) == Laps && LapOf(Mathf.Max(1, cueValue), gateCount) < Laps)
            {
                finalLapUntil = Time.time + 2.5f;
                if (PlainHud) Audio.SoundBank.Play2D(Audio.SoundBank.Whistle, 0.4f);
            }
            // through a gate: it turns green and rings, so passing one is never in doubt
            if (gateCount > 0 && cueValue >= 0 && value > cueValue && value < TotalGatesOf(shown))
            {
                greenGate = (value - 1) % gateCount;
                greenUntil = Time.time + GreenFor;
                Audio.SoundBank.Play2D(Audio.SoundBank.GatePass, 0.45f);
            }
            cueValue = value;

            bool racingOn = shown != null && gateCount > 0 && local.IsInWorld && value < TotalGatesOf(shown);
            bool missedBefore = gateWatch.Missed;
            if (!racingOn) gateWatch.Clear();
            else if (gateWatch.Update(shown, value, local.transform.position, Time.deltaTime) && !missedBefore)
                Audio.SoundBank.Play2D(Audio.SoundBank.Alarm, 0.5f);

            bool wrongWay = false;
            if (shown != null && shown.path.Length >= 2 && shown.gatePathIndex.Length >= gateCount && gateCount > 0 && local.Car
                && local.IsInWorld && value < TotalGatesOf(shown))
            {
                var path = shown.path;
                int i = ClosestOnLeg(shown, value, local.transform.position);
                Vector3 road = Flat(path[(i + 1) % path.Length] - path[i]);
                Vector3 velocity = Flat(local.Car.Velocity);
                wrongWay = velocity.magnitude > 5f && road.sqrMagnitude > 0.01f && Vector3.Dot(velocity.normalized, road.normalized) < -0.5f;
            }
            wrongWayFor = wrongWay ? wrongWayFor + Time.deltaTime : 0f;
            bool still = local.Car && local.IsInWorld && value < TotalGatesOf(shown) && Mathf.Abs(local.Car.ForwardSpeed) < 1f;
            stillFor = still ? stillFor + Time.deltaTime : 0f;
        }

        void Paint(Renderer[] banners, int next, int green)
        {
            for (int i = 0; i < banners.Length; i++)
            {
                if (!banners[i]) continue;
                block.SetColor(BaseColorId, i == green && i != next ? passedGateColor : i == next ? nextGateColor : otherGateColor);
                banners[i].SetPropertyBlock(block);
            }
        }
    }
}

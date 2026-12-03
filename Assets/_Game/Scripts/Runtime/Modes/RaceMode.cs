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
    /// <summary>
    /// Laps through checkpoint gates in order; the first to cross the start gate after the last lap wins.
    /// Each round is raced on one of the <see cref="RaceTrackSet"/>'s tracks (without a set, on the gates given here).
    /// Progress (gates passed) is replicated through <see cref="NetworkPlayer.ModeValue"/>, so every machine
    /// highlights its own next gate; clients tell the round's track by the gates nearest their car.
    /// Reset (Backspace) puts you back at the last gate you passed.
    /// <para>
    /// The race goes on past the winner: the rest race for the places until all are in or the last stretch
    /// (<see cref="afterFirst"/>) runs out. A car that finishes leaves the road and its player flies a drone over the
    /// ones still racing (<see cref="ChaosDrone"/>), riding along with the one they pick and sabotaging it - an oil
    /// slick or a tyre dropped just ahead. A finisher's ModeValue is past the gates by its place
    /// (<see cref="FinishedValue"/>), so every machine's tower has the finishers in the order they came in.
    /// </para>
    /// </summary>
    public class RaceMode : GameMode
    {
        [Tooltip("Gates in driving order; the first one is the start / finish line. Used without a track set.")]
        [SerializeField] Transform[] checkpoints = Array.Empty<Transform>();
        [SerializeField] RaceTrackSet tracks;
        [Tooltip("Always this track (its scene's name, e.g. Map_Race_Highland), to try one out; empty: another each time.")]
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

        readonly Dictionary<NetworkPlayer, int> progress = new();
        // Bots: where along the track's centre line each one is, and since when it hasn't got further.
        readonly Dictionary<NetworkPlayer, int> pathCursor = new();
        readonly Dictionary<NetworkPlayer, (int best, float since)> botHeadway = new();
        // Bots: how much the road turns over the next couple of seconds (for the combat race's nitro).
        /// <summary>Host: how much the road ahead of each bot turns (degrees, over its next couple of seconds).</summary>
        protected readonly Dictionary<NetworkPlayer, float> botTurn = new();
        const float BotStuckReset = 8f;
        // Back at a gate: across it from the middle out, the first free spot (several cars resetting at once).
        static readonly float[] RespawnLanes = { 0f, -3.2f, 3.2f, -6.4f, 6.4f };
        // Every machine, for its own car: the final lap's flash and the wrong-way warning.
        int cueValue = -1;
        float finalLapUntil, wrongWayFor, stillFor;
        // Every machine, for its own plate: the place it showed last, and until when the ▲/▼ of a change stays.
        int hudShownRank;
        int hudTrend;
        float hudTrendUntil;
        // Every machine: the race order worked out this frame (the tower and the plate ask in the same frame).
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1;
        RaceTrackSet.Track hudOrderTrack;
        readonly Dictionary<RaceTrackSet.Track, float> metresPerGate = new();
        RaceTrackSet.Track track;
        NetworkPlayer winner;
        // Host: the cars in, in the order they came in (the first is the winner).
        readonly List<NetworkPlayer> finishers = new();
        // Every machine: the HUD's view of the race (a car coming in, once).
        readonly RaceHudKit hud = new();
        MaterialPropertyBlock block;
        RaceTrackSet.Track highlightedTrack;
        int highlighted = -2;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public override string DisplayName => Loc.T("mode.race.name");
        public override string Instructions => Loc.Plural("mode.race.rules", Laps);
        // Over when everyone racing is in, or the clock (cut to the last stretch by the first one in) runs out.
        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (finishers.Count > 0 && Players != null && Players.Where(p => p).All(p => finishers.Contains(p)));

        // ================= The finishers' drones =================

        // Dropped from a drone riding with a racer: an oil slick that spins it, or a tyre that knocks it.
        public override ChaosKind Chaos => ChaosKind.Oil;
        public override bool ChaosAllows(ChaosKind kind) => kind is ChaosKind.Oil or ChaosKind.Tyre;
        public override bool ChaosFollowsTarget => true;
        // Little and often: small trouble for the ones behind, not their race ended.
        public override float ChaosCooldown => 8f;
        // The drone aims by hand here (ChaosDrone.Follow): a smaller slick and tyre than the arenas', so it has to be
        // laid on the racing line, not just near the car.
        public override float ChaosRadiusScale => 0.66f;
        // A racer finishing is not one taken out.
        public override bool ChaosScores => false;

        /// <summary>
        /// The ModeValue of the car that came in <paramref name="place"/> (0: the winner): past every gate, the earlier
        /// the higher, so the race order (<see cref="Standings"/>) has them as they came in.
        /// </summary>
        int FinishedValue(int place) => TotalGates + Mathf.Max(1, FinishSlots - place);
        const int FinishSlots = 64;

        // The track scenes whose names the tables have ("map." + scene): every machine knows this round's scene before
        // the host has picked the track in it (clients never do).
        static readonly HashSet<string> TrackScenes = new()
        {
            "Map_Race_GrandPrix", "Map_Race_CoastalRoad", "Map_Race_MountainPass", "Map_Race_Highland",
            "Map_Combat_Poligon", "Map_Combat_Travertine", "Map_Combat_Dino", "Map_Combat_Future",
        };

        /// <summary>This round's track's name in this machine's language (empty for a scene without one).</summary>
        protected string TrackName => TrackScenes.Contains(MapScene ?? string.Empty) ? Loc.T("map." + MapScene) : string.Empty;

        /// <summary>Host, before a round: the track set in <see cref="onlyTrack"/>, or another than last time.</summary>
        public override int PickMapChoice()
        {
            if (!string.IsNullOrEmpty(onlyTrack))
                for (int i = 0; i < MapSceneCount; i++)
                    if (MapSceneAt(i) == onlyTrack) return i;
            return base.PickMapChoice();
        }

        /// <summary>Host: this round's track (null without a track set).</summary>
        public RaceTrackSet.Track Track => track;
        /// <summary>Host: this round's gates in driving order.</summary>
        public IReadOnlyList<Transform> Gates => GatesOf(track);
        /// <summary>
        /// Laps of this round: the room's setting for this mode (<see cref="RulesLaps"/>), or the mode's own. Read from the
        /// replicated rules, so every machine counts the same.
        /// </summary>
        public int Laps
        {
            get
            {
                var gm = GameManager.Instance;
                int set = gm ? RulesLaps(gm.Rules) : 0;
                return set > 0 ? Mathf.Clamp(set, MatchRules.MinLaps, MatchRules.MaxLaps) : OwnLaps;
            }
        }

        /// <summary>The mode's own laps (the room's "mode's own").</summary>
        public int OwnLaps => Mathf.Max(1, laps);

        /// <summary>The room's laps for this mode (0: the mode's own).</summary>
        protected virtual int RulesLaps(MatchRules rules) => rules.RaceLaps;
        /// <summary>Gates to pass in total: every gate each lap, then the start gate once more to finish.</summary>
        public int TotalGates => TotalGatesOf(track);

        Transform[] GatesOf(RaceTrackSet.Track t) => t != null ? t.gates : checkpoints;
        int TotalGatesOf(RaceTrackSet.Track t) => Laps * GatesOf(t).Length + 1;
        float FallHeight => track != null ? track.fallY : fallHeight;

        int LapOf(int passed, int gateCount) => Mathf.Clamp((passed - 1) / Mathf.Max(1, gateCount) + 1, 1, Laps);

        // The gates each car passed this round (progress is kept through EndRound; cleared in BeginRound).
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
            pathCursor.Clear();
            botHeadway.Clear();
            botTurn.Clear();
            botBoosting.Clear();
            foreach (var p in players) progress[p] = 0;
            winner = null;
            finishers.Clear();
            // The clock was set for the mode's own laps on a lap of clockLapLength: more laps or a longer track, as
            // much more time.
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

                int passed = progress.GetValueOrDefault(p);
                var gate = gates[passed % gates.Length];
                bool through = track != null
                    ? track.IsThroughGate(passed % gates.Length, p.transform.position)
                    : Vector3.Distance(p.transform.position, gate.position) <= checkpointRadius;
                if (!through) continue;

                passed++;
                progress[p] = passed;
                if (passed < TotalGates)
                {
                    p.SetModeValue(passed);
                    continue;
                }
                // In: its place kept, off the road, and up in a drone over the rest.
                finishers.Add(p);
                p.SetModeValue(FinishedValue(finishers.Count - 1));
                if (finishers.Count == 1)
                {
                    winner = p;
                    if (GameManager.Instance) GameManager.Instance.Celebrate(gate.position);
                    // The point is decided: the rest get a last stretch to come in, not the whole clock.
                    TimeRemaining = Mathf.Min(TimeRemaining, afterFirst);
                }
                p.SetInWorld(false);
            }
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
            // A modelled track's gates face along the road; the playground's are far apart on open ground.
            Vector3 direction = track != null ? last.forward : gates[passed % gates.Length].position - last.position;
            direction = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (direction.sqrMagnitude < 0.01f) direction = last.forward;
            direction = Flat(direction).normalized;
            Vector3 spot = RespawnSpot(player, last, direction, (passed - 1) % gates.Length);
            player.Teleport(spot + Vector3.up * 0.6f, Quaternion.LookRotation(direction, Vector3.up));
        }

        /// <summary>
        /// Where across the gate a reset car goes: the middle, or - with a car (or, in the combat race, a mine) already
        /// there - the first free lane out to either side, on the road under it; never two cars dropped into one spot.
        /// </summary>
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
                    // Low enough to stay under the gate's banner; no road there: not a lane.
                    if (!CombatRaceNet.GroundBelow(spot + Vector3.up * 1.5f, 5f, out float ground)) continue;
                    spot.y = ground;
                }
                if (!SpotTaken(player, spot)) return spot;
            }
            return gate.position;
        }

        /// <summary>Host: something already sits at <paramref name="spot"/> that a car put back there would land on.</summary>
        protected virtual bool SpotTaken(NetworkPlayer player, Vector3 spot)
        {
            if (Players == null) return false;
            foreach (var p in Players)
                if (p && p != player && p.IsInWorld && FlatDistance(p.transform.position, spot) < 4.5f) return true;
            return false;
        }

        /// <summary>
        /// Host: two cars trade places in the race (the combat race's teleport): each takes the other's gates passed, so
        /// the one put ahead does not have gates behind it still to pass, nor the one put back gates it never drove.
        /// </summary>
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
        }

        /// <summary>
        /// Host: how many metres along the road each car still racing is behind the first car still racing (that one 0);
        /// cars in or out of the world are not listed. The race's own progress (gates passed, then the road to the next).
        /// </summary>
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

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            finishers.Remove(player);
            progress.Remove(player);
            pathCursor.Remove(player);
            botHeadway.Remove(player);
            botTurn.Remove(player);
            botBoosting.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            if (winner) return new List<NetworkPlayer> { winner };
            // Time is up: whoever got furthest scores - gates passed, then how far along the road to the next one, so a
            // dead heat on gates still has one winner. Nobody scores if nobody even crossed the start.
            var leader = Players != null ? Standings(track, Players).FirstOrDefault() : null;
            return leader && progress.GetValueOrDefault(leader) > 0 ? new List<NetworkPlayer> { leader } : new List<NetworkPlayer>();
        }

        // The places behind the winner: the ones in by the order they came in, then the rest by where each stood in the
        // race when it ended (not past the start: nowhere).
        public override float Placing(NetworkPlayer player)
        {
            int place = finishers.IndexOf(player);
            if (place >= 0) return 10000f - place;
            if (Players == null || progress.GetValueOrDefault(player) <= 0) return 0f;
            var standings = Standings(track, Players);
            int index = standings.IndexOf(player);
            return index < 0 ? 0f : standings.Count - index;
        }

        // ================= The HUD as data (every machine, replicated state only) =================
        // The race needs nothing of the host's: the gates passed are every car's ModeValue, the track is the one
        // nearest this machine's car (PresentedTrack), the finish is ModeValue reaching the total.

        public override HudArchetype HudLayout => HudArchetype.Race;

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            var shown = ShownTrack(player);
            var order = HudOrder(players, shown);
            entry.Rank = order.IndexOf(player) + 1;
            int totalGates = TotalGatesOf(shown);
            if (GatesOf(shown).Length > 0)
                entry.Progress = Mathf.Clamp01(RaceProgress(shown, player.ModeValue, player.transform.position) / totalGates);
            if (player.ModeValue >= totalGates && GatesOf(shown).Length > 0)
            {
                entry.State = HudRankState.Finished;
                entry.ValueKey = "hud.state.finished";
                return entry;
            }
            // Behind the first still on the road, in metres (the leader's row shows none).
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

        public override void FillHudObjective(HudObjective into)
        {
            if (!string.IsNullOrEmpty(MapScene)) into.MapKey = "map." + MapScene;
            var local = NetworkPlayer.Local;
            if (!local) return;
            var shown = ShownTrack(local);
            int gateCount = GatesOf(shown).Length;
            if (gateCount == 0) return;
            ObserveFinishes(local, shown);
            // The first car is in: the clock is cut short for the rest (afterFirst).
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
            into.Sub = passed == 0 ? new HudText("hud.race.start")
                : passed == total - 1 ? new HudText("hud.race.finishline")
                : new HudText("hud.race.gate", passed % gates.Length + 1, gates.Length);

            // A place won or lost: ▲ / ▼ for a moment.
            if (hudShownRank > 0 && rank > 0 && rank != hudShownRank)
            {
                hudTrend = rank < hudShownRank ? 1 : -1;
                hudTrendUntil = Time.time + 1.5f;
            }
            hudShownRank = rank;
            into.Trend = Time.time < hudTrendUntil ? hudTrend : 0;

            // Back on track only when it helps: turned round, or stuck for a while.
            if (wrongWayFor > 1.2f || stillFor > 3f) into.Hint = new HudText("hud.hint.reset");
        }

        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            if (!local) return;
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

        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            if (!local) return default;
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

        /// <summary>
        /// Every machine, once a frame: a car just in - in the feed; the first one, in the middle for those still racing
        /// (and the seconds they have left); the local car's own finish, with what it can do now (the drone).
        /// </summary>
        void ObserveFinishes(NetworkPlayer local, RaceTrackSet.Track shown)
        {
            if (!hud.Begin(this)) return;
            // The first look at a round (joined late, too) only takes note: nothing "just" happened.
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

        // The track as this machine sees it: the local car's (every row of one machine's tower on the same track).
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

        // Roughly how far apart the gates are, to tell a gap in gates as metres: the track's centre line (or, without
        // one, the gates' own loop) over the number of gates.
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

        /// <summary>
        /// Any machine: the cars in race order - gates passed (replicated as <see cref="NetworkPlayer.ModeValue"/>), then
        /// how far along the road to the next gate each one is.
        /// </summary>
        protected List<NetworkPlayer> Standings(RaceTrackSet.Track t, IEnumerable<NetworkPlayer> racers)
        {
            var list = racers.Where(p => p).Select(p => (player: p, along: RaceProgress(t, p.ModeValue, p.transform.position))).ToList();
            list.Sort((a, b) => b.along.CompareTo(a.along));
            return list.Select(e => e.player).ToList();
        }

        /// <summary>
        /// How far into the race a car is: the gates passed, plus the share (0 .. 1) of the road to the next gate already
        /// driven - along the track's centre line, or without one by closeness to that gate.
        /// </summary>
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

        // ================= Bots (host) =================

        // The tracks run on the ground between rails; a probe for drops would brake for every bend over a slope.
        public override bool BotsMindTheEdge => false;

        /// <summary>Host, for bots: how many degrees the road turns over the bot's next couple of seconds (0 off a track).</summary>
        protected float BotTurnAhead(NetworkPlayer bot) => botTurn.GetValueOrDefault(bot);

        // No map of the arena for bots: the track's centre line is the route.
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

        // Along the centre line: aim a little ahead (further the faster), slow for the bends coming up.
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

            // No headway along the road for a while (hung up on a rail, spun into a wall): back to the last gate, like
            // a player pressing reset. Headway is the gates passed and the points driven since the last of them - not
            // the raw path index, which drops back to 0 wherever the path's first point happens to lie, mid-leg.
            int gateCount = track.gates.Length;
            int lastGate = track.gatePathIndex[(passed - 1 + gateCount) % gateCount];
            int leg = (track.gatePathIndex[passed % gateCount] - lastGate + n) % n;
            if (leg == 0) leg = n; // one gate: the leg is the whole lap
            int sinceGate = (cursor - lastGate + n) % n;
            // Further past the next gate than halfway round the rest of the lap: it is just short of the last gate
            // (counted through it a little before its path point).
            if (sinceGate > leg + (n - leg) / 2) sinceGate -= n;
            int headway = passed * n + sinceGate;
            if (!botHeadway.TryGetValue(bot, out var record) || headway > record.best) botHeadway[bot] = (headway, Time.time);
            else if (Time.time - record.since > BotStuckReset && !bot.TeleportPending)
            {
                OnRespawnRequested(bot);
                return BotGoal.None;
            }

            // Went past the next gate without it counting (shoved round it): back to the gate, as a player would.
            int beyond = sinceGate - leg;
            if (beyond > 3 && beyond < (n - leg) / 2)
                return BotGoal.DriveTo(track.gates[passed % gateCount].position, 10f);

            float speed = Mathf.Abs(bot.Car ? bot.Car.ForwardSpeed : 0f);
            int ahead = Mathf.Max(2, Mathf.CeilToInt(Mathf.Clamp(speed * 0.9f, 16f, 34f) / StepLength(cursor)));
            Vector3 target = path[(cursor + ahead) % n];

            // How much the road turns over the next couple of seconds.
            int span = Mathf.Max(3, Mathf.CeilToInt(Mathf.Max(speed * 2.5f, 40f) / StepLength(cursor)));
            Vector3 from = Flat(path[(cursor + 1) % n] - path[cursor]);
            Vector3 to = Flat(path[(cursor + span) % n] - path[(cursor + span - 1) % n]);
            float turn = Vector3.Angle(from, to);
            botTurn[bot] = turn;
            float wanted = Mathf.Lerp(32f, 10f, Mathf.InverseLerp(15f, 120f, turn)) * Mathf.Lerp(0.95f, 1.08f, Aggression(bot));
            // The boost (its tank waits after every use): started only with a long straight ahead, held until a real bend.
            int far = Mathf.Max(3, Mathf.CeilToInt(60f / StepLength(cursor)));
            float longTurn = Vector3.Angle(from, Flat(path[(cursor + far) % n] - path[(cursor + far - 1) % n]));
            bool boosting = botBoosting.Contains(bot);
            if (!boosting && longTurn < 20f && turn < 20f) botBoosting.Add(bot);
            else if (boosting && turn > 40f) botBoosting.Remove(bot);
            return Racecraft(bot, target, wanted, turn, botBoosting.Contains(bot));
        }

        // The bots on the boost now (see GetBotGoal): it is held through gentle bends, not tapped.
        readonly HashSet<NetworkPlayer> botBoosting = new();

        /// <summary>
        /// Racing the others, not just the road: a car a few lengths ahead on a straight is a tow - tuck in behind it
        /// (into its slipstream, <see cref="Cars.CarController.Draft"/>) and stay there while the tow builds; once close
        /// with the tow up, pull out to the side with more room and go past, boosting. In the bends, or with nobody
        /// ahead, the racing line, keeping clear of the others.
        /// </summary>
        BotGoal Racecraft(NetworkPlayer bot, Vector3 target, float wanted, float turn, bool boostOk)
        {
            var me = bot.Car;
            bool straight = turn < 25f;
            if (!me || !straight) return BotGoal.DriveTo(target, wanted, boost: false).AvoidingCars();

            // The nearest car ahead in about this lane.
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
            // Not a tow but a wreck: a car ahead crawling, spun round or far slower than this one gives no slipstream -
            // tucking in behind it would only ram it. Round it on the freer side, off the boost.
            Vector3 aheadVelocity = ahead.Velocity;
            float aheadSpeed = Vector3.Dot(aheadVelocity, Flat(bot.transform.forward).normalized);
            if (aheadSpeed < 14f || me.ForwardSpeed - aheadSpeed > 8f)
            {
                float clear = aheadLocal.x >= 0f ? -1f : 1f;
                return BotGoal.DriveTo(target + right * clear * 4.2f, wanted, boost: boostOk && me.ForwardSpeed > 12f).AvoidingCars();
            }
            if (aheadLocal.z > Mathf.Lerp(12f, 7f, Aggression(bot)) && me.Draft < 0.7f)
            {
                // Tuck in: onto its line (most of the way), flat out, saving the boost for the pass.
                Vector3 tucked = target + right * (aheadLocal.x * 0.75f);
                return BotGoal.DriveTo(tucked, wanted + 4f, boost: false);
            }
            // Close, the tow up: out to the side with more room (the one it is not leaning to) and past.
            float side = aheadLocal.x >= 0f ? -1f : 1f;
            Vector3 pass = target + right * side * 3.8f;
            return BotGoal.DriveTo(pass, wanted + 6f, boost: boostOk).AvoidingCars();
        }

        // The closest path point between the last gate passed and the next one (before the start: the grid's stretch).
        static int ClosestOnLeg(RaceTrackSet.Track t, int passed, Vector3 position)
        {
            var path = t.path;
            int n = path.Length, gateCount = t.gates.Length;
            int start = t.gatePathIndex[(passed - 1 + gateCount) % gateCount];
            int end = t.gatePathIndex[passed % gateCount];
            int length = (end - start + n) % n;
            int best = start;
            float bestDistance = float.MaxValue;
            for (int i = 0; i <= length; i++)
            {
                int k = (start + i) % n;
                float d = FlatDistance(path[k], position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = k;
                }
            }
            return best;
        }

        float StepLength(int i) => Mathf.Max(1f, Vector3.Distance(track.path[i], track.path[(i + 1) % track.path.Length]));

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        static float FlatDistance(Vector3 a, Vector3 b) => Flat(a - b).magnitude;

        // ================= Presentation (every machine) =================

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
            UpdateCues(racing && gm.State == GameState.Playing, local, shown);
            int next = racing && gates.Length > 0 && local.ModeValue < TotalGatesOf(shown) ? local.ModeValue % gates.Length : -1;
            if (next == highlighted && shown == highlightedTrack) return;
            highlighted = next;
            highlightedTrack = shown;

            block ??= new MaterialPropertyBlock();
            Paint(gateHighlights, shown == null ? next : -1);
            if (tracks)
                foreach (var t in tracks.Tracks)
                    Paint(t.banners, t == shown ? next : -1);
        }

        /// <summary>
        /// The local car's cues (see <see cref="HudCenter"/>): "SON TUR!" for a moment as it starts the last lap, and a
        /// warning once it has been driving against the road for a while (spun round, lost after a crash).
        /// </summary>
        void UpdateCues(bool playing, NetworkPlayer local, RaceTrackSet.Track shown)
        {
            if (!playing)
            {
                cueValue = -1;
                finalLapUntil = wrongWayFor = stillFor = 0f;
                return;
            }
            int gateCount = GatesOf(shown).Length;
            int value = local.ModeValue;
            if (gateCount > 0 && Laps > 1 && cueValue >= 0 && value > cueValue && value < TotalGatesOf(shown)
                && LapOf(value, gateCount) == Laps && LapOf(Mathf.Max(1, cueValue), gateCount) < Laps)
                finalLapUntil = Time.time + 2.5f;
            cueValue = value;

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

        void Paint(Renderer[] banners, int next)
        {
            for (int i = 0; i < banners.Length; i++)
            {
                if (!banners[i]) continue;
                block.SetColor(BaseColorId, i == next ? nextGateColor : otherGateColor);
                banners[i].SetPropertyBlock(block);
            }
        }
    }
}

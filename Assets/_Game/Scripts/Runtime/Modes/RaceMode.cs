using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Laps through checkpoint gates in order; the first to cross the start gate after the last lap wins.
    /// Each round is raced on one of the <see cref="RaceTrackSet"/>'s tracks (without a set, on the gates given here).
    /// Progress (gates passed) is replicated through <see cref="NetworkPlayer.ModeValue"/>, so every machine
    /// highlights its own next gate; clients tell the round's track by the gates nearest their car.
    /// Reset (Backspace) puts you back at the last gate you passed.
    /// </summary>
    public class RaceMode : GameMode
    {
        [Tooltip("Gates in driving order; the first one is the start / finish line. Used without a track set.")]
        [SerializeField] Transform[] checkpoints = Array.Empty<Transform>();
        [SerializeField] RaceTrackSet tracks;
        [SerializeField] float checkpointRadius = 9f;
        [SerializeField, Min(1)] int laps = 2;
        [Tooltip("Without a track set: fallen off below this height.")]
        [SerializeField] float fallHeight = -5f;
        [SerializeField] float spawnLift = 0.3f;
        [SerializeField] Renderer[] gateHighlights = Array.Empty<Renderer>();
        [SerializeField] Color nextGateColor = new(1f, 0.85f, 0.2f);
        [SerializeField] Color otherGateColor = new(0.35f, 0.35f, 0.4f);

        readonly Dictionary<NetworkPlayer, int> progress = new();
        // Bots: where along the track's centre line each one is, and since when it hasn't got further.
        readonly Dictionary<NetworkPlayer, int> pathCursor = new();
        readonly Dictionary<NetworkPlayer, (int best, float since)> botHeadway = new();
        const float BotStuckReset = 8f;
        RaceTrackSet.Track track;
        NetworkPlayer winner;
        MaterialPropertyBlock block;
        RaceTrackSet.Track highlightedTrack;
        int highlighted = -2;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public override string DisplayName => "YARIŞ";
        public override string Instructions => $"Kapılardan sırayla geç, {laps} tur at! Takılırsan Backspace.";
        public override bool IsRoundOver => winner || TimeRemaining <= 0f;

        /// <summary>Host: this round's track (null without a track set).</summary>
        public RaceTrackSet.Track Track => track;
        /// <summary>Host: this round's gates in driving order.</summary>
        public IReadOnlyList<Transform> Gates => GatesOf(track);
        public int Laps => laps;
        /// <summary>Gates to pass in total: every gate each lap, then the start gate once more to finish.</summary>
        public int TotalGates => TotalGatesOf(track);

        Transform[] GatesOf(RaceTrackSet.Track t) => t != null ? t.gates : checkpoints;
        int TotalGatesOf(RaceTrackSet.Track t) => laps * GatesOf(t).Length + 1;
        float FallHeight => track != null ? track.fallY : fallHeight;

        public override string Status
        {
            get
            {
                if (winner) return $"{winner.DisplayName} bitirdi!";
                var leader = progress.Where(p => p.Key).OrderByDescending(p => p.Value).FirstOrDefault();
                string lead = leader.Key ? $"Önde: {leader.Key.DisplayName} (tur {LapOf(leader.Value, Gates.Count)}/{laps})" : "";
                string where = track != null ? $"{track.name}   ·   " : "";
                return $"{where}{lead}   ·   {Seconds(TimeRemaining)} sn";
            }
        }

        int LapOf(int passed, int gateCount) => Mathf.Clamp((passed - 1) / Mathf.Max(1, gateCount) + 1, 1, laps);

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
            foreach (var p in players) progress[p] = 0;
            winner = null;
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var gates = GatesOf(track);
            foreach (var p in Players)
            {
                if (!p || winner) continue;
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
                p.SetModeValue(passed);
                if (passed >= TotalGates)
                {
                    winner = p;
                    if (GameManager.Instance) GameManager.Instance.Celebrate(gate.position);
                }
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
            player.Teleport(last.position + Vector3.up * 0.6f, Quaternion.LookRotation(direction.normalized, Vector3.up));
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            progress.Remove(player);
            pathCursor.Remove(player);
            botHeadway.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            if (winner) return new List<NetworkPlayer> { winner };
            // Time is up: whoever got furthest scores (ties share it, nobody scores if nobody moved).
            int best = progress.Count > 0 ? progress.Values.Max() : 0;
            return best == 0 ? new List<NetworkPlayer>() : progress.Where(p => p.Key && p.Value == best).Select(p => p.Key).ToList();
        }

        public override string DescribeForPlayer(NetworkPlayer player)
        {
            var gates = GatesOf(PresentedTrack(player));
            int passed = player.ModeValue;
            int total = laps * gates.Length + 1;
            if (passed >= total) return "Bitirdin!";
            int lap = LapOf(Mathf.Max(1, passed), gates.Length);
            int gate = passed % gates.Length + 1;
            string next = passed == 0 ? "Başlangıç kapısı" : passed == total - 1 ? "BİTİŞ" : $"Kapı {gate}/{gates.Length}";
            return $"Tur {lap}/{laps}   ·   Sıradaki: {next}   ·   Takılırsan Backspace";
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

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var gates = GatesOf(track);
            if (gates.Length == 0 || winner) return BotGoal.None;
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
                cursor = ClosestOnLegTo(passed, position);
            for (int i = 0; i < 12 && FlatDistance(path[(cursor + 1) % n], position) < FlatDistance(path[cursor], position); i++)
                cursor = (cursor + 1) % n;
            pathCursor[bot] = cursor;

            // No headway along the road for a while (hung up on a rail, spun into a wall): back to the last gate, like
            // a player pressing reset.
            int headway = passed * n + cursor;
            if (!botHeadway.TryGetValue(bot, out var record) || headway > record.best) botHeadway[bot] = (headway, Time.time);
            else if (Time.time - record.since > BotStuckReset && !bot.TeleportPending)
            {
                OnRespawnRequested(bot);
                return BotGoal.None;
            }

            // Went past the next gate without it counting (shoved round it): back to the gate, as a player would.
            int gateCount = track.gates.Length;
            int beyond = (cursor - track.gatePathIndex[passed % gateCount] + n) % n;
            if (beyond > 3 && beyond < n / 2)
                return BotGoal.DriveTo(track.gates[passed % gateCount].position, 10f);

            float speed = Mathf.Abs(bot.Car ? bot.Car.ForwardSpeed : 0f);
            int ahead = Mathf.Max(2, Mathf.CeilToInt(Mathf.Clamp(speed * 0.9f, 16f, 34f) / StepLength(cursor)));
            Vector3 target = path[(cursor + ahead) % n];

            // How much the road turns over the next couple of seconds.
            int span = Mathf.Max(3, Mathf.CeilToInt(Mathf.Max(speed * 2.5f, 40f) / StepLength(cursor)));
            Vector3 from = Flat(path[(cursor + 1) % n] - path[cursor]);
            Vector3 to = Flat(path[(cursor + span) % n] - path[(cursor + span - 1) % n]);
            float turn = Vector3.Angle(from, to);
            float wanted = Mathf.Lerp(32f, 10f, Mathf.InverseLerp(15f, 120f, turn));
            return BotGoal.DriveTo(target, wanted, boost: turn < 20f).AvoidingCars();
        }

        // The closest path point between the last gate passed and the next one (before the start: the grid's stretch).
        int ClosestOnLegTo(int passed, Vector3 position)
        {
            var path = track.path;
            int n = path.Length, gateCount = track.gates.Length;
            int start = track.gatePathIndex[(passed - 1 + gateCount) % gateCount];
            int end = track.gatePathIndex[passed % gateCount];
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

        void Update()
        {
            var gm = GameManager.Instance;
            var local = NetworkPlayer.Local;
            bool racing = gm && gm.IsSpawned && gm.Mode == this && gm.State != GameState.Lobby && local;
            var shown = racing ? PresentedTrack(local) : null;
            var gates = GatesOf(shown);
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

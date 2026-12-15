using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The room's circuit: whoever crosses the start line is on a lap, which counts once every gate is passed in turn and the line
    /// comes round again. A lap is timed where the car is driven and told to the host, which keeps the times (<see cref="NetworkPlayer.BestLap"/>):
    /// the host sees another player's car jump whenever the connection stalls, and a jump ends a lap.
    /// </summary>
    public class LapCircuit : MonoBehaviour
    {
        const float Jump = 25f;        // further than this between two looks: put somewhere else, not driven
        const float GivenUp = 180f;    // a lap this long (s) is somebody parked

        [SerializeField] RaceTrackSet.Track track = new();

        const float Fastest = 100f;    // m/s: nobody laps it quicker

        /// <summary>One car's way round: gates passed since it crossed the line, and when that was.</summary>
        public sealed class Run
        {
            public int Passed { get; private set; }
            public float LineAt { get; private set; }
            Vector3 last;

            public Run(Vector3 here) => last = here;

            /// <summary>The car is here now; true with its time when that finished a lap.</summary>
            public bool Step(RaceTrackSet.Track track, Vector3 here, bool driven, float now, float dt, out float lap)
            {
                lap = 0f;
                Vector3 before = last;
                last = here;
                if (!driven || (here - before).sqrMagnitude > Jump * Jump || Passed > 0 && now - LineAt > GivenUp)
                {
                    Passed = 0;
                    return false;
                }
                int gates = track.gates.Length;
                if (RaceTiming.CrossedLine(track, 0, before, here, out float share))
                {
                    float at = now - dt * (1f - share);
                    // gates left out (cut across the infield): no lap, a new one starts all the same
                    bool whole = Passed == gates;
                    lap = whole ? at - LineAt : 0f;
                    Passed = 1;
                    LineAt = at;
                    return whole;
                }
                if (Passed > 0 && Passed < gates && track.WentThroughGate(Passed, before, here)) Passed++;
                return false;
            }
        }

        readonly Dictionary<NetworkPlayer, Run> runs = new();
        readonly List<NetworkPlayer> ordered = new();
        bool open;

        public static LapCircuit Active { get; private set; }

        public RaceTrackSet.Track Track
        {
            get => track;
            set => track = value;
        }

        void OnEnable() => Active = this;

        void OnDisable()
        {
            if (Active == this) Active = null;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            bool now = gm && gm.IsSpawned && gm.State == GameState.Lobby && track.gates.Length > 2;
            if (now && !open) runs.Clear();
            open = now;
            if (!open) return;
            foreach (var p in NetworkPlayer.All)
                if (p && p.IsOwner) Follow(p);
        }

        void Follow(NetworkPlayer p)
        {
            Vector3 here = p.transform.position;
            if (!runs.TryGetValue(p, out var run)) runs[p] = new Run(here);
            else if (run.Step(track, here, p.IsInWorld, Time.time, Time.deltaTime, out float lap)) p.ReportLobbyLap(lap);
        }

        /// <summary>Host: a lap a player's machine says it did here can be one.</summary>
        public bool Believable(float seconds) =>
            open && float.IsFinite(seconds) && seconds <= GivenUp && seconds >= track.PathStep * track.path.Length / Fastest;

        /// <summary>Anybody has a lap to show on the board.</summary>
        public bool HasTimes
        {
            get
            {
                foreach (var p in NetworkPlayer.All)
                    if (p && p.BestLap > 0f) return true;
                return false;
            }
        }

        public void FillHudLaps(NetworkPlayer local, HudLaps into)
        {
            if (!open || !local) return;
            into.TakeLaps(local);
            if (runs.TryGetValue(local, out var run) && run.Passed > 0) into.Running = Time.time - run.LineAt;
            into.On = into.Running >= 0f || into.Best > 0f;
        }

        /// <summary>The room's board: best laps, the fastest first with its time, the others by how much slower; no lap yet: last, without a place.</summary>
        public void HudRanks(List<HudRankEntry> into)
        {
            ordered.Clear();
            ordered.AddRange(NetworkPlayer.All.Where(p => p).OrderBy(p => p.BestLap > 0f ? p.BestLap : float.MaxValue).ThenBy(p => p.Slot));
            for (int i = 0; i < ordered.Count; i++)
            {
                var p = ordered[i];
                var entry = HudRankEntry.For(p);
                if (p.BestLap > 0f)
                {
                    entry.Rank = i + 1;
                    entry.Kind = i == 0 ? HudValueKind.LapTime : HudValueKind.GapLap;
                    entry.Value = i == 0 ? p.BestLap : p.BestLap - ordered[0].BestLap;
                }
                into.Add(entry);
            }
        }
    }
}

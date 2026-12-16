using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The room's circuit: a lap counts once every gate is passed in turn and the line comes round again. Timed on the driver's machine (a stalled connection makes cars jump on the host), kept by the host in <see cref="NetworkPlayer.BestLap"/></summary>
    public class LapCircuit : MonoBehaviour
    {
        const float Jump = 25f;        // further than this between two looks: put somewhere else, not driven
        const float GivenUp = 180f;    // a lap this long (s) is somebody parked
        const float BoostCarried = 2f; // boost this long (s) before the line still carries its speed into the lap

        [SerializeField] RaceTrackSet.Track track = new();

        const float Fastest = 100f;    // m/s: nobody laps it quicker
        const float DeletedShownFor = 3f;

        /// <summary>Set by the track's side (TrackGen): true where a point is past the white line on kerb, grass, gravel or run-off; null: no limits known.</summary>
        public static System.Func<LapCircuit, Vector3, bool> Beyond;

        /// <summary>One car's way round: gates passed since it crossed the line, and when that was.</summary>
        public sealed class Run
        {
            public int Passed { get; private set; }
            public float LineAt { get; private set; }
            /// <summary>The lap under way went beyond the track's limits: it will not count.</summary>
            public bool Invalid { get; private set; }
            /// <summary>The last lap the line deleted, and when (s); 0 when none.</summary>
            public float Deleted { get; private set; }
            public float DeletedAt { get; private set; }
            /// <summary>When the car last burned boost (s).</summary>
            public float BoostedAt { get; set; } = float.NegativeInfinity;
            Vector3 last;

            /// <summary>Every wheel was past the white line: like F1, the lap under way is deleted.</summary>
            public void WentOff()
            {
                if (Passed > 0) Invalid = true;
            }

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
                    if (whole && Invalid)
                    {
                        Deleted = lap;
                        DeletedAt = now;
                        whole = false;
                        lap = 0f;
                    }
                    Passed = 1;
                    LineAt = at;
                    Invalid = false;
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
            if (!runs.TryGetValue(p, out var run))
            {
                runs[p] = new Run(here);
                return;
            }
            if (p.Car && p.Car.IsBoosting) run.BoostedAt = Time.time;
            if (run.Step(track, here, p.IsInWorld, Time.time, Time.deltaTime, out float lap)) p.ReportLobbyLap(lap);
            // a lap on boost is not timed: deleted like one off the track
            if (run.Passed > 0 && !run.Invalid && (run.BoostedAt > run.LineAt - BoostCarried || OffTrack(p.Car))) run.WentOff();
        }

        // F1: the white lines are the track, kerbs are not; a car is off when no part of it is on the track
        bool OffTrack(Cars.CarController car)
        {
            if (Beyond == null || !car) return false;
            bool touching = false;
            foreach (var wheel in car.Wheels)
            {
                if (!wheel.anchor) return false;
                if (!Beyond(this, wheel.anchor.position)) return false;
                touching |= wheel.grounded;
            }
            return touching; // jumped across: judged where it lands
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
            if (runs.TryGetValue(local, out var run))
            {
                if (run.Passed > 0)
                {
                    into.Running = Time.time - run.LineAt;
                    into.RunningInvalid = run.Invalid;
                }
                if (run.Deleted > 0f && Time.time - run.DeletedAt < DeletedShownFor) into.Deleted = run.Deleted;
            }
            into.On = into.Running >= 0f || into.Best > 0f || into.Deleted > 0f;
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

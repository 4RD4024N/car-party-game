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
    /// comes round again. Every machine follows the cars for its own running clock; the times are the host's (<see cref="NetworkPlayer.BestLap"/>).
    /// </summary>
    public class LapCircuit : MonoBehaviour
    {
        const float Jump = 25f;        // further than this between two looks: put somewhere else, not driven
        const float GivenUp = 180f;    // a lap this long (s) is somebody parked

        [SerializeField] RaceTrackSet.Track track = new();

        sealed class Run
        {
            public int passed;
            public Vector3 last;
            public float lineAt;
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
                if (p) Follow(p, gm.IsServer);
        }

        void Follow(NetworkPlayer p, bool server)
        {
            Vector3 here = p.transform.position;
            if (!runs.TryGetValue(p, out var run))
            {
                runs[p] = new Run { last = here };
                return;
            }
            Vector3 before = run.last;
            run.last = here;
            if (!p.IsInWorld || (here - before).sqrMagnitude > Jump * Jump || run.passed > 0 && Time.time - run.lineAt > GivenUp)
            {
                run.passed = 0;
                return;
            }

            int gates = track.gates.Length;
            if (RaceTiming.CrossedLine(track, 0, before, here, out float share))
            {
                float at = Time.time - Time.deltaTime * (1f - share);
                // gates left out (cut across the infield): no lap, a new one starts all the same
                if (run.passed == gates && server) p.SetLap(at - run.lineAt);
                run.passed = 1;
                run.lineAt = at;
            }
            else if (run.passed > 0 && run.passed < gates && track.WentThroughGate(run.passed, before, here)) run.passed++;
        }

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
            if (runs.TryGetValue(local, out var run) && run.passed > 0) into.Running = Time.time - run.lineAt;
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

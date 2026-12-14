using CarParty.Localization;
using CarParty.Modes;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>
    /// Under the personal plate: the running lap, the last and the best one, and in a race the cars just ahead and behind in seconds.
    /// A lap just done stands in the running clock's place for a moment, green when it is the best.
    /// </summary>
    public sealed class HudLapTimes : VisualElement
    {
        const float LapShownFor = 3f;

        readonly HudLaps data = new();
        readonly Label running, last, best;
        readonly Label ahead, behind;
        readonly VisualElement times, gaps;
        NetworkPlayer seenPlayer;
        float seenLast = -1f, shownUntil;

        public HudLapTimes()
        {
            AddToClassList("lap-times");
            pickingMode = PickingMode.Ignore;
            running = NewLabel("hud-text", "lap-running");
            times = Make(new VisualElement(), "lap-row");
            last = NewLabel("lap-small");
            best = NewLabel("lap-small", "lap-best");
            times.Add(last);
            times.Add(best);
            gaps = Make(new VisualElement(), "lap-row");
            ahead = NewLabel("lap-small", "lap-gap", "lap-gap--ahead");
            behind = NewLabel("lap-small", "lap-gap", "lap-gap--behind");
            gaps.Add(ahead);
            gaps.Add(behind);
            Add(running);
            Add(times);
            Add(gaps);
            Show(this, false);
        }

        /// <summary>From the round's mode, or in the room from its circuit; neither: hidden.</summary>
        public void Refresh(GameMode mode, LapCircuit circuit, NetworkPlayer local)
        {
            data.Clear();
            if (local && mode) mode.FillHudLaps(local, data);
            else if (local && circuit) circuit.FillHudLaps(local, data);

            // a lap just in; the first look at a player only takes note
            if (data.On)
            {
                if (seenPlayer == local && data.Last > 0f && !Mathf.Approximately(data.Last, seenLast)) shownUntil = Time.unscaledTime + LapShownFor;
                seenPlayer = local;
                seenLast = data.Last;
            }
            else shownUntil = 0f;

            bool done = data.Last > 0f && Time.unscaledTime < shownUntil;
            bool clock = done || data.Running >= 0f;
            bool any = data.On && (clock || data.Last > 0f || data.Ahead || data.Behind);
            Show(this, any);
            if (!any) return;

            Show(running, clock);
            if (clock) Set(running, done ? Loc.LapTime(data.Last) : Loc.LapTime(data.Running, 1));
            running.EnableInClassList("lap-running--done", done);
            running.EnableInClassList("lap-running--best", done && data.Last <= data.Best);

            Show(times, data.Last > 0f);
            if (data.Last > 0f)
            {
                Set(last, Loc.T("hud.lap.last", ("a", Loc.LapTime(data.Last))));
                Set(best, Loc.T("hud.lap.best", ("a", Loc.LapTime(data.Best))));
            }

            Show(gaps, data.Ahead || data.Behind);
            Gap(ahead, "▲ ", data.Ahead, data.AheadGap);
            Gap(behind, "▼ ", data.Behind, data.BehindGap);
        }

        // the seconds first: a long name is cut off at the end
        static void Gap(Label label, string arrow, NetworkPlayer other, float seconds)
        {
            Show(label, other);
            if (other) Set(label, $"{arrow}{Loc.Number(seconds, 1)}  {other.DisplayName}");
        }
    }
}

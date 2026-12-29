using CarParty.Audio;
using CarParty.Localization;
using CarParty.Modes;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI.Hud
{
    /// <summary>Under the personal plate: running, last and best lap, and in a race the gaps to the cars ahead and behind.</summary>
    public sealed class HudLapTimes : VisualElement
    {
        const float LapShownFor = 3f, SignShownFor = 3.5f;

        /// <summary>The purple sign under the clock: a lap that beat something.</summary>
        public VisualElement Sign { get; }

        /// <summary>The lap time alone; the last and best ones only for the seconds after the line. The gaps are in the tower.</summary>
        public bool Plain;

        readonly HudLaps data = new();
        readonly Label running, last, best;
        readonly Label ahead, behind;
        readonly VisualElement times, gaps;
        NetworkPlayer seenPlayer;
        float seenLast = -1f, seenBest = -1f, shownUntil, signUntil;
        LapRecord record;
        readonly Label signText, signTime, signGain;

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
            Sign = Make(new VisualElement(), "lap-sign");
            Sign.pickingMode = PickingMode.Ignore;
            Sign.Add(Make(new VisualElement(), "lap-sign-icon", HudSlots.IconClass(HudIcon.Clock)));
            signText = NewLabel("lap-sign-text");
            signTime = NewLabel("lap-sign-time");
            signGain = NewLabel("lap-sign-gain");
            Sign.Add(signText);
            Sign.Add(signTime);
            Sign.Add(signGain);
            Show(Sign, false);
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

            if (data.On)
            {
                if (seenPlayer == local && data.Last > 0f && !Mathf.Approximately(data.Last, seenLast))
                {
                    shownUntil = UiClock.Now + LapShownFor;
                    record = LapRecords.Of(data.Last, seenBest, data.Others, data.Track, out float gain);
                    if (record != LapRecord.None)
                    {
                        ShowRecord(record, data.Last, gain);
                        SoundBank.Play2D(SoundBank.Ding, 0.6f);
                        if (record == LapRecord.Track) SoundBank.Play2D(SoundBank.Fanfare, 0.3f);
                    }
                }
                seenPlayer = local;
                seenLast = data.Last;
                seenBest = data.Best;
            }
            else shownUntil = signUntil = 0f;
            bool sign = UiClock.Now < signUntil;
            Show(Sign, sign);
            // in with a jump, then still
            if (sign) Sign.EnableInClassList("lap-sign--in", signUntil - UiClock.Now < SignShownFor - 0.05f);

            bool deleted = data.Deleted > 0f;
            bool done = !deleted && data.Last > 0f && UiClock.Now < shownUntil;
            bool clock = deleted || done || data.Running >= 0f;
            bool any = data.On && (clock || !Plain && (data.Last > 0f || data.Ahead || data.Behind));
            Show(this, any);
            if (!any) return;

            Show(running, clock);
            if (clock) Set(running, deleted ? Loc.LapTime(data.Deleted) : done ? Loc.LapTime(data.Last) : Loc.LapTime(data.Running, 1));
            // off the track: the lap's time goes red, and stays so at the line where it is deleted
            running.EnableInClassList("lap-running--invalid", deleted || !done && data.RunningInvalid);
            running.EnableInClassList("lap-running--done", done);
            running.EnableInClassList("lap-running--best", done && record != LapRecord.None);

            Show(times, data.Last > 0f && (!Plain || done));
            if (data.Last > 0f)
            {
                Set(last, Loc.T("hud.lap.last", ("a", Loc.LapTime(data.Last))));
                Set(best, Loc.T("hud.lap.best", ("a", Loc.LapTime(data.Best))));
            }

            Show(gaps, !Plain && (data.Ahead || data.Behind));
            Gap(ahead, "▲ ", data.Ahead, data.AheadGap);
            Gap(behind, "▼ ", data.Behind, data.BehindGap);
        }

        /// <summary>The sign comes up for a moment; the gallery holds it.</summary>
        public void ShowRecord(LapRecord kind, float lap, float gain)
        {
            record = kind;
            signUntil = UiClock.Now + SignShownFor;
            Sign.RemoveFromClassList("lap-sign--in");
            Set(signText, Loc.T(kind switch { LapRecord.Track => "hud.lap.record.track", LapRecord.Race => "hud.lap.record.race", _ => "hud.lap.record.own" }));
            Set(signTime, Loc.LapTime(lap));
            Show(signGain, gain >= 0.005f);
            if (gain >= 0.005f) Set(signGain, "−" + Loc.Number(gain, 2));
        }

        /// <summary>The gallery's: the sign stays as it is now.</summary>
        public void HoldRecord() => signUntil = shownUntil = Mathf.Max(signUntil, UiClock.Now + 1f);

        static void Gap(Label label, string arrow, NetworkPlayer other, float seconds)
        {
            Show(label, other);
            if (other) Set(label, $"{arrow}{Loc.Number(seconds, 1)}  {other.DisplayName}");
        }
    }
}

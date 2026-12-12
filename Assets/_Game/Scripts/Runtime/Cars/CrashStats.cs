using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Online car-on-car crashes as this machine saw them, for the network overlay (F3; F7 clears): which side saw a crash
    /// first, how late a crash seen only by the other side arrived, and how far the other car's shown place was off after
    /// a crash until its states caught up.
    /// </summary>
    public static class CrashStats
    {
        /// <summary>This machine's car met another player's car here (its machine is told by report).</summary>
        public static int SeenHere;
        /// <summary>The other machine's report came first, then the cars met here too (ghosted through).</summary>
        public static int SeenThereFirst;
        /// <summary>Reports of a crash already felt here: dropped, or only the harder part added.</summary>
        public static int ReportDropped, ReportToppedUp;
        /// <summary>Reports of a crash this machine never saw: felt only when the report came.</summary>
        public static int ReportOnly;
        /// <summary>Reports (crashes, pushes) not felt because a gap showed between the cars here (ContactGap); pushes felt.</summary>
        public static int ReportAcrossGap, PushAcrossGap, PushFelt;
        /// <summary>Times another player's car became a real body here around a touch (CarController.Loose).</summary>
        public static int Loosened;
        static float reportOnlyLate;
        /// <summary>Seconds from meeting here to the other side's report of the same crash.</summary>
        static float bothGap;
        static int bothCount;

        /// <summary>Another car's shown place jumped (any time / within a crash's watch).</summary>
        public static int Snaps, SnapsAfterCrash;
        static float peakError;
        static int peakCount;

        /// <summary>
        /// Where other moving cars were shown against where their owners really had them: each state from an owner is checked
        /// against this machine's extrapolation made for that moment (ProxyLead), in metres along the ground.
        /// </summary>
        static float leadError, leadErrorMax;
        static int leadCount;
        public static int LeadCount => leadCount;
        public static float LeadErrorCm => leadCount > 0 ? leadError / leadCount * 100f : 0f;
        public static float LeadErrorMaxCm => leadErrorMax * 100f;

        public static void AddLeadError(float metres)
        {
            if (!float.IsFinite(metres)) return;
            leadError += metres;
            leadErrorMax = Mathf.Max(leadErrorMax, metres);
            leadCount++;
        }

        public static float ReportOnlyLateMs => ReportOnly > 0 ? reportOnlyLate / ReportOnly * 1000f : 0f;
        public static float BothGapMs => bothCount > 0 ? bothGap / bothCount * 1000f : 0f;
        public static float PeakErrorMetres => peakCount > 0 ? peakError / peakCount : 0f;
        public static int PeakCount => peakCount;

        public static void AddReportOnly(float lateSeconds)
        {
            ReportOnly++;
            reportOnlyLate += Mathf.Max(0f, lateSeconds);
        }

        public static void AddBoth(bool toppedUp, float gapSeconds)
        {
            if (toppedUp) ReportToppedUp++;
            else ReportDropped++;
            bothGap += Mathf.Max(0f, gapSeconds);
            bothCount++;
        }

        public static void AddPeakError(float metres)
        {
            peakError += metres;
            peakCount++;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            SeenHere = SeenThereFirst = ReportDropped = ReportToppedUp = ReportOnly = ReportAcrossGap = PushAcrossGap = PushFelt = Loosened = Snaps = SnapsAfterCrash = 0;
            reportOnlyLate = bothGap = peakError = leadError = leadErrorMax = 0f;
            bothCount = peakCount = leadCount = 0;
        }
    }
}

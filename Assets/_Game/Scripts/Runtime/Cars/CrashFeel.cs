using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// How hard a crash throws a car about, from its closing speed: nothing changes for the nudges of close racing, a hard
    /// hit lifts and tips the body more, bounces off walls and, for a moment, leaves the car to its tyres (the steering help
    /// would take the crash's spin for a mistake and stop it at once).
    /// </summary>
    public static class CrashFeel
    {
        // m/s closing: racing contact up to the first, as hard as it gets from the second
        const float SoftClosing = 4f, HardClosing = 14f;
        /// <summary>Share of the steering help left right after the hardest crash.</summary>
        public static float LeastAssist = 0.2f;
        const float StaggerHold = 0.15f;                  // s before the help starts coming back
        const float ShortRegain = 0.2f;                   // s for it to come back after a soft one
        /// <summary>Seconds for it to come back after the hardest crash.</summary>
        public static float LongRegain = 0.6f;
        // m/s upward a crash may add; rad/s of new pitch or roll it may leave
        const float SoftLift = 0.4f;
        public static float HardLift = 1f;
        const float SoftTip = 1f, HardTip = 1.8f;
        // off a wall: from this closing speed, this share of it, never more than that (m/s)
        const float WallFrom = 5f, WallMost = 3.5f;
        public static float WallShare = 0.2f;
        /// <summary>How lively two cars part, against the set curve (CarController.CrashRestitution). The same on every machine.</summary>
        public static float Bounce = 1f;

        // the drive lab (Dev.DriveLab) turns these while driving
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTrials()
        {
            LeastAssist = 0.2f;
            LongRegain = 0.6f;
            HardLift = 1f;
            WallShare = 0.2f;
            Bounce = 1f;
        }

        /// <summary>0 (racing contact) .. 1 (as hard as it gets).</summary>
        public static float Hardness(float closingSpeed) =>
            float.IsFinite(closingSpeed) ? Mathf.InverseLerp(SoftClosing, HardClosing, closingSpeed) : 0f;

        /// <summary>Share (<see cref="LeastAssist"/>..1) of the steering help <paramref name="since"/> seconds after a crash.</summary>
        public static float Assist(float hardness, float since)
        {
            if (hardness <= 0f) return 1f;
            float back = Mathf.SmoothStep(0f, 1f, (since - StaggerHold) / Mathf.Lerp(ShortRegain, LongRegain, hardness));
            return Mathf.Lerp(Mathf.Lerp(1f, LeastAssist, hardness), 1f, back);
        }

        public static float MaxLift(float hardness) => Mathf.Lerp(SoftLift, HardLift, hardness);
        public static float MaxTip(float hardness) => Mathf.Lerp(SoftTip, HardTip, hardness);

        /// <summary>Speed (m/s) a car leaves a fixed wall with, hit at <paramref name="closingSpeed"/> straight in.</summary>
        public static float WallRebound(float closingSpeed) =>
            closingSpeed < WallFrom ? 0f : Mathf.Min((closingSpeed - WallFrom * 0.5f) * WallShare, WallMost);
    }
}

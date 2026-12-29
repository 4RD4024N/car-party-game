using CarParty.Players;

namespace CarParty.Modes.Hud
{
    /// <summary>The local player's lap times and the cars just ahead and behind, in seconds; below 0: not there.</summary>
    public sealed class HudLaps
    {
        /// <summary>False: no lap clock here at all.</summary>
        public bool On;
        public float Running;
        /// <summary>The lap under way went off the track and will not count.</summary>
        public bool RunningInvalid;
        /// <summary>A lap the line just deleted for going off the track (s); -1 when none.</summary>
        public float Deleted;
        public float Last;
        public float Best;
        /// <summary>The fastest lap of anybody else in this race.</summary>
        public float Others;
        /// <summary>The player's best ever on this track, as it was before this race.</summary>
        public float Track;
        public NetworkPlayer Ahead, Behind;
        public float AheadGap, BehindGap;

        public HudLaps() => Clear();

        public void Clear()
        {
            On = false;
            Running = Last = Best = Others = Track = Deleted = AheadGap = BehindGap = -1f;
            RunningInvalid = false;
            Ahead = Behind = null;
        }

        /// <summary>The player's own lap times, as the host measured them.</summary>
        public void TakeLaps(NetworkPlayer player)
        {
            Last = player.LastLap > 0f ? player.LastLap : -1f;
            Best = player.BestLap > 0f ? player.BestLap : -1f;
            foreach (var p in NetworkPlayer.All)
                if (p && p != player && p.BestLap > 0f && (Others <= 0f || p.BestLap < Others)) Others = p.BestLap;
        }
    }
}

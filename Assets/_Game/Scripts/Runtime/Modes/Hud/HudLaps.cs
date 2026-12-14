using CarParty.Players;

namespace CarParty.Modes.Hud
{
    /// <summary>The local player's lap times and the cars just ahead and behind, in seconds; below 0: not there.</summary>
    public sealed class HudLaps
    {
        /// <summary>False: no lap clock here at all.</summary>
        public bool On;
        public float Running;
        public float Last;
        public float Best;
        public NetworkPlayer Ahead, Behind;
        public float AheadGap, BehindGap;

        public HudLaps() => Clear();

        public void Clear()
        {
            On = false;
            Running = Last = Best = AheadGap = BehindGap = -1f;
            Ahead = Behind = null;
        }

        /// <summary>The player's own lap times, as the host measured them.</summary>
        public void TakeLaps(NetworkPlayer player)
        {
            Last = player.LastLap > 0f ? player.LastLap : -1f;
            Best = player.BestLap > 0f ? player.BestLap : -1f;
        }
    }
}

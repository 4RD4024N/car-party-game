namespace CarParty.Modes.Hud
{
    /// <summary>What a lap just done has beaten, the greatest first.</summary>
    public enum LapRecord
    {
        None,
        /// <summary>The player's own best lap of this race.</summary>
        Own,
        /// <summary>Everybody's laps in this race.</summary>
        Race,
        /// <summary>The best lap the player ever had on this track.</summary>
        Track,
    }

    public static class LapRecords
    {
        /// <summary>Seconds; 0 or less: there is none. A first lap beats nothing of its own, so alone it is no record.</summary>
        public static LapRecord Of(float lap, float ownBefore, float othersBest, float trackBest, out float gain)
        {
            gain = 0f;
            if (lap <= 0f || ownBefore > 0f && lap >= ownBefore) return LapRecord.None;
            bool track = trackBest > 0f && lap < trackBest;
            if (track) gain = (ownBefore > 0f && ownBefore < trackBest ? ownBefore : trackBest) - lap;
            else if (ownBefore > 0f) gain = ownBefore - lap;
            return track ? LapRecord.Track
                : othersBest > 0f && lap < othersBest ? LapRecord.Race
                : ownBefore > 0f ? LapRecord.Own : LapRecord.None;
        }
    }
}

using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Whether a mode has to go over the replicated cells again: only once they changed, not every frame.</summary>
    struct CellWatch
    {
        // a list that arrives whole (a late join, a long gap) raises no change event: looked over this often anyway
        const float Recheck = 0.25f;

        object seenPicture;
        int seenVersion;
        bool seenLive, started;
        float nextLook;

        /// <summary><paramref name="live"/>: the cells are this mode's now. <paramref name="picture"/>: what they are drawn on; a new one is drawn afresh.</summary>
        public bool Due(PartyModeNet net, bool live, object picture = null)
        {
            int version = net ? net.CellsVersion : 0;
            float now = Time.unscaledTime;
            if (started && version == seenVersion && live == seenLive && ReferenceEquals(picture, seenPicture) && now < nextLook) return false;
            (started, seenVersion, seenLive, seenPicture, nextLook) = (true, version, live, picture, now + Recheck);
            return true;
        }
    }
}

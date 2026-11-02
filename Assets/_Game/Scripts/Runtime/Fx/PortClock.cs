using Unity.Netcode;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// The drift port's clock for its scenery (cranes, trucks, forklifts, gulls, the day going by): the server's time
    /// in a session, so every machine shows the harbour doing the same thing at the same moment; this machine's own
    /// time when there is no session (the menus, a test).
    /// </summary>
    public static class PortClock
    {
        // Kept to within a day: a float's seconds stay fine-grained (to a few milliseconds) that far.
        const double Wrap = 86400.0;

        public static float Now
        {
            get
            {
                var network = NetworkManager.Singleton;
                return network && network.IsListening ? (float)(network.ServerTime.Time % Wrap) : Time.time;
            }
        }
    }
}

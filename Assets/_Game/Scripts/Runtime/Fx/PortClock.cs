using Unity.Netcode;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Clock for the port scenery: server time in a session so everyone sees the same, local time otherwise.</summary>
    public static class PortClock
    {
        // keeps float seconds fine-grained to a few ms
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

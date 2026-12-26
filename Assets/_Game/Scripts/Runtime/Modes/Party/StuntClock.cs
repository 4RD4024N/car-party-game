using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The clock a stunt track's moving obstacles go by: the server's, so they stand alike on every machine.</summary>
    public static class StuntClock
    {
        public static double Now
        {
            get
            {
                var network = NetworkManager.Singleton;
                return network && network.IsListening ? network.ServerTime.FixedTime : Time.timeAsDouble;
            }
        }
    }
}

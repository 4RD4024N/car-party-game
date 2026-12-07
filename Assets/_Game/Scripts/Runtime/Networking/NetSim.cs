using System;
using System.Runtime.InteropServices;
using Steamworks;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// Dev network simulator over Steam's own fake lag and loss. Acts on this machine only: half the lag on what it sends,
    /// half on what it receives, so every link of this machine gets <see cref="LagMs"/> more round trip. Loss is dropped
    /// both ways. Builds take <c>-netlag 150 -netloss 2</c>.
    /// </summary>
    public static class NetSim
    {
        public static int LagMs { get; private set; }
        public static float LossPercent { get; private set; }
        public static bool Active => LagMs > 0 || LossPercent > 0f;

        static bool appliedOnce;

        /// <summary>Reads <c>-netlag</c>/<c>-netloss</c> once Steam is up.</summary>
        public static void ApplyCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            int lag = 0;
            float loss = 0f;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-netlag") int.TryParse(args[i + 1], out lag);
                if (args[i] == "-netloss") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out loss);
            }
            if (lag > 0 || loss > 0f) Set(lag, loss);
        }

        /// <returns>false while Steam is not up (nothing to simulate on).</returns>
        public static bool Set(int lagMs, float lossPercent)
        {
            if (!SteamBootstrap.IsReady) return false;
            LagMs = Mathf.Clamp(lagMs, 0, 1000);
            LossPercent = Mathf.Clamp(lossPercent, 0f, 50f);
            int send = LagMs / 2, recv = LagMs - send;

            // global: connections made from now on
            Apply(ESteamNetworkingConfigScope.k_ESteamNetworkingConfig_Global, IntPtr.Zero, send, recv);
            // and the ones already open
            var transport = NetworkManager.Singleton ? NetworkManager.Singleton.NetworkConfig?.NetworkTransport as SteamNetworkingTransport : null;
            if (transport != null)
                foreach (var connection in transport.Connections)
                    Apply(ESteamNetworkingConfigScope.k_ESteamNetworkingConfig_Connection,
                        (IntPtr)(long)connection.m_HSteamNetConnection, send, recv);

            if (Active || appliedOnce) Debug.Log($"[NetSim] +{LagMs} ms RTT, {LossPercent:0.#}% loss each way");
            appliedOnce = true;
            return true;
        }

        static void Apply(ESteamNetworkingConfigScope scope, IntPtr target, int sendMs, int recvMs)
        {
            SetInt(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_FakePacketLag_Send, scope, target, sendMs);
            SetInt(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_FakePacketLag_Recv, scope, target, recvMs);
            SetFloat(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_FakePacketLoss_Send, scope, target, LossPercent);
            SetFloat(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_FakePacketLoss_Recv, scope, target, LossPercent);
        }

        static void SetInt(ESteamNetworkingConfigValue key, ESteamNetworkingConfigScope scope, IntPtr target, int value)
        {
            IntPtr arg = Marshal.AllocHGlobal(sizeof(int));
            try
            {
                Marshal.WriteInt32(arg, value);
                if (!SteamNetworkingUtils.SetConfigValue(key, scope, target, ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32, arg))
                    Debug.LogWarning($"[NetSim] Steam refused {key} = {value} ({scope})");
            }
            finally { Marshal.FreeHGlobal(arg); }
        }

        static void SetFloat(ESteamNetworkingConfigValue key, ESteamNetworkingConfigScope scope, IntPtr target, float value)
        {
            IntPtr arg = Marshal.AllocHGlobal(sizeof(float));
            try
            {
                Marshal.WriteInt32(arg, BitConverter.SingleToInt32Bits(value));
                if (!SteamNetworkingUtils.SetConfigValue(key, scope, target, ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Float, arg))
                    Debug.LogWarning($"[NetSim] Steam refused {key} = {value} ({scope})");
            }
            finally { Marshal.FreeHGlobal(arg); }
        }
    }
}

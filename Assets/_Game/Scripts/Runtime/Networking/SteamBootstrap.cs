using Steamworks;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>Initialises the Steam API once per run and pumps its callbacks. Uses Spacewar (480), Valve's shared test app, until the game has its own App ID.</summary>
    [DefaultExecutionOrder(-1000)]
    public class SteamBootstrap : MonoBehaviour
    {
        public const uint AppId = 480;

        public static bool IsReady { get; private set; }
        public static string InitError { get; private set; }

        public static CSteamID LocalSteamId => IsReady ? SteamUser.GetSteamID() : CSteamID.Nil;
        public static string LocalName => IsReady ? SteamFriends.GetPersonaName() : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsReady = false;
            InitError = null;
        }

        void Awake()
        {
            if (IsReady) return;
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-nosteam") >= 0)
            {
                // diagnostics only: players read "steam.error.unavailable"
                InitError = "disabled by -nosteam";
                return;
            }

#if !UNITY_EDITOR
            // relaunch through Steam when started from the exe (no-op while steam_appid.txt exists)
            if (SteamAPI.RestartAppIfNecessary(new AppId_t(AppId)))
            {
                Application.Quit();
                return;
            }
#endif
            var result = SteamAPI.InitEx(out string error);
            IsReady = result == ESteamAPIInitResult.k_ESteamAPIInitResult_OK;
            if (IsReady)
            {
                SteamNetworkingUtils.InitRelayNetworkAccess();
                EnableDirectP2P();
                Debug.Log($"[Steam] Ready as {LocalName} ({LocalSteamId})");
            }
            else
            {
                InitError = string.IsNullOrEmpty(error) ? result.ToString() : error;
                Debug.LogWarning($"[Steam] Init failed: {InitError}. Steam rooms disabled; local test mode still works.");
            }
        }

        // Steam's default leaves NAT piercing to the user's "friends only" setting, so most links went through a Valve
        // relay (Frankfurt from Turkey, ~150 ms). Try direct routes with everyone; the relay stays as the fallback.
        // Peers on a direct route learn each other's IP address.
        static void EnableDirectP2P()
        {
            int mode = Constants.k_nSteamNetworkingConfig_P2P_Transport_ICE_Enable_Private
                     | Constants.k_nSteamNetworkingConfig_P2P_Transport_ICE_Enable_Public;
            if (!SetGlobal(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_P2P_Transport_ICE_Enable, mode))
                Debug.LogWarning("[Steam] Could not enable direct P2P (ICE); links stay on the relay");
            if (Debug.isDebugBuild) LogRendezvous();
        }

        // editor and dev builds: Steam's own account of how each P2P link picks its route (ICE candidates, why not direct)
        static FSteamNetworkingSocketsDebugOutput steamLog;

        static void LogRendezvous()
        {
            steamLog ??= (type, message) => Debug.Log("[SteamNet] " + message);
            SteamNetworkingUtils.SetDebugOutputFunction(ESteamNetworkingSocketsDebugOutputType.k_ESteamNetworkingSocketsDebugOutputType_Verbose, steamLog);
            SetGlobal(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_LogLevel_P2PRendezvous,
                (int)ESteamNetworkingSocketsDebugOutputType.k_ESteamNetworkingSocketsDebugOutputType_Verbose);
        }

        static bool SetGlobal(ESteamNetworkingConfigValue key, int value)
        {
            var arg = System.Runtime.InteropServices.Marshal.AllocHGlobal(sizeof(int));
            try
            {
                System.Runtime.InteropServices.Marshal.WriteInt32(arg, value);
                return SteamNetworkingUtils.SetConfigValue(key, ESteamNetworkingConfigScope.k_ESteamNetworkingConfig_Global,
                    System.IntPtr.Zero, ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32, arg);
            }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(arg); }
        }

        void Update()
        {
            if (IsReady) SteamAPI.RunCallbacks();
        }

        void OnApplicationQuit()
        {
            if (!IsReady) return;
            // the callback dies with this domain; Steam must not call it after a script reload
            if (steamLog != null)
                SteamNetworkingUtils.SetDebugOutputFunction(ESteamNetworkingSocketsDebugOutputType.k_ESteamNetworkingSocketsDebugOutputType_None, null);
            SteamAPI.Shutdown();
            IsReady = false;
        }
    }
}

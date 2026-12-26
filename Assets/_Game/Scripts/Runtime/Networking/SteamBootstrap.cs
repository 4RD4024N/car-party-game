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
            AddStunServers();
            if (Debug.isDebugBuild) LogRendezvous();
        }

        // Steam knows one STUN server; when it gives no answer this PC never learns its outside address and the link stays on
        // the relay ("Failed to determine our public address via STUN"). Public ones go in front, Steam's own stays last.
        static readonly (string host, int port)[] stunServers = { ("stun.cloudflare.com", 3478), ("stun.l.google.com", 19302) };
        const float SteamStunWait = 10f;

        static async void AddStunServers()
        {
            try
            {
                // names looked up here: Steam would do it while connecting, holding its lock
                var lookups = System.Array.ConvertAll(stunServers, server => LookUp(server.host, server.port));
                var found = new System.Collections.Generic.List<string>();
                foreach (string address in await System.Threading.Tasks.Task.WhenAll(lookups))
                    if (address != null) found.Add(address);
                if (found.Count == 0) return;

                // Steam's own arrives with its network config, a moment after start
                string own = null;
                for (float until = Time.realtimeSinceStartup + SteamStunWait; IsReady && Time.realtimeSinceStartup < until;)
                {
                    own = GetGlobalString(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_P2P_STUN_ServerList);
                    if (!string.IsNullOrEmpty(own)) break;
                    await System.Threading.Tasks.Task.Delay(250);
                }
                if (!IsReady) return;
                if (!string.IsNullOrEmpty(own))
                    foreach (string server in own.Split(','))
                        if (!found.Contains(server)) found.Add(server);

                string list = string.Join(",", found);
                if (SetGlobal(ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_P2P_STUN_ServerList, list))
                    Debug.Log("[Steam] STUN servers: " + list);
                else Debug.LogWarning("[Steam] Could not add STUN servers; Steam's own is used");
            }
            catch (System.Exception e) { Debug.LogWarning("[Steam] STUN servers not added: " + e.Message); }
        }

        static async System.Threading.Tasks.Task<string> LookUp(string host, int port)
        {
            try
            {
                foreach (var address in await System.Net.Dns.GetHostAddressesAsync(host))
                    if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) return $"{address}:{port}";
            }
            catch (System.Net.Sockets.SocketException) { }
            return null;
        }

        // editor and dev builds: Steam's own account of how each P2P link picks its route (ICE candidates, why not direct)
        static FSteamNetworkingSocketsDebugOutput steamLog;

        static void LogRendezvous()
        {
            steamLog ??= (type, message) =>
            {
                // relay statistics of a closed session, several a second for the rest of the evening
                string text = message.ToString();
                if (text.StartsWith("Received StatsPNPRouterToClient", System.StringComparison.Ordinal)) return;
                Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[SteamNet] {0}", text);
            };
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

        static bool SetGlobal(ESteamNetworkingConfigValue key, string value)
        {
            var arg = System.Runtime.InteropServices.Marshal.StringToHGlobalAnsi(value);
            try
            {
                return SteamNetworkingUtils.SetConfigValue(key, ESteamNetworkingConfigScope.k_ESteamNetworkingConfig_Global,
                    System.IntPtr.Zero, ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_String, arg);
            }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(arg); }
        }

        static string GetGlobalString(ESteamNetworkingConfigValue key)
        {
            const int Size = 1024;
            var buffer = System.Runtime.InteropServices.Marshal.AllocHGlobal(Size);
            try
            {
                ulong size = Size;
                var result = SteamNetworkingUtils.GetConfigValue(key, ESteamNetworkingConfigScope.k_ESteamNetworkingConfig_Global,
                    System.IntPtr.Zero, out _, buffer, ref size);
                return result >= ESteamNetworkingGetConfigValueResult.k_ESteamNetworkingGetConfigValue_OK
                    ? System.Runtime.InteropServices.Marshal.PtrToStringAnsi(buffer) : null;
            }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(buffer); }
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

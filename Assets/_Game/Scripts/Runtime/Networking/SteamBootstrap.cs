using Steamworks;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// Initialises the Steam API once per application run and pumps its callbacks.
    /// Uses Spacewar (480), Valve's shared test app, until the game has its own App ID.
    /// </summary>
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
                InitError = "disabled by -nosteam"; // diagnostics only: players read "steam.error.unavailable"
                return;
            }

#if !UNITY_EDITOR
            // Relaunch through Steam when started from the exe directly (no-op while steam_appid.txt exists).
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
                Debug.Log($"[Steam] Ready as {LocalName} ({LocalSteamId})");
            }
            else
            {
                InitError = string.IsNullOrEmpty(error) ? result.ToString() : error;
                Debug.LogWarning($"[Steam] Init failed: {InitError}. Steam rooms disabled; local test mode still works.");
            }
        }

        void Update()
        {
            if (IsReady) SteamAPI.RunCallbacks();
        }

        void OnApplicationQuit()
        {
            if (!IsReady) return;
            SteamAPI.Shutdown();
            IsReady = false;
        }
    }
}

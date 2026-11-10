using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Core
{
    // How far this machine is with the map change in hand, for the loading screen's race (UI.LoadingRace): measured
    // here from the steps of ShowMapHere / ReportMapReady, put on the local player for everyone to see.
    public partial class GameManager
    {
        const float LoadReportInterval = 0.1f;
        // The steps' shares: waiting for the old map to go and the new scene to start, the scene loading, linking it,
        // the old map's assets leaving the memory, and the host told.
        const float SceneStarts = 0.05f, SceneLoaded = 0.8f, MapUp = 0.85f, AssetsFreed = 0.99f;

        AsyncOperation sceneLoadOp, freeAssetsOp;
        string sceneLoadName;
        int progressToken = -1;
        float localLoadProgress, nextLoadReport;

        /// <summary>The map change in hand (every machine): what <see cref="NetworkPlayer.LoadProgress"/> is about.</summary>
        public int MapToken => map.Value.Token;

        /// <summary>This machine's progress with the map change in hand, 0 .. 1 (1 once the host has been told).</summary>
        public float LocalLoadProgress => progressToken == map.Value.Token ? localLoadProgress : 0f;

        // NGO hands each machine the AsyncOperation of its own scene load.
        void OnLoadSceneEvent(SceneEvent sceneEvent)
        {
            if (sceneEvent.SceneEventType != SceneEventType.Load || sceneEvent.AsyncOperation == null) return;
            if (sceneEvent.ClientId != NetworkManager.LocalClientId) return;
            sceneLoadOp = sceneEvent.AsyncOperation;
            sceneLoadName = sceneEvent.SceneName;
        }

        void TrackLoadProgress()
        {
            int token = map.Value.Token;
            if (progressToken != token)
            {
                progressToken = token;
                localLoadProgress = 0f;
                if (sceneLoadOp != null && sceneLoadOp.isDone) sceneLoadOp = null; // the last change's
            }
            localLoadProgress = Mathf.Max(localLoadProgress, MeasureLoad());
            if (Time.unscaledTime < nextLoadReport) return;
            nextLoadReport = Time.unscaledTime + LoadReportInterval;
            if (NetworkPlayer.Local) NetworkPlayer.Local.ReportLoad(token, localLoadProgress);
            if (IsServer)
                foreach (var p in Players)
                    if (p && p.IsBot) p.ReportLoad(token, localLoadProgress); // they load on the host
        }

        float MeasureLoad()
        {
            var state = map.Value;
            if (reportToken != state.Token) return 1f; // the host has been told (ReportMapReady)
            if (freeingAssets != null) return MapUp + (AssetsFreed - MapUp) * (freeAssetsOp != null ? freeAssetsOp.progress : 0f);
            var mode = state.Mode >= 0 && state.Mode < modes.Length ? modes[state.Mode] : null;
            string scene = mode ? mode.MapScene : lobbyScene;
            if (string.IsNullOrEmpty(scene) || MapLinks.IsReady(scene)) return MapUp; // an arena built in code is up already
            if (UnityEngine.SceneManagement.SceneManager.GetSceneByName(scene).isLoaded) return SceneLoaded;
            if (sceneLoadOp != null && sceneLoadName == scene)
                return SceneStarts + (SceneLoaded - SceneStarts) * Mathf.Clamp01(sceneLoadOp.progress / 0.9f);
            return SceneStarts;
        }
    }
}

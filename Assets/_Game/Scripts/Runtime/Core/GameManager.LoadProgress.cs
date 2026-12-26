using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Core
{
    // load progress for the loading screen race (UI.LoadingRace), measured from ShowMapHere / ReportMapReady steps
    public partial class GameManager
    {
        const float LoadReportInterval = 0.1f;
        // progress at: old map gone and scene starting, scene loaded, linked, old assets freed
        const float SceneStarts = 0.05f, SceneLoaded = 0.8f, MapUp = 0.85f, AssetsFreed = 0.99f;

        AsyncOperation sceneLoadOp, freeAssetsOp;
        string sceneLoadName;
        int progressToken = -1;
        float localLoadProgress, nextLoadReport;

        public int MapToken => map.Value.Token;

        // 0..1, 1 once the host has been told
        public float LocalLoadProgress => progressToken == map.Value.Token ? localLoadProgress : 0f;

        void OnLoadSceneEvent(SceneEvent sceneEvent)
        {
            if (sceneEvent.SceneEventType != SceneEventType.Load || sceneEvent.AsyncOperation == null) return;
            if (sceneEvent.ClientId != NetworkManager.LocalClientId) return;
            sceneLoadOp = sceneEvent.AsyncOperation;
            sceneLoadName = sceneEvent.SceneName;
            MapPrep.Hold(sceneLoadOp, sceneLoadName);
        }

        void TrackLoadProgress()
        {
            int token = map.Value.Token;
            if (progressToken != token)
            {
                progressToken = token;
                localLoadProgress = 0f;
                if (sceneLoadOp != null && sceneLoadOp.isDone) sceneLoadOp = null;
            }
            localLoadProgress = Mathf.Max(localLoadProgress, MeasureLoad());
            if (Time.unscaledTime < nextLoadReport) return;
            nextLoadReport = Time.unscaledTime + LoadReportInterval;
            if (NetworkPlayer.Local) NetworkPlayer.Local.ReportLoad(token, localLoadProgress);
            if (IsServer)
                foreach (var p in Players)
                    if (p && p.IsBot) p.ReportLoad(token, localLoadProgress);
        }

        float MeasureLoad()
        {
            var state = map.Value;
            if (reportToken != state.Token) return 1f;
            if (freeingAssets != null) return MapUp + (AssetsFreed - MapUp) * (freeAssetsOp != null ? freeAssetsOp.progress : 0f);
            var mode = state.Mode >= 0 && state.Mode < modes.Length ? modes[state.Mode] : null;
            string scene = mode ? mode.MapScene : lobbyScene;
            if (string.IsNullOrEmpty(scene) || MapLinks.IsReady(scene)) return MapUp;
            if (UnityEngine.SceneManagement.SceneManager.GetSceneByName(scene).isLoaded) return SceneLoaded;
            if (sceneLoadOp != null && sceneLoadName == scene)
                return SceneStarts + (SceneLoaded - SceneStarts) * Mathf.Clamp01(sceneLoadOp.progress / 0.9f);
            return SceneStarts;
        }
    }
}

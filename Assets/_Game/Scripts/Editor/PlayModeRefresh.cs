using UnityEditor;

namespace CarParty.EditorTools
{
    /// <summary>Files changed while the game runs in the editor are taken in when play stops: importing them on the way back to the window
    /// (alt-tab) froze the game and broke its sound. Ctrl+R still imports at once.</summary>
    static class PlayModeRefresh
    {
        // the editor counts the locks and keeps them over a code reload, so ours is remembered there too
        const string HeldKey = "CarParty.PlayModeRefresh.Held";

        [InitializeOnLoadMethod]
        static void Start()
        {
            EditorApplication.playModeStateChanged -= Changed;
            EditorApplication.playModeStateChanged += Changed;
            if (!EditorApplication.isPlayingOrWillChangePlaymode) Release();
        }

        static void Changed(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode) Hold();
            else if (state == PlayModeStateChange.EnteredEditMode && Release()) AssetDatabase.Refresh();
        }

        static void Hold()
        {
            if (SessionState.GetBool(HeldKey, false)) return;
            SessionState.SetBool(HeldKey, true);
            AssetDatabase.DisallowAutoRefresh();
        }

        static bool Release()
        {
            if (!SessionState.GetBool(HeldKey, false)) return false;
            SessionState.SetBool(HeldKey, false);
            AssetDatabase.AllowAutoRefresh();
            return true;
        }
    }
}

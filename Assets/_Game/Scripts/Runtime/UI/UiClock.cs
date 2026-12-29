using UnityEngine;

namespace CarParty.UI
{
    /// <summary>The interface's animation clock: <see cref="Time.unscaledTime"/> in the game. In edit mode, where that clock stands still, the real one, so the UI gallery's screens move too.</summary>
    public static class UiClock
    {
#if UNITY_EDITOR
        public static float Now => Application.isPlaying ? Time.unscaledTime : Time.realtimeSinceStartup;
        public static float Delta => Application.isPlaying ? Time.unscaledDeltaTime : EditorDelta;
        /// <summary>The time since the gallery last drew (edit mode has no frames of its own).</summary>
        public static float EditorDelta = 1f / 60f;
#else
        public static float Now => Time.unscaledTime;
        public static float Delta => Time.unscaledDeltaTime;
#endif
    }
}

using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.Fx
{
    /// <summary>Every LOD group in a loaded scene dithers between its levels over a moment instead of popping
    /// (the pipeline asset's LOD cross-fade; the map shaders take the LOD_FADE_CROSSFADE keyword).</summary>
    public static class LodFade
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Sweep();
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode) => Sweep();

        public static void Sweep()
        {
            foreach (var group in Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Use(group);
        }

        public static void Use(LODGroup group)
        {
            // SpeedTree's own blend stays
            if (!group || group.fadeMode == LODFadeMode.SpeedTree) return;
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = true;
        }
    }
}

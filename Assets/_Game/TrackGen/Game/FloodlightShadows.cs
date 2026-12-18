using CarParty.Core;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>The graphics options' shadow setting on the tracks' floodlights: how many of them cast at once.</summary>
    static class FloodlightShadows
    {
        // off, low, medium, high, ultra
        static readonly int[] Lamps = { 0, 0, 1, 2, 4 };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Follow()
        {
            GraphicsOptions.Changed -= Apply;
            GraphicsOptions.Changed += Apply;
            Apply();
        }

        static void Apply() => TrackFloodlight.ShadowLamps = Lamps[Mathf.Clamp(GraphicsOptions.Shadows.Index, 0, Lamps.Length - 1)];
    }
}

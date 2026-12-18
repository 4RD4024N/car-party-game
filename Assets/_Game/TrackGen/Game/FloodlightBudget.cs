using CarParty.Core;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>The graphics options on the tracks' floodlights: Detail gives how many light the ground at once, Shadows how many
    /// of those cast.</summary>
    static class FloodlightBudget
    {
        // low, medium, high, ultra
        static readonly int[] Lit = { 4, 7, 10, 16 };
        // off, low, medium, high, ultra
        static readonly int[] Casting = { 0, 0, 1, 2, 4 };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Follow()
        {
            GraphicsOptions.Changed -= Apply;
            GraphicsOptions.Changed += Apply;
            Apply();
        }

        static void Apply()
        {
            TrackFloodlight.LitLamps = Lit[Mathf.Clamp(GraphicsOptions.Detail.Index, 0, Lit.Length - 1)];
            TrackFloodlight.ShadowLamps = Casting[Mathf.Clamp(GraphicsOptions.Shadows.Index, 0, Casting.Length - 1)];
        }
    }
}

using CarParty.Core;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>Lets the game have a track's land worked out while its scene is still being read (<see cref="MapPrep"/>).</summary>
    static class TrackAhead
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Offer() => MapPrep.Add(d => d is TrackDefinition track ? TrackGenerator.WorkAhead(track) : null);
    }
}

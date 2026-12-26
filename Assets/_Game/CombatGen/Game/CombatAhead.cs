using CarParty.Core;
using UnityEngine;

namespace CarParty.CombatGen.Game
{
    /// <summary>Lets the game have a combat track worked out while its scene is still being read (<see cref="MapPrep"/>).</summary>
    static class CombatAhead
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Offer() => MapPrep.Add(d => d is CombatTrackDefinition track ? CombatTrackGenerator.WorkAhead(track) : null);
    }
}

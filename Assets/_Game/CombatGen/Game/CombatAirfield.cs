using CarParty.TrackGen.Game;
using UnityEngine;

namespace CarParty.CombatGen.Game
{
    /// <summary>An airport's made ground and the mountains round it on a combat map: the race and drift airports' own parts, built on this map's land.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(AirfieldGround))]
    public class CombatAirfield : MonoBehaviour, ICombatBuildStep
    {
        public void OnCombatBuilt(CombatBuild build)
        {
            if (build.land == null) return;
            GetComponent<AirfieldGround>().Build(build.root, build.land.field, build.terrain);
            if (TryGetComponent(out MountainBackdrop mountains)) mountains.Build(build.root, build.terrain);
        }
    }
}

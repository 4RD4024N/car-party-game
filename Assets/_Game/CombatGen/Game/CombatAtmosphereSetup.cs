using CarParty.Fx;
using UnityEngine;

namespace CarParty.CombatGen.Game
{
    /// <summary>Gives the built map its own light and air (the definition's atmosphere) through the game's DriftAtmosphere.</summary>
    [DisallowMultipleComponent]
    public class CombatAtmosphereSetup : MonoBehaviour, ICombatBuildStep
    {
        public void OnCombatBuilt(CombatBuild build)
        {
            var a = build.plan.definition.atmosphere;
            if (a == null || !a.enabled) return;
            var go = new GameObject("Atmosphere");
            go.transform.SetParent(build.root, false);
            var atmosphere = go.AddComponent<DriftAtmosphere>();
            atmosphere.Configure(a.sunAngles, a.sunColour, a.sunIntensity, a.fogColour, a.fogDensity, a.skyColour,
                a.ambientSky, a.ambientEquator, a.ambientGround, a.ambientIntensity);
            atmosphere.ClearToSky().Sky((SkyStyle)a.skyStyle).Within(a.reach);
        }
    }
}

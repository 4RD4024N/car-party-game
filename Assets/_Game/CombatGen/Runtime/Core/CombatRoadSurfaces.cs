using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>The road's surface per sample, kept with the built map so drive-surface lookups can tell asphalt from dirt.</summary>
    [DisallowMultipleComponent]
    public class CombatRoadSurfaces : MonoBehaviour
    {
        [SerializeField, HideInInspector] RoadSurface[] surfaces = System.Array.Empty<RoadSurface>();

        public void Set(RoadSurface[] perSample) => surfaces = perSample ?? System.Array.Empty<RoadSurface>();

        public RoadSurface At(int sample) => sample >= 0 && sample < surfaces.Length ? surfaces[sample] : RoadSurface.Asphalt;
    }
}

using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// How a map's road looks and feels at its edges: surfaces and materials, the shoulder, a painted line, how bumpy the
    /// verge is and how far the earth shows on the land beside it. One per map (or none: the definition's own settings).
    /// A new look for a new map is a new asset, no code.
    /// </summary>
    [CreateAssetMenu(menuName = "Car Party/Combat Generator/Road Style", fileName = "RoadStyle")]
    public class CombatRoadStyle : ScriptableObject
    {
        [Header("Surface")]
        public RoadSurfaceMode surface = RoadSurfaceMode.Mixed;
        public Material asphalt;
        public Material dirt;
        [Tooltip("Dirt carried over the asphalt where the surface changes (a vertex-alpha material with the dirt's texture).")]
        public Material seam;

        [Header("Shoulder")]
        [Tooltip("Earth or gravel beside the road (m); 0 and 0: none, the land starts at the road's edge.")]
        [Range(0f, 5f)] public float shoulderMin = 0.6f;
        [Range(0f, 6f)] public float shoulderMax = 1.4f;
        [Range(20f, 400f)] public float shoulderWavelength = 160f;
        [Tooltip("The shoulder sits this far below the road's edge (m): 0 is flush, no lip to catch the eye or a wheel.")]
        [Range(0f, 0.15f)] public float shoulderDepth;
        public Material shoulder;
        [Tooltip("The drive surface (by name: Gravel, Sand, Dirt...) of the shoulder: its tyre dust, flung bits and marks. Empty: Gravel.")]
        public string shoulderGround = "";

        [Header("Paint")]
        [Tooltip("A painted line just inside each road edge (m); 0: none.")]
        [Range(0f, 0.4f)] public float edgeLine;
        public Material edgeLineMaterial;

        [Header("Beside the road")]
        [Tooltip("Bumps on the verge (m up and down): a little for country, none for a paved road.")]
        [Range(0f, 0.6f)] public float vergeBumps = 0.08f;
        [Tooltip("Worn earth painted on the land along the road's edge (m either side of it).")]
        [Range(0f, 10f)] public float earthFringe = 2.5f;

        public ShoulderSettings Shoulder => new()
        {
            min = Mathf.Min(shoulderMin, shoulderMax),
            max = Mathf.Max(shoulderMin, shoulderMax),
            wavelength = shoulderWavelength,
            depth = shoulderDepth,
        };
    }
}

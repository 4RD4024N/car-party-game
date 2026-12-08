using System;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// A map's light and air: sun, fog, ambient and the sky's style, applied round the map while it is loaded (the game's
    /// DriftAtmosphere does it). Off: the Playground's own light.
    /// </summary>
    [Serializable]
    public class CombatAtmosphere
    {
        public bool enabled;
        [Tooltip("Applied within this far of the map (m).")]
        public float reach = 2400f;
        public Vector3 sunAngles = new(45f, -40f, 0f);
        public Color sunColour = Color.white;
        public float sunIntensity = 1.5f;
        public Color fogColour = new(0.78f, 0.86f, 0.9f);
        public float fogDensity = 0.0008f;
        public Color skyColour = new(0.6f, 0.78f, 0.95f);
        public Color ambientSky = new(0.6f, 0.75f, 1f), ambientEquator = new(0.9f, 0.88f, 0.8f), ambientGround = new(0.4f, 0.4f, 0.38f);
        public float ambientIntensity = 1f;
        [Tooltip("The sky's style (the game's SkyStyle: 0 Auto, 1 Day, 2 GoldenHour, 3 Dusk, 4 Night, 5 Overcast).")]
        public int skyStyle;
    }
}

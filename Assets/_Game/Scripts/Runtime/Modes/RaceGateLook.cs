using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Materials and font of the race's arches and start paint (Resources/RaceGateLook), so tracks built on load have them in a build too.</summary>
    public class RaceGateLook : ScriptableObject
    {
        public Material sign, paint, text;
        [Tooltip("The start's paint on a dirt road: lime, strewn and worn.")]
        public Material lime;
        public Font font;

        static RaceGateLook loaded;
        public static RaceGateLook Instance => loaded ? loaded : loaded = Resources.Load<RaceGateLook>("RaceGateLook");
    }
}

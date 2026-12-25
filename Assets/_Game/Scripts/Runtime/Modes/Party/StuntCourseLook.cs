using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>What a stunt course is dressed with (Resources/StuntCourseLook): the race tracks' road, sea, rocks and pines, so a course built in code has them in a build too.</summary>
    public class StuntCourseLook : ScriptableObject
    {
        public Material asphalt, line, kerb, water;
        public GameObject[] rocks, trees;

        static StuntCourseLook loaded;
        public static StuntCourseLook Instance => loaded ? loaded : loaded = Resources.Load<StuntCourseLook>("StuntCourseLook");
    }
}

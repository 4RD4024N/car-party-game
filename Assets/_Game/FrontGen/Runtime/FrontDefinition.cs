using CarParty.Modes;
using UnityEngine;

namespace CarParty.FrontGen
{
    /// <summary>One generated minefield map: its country, its strip and the seed everything is drawn from.</summary>
    [CreateAssetMenu(menuName = "Car Party/Front Generator/Map", fileName = "Front")]
    public class FrontDefinition : ScriptableObject
    {
        public int seed = 1;
        public FrontTheme theme;
        public MineLane lane = new();
        [Tooltip("The land's size (m) and its points a side.")]
        public Vector2 land = new(640f, 896f);
        public int resolution = 1025;
        [Tooltip("Trodden ground between the last squares and the line (m): the least, and how much more where it bulges out. No mines lie here, so keep it too narrow to drive.")]
        public float verge = 0.9f, bulge = 1.2f;
        [Tooltip("Ground before the start line and past the finish (m).")]
        public float runUp = 32f, runOut = 44f;
    }
}

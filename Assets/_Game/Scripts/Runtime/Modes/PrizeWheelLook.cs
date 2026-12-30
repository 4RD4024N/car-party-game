using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The prize wheel's model and paints (Resources/PrizeWheelLook, made by PrizeWheelKit), so any lobby has them in a build too.</summary>
    public class PrizeWheelLook : ScriptableObject
    {
        [Tooltip("PrizeWheel.fbx: its parts by name (ArtSource/Lobby/_build/prize_wheel.py).")]
        public GameObject model;
        [Tooltip("The slices: glossy, their colours in the corners.")]
        public Material enamel;
        [Tooltip("Every car of the game: as many slices as a player can choose from.")]
        public Cars.CarModelLibrary cars;
        [Tooltip("The button's word, and its paint with this font's letters in it.")]
        public Font wordFont;
        public Material word;

        static PrizeWheelLook loaded;
        public static PrizeWheelLook Instance => loaded ? loaded : loaded = Resources.Load<PrizeWheelLook>("PrizeWheelLook");
    }
}

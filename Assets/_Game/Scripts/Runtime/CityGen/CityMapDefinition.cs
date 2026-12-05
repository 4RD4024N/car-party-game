using UnityEngine;

namespace CarParty.CityGen
{
    public enum CityTheme { Mixed, Downtown, Residential, Industrial }

    /// <summary>A generated city's seed and settings, for Hırsız Polis and Trafikte Saklambaç; the same definition always builds the same city on every machine.</summary>
    [CreateAssetMenu(menuName = "Car Party/City Generator/City Map", fileName = "CityMap")]
    public class CityMapDefinition : ScriptableObject
    {
        [Tooltip("The map's name in the game.")]
        public string displayName = "Yeni Şehir";

        [Tooltip("Everything random comes from this: same seed, same city.")]
        public int seed = 1;

        [Header("Streets")]
        [Range(3, 10)] public int blocksX = 6;
        [Range(3, 10)] public int blocksZ = 6;
        [Tooltip("From one street's middle to the next's (m).")]
        [Range(56f, 110f)] public float blockSize = 72f;
        [Tooltip("How far crossings wander off the grid (share of a block): 0 a chessboard, more crooked streets.")]
        [Range(0f, 0.25f)] public float jitter = 0.12f;
        [Tooltip("Share of inner streets taken out, two blocks becoming one (never a dead end).")]
        [Range(0f, 0.5f)] public float mergeBlocks = 0.12f;

        [Header("Districts")]
        public CityTheme theme = CityTheme.Mixed;
        [Tooltip("How far the towers reach out from the middle (share of the city).")]
        [Range(0f, 1f)] public float downtownSize = 0.35f;
        [Range(0f, 0.4f)] public float parks = 0.1f;
        [Range(0f, 0.4f)] public float carParks = 0.08f;
        [Range(0f, 0.4f)] public float plazas = 0.06f;
        [Tooltip("Buildings' height, times their usual.")]
        [Range(0.5f, 1.6f)] public float heightScale = 1f;

        [Header("Street life")]
        [Range(0f, 1f)] public float propDensity = 0.6f;
        [Range(0f, 1f)] public float treeDensity = 0.5f;
        [Tooltip("Share of car park stalls with a car in them.")]
        [Range(0f, 0.8f)] public float parkedCars = 0.25f;

        [Header("Hırsız Polis")]
        [Range(3, 16)] public int lootPoints = 8;
        [Range(1, 4)] public int escapeZones = 2;
        [Range(4, 24)] public int respawnPoints = 12;

        [Header("Trafikte Saklambaç")]
        [Range(4, 24)] public int hiderSpawns = 16;

        /// <summary>Scene and table names: the asset's name with only letters and digits.</summary>
        public string Key
        {
            get
            {
                var chars = new System.Text.StringBuilder();
                foreach (char c in name)
                    if (c < 128 && char.IsLetterOrDigit(c)) chars.Append(c);
                string key = chars.ToString();
                if (key.StartsWith("City") && key.Length > 4) key = key.Substring(4);
                return key.Length > 0 ? key : "City";
            }
        }

        public string Title => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    }
}

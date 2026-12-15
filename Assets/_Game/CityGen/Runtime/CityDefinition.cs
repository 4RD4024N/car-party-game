using UnityEngine;

namespace CarParty.Cities
{
    /// <summary>One city: a skeleton, a seed and what it is built from. The same definition gives the same city on every machine.</summary>
    [CreateAssetMenu(menuName = "Car Party/City Generator/City", fileName = "City")]
    public class CityDefinition : ScriptableObject
    {
        public string displayName = "Yeni Şehir";
        public int seed = 16;
        public CitySkeleton skeleton;
        public CityKit kit;

        [Header("Block size between street middles (m2)")]
        [Range(1500f, 5000f)] public float housing = 3000f;
        [Range(1200f, 5000f)] public float market = 2200f;
        [Range(1500f, 5000f)] public float centre = 2900f;
        [Range(1500f, 5000f)] public float outside = 3000f;

        public float Target(BlockKind kind) => kind switch
        {
            BlockKind.Market => market,
            BlockKind.Centre => centre,
            BlockKind.Outside => outside,
            _ => housing,
        };
    }
}

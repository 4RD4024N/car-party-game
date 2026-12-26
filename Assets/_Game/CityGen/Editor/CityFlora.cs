using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CarParty.Cities.EditorTools
{
    /// <summary>The city's street trees, bushes, clipped hedges and grass clumps, from the plants every generated map shares (Art/Flora: drawn and
    /// modelled by ArtSource/Flora, dressed by TrackGen's FloraKit, menu Car Party/Maps/Apply Flora). A plant is one mesh with one CarParty/Flora
    /// material; the trees and bushes have a near look and a light far one, then nothing.</summary>
    public static class CityFlora
    {
        public const string Folder = "Assets/_Game/Art/Flora";

        public static readonly string[] StreetTrees = { "StreetTree_Round", "StreetTree_Tall", "StreetTree_Umbrella" };
        public static readonly string[] Bushes = { "Bush_Round", "Bush_Wide", "Bush_Flowering" };
        public static readonly float[] HedgeLengths = { 4f, 3f, 2f };

        /// <summary>The hedges' material.</summary>
        public static Material[] Materials() => new[] { Look("Hedge") };

        /// <summary>The grass clump's material (still: a clump is a few centimetres of grass, many in one mesh).</summary>
        public static Material[] GrassMaterials() => new[] { Look("Lawn") };

        /// <summary>The hedges by <see cref="HedgeLengths"/>, and the grass clump.</summary>
        public static (Mesh[] hedges, Mesh grass) Make() => (HedgeLengths.Select(l => Model($"Hedge_{l:0}m")).ToArray(), Model("GrassClump"));

        /// <summary>The kit's plants alone, without building the kit again.</summary>
        [MenuItem("Car Party/City Generator/Take Shared Flora", priority = 66)]
        public static void Take()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:CityKit"))
            {
                var kit = AssetDatabase.LoadAssetAtPath<CityKit>(AssetDatabase.GUIDToAssetPath(guid));
                (kit.hedges, kit.grassClump) = Make();
                kit.hedgeLengths = HedgeLengths.ToArray();
                kit.floraMaterials = Materials();
                kit.grassMaterials = GrassMaterials();
                kit.grassDensity = 0.22f;
                EditorUtility.SetDirty(kit);
            }
            AssetDatabase.SaveAssets();
        }

        static Material Look(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/Materials/Flora_{name}.mat");

        static Mesh Model(string name) => AssetDatabase.LoadAllAssetsAtPath($"{Folder}/Models/{name}.fbx").OfType<Mesh>().FirstOrDefault(m => m.name == "Near");
    }
}

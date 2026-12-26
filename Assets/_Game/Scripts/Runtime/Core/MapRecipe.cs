using UnityEngine;

namespace CarParty.Core
{
    /// <summary>What a map scene that is built on load is built from (Resources/MapRecipes/&lt;scene&gt;), known before the scene is. Written by MapRecipeBaker.</summary>
    public class MapRecipe : ScriptableObject
    {
        public const string Folder = "MapRecipes/";
        public ScriptableObject definition;
    }
}

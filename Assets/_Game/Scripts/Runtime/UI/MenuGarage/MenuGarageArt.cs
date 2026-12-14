using UnityEngine;

namespace CarParty.UI
{
    /// <summary>Points at the menu garage's model and the logo for its sign. Lives in Resources; the editor's MenuGarageLinker fills it in when the FBX is imported.</summary>
    public sealed class MenuGarageArt : ScriptableObject
    {
        public const string ResourcePath = "MenuGarageArt";

        public GameObject model;
        /// <summary>Trophies.fbx: Trophy_&lt;kind&gt;_&lt;tier&gt; and Trophy_Plinth.</summary>
        public GameObject trophies;
        public Texture2D logo;

        public static MenuGarageArt Load() => Resources.Load<MenuGarageArt>(ResourcePath);
    }
}

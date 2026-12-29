using System.Collections.Generic;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Car curling's paints, its model's import and Resources/CurlingLook. Run again after the model is made anew.</summary>
    public static class CurlingKit
    {
        const string Folder = "Assets/_Game/Art/Curling/";
        const string Model = Folder + "Curling.fbx";

        [MenuItem("Car Party/Maps/Build Curling Kit")]
        public static void Build()
        {
            const int asphalt = 1, rock = 6, snow = 7, concrete = 8;
            var paints = new Dictionary<string, Material>();
            void Paint(string name, float r, float g, float b, float smoothness, float metallic = 0f, int ground = 0, float amount = 1f) =>
                paints["CU_" + name] = PieceKit.Paint($"{Folder}Curling_{name}.mat", new Color(r, g, b), smoothness, metallic, ground, amount);

            Paint("Ice", 0.79f, 0.91f, 0.99f, 0.8f);
            Paint("IceBand", 0.75f, 0.885f, 0.98f, 0.8f);
            Paint("IceSide", 0.5f, 0.76f, 0.95f, 0.6f);
            Paint("IceBlock", 0.68f, 0.86f, 0.97f, 0.6f);
            Paint("Blue", 0.12f, 0.36f, 0.88f, 0.55f);
            Paint("Red", 0.86f, 0.17f, 0.19f, 0.55f);
            Paint("White", 0.94f, 0.94f, 0.92f, 0.45f);
            Paint("Yellow", 1f, 0.78f, 0.12f, 0.4f);
            Paint("Green", 0.2f, 0.72f, 0.34f, 0.4f);
            Paint("Navy", 0.11f, 0.17f, 0.34f, 0.4f);
            Paint("Pad", 0.14f, 0.33f, 0.74f, 0.35f);
            Paint("Steel", 0.62f, 0.64f, 0.67f, 0.45f, 0.25f);
            Paint("Dark", 0.14f, 0.145f, 0.16f, 0.25f);
            Paint("Granite", 0.47f, 0.49f, 0.54f, 0.6f);
            Paint("GraniteDark", 0.3f, 0.32f, 0.37f, 0.6f);
            Paint("GranitePale", 0.65f, 0.67f, 0.7f, 0.35f);
            Paint("Asphalt", 0.27f, 0.29f, 0.33f, 0.2f, 0f, asphalt);
            Paint("Concrete", 0.72f, 0.71f, 0.67f, 0.2f, 0f, concrete);
            Paint("Timber", 0.68f, 0.46f, 0.27f, 0.25f);
            Paint("Snow", 0.87f, 0.9f, 0.95f, 0.2f, 0f, snow);
            Paint("Rock", 0.45f, 0.47f, 0.53f, 0.15f, 0f, rock);
            Paint("Peak", 0.5f, 0.57f, 0.7f, 0.1f);
            Paint("PeakSnow", 0.9f, 0.94f, 0.98f, 0.1f);
            Paint("Cloth", 0.88f, 0.17f, 0.18f, 0.4f);
            Paint("ClothWhite", 0.94f, 0.94f, 0.92f, 0.4f);
            Paint("ClothBlue", 0.14f, 0.38f, 0.88f, 0.4f);

            PieceKit.Import(Model, paints);
            var look = PieceKit.Look<CurlingLook>(Model);
            look.stand = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/TrackKit/Prefabs/Stand_Timber.prefab");
            AssetDatabase.SaveAssets();
        }
    }
}

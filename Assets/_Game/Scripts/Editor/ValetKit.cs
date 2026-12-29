using System.Collections.Generic;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Blind valet's paints, its model's import and Resources/ValetLook. Run again after the model is made anew.</summary>
    public static class ValetKit
    {
        const string Folder = "Assets/_Game/Art/Valet/";
        const string Model = Folder + "Valet.fbx";

        [MenuItem("Car Party/Maps/Build Valet Kit")]
        public static void Build()
        {
            const int asphalt = 1, concrete = 8;
            var paints = new Dictionary<string, Material>();
            void Paint(string name, float r, float g, float b, float smoothness, float metallic = 0f, int ground = 0) =>
                paints["VL_" + name] = PieceKit.Paint($"{Folder}Valet_{name}.mat", new Color(r, g, b), smoothness, metallic, ground);

            Paint("Asphalt", 0.27f, 0.29f, 0.33f, 0.2f, 0f, asphalt);
            Paint("FieldBlue", 0.23f, 0.31f, 0.47f, 0.2f, 0f, asphalt);
            Paint("FieldPink", 0.41f, 0.28f, 0.4f, 0.2f, 0f, asphalt);
            Paint("FieldOrange", 0.43f, 0.34f, 0.29f, 0.2f, 0f, asphalt);
            Paint("Blue", 0.16f, 0.42f, 0.95f, 0.45f);
            Paint("Pink", 0.9f, 0.26f, 0.6f, 0.45f);
            Paint("Orange", 1f, 0.52f, 0.12f, 0.45f);
            Paint("White", 0.93f, 0.93f, 0.91f, 0.45f);
            Paint("Yellow", 0.97f, 0.76f, 0.13f, 0.4f);
            Paint("Dark", 0.15f, 0.16f, 0.19f, 0.3f);
            Paint("Concrete", 0.74f, 0.73f, 0.69f, 0.2f, 0f, concrete);
            Paint("Cream", 0.91f, 0.87f, 0.78f, 0.25f);
            Paint("Slab1", 0.8f, 0.77f, 0.7f, 0.25f);
            Paint("Slab2", 0.75f, 0.72f, 0.65f, 0.25f);
            Paint("Brand", 0.17f, 0.34f, 0.72f, 0.4f);
            Paint("Steel", 0.66f, 0.68f, 0.71f, 0.5f, 0.25f);
            Paint("Brass", 0.86f, 0.66f, 0.3f, 0.6f, 0.3f);
            Paint("Glass", 0.18f, 0.29f, 0.46f, 0.8f);
            Paint("Timber", 0.66f, 0.45f, 0.27f, 0.3f);
            Paint("Soil", 0.32f, 0.22f, 0.15f, 0.1f);
            Paint("Leaf1", 0.24f, 0.54f, 0.2f, 0.15f);
            Paint("Leaf2", 0.34f, 0.64f, 0.22f, 0.15f);
            Paint("Cypress", 0.14f, 0.39f, 0.2f, 0.15f);
            Paint("Red", 0.82f, 0.2f, 0.18f, 0.4f);
            Paint("Lens", 0.95f, 0.94f, 0.88f, 0.6f);
            Paint("Sand", 0.88f, 0.79f, 0.62f, 0.25f);
            Paint("Clay", 0.8f, 0.48f, 0.36f, 0.25f);
            Paint("Sky", 0.48f, 0.6f, 0.75f, 0.3f);
            Paint("Roof", 0.42f, 0.45f, 0.5f, 0.2f);

            PieceKit.Import(Model, paints);
            PieceKit.Look<ValetLook>(Model);
            AssetDatabase.SaveAssets();
        }
    }
}

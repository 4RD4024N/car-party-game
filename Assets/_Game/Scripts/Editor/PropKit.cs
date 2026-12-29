using System.Collections.Generic;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>The shared props' paints, their model's import and Resources/PartyProps. Run again after the model is made anew.</summary>
    public static class PropKit
    {
        const string Folder = "Assets/_Game/Art/PartyProps/";
        const string Model = Folder + "PartyProps.fbx";

        [MenuItem("Car Party/Maps/Build Party Props")]
        public static void Build()
        {
            const int concrete = 8;
            var paints = new Dictionary<string, Material>();
            Material Paint(string name, float r, float g, float b, float smoothness, float metallic = 0f, int ground = 0, float amount = 1f) =>
                paints["PP_" + name] = PieceKit.Paint($"{Folder}Prop_{name}.mat", new Color(r, g, b), smoothness, metallic, ground, amount);

            Paint("White", 0.9f, 0.89f, 0.86f, 0.35f);
            Paint("Black", 0.12f, 0.12f, 0.13f, 0.3f);
            Paint("Steel", 0.62f, 0.65f, 0.69f, 0.5f, 0.4f);
            Paint("Iron", 0.25f, 0.27f, 0.31f, 0.4f, 0.3f);
            Paint("Rubber", 0.16f, 0.16f, 0.17f, 0.2f);
            Paint("Red", 0.72f, 0.19f, 0.16f, 0.35f);
            Paint("Yellow", 0.93f, 0.69f, 0.13f, 0.35f);
            Paint("Green", 0.16f, 0.55f, 0.33f, 0.35f);
            Paint("Blue", 0.17f, 0.4f, 0.68f, 0.35f);
            Paint("Orange", 0.89f, 0.48f, 0.14f, 0.35f);
            Paint("Purple", 0.42f, 0.25f, 0.66f, 0.4f);
            Paint("Brass", 0.8f, 0.6f, 0.25f, 0.55f, 0.5f);
            Paint("Timber1", 0.56f, 0.39f, 0.24f, 0.2f);
            Paint("Timber2", 0.42f, 0.28f, 0.17f, 0.2f);
            Paint("Concrete1", 0.72f, 0.7f, 0.65f, 0.2f, 0f, concrete);
            Paint("Concrete2", 0.56f, 0.55f, 0.52f, 0.2f, 0f, concrete);
            Paint("Rock1", 0.66f, 0.62f, 0.54f, 0.15f, 0f, concrete);
            Paint("Rock2", 0.54f, 0.5f, 0.44f, 0.15f, 0f, concrete);
            Paint("Grass", 0.36f, 0.58f, 0.24f, 0.1f, 0f, 2);
            Paint("Leaf", 0.25f, 0.48f, 0.21f, 0.15f);
            Paint("Petal1", 0.9f, 0.42f, 0.5f, 0.2f);
            Paint("Petal2", 0.95f, 0.78f, 0.28f, 0.2f);
            Paint("Hull", 0.82f, 0.83f, 0.85f, 0.45f, 0.1f);
            Paint("Truss", 0.42f, 0.45f, 0.51f, 0.45f, 0.4f);
            Paint("Rope", 0.74f, 0.6f, 0.4f, 0.1f);
            Paint("Glow", 0.75f, 0.5f, 1f, 0.4f).SetColor("_EmissionColor", new Color(1.4f, 0.7f, 2.4f));

            PieceKit.Import(Model, paints);
            PieceKit.Look<PartyProps>(Model);
            AssetDatabase.SaveAssets();
        }
    }
}

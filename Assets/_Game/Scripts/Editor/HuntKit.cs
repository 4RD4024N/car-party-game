using System.Collections.Generic;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>The cursed village's paints, its model's import and Resources/HuntLook. Run again after the model is made anew.</summary>
    public static class HuntKit
    {
        const string Folder = "Assets/_Game/Art/NightHunt/";
        const string Model = Folder + "Village.fbx";

        [MenuItem("Car Party/Maps/Build Night Hunt Kit")]
        public static void Build()
        {
            const int concrete = 8;
            var paints = new Dictionary<string, Material>();
            Material Paint(string name, float r, float g, float b, float smoothness, float metallic = 0f, int ground = 0, float amount = 1f) =>
                paints["NH_" + name] = PieceKit.Paint($"{Folder}Village_{name}.mat", new Color(r, g, b), smoothness, metallic, ground, amount);

            // light enough to be told from the fog under a blue moon
            Paint("Stone1", 0.5f, 0.48f, 0.45f, 0.15f, 0f, concrete);
            Paint("Stone2", 0.42f, 0.41f, 0.4f, 0.15f, 0f, concrete);
            Paint("Joint", 0.2f, 0.19f, 0.19f, 0.1f);
            Paint("Trim", 0.66f, 0.63f, 0.56f, 0.15f, 0f, concrete);
            Paint("Plaster", 0.62f, 0.57f, 0.46f, 0.1f, 0f, concrete);
            Paint("Slate1", 0.29f, 0.33f, 0.41f, 0.3f);
            Paint("Slate2", 0.24f, 0.28f, 0.35f, 0.3f);
            Paint("Timber1", 0.45f, 0.33f, 0.23f, 0.15f);
            Paint("Timber2", 0.36f, 0.26f, 0.18f, 0.15f);
            Paint("Char", 0.22f, 0.2f, 0.2f, 0.15f, 0f, concrete, 0.6f);
            Paint("Brick", 0.5f, 0.28f, 0.22f, 0.1f, 0f, concrete);
            Paint("Straw1", 0.74f, 0.6f, 0.3f, 0.1f);
            Paint("Straw2", 0.64f, 0.5f, 0.24f, 0.1f);
            Paint("Iron", 0.24f, 0.27f, 0.31f, 0.4f, 0.3f);
            Paint("Rust", 0.5f, 0.3f, 0.18f, 0.15f);
            Paint("Bark1", 0.4f, 0.34f, 0.29f, 0.1f);
            Paint("Bark2", 0.33f, 0.28f, 0.25f, 0.1f);
            Paint("Sawn", 0.78f, 0.62f, 0.4f, 0.15f);
            Paint("Leaf1", 0.2f, 0.26f, 0.17f, 0.1f);
            Paint("Leaf2", 0.26f, 0.32f, 0.19f, 0.1f);
            Paint("Earth", 0.35f, 0.28f, 0.21f, 0.1f);
            Paint("Dark", 0.08f, 0.08f, 0.1f, 0.2f);
            Paint("Cloth", 0.4f, 0.42f, 0.31f, 0.1f);
            Paint("Red", 0.5f, 0.2f, 0.17f, 0.15f);
            Paint("Steel", 0.66f, 0.68f, 0.71f, 0.5f, 0.3f);
            Paint("Paint", 0.3f, 0.45f, 0.48f, 0.3f);
            // candles somewhere behind the chapel's panes, and the lanterns' glass
            Paint("Glass", 0.55f, 0.36f, 0.16f, 0.4f).SetColor("_EmissionColor", new Color(0.42f, 0.2f, 0.05f));
            Paint("Lamp", 0.9f, 0.88f, 0.55f, 0.3f).SetColor("_EmissionColor", new Color(1.1f, 1.15f, 0.55f));

            PieceKit.Import(Model, paints);
            PieceKit.Look<HuntLook>(Model);
            AssetDatabase.SaveAssets();
        }
    }
}

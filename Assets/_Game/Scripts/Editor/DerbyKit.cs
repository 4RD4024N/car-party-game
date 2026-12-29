using System.Collections.Generic;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>The derby's paints, its model's import and Resources/DerbyLook. Run again after the model is made anew.</summary>
    public static class DerbyKit
    {
        const string Folder = "Assets/_Game/Art/Derby/";
        const string Model = Folder + "Derby.fbx";

        [MenuItem("Car Party/Maps/Build Derby Models")]
        public static void Build()
        {
            const int grass = 2, earth = 3, sand = 4, concrete = 8;
            var paints = new Dictionary<string, Material>();
            Material Paint(string name, float r, float g, float b, float smoothness = 0.3f, float metallic = 0f, int ground = 0, float amount = 1f) =>
                paints["DB_" + name] = PieceKit.Paint($"{Folder}Derby_{name}.mat", new Color(r, g, b), smoothness, metallic, ground, amount);

            Paint("Dirt1", 0.68f, 0.48f, 0.28f, 0.08f, 0f, earth);
            Paint("Dirt2", 0.63f, 0.44f, 0.255f, 0.08f, 0f, earth);
            Paint("Dirt3", 0.73f, 0.53f, 0.32f, 0.08f, 0f, earth);
            Paint("Grass1", 0.38f, 0.6f, 0.25f, 0.1f, 0f, grass);
            Paint("Grass2", 0.46f, 0.64f, 0.29f, 0.1f, 0f, grass);
            Paint("Hill", 0.4f, 0.6f, 0.33f, 0.05f);
            Paint("Sand1", 0.9f, 0.82f, 0.64f, 0.08f, 0f, sand);
            Paint("Sand2", 0.74f, 0.64f, 0.47f, 0.35f, 0f, sand);
            Paint("Foam", 0.94f, 0.97f, 0.98f, 0.3f);
            Paint("Concrete1", 0.75f, 0.73f, 0.68f, 0.2f, 0f, concrete);
            Paint("Concrete2", 0.6f, 0.585f, 0.55f, 0.2f, 0f, concrete);
            Paint("Deck1", 0.73f, 0.58f, 0.42f, 0.2f);
            Paint("Deck2", 0.68f, 0.53f, 0.38f, 0.2f);
            Paint("White", 0.92f, 0.9f, 0.85f);
            Paint("Red", 0.77f, 0.18f, 0.14f);
            Paint("Yellow", 0.95f, 0.72f, 0.15f);
            Paint("Blue", 0.16f, 0.4f, 0.7f);
            Paint("Green", 0.2f, 0.55f, 0.32f);
            Paint("Orange", 0.91f, 0.48f, 0.13f);
            Paint("Timber1", 0.6f, 0.42f, 0.26f, 0.2f);
            Paint("Timber2", 0.46f, 0.31f, 0.2f, 0.2f);
            Paint("Steel", 0.62f, 0.65f, 0.69f, 0.5f, 0.4f);
            Paint("Iron", 0.26f, 0.28f, 0.32f, 0.4f, 0.3f);
            Paint("Rubber", 0.15f, 0.15f, 0.16f, 0.2f);
            Paint("Dark", 0.1f, 0.1f, 0.115f, 0.25f);
            Paint("Glass", 0.16f, 0.25f, 0.32f, 0.85f);
            Paint("Rust", 0.5f, 0.28f, 0.16f, 0.15f);
            Paint("Skin1", 0.86f, 0.65f, 0.5f, 0.2f);
            Paint("Skin2", 0.5f, 0.33f, 0.23f, 0.2f);
            Paint("Leaf1", 0.27f, 0.5f, 0.21f, 0.12f);
            Paint("Leaf2", 0.36f, 0.59f, 0.25f, 0.12f);
            Paint("Bark", 0.4f, 0.28f, 0.19f, 0.1f);
            Paint("Lamp", 1f, 0.95f, 0.82f, 0.5f).SetColor("_EmissionColor", new Color(1.3f, 1.15f, 0.85f));

            PieceKit.Import(Model, paints);
            PieceKit.Look<DerbyLook>(Model);
            AssetDatabase.SaveAssets();
        }
    }
}

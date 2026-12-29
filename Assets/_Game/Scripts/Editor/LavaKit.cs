using System.Collections.Generic;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Rising lava's paints, its model's import and Resources/LavaLook. Run again after the model is made anew.</summary>
    public static class LavaKit
    {
        const string Folder = "Assets/_Game/Art/Lava/";
        const string Model = Folder + "Lava.fbx";

        [MenuItem("Car Party/Maps/Build Lava Kit")]
        public static void Build()
        {
            const int concrete = 8, basalt = 12;
            var paints = new Dictionary<string, Material>();
            void Paint(string name, float r, float g, float b, float smoothness, float metallic = 0f, int ground = 0, float amount = 1f) =>
                paints["LV_" + name] = PieceKit.Paint($"{Folder}Lava_{name}.mat", new Color(r, g, b), smoothness, metallic, ground, amount);

            // the temple: a lighter, warmer stone on every level
            Paint("Ground1", 0.52f, 0.43f, 0.37f, 0.15f, 0f, concrete);
            Paint("Ground2", 0.48f, 0.4f, 0.34f, 0.15f, 0f, concrete);
            Paint("Low1", 0.64f, 0.51f, 0.38f, 0.15f, 0f, concrete);
            Paint("Low2", 0.6f, 0.47f, 0.35f, 0.15f, 0f, concrete);
            Paint("Mid1", 0.73f, 0.6f, 0.43f, 0.15f, 0f, concrete);
            Paint("Mid2", 0.69f, 0.56f, 0.4f, 0.15f, 0f, concrete);
            Paint("High1", 0.8f, 0.69f, 0.5f, 0.15f, 0f, concrete);
            Paint("High2", 0.76f, 0.65f, 0.47f, 0.15f, 0f, concrete);
            Paint("Joint", 0.42f, 0.34f, 0.28f, 0.1f);
            Paint("Ramp1", 0.6f, 0.57f, 0.54f, 0.15f, 0f, concrete);
            Paint("Ramp2", 0.55f, 0.53f, 0.5f, 0.15f, 0f, concrete);
            Paint("Edge", 0.9f, 0.86f, 0.77f, 0.2f, 0f, concrete, 0.6f);
            Paint("Inlay", 0.17f, 0.35f, 0.55f, 0.35f);
            Paint("Gold", 0.88f, 0.66f, 0.24f, 0.5f, 0.3f);
            Paint("Mask", 0.55f, 0.5f, 0.46f, 0.15f, 0f, concrete);
            Paint("MaskDark", 0.16f, 0.12f, 0.12f, 0.1f);
            Paint("Basalt1", 0.24f, 0.215f, 0.235f, 0.2f, 0f, basalt);
            Paint("Basalt2", 0.31f, 0.28f, 0.29f, 0.2f, 0f, basalt);
            Paint("Rail", 0.9f, 0.87f, 0.8f, 0.4f);

            // the crater's rock stays dark: no lava stands against its outside
            var rock = Own("Rock", "CarParty/Lava Climb Rock");
            rock.SetVector("_Axis", new Vector4(5000f, 300f, -1200f));
            rock.SetFloat("_LavaY", -10000f);
            var stream = Own("Stream", "CarParty/Tron Caldera Lava");
            stream.SetColor("_Hot", new Color(1f, 0.42f, 0.07f));
            stream.SetFloat("_Width", 2.2f);
            stream.SetFloat("_Flow", 3f);
            stream.SetFloat("_Glow", 1.7f);
            stream.SetFloat("_Scale", 1.8f);
            paints["LV_Rock"] = rock;
            paints["LV_Stream"] = stream;

            PieceKit.Import(Model, paints);
            PieceKit.Look<LavaLook>(Model);
            AssetDatabase.SaveAssets();
        }

        static Material Own(string name, string shader)
        {
            string path = $"{Folder}Lava_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find(shader)), path);
            m.shader = Shader.Find(shader);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

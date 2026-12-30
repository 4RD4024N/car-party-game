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
            const int earth = 3, concrete = 8, basalt = 12;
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

            // the burnt-out cars that come down on the climb
            Paint("Wreck0", 0.36f, 0.185f, 0.12f, 0.12f, 0f, earth, 0.8f);
            Paint("Wreck1", 0.17f, 0.29f, 0.29f, 0.12f, 0f, earth, 0.8f);
            Paint("Rust", 0.31f, 0.17f, 0.11f, 0.1f, 0f, earth, 0.8f);
            Paint("Soot", 0.075f, 0.07f, 0.07f, 0.08f);
            Paint("Bare", 0.31f, 0.29f, 0.28f, 0.3f, 0.2f);
            foreach (string name in new[] { "Wreck0", "Wreck1", "Rust", "Soot", "Bare" })
            {
                // soot run down them, and no shine round the outline
                paints["LV_" + name].SetFloat("_Rim", 0f);
                paints["LV_" + name].SetFloat("_Runs", 0.9f);
                paints["LV_" + name].SetFloat("_Mottle", 0.2f);
            }

            // the canyon's mine
            const int gravel = 5;
            Paint("Wood", 0.43f, 0.29f, 0.18f, 0.12f, 0f, earth, 0.5f);
            Paint("Iron", 0.2f, 0.175f, 0.17f, 0.3f, 0.3f, gravel, 0.4f);
            Paint("White", 0.93f, 0.9f, 0.82f, 0.25f);
            Paint("Red", 0.76f, 0.15f, 0.1f, 0.25f);
            Paint("Lamp", 1f, 0.78f, 0.4f, 0.3f);
            paints["LV_Lamp"].SetColor("_EmissionColor", new Color(3.4f, 1.7f, 0.5f));

            // the glacier's expedition
            const int tread = 11, brick = 0;
            Paint("Orange", 0.93f, 0.42f, 0.09f, 0.35f);
            Paint("Steel", 0.55f, 0.58f, 0.62f, 0.4f, 0.35f);
            Paint("Tyre", 0.12f, 0.12f, 0.13f, 0.15f);
            Paint("Glass", 0.12f, 0.2f, 0.28f, 0.8f);
            // the cavern
            Paint("Plate", 0.42f, 0.33f, 0.29f, 0.35f, 0.3f, tread);
            Crystal("Cyan", new Color(0.2f, 0.78f, 0.9f), new Color(0.01f, 0.1f, 0.26f), new Color(0.08f, 0.72f, 1f));
            Crystal("Magenta", new Color(0.86f, 0.3f, 0.78f), new Color(0.16f, 0.01f, 0.2f), new Color(0.95f, 0.13f, 0.72f));
            // the city
            Paint("Concrete", 0.6f, 0.585f, 0.57f, 0.12f, 0f, concrete);
            Paint("ConcreteDark", 0.36f, 0.355f, 0.37f, 0.12f, 0f, concrete);
            Paint("Brick", 0.55f, 0.27f, 0.2f, 0.1f, 0f, brick);
            Paint("Sandstone", 0.72f, 0.56f, 0.4f, 0.12f, 0f, concrete);
            Paint("GlassWall", 0.17f, 0.32f, 0.38f, 0.6f);
            Paint("Copper", 0.3f, 0.6f, 0.52f, 0.3f);
            Paint("Yellow", 0.95f, 0.7f, 0.12f, 0.3f);
            paints["LV_Net"] = Plain("Net", "CarParty/Lava Net");
            Paint("Far0", 0.11f, 0.105f, 0.165f, 0.05f);
            Paint("Far1", 0.145f, 0.125f, 0.18f, 0.05f);
            foreach (string name in new[] { "Concrete", "ConcreteDark", "Brick", "Sandstone" }) paints["LV_" + name].SetFloat("_Runs", 0.6f);
            foreach (string name in new[] { "Far0", "Far1", "Tyre" }) paints["LV_" + name].SetFloat("_Rim", 0f);
            void Crystal(string name, Color colour, Color deep, Color light)
            {
                var stone = Plain(name, "CarParty/Lava Crystal");
                stone.SetColor("_BaseColor", colour);
                stone.SetColor("_Deep", deep);
                stone.SetColor("_Light", light);
                paints["LV_" + name] = stone;
            }
            // the bridges' steel: snow on the glacier's, rust on the city's
            var deck = paints["LV_DeckIce"] = Plain("DeckIce", "CarParty/Lava Deck");
            deck.SetColor("_BaseColor", new Color(0.44f, 0.5f, 0.56f));
            deck.SetFloat("_Rust", 0.36f);
            deck.SetFloat("_Snow", 1f);
            deck = paints["LV_DeckCity"] = Plain("DeckCity", "CarParty/Lava Deck");
            deck.SetColor("_BaseColor", new Color(0.4f, 0.4f, 0.42f));
            deck.SetFloat("_Rust", 0.68f);
            paints["LV_Window"] = Plain("Window", "CarParty/Lava Window");
            paints["LV_Flame"] = Plain("Flame", "CarParty/Lava Fire");
            // the crater's rock stays dark: no lava stands against its outside
            var rock = Own("Rock", "CarParty/Lava Climb Rock");
            rock.SetVector("_Axis", new Vector4(5000f, 300f, -1200f));
            rock.SetFloat("_LavaY", -10000f);
            var stream = Plain("Stream", "CarParty/Lava Flow");
            stream.SetFloat("_Width", 2.35f);
            stream.SetFloat("_FallWidth", 2.35f);
            stream.SetFloat("_FallFlow", 7f);
            stream.SetFloat("_Scale", 1.8f);
            stream.SetFloat("_Torn", 0.2f);
            paints["LV_Rock"] = rock;
            paints["LV_Stream"] = stream;

            PieceKit.Import(Model, paints);
            var look = PieceKit.Look<LavaLook>(Model);
            look.road = Road();
            look.roads = new[] { look.road, CanyonRoad(), IceRoad(), CityRoad() };
            AssetDatabase.SaveAssets();
        }

        // the climb's road: the stunt course's asphalt as dark volcanic slate, ash blown to its sides
        static Material Road()
        {
            var road = Own("Road", "CarParty/Race Asphalt");
            road.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>(RoadLook.StuntRoad));
            road.SetFloat("_OnRoad", 0f);
            road.SetColor("_Color", new Color(0.235f, 0.23f, 0.255f));
            road.SetColor("_ColorAged", new Color(0.335f, 0.325f, 0.34f));
            road.SetColor("_PatchColor", new Color(0.17f, 0.165f, 0.185f));
            road.SetColor("_DustColor", new Color(0.33f, 0.28f, 0.27f));
            road.SetFloat("_Dust", 0.6f);
            road.SetFloat("_Patches", 0.15f);
            return road;
        }

        // the mine's road: sun-bleached asphalt, red sand over its sides
        static Material CanyonRoad()
        {
            var road = Own("RoadCanyon", "CarParty/Race Asphalt");
            road.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/TrackGen/Materials/Drift/M_Drift_Desert_Asphalt.mat"));
            road.SetColor("_DustColor", new Color(0.52f, 0.3f, 0.19f));
            road.SetFloat("_Dust", 0.9f);
            road.SetFloat("_Rubber", 0.5f);
            return road;
        }

        // cleared this morning: cold grey, snow blown back over its sides
        static Material IceRoad()
        {
            var road = Own("RoadIce", "CarParty/Race Asphalt");
            road.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>(RoadLook.StuntRoad));
            road.SetFloat("_OnRoad", 0f);
            road.SetColor("_Color", new Color(0.3f, 0.33f, 0.37f));
            road.SetColor("_ColorAged", new Color(0.4f, 0.43f, 0.47f));
            road.SetColor("_PatchColor", new Color(0.24f, 0.27f, 0.31f));
            road.SetColor("_DustColor", new Color(0.84f, 0.9f, 0.96f));
            road.SetFloat("_Dust", 1f);
            road.SetFloat("_Patches", 0.2f);
            return road;
        }

        // the city's highway: dark, much mended, soot at its sides
        static Material CityRoad()
        {
            var road = Own("RoadCity", "CarParty/Race Asphalt");
            road.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/TrackGen/Materials/Drift/M_Drift_Port_Asphalt.mat"));
            road.SetColor("_Color", new Color(0.27f, 0.27f, 0.285f));
            road.SetColor("_ColorAged", new Color(0.36f, 0.355f, 0.365f));
            road.SetColor("_DustColor", new Color(0.24f, 0.21f, 0.2f));
            road.SetFloat("_Rubber", 0.35f);
            return road;
        }

        // as its shader has it, whatever the file kept from before
        static Material Plain(string name, string shader)
        {
            var m = Own(name, shader);
            var fresh = new Material(m.shader);
            m.CopyPropertiesFromMaterial(fresh);
            Object.DestroyImmediate(fresh);
            return m;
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

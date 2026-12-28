using CarParty.Fx;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>The sumo's maps in the order they are played: each one's plan, light and water.</summary>
    public static partial class PrototypeBuilder
    {
        static readonly SumoPlan[] SumoPlans =
        {
            new()
            {
                scene = "Map_Sumo_Ice", id = "ice-hole", style = SkyStyle.Day, sun = new Vector3(22f, 118f, 0f), sunColour = Hue("FFE3C2"), sunPower = 1.35f,
                fog = Hue("B4CBDC"), haze = 0.0022f, sky = Hue("4C86BD"), above = Hue("7FA6CB"), side = Hue("C2CED8"), under = Hue("62798B"),
                shallow = Hue("2C6E8C"), deep = Hue("0C3148"), clarity = 1.0f, ripple = 0.12f, foam = 0.1f,
            },
            new()
            {
                scene = "Map_Sumo_Paddock", id = "paddock", style = SkyStyle.Day, sun = new Vector3(34f, -48f, 0f), sunColour = Hue("FFEBCB"), sunPower = 1.5f,
                fog = Hue("B7CBD6"), haze = 0.0016f, sky = Hue("3F86CE"), above = Hue("7FA6D0"), side = Hue("C4CDBB"), under = Hue("4F5F41"),
                shallow = Hue("4C8A8A"), deep = Hue("17424C"), clarity = 1.3f, ripple = 0.16f, foam = 0.12f,
            },
            new()
            {
                scene = "Map_Sumo_Dock", id = "container-dock", style = SkyStyle.Day, sun = new Vector3(27f, 214f, 0f), sunColour = Hue("FFE2BC"), sunPower = 1.55f,
                fog = Hue("B9C6CC"), haze = 0.0018f, sky = Hue("4B87BE"), above = Hue("8FA9BE"), side = Hue("C4C6BF"), under = Hue("50585A"),
                shallow = Hue("2F6B78"), deep = Hue("0F3247"), clarity = 1.0f, ripple = 0.26f, foam = 0.12f,
            },
            new()
            {
                scene = "Map_Sumo_Cove", id = "black-cove", style = SkyStyle.Day, sun = new Vector3(40f, -122f, 0f), sunColour = Hue("FFF0D2"), sunPower = 1.45f,
                fog = Hue("AACBD3"), haze = 0.0015f, sky = Hue("2F85CC"), above = Hue("74A8CF"), side = Hue("C0CDBE"), under = Hue("3F4B3A"),
                shallow = Hue("2FA8A8"), deep = Hue("0A4F68"), clarity = 2.4f, ripple = 0.24f, foam = 0.35f,
            },
            new()
            {
                scene = "Map_Sumo_Canyon", id = "red-canyon", style = SkyStyle.Day, sun = new Vector3(30f, 38f, 0f), sunColour = Hue("FFE0B4"), sunPower = 1.5f,
                fog = Hue("D3B79A"), haze = 0.0018f, sky = Hue("4A86BE"), above = Hue("86A4C4"), side = Hue("CDAE8C"), under = Hue("6B4636"),
                shallow = Hue("4F9C92"), deep = Hue("1C5358"), clarity = 1.5f, ripple = 0.1f, foam = 0.08f,
            },
            new()
            {
                scene = "Map_Sumo_RoofPark", id = "roof-parking", style = SkyStyle.GoldenHour, sun = new Vector3(20f, -62f, 0f), sunColour = Hue("FFD3A4"), sunPower = 1.5f,
                fog = Hue("C6BCAE"), haze = 0.0022f, sky = Hue("5F86B4"), above = Hue("98A5AF"), side = Hue("C6BAA6"), under = Hue("4C4F55"),
                shallow = Hue("4FB3D6"), deep = Hue("15567F"), clarity = 1.6f, ripple = 0.16f, foam = 0.1f,
            },
        };
    }
}

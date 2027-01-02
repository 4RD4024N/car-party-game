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
                scene = "Map_Sumo_Tower", id = "skyscraper", style = SkyStyle.GoldenHour, sun = new Vector3(21f, -128f, 0f), sunColour = Hue("FFD9AE"), sunPower = 1.7f,
                fog = Hue("B4BCCB"), haze = 0.0013f, sky = Hue("4377B8"), above = Hue("8AA4C8"), side = Hue("B7B9BF"), under = Hue("4A505E"),
                shallow = Hue("4B7F92"), deep = Hue("1C4258"), clarity = 1.2f, ripple = 0.2f, foam = 0.05f,
            },
            new()
            {
                scene = "Map_Sumo_Carrier", id = "carrier", style = SkyStyle.Day, sun = new Vector3(24f, 64f, 0f), sunColour = Hue("FFE2BC"), sunPower = 1.65f,
                fog = Hue("A2C8E4"), haze = 0.0013f, sky = Hue("3F84C6"), above = Hue("8FA9BF"), side = Hue("B2BBBE"), under = Hue("44525A"),
                shallow = Hue("1E8DB0"), deep = Hue("05466F"), clarity = 1f, ripple = 0.5f, foam = 0.6f, wave = 1.5f,
            },
            new()
            {
                scene = "Map_Sumo_Volcano", id = "volcano", rim = 0.15f, style = SkyStyle.Dusk, sun = new Vector3(17f, 148f, 0f), sunColour = Hue("FFCB9C"), sunPower = 1.5f,
                fog = Hue("A8684A"), haze = 0.0023f, sky = Hue("5C4658"), above = Hue("A4928E"), side = Hue("B07A5C"), under = Hue("B4532A"),
                shallow = Hue("4C8A8A"), deep = Hue("17424C"),
            },
            new()
            {
                scene = "Map_Sumo_Viaduct", id = "viaduct", style = SkyStyle.Day, sun = new Vector3(33f, -52f, 0f), sunColour = Hue("FFEAC9"), sunPower = 1.55f,
                fog = Hue("B9CCDA"), haze = 0.0024f, sky = Hue("3F7DBE"), above = Hue("86A8C8"), side = Hue("B8C4C2"), under = Hue("4E5C54"),
                shallow = Hue("4E9A9C"), deep = Hue("1A5560"), clarity = 1.4f, ripple = 0.35f, foam = 0.5f,
            },
            new()
            {
                scene = "Map_Sumo_Dam", id = "dam", style = SkyStyle.Day, sun = new Vector3(38f, 28f, 0f), sunColour = Hue("FFF0D6"), sunPower = 1.6f,
                fog = Hue("BCCBD0"), haze = 0.0016f, sky = Hue("3B82C6"), above = Hue("84AACC"), side = Hue("C2C0B2"), under = Hue("5E5A4C"),
                shallow = Hue("2F8C92"), deep = Hue("0C4654"), clarity = 1.8f, ripple = 0.3f, foam = 0.3f, runs = 0.9f,
            },
            new()
            {
                scene = "Map_Sumo_Launch", id = "launchpad", style = SkyStyle.Night, sun = new Vector3(42f, -40f, 0f), sunColour = Hue("A9C0EE"), sunPower = 0.75f,
                fog = Hue("1D2A40"), haze = 0.0020f, sky = Hue("0E1B33"), above = Hue("3A4C6E"), side = Hue("36435C"), under = Hue("20283A"),
                shallow = Hue("17405A"), deep = Hue("061523"), clarity = 0.8f, ripple = 0.45f, foam = 0.4f, wave = 1.1f,
            },
        };
    }
}

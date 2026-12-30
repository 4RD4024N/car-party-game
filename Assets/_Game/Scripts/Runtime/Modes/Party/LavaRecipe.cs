using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>What <see cref="LavaTrack"/> can put on a straight.</summary>
    public enum LavaEvent
    {
        /// <summary>One car wide.</summary>
        Slim,
        /// <summary>The road parts round a ridge of rock and meets again; further up one of the two ways has a gap in it.</summary>
        Fork,
        /// <summary>Lava through most of the road: over it off the ramp, or by the way left beside it.</summary>
        Fissure,
        /// <summary>A timber bridge whose sides give way as the lava comes near.</summary>
        Bridge,
        Tunnel,
    }

    /// <summary>A map of the endless kind as <see cref="LavaTrack"/> makes it: how its road runs, what is on it, what stands beside it and how it looks.
    /// A new map is a new recipe, its models and its light. Lengths in metres.</summary>
    public sealed class LavaRecipe
    {
        public string name;

        // ---- the road: from the start's figure to the one at HardAt
        public float hardAt = 2600f;
        public Vector2 half = new(6.2f, 5f);
        public Vector2 straight = new(60f, 130f), straightHard = new(52f, 100f);
        /// <summary>Degrees a corner turns and its radius: gentle to sharp.</summary>
        public Vector2 turn = new(35f, 95f), radius = new(34f, 75f);
        /// <summary>The road never turns further than this off the map's way, so it cannot run into itself.</summary>
        public float swing = 55f;
        public float lean = 9f;

        // ---- what is on it
        public float firstEvent = 230f;
        /// <summary>The share of straights with something on them.</summary>
        public Vector2 busy = new(0.55f, 0.9f);
        /// <summary>How often each <see cref="LavaEvent"/> is drawn, in their order.</summary>
        public float[] events = { 1f, 1.2f, 1.1f, 1f, 0.8f };
        /// <summary>Wrecks among what falls; the rest is rock.</summary>
        public float wrecks = 0.25f;

        // ---- beside it
        /// <summary>The share of roadside that is a drop to the lava river, not a wall; and of that, the share without a railing.</summary>
        public float open = 0.5f, bare = 0.35f;
        public float wallHigh = 1f;
        public Color rock = new(0.4f, 0.15f, 0.085f), rockLight = new(0.54f, 0.26f, 0.145f), rockDark = new(0.22f, 0.085f, 0.065f);
        public Color layer = new(0.74f, 0.45f, 0.27f, 0.8f);
        public Color ledge = new(0.42f, 0.24f, 0.16f);

        // ---- the light
        public Vector3 sun = new(38f, 40f, 0f);
        public Color sunColour = new(1f, 0.84f, 0.66f), fog = new(0.62f, 0.4f, 0.3f), sky = new(0.3f, 0.34f, 0.46f);
        public float sunPower = 1.7f, fogThick = 0.0022f;
        public Color skyLight = new(0.62f, 0.62f, 0.7f), sideLight = new(0.7f, 0.52f, 0.43f), groundLight = new(0.46f, 0.2f, 0.11f);
        public Fx.SkyStyle style = Fx.SkyStyle.GoldenHour;

        /// <summary>A light of its own on what faces the mouth of a cave or a fire below; see DriftAtmosphere.Glow.</summary>
        public float glow = 1f;

        // ---- the ground beside the road from its edge out: metres out and up, as many rows in both. The last row is the outside, down into the lava
        /// <summary>A wall in three steps with a flat rim.</summary>
        public Vector2[] wall = { new(0f, 0f), new(0.5f, 2.6f), new(1.2f, 5.6f), new(3.4f, 6.4f), new(4.1f, 11f), new(5.3f, 15.5f), new(9.2f, 16.6f), new(10.2f, 22f), new(12f, 26.5f), new(22f, 28f), new(46f, 23f), new(56f, -34f) };
        /// <summary>A drop to the river (rows 4 and 5 are its banks) and the far side of it.</summary>
        public Vector2[] drop = { new(0f, -0.04f), new(0.4f, -5f), new(1.3f, -12f), new(2.6f, -19f), new(4.6f, -25f), new(26f, -25f), new(30f, -14f), new(31.5f, -3f), new(35f, 7f), new(39f, 19f), new(62f, 22f), new(72f, -34f) };
        /// <summary>How far the rock stands in and out (1: as in the canyon), and whether walls are higher here and lower there.</summary>
        public float rough = 1f;
        public bool wallVaries = true;
        /// <summary>Streets between towers, not rock: the lava runs on both sides all the way and the ground keeps its shape where there is little room.</summary>
        public bool streets;
        /// <summary>Lava coming down over the far bank: the share of places it can.</summary>
        public float falls;
        /// <summary>Legs of 120 m standing over the highest car: fewer where bends and towers hide the far ones.</summary>
        public int ahead = 6;

        // ---- its models (Resources/LavaLook), and the paints they wear besides rock, white, red and the falls' lava. The first two paint the bridges: boards, and the dark under them
        public string[] paints = { "Wood", "Iron", "Lamp" };
        public string frame = "Frame", trestle = "Trestle", deck = "Deck", deckSurface = "Wood", backdrop = "Peaks", road = "RoadCanyon", ground;
        public float backdropScale = 1.6f;
        /// <summary>On the wall's ledge and on the rim.</summary>
        public string[] stands = { "Hoodoo0", "Hoodoo1" };
        public bool onLedge = true;
        /// <summary>Out of the rock whichever way it faces; under the rows <see cref="lip"/>; at the foot of a wall, their backs in it; now and then on the rim.</summary>
        public string[] grown = { }, hung = { }, foot = { }, camps = { };
        public float grows = 0.6f;
        public int lip = 6;
        /// <summary>By the way into a tunnel, up on the rim.</summary>
        public string landmark = "Headframe";
        /// <summary>Beside streets: the towers, what a tunnel is (24 m of it), and the lamps.</summary>
        public string[] towers = { };
        public string gate, lamp;
        /// <summary>Over the end of the wall that parts a street.</summary>
        public string nose;
        /// <summary>Its rock stands in basalt columns.</summary>
        public bool columns;

        public IEnumerable<string> Models
        {
            get
            {
                foreach (var some in new[] { stands, grown, hung, foot, camps, towers, new[] { frame, trestle, landmark, gate, lamp, nose, "BoardL", "BoardR" } })
                    foreach (string one in some)
                        if (one != null) yield return one;
            }
        }

        /// <summary>An old mining road up a red canyon, a river of lava below it.</summary>
        public static readonly LavaRecipe Canyon = new() { name = "canyon" };

        /// <summary>A glacier with a volcano under it: wide, fast bends between cliffs of ice, an expedition's camps on them.</summary>
        public static readonly LavaRecipe Glacier = new()
        {
            name = "glacier",
            half = new(6.6f, 5.2f), straight = new(70f, 150f), straightHard = new(60f, 115f), turn = new(30f, 80f), radius = new(42f, 95f), lean = 8f,
            events = new[] { 0.8f, 1f, 1.4f, 1.1f, 1f }, open = 0.58f, bare = 0.42f, wrecks = 0.15f,
            wall = new Vector2[] { new(0f, 0f), new(0.25f, 3.2f), new(0.6f, 7.4f), new(1.1f, 11.8f), new(0.7f, 15.2f), new(0.9f, 17.2f), new(5.5f, 18f), new(6.4f, 23f), new(7.2f, 27.5f), new(20f, 29.5f), new(46f, 25f), new(56f, -34f) },
            drop = new Vector2[] { new(0f, -0.04f), new(0.3f, -4.5f), new(1f, -11f), new(2.2f, -19f), new(4.2f, -25f), new(27f, -25f), new(29.5f, -13f), new(29f, 1f), new(31.5f, 3f), new(33f, 16f), new(60f, 19f), new(72f, -34f) },
            rough = 0.8f,
            rock = new(0.2f, 0.47f, 0.66f), rockLight = new(0.5f, 0.75f, 0.86f), rockDark = new(0.07f, 0.25f, 0.46f), layer = new(0.09f, 0.32f, 0.55f, 0.55f), ledge = new(0.86f, 0.92f, 0.98f),
            sun = new(34f, 130f, 0f), sunColour = new(1f, 0.93f, 0.84f), sunPower = 1.6f, fog = new(0.66f, 0.77f, 0.86f), fogThick = 0.002f, sky = new(0.42f, 0.62f, 0.85f),
            skyLight = new(0.66f, 0.76f, 0.9f), sideLight = new(0.56f, 0.68f, 0.82f), groundLight = new(0.42f, 0.4f, 0.42f), style = Fx.SkyStyle.Day,
            paints = new[] { "DeckIce", "Tyre", "Lamp", "Orange", "Glass", "Steel" }, frame = "IceFrame", trestle = "IceTrestle", deck = "IceDeck", deckSurface = "Metal", backdrop = "IcePeaks", backdropScale = 1.7f, road = "RoadIce",
            stands = new[] { "Serac0", "Serac1", "Serac2" }, onLedge = false, hung = new[] { "Icicles0", "Icicles1" }, lip = 5, camps = new[] { "Snowcat", "Camp" }, landmark = "Station",
        };

        /// <summary>Inside the volcano: a narrow, twisting way through a hollow mountain, crystals for its light.</summary>
        public static readonly LavaRecipe Cavern = new()
        {
            name = "cavern",
            half = new(6f, 4.9f), straight = new(56f, 105f), straightHard = new(52f, 88f), turn = new(45f, 100f), radius = new(32f, 60f), swing = 58f, lean = 10f,
            events = new[] { 1.2f, 1f, 1f, 1.4f, 0.6f }, open = 0.62f, bare = 0.4f, wrecks = 0.08f,
            wall = new Vector2[] { new(0f, 0f), new(1f, 3.4f), new(1.8f, 7.5f), new(2.2f, 12f), new(1.6f, 17f), new(-0.4f, 21.5f), new(-1.6f, 24.5f), new(1.5f, 29f), new(5f, 32f), new(20f, 34f), new(46f, 29f), new(56f, -34f) },
            drop = new Vector2[] { new(0f, -0.04f), new(0.6f, -5f), new(1.8f, -12f), new(3f, -19f), new(5f, -25f), new(27f, -25f), new(31f, -11f), new(31.5f, 5f), new(28f, 15f), new(25f, 20f), new(33f, 27f), new(72f, -34f) },
            rough = 1.2f, falls = 0.5f, columns = true,
            rock = new(0.15f, 0.144f, 0.155f), rockLight = new(0.27f, 0.255f, 0.26f), rockDark = new(0.07f, 0.067f, 0.077f), layer = new(0f, 0f, 0f, 0f), ledge = new(0.18f, 0.165f, 0.165f),
            sun = new(62f, 60f, 0f), sunColour = new(1f, 0.7f, 0.5f), sunPower = 1.1f, fog = new(0.19f, 0.08f, 0.05f), fogThick = 0.0021f, sky = new(0.19f, 0.085f, 0.06f),
            skyLight = new(0.72f, 0.74f, 0.8f), sideLight = new(0.74f, 0.63f, 0.58f), groundLight = new(0.85f, 0.38f, 0.17f), style = Fx.SkyStyle.Dusk,
            paints = new[] { "Plate", "Iron", "Cyan", "Magenta" }, frame = "CaveFrame", trestle = "CaveTrestle", deck = "CaveDeck", deckSurface = "Metal", backdrop = "CaveShell", backdropScale = 1f, road = "Road",
            stands = new[] { "CrystalA", "Pipes1", "CrystalB" }, onLedge = false, grown = new[] { "CrystalA", "CrystalB", "CrystalC", "CrystalC" }, grows = 0.75f, hung = new[] { "Stalactite0", "Stalactite1" }, lip = 6,
            foot = new[] { "CrystalC", "CrystalB", "CrystalC" }, landmark = "Geode",
        };

        /// <summary>A highway on stilts between burning towers, lava in the streets under it: long straights and street corners.</summary>
        public static readonly LavaRecipe City = new()
        {
            name = "city",
            half = new(6.4f, 5.2f), straight = new(80f, 150f), straightHard = new(66f, 120f), turn = new(45f, 88f), radius = new(34f, 56f), swing = 50f, lean = 6f,
            events = new[] { 0.7f, 1.2f, 1.4f, 0.9f, 1f }, open = 0.5f, bare = 0.3f, wrecks = 0.6f,
            wall = new Vector2[] { new(0f, 0f), new(0.12f, 0.95f), new(0.5f, 1.05f), new(0.55f, -1.4f), new(0.7f, -25f), new(26f, -25f), new(26.4f, -24.2f), new(27f, -24.2f), new(28f, -24.2f), new(29f, -24.2f), new(30f, -24.2f), new(31f, -34f) },
            drop = new Vector2[] { new(0f, -0.04f), new(0.12f, -0.1f), new(0.5f, -0.5f), new(0.55f, -1.4f), new(0.7f, -25f), new(26f, -25f), new(26.4f, -24.2f), new(27f, -24.2f), new(28f, -24.2f), new(29f, -24.2f), new(30f, -24.2f), new(31f, -34f) },
            rough = 0f, wallVaries = false, streets = true, ahead = 5, ground = "Concrete",
            rock = new(0.5f, 0.48f, 0.46f), rockLight = new(0.58f, 0.56f, 0.53f), rockDark = new(0.36f, 0.34f, 0.34f), layer = new(0f, 0f, 0f, 0f), ledge = new(0.5f, 0.48f, 0.46f),
            sun = new(30f, 65f, 0f), sunColour = new(1f, 0.8f, 0.7f), sunPower = 1.3f, fog = new(0.3f, 0.12f, 0.1f), fogThick = 0.0019f, sky = new(0.1f, 0.09f, 0.2f),
            skyLight = new(0.72f, 0.71f, 0.74f), sideLight = new(0.78f, 0.58f, 0.52f), groundLight = new(0.8f, 0.36f, 0.15f), style = Fx.SkyStyle.Dusk,
            paints = new[]
            {
                "DeckCity", "Iron", "Lamp", "Steel", "Concrete", "ConcreteDark", "Brick", "Sandstone", "GlassWall", "Copper", "Yellow", "Net", "Window", "Flame",
            },
            frame = null, trestle = "CityTrestle", deck = "CityDeck", deckSurface = "Metal", backdrop = "Skyline", backdropScale = 1.1f, road = "RoadCity",
            stands = new string[0], landmark = null, towers = new[] { "Tower0", "Tower1", "Tower2", "Tower3", "Tower4" }, gate = "Gate", lamp = "CityLamp", nose = "CityNose",
        };

        /// <summary>By their number on the ballot: new ones at the end.</summary>
        public static readonly LavaRecipe[] All = { Canyon, Glacier, Cavern, City };
    }
}

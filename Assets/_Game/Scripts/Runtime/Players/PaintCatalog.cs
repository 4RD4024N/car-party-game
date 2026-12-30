using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>The paint catalogue's chapters, in the order the garage shows them.</summary>
    public enum PaintFamily : byte { Red, Orange, Yellow, Green, Teal, Blue, Purple, Pink, Brown, White, Grey, Black }

    /// <summary>One paint of the catalogue; its name is the text color.N.</summary>
    public readonly struct Paint
    {
        public readonly PaintFamily Family;
        public readonly int Number;
        public readonly Color Color;

        public Paint(PaintFamily family, int number, Color color)
        {
            Family = family;
            Number = number;
            Color = color;
        }

        /// <summary>The game's own paint code: the family's letter and the paint's place in it (R04).</summary>
        public string Code => PaintCatalog.Letters[(int)Family] + Number.ToString("00");

        /// <summary>The colour as designers write it (#B8121A).</summary>
        public string Hex => "#" + ColorUtility.ToHtmlStringRGB(Color);
    }

    /// <summary>Every garage paint. A paint's index is what saves, presets and the network carry (an sbyte: at most 127 paints), so new ones
    /// go at the end; where it stands in the garage comes from its family and number.</summary>
    public static class PaintCatalog
    {
        public const string Letters = "ROYGTBVPNWSK";

        // the eight room colours, the eight opened by levels (Progression.Unlocks), then the open ones
        public static readonly Paint[] Paints =
        {
            new(PaintFamily.Red, 3, NetworkPlayer.SlotColors[0]), // 0 Red
            new(PaintFamily.Blue, 2, NetworkPlayer.SlotColors[1]), // 1 Sky Blue
            new(PaintFamily.Yellow, 3, NetworkPlayer.SlotColors[2]), // 2 Yellow
            new(PaintFamily.Green, 7, NetworkPlayer.SlotColors[3]), // 3 Green
            new(PaintFamily.Purple, 5, NetworkPlayer.SlotColors[4]), // 4 Plum
            new(PaintFamily.Orange, 3, NetworkPlayer.SlotColors[5]), // 5 Orange
            new(PaintFamily.Teal, 5, NetworkPlayer.SlotColors[6]), // 6 Teal
            new(PaintFamily.White, 3, NetworkPlayer.SlotColors[7]), // 7 Pearl White
            new(PaintFamily.Blue, 12, new Color(0.086f, 0.118f, 0.180f)), // 8 Midnight Navy
            new(PaintFamily.Purple, 3, new Color(0.460f, 0.220f, 0.840f)), // 9 Purple
            new(PaintFamily.Pink, 3, new Color(0.980f, 0.360f, 0.620f)), // 10 Pink
            new(PaintFamily.Red, 6, new Color(0.660f, 0.050f, 0.220f)), // 11 Carmine
            new(PaintFamily.Blue, 6, new Color(0.070f, 0.240f, 0.780f)), // 12 Cobalt
            new(PaintFamily.Green, 6, new Color(0.000f, 0.600f, 0.400f)), // 13 Emerald
            new(PaintFamily.Green, 3, new Color(0.620f, 0.950f, 0.100f)), // 14 Lime
            new(PaintFamily.Yellow, 5, new Color(0.880f, 0.660f, 0.120f)), // 15 Gold
            new(PaintFamily.Red, 1, Hex(0xF0503F)), // 16 Coral
            new(PaintFamily.Red, 2, Hex(0xF22A12)), // 17 Flame
            new(PaintFamily.Red, 4, Hex(0xB8121A)), // 18 Classic Red
            new(PaintFamily.Red, 5, Hex(0xCB1236)), // 19 Cherry
            new(PaintFamily.Red, 7, Hex(0x960F1B)), // 20 Pomegranate
            new(PaintFamily.Red, 8, Hex(0xA63A26)), // 21 Brick
            new(PaintFamily.Red, 9, Hex(0x760E18)), // 22 Velvet
            new(PaintFamily.Red, 10, Hex(0x6E0A2E)), // 23 Morello
            new(PaintFamily.Red, 11, Hex(0x56101F)), // 24 Wine
            new(PaintFamily.Red, 12, Hex(0x3D0C14)), // 25 Burgundy
            new(PaintFamily.Orange, 1, Hex(0xFFB067)), // 26 Apricot
            new(PaintFamily.Orange, 2, Hex(0xFF9420)), // 27 Tangerine
            new(PaintFamily.Orange, 4, Hex(0xE8480C)), // 28 Lava
            new(PaintFamily.Orange, 5, Hex(0xC24F12)), // 29 Burnt Orange
            new(PaintFamily.Orange, 6, Hex(0xA65A34)), // 30 Copper
            new(PaintFamily.Yellow, 1, Hex(0xF7E77A)), // 31 Lemonade
            new(PaintFamily.Yellow, 2, Hex(0xE6F50C)), // 32 Neon Yellow
            new(PaintFamily.Yellow, 4, Hex(0xFFAE00)), // 33 Saffron
            new(PaintFamily.Yellow, 6, Hex(0xAD8218)), // 34 Mustard
            new(PaintFamily.Green, 1, Hex(0xB7D69A)), // 35 Pistachio
            new(PaintFamily.Green, 2, Hex(0x9FE0C0)), // 36 Mint
            new(PaintFamily.Green, 4, Hex(0x5CB82A)), // 37 Apple
            new(PaintFamily.Green, 5, Hex(0x2FA84A)), // 38 Grass
            new(PaintFamily.Green, 8, Hex(0x8A9A7B)), // 39 Sage
            new(PaintFamily.Green, 9, Hex(0x6B6B2A)), // 40 Olive
            new(PaintFamily.Green, 10, Hex(0x4A5138)), // 41 Army Green
            new(PaintFamily.Green, 11, Hex(0x0A4A2C)), // 42 Racing Green
            new(PaintFamily.Green, 12, Hex(0x12301F)), // 43 Pine
            new(PaintFamily.Teal, 1, Hex(0x8FE3DC)), // 44 Aqua
            new(PaintFamily.Teal, 2, Hex(0x1CC7C1)), // 45 Turquoise
            new(PaintFamily.Teal, 3, Hex(0x00B8E0)), // 46 Cyan
            new(PaintFamily.Teal, 4, Hex(0x0C9A94)), // 47 Lagoon
            new(PaintFamily.Teal, 6, Hex(0x0B4F5C)), // 48 Deep Teal
            new(PaintFamily.Blue, 1, Hex(0xBFDDEE)), // 49 Ice Blue
            new(PaintFamily.Blue, 3, Hex(0x2F97E8)), // 50 Riviera
            new(PaintFamily.Blue, 4, Hex(0x0A66FF)), // 51 Electric Blue
            new(PaintFamily.Blue, 5, Hex(0x1B5FB8)), // 52 Blue
            new(PaintFamily.Blue, 7, Hex(0x0E2F8F)), // 53 Sapphire
            new(PaintFamily.Blue, 8, Hex(0x5B7C9A)), // 54 Steel Blue
            new(PaintFamily.Blue, 9, Hex(0x3E5C86)), // 55 Denim
            new(PaintFamily.Blue, 10, Hex(0x34485C)), // 56 Storm
            new(PaintFamily.Blue, 11, Hex(0x14245A)), // 57 Navy
            new(PaintFamily.Purple, 1, Hex(0xC9B2E8)), // 58 Lilac
            new(PaintFamily.Purple, 2, Hex(0x9C86D6)), // 59 Lavender
            new(PaintFamily.Purple, 4, Hex(0x5A1FA0)), // 60 Violet
            new(PaintFamily.Purple, 6, Hex(0x35153F)), // 61 Aubergine
            new(PaintFamily.Pink, 1, Hex(0xF3C6CF)), // 62 Powder
            new(PaintFamily.Pink, 2, Hex(0xFF9CC2)), // 63 Candy Pink
            new(PaintFamily.Pink, 4, Hex(0xE0218A)), // 64 Fuchsia
            new(PaintFamily.Pink, 5, Hex(0xB5677A)), // 65 Dusty Rose
            new(PaintFamily.Pink, 6, Hex(0xB01358)), // 66 Raspberry
            new(PaintFamily.Brown, 1, Hex(0xD9C7A3)), // 67 Champagne
            new(PaintFamily.Brown, 2, Hex(0xC4A574)), // 68 Sand
            new(PaintFamily.Brown, 3, Hex(0xA8703A)), // 69 Caramel
            new(PaintFamily.Brown, 4, Hex(0x7D5B34)), // 70 Bronze
            new(PaintFamily.Brown, 5, Hex(0x5A3A24)), // 71 Coffee
            new(PaintFamily.Brown, 6, Hex(0x2F1E17)), // 72 Dark Chocolate
            new(PaintFamily.White, 1, Hex(0xFAFAFA)), // 73 Snow White
            new(PaintFamily.White, 2, Hex(0xE3ECF2)), // 74 Ice White
            new(PaintFamily.White, 4, Hex(0xF5E8C4)), // 75 Cream
            new(PaintFamily.White, 5, Hex(0xE3D6BE)), // 76 Ivory
            new(PaintFamily.White, 6, Hex(0xD8D7CF)), // 77 Chalk
            new(PaintFamily.Grey, 1, Hex(0xCDD0D3)), // 78 Platinum
            new(PaintFamily.Grey, 2, Hex(0xB7BCC2)), // 79 Silver
            new(PaintFamily.Grey, 3, Hex(0xA8ABA9)), // 80 Fog
            new(PaintFamily.Grey, 4, Hex(0xA69F92)), // 81 Stone
            new(PaintFamily.Grey, 5, Hex(0x8F918E)), // 82 Cement
            new(PaintFamily.Grey, 6, Hex(0x7C868F)), // 83 Steel
            new(PaintFamily.Grey, 7, Hex(0x7D766C)), // 84 Titanium
            new(PaintFamily.Grey, 8, Hex(0x676B6F)), // 85 Lead
            new(PaintFamily.Grey, 9, Hex(0x55606B)), // 86 Slate
            new(PaintFamily.Grey, 10, Hex(0x4B4D50)), // 87 Smoke
            new(PaintFamily.Grey, 11, Hex(0x3A4047)), // 88 Gunmetal
            new(PaintFamily.Grey, 12, Hex(0x2B2E31)), // 89 Anthracite
            new(PaintFamily.Black, 1, Hex(0x050506)), // 90 Pitch Black
            new(PaintFamily.Black, 2, Hex(0x1A1B1D)), // 91 Carbon
            new(PaintFamily.Black, 3, Hex(0x241F1B)), // 92 Charcoal
            new(PaintFamily.Black, 4, Hex(0x1D1428)), // 93 Obsidian
            new(PaintFamily.Black, 5, Hex(0x0A1420)), // 94 Raven
            new(PaintFamily.Black, 6, Hex(0x131C14)), // 95 Black Forest
        };

        /// <summary>The paints' colours by index.</summary>
        public static readonly Color[] Colors = System.Array.ConvertAll(Paints, p => p.Color);

        /// <summary>The paints' indices as the garage lists them: by family, then by number.</summary>
        public static readonly int[] Order = InOrder();

        public static int Count => Paints.Length;

        public static string FamilyKey(PaintFamily family) => "paint.family." + (int)family;

        static int[] InOrder()
        {
            var order = new List<int>(Paints.Length);
            for (int i = 0; i < Paints.Length; i++) order.Add(i);
            order.Sort((a, b) => (Paints[a].Family, Paints[a].Number).CompareTo((Paints[b].Family, Paints[b].Number)));
            return order.ToArray();
        }

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}

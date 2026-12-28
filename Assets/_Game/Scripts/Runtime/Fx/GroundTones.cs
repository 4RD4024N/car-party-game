using System.Collections.Generic;
using UnityEngine;
using static CarParty.Fx.GroundSets.Kind;

namespace CarParty.Fx
{
    /// <summary>
    /// What a map's colours stand for where the shared palette says something else: the palette's brown is planks on a pier and the dirt of a
    /// derby, its white is plastic and the snow of a mountain. By map, for level faces only unless said otherwise; MapSets.hlsl (MapGroundOf)
    /// draws them on that ground's texture set, in another colour where the map's light burns theirs white. Keep leaves one drawn as it was. A map not named here takes its palette as it is. Looks only: how a car drives is the surface tag's.
    /// </summary>
    public static class GroundTones
    {
        const int Most = 12; // _MapGroundTones in MapSets.hlsl

        readonly struct Tone
        {
            public readonly Color colour;
            public readonly Color tint;
            public readonly float code;

            public Tone(string hex, int kind, bool standing, string shown)
            {
                ColorUtility.TryParseHtmlString("#" + hex, out colour);
                tint = Color.white;
                if (shown != null && ColorUtility.TryParseHtmlString("#" + shown, out var to))
                {
                    Color a = colour.linear, b = to.linear;
                    tint = new Color(b.r / Mathf.Max(a.r, 0.001f), b.g / Mathf.Max(a.g, 0.001f), b.b / Mathf.Max(a.b, 0.001f));
                }
                code = kind + (standing ? 100 : 0);
            }
        }

        static Tone Level(string hex, GroundSets.Kind kind, string shown = null) => new(hex, (int)kind, false, shown);

        static Tone All(string hex, GroundSets.Kind kind, string shown = null) => new(hex, (int)kind, true, shown);

        static Tone Keep(string hex) => new(hex, -2, true, null); // MAPSET_KEEP

        static readonly Dictionary<string, Tone[]> Maps = new()
        {
            ["Map_Ctf_Forest"] = new[] { Level("8D8770", Earth), Level("B5A784", Earth), All("7C828A", Cliff), All("F2F2ED", Dune), Level("575246", Earth), Level("6F6A5C", Earth) },
            ["Map_Football_Fjord"] = new[] { Level("F2F2ED", Dune), Level("F4ECD8", Dune), Level("F0ECE0", Dune) },
            ["Map_Football_Volcano"] = new[] { All("2A2826", Cliff), All("3A3836", Cliff) },
            ["Map_Paint_IceLake"] = new[] { All("F2F2ED", Dune), All("EDEDEB", Dune), All("EFEFEA", Dune) },
            ["Map_Paint_Tulip"] = new[] { Level("5F3E22", Earth) },
            ["Map_Park_Airport"] = new[] { Level("6A6640", Turf), Level("4D3B2C", Earth) },
            ["Map_Park_Stop"] = new[] { Level("4D3B2C", Earth) },
            ["Map_Park_Ski"] = new[] { All("4A4F57", Cliff), Level("EDEDEB", Dune) },
            ["Map_Parking"] = new[] { Level("40444D", Asphalt), All("C7C4BD", Concrete), All("DCCFB4", Concrete), Level("B4B3AC", Concrete) },
            ["Map_Dyno"] = new[] { All("403D36", Concrete) },
            ["Map_Hill_03"] = new[] { Keep("9E9C94") },
            ["Map_Hill_04"] = new[] { All("D8D1BE", Cliff) },
            ["code:DerbyMode"] = new[] { All("B07A45", Earth), Level("8A6A2E", Earth) },
            ["code:DerbyMode#1"] = new[] { Level("8A6A2E", Earth), Level("5A4332", Earth), Level("6E5640", Earth) },
            ["code:DerbyMode#2"] = new[] { Level("B8A880", Sand, "9C7F4E"), Level("E6D3A8", Sand, "B08C55"), Keep("9E9C94") },
            ["code:DerbyMode#3"] = new[] { Level("B8B5AD", Concrete, "8F8B82"), Level("C0C0C0", Concrete, "8A8A88"), Level("B9B8B0", Concrete, "8A8880"), Level("D0CFC8", Concrete, "9A978E"), Level("D9D9D3", Concrete, "A3A198") },
            ["code:KingCarMode"] = new[] { Level("F4ECD8", Sand), Level("C48D55", Earth), Level("B07A45", Earth) },
            ["code:KingCarMode#1"] = new[] { Level("8A6A2E", Earth), Level("B5A784", Sand), Level("D9C79E", Sand), Level("B07A45", Earth), Level("E6D3A8", Sand, "C9AC74") },
            ["code:KingCarMode#2"] = new[] { Keep("8E7F4C") },
            ["code:KingCarMode#3"] = new[] { Level("478580", Sand), Level("D8D1BE", Sand, "A9A58F"), Level("E6D3A8", Sand, "BCA67C"), All("D8D1BE", Cliff), All("B5AD98", Cliff) },
            ["code:BombMode#2"] = new[] { All("B5AD98", Cliff) },
            ["code:MineRaceMode"] = new[] { Level("8E7F4C", Earth) },
            ["code:MineRaceMode#2"] = new[] { Level("5B5146", Earth), All("8D8770", Cliff) },
            ["code:MineRaceMode#3"] = new[] { Level("F0ECE0", Dune, "AEBBC6"), Level("EDEDEB", Dune, "AEBBC6"), Level("F4ECD8", Dune, "B4BEC6"), All("8D8770", Cliff) },
            ["code:RedLightMode#2"] = new[] { Level("998566", Sand), Level("6E5640", Earth) },
            ["code:NightHuntMode#3"] = new[] { Level("4D3B2C", Earth), Level("8D8770", Earth) },
            ["code:CurlingMode"] = new[] { All("E6F0FA", Dune), All("8091B2", Cliff), Level("CCC7B8", Concrete), All("737887", Concrete) },
            ["code:LavaMode"] = new[] { All("332E33", Cliff), All("857061", Cliff), All("574C4C", Cliff), All("9E856B", Cliff), All("948F8A", Concrete), All("B29978", Cliff) },
            ["code:DynoMode#1"] = new[] { Level("241F24", Concrete) },
        };

        static readonly int TonesId = Shader.PropertyToID("_MapGroundTones"), TintsId = Shader.PropertyToID("_MapGroundTints"),
            CountId = Shader.PropertyToID("_MapGroundToneCount");
        static readonly Vector4[] sent = new Vector4[Most], tints = new Vector4[Most];

        /// <summary>The map of this key (PartyAtmosphere.MapKey) is up; any other key leaves the palette as it is.</summary>
        public static void Use(string mapKey)
        {
            int count = 0;
            if (!string.IsNullOrEmpty(mapKey) && Maps.TryGetValue(mapKey, out var tones))
                for (; count < Mathf.Min(tones.Length, Most); count++)
                {
                    var c = tones[count].colour.linear;
                    sent[count] = new Vector4(c.r, c.g, c.b, tones[count].code);
                    tints[count] = tones[count].tint;
                }
            Shader.SetGlobalVectorArray(TonesId, sent);
            Shader.SetGlobalVectorArray(TintsId, tints);
            Shader.SetGlobalFloat(CountId, count);
        }
    }
}

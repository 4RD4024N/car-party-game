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
            ["Map_Dyno"] = new[] { All("403D36", Concrete) },
            ["Map_Hill_03"] = new[] { Keep("9E9C94") },
            ["Map_Hill_04"] = new[] { All("D8D1BE", Cliff) },
            ["code:NightHuntMode#3"] = new[] { Level("4D3B2C", Earth), Level("8D8770", Earth) },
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

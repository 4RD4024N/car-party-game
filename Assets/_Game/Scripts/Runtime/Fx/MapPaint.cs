using System.Text.RegularExpressions;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>CarParty/Map Painted: flat map colours with a stylized detail map (Resources/MapPaint), chosen by the material's name</summary>
    public static class MapPaint
    {
        public const string ShaderName = "CarParty/Map Painted";

        public enum Kind { Paint, Concrete, Brick, Wood, Metal, Corrugated, Fabric, Roof, Stone, Tile, Plaster, Paver, Grain, Brushed, Rust, Weave, Granite, Straw, Bark, Worn, Asphalt, Grass, Earth, Sand, Gravel, Rock, Snow, Slab, Screed, Deck, Plate, Basalt, Strata }

        // detail tile (m), strength, strength on upward faces
        static readonly (float tile, float strength, float floor)[] Looks =
        {
            (2.5f, 0.5f, 0.4f),  // Paint
            (3f, 0.6f, 0.4f),    // Concrete
            (2f, 0.8f, 0.5f),    // Brick
            (1.6f, 0.75f, 0.6f), // Wood
            (2f, 0.55f, 0.5f),   // Metal
            (2f, 0.7f, 0.7f),    // Corrugated
            (1f, 0.6f, 0.6f),    // Fabric
            (2f, 0.7f, 1f),      // Roof
            (3f, 0.7f, 0.4f),    // Stone
            (2f, 0.6f, 0.5f),    // Tile
            (3f, 0.5f, 0.4f),    // Plaster
            (2f, 0.75f, 0.55f),  // Paver
            // without joints, for models that have their boards and plates modelled; laid along each piece (UV0) where it matters
            (0.9f, 0.85f, 0.85f), // Grain
            (1.1f, 0.6f, 0.6f),  // Brushed
            (1.6f, 0.9f, 0.7f),  // Rust
            (0.5f, 0.7f, 0.7f),  // Weave
            (0.7f, 0.7f, 0.7f),  // Granite
            (0.8f, 0.95f, 0.95f), // Straw
            (1.1f, 0.95f, 0.8f), // Bark
            (2.2f, 0.85f, 0.7f), // Worn (paint)
            // no map: drawn as the race tracks' asphalt and grass (owner, 2026-12-16: no flat asphalt or grass)
            (4f, 0f, 0f),        // Asphalt
            (3f, 0f, 0f),        // Grass
            // these read the ground texture sets (GroundSets)
            (3f, 0f, 0f), (3f, 0f, 0f), (2f, 0f, 0f), (6f, 0f, 0f), (4f, 0f, 0f), // Earth, Sand, Gravel, Rock, Snow
            (4f, 0f, 0f), (8f, 0f, 0f), (6f, 0f, 0f), (3f, 0f, 0f), (7f, 0f, 0f), (6f, 0f, 0f), // Slab (worn concrete), Screed (trowelled), Deck (non-skid), Plate (tread plate), Basalt, Strata (bedded rock)
        };

        // these keep their flat look: light, glass, people, plants, roads and lines, rubber, team colours
        static readonly string[] Skip =
        {
            "glass", "window", "screen", "led", "logo", "lamp", "light", "glow", "diffuser", "lens", "flame", "fire", "sun", "neon",
            "emissive", "letter", "label", "marking", "line", "stripe", "text", "typograph", "decal", "crowd", "skin", "hair",
            "face", "jacket", "trouser", "marshal", "sheep", "water", "pool", "wet", "horizon", "sky", "cloud", "smoke", "needle",
            "leaf", "leaves", "bark", "spruce", "shrub", "scrub", "cactus", "saguaro", "hay", "feather", "wool",
            "tumbleweed", "coconut", "palm", "tree", "trunk", "hedge", "moss", "balloon", "rubber", "tyre", "tire", "cable",
            "rope", "skid", "crack", "ball", "team", "goal", "loot", "gold", "chrome", "mirror",
            "reflect", "cone", "ghost", "shadow", "fx", "trail", "beam",
        };

        // first match wins: metal before wood (a ship's painted deck), fabric before corrugated (a cargo tarp)
        static readonly (Kind kind, string[] words)[] Words =
        {
            // not what they start with
            (Kind.Fabric, new[] { "sandbag" }), (Kind.Metal, new[] { "rocket", "snowcat", "snowplough", "snowplow" }), (Kind.Corrugated, new[] { "container", "cargo" }),
            (Kind.Asphalt, new[] { "asphalt", "road", "tarmac", "street", "runway", "highway", "taxiway" }),
            (Kind.Grass, new[] { "grass", "verge", "lawn", "turf", "meadow" }),
            (Kind.Rock, new[] { "rock", "boulder", "cliff", "sandstone", "basalt" }), (Kind.Snow, new[] { "snow" }), (Kind.Gravel, new[] { "gravel", "shingle" }),
            (Kind.Earth, new[] { "dirt", "earth", "mud", "soil" }), (Kind.Sand, new[] { "sand", "beach", "dune" }),
            (Kind.Roof, new[] { "roof" }),
            (Kind.Brick, new[] { "brick" }),
            (Kind.Metal, new[] { "steel", "metal", "iron", "alumin", "galvan", "truss", "rust", "crane", "rack", "frame", "rim", "drum",
                "tank", "pump", "armco", "guardrail", "hull", "ship", "lift", "reel", "generator", "case", "housing", "equipment",
                "pole", "post", "hauler", "truck", "fitting", "oxidis", "enamel", "powder", "coated", "helicopter", "radar", "brushed" }),
            (Kind.Wood, new[] { "wood", "timber", "plank", "pallet", "crate", "deck", "board", "cabin", "paddock", "fence", "barn", "bench", "log" }),
            (Kind.Fabric, new[] { "fabric", "tent", "banner", "flag", "tarp", "membrane", "canvas", "cloth", "cushion", "carton" }),
            (Kind.Corrugated, new[] { "container", "cargo", "corrug", "shed", "hangar", "warehouse" }),
            (Kind.Stone, new[] { "stone", "cobble" }),
            (Kind.Tile, new[] { "tile", "ceramic", "mosaic", "grout" }),
            (Kind.Plaster, new[] { "plaster", "render", "stucco", "facade", "adobe" }),
            (Kind.Paver, new[] { "paving", "paver", "pavement", "sidewalk", "plaza" }),
            (Kind.Concrete, new[] { "concrete", "quay", "coping", "yard", "runoff", "bunker", "wall", "floor", "structure", "station", "kerb", "curb", "barrier", "block", "pier", "bridge", "pillar", "column",
                "stair", "platform", "building", "house" }),
        };

        // words of a name: Container_GreenFrame -> container, green, frame
        static readonly Regex Part = new("[A-Z]?[a-z]+|[A-Z]+(?![a-z])|[0-9]+");

        static bool Says(string[] parts, string word)
        {
            foreach (var part in parts)
                // "lighter" wood is no light
                if (part.StartsWith(word) && part != "lighter") return true;
            return false;
        }

        /// <summary>False for what keeps its flat look (see <see cref="Skip"/>); otherwise the kind its name says, paint by default</summary>
        public static bool TryKind(string name, out Kind kind)
        {
            kind = Kind.Paint;
            var matches = Part.Matches(name);
            var parts = new string[matches.Count];
            for (int i = 0; i < parts.Length; i++) parts[i] = matches[i].Value.ToLowerInvariant();
            foreach (var word in Skip)
                if (Says(parts, word)) return false;
            foreach (var (k, words) in Words)
                foreach (var word in words)
                    if (Says(parts, word))
                    {
                        kind = k;
                        return true;
                    }
            return true;
        }

        public static Texture2D Detail(Kind kind) => Resources.Load<Texture2D>($"MapPaint/MapPaint_{kind}");

        /// <summary>The same heights as a normal map.</summary>
        public static Texture2D Normal(Kind kind) => Resources.Load<Texture2D>($"MapPaint/MapPaint_{kind}_N");

        /// <summary>Sets the detail map and its tiling on a Map Painted material</summary>
        public static void Style(Material material, Kind kind)
        {
            var look = Looks[(int)kind];
            material.SetTexture("_DetailMap", kind >= Kind.Asphalt ? null : Detail(kind));
            material.SetTexture("_DetailNormal", kind >= Kind.Asphalt ? null : Normal(kind));
            material.SetFloat("_Ground", kind >= Kind.Asphalt ? 1f + (kind - Kind.Asphalt) : 0f);
            material.SetFloat("_DetailTile", look.tile);
            material.SetFloat("_DetailStrength", look.strength);
            material.SetFloat("_FloorStrength", look.floor);
        }

        /// <summary>A new opaque Map Painted material of this colour (null if the shader is not in the build)</summary>
        public static Material Create(Color color, float smoothness, Kind kind = Kind.Paint)
        {
            var shader = Shader.Find(ShaderName);
            if (!shader || !shader.isSupported) return null;
            var material = new Material(shader);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            Style(material, kind);
            return material;
        }
    }
}

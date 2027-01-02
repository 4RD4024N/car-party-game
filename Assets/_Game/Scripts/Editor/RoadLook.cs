using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The generated maps' roads on the texture sets of Art/Roads (ArtSource/RoadTextures/make_road_textures.py): which set each road
    /// material reads, by the map's character. Only the texture slots are touched, so a material's colours and wear stay as they are.
    /// Safe to run again; run it after a new road material is made.
    /// </summary>
    public static class RoadLook
    {
        const string Textures = "Assets/_Game/Art/Roads/";
        const string Race = "Assets/_Game/TrackGen/Materials/Race/M_Race_", Drift = "Assets/_Game/TrackGen/Materials/Drift/M_Drift_";
        const string Combat = "Assets/_Game/CombatGen/Materials/Ground/M_";
        public const string CityPalette = "Assets/_Game/CityGen/Cities/City_Palette.mat", StuntRoad = "Assets/_Game/Art/Roads/M_Stunt_Asphalt.mat", StuntLine = "Assets/_Game/Art/Roads/M_Stunt_EdgeLine.mat";
        const float Tile = 3f, WearTile = 24f;

        // mean albedo (linear) and smoothness of each set, as the script prints them (ArtSource/RoadTextures/roads.json)
        static readonly Dictionary<string, (float mean, float smooth)> Sets = new()
        {
            ["Circuit"] = (0.1627f, 0.2815f), ["Mountain"] = (0.1905f, 0.2292f), ["Desert"] = (0.2432f, 0.2733f),
            ["Street"] = (0.1784f, 0.2976f), ["Earth"] = (0.2503f, 0.1378f), ["Sand"] = (0.2977f, 0.1317f),
        };

        static readonly (string material, string set, string wear, float mix, float worn)[] Roads =
        {
            (Race + "Meadow_Asphalt", "Circuit", "Circuit", 0.8f, 1f), (Race + "Meadow_EdgeLine", "Circuit", "Circuit", 0.8f, 1f), (Race + "Meadow_Runoff", "Circuit", "Circuit", 0.8f, 1f),
            (Race + "Alpine_Asphalt", "Mountain", "Mountain", 0.75f, 1f), (Race + "Alpine_EdgeLine", "Mountain", "Mountain", 0.75f, 1f), (Race + "Alpine_Runoff", "Mountain", "Mountain", 0.75f, 1f),
            ("Assets/_Game/TrackGen/Biomes/GulfNight/Materials/GV_Runoff", "Circuit", "Circuit", 0.8f, 1f),
            (Drift + "Desert_Asphalt", "Desert", "Desert", 1f, 1f), (Drift + "Desert_EdgeLine", "Desert", "Desert", 1f, 1f), (Drift + "Desert_Runoff", "Desert", "Desert", 1f, 1f),
            (Drift + "Rize_Asphalt", "Mountain", "Mountain", 0.75f, 0.8f), (Drift + "Rize_EdgeLine", "Mountain", "Mountain", 0.75f, 0.8f), (Drift + "Rize_Runoff", "Mountain", "Mountain", 0.75f, 0.8f),
            (Drift + "Airport_Asphalt", "Circuit", "Circuit", 0.8f, 1f), (Drift + "Airport_EdgeLine", "Circuit", "Circuit", 0.8f, 1f), (Drift + "Airport_Runoff", "Circuit", "Circuit", 0.8f, 1f),
            // the port's road keeps its own real asphalt; its lines and run-off come up to it
            (Drift + "Port_EdgeLine", "Circuit", "Circuit", 0.8f, 1f), (Drift + "Port_Runoff", "Circuit", "Circuit", 0.8f, 1f),
            (Combat + "Meadow_Asphalt", "Mountain", "Mountain", 0.75f, 1f), (Combat + "Summit_Asphalt", "Mountain", "Mountain", 0.75f, 1f),
            (Combat + "Jungle_Asphalt", "Mountain", "Mountain", 0.75f, 1f), (Combat + "Military_Asphalt", "Desert", "Desert", 1f, 1f),
            (Combat + "Meadow_Dirt", "Earth", "Track", 1f, 0.8f), (Combat + "Meadow_Shoulder", "Earth", "Track", 1f, 0.8f), (Combat + "Meadow_Seam", "Earth", "Track", 1f, 0.8f),
            (Combat + "Summit_Dirt", "Earth", "Track", 1f, 0.8f), (Combat + "Summit_Shoulder", "Earth", "Track", 1f, 0.8f), (Combat + "Summit_Seam", "Earth", "Track", 1f, 0.8f),
            (Combat + "Jungle_Dirt", "Earth", "Track", 1f, 0.8f), (Combat + "Jungle_Shoulder", "Earth", "Track", 1f, 0.8f), (Combat + "Jungle_Seam", "Earth", "Track", 1f, 0.8f),
            (Combat + "Military_Dirt", "Sand", "Track", 1f, 0.7f), (Combat + "Military_Shoulder", "Sand", "Track", 1f, 0.7f), (Combat + "Military_Seam", "Sand", "Track", 1f, 0.7f),
            (Combat + "Coast_Asphalt", "Desert", "Desert", 1f, 0.8f), (Combat + "Airport_Asphalt", "Circuit", "Circuit", 0.8f, 1f),
            (Combat + "Airport_Dirt", "Earth", "Track", 1f, 0.8f), (Combat + "Airport_Shoulder", "Earth", "Track", 1f, 0.8f), (Combat + "Airport_Seam", "Earth", "Track", 1f, 0.8f),
            (Combat + "Coast_Dirt", "Sand", "Track", 1f, 0.7f), (Combat + "Coast_Shoulder", "Sand", "Track", 1f, 0.7f), (Combat + "Coast_Seam", "Sand", "Track", 1f, 0.7f),
        };

        [MenuItem("Car Party/Roads/Apply Road Textures")]
        public static void Apply()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Textures.TrimEnd('/') })) Import(AssetDatabase.GUIDToAssetPath(guid));
            int done = Lay(string.Empty);
            // the towns' streets: the shared palette with a street's asphalt, so the palette's other maps stay as they are
            var city = Copy("Assets/_Game/Art/Arenas/Palette_Track.mat", CityPalette);
            Lay(city, "Street", "Street", 0.8f, 1f);
            // the stunt course loops and climbs walls: its stones lie on the road's own metres
            foreach (var (from, to, field) in new[] { ("Meadow_Asphalt.mat", StuntRoad, "asphalt"), ("Meadow_EdgeLine.mat", StuntLine, "line") })
            {
                var stunt = Copy(Race + from, to);
                Lay(stunt, "Circuit", "Circuit", 0.8f, 1f);
                stunt.SetFloat("_OnRoad", 1f);
                Point("Assets/_Game/Resources/StuntCourseLook.asset", field, stunt);
            }
            Point("Assets/_Game/CityGen/Cities/Kit_Mahalle.asset", "palette", city);
            AssetDatabase.SaveAssets();
            Debug.Log($"[RoadLook] {done + 3} road materials on the sets of {Textures}");
        }

        /// <summary>The road materials whose path starts like this, for a map made later than the rest.</summary>
        public static int Lay(string start)
        {
            int done = 0;
            foreach (var (path, set, wear, mix, worn) in Roads)
            {
                if (!path.StartsWith(start)) continue;
                var material = AssetDatabase.LoadAssetAtPath<Material>(path + ".mat");
                if (!material)
                {
                    Debug.LogWarning($"[RoadLook] no material {path}");
                    continue;
                }
                Lay(material, set, wear, mix, worn);
                done++;
            }
            return done;
        }

        static void Lay(Material m, string set, string wear, float mix, float worn)
        {
            var (mean, smooth) = Sets[set];
            m.SetTexture("_AsphaltTex", Load($"T_Road_{set}_Albedo"));
            m.SetTexture("_AsphaltNrm", Load($"T_Road_{set}_Normal"));
            m.SetFloat("_AsphaltTile", Tile);
            m.SetFloat("_AsphaltMean", mean);
            Set(m, "_AsphaltSmooth", smooth);
            var map = Load($"T_Road_{wear}_Wear");
            if (m.HasProperty("_CrackMap"))
            {
                m.SetTexture("_CrackMap", map);
                m.SetFloat("_CrackAmount", worn);
                m.SetFloat("_CrackSize", WearTile);
                m.SetFloat("_CrackDepth", 0.012f);
                m.SetFloat("_CrackVary", 1f);
                // drawn cracks are in the wear map now
                m.SetFloat("_Cracks", 0f);
            }
            else
            {
                m.SetTexture("_WearMap", map);
                m.SetFloat("_WearAmount", worn);
                m.SetFloat("_WearSize", WearTile);
                if (m.shader.name == "CarParty/Worn Road")
                {
                    m.SetFloat("_Cracks", 0f);
                    m.SetFloat("_EdgeCracks", 0f);
                }
            }
            // last: on a material saved before the property was there, a value set ahead of the textures was lost
            m.SetFloat("_AsphaltMix", mix);
            if (!Mathf.Approximately(m.GetFloat("_AsphaltMix"), mix) || !m.GetTexture("_AsphaltTex") || !map) Debug.LogError($"[RoadLook] {m.name} did not take its textures");
            EditorUtility.SetDirty(m);
        }

        static void Set(Material m, string property, float value)
        {
            if (m.HasProperty(property)) m.SetFloat(property, value);
        }

        static Texture2D Load(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + name + ".png");

        static Material Copy(string from, string to)
        {
            var made = AssetDatabase.LoadAssetAtPath<Material>(to);
            if (made) return made;
            made = new Material(AssetDatabase.LoadAssetAtPath<Material>(from)) { name = Path.GetFileNameWithoutExtension(to) };
            AssetDatabase.CreateAsset(made, to);
            return made;
        }

        static void Point(string asset, string field, Material material)
        {
            var target = AssetDatabase.LoadMainAssetAtPath(asset);
            if (!target) return;
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = material;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        // read at a glancing angle for a hundred metres: Kaiser mips and all the anisotropy there is
        internal static void Import(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return;
            bool albedo = path.EndsWith("_Albedo.png"), normal = path.EndsWith("_Normal.png");
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.anisoLevel == 16 && importer.textureType == type && importer.sRGBTexture == albedo && importer.mipmapFilter == TextureImporterMipFilter.KaiserFilter) return;
            importer.textureType = type;
            importer.sRGBTexture = albedo;
            importer.alphaSource = normal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            importer.anisoLevel = 16;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
    }
}

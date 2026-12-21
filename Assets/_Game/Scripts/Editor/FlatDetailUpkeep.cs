using CarParty.Fx;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>The flat Workshop Lit colours of the workshop and the parking mall get the maps' stylized detail (Art/MapPaint) in the
    /// colour's own tone. Workshop bricks, concrete and red enamel keep their albedo textures; glass, lamps, screens, rubber, signs,
    /// asphalt, plants and the wear decals stay flat. Runs when the editor loads and on every workshop import.</summary>
    [InitializeOnLoad]
    static class WorkshopPaint
    {
        const string Workshop = "Assets/_Game/Materials/Workshop/", Parking = "Assets/_Game/Art/Parking/Materials/";

        // material, detail, tile (m), strength, strength on upward faces
        static readonly (string path, MapPaint.Kind kind, float tile, float strength, float floor)[] Looks =
        {
            (Workshop + "WS_Aged_warm_plaster", MapPaint.Kind.Plaster, 2.5f, .55f, .4f),
            (Workshop + "WS_Faded_olive_grey_dado", MapPaint.Kind.Paint, 2f, .5f, .4f),
            (Workshop + "WS_Mortar_001", MapPaint.Kind.Concrete, 1.5f, .4f, .4f),
            (Workshop + "WS_Oak_worktop_001", MapPaint.Kind.Wood, 1.2f, .7f, .7f),
            (Workshop + "WS_Galvanized_roof_underside", MapPaint.Kind.Corrugated, 2f, .6f, .6f),
            (Workshop + "WS_Oxidized_galvanized_duct", MapPaint.Kind.Metal, 1.5f, .55f, .5f),
            (Workshop + "WS_Brushed_aluminium_001", MapPaint.Kind.Metal, 1.2f, .45f, .45f),
            (Workshop + "WS_Charcoal_steel_001", MapPaint.Kind.Metal, 1.2f, .5f, .5f),
            (Workshop + "WS_Mustard_safety_paint_001", MapPaint.Kind.Paint, 1.5f, .5f, .4f),
            (Workshop + "WS_Warm_ivory_001", MapPaint.Kind.Paint, 1.5f, .45f, .4f),
            (Workshop + "WS_Telemetry_mint_001", MapPaint.Kind.Paint, 1.5f, .4f, .4f),
            // the mall: the zone and safety colours lightly, so they still read from across the deck
            (Parking + "Floor___satin_concrete", MapPaint.Kind.Concrete, 3f, .45f, .45f),
            (Parking + "Concrete___warm", MapPaint.Kind.Concrete, 3f, .55f, .45f),
            (Parking + "Concrete___graphite", MapPaint.Kind.Concrete, 3f, .55f, .45f),
            (Parking + "Parapet___rain_streaks", MapPaint.Kind.Concrete, 2.5f, .5f, .45f),
            (Parking + "Walls___light_ivory", MapPaint.Kind.Plaster, 3f, .45f, .4f),
            (Parking + "Paint___ivory", MapPaint.Kind.Paint, 2f, .4f, .4f),
            (Parking + "Galvanised_steel", MapPaint.Kind.Metal, 1.5f, .5f, .5f),
            (Parking + "City___dark_metal", MapPaint.Kind.Metal, 1.5f, .5f, .5f),
            (Parking + "City___limestone", MapPaint.Kind.Stone, 3f, .5f, .4f),
            (Parking + "City___sidewalk", MapPaint.Kind.Paver, 2f, .6f, .6f),
            (Parking + "City___terracotta", MapPaint.Kind.Plaster, 2.5f, .45f, .4f),
            (Parking + "City___blue_grey", MapPaint.Kind.Plaster, 3f, .4f, .4f),
            (Parking + "Exterior___pale_building", MapPaint.Kind.Plaster, 3f, .4f, .4f),
            (Parking + "Safety___amber", MapPaint.Kind.Paint, 2f, .35f, .35f),
            (Parking + "Services___fire_red", MapPaint.Kind.Paint, 2f, .35f, .35f),
            (Parking + "Zone_A___petrol", MapPaint.Kind.Paint, 2f, .35f, .35f),
            (Parking + "Zone_A___signature", MapPaint.Kind.Paint, 2f, .35f, .35f),
            (Parking + "Zone_B___signature", MapPaint.Kind.Paint, 2f, .35f, .35f),
            (Parking + "Zone_C___signature", MapPaint.Kind.Paint, 2f, .35f, .35f),
            (Parking + "Zone_D___signature", MapPaint.Kind.Paint, 2f, .35f, .35f),
        };

        static WorkshopPaint()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () => Apply(false);
        }

        /// <summary>Sets the detail on each listed material; with force, also where one is set already</summary>
        public static void Apply(bool force)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            bool changed = false;
            foreach (var look in Looks)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(look.path + ".mat");
                if (!material || !material.HasProperty("_DetailMap") || !material.HasProperty("_TextureOrigin")) continue;
                var detail = MapPaint.Detail(look.kind);
                if (!detail || (!force && material.GetTexture("_DetailMap") == detail && material.GetFloat("_DetailStrength") > 0)) continue;
                material.SetTexture("_DetailMap", detail);
                material.SetFloat("_DetailTile", look.tile);
                material.SetFloat("_DetailStrength", look.strength);
                material.SetFloat("_FloorStrength", look.floor);
                EditorUtility.SetDirty(material);
                changed = true;
            }
            if (changed) AssetDatabase.SaveAssets();
        }
    }
}

using CarParty.Fx;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Ice fjord theme of the football pitch (football_fjord.py): night, an icebreaker's searchlight, penguins round the boards.</summary>
    public static partial class PrototypeBuilder
    {
        // penguins' round in the pitch root's space: half length, half width, corner radius, height (football_fjord.py PATH)
        static readonly Vector4 FootballFjordPenguinPath = new(52f, 31.6f, 12f, -0.05f);

        static void DressFootballFjord(FootballPitch pitch)
        {
            var root = pitch.root;
            var glow = FootballIceGlowMaterial();
            var rink = FootballPitchMaterial("Fjord");
            FootballSkin(pitch,
                ("ROAD_pitch", rink, true), ("ROAD_goal_", rink, true),
                ("DECO_boards_glass", FootballGlassMaterial("Frost", new Color(0.8f, 0.92f, 1f, 0.12f)), false),
                ("DECO_ads_", FootballAdsMaterial("Led", 1.5f), false),
                ("DECO_glow_", glow, false),
                ("DECO_ground_Snow", FootballGroundMaterial("Snow"), true),
                ("DECO_pinecards", FootballCutoutMaterial("Pine", new Color(0.8f, 0.9f, 1f), 0.15f, 0.45f), false),
                ("WATER_", FootballWaterMaterial("Fjord", new Color(0.01f, 0.05f, 0.1f), new Color(0.04f, 0.18f, 0.28f), new Color(0.1f, 0.2f, 0.42f), 0.1f, 2f, 0.7f), false),
                ("DECO_cliffs", FootballTerrainMaterial("Fjord", pitch, new Color(0.8f, 0.85f, 0.95f), new Color(0.27f, 0.27f, 0.31f), new Color(0.05f, 0.11f, 0.09f),
                    new Vector2(0.52f, 0.74f), 30f, 22f, true, Color.black, 46f), false));
            // the sky comes from DriftAtmosphere: the modelled aurora curtains are not drawn
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("DECO_aurora")) r.enabled = false;
            FootballGrade(pitch, "Fjord", 0.95f, 0.95f, 0.15f, 12f, 8f, new Color(0.93f, 0.97f, 1.08f), -10f, 0.26f);
            FootballReflections(pitch, 1.1f);
            FootballLife(pitch);
            FootballIceProps(root);

            FootballFloodlights(pitch, 100f, 60f, 95f, 520f, 0.25f, 2f);
            var lights = root.Find("Lights");
            Light Glow(string name, Vector3 at, float range, float intensity, Color colour)
            {
                var l = new GameObject(name).AddComponent<Light>();
                l.transform.SetParent(lights, true);
                l.transform.position = at;
                l.type = LightType.Point;
                l.range = range;
                l.intensity = intensity;
                l.color = colour;
                l.shadows = LightShadows.None;
                return l;
            }
            var chimneys = FindAllPrefixed(root, "MK_HUT_SMOKE_");
            foreach (var chimney in chimneys) Glow("Village glow", chimney.position + Vector3.down * 3.5f, 16f, 30f, new Color(1f, 0.78f, 0.45f));
            var funnel = FindPrefixed(root, "MK_SHIP_SMOKE");
            if (funnel)
                foreach (var offset in new[] { new Vector3(12f, -12f, 0f), new Vector3(-14f, -12f, 0f) })
                    Glow("Deck light", funnel.position + offset, 22f, 40f, new Color(1f, 0.85f, 0.6f));

            var searchlight = FindPrefixed(root, "DECO_searchlight");
            if (searchlight)
            {
                var lens = FindPrefixed(searchlight, "DECO_glow_searchlight_lens");
                Vector3 from = lens ? lens.GetComponent<Renderer>().bounds.center : searchlight.position + Vector3.up * 1.1f;
                var beam = new GameObject("Searchlight").AddComponent<Light>();
                beam.transform.SetParent(searchlight, true);
                beam.transform.position = from;
                beam.transform.rotation = Quaternion.LookRotation(pitch.frame.position + Vector3.down - from);
                beam.type = LightType.Spot;
                beam.spotAngle = 13f;
                beam.innerSpotAngle = 7f;
                beam.range = 190f;
                beam.intensity = 3200f;
                beam.color = new Color(1f, 0.97f, 0.88f);
                beam.shadows = LightShadows.None;
            }
            var radar = FindPrefixed(root, "DECO_radar");
            var penguins = FindAllPrefixed(root, "DECO_penguin_");
            var curtains = new Renderer[0];
            FootballMoving(searchlight);
            FootballMoving(radar);
            foreach (var p in penguins) FootballMoving(p);
            root.gameObject.AddComponent<FootballIceAmbience>().Configure(searchlight, radar, funnel, chimneys, penguins, FootballFjordPenguinPath, curtains);

            // arctic night (the rules' night sun: 42 degrees, pale blue, 0.58), blue-grey haze, snow-bounced ambient
            root.gameObject.AddComponent<DriftAtmosphere>().Configure(new Vector3(42f, -58f, 0f), new Color(0.72f, 0.8f, 1f), 0.58f,
                new Color(0.42f, 0.5f, 0.68f), 0.0011f, new Color(0.3f, 0.4f, 0.62f),
                new Color(0.44f, 0.54f, 0.84f), new Color(0.66f, 0.58f, 0.74f), new Color(0.56f, 0.64f, 0.8f), 1.1f);
        }

        static Material FootballIceGlowMaterial()
        {
            string path = $"{Root}/Art/Arenas/FootballIce_Glow.mat";
            var paletteTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", paletteTexture);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.2f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", paletteTexture);
            m.SetColor("_EmissionColor", Color.white * 2.4f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        // reused King/Spleef pieces (Art/Party) at model markers, turned and scaled as the marker, a few cm sunk
        static void FootballIceProps(Transform root)
        {
            var palette = ParkTrackPalette();
            var holder = new GameObject("Backdrop").transform;
            holder.SetParent(root, false);
            foreach (var (prefix, key) in new[]
                     {
                         ("MK_IGLOO_", "KingIceIgloo"), ("MK_SNOWMAN_", "KingIceSnowman"), ("MK_PINE_", "KingIcePine"), ("MK_BERG_", "SpleefIceberg"),
                     })
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{PartyArtFolder}/{key}.fbx");
                if (!asset)
                {
                    Debug.LogWarning($"[CarParty] Buz Fiyordu: Art/Resources/Party/{key}.fbx is missing; its places stay empty.");
                    continue;
                }
                foreach (var marker in FindAllPrefixed(root, prefix))
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                    PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    go.name = key;
                    go.transform.SetParent(holder, true);
                    go.transform.SetPositionAndRotation(marker.position, marker.rotation * go.transform.rotation);
                    go.transform.localScale = Vector3.Scale(go.transform.localScale, marker.lossyScale);
                    foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                    var renderers = go.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in renderers) r.sharedMaterial = palette;
                    if (renderers.Length > 0)
                    {
                        var bounds = renderers[0].bounds;
                        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                        go.transform.position += Vector3.up * (marker.position.y - 0.05f - bounds.min.y);
                    }
                    foreach (var t in go.GetComponentsInChildren<Transform>(true)) MakeStatic(t.gameObject);
                }
            }
        }
    }
}

using System.IO;
using System.Linq;
using CarParty.Fx;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Ice fjord theme of the football pitch (football_fjord.py): blue hour, aurora, an icebreaker's searchlight, penguins round the boards.</summary>
    public static partial class PrototypeBuilder
    {
        // penguins' round in the pitch root's space: half length, half width, corner radius, height (football_fjord.py PATH)
        static readonly Vector4 FootballFjordPenguinPath = new(52f, 31.6f, 12f, -0.05f);

        static void DressFootballFjord(FootballPitch pitch)
        {
            var root = pitch.root;
            var glow = FootballIceGlowMaterial();
            var aurora = FootballIceAuroraMaterial();
            var rink = FootballPitchMaterial("Fjord", "Ice", 3f, 1f, 0.5f);
            FootballSkin(pitch,
                ("ROAD_pitch", rink, true), ("ROAD_goal_", rink, true),
                ("DECO_boards_glass", FootballGlassMaterial("Frost", new Color(0.8f, 0.92f, 1f, 0.12f)), false),
                ("DECO_ads_", FootballAdsMaterial("Led", 1.5f), false),
                ("DECO_beams_pools", FootballBeamMaterial("FjordPools", new Color(1f, 0.75f, 0.42f) * 0.3f, "Pool"), false),
                ("DECO_beams", FootballBeamMaterial("Fjord", new Color(0.85f, 0.92f, 1f) * 0.09f), false),
                ("DECO_glow_", glow, false),
                ("DECO_aurora", aurora, false),
                ("DECO_ground_Snow", FootballGroundMaterial("Snow", 1f, 1.1f), true),
                ("DECO_pinecards", FootballCutoutMaterial("Pine", new Color(0.8f, 0.9f, 1f), 0.15f, 0.45f), false),
                ("WATER_", FootballWaterMaterial("Fjord", new Color(0.01f, 0.05f, 0.1f), new Color(0.04f, 0.18f, 0.28f), new Color(0.1f, 0.2f, 0.42f), 0.1f, 2f, 0.7f), false),
                ("DECO_cliffs", FootballTerrainMaterial("Fjord", pitch, new Color(0.8f, 0.85f, 0.95f), new Color(0.27f, 0.27f, 0.31f), new Color(0.05f, 0.11f, 0.09f),
                    new Vector2(0.52f, 0.74f), 30f, 22f, true, Color.black, 46f), false));
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("DECO_aurora")) r.receiveShadows = false;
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
            var curtains = FindAllPrefixed(root, "DECO_aurora").Select(t => t.GetComponent<Renderer>()).Where(r => r).ToArray();
            FootballMoving(searchlight);
            FootballMoving(radar);
            foreach (var p in penguins) FootballMoving(p);
            foreach (var r in curtains) FootballMoving(r.transform);
            root.gameObject.AddComponent<FootballIceAmbience>().Configure(searchlight, radar, funnel, chimneys, penguins, FootballFjordPenguinPath, curtains);

            // blue hour of an arctic morning: sun just under the horizon (low cold faint light), blue-grey haze, snow-bounced ambient
            root.gameObject.AddComponent<DriftAtmosphere>().Configure(new Vector3(30f, -58f, 0f), new Color(0.6f, 0.7f, 1f), 0.7f,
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

        // aurora: curtains carry UVs along and up; texture is green low turning violet high, soft at the foot, gone at the top
        static Material FootballIceAuroraMaterial()
        {
            string texPath = $"{Root}/Art/Arenas/FootballIce_Aurora.png";
            if (!File.Exists(texPath))
            {
                const int w = 64, h = 128;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var low = new Color(0.3f, 1f, 0.55f);
                var mid = new Color(0.25f, 0.9f, 0.85f);
                var high = new Color(0.62f, 0.35f, 1f);
                for (int y = 0; y < h; y++)
                {
                    float v = y / (h - 1f);
                    Color c = v < 0.45f ? Color.Lerp(low, mid, v / 0.45f) : Color.Lerp(mid, high, (v - 0.45f) / 0.55f);
                    float a = Mathf.SmoothStep(0f, 1f, v / 0.08f) * (1f - Mathf.SmoothStep(0f, 1f, (v - 0.35f) / 0.65f));
                    for (int x = 0; x < w; x++)
                    {
                        float u = x / (float)w;
                        float rays = 0.55f + 0.25f * Mathf.Sin(u * Mathf.PI * 2f * 3f) + 0.2f * Mathf.Sin(u * Mathf.PI * 2f * 7f + 1.3f);
                        var px = c;
                        px.a = Mathf.Clamp01(a * rays);
                        tex.SetPixel(x, y, px);
                    }
                }
                tex.Apply();
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
                if (AssetImporter.GetAtPath(texPath) is TextureImporter importer)
                {
                    importer.alphaIsTransparency = true;
                    importer.wrapModeU = TextureWrapMode.Repeat;
                    importer.wrapModeV = TextureWrapMode.Clamp;
                    importer.mipmapEnabled = true;
                    importer.SaveAndReimport();
                }
            }
            string path = $"{Root}/Art/Arenas/FootballIce_Aurora.mat";
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.5f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 50;
            EditorUtility.SetDirty(m);
            return m;
        }

        // reused King/Spleef pieces (Art/Party) at model markers, turned and scaled as the marker, a few cm sunk
        static void FootballIceProps(Transform root)
        {
            var palette = PaletteMaterial();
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

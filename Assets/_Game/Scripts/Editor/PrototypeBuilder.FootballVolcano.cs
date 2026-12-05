using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Volcano theme of the football pitch (football_volcano.py): dusk over a lava lake, two vents on the halfway line, lava falls down the crater rim.</summary>
    public static partial class PrototypeBuilder
    {
        static readonly Color VolcanoUnderLight = new(1f, 0.42f, 0.12f);

        static void DressFootballVolcano(FootballPitch pitch)
        {
            var root = pitch.root;
            var glow = VolcanoGlowMaterial();
            var floor = FootballPitchMaterial("Volcano", "Rock", 2.5f, 1f, 0.8f, 2f);
            var fall = FootballLavaMaterial("Fall", 1f, new Vector2(0f, -0.4f), 4.5f, 0.52f, true);
            FootballSkin(pitch,
                ("ROAD_pitch", floor, true), ("ROAD_goal_", floor, true),
                ("DECO_lavaflow_sea", FootballLavaMaterial("Lake", 26f, new Vector2(0.01f, 0.005f), 4.5f, 0.5f, false), false),
                ("DECO_lavaflow_fall", fall, false),
                ("DECO_glow_", glow, false), ("DECO_vent_glow_", glow, false),
                ("DECO_boards_bars", FootballCutoutMaterial("Fence", new Color(0.3f, 0.26f, 0.24f), 0.45f, 0.4f, "Iron"), false),
                ("DECO_ground_Basalt", FootballGroundMaterial("Basalt", 1f, 1.2f, 0.8f), true),
                ("DECO_caldera", FootballTerrainMaterial("Caldera", pitch, new Color(0.11f, 0.09f, 0.085f), new Color(0.06f, 0.05f, 0.05f), new Color(0.2f, 0.035f, 0.02f),
                    new Vector2(0.5f, 0.75f), 14f, 26f, false, new Color(1.3f, 0.26f, 0.04f), 34f), false));
            FootballGrade(pitch, "Volcano", 1.3f, 0.9f, 0.4f, 16f, 10f, new Color(1f, 0.95f, 0.9f), 10f, 0.32f);
            FootballReflections(pitch);
            FootballLife(pitch, 0.05f);

            var vents = FindAllPrefixed(root, "MK_VENT_");
            for (int i = 0; i < vents.Length; i++)
            {
                var vent = new GameObject($"Vent_{i + 1}").transform;
                vent.SetParent(root, false);
                vent.position = vents[i].position;
                var ring = FindPrefixed(root, $"DECO_vent_{i + 1}");
                var core = FindPrefixed(root, $"DECO_vent_glow_{i + 1}");
                if (ring) ring.SetParent(vent, true);
                if (core) core.SetParent(vent, true);
                FootballMoving(vent);
                var light = new GameObject("VentLight").AddComponent<Light>();
                light.transform.SetParent(vent, false);
                light.transform.localPosition = Vector3.up * 1.6f;
                light.type = LightType.Point;
                light.color = VolcanoUnderLight;
                light.range = 14f;
                light.intensity = 18f;
                light.shadows = LightShadows.None;
                vent.gameObject.AddComponent<FootballVolcanoVent>().Configure(i * FootballVolcanoVent.Period * 0.5f, new[] { pitch.ball, pitch.ball2 },
                    core ? core.GetComponentsInChildren<Renderer>(true) : new Renderer[0], light, pitch.frame);
            }

            // dusk: low red sun, red-brown haze, orange ground light (lava under everything)
            root.gameObject.AddComponent<DriftAtmosphere>().ClearToSky().Configure(new Vector3(46f, -62f, 0f), new Color(1f, 0.55f, 0.36f), 0.95f,
                new Color(0.3f, 0.11f, 0.07f), 0.0026f, new Color(0.26f, 0.1f, 0.07f),
                new Color(0.62f, 0.34f, 0.26f), new Color(0.6f, 0.28f, 0.16f), new Color(0.95f, 0.38f, 0.12f), 1.45f);
            // lamps down by the lava shining up the mesa, no shadows
            var lightsRoot = new GameObject("UnderLights").transform;
            lightsRoot.SetParent(root, false);
            var under = new List<Light>();
            foreach (var marker in FindAllPrefixed(root, "MK_LIGHT_"))
            {
                var l = new GameObject("UnderLight").AddComponent<Light>();
                l.transform.SetParent(lightsRoot, true);
                l.transform.position = marker.position;
                l.type = LightType.Point;
                l.color = VolcanoUnderLight;
                l.range = 44f;
                l.intensity = 110f;
                l.shadows = LightShadows.None;
                under.Add(l);
            }

            // play space for the host's escape check: the collision shell plus margin, from the meshes (a fresh collider has no bounds in the editor)
            Vector3 c = pitch.frame.position;
            var shell = new Bounds(c, Vector3.one);
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true).Where(k => k.name.StartsWith("COL_") && k.sharedMesh))
            {
                var b = filter.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                    shell.Encapsulate(filter.transform.TransformPoint(new Vector3(
                        (k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z)));
            }
            shell.Expand(new Vector3(4f, 0f, 4f));
            shell.Encapsulate(c + Vector3.down * 14f);
            root.gameObject.AddComponent<FootballVolcanoAmbience>().Configure(
                null, null, // the lava shader flows on its own
                FindAllPrefixed(root, "MK_SMOKE_"), under.ToArray(), new Bounds(root.InverseTransformPoint(shell.center), shell.size));
        }

        static Material VolcanoGlowMaterial()
        {
            string path = $"{Root}/Art/Arenas/Palette_Glow_Volcano.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            m.SetTexture("_BaseMap", palette);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", palette);
            m.SetColor("_EmissionColor", Color.white * 2f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

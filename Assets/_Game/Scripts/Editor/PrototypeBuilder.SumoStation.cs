using System.Linq;
using CarParty.Fx;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Sumo map 04, "Yörünge İstasyonu": the donut arena (ARENA_04_donut in SumoArenas.fbx) rethemed as an orbital
    /// station's habitat ring (ArtSource/Maps/_build/SumoStation.py builds its part of the model). The model brings the
    /// ring, the two airlock bulkheads, the two counter-turning solar panel arms (ROT_18_ / ROT_-12_, turned by
    /// <see cref="CarParty.Modes.Rotator"/> like every ROT_ part), the oxygen canisters (BRK_oxygen_) and the scenery;
    /// this dresses it once the prefixed setup has run: black space and a hard white sun while the camera is there,
    /// the sun's disc, the Earth and its clouds turning 400 m below, the Moon, glowing stars and windows, and the
    /// warning beacons spinning with a red light sweeping round each.
    /// <para>Called for every sumo arena root (see <see cref="BuildSumoArenas"/>); does nothing on arenas without the
    /// station's parts.</para>
    /// </summary>
    public static partial class PrototypeBuilder
    {
        // The station's light: a hard white sun from high to one side, black sky, earthshine from below.
        static readonly Vector3 StationSunAngles = new(38f, -55f, 0f);

        public static void DressSumoStation(Transform arena)
        {
            if (!arena) return;
            var all = arena.GetComponentsInChildren<Transform>(true);
            Transform Named(string name) => all.FirstOrDefault(t => t.name == name);
            var earth = Named("DECO_SumoStationEarth");
            if (!earth) return;
            if (arena.Find("SumoStation Dressing")) return; // dressed already
            var dressing = new GameObject("SumoStation Dressing").transform;
            dressing.SetParent(arena, false);

            var air = arena.gameObject.AddComponent<DriftAtmosphere>();
            air.ClearToSky().Within(110f);
            air.Configure(StationSunAngles, new Color(1f, 0.98f, 0.94f), 2.1f,
                    new Color(0.01f, 0.012f, 0.02f), 0.0002f, new Color(0.004f, 0.005f, 0.012f),
                    new Color(0.22f, 0.25f, 0.34f), new Color(0.15f, 0.17f, 0.22f), new Color(0.16f, 0.28f, 0.46f), 1f);

            // The Earth turns about its poles (the model's X axis), its clouds a little faster; the Moon slowly.
            StationSpin(earth, Vector3.right, 1.2f, 0f);
            StationSpin(Named("DECO_SumoStationEarthClouds"), Vector3.right, 1.9f, 0f);
            StationSpin(Named("DECO_SumoStationMoon"), Vector3.up, 0.6f, 0f);
            foreach (var name in new[] { "DECO_SumoStationEarth", "DECO_SumoStationEarthClouds", "DECO_SumoStationMoon", "DECO_SumoStationStars",
                         "DECO_SumoStationArrays", "DECO_SumoStationShuttle" })
                if (Named(name) is Transform t && t.TryGetComponent(out Renderer r)) r.shadowCastingMode = ShadowCastingMode.Off;

            // Stars, the hull's windows and the beacons' lenses glow (the palette lit by itself).
            var glow = StationGlow();
            foreach (var t in all.Where(t => t.name == "DECO_SumoStationStars" || t.name == "DECO_SumoStationHullLights" || t.name.StartsWith("DECO_SumoStationBeacon_")))
                if (t.TryGetComponent(out Renderer r)) r.sharedMaterial = glow;

            // Warning beacons: each lens turns, carrying a red (the dock's: amber) light sweeping round.
            var beacons = FindAllPrefixed(arena, "DECO_SumoStationBeacon_");
            for (int i = 0; i < beacons.Length; i++)
            {
                var beacon = beacons[i];
                StationSpin(beacon, Vector3.up, 200f + 20f * i, i * 0.37f);
                bool amber = beacon.name.EndsWith("_4");
                int lamps = beacon.name.EndsWith("_3") ? 1 : 2;
                for (int k = 0; k < lamps; k++)
                {
                    var spot = new GameObject("Beacon light").AddComponent<Light>();
                    spot.transform.SetParent(beacon, false);
                    spot.transform.localPosition = Vector3.up * 0.25f;
                    spot.transform.localRotation = Quaternion.Euler(12f, k * 180f, 0f);
                    spot.type = LightType.Spot;
                    spot.spotAngle = 34f;
                    spot.innerSpotAngle = 12f;
                    spot.range = 24f;
                    spot.intensity = 28f;
                    spot.color = amber ? new Color(1f, 0.6f, 0.15f) : new Color(1f, 0.12f, 0.08f);
                    spot.shadows = LightShadows.None;
                }
            }

            // The sun's disc, far off where the light comes from (no collider, no shadow).
            var sun = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sun.name = "Station sun";
            Object.DestroyImmediate(sun.GetComponent<Collider>());
            sun.transform.SetParent(dressing, false);
            sun.transform.position = arena.position - Quaternion.Euler(StationSunAngles) * Vector3.forward * 700f;
            sun.transform.localScale = Vector3.one * 46f;
            var sunRenderer = sun.GetComponent<Renderer>();
            sunRenderer.sharedMaterial = StationSunMaterial();
            sunRenderer.shadowCastingMode = ShadowCastingMode.Off;
            sunRenderer.receiveShadows = false;
            Debug.Log($"[CarParty] {arena.name} dressed as the orbital station ({beacons.Length} beacons).");
        }

        static void StationSpin(Transform t, Vector3 axis, float degreesPerSecond, float phase)
        {
            if (!t) return;
            var spin = t.GetComponent<DriftSpin>();
            if (!spin) spin = t.gameObject.AddComponent<DriftSpin>();
            spin.Configure(axis, degreesPerSecond, phase);
        }

        static Material StationGlow()
        {
            string path = $"{Root}/Art/Arenas/Palette_Glow_Station.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            m.SetTexture("_BaseMap", palette);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.2f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", palette);
            m.SetColor("_EmissionColor", Color.white * 2.6f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material StationSunMaterial()
        {
            string path = $"{Root}/Art/Arenas/Station_Sun.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(1f, 0.97f, 0.9f) * 9f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

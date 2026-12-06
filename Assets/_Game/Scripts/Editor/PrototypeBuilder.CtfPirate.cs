using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Fx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Capture the flag's <b>Korsan Koyu</b> (Map_Ctf_Pirate): a pirate cove at golden hour, CtfPirateMap.fbx (CtfPirateMap.py), built round the mode's centre.
    /// The model is the whole field: sand and lagoon bed (SOLID_ ground), the two beached ships with the flags' decks, their gangplanks and the plank bridges (SOLID_ decks),
    /// the cliffs' wall and the obstacles (COL_), the sea's sheet (WATER_), the loose props (BRK_).
    /// The scene adds the light (<see cref="DriftAtmosphere"/>, a low sun from the sea), the water's material, the waterfall's mist, lamps in the tunnel and on the sterns,
    /// palms and anchored ships rocking (<see cref="PortSway"/>), pennants (<see cref="DriftWave"/>), gulls circling (<see cref="DriftSpin"/>),
    /// and the <see cref="MapLinks"/> giving CaptureTheFlagMode its two base markers and each team's starts. The helpers shared with Mars Üssü are in PrototypeBuilder.CtfMars.cs.
    /// Built again when the model changes (<see cref="BuildCtfPirateIfOutOfDate"/>); <see cref="RegisterCtfScenes"/> names it among the mode's map scenes and puts it in the build.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int CtfPirateVersion = 5;
        public const string CtfPirateScene = "Map_Ctf_Pirate";
        const string CtfPirateModelPath = Root + "/Art/Arenas/CtfPirateMap.fbx";
        const string CtfPirateStampPrefix = "CtfPirate #";
        // half the field, as the model's outline has it (CtfPirateMap.py HX, HY)
        static readonly Vector2 CtfPirateHalf = new(70f, 38f);

        // the light comes low over the sea from the south, 21 degrees up (CtfPirateMap.py SUN_EL, SUN_AZ)
        static readonly Vector3 CtfPirateSun = new(21f, 167f, 0f);

        static string CtfPiratePath => $"{MapsFolder}/{CtfPirateScene}.unity";

        // kg, a rolling shape or a box, what a hit sounds like: by loose prop type (BRK_<type>_nn)
        static readonly Dictionary<string, (float mass, bool round, Impact.ImpactSurface surface)> CtfPirateProps = new()
        {
            ["barrel"] = (34f, true, Impact.ImpactSurface.Wood),
            ["keg"] = (14f, true, Impact.ImpactSurface.Wood),
            ["crate"] = (24f, false, Impact.ImpactSurface.Wood),
            ["chest"] = (38f, false, Impact.ImpactSurface.Wood),
            ["ball"] = (20f, true, Impact.ImpactSurface.MetalBarrier),
            ["buoy"] = (10f, true, Impact.ImpactSurface.Plastic),
            ["basket"] = (5f, true, Impact.ImpactSurface.Soft),
        };

        /// <summary>Model present, scene missing or built from another model / centre / version</summary>
        public static bool CtfPirateOutOfDate()
        {
            if (!File.Exists(CtfPirateModelPath)) return false;
            return !File.Exists(CtfPiratePath)
                   || !File.ReadAllText(CtfPiratePath).Contains("m_Name: " + CtfPirateStampPrefix + CtfMarsPirateStamp(CtfPirateModelPath, CtfPirateVersion));
        }

        public static void BuildCtfPirateIfOutOfDate()
        {
            if (!CtfPirateOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildCtfPirateScene();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>The upkeep's step: the scene when stale, then the mode's map list and the build (no-ops when they hold)</summary>
        public static void UpdateCtfPirate()
        {
            BuildCtfPirateIfOutOfDate();
            RegisterCtfScenes();
        }

        [MenuItem("Car Party/Maps/Ctf/Rebuild Korsan Koyu")]
        public static void BuildCtfPirate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildCtfPirateScene();
                RegisterCtfScenes();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (!Application.isBatchMode && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>From the command line: builds, registers and checks the scene (<c>-executeMethod CarParty.EditorTools.PrototypeBuilder.BuildAndCheckCtfPirate</c>)</summary>
        public static void BuildAndCheckCtfPirate()
        {
            BuildCtfPirateScene();
            RegisterCtfScenes();
            bool ok = CheckCtfPirate();
            Debug.Log($"[CarParty] Ctf Pirate check: {(ok ? "PASS" : "FAIL")}");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        static void BuildCtfPirateScene()
        {
            Vector3 origin = CtfMarsPirateCentre();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(CtfPirateModelPath, "CtfPirate", origin);
            new GameObject(CtfPirateStampPrefix + CtfMarsPirateStamp(CtfPirateModelPath, CtfPirateVersion));

            CtfPirateLook(root.transform);
            int props = CtfMarsPirateLooseProps(root.transform, CtfPirateProps);
            int air = CtfPirateAir(root.transform);
            int moving = CtfPirateRig(root.transform);
            var links = CtfMarsPirateLinks(root.transform);

            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            int colliders = root.GetComponentsInChildren<Collider>(true).Length, renderers = root.GetComponentsInChildren<Renderer>(true).Length;
            SaveWithNetworkIds(scene, CtfPiratePath);
            Debug.Log($"[CarParty] {CtfPirateScene} built from {CtfPirateModelPath} at {origin}: {renderers} renderers, {colliders} colliders, {props} loose props, " +
                      $"{air} emitters and lamps, {moving} things moving, {links} starts linked.");
        }

        // the palette's variants: lit windows, embers and lamps, the hoard's gold; the sea's own material; the land beyond the rim throws no shadow
        static void CtfPirateLook(Transform root)
        {
            var glow = MapGlowMaterial("Palette_CtfPirate_Glow", 2.3f, 0.14f);
            var gold = CtfMarsPirateMaterial("CtfPirate", "Gloss", 0.78f, 0f);
            gold.SetFloat("_Metallic", 0.75f);
            EditorUtility.SetDirty(gold);
            var water = CtfPirateWaterMaterial();
            var sand = CtfPirateSandMaterial(root.position.y);
            var rock = CtfPirateRockMaterial("CtfPirate_Rock", false);
            var skull = CtfPirateRockMaterial("CtfPirate_Skull", true);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.EndsWith("_ground") || n.EndsWith("_terrain")) r.sharedMaterial = sand;
                else if (n.EndsWith("_cliff")) r.sharedMaterial = rock;
                else if (n.EndsWith("_rock")) r.sharedMaterial = skull;
                if (n.StartsWith("WATER_"))
                {
                    r.sharedMaterial = water;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (n.Contains("_glow_"))
                {
                    r.sharedMaterial = glow;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (n.Contains("_gloss_")) r.sharedMaterial = gold;
                else if (n.EndsWith("_falls"))
                {
                    var falls = MapFallsMaterial("CtfPirate_Falls", r);
                    falls.SetColor("_WaterColor", new Color(0.56f, 0.86f, 0.84f));
                    falls.SetColor("_DeepColor", new Color(0.22f, 0.62f, 0.64f));
                    falls.SetColor("_FoamColor", new Color(1f, 0.97f, 0.92f));
                    r.sharedMaterial = falls;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                if (n.Contains("_terrain")) r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // the beaches, the bars and the lagoon's bed: the palette's pale sand shades (plaster and plastic on other maps) drawn as one warm sand, rippled by the wind,
        // darker and smooth where the water wets it and under it; what is steep, and the rock shades, bare rock (waterY: the sea's level by the model's WATER_Z)
        static Material CtfPirateSandMaterial(float originY)
        {
            var m = MapGroundMaterial("CtfPirate_Sand", 0,
                ("E6D3A8 E2CFA3 EBDDBE D9C79E C8B88C B5A784", GroundSand, "EACB92"),
                ("8C7F6B 8D8478 7D746A B5AD98 6F6A5C 575246 5B5146", GroundRock, null));
            m.SetFloat("_Soften", 0.55f);
            m.SetFloat("_MacroSize", 18f);
            m.SetColor("_MacroColor", new Color(0.92f, 0.86f, 0.76f));
            m.SetFloat("_MacroAmount", 0.6f);
            m.SetFloat("_Grain", 0.5f);
            m.SetFloat("_RippleLength", 0.55f);
            m.SetFloat("_Ripples", 0.26f);
            m.SetFloat("_WindAngle", 100f);
            m.SetFloat("_Speckle", 0.35f);
            m.SetFloat("_WetLevel", originY - 0.08f);
            m.SetFloat("_WetBand", 0.075f);
            m.SetColor("_WetColor", new Color(0.76f, 0.66f, 0.54f));
            m.SetFloat("_Cracks", 0.4f);
            m.SetFloat("_Blotches", 0.45f);
            m.SetFloat("_Weathering", 0.6f);
            return m;
        }

        // the cove's wall, and the stacks and the skull: weathered rock in the cells' own colours, the skull's bone shades (stone blocks and concrete on other maps)
        // drawn as two tones of one pale rock. The grass on the wall's ledges stays the palette's, as the land's beside it; on the skull's crown and the stacks
        // (mossy: the palette gave every quad of it another green and another surface) it is one rough green.
        static Material CtfPirateRockMaterial(string file, bool mossy)
        {
            const string greens = "6EAD4D 579940 78B35E 4F8F45 38853D 3F7A3A 266B33 2F4A2B";
            var m = MapGroundMaterial(file, GroundRock,
                ("EAE6DC F0ECE0", GroundRock, "E0D6C0"),
                ("D8D1BE D9D9D3", GroundRock, "D2C7AE"),
                mossy ? (greens, GroundRough, "5E9E45") : (greens, 0, null));
            m.SetFloat("_Clumps", 0.5f);
            m.SetFloat("_Soften", 0f);
            m.SetFloat("_MacroSize", 9f);
            m.SetColor("_MacroColor", new Color(0.84f, 0.8f, 0.72f));
            m.SetFloat("_MacroAmount", 0.7f);
            m.SetFloat("_Grain", 0.45f);
            m.SetFloat("_Cracks", 0.55f);
            m.SetFloat("_CrackSize", 2.4f);
            m.SetFloat("_Blotches", 0.5f);
            m.SetFloat("_Weathering", 1.2f);
            return m;
        }

        // the maps' water on the sheet's vertex colours (red: lace of foam at the shores, blue: how much swell): a warm turquoise lagoon knee deep over its sand,
        // foam where it meets the beaches and the hulls, dark and a low swell outside the reef
        static Material CtfPirateWaterMaterial()
        {
            var m = MapWaterMaterial("CtfPirate_Water", flow: false);
            m.SetColor("_ShallowColor", new Color(0.2f, 0.7f, 0.64f));
            m.SetColor("_DeepColor", new Color(0.03f, 0.4f, 0.46f));
            m.SetColor("_SkyZenith", new Color(0.52f, 0.56f, 0.72f));
            m.SetColor("_FoamColor", new Color(1f, 0.96f, 0.9f));
            m.SetFloat("_DepthFade", 1.5f);
            m.SetFloat("_Clarity", 0.9f);
            m.SetFloat("_BedTint", 0.5f);
            m.SetFloat("_Reflection", 0.4f);
            m.SetFloat("_FoamWidth", 0.13f);
            m.SetFloat("_FoamStrength", 1f);
            m.SetFloat("_VertexFoam", 0.5f);
            m.SetFloat("_CrestFoam", 0.14f);
            m.SetFloat("_RippleSize", 7f);
            m.SetFloat("_RippleStrength", 0.3f);
            m.SetFloat("_RippleSpeed", 0.3f);
            m.SetFloat("_Refraction", 0.035f);
            m.SetFloat("_Caustics", 0.7f);
            m.SetFloat("_Gloss", 320f);
            m.SetFloat("_Glint", 2f);
            m.SetFloat("_WaveHeight", 0.3f);
            m.SetFloat("_WaveLength", 30f);
            m.SetFloat("_WaveSpeed", 0.8f);
            m.SetFloat("_WindAngle", 200f);
            return m;
        }

        // golden hour; the waterfall's mist (MK_MIST_), warm lamps in the tunnel and on the ships' sterns (MK_LAMP_)
        static int CtfPirateAir(Transform root)
        {
            var air = new GameObject("Air").transform;
            air.SetParent(root, false);
            int count = 0;

            var spray = CreateFxMaterial("CtfPirateMist", additive: false, SoftParticleTexture());
            spray.SetColor("_BaseColor", new Color(1f, 0.97f, 0.92f, 0.22f));
            EditorUtility.SetDirty(spray);
            foreach (var mark in FindAllPrefixed(root, "MK_MIST_"))
            {
                var mist = CtfMarsPirateParticles(air, "Mist " + mark.name, mark.position, spray, 36);
                mist.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                var main = mist.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var emission = mist.emission;
                emission.rateOverTime = 7f;
                var shape = mist.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 50f;
                shape.radius = 2.6f;
                var grow = mist.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2f));
                CtfMarsPirateFade(mist, 0.2f, 0.45f);
                mist.Play(true);
                count++;
            }

            foreach (var mark in FindAllPrefixed(root, "MK_LAMP_"))
            {
                bool tunnel = mark.name.Contains("tunnel");
                var go = new GameObject("Lamp " + mark.name);
                go.transform.SetParent(air, false);
                go.transform.position = mark.position;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = tunnel ? new Color(1f, 0.8f, 0.42f) : new Color(1f, 0.74f, 0.42f);
                light.range = tunnel ? 15f : 14f;
                light.intensity = tunnel ? 3.2f : 2.2f;
                light.shadows = LightShadows.None;
                count++;
            }

            // golden hour with clear air: a warm sun under a sky still blue overhead, the shade lit by that sky and not by an orange haze, so the colours keep apart
            root.gameObject.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky().Sky(SkyStyle.GoldenHour).Configure(CtfPirateSun, new Color(1f, 0.82f, 0.6f), 1.55f,
                new Color(0.93f, 0.8f, 0.68f), 0.0009f, new Color(0.34f, 0.5f, 0.78f),
                new Color(0.5f, 0.58f, 0.74f), new Color(0.82f, 0.7f, 0.58f), new Color(0.34f, 0.3f, 0.28f), 1.05f);
            return count;
        }

        // palms rock on their feet, ships and boats on the water (_sway_, each its own object with its origin there); pennants swing about their hoists (_wave_);
        // gulls (_gull_) circle over the lagoon, each on its own turning arm
        static int CtfPirateRig(Transform root)
        {
            int count = 0;
            foreach (var t in FindAllPrefixed(root, "DECO_CtfPirateMap_sway_"))
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                var sway = t.gameObject.AddComponent<PortSway>();
                if (t.name.Contains("_palm_")) sway.Configure(0f, 1.5f, 1.1f, 5.2f + count % 4 * 0.6f, count * 1.37f);
                else if (t.name.Contains("_ship_")) sway.Configure(0.22f, 2.2f, 0.9f, 6.5f, count * 2.1f);
                else sway.Configure(0.06f, 4f, 2f, 3.4f, count * 1.1f);
                count++;
            }
            int k = 0;
            foreach (var t in FindAllPrefixed(root, "DECO_CtfPirateMap_wave_"))
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                t.gameObject.AddComponent<DriftWave>().Configure(Vector3.up, 15f, 2.3f + k % 3 * 0.35f, k * 0.7f);
                k++;
                count++;
            }
            var middle = FindPrefixed(root, "MK_GULLS");
            var gulls = FindAllPrefixed(root, "DECO_CtfPirateMap_gull_");
            for (int i = 0; i < gulls.Length; i++)
            {
                var bird = gulls[i];
                GameObjectUtility.SetStaticEditorFlags(bird.gameObject, 0);
                var shadowless = bird.GetComponent<Renderer>();
                if (shadowless) shadowless.shadowCastingMode = ShadowCastingMode.Off;
                // the model's beak points to -Z: the way a point on the +X arm travels when the arm turns the positive way
                float speed = (i % 2 == 0 ? 1f : -1f) * (9f + i * 1.3f);
                var arm = new GameObject("Gull arm " + (i + 1)).transform;
                arm.SetParent(root, false);
                arm.position = (middle ? middle.position : root.position) + new Vector3((i % 3 - 1) * 9f, 0f, (i % 2 - 0.5f) * 14f);
                float height = bird.position.y - arm.position.y;
                bird.SetParent(arm, false);
                bird.localPosition = new Vector3(20f + i * 4.5f, height, 0f);
                bird.localRotation = Quaternion.Euler(0f, speed > 0f ? 0f : 180f, speed > 0f ? -14f : 14f);
                arm.gameObject.AddComponent<DriftSpin>().Configure(Vector3.up, speed, i * 9f);
                count++;
            }
            return count;
        }

        public static bool CheckCtfPirate() => CtfMarsPirateCheck("CtfPirate", CtfPiratePath, CtfPirateScene, CtfPirateHalf, 20, (roots, origin, fail) =>
        {
            int swaying = roots.SelectMany(r => r.GetComponentsInChildren<PortSway>(true)).Count();
            int pennants = roots.SelectMany(r => r.GetComponentsInChildren<DriftWave>(true)).Count();
            int gulls = roots.SelectMany(r => r.GetComponentsInChildren<DriftSpin>(true)).Count();
            int lamps = roots.SelectMany(r => r.GetComponentsInChildren<Light>(true)).Count(l => l.type == LightType.Point);
            var air = roots.SelectMany(r => r.GetComponentsInChildren<DriftAtmosphere>(true)).FirstOrDefault();
            var sea = roots.SelectMany(r => r.GetComponentsInChildren<Renderer>(true)).FirstOrDefault(r => r.name.StartsWith("WATER_"));
            bool wet = sea && sea.sharedMaterial && sea.sharedMaterial.shader.name == "CarParty/Map Water" && sea.GetComponent<MeshFilter>().sharedMesh.colors32.Length > 0;
            if (swaying < 20 || pennants < 4 || gulls < 5 || lamps < 3 || !air || !wet) fail("the palms, pennants, gulls, lamps, the air or the sea are missing");

            // a flag is brought home on the deck only: the sand beside a hull lies more than the mode's 3 m of capture height (and a car's own half metre) under the flag
            var hits = new RaycastHit[32];
            float least = float.MaxValue;
            var links = roots.SelectMany(r => r.GetComponentsInChildren<MapLinks>(true)).FirstOrDefault();
            foreach (var home in links ? links.Links.Where(l => l.field is "redBase" or "blueBase").SelectMany(l => l.values).OfType<Transform>() : Enumerable.Empty<Transform>())
                for (int a = 0; a < 24; a++)
                {
                    Vector3 at = home.position + Quaternion.Euler(0f, a * 15f, 0f) * Vector3.forward * 7.9f;
                    int n = Physics.RaycastNonAlloc(at + Vector3.up * 12f, Vector3.down, hits, 40f, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                    {
                        if (hits[i].collider.attachedRigidbody || hits[i].normal.y < 0.7f) continue;
                        float under = home.position.y - hits[i].point.y;
                        if (under > 1.5f) least = Mathf.Min(least, under);
                    }
                }
            if (least < 3.6f) fail($"ground {least:F1} m under a flag within its capture circle: a flag could be brought home from below the deck");
            return $"Rig check: {swaying} swaying, {pennants} pennants, {gulls} gulls, {lamps} lamps, atmosphere {(air ? "set" : "MISSING")}, sea {(wet ? "set" : "MISSING")}; " +
                   $"nearest ground under a deck's capture circle {(least == float.MaxValue ? "none" : least.ToString("F1") + " m down")}";
        });
    }
}

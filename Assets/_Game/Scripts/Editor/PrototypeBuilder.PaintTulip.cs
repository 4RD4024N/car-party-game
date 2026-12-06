using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The paint war's <b>Lale Bahçesi</b> (Map_Paint_Tulip, PaintMode's third arena): a spring tulip farm in the polder, PaintTulip.fbx (PaintTulip.py),
    /// built round PaintMode's floor centre. The meadow is an oval inside the 120 m paint square: a kerb with the tulip beds behind it on three sides,
    /// a timber quay on the canal on the fourth (the paint layer stops there), the mill, the barn and the fields beyond.
    /// The scene holds the model, the meadow's picture on its sheet, the canal's still water, the see-through paint layer's material, the loose props a car knocks over,
    /// its light (<see cref="DriftAtmosphere"/>: a spring day, a light pale-blue haze), the quay's lamps, the farmhouse's smoke, the mill's turning sails,
    /// and the <see cref="MapLinks"/> giving PaintMode the layer. What it shares with the other arenas is in PrototypeBuilder.PaintArenas.cs.
    /// Built again when the model changes (<see cref="UpdatePaintTulip"/>, from the upkeep).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int PaintTulipVersion = 1;
        const string PaintTulipName = "PaintTulip";
        public const string PaintTulipScene = "Map_Paint_Tulip";

        // the light travels toward the mill's side and down, 47 degrees up (PaintTulip.py SUN_EL, SUN_AZ)
        static readonly Vector3 PaintTulipSun = new(47f, 218f, 0f);

        // kg, whether it rolls, what it sounds like; cars are ~800-1900 kg
        static readonly Dictionary<string, (float mass, bool round, Impact.ImpactSurface surface)> PaintTulipProps = new()
        {
            ["pot"] = (32f, true, Impact.ImpactSurface.Concrete),
            ["crate"] = (16f, false, Impact.ImpactSurface.Wood),
            ["churn"] = (26f, true, Impact.ImpactSurface.MetalBarrier),
            ["cart"] = (120f, false, Impact.ImpactSurface.Wood),
            ["bale"] = (28f, false, Impact.ImpactSurface.Soft),
            ["barrow"] = (38f, false, Impact.ImpactSurface.MetalBarrier),
            ["fence"] = (30f, false, Impact.ImpactSurface.Wood),
            ["bike"] = (18f, false, Impact.ImpactSurface.MetalBarrier),
        };

        /// <summary>The upkeep's step: the scene when stale, then PaintMode's map list and the build (no-ops when they hold)</summary>
        public static void UpdatePaintTulip()
        {
            if (PaintArenaOutOfDate(PaintTulipName, PaintTulipScene, PaintTulipVersion)) PaintArenaKeepingScenes(BuildPaintTulipScene, restoreInBatch: true);
            RegisterPaintFactory();
        }

        [MenuItem("Car Party/Maps/Paint/Rebuild Lale Bahçesi")]
        public static void BuildPaintTulip()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PaintArenaKeepingScenes(() =>
            {
                BuildPaintTulipScene();
                RegisterPaintFactory();
            }, restoreInBatch: false);
        }

        /// <summary>From the command line: builds, registers and checks the scene (<c>-executeMethod CarParty.EditorTools.PrototypeBuilder.BuildAndCheckPaintTulip</c>)</summary>
        public static void BuildAndCheckPaintTulip()
        {
            BuildPaintTulipScene();
            RegisterPaintFactory();
            bool ok = CheckPaintTulip();
            Debug.Log($"[CarParty] Paint tulip garden check: {(ok ? "PASS" : "FAIL")}");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        static void BuildPaintTulipScene() => BuildPaintArenaScene(PaintTulipName, PaintTulipScene, PaintTulipVersion, (root, origin) =>
        {
            var layer = PaintTulipLook(root);
            int props = CtfMarsPirateLooseProps(root, PaintTulipProps);
            int air = PaintTulipAir(root);
            int moving = PaintArenaSpinners(root, _ => 13f);    // the mill's sails: a turn in half a minute
            return (layer, $"{props} loose props, {air} lamps and smokes, {moving} things turning");
        });

        // the meadow's picture, the canal's water, lit windows and lamps, the see-through paint layer; the land, the far fields and the clouds throw no shadow
        static Renderer PaintTulipLook(Transform root)
        {
            var glow = MapGlowMaterial("Palette_PaintTulip_Glow", 1.5f);
            var water = PaintTulipWaterMaterial();
            var floor = PaintArenaFloorMaterial(PaintTulipName);
            if (floor)
            {
                // mown grass over the picture's tracks and daisies, soft
                floor.SetFloat("_Smoothness", 0.08f);
                floor.SetFloat("_NormalStrength", 0.8f);
                floor.SetFloat("_Weathering", 0.3f);
            }
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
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
                else if (n.EndsWith("_floor") && floor) r.sharedMaterial = floor;

                if (n.Contains("_terrain") || n.EndsWith("_clouds")) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return PaintArenaLayer(root, PaintTulipName);
        }

        // a still polder canal: green-brown, shallow (its bed a metre down), the sky on it; no flow, no swell (the sheet's vertex colours are black)
        static Material PaintTulipWaterMaterial()
        {
            var m = MapWaterMaterial("PaintTulip_Water", flow: false);
            m.SetColor("_ShallowColor", new Color(0.34f, 0.56f, 0.5f));
            m.SetColor("_DeepColor", new Color(0.08f, 0.24f, 0.28f));
            m.SetColor("_SkyZenith", new Color(0.4f, 0.6f, 0.88f));
            m.SetColor("_FoamColor", new Color(0.93f, 0.97f, 0.95f));
            m.SetFloat("_DepthFade", 0.9f);
            m.SetFloat("_Clarity", 0.7f);
            m.SetFloat("_BedTint", 0.4f);
            m.SetFloat("_Reflection", 0.65f);
            m.SetFloat("_FoamWidth", 0.06f);
            m.SetFloat("_FoamStrength", 0.35f);
            m.SetFloat("_VertexFoam", 0f);
            m.SetFloat("_CrestFoam", 0f);
            m.SetFloat("_RippleSize", 5f);
            m.SetFloat("_RippleStrength", 0.2f);
            m.SetFloat("_RippleSpeed", 0.12f);
            m.SetFloat("_Refraction", 0.02f);
            m.SetFloat("_Caustics", 0.25f);
            m.SetFloat("_WaveHeight", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // a spring day: the quay's lamps and the stall's sign lit low (MK_LAMP_), the farmhouse's chimney smoking (MK_SMOKE_), a clear sky with a light pale-blue haze
        static int PaintTulipAir(Transform root)
        {
            var air = new GameObject("Air").transform;
            air.SetParent(root, false);
            var lamps = FindAllPrefixed(root, "MK_LAMP_");
            foreach (var mark in lamps)
            {
                var light = new GameObject("Lamp " + mark.name).AddComponent<Light>();
                light.transform.SetParent(air, true);
                light.transform.position = mark.position;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.86f, 0.6f);
                light.range = 14f;
                light.intensity = 16f;
                light.shadows = LightShadows.None;
            }

            var puff = CreateFxMaterial("PaintTulipSmoke", additive: false, SoftParticleTexture());
            puff.SetColor("_BaseColor", new Color(0.95f, 0.95f, 0.96f, 0.36f));
            EditorUtility.SetDirty(puff);
            var smokes = FindAllPrefixed(root, "MK_SMOKE_");
            foreach (var mark in smokes) PaintArenaSmoke(air, mark, puff, new Vector2(0.5f, 0.9f), 2.2f, new Vector3(0.6f, 0f, 0.35f));

            root.gameObject.AddComponent<DriftAtmosphere>().Within(900f).ClearToSky().Sky(SkyStyle.Day).Configure(PaintTulipSun, new Color(1f, 0.96f, 0.87f), 1.25f,
                new Color(0.78f, 0.87f, 0.96f), 0.0009f, new Color(0.3f, 0.54f, 0.88f),
                new Color(0.6f, 0.74f, 0.95f), new Color(0.76f, 0.84f, 0.8f), new Color(0.42f, 0.5f, 0.36f), 1f);
            return lamps.Length + smokes.Length;
        }

        /// <summary>
        /// Checks the built scene: PaintMode's contract (<see cref="CheckPaintArenaContract"/>), the paint layer stopping at the quay, the canal's still water under the floor's level,
        /// the meadow's picture on its sheet, and the mill's sails turning about their hub across the shaft.
        /// </summary>
        public static bool CheckPaintTulip()
        {
            bool ok = true;
            void Fail(string what)
            {
                ok = false;
                Debug.LogError("[PaintTulip] FAIL " + what);
            }

            Vector3 origin = PaintFactoryOrigin();
            var roots = CheckPaintArenaContract(PaintTulipName, PaintTulipScene, PaintTulipProps, Fail);
            var renderers = roots.SelectMany(r => r.GetComponentsInChildren<Renderer>(true)).ToArray();
            var all = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();

            var water = renderers.FirstOrDefault(r => r.name.StartsWith("WATER_"));
            var floor = renderers.FirstOrDefault(r => r.name.EndsWith("_floor"));
            var layer = renderers.FirstOrDefault(r => r.name.StartsWith("PAINT_Layer"));
            if (!water || !water.sharedMaterial || water.sharedMaterial.shader.name != "CarParty/Map Water" || water.sharedMaterial.IsKeywordEnabled("_FLOW")) Fail("the canal has no still water");
            else if (water.bounds.max.y - origin.y > -0.01f) Fail($"the canal's water is at {water.bounds.max.y - origin.y:F2}, not under the floor");
            // PaintTulip.py: the quay's edge at 48 m, the layer to 0.2 m past it, the canal from 48.5 m (Unity -z)
            else if (layer && Mathf.Abs(layer.bounds.min.z - origin.z + 48.2f) > 0.25f) Fail($"the paint layer ends at z {layer.bounds.min.z - origin.z:F2}, not on the quay short of the canal");
            if (!floor || !floor.sharedMaterial || floor.sharedMaterial.name != PaintTulipName + "_Floor" || !floor.sharedMaterial.GetTexture("_BaseMap")) Fail("the meadow's sheet has no picture");
            int glowing = renderers.Count(r => r.name.Contains("_glow_") && r.sharedMaterial && r.sharedMaterial.shader.name == "CarParty/Map Glow");
            if (glowing < 3) Fail($"{glowing} lit meshes, not the lamps', the dyke's and the field's");
            Debug.Log($"[PaintTulip] Look check: water {(water ? water.name : "NONE")} top {(water ? water.bounds.max.y - origin.y : 0f):F2}, " +
                      $"the layer from z {(layer ? layer.bounds.min.z - origin.z : 0f):F2}, floor material {(floor && floor.sharedMaterial ? floor.sharedMaterial.name : "NONE")}, {glowing} lit meshes, " +
                      $"{all.Count(t => t.name.StartsWith("Lamp "))} lamps, {all.Count(t => t.name.StartsWith("Smoke "))} smokes");

            var sails = roots.SelectMany(r => r.GetComponentsInChildren<DriftSpin>(true)).FirstOrDefault(s => s.name.Contains("_spinY_sails"));
            var hub = all.FirstOrDefault(t => t.name == "MK_MILL_HUB");
            if (!sails || !hub) Fail("the mill has no turning sails or no hub marker");
            else
            {
                float off = Vector3.Distance(sails.transform.position, hub.position);
                var axis = sails.transform.TransformDirection(new SerializedObject(sails).FindProperty("axis").vector3Value).normalized;
                var size = sails.GetComponent<Renderer>().bounds.size;
                Debug.Log($"[PaintTulip] Mill check: the sails' origin {off:F2} m from the hub, turning about {axis:F2}, their span {size:F1}");
                if (off > 0.1f) Fail("the sails do not turn about the hub");
                if (Mathf.Abs(axis.y) > 0.1f) Fail("the sails' shaft is not level (export axes?)");
                // the sails lie across the shaft: thin along it, wide and tall across
                if (Mathf.Abs(axis.z) * size.z + Mathf.Abs(axis.x) * size.x > 4f || size.y < 15f) Fail("the sails do not lie across their shaft");
            }
            return ok;
        }
    }
}

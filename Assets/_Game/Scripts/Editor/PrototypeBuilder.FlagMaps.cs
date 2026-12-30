using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    // what a flag field built elsewhere (FlagGen) needs of the game: its place, its links to the mode, loose things, its checks
    public static partial class PrototypeBuilder
    {
        /// <summary>Capture the flag's fields built from the shared flag kit, in the mode's list order; with how many loose things each has at least.</summary>
        static readonly (string scene, int loose)[] CtfKitScenes = { ("Map_Flag_Golf", 20), ("Map_Flag_Forest", 20), ("Map_Flag_Pirate", 30), ("Map_Flag_Mars", 20) };

        public static Vector3 FlagCentre => CtfLandOrigin();

        /// <summary>Bodies, weights and network identities for what stands under the root's "Loose", then the mode's links to the markers.</summary>
        public static void FlagLinks(Transform root)
        {
            var loose = root.Find("Loose");
            if (loose)
            {
                SetupPrefixedObjects(loose.gameObject, loose.GetComponentInChildren<Renderer>().sharedMaterial);
                Physics.SyncTransforms();
                CtfLandSetLoose(loose, root.name switch { "Forest" => FlagForestLoose, "Pirate" => FlagPirateLoose, "Mars" => FlagMarsLoose, _ => FlagGolfLoose });
            }
            CtfLandLinks(root);
        }

        static readonly Dictionary<string, CtfLandLoose> FlagGolfLoose = new()
        {
            ["stake"] = new CtfLandLoose
            {
                mass = 2.5f, surface = Impact.ImpactSurface.Plastic, weightAt = 0.16f,
                boxes = new[] { (new Vector3(0f, 0.04f, 0f), new Vector3(0.36f, 0.08f, 0.36f)), (new Vector3(0f, 0.5f, 0f), new Vector3(0.11f, 0.95f, 0.11f)) },
            },
            ["flagpin"] = new CtfLandLoose
            {
                mass = 3f, surface = Impact.ImpactSurface.Plastic, weightAt = 0.18f,
                boxes = new[] { (new Vector3(0f, 0.04f, 0f), new Vector3(0.34f, 0.08f, 0.34f)), (new Vector3(0f, 0.75f, 0f), new Vector3(0.08f, 1.5f, 0.08f)) },
            },
            ["sign"] = new CtfLandLoose
            {
                mass = 8f, surface = Impact.ImpactSurface.Wood, weightAt = 0.25f,
                boxes = new[]
                {
                    (new Vector3(0f, 0.06f, 0f), new Vector3(0.34f, 0.12f, 0.34f)), (new Vector3(0f, 0.68f, 0f), new Vector3(0.1f, 1.35f, 0.1f)),
                    (new Vector3(0f, 1.15f, 0f), new Vector3(1.15f, 0.4f, 0.14f)),
                },
            },
            ["bench"] = new CtfLandLoose { mass = 32f, surface = Impact.ImpactSurface.Wood },
            ["sandbag"] = new CtfLandLoose { mass = 24f, surface = Impact.ImpactSurface.Soft },
            ["bucket"] = new CtfLandLoose { mass = 6f, surface = Impact.ImpactSurface.Plastic, radius = 0.33f, height = 0.72f },
            ["bin"] = new CtfLandLoose { mass = 10f, surface = Impact.ImpactSurface.MetalBarrier, radius = 0.31f, height = 0.88f },
        };

        static readonly Dictionary<string, CtfLandLoose> FlagForestLoose = new()
        {
            ["crate"] = new CtfLandLoose { mass = 16f, surface = Impact.ImpactSurface.Wood },
            ["barrel"] = new CtfLandLoose { mass = 20f, surface = Impact.ImpactSurface.Wood, radius = 0.38f, height = 0.95f },
            ["log"] = new CtfLandLoose { mass = 12f, surface = Impact.ImpactSurface.Wood },
            ["chair"] = new CtfLandLoose { mass = 4f, surface = Impact.ImpactSurface.Wood },
            ["fence"] = new CtfLandLoose
            {
                mass = 11f, surface = Impact.ImpactSurface.Wood, weightAt = 0.3f,
                boxes = new[] { (new Vector3(0f, 0.035f, 0f), new Vector3(2.3f, 0.07f, 0.72f)), (new Vector3(0f, 0.6f, 0f), new Vector3(2.4f, 1.05f, 0.16f)) },
            },
            ["lantern"] = new CtfLandLoose
            {
                mass = 4f, surface = Impact.ImpactSurface.MetalBarrier, weightAt = 0.2f,
                boxes = new[]
                {
                    (new Vector3(0f, 0.03f, 0f), new Vector3(0.32f, 0.06f, 0.32f)), (new Vector3(0f, 0.6f, 0f), new Vector3(0.08f, 1.1f, 0.08f)),
                    (new Vector3(0f, 1.36f, 0f), new Vector3(0.26f, 0.44f, 0.26f)),
                },
            },
        };

        static readonly Dictionary<string, CtfLandLoose> FlagPirateLoose = new()
        {
            ["barrel"] = new CtfLandLoose { mass = 34f, surface = Impact.ImpactSurface.Wood, radius = 0.4f, height = 1f },
            ["keg"] = new CtfLandLoose { mass = 14f, surface = Impact.ImpactSurface.Wood, radius = 0.27f, height = 0.62f },
            ["crate"] = new CtfLandLoose { mass = 24f, surface = Impact.ImpactSurface.Wood },
            ["chest"] = new CtfLandLoose { mass = 38f, surface = Impact.ImpactSurface.Wood },
            ["ball"] = new CtfLandLoose { mass = 20f, surface = Impact.ImpactSurface.MetalBarrier, radius = 0.3f, height = 0.6f },
            ["buoy"] = new CtfLandLoose { mass = 10f, surface = Impact.ImpactSurface.Plastic, radius = 0.45f, height = 1.2f, weightAt = 0.3f },
            ["basket"] = new CtfLandLoose { mass = 5f, surface = Impact.ImpactSurface.Soft, radius = 0.42f, height = 0.52f },
        };

        static readonly Dictionary<string, CtfLandLoose> FlagMarsLoose = new()
        {
            ["crate"] = new CtfLandLoose { mass = 28f, surface = Impact.ImpactSurface.Plastic },
            ["barrel"] = new CtfLandLoose { mass = 36f, surface = Impact.ImpactSurface.MetalBarrier, radius = 0.36f, height = 0.95f },
            ["canister"] = new CtfLandLoose { mass = 22f, surface = Impact.ImpactSurface.MetalBarrier, radius = 0.28f, height = 1.2f },
            ["cone"] = new CtfLandLoose
            {
                mass = 4f, surface = Impact.ImpactSurface.Plastic, weightAt = 0.15f,
                boxes = new[] { (new Vector3(0f, 0.04f, 0f), new Vector3(0.44f, 0.08f, 0.44f)), (new Vector3(0f, 0.38f, 0f), new Vector3(0.2f, 0.62f, 0.2f)) },
            },
            ["panel"] = new CtfLandLoose
            {
                mass = 24f, surface = Impact.ImpactSurface.MetalBarrier, weightAt = 0.3f,
                boxes = new[] { (new Vector3(0f, 0.05f, 0f), new Vector3(1.5f, 0.1f, 1f)), (new Vector3(0f, 0.75f, 0f), new Vector3(1.7f, 1.1f, 0.4f)) },
            },
            ["antenna"] = new CtfLandLoose
            {
                mass = 16f, surface = Impact.ImpactSurface.MetalBarrier, weightAt = 0.3f,
                boxes = new[] { (new Vector3(0f, 0.1f, 0f), new Vector3(0.9f, 0.2f, 0.9f)), (new Vector3(0f, 1f, 0f), new Vector3(0.2f, 1.9f, 0.2f)) },
            },
            ["case"] = new CtfLandLoose { mass = 12f, surface = Impact.ImpactSurface.Plastic },
        };

        // water, fire and air for the fields, on the game's own shaders
        public static Material FlagWater(string file, bool flow) => MapWaterMaterial(file, flow);
        public static Material FlagFalls(string file, Renderer sheet) => MapFallsMaterial(file, sheet);
        public static void FlagFlames(Transform parent, string name, Vector3 foot, float width, float height) => MapFlames(parent, name, foot, width, height);

        /// <summary>A looping cloud of soft puffs where <paramref name="at"/> (world) is, rising; the caller shapes it further.</summary>
        public static ParticleSystem FlagPuffs(Transform parent, string name, Vector3 at, string look, Color colour, bool bright, int most, float rate, Vector2 life, Vector2 speed, Vector2 size, float angle, float radius, float grow, float full = 0.2f, float hold = 0.5f)
        {
            var material = CreateFxMaterial(look, bright, SoftParticleTexture());
            material.SetColor("_BaseColor", colour);
            EditorUtility.SetDirty(material);
            var ps = CtfLandParticles(parent, name, at, material, most);
            ps.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = radius;
            if (grow > 0f)
            {
                var over = ps.sizeOverLifetime;
                over.enabled = true;
                over.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, grow));
            }
            CtfLandFade(ps, full, hold);
            ps.Play(true);
            return ps;
        }

        public static void SaveFlagMap(UnityEngine.SceneManagement.Scene scene, string name) => SaveWithNetworkIds(scene, $"{MapsFolder}/{name}.unity");

        /// <summary>A field against the mode's contract (<see cref="CheckCtfLand"/>).</summary>
        public static bool CheckFlagMap(string name) => CheckCtfLand(name, $"{MapsFolder}/{name}.unity", name, CtfKitScenes.First(s => s.scene == name).loose);
    }
}

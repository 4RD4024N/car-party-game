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
    /// Capture the flag's <b>Golf Kulübü</b> as a modelled scene (Map_Ctf_Golf): CtfGolfMap.fbx (CtfGolfMap.py), a golf hole inside a clipped hedge, built round the mode's centre.
    /// Each base is a raised green with the flag at its hole; a burn runs through the middle (a ford anywhere, the stone bridge the dry way).
    /// The scene holds the model, its light (<see cref="DriftAtmosphere"/>: a sunny afternoon), the ponds' fountains, sprinklers, the clubhouse's smoke,
    /// what moves (carts riding the path's loop, the giant ball turning, banners, birds, far balloons), the loose things' bodies,
    /// and the <see cref="Core.MapLinks"/> giving CaptureTheFlagMode its bases and starts.
    /// Built again when the model changes (<see cref="BuildCtfGolfIfOutOfDate"/>); <see cref="RegisterCtfScenes"/> names it among the mode's map scenes and puts it in the build.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int CtfGolfVersion = 7;
        public const string CtfGolfScene = "Map_Ctf_Golf";
        const string CtfGolfModelPath = Root + "/Art/Arenas/CtfGolfMap.fbx";
        const string CtfGolfStampPrefix = "CtfGolf #";

        // the light comes from the south, 40 degrees up, onto the clubhouse's front (CtfGolfMap.py SUN_EL, SUN_AZ)
        static readonly Vector3 CtfGolfSun = new(40f, 198f, 0f);

        // loose things by kind (BRK_kind_nn in CtfGolfMap.py): light enough to fly off a bumper, the bench and the sandbags heavy enough to slow a car
        static readonly Dictionary<string, CtfLandLoose> CtfGolfLoose = new()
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

        static string CtfGolfPath => $"{MapsFolder}/{CtfGolfScene}.unity";

        public static bool CtfGolfOutOfDate() => CtfLandOutOfDate(CtfGolfModelPath, CtfGolfPath, CtfGolfStampPrefix, CtfGolfVersion);

        public static void BuildCtfGolfIfOutOfDate()
        {
            if (!CtfGolfOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildCtfGolfScene();
            }
            finally
            {
                setup = setup.Where(s => System.IO.File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>The upkeep's step: the scene when stale, then the mode's map list and the build (no-ops when they hold)</summary>
        public static void UpdateCtfGolf()
        {
            BuildCtfGolfIfOutOfDate();
            RegisterCtfScenes();
        }

        [MenuItem("Car Party/Maps/Ctf/Rebuild Golf Kulübü")]
        public static void BuildCtfGolf()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildCtfGolfScene();
                RegisterCtfScenes();
            }
            finally
            {
                setup = setup.Where(s => System.IO.File.Exists(s.path)).ToArray();
                if (!Application.isBatchMode && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>From the command line: builds, registers and checks the scene (<c>-executeMethod CarParty.EditorTools.PrototypeBuilder.BuildAndCheckCtfGolf</c>)</summary>
        public static void BuildAndCheckCtfGolf()
        {
            BuildCtfGolfScene();
            RegisterCtfScenes();
            bool ok = CheckCtfGolf();
            Debug.Log($"[CarParty] Ctf golf check: {(ok ? "PASS" : "FAIL")}");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        static void BuildCtfGolfScene()
        {
            Vector3 origin = CtfLandOrigin();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(CtfGolfModelPath, "CtfGolf", origin);
            new GameObject(CtfGolfStampPrefix + CtfLandStamp(CtfGolfModelPath, CtfGolfVersion));

            CtfGolfLook(root.transform);
            var loose = CtfLandSetLoose(root.transform, CtfGolfLoose);
            int air = CtfGolfAir(root.transform);
            int moving = CtfGolfRig(root.transform, origin);
            CtfLandLinks(root.transform);

            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            int colliders = root.GetComponentsInChildren<Collider>(true).Length, renderers = root.GetComponentsInChildren<Renderer>(true).Length;
            SaveWithNetworkIds(scene, CtfGolfPath);
            Debug.Log($"[CarParty] {CtfGolfScene} built from {CtfGolfModelPath} at {origin}: {renderers} renderers, {colliders} colliders, " +
                      $"{air} fountains, sprinklers and smokes, {moving} moving things, loose: {string.Join(", ", loose.Select(k => $"{k.Value} {k.Key}"))}.");
        }

        // the burn and the ponds' water; the land and the far woods throw no shadow
        static void CtfGolfLook(Transform root)
        {
            var water = CtfGolfWaterMaterial();
            var turf = CtfGolfTurfMaterial();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.EndsWith("_ground") || n.EndsWith("_ground_under") || n.Contains("_terrain")) r.sharedMaterial = turf;
                if (n.Contains("_gloss_"))
                {
                    r.sharedMaterial = water;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                if (n.Contains("_terrain") || n.EndsWith("_trees_far") || n.Contains("_balloon_") || n.Contains("_bird_")) r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // the course's turf: the model's mown stripes in two clean greens with the mower's streaks along them (CtfGolfMap.py STRIPE: 62 degrees), the rough darker and
        // clumped, the greens a finer, cooler green in a faint check, the bunkers' sand raked; the palette's green shades stand for hedge and grass at random elsewhere
        static Material CtfGolfTurfMaterial()
        {
            var m = MapGroundMaterial("CtfGolf_Turf", 0,
                ("78B35E 6FAE59", GroundMown, "60A448"),
                ("5E9B4F 5C9E4D", GroundMown, "4F8F3E"),
                ("6EAD4D", GroundMown, "589B44"),
                ("4A8442 4F8F45 3F7A3A 557A48", GroundRough, "3D7436"),
                ("3B5A35 2F4A2B 4E7343 3F4D33", GroundRough, "3A5C35"),
                ("38853D", GroundRough, "397234"),
                ("C8D88A", GroundGreen, "88C96E"),
                ("8FC35A", GroundGreen, "7DBF64"),
                ("E6D3A8 EBDDBE E2CFA3", GroundSand, "EAD9AE"),
                ("D9C79E", GroundSand, null));
            m.SetFloat("_Soften", 0.3f);
            m.SetFloat("_MacroSize", 22f);
            m.SetColor("_MacroColor", new Color(0.87f, 0.94f, 0.76f));
            m.SetFloat("_MacroAmount", 0.7f);
            m.SetFloat("_Grain", 0.5f);
            m.SetFloat("_MowAngle", 62f);
            m.SetFloat("_Mow", 0.8f);
            m.SetFloat("_Clumps", 0.6f);
            m.SetFloat("_RippleLength", 0.32f);
            m.SetFloat("_Ripples", 0.4f);
            m.SetFloat("_WindAngle", 62f);
            m.SetFloat("_Speckle", 0f);
            m.SetFloat("_Weathering", 0.5f);
            return m;
        }

        // a clear burn a hand deep over its pebbles (the model's flow UVs carry it from pond to pond), the ponds still and bluer where they deepen
        static Material CtfGolfWaterMaterial()
        {
            var m = MapWaterMaterial("CtfGolf_Water", flow: true);
            m.SetColor("_ShallowColor", new Color(0.3f, 0.76f, 0.8f));
            m.SetColor("_DeepColor", new Color(0.05f, 0.33f, 0.62f));
            m.SetColor("_SkyZenith", new Color(0.42f, 0.7f, 0.98f));
            m.SetFloat("_DepthFade", 0.4f);
            m.SetFloat("_Clarity", 0.6f);
            m.SetFloat("_BedTint", 0.45f);
            m.SetFloat("_Reflection", 0.55f);
            m.SetFloat("_FoamWidth", 0.07f);
            m.SetFloat("_FoamStrength", 0.9f);
            m.SetFloat("_VertexFoam", 0f);
            m.SetFloat("_RippleSize", 5f);
            m.SetFloat("_RippleStrength", 0.26f);
            m.SetFloat("_RippleSpeed", 0.2f);
            m.SetFloat("_Refraction", 0.03f);
            m.SetFloat("_Caustics", 0.9f);
            m.SetFloat("_Gloss", 500f);
            m.SetFloat("_Glint", 1.6f);
            m.SetFloat("_WaveHeight", 0f);
            m.SetFloat("_FlowSpeed", 1.1f);
            m.SetFloat("_FlowFoam", 0.3f);
            return m;
        }

        // a sunny afternoon; a jet in each pond (MK_FOUNTAIN_), sprinklers turning out on the course (MK_SPRINKLER_), smoke from the clubhouse (MK_SMOKE_)
        static int CtfGolfAir(Transform root)
        {
            var air = new GameObject("Air").transform;
            air.SetParent(root, false);
            var soft = SoftParticleTexture();
            var drop = CreateFxMaterial("CtfGolfWater", additive: false, soft);
            drop.SetColor("_BaseColor", new Color(0.86f, 0.94f, 1f, 0.6f));
            EditorUtility.SetDirty(drop);
            var puff = CreateFxMaterial("CtfGolfSmoke", additive: false, soft);
            puff.SetColor("_BaseColor", new Color(0.95f, 0.95f, 0.95f, 0.35f));
            EditorUtility.SetDirty(puff);

            int count = 0;
            foreach (var mark in FindAllPrefixed(root, "MK_FOUNTAIN_"))
            {
                var jet = CtfLandParticles(air, "Fountain " + mark.name, mark.position + Vector3.up * 0.5f, drop, 260);
                jet.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                var main = jet.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.1f, 2.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(10.5f, 12f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
                main.gravityModifier = 1f;
                var emission = jet.emission;
                emission.rateOverTime = 90f;
                var shape = jet.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 7f;
                shape.radius = 0.15f;
                CtfLandFade(jet, 0.08f, 0.8f);
                jet.Play(true);
                count++;
            }
            foreach (var mark in FindAllPrefixed(root, "MK_SPRINKLER_"))
            {
                // the nozzle throws a flat fan to one side and turns
                var head = new GameObject("Sprinkler " + mark.name).transform;
                head.SetParent(air, false);
                head.position = mark.position;
                head.gameObject.AddComponent<DriftSpin>().Configure(Vector3.up, 40f, count * 2.3f);
                var spray = CtfLandParticles(head, "Spray", mark.position, drop, 160);
                spray.transform.localRotation = Quaternion.Euler(-32f, 0f, 0f);
                var main = spray.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 1.9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(10f, 12.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.4f);
                main.gravityModifier = 1f;
                var emission = spray.emission;
                emission.rateOverTime = 70f;
                var shape = spray.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 5f;
                shape.radius = 0.05f;
                CtfLandFade(spray, 0.1f, 0.75f);
                spray.Play(true);
                count++;
            }
            foreach (var mark in FindAllPrefixed(root, "MK_SMOKE_"))
            {
                var smoke = CtfLandParticles(air, "Smoke " + mark.name, mark.position, puff, 40);
                smoke.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                var main = smoke.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var emission = smoke.emission;
                emission.rateOverTime = 2.2f;
                var shape = smoke.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 5f;
                shape.radius = 0.2f;
                var drift = smoke.velocityOverLifetime;
                drift.enabled = true;
                drift.space = ParticleSystemSimulationSpace.World;
                drift.x = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
                drift.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                drift.z = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
                var grow = smoke.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.2f));
                CtfLandFade(smoke, 0.12f, 0.55f);
                smoke.Play(true);
                count++;
            }

            root.gameObject.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky().Sky(SkyStyle.Day).Configure(CtfGolfSun, new Color(1f, 0.93f, 0.78f), 1.5f,
                new Color(0.76f, 0.87f, 0.96f), 0.0015f, new Color(0.42f, 0.7f, 0.98f),
                new Color(0.6f, 0.76f, 0.98f), new Color(0.82f, 0.87f, 0.76f), new Color(0.44f, 0.52f, 0.32f), 1.05f);
            return count;
        }

        // carts ride the path's loop (MK_LOOP_ corners), the giant ball turns, banners sway on their masts, birds wheel over the field, balloons drift far off
        static int CtfGolfRig(Transform root, Vector3 origin)
        {
            int moving = 0;
            var carts = FindAllPrefixed(root, "DECO_CtfGolf_cart_");
            var corners = FindAllPrefixed(root, "MK_LOOP_");
            if (carts.Length > 0 && corners.Length >= 3)
            {
                var loop = new GameObject("Cart loop").transform;
                loop.SetParent(root, false);
                foreach (var cart in carts) CtfLandCarrier(cart, loop, "Cart");
                loop.gameObject.AddComponent<DriftCableway>().Configure(corners.Select(c => loop.InverseTransformPoint(c.position)).ToArray(), 4.2f);
                moving += carts.Length;
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("_spin_"))
                {
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                    t.gameObject.AddComponent<DriftSpin>().Configure(t.InverseTransformDirection(Vector3.up).normalized, 8f, 0f);
                    moving++;
                }
                else if (t.name.Contains("_banner_"))
                {
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                    t.gameObject.AddComponent<DriftWave>().Configure(t.InverseTransformDirection(Vector3.up).normalized, 9f, 3.4f + moving % 3 * 0.5f, moving * 0.9f);
                    moving++;
                }
            }
            var birds = FindAllPrefixed(root, "DECO_CtfGolf_bird_");
            if (birds.Length > 0)
            {
                var flock = new GameObject("Birds").transform;
                flock.SetParent(root, false);
                flock.position = origin;
                var list = new List<HillChessFlock.Bird>();
                for (int i = 0; i < birds.Length; i++)
                {
                    var carrier = CtfLandCarrier(birds[i], flock, "Bird");
                    list.Add(new HillChessFlock.Bird { transform = carrier, radius = 34f + 11f * i, height = 22f + 3f * i, speed = (i % 2 == 0 ? 1f : -1f) * (0.2f - 0.015f * i), phase = i * 1.3f });
                }
                flock.gameObject.AddComponent<HillChessFlock>().Configure(list.ToArray(), 0f);
                moving += birds.Length;
            }
            var balloons = FindAllPrefixed(root, "DECO_CtfGolf_balloon_");
            if (balloons.Length > 0)
            {
                var sky = new GameObject("Balloons").transform;
                sky.SetParent(root, false);
                sky.position = origin;
                foreach (var balloon in balloons) CtfLandCarrier(balloon, sky, "Balloon");
                sky.gameObject.AddComponent<DriftOrbit>().Configure(340f, 1.4f, 6f);
                moving += balloons.Length;
            }
            return moving;
        }

        /// <summary>
        /// The built scene against the mode's contract (<see cref="CheckCtfLand"/>), and the golf club's own: both greens' flags stand on their raised greens at the same height,
        /// the starts lie in the half of their base, the carts hang on the loop.
        /// </summary>
        public static bool CheckCtfGolf()
        {
            bool ok = CheckCtfLand("CtfGolf", CtfGolfPath, CtfGolfScene, 20);
            void Fail(string what)
            {
                ok = false;
                Debug.LogError("[CtfGolf] FAIL " + what);
            }

            Vector3 origin = CtfLandOrigin();
            var roots = EditorSceneManager.GetActiveScene().GetRootGameObjects();
            var all = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
            var red = all.FirstOrDefault(t => t.name == "MK_BASE_RED");
            var blue = all.FirstOrDefault(t => t.name == "MK_BASE_BLUE");
            if (red && blue)
            {
                Vector3 a = red.position - origin, b = blue.position - origin;
                float off = new Vector2(a.x + b.x, a.z + b.z).magnitude;
                Debug.Log($"[CtfGolf] Greens: red's hole {a:F2}, blue's {b:F2}; the field is the same turned half round: {off:F2} m off, {Mathf.Abs(a.y - b.y):F2} m in height");
                if (off > 0.1f || Mathf.Abs(a.y - b.y) > 0.1f) Fail("the two bases are not a half turn apart");
                if (a.y < 1f) Fail("the greens are not raised");
                foreach (var s in all.Where(t => t.name.StartsWith("MK_SPAWN_")))
                    if ((s.position.x < origin.x) != s.name.Contains("_RED_")) Fail($"{s.name} is in the other team's half");
            }
            var loop = roots.SelectMany(r => r.GetComponentsInChildren<DriftCableway>(true)).FirstOrDefault();
            var atmosphere = roots.SelectMany(r => r.GetComponentsInChildren<DriftAtmosphere>(true)).FirstOrDefault();
            int spins = roots.Sum(r => r.GetComponentsInChildren<DriftSpin>(true).Length), waves = roots.Sum(r => r.GetComponentsInChildren<DriftWave>(true).Length);
            Debug.Log($"[CtfGolf] Life: {(loop ? loop.transform.childCount : 0)} carts on the loop, {spins} turning, {waves} swaying, atmosphere {(atmosphere ? "set" : "MISSING")}");
            if (!loop || loop.transform.childCount == 0 || !atmosphere) Fail("the scene's life is missing");
            return ok;
        }
    }
}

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
    /// Capture the flag's <b>Orman Kampı</b> as a modelled scene (Map_Ctf_Forest): CtfForestMap.fbx (CtfForestMap.py), a pine camp inside a palisade, cut in two by a river gully.
    /// Each base is a camp on a low knoll; three log bridges cross the gully, four slips lead down to its gravel bed (cars drive under the bridges), the falls close one end and the cave the other.
    /// The scene holds the model, its light (<see cref="DriftAtmosphere"/>: a warm late afternoon in thin haze), the falls' spray and mist, the campfires' smoke and sparks,
    /// what moves (logs drifting down the river, banners, birds), the loose things' bodies, and the <see cref="Core.MapLinks"/> giving CaptureTheFlagMode its bases and starts.
    /// Built again when the model changes (<see cref="BuildCtfForestIfOutOfDate"/>); <see cref="RegisterCtfScenes"/> names it among the mode's map scenes and puts it in the build.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int CtfForestVersion = 2;
        public const string CtfForestScene = "Map_Ctf_Forest";
        const string CtfForestModelPath = Root + "/Art/Arenas/CtfForestMap.fbx";
        const string CtfForestStampPrefix = "CtfForest #";

        // the light comes low from the south-east onto the falls (CtfForestMap.py SUN_EL, SUN_AZ)
        static readonly Vector3 CtfForestSun = new(38f, 25f, 0f);

        // loose things by kind (BRK_kind_nn in CtfForestMap.py): camp gear a bumper sends flying, crates and barrels with some weight to them
        static readonly Dictionary<string, CtfLandLoose> CtfForestLoose = new()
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

        static string CtfForestPath => $"{MapsFolder}/{CtfForestScene}.unity";

        public static bool CtfForestOutOfDate() => CtfLandOutOfDate(CtfForestModelPath, CtfForestPath, CtfForestStampPrefix, CtfForestVersion);

        public static void BuildCtfForestIfOutOfDate()
        {
            if (!CtfForestOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildCtfForestScene();
            }
            finally
            {
                setup = setup.Where(s => System.IO.File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>The upkeep's step: the scene when stale, then the mode's map list and the build (no-ops when they hold)</summary>
        public static void UpdateCtfForest()
        {
            BuildCtfForestIfOutOfDate();
            RegisterCtfScenes();
        }

        [MenuItem("Car Party/Maps/Ctf/Rebuild Orman Kampı")]
        public static void BuildCtfForest()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildCtfForestScene();
                RegisterCtfScenes();
            }
            finally
            {
                setup = setup.Where(s => System.IO.File.Exists(s.path)).ToArray();
                if (!Application.isBatchMode && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>From the command line: builds, registers and checks the scene (<c>-executeMethod CarParty.EditorTools.PrototypeBuilder.BuildAndCheckCtfForest</c>)</summary>
        public static void BuildAndCheckCtfForest()
        {
            BuildCtfForestScene();
            RegisterCtfScenes();
            bool ok = CheckCtfForest();
            Debug.Log($"[CarParty] Ctf forest check: {(ok ? "PASS" : "FAIL")}");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        static void BuildCtfForestScene()
        {
            Vector3 origin = CtfLandOrigin();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(CtfForestModelPath, "CtfForest", origin);
            new GameObject(CtfForestStampPrefix + CtfLandStamp(CtfForestModelPath, CtfForestVersion));

            CtfForestLook(root.transform);
            var loose = CtfLandSetLoose(root.transform, CtfForestLoose);
            int air = CtfForestAir(root.transform);
            int moving = CtfForestRig(root.transform, origin);
            CtfLandLinks(root.transform);

            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            int colliders = root.GetComponentsInChildren<Collider>(true).Length, renderers = root.GetComponentsInChildren<Renderer>(true).Length;
            SaveWithNetworkIds(scene, CtfForestPath);
            Debug.Log($"[CarParty] {CtfForestScene} built from {CtfForestModelPath} at {origin}: {renderers} renderers, {colliders} colliders, " +
                      $"{air} sprays, mists, smokes and fires, {moving} moving things, loose: {string.Join(", ", loose.Select(k => $"{k.Value} {k.Key}"))}.");
        }

        // the river and the falls, the lamps' and the fires' light; the land, the far woods and the water throw no shadow
        static void CtfForestLook(Transform root)
        {
            var water = CtfForestWaterMaterial();
            var glow = MapGlowMaterial("Palette_CtfForest_Glow", 2.2f, 0.16f);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.Contains("_gloss_")) r.sharedMaterial = water;
                if (n.Contains("_glow_")) r.sharedMaterial = glow;
                if (n.EndsWith("_falls")) r.sharedMaterial = MapFallsMaterial("CtfForest_Falls", r);
                if (n.Contains("_gloss_") || n.Contains("_glow_") || n.Contains("_terrain") || n.EndsWith("_trees_far") || n.Contains("_bird_") || n.EndsWith("_falls"))
                    r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // a quick mountain river a hand deep over its gravel (the model's flow UVs carry it from the falls to the cave), white where the falls land
        static Material CtfForestWaterMaterial()
        {
            var m = MapWaterMaterial("CtfForest_Water", flow: true);
            m.SetColor("_ShallowColor", new Color(0.34f, 0.74f, 0.72f));
            m.SetColor("_DeepColor", new Color(0.06f, 0.36f, 0.52f));
            m.SetColor("_SkyZenith", new Color(0.5f, 0.72f, 0.94f));
            m.SetFloat("_DepthFade", 0.32f);
            m.SetFloat("_Clarity", 0.5f);
            m.SetFloat("_BedTint", 0.5f);
            m.SetFloat("_Reflection", 0.5f);
            m.SetFloat("_FoamWidth", 0.08f);
            m.SetFloat("_FoamStrength", 1f);
            m.SetFloat("_VertexFoam", 1.15f);
            m.SetFloat("_RippleSize", 4.5f);
            m.SetFloat("_RippleStrength", 0.34f);
            m.SetFloat("_RippleSpeed", 0.3f);
            m.SetFloat("_Refraction", 0.03f);
            m.SetFloat("_Caustics", 0.8f);
            m.SetFloat("_Gloss", 420f);
            m.SetFloat("_Glint", 1.5f);
            m.SetFloat("_WaveHeight", 0f);
            m.SetFloat("_FlowSpeed", 1.7f);   // the logs' pace (CtfForestRig)
            m.SetFloat("_FlowFoam", 0.85f);
            return m;
        }

        // a warm late afternoon in thin haze; the falls' water coming down and its mist (MK_FALLS_TOP, MK_FALLS), a breath of it at the cave (MK_CAVE),
        // each campfire's smoke and sparks (MK_SMOKE_, MK_FIRE_)
        static int CtfForestAir(Transform root)
        {
            var air = new GameObject("Air").transform;
            air.SetParent(root, false);
            var soft = SoftParticleTexture();
            var drop = CreateFxMaterial("CtfForestWater", additive: false, soft);
            drop.SetColor("_BaseColor", new Color(0.92f, 0.97f, 1f, 0.55f));
            EditorUtility.SetDirty(drop);
            var puff = CreateFxMaterial("CtfForestSmoke", additive: false, soft);
            puff.SetColor("_BaseColor", new Color(0.93f, 0.93f, 0.9f, 0.3f));
            EditorUtility.SetDirty(puff);
            var spark = CreateFxMaterial("CtfForestSpark", additive: true, soft);
            spark.SetColor("_BaseColor", new Color(1f, 0.62f, 0.2f, 0.9f));
            EditorUtility.SetDirty(spark);

            int count = 0;
            var top = FindPrefixed(root, "MK_FALLS_TOP");
            var foot = FindAllPrefixed(root, "MK_FALLS").FirstOrDefault(t => t.name == "MK_FALLS");
            if (top && foot)
            {
                // drops leaving the lip along its width, falling with the sheet
                var fall = CtfLandParticles(air, "Falls", top.position + Vector3.down * 0.3f, drop, 220);
                fall.transform.rotation = Quaternion.LookRotation(Vector3.down, foot.position - top.position);
                var main = fall.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.35f, 1.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                main.gravityModifier = 1f;
                var emission = fall.emission;
                emission.rateOverTime = 70f;
                var shape = fall.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(4.2f, 0.6f, 0.2f);
                CtfLandFade(fall, 0.1f, 0.8f);
                fall.Play(true);
                // the mist where it lands
                var mist = CtfLandParticles(air, "Falls mist", foot.position, puff, 90);
                mist.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                main = mist.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.8f, 3.4f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                emission = mist.emission;
                emission.rateOverTime = 16f;
                shape = mist.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 38f;
                shape.radius = 2.2f;
                var grow = mist.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
                CtfLandFade(mist, 0.2f, 0.5f);
                mist.Play(true);
                count += 2;
            }
            foreach (var mark in FindAllPrefixed(root, "MK_CAVE"))
            {
                var mist = CtfLandParticles(air, "Cave mist", mark.position, puff, 30);
                mist.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                var main = mist.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(2f, 3.2f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var emission = mist.emission;
                emission.rateOverTime = 3.5f;
                var shape = mist.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(5f, 1.5f, 0.3f);
                CtfLandFade(mist, 0.3f, 0.6f);
                mist.Play(true);
                count++;
            }
            foreach (var mark in FindAllPrefixed(root, "MK_SMOKE_"))
            {
                var smoke = CtfLandParticles(air, "Smoke " + mark.name, mark.position, puff, 40);
                smoke.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                var main = smoke.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var emission = smoke.emission;
                emission.rateOverTime = 2.4f;
                var shape = smoke.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 4f;
                shape.radius = 0.15f;
                var drift = smoke.velocityOverLifetime;
                drift.enabled = true;
                drift.space = ParticleSystemSimulationSpace.World;
                drift.x = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
                drift.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                drift.z = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
                var grow = smoke.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.4f));
                CtfLandFade(smoke, 0.12f, 0.5f);
                smoke.Play(true);
                count++;
            }
            foreach (var mark in FindAllPrefixed(root, "MK_FIRE_"))
            {
                var sparks = CtfLandParticles(air, "Sparks " + mark.name, mark.position, spark, 40);
                sparks.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                var main = sparks.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
                main.gravityModifier = -0.05f;
                var emission = sparks.emission;
                emission.rateOverTime = 14f;
                var shape = sparks.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 16f;
                shape.radius = 0.3f;
                CtfLandFade(sparks, 0.1f, 0.6f);
                sparks.Play(true);
                MapFlames(air, "Flames " + mark.name, mark.position + Vector3.down * 0.35f, 1.25f, 1.75f);
                count++;
            }

            root.gameObject.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky().Sky(SkyStyle.Day).Configure(CtfForestSun, new Color(1f, 0.9f, 0.72f), 1.45f,
                new Color(0.74f, 0.83f, 0.82f), 0.0022f, new Color(0.5f, 0.72f, 0.94f),
                new Color(0.6f, 0.72f, 0.88f), new Color(0.8f, 0.84f, 0.76f), new Color(0.35f, 0.42f, 0.3f), 1f);
            return count;
        }

        // logs drift down the river and come back under the ground (MK_RIVER_ corners), the camps' banners sway on their posts, birds wheel over the field
        static int CtfForestRig(Transform root, Vector3 origin)
        {
            int moving = 0;
            var logs = FindAllPrefixed(root, "DECO_CtfForest_log_");
            var corners = FindAllPrefixed(root, "MK_RIVER_");
            if (logs.Length > 0 && corners.Length >= 3)
            {
                var river = new GameObject("River logs").transform;
                river.SetParent(root, false);
                foreach (var log in logs) CtfLandCarrier(log, river, "Log");
                river.gameObject.AddComponent<DriftCableway>().Configure(corners.Select(c => river.InverseTransformPoint(c.position)).ToArray(), 1.7f);
                moving += logs.Length;
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.Contains("_banner_")) continue;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                t.gameObject.AddComponent<DriftWave>().Configure(t.InverseTransformDirection(Vector3.up).normalized, 8f, 3.2f + moving % 3 * 0.6f, moving * 0.9f);
                moving++;
            }
            var birds = FindAllPrefixed(root, "DECO_CtfForest_bird_");
            if (birds.Length > 0)
            {
                var flock = new GameObject("Birds").transform;
                flock.SetParent(root, false);
                flock.position = origin;
                var list = new List<HillChessFlock.Bird>();
                for (int i = 0; i < birds.Length; i++)
                {
                    var carrier = CtfLandCarrier(birds[i], flock, "Bird");
                    list.Add(new HillChessFlock.Bird { transform = carrier, radius = 30f + 10f * i, height = 24f + 3f * i, speed = (i % 2 == 0 ? 1f : -1f) * (0.17f - 0.012f * i), phase = i * 1.3f });
                }
                flock.gameObject.AddComponent<HillChessFlock>().Configure(list.ToArray(), 0f);
                moving += birds.Length;
            }
            return moving;
        }

        /// <summary>
        /// The built scene against the mode's contract (<see cref="CheckCtfLand"/>), and the camp's own: the bases a half turn apart, the starts in their own halves,
        /// the three decks lying over the river's bed with room for a car under them, the river's logs and the light in place.
        /// </summary>
        public static bool CheckCtfForest()
        {
            bool ok = CheckCtfLand("CtfForest", CtfForestPath, CtfForestScene, 20);
            void Fail(string what)
            {
                ok = false;
                Debug.LogError("[CtfForest] FAIL " + what);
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
                Debug.Log($"[CtfForest] Camps: red's flag {a:F2}, blue's {b:F2}; the field is the same turned half round: {off:F2} m off, {Mathf.Abs(a.y - b.y):F2} m in height");
                if (off > 0.1f || Mathf.Abs(a.y - b.y) > 0.1f) Fail("the two bases are not a half turn apart");
                foreach (var s in all.Where(t => t.name.StartsWith("MK_SPAWN_")))
                    if ((s.position.x < origin.x) != s.name.Contains("_RED_")) Fail($"{s.name} is in the other team's half");
            }

            // the bridges (CtfForestMap.py BRIDGES, the model's x and y turned into the scene's): a deck at the banks' height, the bed about 3 m under it
            Physics.SyncTransforms();
            var report = new List<string>();
            foreach (var (x, z) in new[] { (0f, 0f), (-4.5f, -26f), (4.5f, 26f) })
            {
                var hits = Physics.RaycastAll(origin + new Vector3(x, 3f, z), Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore).Where(h => !h.collider.attachedRigidbody && h.normal.y > 0.7f)
                    .Select(h => h.point.y - origin.y).OrderByDescending(y => y).ToArray();
                float deck = hits.Length > 0 ? hits[0] : float.NaN, bed = hits.Length > 0 ? hits[^1] : float.NaN;
                report.Add($"({x:F1}, {z:F1}) deck {deck:F2}, bed {bed:F2}");
                if (!(deck > -0.1f && deck < 0.4f) || !(bed < -2.8f && bed > -4f)) Fail($"the bridge at ({x:F1}, {z:F1}) does not lie over the gully: deck {deck:F2}, bed {bed:F2}");
            }
            Debug.Log("[CtfForest] Bridges: " + string.Join("; ", report));

            var river = roots.SelectMany(r => r.GetComponentsInChildren<DriftCableway>(true)).FirstOrDefault();
            var atmosphere = roots.SelectMany(r => r.GetComponentsInChildren<DriftAtmosphere>(true)).FirstOrDefault();
            int waves = roots.Sum(r => r.GetComponentsInChildren<DriftWave>(true).Length), systems = roots.Sum(r => r.GetComponentsInChildren<ParticleSystem>(true).Length);
            Debug.Log($"[CtfForest] Life: {(river ? river.transform.childCount : 0)} logs on the river, {waves} banners swaying, {systems} particle systems, atmosphere {(atmosphere ? "set" : "MISSING")}");
            if (!river || river.transform.childCount == 0 || !atmosphere || systems < 5) Fail("the scene's life is missing");
            return ok;
        }
    }
}

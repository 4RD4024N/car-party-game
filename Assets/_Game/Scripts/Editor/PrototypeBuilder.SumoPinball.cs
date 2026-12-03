using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Sumo's <b>Dev Langırt</b> (Map_Sumo_Pinball), rebuilt from scratch: a giant pinball table in a dim arcade from SumoPinball.fbx (SumoPinball.py), scene of its own.
    /// Replaces the hexagon dressed as a pinball table and keeps the scene name, so order, build list and display name stay.
    /// The playfield is the floor (42 x 63 m, open sides and arch) with the drain in front; flippers flick on a timetable, bumpers and slingshots kick (<see cref="SumoPinballRig"/>).
    /// The scene holds the model at <see cref="SumoPinballOrigin"/>, its <see cref="SumoArenaSet"/> (one arena, eight starts) and the <see cref="MapLinks"/> to SumoMode;
    /// built again by the upkeep when the model changes (<see cref="BuildSumoPinballIfOutOfDate"/>).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int SumoPinballVersion = 3;
        public const string SumoPinballScene = "Map_Sumo_Pinball";
        const string SumoPinballModel = Root + "/Art/Arenas/SumoPinball.fbx";
        const string SumoPinballStampPrefix = "SumoPinball #";
        const float SumoPinballBumperRadius = 1.9f;       // SumoPinball.py BUMPER_R
        const float SumoPinballLooseMass = 55f;

        // where the old hexagon stood: the set's second island, 150 m from the Playground's arena top
        // turntable 150 m further, hill maps the other way: none of their floors reaches here
        static Vector3 SumoPinballOrigin => PlaygroundArenaTop + new Vector3(-150f, 0f, 0f);

        static string SumoPinballPath => $"{MapsFolder}/{SumoPinballScene}.unity";

        static string SumoPinballStamp()
        {
            var bytes = File.Exists(SumoPinballModel) ? File.ReadAllBytes(SumoPinballModel) : new byte[0];
            using var md5 = System.Security.Cryptography.MD5.Create();
            return Hash128.Compute(System.Convert.ToBase64String(md5.ComputeHash(bytes)) + "|v" + SumoPinballVersion).ToString().Substring(0, 10);
        }

        /// <summary>Model present, scene missing or built from another model / version</summary>
        public static bool SumoPinballOutOfDate()
        {
            if (!File.Exists(SumoPinballModel)) return false;
            return !File.Exists(SumoPinballPath) || !File.ReadAllText(SumoPinballPath).Contains("m_Name: " + SumoPinballStampPrefix + SumoPinballStamp());
        }

        public static void BuildSumoPinballIfOutOfDate()
        {
            if (!SumoPinballOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildSumoPinballScene();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Sumo/Rebuild Dev Langirt (Pinball)")]
        public static void BuildSumoPinball()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildSumoPinballScene();
            RegisterSumoMaps();
        }

        static void BuildSumoPinballScene()
        {
            if (!File.Exists(SumoPinballModel))
            {
                Debug.LogError($"[CarParty] {SumoPinballModel} is missing: run ArtSource/Maps/_build/SumoPinball.py first.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(SumoPinballModel, "SumoPinball", SumoPinballOrigin);
            // a lone ARENA_ node is folded into the model's root on import
            var arena = FindPrefixed(root.transform, "ARENA_") ?? root.transform;
            new GameObject(SumoPinballStampPrefix + SumoPinballStamp());
            var centre = FindPrefixed(arena, "MK_ARENA_CENTER") ?? arena;

            // The sumo's arena: one, eight starts, no King of the Hill ring.
            var set = root.AddComponent<SumoArenaSet>();
            var so = new SerializedObject(set);
            var list = so.FindProperty("arenas");
            list.arraySize = 1;
            var entry = list.GetArrayElementAtIndex(0);
            var starts = FindAllPrefixed(arena, "MK_SPAWN_");
            entry.FindPropertyRelative("name").stringValue = arena.name;
            entry.FindPropertyRelative("center").objectReferenceValue = centre;
            AssignArray(entry.FindPropertyRelative("spawns"), starts);
            entry.FindPropertyRelative("hill").objectReferenceValue = null;
            entry.FindPropertyRelative("hillRadius").floatValue = 4.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (starts.Length != 8) Debug.LogWarning($"[CarParty] {SumoPinballScene}: {starts.Length} starts (8 expected).");

            var lights = new GameObject("Lights").transform;
            lights.SetParent(root.transform, false);
            var table = SumoPinballTable(arena, centre, lights);
            var show = SumoPinballShow(arena);
            SumoPinballLook(arena);
            SumoPinballLights(root.transform, arena, centre, lights, show);
            var rig = root.AddComponent<SumoPinballRig>();
            rig.Configure(table, show);
            EditorUtility.SetDirty(rig);

            // loose tokens: light enough to skate, heavy enough to stay put
            int loose = 0;
            foreach (var body in arena.GetComponentsInChildren<Rigidbody>(true))
            {
                if (body.isKinematic || !body.name.StartsWith("BRK_token_")) continue;
                body.mass = SumoPinballLooseMass;
                loose++;
            }

            string component = $"{typeof(SumoMode).FullName}, {typeof(SumoMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "arenas", values = new Object[] { set } },
            });
            EditorUtility.SetDirty(links);

            string report = $"{starts.Length} starts, {table.flippers.Length} flippers, {table.bumpers.Length} bumpers, {table.slings.Length} slingshots, " +
                            $"{table.lanes.Length} top lanes, {loose} loose tokens, {show.orbit.Length}+{show.dome.Length}+{show.bonus.Length} insert groups, " +
                            $"{show.bulbs.Length} bulb groups, {show.pages.Length} display pages, {show.screens.Length} screen groups, {show.people.Length} players";
            SaveWithNetworkIds(scene, SumoPinballPath);  // it reopens the scene, nothing read after
            Debug.Log($"[CarParty] {SumoPinballScene} built from {SumoPinballModel}: {report}.");
        }

        // working parts: flippers (kinematic body at the pivot, convex collider, light strip riding it), bumpers, slingshots with flash lights, lanes, spinner
        static SumoPinballRig.Table SumoPinballTable(Transform arena, Transform centre, Transform lights)
        {
            var all = arena.GetComponentsInChildren<Transform>(true);
            Transform Named(string name) => all.FirstOrDefault(t => t.name == name);
            Renderer Lit(string name)
            {
                var t = Named(name);
                return t ? t.GetComponent<Renderer>() : null;
            }
            var rubber = SumoPinballRubber();
            var table = new SumoPinballRig.Table
            {
                centre = centre,
                bumperRadius = SumoPinballBumperRadius,
                outlanes = new[] { "L_A", "L_B", "R_A", "R_B" }.Select(tag => Named("MK_PINBALL_OUTLANE_" + tag)).ToArray(),
                mouth = Named("MK_PINBALL_MOUTH"),
                shootAgain = Lit("LAMP_SumoPinballShootAgain"), special = Lit("LAMP_SumoPinballSpecial"),
                spinner = Named("SPIN_SumoPinballSpinner"),
            };

            var flippers = new List<SumoPinballRig.Flipper>();
            foreach (string tag in new[] { "L", "R" })
            {
                var visual = Named("FLIP_SumoPinballFlipper_" + tag);
                Transform pivot = Named($"MK_PINBALL_FLIP_{tag}_PIVOT"), rest = Named($"MK_PINBALL_FLIP_{tag}_REST"), up = Named($"MK_PINBALL_FLIP_{tag}_UP");
                if (!visual || !pivot || !rest || !up || !visual.TryGetComponent(out MeshFilter filter))
                {
                    Debug.LogWarning($"[CarParty] {SumoPinballScene}: the model has no flipper {tag} (FLIP_SumoPinballFlipper_{tag} and its MK_PINBALL_FLIP_ markers).");
                    continue;
                }
                var collider = visual.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                collider.convex = true;
                collider.sharedMaterial = rubber;
                var body = visual.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                var lamp = Named("LAMP_SumoPinballFlip_" + tag);
                if (lamp) lamp.SetParent(visual, true);
                // A red light over the edge it guards, on while that edge is bare.
                var warning = SumoPinballLight(lights, "Flipper warning " + tag, LightType.Point, (pivot.position + rest.position) * 0.5f + Vector3.up * 2.6f,
                    new Color(1f, 0.14f, 0.08f), 34f, 13f);
                warning.enabled = false;
                flippers.Add(new SumoPinballRig.Flipper
                {
                    body = body, pivot = pivot, restTip = rest, upTip = up,
                    lamp = lamp ? lamp.GetComponent<Renderer>() : null, gate = Lit("LAMP_SumoPinballGate_" + tag), warning = warning,
                });
            }
            table.flippers = flippers.ToArray();

            Color[] caps = { new(1f, 0.2f, 0.15f), new(0.25f, 0.5f, 1f), new(1f, 0.85f, 0.2f), new(1f, 0.55f, 0.15f) };
            var bumpers = new List<SumoPinballRig.Bumper>();
            for (int k = 1; Named("SOLID_SumoPinballBumper_" + k) is { } body; k++)
            {
                var flash = SumoPinballLight(lights, "Bumper flash " + k, LightType.Point, body.position + Vector3.up * 3f, caps[(k - 1) % caps.Length], 0f, 13f);
                flash.enabled = false;
                bumpers.Add(new SumoPinballRig.Bumper
                {
                    body = body, ring = Named("RING_SumoPinballBumper_" + k), cap = Lit("CAP_SumoPinballBumper_" + k), skirt = Lit("LIT_SumoPinballSkirt_" + k), flash = flash,
                });
            }
            table.bumpers = bumpers.ToArray();

            var slings = new List<SumoPinballRig.Sling>();
            foreach (string tag in new[] { "L", "R" })
            {
                Transform a = Named($"MK_PINBALL_SLING_{tag}_A"), b = Named($"MK_PINBALL_SLING_{tag}_B");
                if (!a || !b)
                {
                    Debug.LogWarning($"[CarParty] {SumoPinballScene}: the model has no slingshot {tag} (its MK_PINBALL_SLING_ markers).");
                    continue;
                }
                Vector3 middle = (a.position + b.position) * 0.5f;
                Vector3 toCentre = Vector3.ProjectOnPlane(centre.position - middle, Vector3.up).normalized;
                var flash = SumoPinballLight(lights, "Slingshot flash " + tag, LightType.Point, middle + toCentre * 1.5f + Vector3.up * 2.2f, new Color(1f, 0.7f, 0.2f), 0f, 12f);
                flash.enabled = false;
                slings.Add(new SumoPinballRig.Sling { faceA = a, faceB = b, kicker = Named("KICK_SumoPinballSling_" + tag), lamp = Lit("LIT_SumoPinballSling_" + tag), flash = flash });
            }
            table.slings = slings.ToArray();

            var lanes = all.Where(t => t.name.StartsWith("MK_PINBALL_LANE_")).OrderBy(t => t.name, System.StringComparer.Ordinal).ToArray();
            table.lanes = lanes;
            table.laneLamps = lanes.Select(t => Lit("LIT_SumoPinballLane_" + t.name.Substring("MK_PINBALL_LANE_".Length))).ToArray();

            // rubber bounces a car off: posts, lane guides, targets, slingshot bands
            foreach (var t in all)
            {
                bool bouncy = t.name is "SOLID_SumoPinballPosts" or "SOLID_SumoPinballGuides" or "SOLID_SumoPinballBank" or "SOLID_SumoPinballSpinnerPosts"
                              || t.name.StartsWith("SOLID_SumoPinballSling_");
                if (bouncy && t.TryGetComponent(out Collider collider)) collider.sharedMaterial = rubber;
            }
            return table;
        }

        static SumoPinballRig.Show SumoPinballShow(Transform arena)
        {
            var all = arena.GetComponentsInChildren<Transform>(true);
            Transform Named(string name) => all.FirstOrDefault(t => t.name == name);
            Renderer Lit(string name)
            {
                var t = Named(name);
                return t ? t.GetComponent<Renderer>() : null;
            }
            Transform[] Prefixed(string prefix) => all.Where(t => t.name.StartsWith(prefix)).OrderBy(t => t.name, System.StringComparer.Ordinal).ToArray();
            Renderer[] Group(string prefix) => Prefixed(prefix).Select(t => t.GetComponent<Renderer>()).Where(r => r).ToArray();
            return new SumoPinballRig.Show
            {
                orbit = Group("LIT_SumoPinballOrbit_"), dome = Group("LIT_SumoPinballDome_"), bonus = Group("LIT_SumoPinballBonus_"),
                bulbs = Group("BULB_SumoPinball_"), screens = Group("LIT_SumoPinballScreen_"),
                starts = Lit("LIT_SumoPinballStarts"), targets = Lit("LIT_SumoPinballTargets"), glass = Lit("LIT_SumoPinballGlass"), marquee = Lit("LIT_SumoPinballMarquee"),
                flashers = Lit("LIT_SumoPinballFlashers"),
                pages = Prefixed("DMD_SumoPinball_").Select(t => t.gameObject).ToArray(),
                beacon = Named("SPIN_SumoPinballBeacon"),
                people = Prefixed("PERSON_"),
            };
        }

        // glowing parts get the emissive palette, rig lamps a colourable material, steel and chrome glossy; only the table and its load cast or take shadow
        static void SumoPinballLook(Transform arena)
        {
            var glow = SumoPinballGlow();
            var lamp = SumoPinballLampMaterial();
            var gloss = SumoPinballGloss();
            string[] shiny =
            {
                "SOLID_SumoPinballBall", "SOLID_SumoPinballTower", "SOLID_SumoPinballSpinnerPosts", "SOLID_SumoPinballPosts", "SOLID_SumoPinballLane",
                "DECO_SumoPinballRamps", "DECO_SumoPinballPlunger",
            };
            string[] tableDeco =
            {
                "DECO_SumoPinballPlastics", "DECO_SumoPinballApronTrim", "DECO_SumoPinballRamps", "DECO_SumoPinballPlunger", "DECO_SumoPinballDrain",
                "DECO_SumoPinballCabinet",
            };
            foreach (var r in arena.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                bool lit = n.StartsWith("LAMP_");
                bool glows = n.Contains("Glow_") || n.StartsWith("LIT_") || n.StartsWith("CAP_") || n.StartsWith("BULB_") || n.StartsWith("DMD_")
                             || n == "SPIN_SumoPinballBeacon";
                bool art = n.StartsWith("DECO_SumoPinballArt_");
                if (lit) r.sharedMaterial = lamp;
                else if (glows) r.sharedMaterial = glow;
                else if (n.StartsWith("RING_") || n.StartsWith("FLIP_") || shiny.Contains(n)) r.sharedMaterial = gloss;

                bool onTable = n.StartsWith("ROAD_") || n.StartsWith("SOLID_") || n.StartsWith("FLIP_") || n.StartsWith("RING_") || n.StartsWith("KICK_")
                               || n.StartsWith("BRK_") || n == "SPIN_SumoPinballSpinner" || tableDeco.Contains(n);
                if (!onTable || lit || glows) r.shadowCastingMode = ShadowCastingMode.Off;
                if (!onTable && !art && !lit && !glows || n.Contains("Glow_room") || n.Contains("Glow_carpet") || n.Contains("Glow_machines") || n.StartsWith("LIT_SumoPinballScreen"))
                {
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
            }
        }

        // arcade after hours: dim blue moon for shapes and shadows, dark haze, warm lamps over the table, backglass glow, drain red, screens; probe so steel mirrors the lights
        static void SumoPinballLights(Transform root, Transform arena, Transform centre, Transform lights, SumoPinballRig.Show show)
        {
            root.gameObject.AddComponent<DriftAtmosphere>().Within(150f).ClearToSky().Configure(new Vector3(58f, 28f, 0f),
                new Color(0.6f, 0.62f, 1f), 0.42f, new Color(0.04f, 0.035f, 0.09f), 0.0036f, new Color(0.025f, 0.02f, 0.05f),
                new Color(0.3f, 0.3f, 0.55f), new Color(0.34f, 0.24f, 0.4f), new Color(0.08f, 0.08f, 0.16f), 1f);

            var keyAt = FindAllPrefixed(arena, "MK_PINBALL_KEY_");
            foreach (var at in keyAt)
            {
                var key = SumoPinballLight(lights, "Table lamp " + at.name.Substring("MK_PINBALL_KEY_".Length), LightType.Spot, at.position, new Color(1f, 0.9f, 0.74f), 1500f, 80f);
                key.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                key.spotAngle = 104f;
                key.innerSpotAngle = 64f;
            }
            var glass = FindPrefixed(arena, "MK_PINBALL_GLASS");
            if (glass) show.glassLight = SumoPinballLight(lights, "Backglass glow", LightType.Point, glass.position, new Color(0.75f, 0.6f, 1f), 420f, 62f);
            var drain = FindPrefixed(arena, "MK_PINBALL_DRAIN");
            if (drain) show.drainLight = SumoPinballLight(lights, "Drain glow", LightType.Point, drain.position, new Color(1f, 0.1f, 0.06f), 26f, 15f);
            var nest = FindPrefixed(arena, "MK_PINBALL_NEST");
            if (nest) SumoPinballLight(lights, "Nest glow", LightType.Point, nest.position, new Color(1f, 0.55f, 0.75f), 60f, 22f);
            var screens = FindPrefixed(arena, "MK_PINBALL_SCREENS");
            if (screens) SumoPinballLight(lights, "Screens glow", LightType.Point, screens.position, new Color(0.35f, 0.85f, 1f), 380f, 96f);

            var hall = FindPrefixed(arena, "MK_PINBALL_HALL") ?? centre;
            var probe = new GameObject("TableReflections").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(root, false);
            probe.transform.position = hall.position + Vector3.up * 4f;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(60f, 30f, 110f);
            probe.resolution = 128;
            probe.hdr = true;
            probe.shadowDistance = 0f;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.025f, 0.02f, 0.05f);
            probe.farClipPlane = 260f;
        }

        static Light SumoPinballLight(Transform parent, string name, LightType type, Vector3 position, Color colour, float intensity, float range)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.position = position;
            light.type = type;
            light.color = colour;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        static Material SumoPinballGlow()
        {
            string path = $"{Root}/Art/Arenas/Palette_Glow_Pinball.mat";
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", palette);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", palette);
            m.SetColor("_EmissionColor", Color.white * 1.9f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material SumoPinballGloss()
        {
            string path = $"{Root}/Art/Arenas/Palette_Gloss_Pinball.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.84f);
            m.SetFloat("_Metallic", 0.2f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // table lamp: white, self-lit; SumoPinballRig colours each
        static Material SumoPinballLampMaterial()
        {
            string path = $"{Root}/Art/Arenas/SumoPinball_Lamp.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.white);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        // rubber: what hits it comes off again (a car's own hull gives no bounce; the livelier counts)
        static PhysicsMaterial SumoPinballRubber()
        {
            string path = $"{Root}/Materials/PinballRubber.physicMaterial";
            var m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (!m)
            {
                m = new PhysicsMaterial("PinballRubber");
                AssetDatabase.CreateAsset(m, path);
            }
            m.dynamicFriction = 0.25f;
            m.staticFriction = 0.25f;
            m.bounciness = 0.45f;
            m.frictionCombine = PhysicsMaterialCombine.Minimum;
            m.bounceCombine = PhysicsMaterialCombine.Maximum;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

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
    /// Sumo's <b>Dev Pikap</b> (Map_Sumo_01_dohyo), made again from scratch: a giant DJ turntable in a night club, from
    /// its own model (Art/Arenas/SumoPikap.fbx, ArtSource/Maps/_build/SumoPikap.py) in a scene of its own. It takes
    /// the place of the plain round record it used to be (ARENA_01 of SumoArenas.fbx, dressed in the set's scene -
    /// that island is retired, see <see cref="SumoRetiredArenas"/>); the scene keeps its name, so the mode's order,
    /// the build list and the map's name on screen stay as they were.
    /// <list type="bullet">
    /// <item>The whole top of the turntable is the floor: a rounded 51 x 42 m deck, every edge a drop. The platter
    /// (r 18.7 m) is set flush into it and turns, carrying what stands on it; it all but touches the deck's front,
    /// back and left edges. The deck's left corners hold the strobe lamp, the START pad and the 45 adapter; its right
    /// side is the arm board.</item>
    /// <item>The tonearm rests along the right edge as a rail, and once a cycle swings in, plays the record and sweeps
    /// back to the edge (<see cref="SumoPikapRig"/>): the map's twist. Its body, colliders and lights are made here.</item>
    /// <item>Round it: the club. A stage with the DJ's booth and an LED wall, speaker towers on a gallery, a lighting
    /// rig with the sound system's centre cluster overhead, the dance floor and its crowd 40 m below.</item>
    /// </list>
    /// The scene holds the model in the sumo row's free place (<see cref="SumoPikapOrigin"/>), its
    /// <see cref="SumoArenaSet"/> (one arena, eight starts) and the <see cref="MapLinks"/> pointing the Playground's
    /// SumoMode at it. Built again by the upkeep when the model changes (<see cref="BuildSumoPikapIfOutOfDate"/>);
    /// PrototypeBuilder.SumoMaps lists it for the mode.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int SumoPikapVersion = 3;
        public const string SumoPikapScene = "Map_Sumo_01_dohyo";
        const string SumoPikapModelPath = Root + "/Art/Arenas/SumoPikap.fbx";
        const string SumoPikapStampPrefix = "SumoPikap #";
        const float SumoPikapPlatterRadius = 18.7f;       // SumoPikap.py PLAT_R
        const float SumoPikapLooseMass = 55f;             // a loose 45 adapter: a car sends it skating

        // The sumo row's free place: where the set's third island stood (ARENA_03 of SumoArenas, 300 m along from the
        // Playground's arena top; the roof that took the cross's place stands on the row's other side). Not the first
        // island's own spot, where the old record stood: the hill's cake, circus and lighthouse stand there too. No
        // two maps are loaded in one round, but a check that loads every map at once (ArenaTests) would find their
        // ramps and pedestals in the starts of this one.
        static Vector3 SumoPikapOrigin => PlaygroundArenaTop + new Vector3(-300f, 0f, 0f);

        static string SumoPikapPath => $"{MapsFolder}/{SumoPikapScene}.unity";

        static string SumoPikapStamp()
        {
            var bytes = File.Exists(SumoPikapModelPath) ? File.ReadAllBytes(SumoPikapModelPath) : new byte[0];
            using var md5 = System.Security.Cryptography.MD5.Create();
            return Hash128.Compute(System.Convert.ToBase64String(md5.ComputeHash(bytes)) + "|v" + SumoPikapVersion).ToString().Substring(0, 10);
        }

        /// <summary>The model is there and the scene is missing or was built from another model / version.</summary>
        public static bool SumoPikapOutOfDate()
        {
            if (!File.Exists(SumoPikapModelPath)) return false;
            return !File.Exists(SumoPikapPath) || !File.ReadAllText(SumoPikapPath).Contains("m_Name: " + SumoPikapStampPrefix + SumoPikapStamp());
        }

        /// <summary>The upkeep's hook: the scene built again if its model changed (the open scenes put back after).</summary>
        public static void BuildSumoPikapIfOutOfDate()
        {
            if (!SumoPikapOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildSumoPikapScene();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Sumo/Rebuild Dev Pikap")]
        public static void BuildSumoPikap()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildSumoPikapScene();
            RegisterSumoMaps();
        }

        static void BuildSumoPikapScene()
        {
            if (!File.Exists(SumoPikapModelPath))
            {
                Debug.LogError($"[CarParty] {SumoPikapModelPath} is missing: run ArtSource/Maps/_build/SumoPikap.py first.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(SumoPikapModelPath, "SumoPikap", SumoPikapOrigin);
            // A lone ARENA_ node is folded into the model's root on import (as with the pinball table).
            var arena = FindPrefixed(root.transform, "ARENA_") ?? root.transform;
            new GameObject(SumoPikapStampPrefix + SumoPikapStamp());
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
            if (starts.Length != 8) Debug.LogWarning($"[CarParty] {SumoPikapScene}: {starts.Length} starts (8 expected).");

            var lights = new GameObject("Lights").transform;
            lights.SetParent(root.transform, false);
            var deck = SumoPikapDeck(arena, centre, lights);
            var show = SumoPikapShow(arena);
            SumoPikapLook(arena);
            SumoPikapLights(root.transform, arena, centre, lights);
            var rig = root.AddComponent<SumoPikapRig>();
            rig.Configure(deck, show);
            EditorUtility.SetDirty(rig);

            // The loose 45 adapters: light enough to be sent skating, heavy enough to lie where they stop.
            int loose = 0;
            foreach (var body in arena.GetComponentsInChildren<Rigidbody>(true))
            {
                if (body.isKinematic || !body.name.StartsWith("BRK_adapter45_")) continue;
                body.mass = SumoPikapLooseMass;
                loose++;
            }

            // The map's link into the Playground's sumo: this arena set.
            string component = $"{typeof(SumoMode).FullName}, {typeof(SumoMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "arenas", values = new Object[] { set } },
            });
            EditorUtility.SetDirty(links);

            string report = $"{starts.Length} starts, tonearm {(deck.arm ? "ready" : "MISSING")}, {deck.chase.Length} LED groups, {loose} loose adapters, " +
                            $"{show.speakers.Length} speakers (towers and the centre cluster), {show.equalizer.Length} equalizer bars, {show.lasers.Length} lasers, {show.beams.Length} beams, " +
                            $"{show.crowd.Length} crowd groups, {show.tiles.Length} tile groups";
            SaveWithNetworkIds(scene, SumoPikapPath); // (it reopens the scene: nothing of it is read after this)
            Debug.Log($"[CarParty] {SumoPikapScene} built from {SumoPikapModelPath}: {report}.");
        }

        // The deck's moving parts: the record and the platter's rim (drawn turning), the tonearm - a kinematic body at
        // its pivot, the model under it, a box for its tube and one for its head - and the lights the rig works.
        static SumoPikapRig.Deck SumoPikapDeck(Transform arena, Transform centre, Transform lights)
        {
            var all = arena.GetComponentsInChildren<Transform>(true);
            Transform Named(string name) => all.FirstOrDefault(t => t.name == name);
            Renderer Lamp(string name)
            {
                var t = Named(name);
                return t ? t.GetComponent<Renderer>() : null;
            }

            var deck = new SumoPikapRig.Deck
            {
                centre = centre,
                spinning = new[] { Named("SPIN_SumoPikapRecord"), Named("SPIN_SumoPikapPlatter") }.Where(t => t).ToArray(),
                platterRadius = SumoPikapPlatterRadius,
                pivot = Named("MK_PIKAP_PIVOT"), bend = Named("MK_PIKAP_BEND"), head = Named("MK_PIKAP_HEAD"), stylus = Named("MK_PIKAP_STYLUS"),
                drop = Named("MK_PIKAP_DROP"), end = Named("MK_PIKAP_END"),
                rail = Lamp("LAMP_SumoPikapRail"), wedge = Lamp("LAMP_SumoPikapWedge"),
                startLed = Lamp("LAMP_SumoPikapStartLed"), led33 = Lamp("LAMP_SumoPikapLed33"), led45 = Lamp("LAMP_SumoPikapLed45"),
                pitchLed = Lamp("LAMP_SumoPikapPitchLed"), targetLens = Lamp("LAMP_SumoPikapTargetLens"), stylusLamp = Lamp("LAMP_SumoPikapStylus"),
            };

            // The LED ring's groups in the order they are met going clockwise seen from above (the way the record
            // turns): the model's own order, or its reverse - whichever the import made of it.
            var chase = new[] { "a", "b", "c" }.Select(tag => Lamp("LAMP_SumoPikapChase_" + tag)).ToArray();
            Transform dotA = Named("MK_PIKAP_CHASE_A"), dotB = Named("MK_PIKAP_CHASE_B");
            if (dotA && dotB && Vector3.SignedAngle(dotA.position - centre.position, dotB.position - centre.position, Vector3.up) < 0f)
                System.Array.Reverse(chase);
            deck.chase = chase.Where(r => r).ToArray();

            var visual = Named("ARM_SumoPikapTonearm");
            if (visual && deck.pivot && deck.bend && deck.head)
            {
                var arm = new GameObject("PikapTonearm");
                arm.transform.SetParent(arena, false);
                arm.transform.SetPositionAndRotation(deck.pivot.position, Quaternion.identity);
                var body = arm.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                visual.SetParent(arm.transform, true);
                if (deck.stylusLamp) deck.stylusLamp.transform.SetParent(visual, true);
                // The tube from clear of the tower to the bend, the head from the bend to its tip (the markers are at
                // the tube's axis; the head hangs lower: its cartridge). A little larger than the model: at rest the
                // tube's box ends 0.65 m from the deck's edge, so a car it has pushed there has its middle past it.
                Vector3 pivot = deck.pivot.position, bend = deck.bend.position, head = deck.head.position;
                pivot.y = bend.y;
                Vector3 along = (bend - pivot).normalized, out_ = (head - bend).normalized;
                SumoPikapArmBox(arm.transform, "Tube", pivot + along * 1.5f, bend + along * 0.3f, 1.3f, 0.96f, 0f);
                SumoPikapArmBox(arm.transform, "Head", bend - out_ * 0.2f, head + out_ * 0.15f, 2f, 1.3f, -0.15f);
                deck.arm = body;
                deck.armVisual = visual;

                var stylusLight = SumoPikapLight(visual, "Stylus light", LightType.Point,
                    (deck.stylus ? deck.stylus.position : head) + Vector3.up * 0.7f, new Color(0.5f, 0.95f, 1f), 16f, 8f);
                stylusLight.enabled = false;
                deck.stylusLight = stylusLight;
            }
            else Debug.LogWarning($"[CarParty] {SumoPikapScene}: the model has no tonearm (ARM_SumoPikapTonearm and its MK_PIKAP_ markers).");

            // The target light: a spot from its lamp onto where the needle comes down. The rail's warning light.
            var target = Named("MK_PIKAP_TARGET");
            if (target && deck.drop)
            {
                var spot = SumoPikapLight(lights, "Target light", LightType.Spot, target.position, Color.white, 260f, 22f);
                spot.transform.rotation = Quaternion.LookRotation(deck.drop.position - target.position);
                spot.spotAngle = 32f;
                spot.innerSpotAngle = 14f;
                spot.enabled = false;
                deck.targetLight = spot;
            }
            var railAt = Named("MK_PIKAP_RAIL");
            if (railAt)
            {
                var warning = SumoPikapLight(lights, "Rail warning", LightType.Point, railAt.position, new Color(1f, 0.14f, 0.08f), 34f, 15f);
                warning.enabled = false;
                deck.railLight = warning;
            }
            return deck;
        }

        // A box of the arm's body between two points of its axis: this wide across, this tall, its middle lifted.
        static void SumoPikapArmBox(Transform arm, string name, Vector3 from, Vector3 to, float width, float height, float lift)
        {
            var box = new GameObject(name).transform;
            box.SetParent(arm, true);
            box.SetPositionAndRotation((from + to) * 0.5f + Vector3.up * lift, Quaternion.LookRotation(to - from, Vector3.up));
            box.gameObject.AddComponent<BoxCollider>().size = new Vector3(width, height, Vector3.Distance(from, to));
        }

        // The club's show: what pumps, jumps, bobs, sweeps and turns - each glowing part under what it rides on.
        static SumoPikapRig.Show SumoPikapShow(Transform arena)
        {
            var all = arena.GetComponentsInChildren<Transform>(true);
            Transform Named(string name) => all.FirstOrDefault(t => t.name == name);
            void Ride(string prefix, string onPrefix)
            {
                foreach (var t in all.Where(t => t.name.StartsWith(prefix)).ToList())
                {
                    var on = Named(onPrefix + t.name.Substring(prefix.Length));
                    if (on) t.SetParent(on, true);
                }
            }
            Ride("SPKGLOW_", "SPK_");
            Ride("CROWDGLOW_", "CROWD_");
            Ride("DJGLOW_", "DJ_");
            Transform[] Prefixed(string prefix) => all.Where(t => t.name.StartsWith(prefix)).OrderBy(t => t.name, System.StringComparer.Ordinal).ToArray();
            return new SumoPikapRig.Show
            {
                hall = Named("MK_PIKAP_HALL"),
                speakers = Prefixed("SPK_"),
                equalizer = Prefixed("EQ_"),
                lasers = Prefixed("LASER_"),
                beams = Prefixed("BEAM_"),
                crowd = Prefixed("CROWD_"),
                tiles = Prefixed("TILE_").Select(t => t.GetComponent<Renderer>()).Where(r => r).ToArray(),
                dj = Named("DJ_SumoPikap"),
            };
        }

        // What shines and what is far: the glowing parts their emissive palette, the rig's lamps a material it
        // colours, lasers and beams light in the air, vinyl and chrome a glossy palette; only the deck and what
        // stands on it casts or takes a shadow.
        static void SumoPikapLook(Transform arena)
        {
            var glow = SumoPikapGlow();
            var lamp = SumoPikapLampMaterial();
            var laser = SumoPikapAdditive("Laser", 0.7f);
            var beam = SumoPikapAdditive("Beam", 0.13f);
            var gloss = SumoPikapGloss();
            string[] shiny = { "SPIN_SumoPikapRecord", "SOLID_SumoPikapSpindle", "SOLID_SumoPikapAdapter", "SOLID_SumoPikapTarget" };
            string[] deckDeco = { "DECO_SumoPikapWell", "DECO_SumoPikapBody" };
            foreach (var r in arena.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                bool air = n.StartsWith("BEAM_") || n.StartsWith("LASER_");
                bool lit = n.StartsWith("LAMP_");
                bool glows = n.Contains("Glow_") || n.StartsWith("TILE_") || n.StartsWith("EQ_") || n.StartsWith("CROWDGLOW_")
                             || n.StartsWith("SPKGLOW_") || n.StartsWith("DJGLOW_");
                if (n.StartsWith("LASER_")) r.sharedMaterial = laser;
                else if (air) r.sharedMaterial = beam;
                else if (lit) r.sharedMaterial = lamp;
                else if (glows) r.sharedMaterial = glow;
                else if (n.StartsWith("ARM_") || shiny.Contains(n)) r.sharedMaterial = gloss;

                bool onDeck = n.StartsWith("ROAD_") || n.StartsWith("SOLID_") || n.StartsWith("SPIN_") || n.StartsWith("ARM_")
                              || n.StartsWith("BRK_") || deckDeco.Contains(n);
                if (!onDeck || air || lit || glows) r.shadowCastingMode = ShadowCastingMode.Off;
                if (air) r.receiveShadows = false;
                if (!onDeck && !lit && !n.StartsWith("DECO_SumoPikapMarks_") && !n.StartsWith("DECO_SumoPikapGlow_edge"))
                {
                    // The club: far, dark, lit by its own lamps.
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
            }
        }

        // The club at night: a dim violet "moon" for shape and the cars' shadows, dark purple haze, three spots from
        // the rig onto the deck, the strobe's red on the platter's rim, glows down in the club and at the booth - and
        // a probe so the vinyl and the chrome have the club's lights to mirror.
        static void SumoPikapLights(Transform root, Transform arena, Transform centre, Transform lights)
        {
            root.gameObject.AddComponent<DriftAtmosphere>().Within(120f).ClearToSky().Configure(new Vector3(62f, 35f, 0f),
                new Color(0.55f, 0.48f, 1f), 0.38f, new Color(0.06f, 0.025f, 0.1f), 0.0062f, new Color(0.03f, 0.015f, 0.06f),
                new Color(0.3f, 0.2f, 0.55f), new Color(0.42f, 0.14f, 0.38f), new Color(0.07f, 0.08f, 0.2f), 1f);

            var hall = FindPrefixed(arena, "MK_PIKAP_HALL") ?? centre;
            Vector3 middle = hall.position;
            Color[] keys = { new(1f, 0.9f, 0.8f), new(1f, 0.3f, 0.85f), new(0.3f, 0.85f, 1f) };
            float[] strengths = { 560f, 430f, 430f };
            var keyAt = FindAllPrefixed(arena, "MK_PIKAP_KEY_");
            for (int i = 0; i < keyAt.Length; i++)
            {
                var key = SumoPikapLight(lights, "Key " + (i + 1), LightType.Spot, keyAt[i].position, keys[i % keys.Length], strengths[i % strengths.Length], 64f);
                key.transform.rotation = Quaternion.LookRotation(middle - keyAt[i].position);
                key.spotAngle = 86f;
                key.innerSpotAngle = 52f;
            }
            var strobe = FindPrefixed(arena, "MK_PIKAP_STROBE");
            if (strobe) SumoPikapLight(lights, "Strobe", LightType.Point, strobe.position, new Color(1f, 0.1f, 0.06f), 22f, 12f);
            var booth = FindPrefixed(arena, "MK_PIKAP_BOOTH");
            if (booth) SumoPikapLight(lights, "Booth glow", LightType.Point, booth.position, new Color(0.9f, 0.3f, 1f), 46f, 28f);
            // The dance floor, 40 m down: coloured glows over the crowd.
            (Vector3 at, Color colour)[] club =
            {
                (new Vector3(0f, -30f, -38f), new Color(1f, 0.25f, 0.8f)), (new Vector3(-36f, -30f, 22f), new Color(0.2f, 0.85f, 1f)),
                (new Vector3(36f, -30f, 22f), new Color(0.55f, 0.3f, 1f)),
            };
            foreach (var (at, colour) in club)
                SumoPikapLight(lights, "Club glow", LightType.Point, middle + at, colour, 70f, 52f);

            var probe = new GameObject("DeckReflections").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(root, false);
            probe.transform.position = middle + Vector3.up * 4f;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(70f, 30f, 60f);
            probe.resolution = 128;
            probe.hdr = true;
            probe.shadowDistance = 0f;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.03f, 0.015f, 0.06f);
            probe.farClipPlane = 160f;
        }

        static Light SumoPikapLight(Transform parent, string name, LightType type, Vector3 position, Color colour, float intensity, float range)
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

        // The palette lit by itself: neon, LEDs, lenses, the equalizer, the dance floor's tiles, glow sticks.
        static Material SumoPikapGlow()
        {
            string path = $"{Root}/Art/Arenas/Palette_Glow_Pikap.mat";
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

        // The palette, polished: vinyl and chrome.
        static Material SumoPikapGloss()
        {
            string path = $"{Root}/Art/Arenas/Palette_Gloss_Pikap.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.82f);
            m.SetFloat("_Metallic", 0.15f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // A lamp of the deck: white, lit by itself; SumoPikapRig colours each one as it goes.
        static Material SumoPikapLampMaterial()
        {
            string path = $"{Root}/Art/Arenas/SumoPikap_Lamp.mat";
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

        // Unlit, additive, the palette's colour: light in the air, brighter where beams cross.
        static Material SumoPikapAdditive(string name, float strength)
        {
            string path = $"{Root}/Art/Arenas/Palette_{name}_Pikap.mat";
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, strength));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

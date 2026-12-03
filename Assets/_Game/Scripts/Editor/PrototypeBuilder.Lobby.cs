using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The room's lobby (Map_Lobby): a test garage and a compact car-test yard in an industrial estate, where everyone in
    /// a room free-roams between matches. Three sources:
    /// <list type="bullet">
    /// <item>Art/Lobby/LobbyGarage.fbx (ArtSource/Maps/_build/LobbyGarage.py): the yard - the test track (speed bumps,
    /// slalom, table-top, a banked corner), the infield (skidpad, funbox, bowling pins, the smash zone's box walls), the
    /// apron, the garage's outer shell, walls, grass tufts - and the markers for everything else.</item>
    /// <item>The Dyno workshop's modules (Prefabs/Party/Workshop, <see cref="WorkshopImporter"/>): the garage itself,
    /// four bays with the office and the store at its ends, at MK_WORKSHOP; the eight room spawns stand in its bays.</item>
    /// <item>Art/Lobby/Textures (ArtSource/Lobby/_build/lobby_textures.py): the grounds' materials (a mesh named
    /// <c>…__Asphalt</c> etc. gets that ground) and the decals (tyre marks, oil, cracks, patches) at MK_DECAL_ markers.</item>
    /// </list>
    /// The bought props stand at MK_PROP_&lt;kind&gt;_&lt;n&gt; markers (<see cref="LobbyProps"/>): traffic lights, cones,
    /// barrels, crates and tyres loose and networked; lamps, barriers, containers fixed; trees and the industrial blocks
    /// outside the walls looked at only.
    /// <para>
    /// The scene is its own (never split off the Playground); its <see cref="MapLinks"/> hands the Playground's
    /// GameManager the room spawns. Built again by the upkeep when the model or this builder changes
    /// (<see cref="BuildLobbyGarageIfOutOfDate"/>).
    /// </para>
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int LobbyGarageVersion = 10;
        const string LobbyModelPath = Root + "/Art/Lobby/LobbyGarage.fbx";
        const string LobbyArt = Root + "/Art/Lobby";
        const string LobbyTextures = LobbyArt + "/Textures";
        const string LobbyStampPrefix = "LobbyGarage #";
        const string WorkshopPrefabs = Root + "/Prefabs/Party/Workshop/";
        /// <summary>Where the lobby's MK_LOBBY_CENTER goes: south of the playground, clear of the stadium and the coast track.</summary>
        static readonly Vector3 LobbyOrigin = new(0f, 0f, -600f);

        static string LobbyScenePath => $"{MapsFolder}/{LobbyMapScene}.unity";

        const string DriftProps = Root + "/Art/Drift/Prefabs/Individual/";
        const string DriftPrefabs = Root + "/Art/Drift/Prefabs/";
        const string Vegetation = Root + "/Art/Drift/";
        const string PartyProps = Root + "/Art/Resources/Party/";
        const string TownCars = Root + "/Art/ImportedVehicles/AssetsvilleTown/";

        enum PropUse { Loose, Fixed, Scenery, Tree }

        /// <summary>A prop marker kind: its models (one picked per marker), its use (loose props weigh mass), its scale range.</summary>
        class PropSpec
        {
            public readonly string[] paths;
            public readonly PropUse use;
            public readonly float mass, scaleMin, scaleMax;
            /// <summary>The marker is the street line its front stands on (a building), not its middle.</summary>
            public bool front;

            public PropSpec(string[] paths, PropUse use, float mass = 0f, float scaleMin = 1f, float scaleMax = 1f)
            {
                this.paths = paths;
                this.use = use;
                this.mass = mass;
                this.scaleMin = scaleMin;
                this.scaleMax = scaleMax;
            }

            /// <summary>Degrees about the vertical between the model's front and its marker's (a car modelled along x).</summary>
            public float yaw;

            public PropSpec Front()
            {
                front = true;
                return this;
            }

            public PropSpec Yaw(float degrees)
            {
                yaw = degrees;
                return this;
            }
        }

        static PropSpec Loose(string path, float mass) => new(new[] { path }, PropUse.Loose, mass);
        static PropSpec Fixed(string path) => new(new[] { path }, PropUse.Fixed);
        static PropSpec Scenery(float min, float max, params string[] paths) => new(paths, PropUse.Scenery, 0f, min, max);

        static readonly Dictionary<string, PropSpec> LobbyProps = new()
        {
            // the street
            ["trafficlight"] = Loose(PartyProps + "TrafficSignal.fbx", 150f),
            ["streetlamp"] = Fixed(PartyProps + "TrafficStreetLamp.fbx"),
            ["parklamp"] = new(new[] { PartyProps + "TrafficStreetLamp.fbx" }, PropUse.Fixed, 0f, 0.7f, 0.7f),
            ["stopsign"] = Loose(PartyProps + "TrafficSubStopSign.fbx", 30f),
            ["mailbox"] = Loose(PartyProps + "TrafficSubMailbox.fbx", 40f),
            ["bench"] = Loose(PartyProps + "TrafficBench.fbx", 60f),
            ["simit"] = Loose(PartyProps + "TrafficIstSimit.fbx", 80f),
            ["tramstop"] = Fixed(PartyProps + "TrafficIstTramStop.fbx"),
            ["parkingsign"] = Fixed(PartyProps + "TrafficParkingSign.fbx"),
            ["booth"] = Fixed(PartyProps + "ParkBooth.fbx"),
            ["roadbarrier"] = Fixed(PartyProps + "ParkBarrier.fbx"),
            ["worksign"] = Fixed(DriftProps + "ChevronBoard.prefab"),
            ["cone"] = Loose(DriftProps + "TrafficCone.prefab", 4f),
            ["parkedcar"] = new PropSpec(new[] { TownCars + "SK_veh_Sedan_01.FBX", TownCars + "SK_veh_SUV_01.FBX", TownCars + "SK_veh_Pickup_01.FBX",
                TownCars + "SK_veh_PickupOld_01.FBX", TownCars + "SK_veh_SportClassic_01.FBX" }, PropUse.Loose, 380f).Yaw(90f),
            // the neighbourhood: houses on the plot block the way, the ones beyond are looked at
            ["house_a"] = Fixed(PartyProps + "TrafficIstHouse.fbx").Front(),
            ["house_b"] = Fixed(PartyProps + "TrafficIstHouseB.fbx").Front(),
            ["house_c"] = Fixed(PartyProps + "TrafficIstHouseC.fbx").Front(),
            ["house_d"] = Fixed(PartyProps + "TrafficIstHouseD.fbx").Front(),
            ["apartment"] = Fixed(PartyProps + "TrafficApartment.fbx").Front(),
            ["house_far_a"] = Scenery(1f, 1f, PartyProps + "TrafficIstHouse.fbx", PartyProps + "TrafficIstHouseD.fbx").Front(),
            ["house_far_b"] = Scenery(1f, 1f, PartyProps + "TrafficIstHouseB.fbx").Front(),
            ["house_far_c"] = Scenery(1f, 1f, PartyProps + "TrafficIstHouseC.fbx").Front(),
            ["apartment_far"] = Scenery(1f, 1.15f, PartyProps + "TrafficApartment.fbx").Front(),
            // greenery: trees stand on a trunk (a capsule), bushes and the far trees are looked at
            ["streettree"] = new(new[] { PartyProps + "TrafficTree.fbx", PartyProps + "TrafficSubTree.fbx" }, PropUse.Tree, 0f, 0.62f, 0.74f),
            ["parktree"] = new(new[] { PartyProps + "TrafficTree.fbx", PartyProps + "TrafficSubTree.fbx", Vegetation + "TeaGenerated/Vegetation/Alder0.prefab",
                Vegetation + "TeaGenerated/Vegetation/Alder1.prefab" }, PropUse.Tree, 0f, 1f, 1.35f),
            ["lottree"] = new(new[] { PartyProps + "TrafficTree.fbx" }, PropUse.Tree, 0f, 0.8f, 0.9f),
            ["tree_town"] = Scenery(1f, 1.4f, PartyProps + "TrafficTree.fbx", PartyProps + "TrafficSubTree.fbx"),
            ["tree_alder"] = Scenery(7f, 11f, Vegetation + "TeaGenerated/Vegetation/Alder0.prefab", Vegetation + "TeaGenerated/Vegetation/Alder1.prefab", Vegetation + "TeaGenerated/Vegetation/Alder2.prefab"),
            ["tree_spruce"] = Scenery(9f, 14f, Vegetation + "TeaGenerated/Vegetation/Spruce0.prefab", Vegetation + "TeaGenerated/Vegetation/Spruce1.prefab"),
            ["bush"] = Scenery(1.6f, 2.6f, Vegetation + "TeaGenerated/Vegetation/Hazel.prefab"),
            ["pot_plant"] = Scenery(1.2f, 1.5f, Vegetation + "TeaGenerated/Vegetation/Hazel.prefab"),
            // the park
            ["playground"] = Fixed(PartyProps + "TrafficSubPlayground.fbx"),
            // the garage, the forecourt, the yard
            ["g_chest"] = Fixed(DriftProps + "ToolChest.prefab"),
            ["g_rack"] = Fixed(DriftProps + "TireRack.prefab"),
            ["g_cab"] = Fixed(PartyProps + "DynoUnderChest.fbx"),
            ["g_bottles"] = Fixed(PartyProps + "DynoLabRack.fbx"),
            ["g_jack"] = Loose(DriftProps + "FloorJack.prefab", 40f),
            ["g_tarp"] = Fixed(PartyProps + "DynoUnderTarp.fbx"),
            ["oildrum"] = Loose(DriftProps + "OilDrum.prefab", 30f),
            ["tirestack"] = Loose(PartyProps + "DynoUnderTyres.fbx", 45f),
            ["tirestack_big"] = Fixed(PartyProps + "DerbyTires.fbx"),
            ["tirebarrier"] = Fixed(DriftProps + "TireBarrier.prefab"),
            ["barrel"] = Loose(PartyProps + "BombBarrelYellow.fbx", 35f),
            ["floodlight"] = Fixed(DriftProps + "Floodlight.prefab"),
            ["containers_row"] = Fixed(DriftPrefabs + "ContainerClusters/ContainerCluster_Row_3.prefab"),
            ["containers_block"] = Fixed(DriftPrefabs + "ContainerClusters/ContainerCluster_Block_2x2x2.prefab"),
            // motorpark / festival hub props (arches/tents pass-through so no invisible walls; flags/barriers/chevrons loose & knockable!)
            // over the circuit's 15.6 m: its legs stand off the tarmac (as the drift maps size it: 1.65 x width / 16.7)
            ["festivalarch"] = Scenery(1.54f, 1.54f, DriftProps + "FestivalArch.prefab"),
            ["flagbanner"] = Loose(DriftProps + "FlagBanner.prefab", 18f),
            ["grandstand"] = Fixed(DriftProps + "Grandstand.prefab"),
            ["grandstand_far"] = Scenery(1f, 1f, DriftProps + "Grandstand.prefab"),
            ["servicetent"] = Scenery(1f, 1f, DriftProps + "ServiceTent.prefab"),
            ["eventdisplay"] = Fixed(DriftProps + "EventDisplay.prefab"),
            ["sponsorbarrier"] = Loose(DriftProps + "SponsorBarrier.prefab", 35f),
            ["crowdfence"] = Loose(DriftProps + "CrowdFence.prefab", 22f),
            ["racechevron"] = Loose(DriftProps + "RaceChevron.prefab", 25f),
            ["directionsign"] = Loose(DriftProps + "DirectionSign.prefab", 20f),
            ["trackcurb"] = Fixed(DriftProps + "TrackCurb.prefab"),
            ["spectator_cheer"] = Scenery(1f, 1.1f, DriftProps + "SpectatorCheering.prefab"),
            ["spectator_stand"] = Scenery(1f, 1.1f, DriftProps + "SpectatorStanding.prefab"),
            ["spectator_seat"] = Scenery(1f, 1.05f, DriftProps + "SpectatorSeated.prefab"),
            ["tree_pine"] = Scenery(1.1f, 1.75f, Vegetation + "PassGenerated/Vegetation/Pine0.prefab", Vegetation + "PassGenerated/Vegetation/Pine1.prefab", Vegetation + "PassGenerated/Vegetation/Pine2.prefab"),
            ["boulder"] = Scenery(0.9f, 1.6f, Vegetation + "PassGenerated/Vegetation/Boulder0.prefab", Vegetation + "PassGenerated/Vegetation/Boulder1.prefab"),
            // the building site
            ["siteoffice"] = Fixed(DriftProps + "Container.prefab"),
            ["generator"] = Fixed(DriftProps + "Generator.prefab"),
            ["barrier"] = Fixed(DriftProps + "ConcreteBarrier.prefab"),
            ["cablereel"] = Loose(DriftProps + "CableReel.prefab", 40f),
            ["pallet"] = Loose(DriftProps + "Pallet.prefab", 15f),
        };

        /// <summary>The grounds: each mesh named …__&lt;key&gt; wears that one (its texture set, a tint, tiled every so many metres).</summary>
        static readonly (string key, string textures, float tileMeters, float smoothness, Color tint)[] LobbyGrounds =
        {
            ("Asphalt", "Asphalt", 4f, 1f, Color.white), ("AsphaltWorn", "AsphaltWorn", 4f, 0.9f, Color.white),
            ("Concrete", "Concrete", 4f, 0.9f, Color.white), ("Gravel", "Gravel", 2f, 0.6f, Color.white), ("Grass", "Grass", 3.0f, 0.08f, Color.white),
            ("Paving", "Paving", 2f, 0.8f, Color.white), ("Dirt", "Dirt", 4f, 0.5f, Color.white),
            // the showroom's floor: the pavers, pale and polished
            ("ShowroomTile", "Paving", 2.4f, 3.2f, new Color(1.55f, 1.55f, 1.6f)),
        };
        const float LobbyMacroMeters = 46f;   // the slow shade laid over every ground: the tiling never reads

        /// <summary>The decal kinds and their textures (one picked per marker), how dark they may get.</summary>
        static readonly (string kind, string[] textures, float opacity)[] LobbyDecals =
        {
            ("Skid", new[] { "Skid_a", "Skid_b" }, 0.8f), ("Oil", new[] { "Oil_a", "Oil_b" }, 1f),
            ("Crack", new[] { "Crack_a", "Crack_b" }, 1f), ("Patch", new[] { "Patch" }, 1f),
        };

        const float LobbyPinMass = 18f;    // a giant pin: a car at speed sends the whole rack flying
        const float LobbyBoxMass = 8f;     // a cardboard box: next to nothing
        const float WorkshopBayWidth = 4.6f, WorkshopEndWidth = 4f;
        const int WorkshopBays = 4;

        static string LobbyGarageStamp()
        {
            var bytes = File.Exists(LobbyModelPath) ? File.ReadAllBytes(LobbyModelPath) : new byte[0];
            using var md5 = System.Security.Cryptography.MD5.Create();
            return Hash128.Compute(System.Convert.ToBase64String(md5.ComputeHash(bytes)) + "|v" + LobbyGarageVersion).ToString().Substring(0, 10);
        }

        /// <summary>A root object of this name in Map_Lobby keeps the builder off it: hand edits stay.</summary>
        const string LobbyLockName = "LOBBY_LOCKED_HAND_EDITS (delete me to let the builder rebuild)";

        /// <summary>Map_Lobby is locked: edited by hand, not to be rebuilt by the upkeep or the playground updates.</summary>
        public static bool LobbyLocked() => File.Exists(LobbyScenePath) && File.ReadAllText(LobbyScenePath).Contains("m_Name: " + LobbyLockName);

        [MenuItem("Car Party/Maps/Lobby: Lock (Keep My Hand Edits)")]
        public static void LockLobby()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);
            if (!scene.GetRootGameObjects().Any(g => g.name == LobbyLockName))
            {
                var marker = new GameObject(LobbyLockName);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(marker, scene);
            }
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[CarParty] Map_Lobby locked: the builder leaves it alone (delete the LOBBY_LOCKED_HAND_EDITS object to unlock).");
        }

        /// <summary>The model is there and the scene is missing or was built from another model / version (never when locked).</summary>
        public static bool LobbyGarageOutOfDate()
        {
            if (!File.Exists(LobbyModelPath) || LobbyLocked()) return false;
            return !File.Exists(LobbyScenePath) || !File.ReadAllText(LobbyScenePath).Contains("m_Name: " + LobbyStampPrefix + LobbyGarageStamp());
        }

        /// <summary>The upkeep's hook: the scene built again if its model changed (the open scenes put back after).</summary>
        public static void BuildLobbyGarageIfOutOfDate()
        {
            if (!LobbyGarageOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildLobbyGarageScene();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Rebuild Lobby (Garage)")]
        public static void RebuildLobbyGarage()
        {
            if (!Application.isBatchMode && LobbyLocked() && !EditorUtility.DisplayDialog("Rebuild the lobby",
                    "Map_Lobby is locked: it was edited by hand. Rebuilding it from the model loses those edits.", "Rebuild", "Cancel"))
                return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildLobbyGarageScene();
        }

        /// <summary>
        /// The lobby scene built again, and the Playground pointed at it (an old lobby still in the Playground taken
        /// out): what "Update Playground From Models" and a rebuild from scratch do for the lobby.
        /// </summary>
        public static void AddLobbyToPlayground()
        {
            if (LobbyLocked()) Debug.Log("[CarParty] Map_Lobby is locked (hand edits): not rebuilt.");
            else BuildLobbyGarageScene();
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects().Where(r => r.name is "Lobby" or "LobbySpawnPoints").ToList())
                Object.DestroyImmediate(root);
            SetLobbyScene(scene, LobbyMapScene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>The Playground's own lobby: none any more (the lobby is its own scene, its spawns linked in).</summary>
        static (Transform[] spawns, float fallY) BuildLobby() => (System.Array.Empty<Transform>(), LobbyOrigin.y - 11f);

        /// <summary>Room spawns (set again by the lobby's MapLinks when it loads) and the height below which a car in the room is put back.</summary>
        static void ConfigureLobby(GameManager gameManager, Transform[] spawns, float fallY)
        {
            var so = new SerializedObject(gameManager);
            AssignArray(so.FindProperty("lobbySpawnPoints"), spawns);
            so.FindProperty("lobbyRespawnHeight").floatValue = fallY;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildLobbyGarageScene()
        {
            if (!File.Exists(LobbyModelPath))
            {
                Debug.LogError($"[CarParty] {LobbyModelPath} is missing: run ArtSource/Maps/_build/LobbyGarage.py first.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(LobbyModelPath, "Lobby", LobbyOrigin).transform;
            new GameObject(LobbyStampPrefix + LobbyGarageStamp());
            var random = new System.Random(2611);

            // The room spawns: two cars a bay in the workshop, facing out.
            var spawnRoot = new GameObject("LobbySpawnPoints").transform;
            spawnRoot.SetParent(root, false);
            var spawns = FindAllPrefixed(root, "MK_LOBBY_SPAWN_")
                .OrderBy(m => int.Parse(m.name.Substring("MK_LOBBY_SPAWN_".Length)))
                .Select((m, i) => SpawnAbove(m, spawnRoot, $"LobbySpawn_{i + 1}", 0.3f)).ToArray();
            if (spawns.Length != 8) Debug.LogWarning($"[CarParty] The lobby has {spawns.Length} spawns (8 expected).");

            // The loose things of the model: the giant pins roll (a capsule), the boxes weigh nothing.
            int pins = 0, boxes = 0;
            var pinBodies = new List<Rigidbody>();
            foreach (var body in root.GetComponentsInChildren<Rigidbody>(true))
            {
                if (body.name.StartsWith("BRK_pin_"))
                {
                    Object.DestroyImmediate(body.GetComponent<BoxCollider>());
                    // A rolling body over a flat foot: stood up it stays up (a capsule's round end would tip it over).
                    var capsule = body.gameObject.AddComponent<CapsuleCollider>();
                    capsule.direction = 1;
                    capsule.height = 1.9f;
                    capsule.radius = 0.4f;
                    capsule.center = new Vector3(0f, 1.25f, 0f);
                    var foot = body.gameObject.AddComponent<BoxCollider>();
                    foot.size = new Vector3(0.5f, 0.3f, 0.5f);
                    foot.center = new Vector3(0f, 0.15f, 0f);
                    body.mass = LobbyPinMass;
                    // Hollow and giant: a plastic "tok", not the concrete a nameless thing would sound as.
                    Impact.ImpactSurfaceTag.Set(body.gameObject, Impact.ImpactSurface.Plastic);
                    pinBodies.Add(body);
                    pins++;
                }
                else if (body.name.StartsWith("BRK_box_"))
                {
                    body.mass = LobbyBoxMass;
                    boxes++;
                }
            }

            // Car bowling: the pins stood up again after every roll (MK_BOWLING, mid-deck).
            var bowlingMarker = FindPrefixed(root, "MK_BOWLING");
            if (bowlingMarker && pinBodies.Count > 0)
            {
                var bowling = new GameObject("LobbyBowling");
                bowling.transform.SetParent(root, false);
                bowling.transform.position = bowlingMarker.position;
                bowling.AddComponent<Modes.LobbyBowling>().Configure(pinBodies.OrderBy(b => b.name).ToArray());
            }

            var glow = LobbyGlowMaterial();
            var grounds = LobbyGroundMaterials();
            int groundMeshes = 0;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = renderer.name;
                if (n.StartsWith("DECO_LobbyGlow_"))
                {
                    renderer.sharedMaterial = glow;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                int split = n.LastIndexOf("__", System.StringComparison.Ordinal);
                if (split > 0 && grounds.TryGetValue(n.Substring(split + 2), out var ground))
                {
                    renderer.sharedMaterial = ground;
                    renderer.shadowCastingMode = ShadowCastingMode.Off; // flat: it casts on nothing
                    groundMeshes++;
                }
                // Grass tufts and the fence's wire: too thin to cast a shadow worth its cost.
                if (n.StartsWith("DECO_LobbyTufts_") || n == "DECO_LobbyFence") renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            var glass = LobbyGlassMaterial();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                if (renderer.name.StartsWith("DECO_LobbyGlass_"))
                {
                    renderer.sharedMaterial = glass;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }

            var workshop = BuildLobbyWorkshop(root);
            bool showroomReady = BuildLobbyShowroom(root);
            bool tireBayReady = BuildLobbyTireBay(root);
            int gates = BuildLobbyMovingParts(root);
            var props = PlaceLobbyProps(root, random);
            int decals = PlaceLobbyDecals(root, random);

            var ballSpawn = FindPrefixed(root, "MK_BALL_SPAWN");
            if (ballSpawn)
            {
                var ball = CreateFootballBall(ballSpawn.position);
                ball.name = "LobbyBall"; // "Ball" is the stadium's
                ball.transform.SetParent(root, true);
            }

            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new()
                {
                    target = "GameSystems", component = $"{typeof(GameManager).FullName}, {typeof(GameManager).Assembly.GetName().Name}",
                    field = "lobbySpawnPoints", array = true, values = spawns.Cast<Object>().ToArray(),
                },
            });
            EditorUtility.SetDirty(links);

            bool workshopReady = workshop; // (read before the save: it reopens the scene)
            SaveWithNetworkIds(scene, LobbyScenePath);
            Debug.Log($"[CarParty] {LobbyMapScene} built from {LobbyModelPath}: {spawns.Length} spawns, workshop {(workshopReady ? "ready" : "MISSING")}, showroom {(showroomReady ? "ready" : "MISSING")}, {gates} barriers, " +
                      $"{groundMeshes} ground meshes, {decals} decals, {pins} pins, {boxes} boxes, " +
                      $"props {string.Join(", ", props.OrderBy(p => p.Key).Select(p => $"{p.Key} {p.Value}"))}.");
        }

        // ---------------------------------------------------------------- the garage: the Dyno workshop's modules

        /// <summary>
        /// The garage at MK_WORKSHOP: the Dyno hall's modules laid out as its builder does for four bays (structure
        /// slices, the rear columns, the two front end columns, the office and the store), turned so its open front
        /// faces the yard, with the colliders and the warm lamps of the hall.
        /// </summary>
        static Transform BuildLobbyWorkshop(Transform root)
        {
            var marker = FindPrefixed(root, "MK_WORKSHOP");
            if (!marker || !AssetDatabase.LoadAssetAtPath<GameObject>(WorkshopPrefabs + "Structure_01.prefab"))
            {
                Debug.LogWarning("[CarParty] Lobby: no MK_WORKSHOP or no workshop prefabs (Car Party/Maps/Workshop/Import...).");
                return null;
            }
            var hall = new GameObject("Workshop").transform;
            hall.SetParent(root, false);
            var forward = Vector3.ProjectOnPlane(marker.forward, Vector3.up).normalized;
            // The modules' open front is their local -z: it faces the marker's forward (the yard).
            hall.SetPositionAndRotation(marker.position, Quaternion.LookRotation(-forward));

            GameObject Module(string name, float x)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(WorkshopPrefabs + name + ".prefab"), hall);
                go.transform.localPosition = new Vector3(x, 0f, 0f);
                go.transform.localRotation = Quaternion.identity;
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) MakeStatic(t.gameObject);
                return go;
            }
            void Box(Transform parent, string name, Vector3 centre, Vector3 size)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = centre;
                go.AddComponent<BoxCollider>().size = size;
            }
            void Lamp(Transform parent, string name, Vector3 at, float intensity, float range, float angle)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = at;
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var light = go.AddComponent<Light>();
                light.type = LightType.Spot;
                light.spotAngle = angle;
                light.innerSpotAngle = angle * 0.65f;
                light.color = Mathf.CorrelatedColorTemperatureToRGB(3300f).gamma;
                light.intensity = intensity;
                light.range = range;
                light.shadows = LightShadows.None;
            }

            for (int i = 0; i < WorkshopBays; i++)
            {
                var slice = Module($"Structure_{i % 4 + 1:00}", (i - (WorkshopBays - 1) * 0.5f) * WorkshopBayWidth).transform;
                Box(slice, "FloorCollision", new Vector3(0f, -0.14f, 0f), new Vector3(WorkshopBayWidth, 0.28f, 16f));
                Box(slice, "RearWallCollision", new Vector3(0f, 2.35f, 7.9f), new Vector3(WorkshopBayWidth, 4.7f, 0.3f));
                var conduit = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(WorkshopPrefabs + "Conduit.prefab"), slice);
                var roof = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(WorkshopPrefabs + $"RoofOccluder_{i % 4 + 1:00}.prefab"), slice);
                MakeStatic(conduit);
                MakeStatic(roof);
                Lamp(slice, "WarmFront", new Vector3(0f, 6f, -3.5f), 10f, 11f, 80f);
                Lamp(slice, "WarmRear", new Vector3(0f, 6f, 3.4f), 10f, 11f, 80f);
            }
            for (int i = 0; i <= WorkshopBays; i++)
            {
                float x = (i - WorkshopBays * 0.5f) * WorkshopBayWidth;
                Module("BoundaryRear", x);
                if (i == 0 || i == WorkshopBays) Module("BoundaryFront", x);
            }
            float endX = (WorkshopBays * WorkshopBayWidth + WorkshopEndWidth) * 0.5f;
            foreach (var (name, x) in new[] { ("Office_End", -endX), ("Storage_End", endX) })
            {
                var end = Module(name, x).transform;
                var occluder = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(WorkshopPrefabs + name + "_Occluder.prefab"), end);
                MakeStatic(occluder);
                Box(end, "EndFloorCollision", new Vector3(0f, -0.14f, 0f), new Vector3(WorkshopEndWidth, 0.28f, 16f));
                Box(end, "EndWallCollision", new Vector3(x < 0f ? -1.9f : 1.9f, 3.8f, 0f), new Vector3(0.24f, 7.6f, 16f));
                Box(end, "EndRearCollision", new Vector3(0f, 3.8f, 7.9f), new Vector3(WorkshopEndWidth, 7.6f, 0.3f));
                Lamp(end, "EndWarmFill", new Vector3(0f, 5.4f, 1f), 6f, 10f, 80f);
            }
            return hall;
        }

        // ---------------------------------------------------------------- the showroom

        /// <summary>
        /// The showroom's working parts: <see cref="Modes.LobbyShowroom"/> with its entry pad (MK_SHOWROOM_ENTRY, its
        /// scale the pad's radius), the way out, the eight platforms; a label over the pad; a lamp over each platform.
        /// </summary>
        static bool BuildLobbyShowroom(Transform root)
        {
            var entry = FindPrefixed(root, "MK_SHOWROOM_ENTRY");
            var exit = FindPrefixed(root, "MK_SHOWROOM_EXIT");
            var slots = FindAllPrefixed(root, "MK_SHOWROOM_SLOT_").OrderBy(m => int.Parse(m.name.Substring("MK_SHOWROOM_SLOT_".Length))).ToArray();
            if (!entry || !exit || slots.Length == 0)
            {
                Debug.LogWarning("[CarParty] Lobby: the showroom's markers are missing.");
                return false;
            }
            var showroom = new GameObject("Showroom").transform;
            showroom.SetParent(root, false);
            var label = CarParty.Modes.ArenaKit.Label(showroom, "ShowroomLabel", entry.position + Vector3.up * 3.4f, Quaternion.identity, CarParty.Localization.Loc.T("lobby.showroom.enter"), 0.032f,
                new Color(0.55f, 0.95f, 1f));
            var component = showroom.gameObject.AddComponent<CarParty.Modes.LobbyShowroom>();
            component.Configure(entry, Mathf.Abs(entry.lossyScale.x), exit, slots, label);
            EditorUtility.SetDirty(component);
            foreach (var marker in FindAllPrefixed(root, "MK_SHOWROOM_LIGHT_"))
            {
                var light = new GameObject($"ShowroomLight_{marker.name.Substring("MK_SHOWROOM_LIGHT_".Length)}").AddComponent<Light>();
                light.transform.SetParent(showroom, false);
                light.transform.SetPositionAndRotation(marker.position, Quaternion.LookRotation(Vector3.down + Vector3.forward * 0.15f));
                light.type = LightType.Spot;
                light.spotAngle = 70f;
                light.innerSpotAngle = 40f;
                light.range = 9f;
                light.intensity = 9f;
                light.color = new Color(1f, 0.96f, 0.9f);
                light.shadows = LightShadows.None;
            }
            return true;
        }

        static bool BuildLobbyTireBay(Transform root)
        {
            var marker = FindPrefixed(root, "MK_TIRE_BAY");
            if (!marker) return false;
            var go = new GameObject("TireChangeBay");
            go.transform.SetParent(root, false);
            go.transform.position = marker.position;
            var label = CarParty.Modes.ArenaKit.Label(go.transform, "TireBayLabel", marker.position + Vector3.up * 3.8f, Quaternion.identity,
                CarParty.Localization.Loc.T("lobby.tires.off"), 0.032f, new Color(1f, 0.85f, 0.25f));
            var bay = go.AddComponent<CarParty.Modes.LobbyTireBay>();
            bay.Configure(marker, Mathf.Max(3.5f, Mathf.Abs(marker.lossyScale.x)), label);
            EditorUtility.SetDirty(bay);
            return true;
        }

        /// <summary>
        /// The lifting barriers (MK_BOOM_&lt;n&gt; at a pivot facing along its arm GATE_arm_&lt;n&gt;, the arm's length its
        /// scale) and the car wash's brushes (SPIN_&lt;deg/s&gt;_…, turning to be looked at). Returns the barriers made.
        /// </summary>
        static int BuildLobbyMovingParts(Transform root)
        {
            int gates = 0;
            var all = root.GetComponentsInChildren<Transform>(true);
            foreach (var marker in FindAllPrefixed(root, "MK_BOOM_"))
            {
                string id = marker.name.Substring("MK_BOOM_".Length);
                var arm = all.FirstOrDefault(t => t.name == "GATE_arm_" + id);
                if (!arm) continue;
                var gate = new GameObject($"BoomGate_{id}");
                gate.transform.SetParent(root, false);
                gate.transform.position = marker.position;
                var component = gate.AddComponent<CarParty.Modes.LobbyBoomGate>();
                component.Configure(arm, marker.forward, Mathf.Abs(marker.lossyScale.z));
                EditorUtility.SetDirty(component);
                gates++;
            }
            foreach (var t in all.Where(t => t.name.StartsWith("SPIN_")))
            {
                var parts = t.name.Split('_');
                float speed = parts.Length > 1 && float.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float parsed) ? parsed : 200f;
                t.gameObject.AddComponent<CarParty.Modes.LobbySpinner>().DegreesPerSecond = speed;
                foreach (var c in t.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                t.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            }
            return gates;
        }

        static Material LobbyGlassMaterial()
        {
            string path = $"{LobbyArt}/LobbyGlass.mat";
            var glassShader = Shader.Find("CarParty/LobbyGlass") ?? Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(glassShader);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != glassShader)
            {
                m.shader = glassShader;
            }
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(0.55f, 0.78f, 0.92f, 0.18f));
            if (m.HasProperty("_FresnelColor"))
            {
                m.SetColor("_FresnelColor", new Color(0.86f, 0.95f, 1f, 0.72f));
                m.SetFloat("_FresnelPower", 2.3f);
                m.SetColor("_SheenColor", new Color(1f, 1f, 1f, 0.26f));
                m.SetFloat("_SheenScale", 0.22f);
                m.SetColor("_SpecColor", new Color(1f, 0.98f, 0.92f, 1f));
                m.SetFloat("_SpecPower", 96f);
                m.SetFloat("_SpecIntensity", 0.9f);
            }
            else
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetFloat("_Smoothness", 0.95f);
                m.SetFloat("_Metallic", 0f);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- props

        /// <summary>The bought props at the model's MK_PROP_ markers, standing on the ground there. Returns the count per kind.</summary>
        static Dictionary<string, int> PlaceLobbyProps(Transform root, System.Random random)
        {
            var counts = new Dictionary<string, int>();
            var groups = new Dictionary<PropUse, Transform>();
            foreach (PropUse use in System.Enum.GetValues(typeof(PropUse)))
            {
                groups[use] = new GameObject($"Props_{use}").transform;
                groups[use].SetParent(root, false);
            }
            var palette = PaletteMaterial();
            foreach (var marker in FindAllPrefixed(root, "MK_PROP_"))
            {
                string rest = marker.name.Substring("MK_PROP_".Length);
                string kind = rest.Substring(0, rest.LastIndexOf('_'));
                if (!LobbyProps.TryGetValue(kind, out var spec))
                {
                    Debug.LogWarning($"[CarParty] Lobby prop marker {marker.name}: no prop for '{kind}'.");
                    continue;
                }
                string path = spec.paths[random.Next(spec.paths.Length)];
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!asset)
                {
                    Debug.LogWarning($"[CarParty] Lobby prop '{kind}': {path} is missing.");
                    continue;
                }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                if (spec.use == PropUse.Loose) PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                counts[kind] = counts.TryGetValue(kind, out int c) ? c + 1 : 1;
                go.name = $"{(spec.use == PropUse.Loose ? "BRK" : "PROP")}_{kind}_{counts[kind]:00}";
                go.transform.SetParent(groups[spec.use], false);
                var forward = Vector3.ProjectOnPlane(marker.forward, Vector3.up);
                // The marker's heading on top of the model's own root turn (an FBX made Z-up keeps its -90 about x).
                var heading = forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity;
                go.transform.SetPositionAndRotation(marker.position, heading * Quaternion.Euler(0f, spec.yaw, 0f) * asset.transform.localRotation);
                float scale = spec.scaleMin + (spec.scaleMax - spec.scaleMin) * (float)random.NextDouble();
                go.transform.localScale *= scale;

                // A party model wears the palette (its import brings none).
                if (path.StartsWith(PartyProps))
                    foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
                        renderer.sharedMaterials = Enumerable.Repeat(palette, renderer.sharedMaterials.Length).ToArray();

                // Standing on the marker: its lowest point on the marker's height.
                var renderers = go.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) continue;
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                go.transform.position += Vector3.up * (marker.position.y - bounds.min.y + 0.01f);
                if (spec.front)
                {
                    // A building's front (its model's -z side, the door) on the street line, the rest behind it.
                    var local = LocalBounds(go.transform, renderers);
                    go.transform.position += go.transform.forward * (-local.min.z * go.transform.lossyScale.z);
                }

                if (spec.use == PropUse.Tree)
                {
                    // A tree stops a car at its trunk only: a capsule at the foot, the crown passes through.
                    foreach (var collider in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
                    var trunk = new GameObject("Trunk");
                    trunk.transform.SetParent(go.transform, false);
                    trunk.transform.position = marker.position + Vector3.up * 1.6f;
                    var capsule = trunk.AddComponent<CapsuleCollider>();
                    capsule.radius = 0.32f / Mathf.Max(0.01f, go.transform.lossyScale.x);
                    capsule.height = 3.2f / Mathf.Max(0.01f, go.transform.lossyScale.y);
                    foreach (var t in go.GetComponentsInChildren<Transform>(true)) MakeStatic(t.gameObject);
                    continue;
                }
                if (spec.use == PropUse.Scenery)
                {
                    // Looked at only (outside the walls, or a bush in a planter): no colliders, no shadow from far blocks.
                    foreach (var collider in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
                    foreach (var t in go.GetComponentsInChildren<Transform>(true)) MakeStatic(t.gameObject);
                    continue;
                }
                // One collider round the whole of it where the model brings none.
                if (!go.GetComponentInChildren<Collider>())
                {
                    var local = LocalBounds(go.transform, renderers);
                    var box = go.AddComponent<BoxCollider>();
                    box.center = local.center;
                    box.size = local.size;
                }
                if (spec.use == PropUse.Loose)
                {
                    AddBody(go, spec.mass);
                    MakeNetworked(go);
                }
                else
                {
                    foreach (var t in go.GetComponentsInChildren<Transform>(true)) MakeStatic(t.gameObject);
                }
            }
            return counts;
        }

        static Bounds LocalBounds(Transform root, Renderer[] renderers)
        {
            var b = new Bounds();
            bool first = true;
            foreach (var r in renderers)
            {
                var wb = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? wb.min.x : wb.max.x, (i & 2) == 0 ? wb.min.y : wb.max.y, (i & 4) == 0 ? wb.min.z : wb.max.z);
                    var p = root.InverseTransformPoint(corner);
                    if (first) b = new Bounds(p, Vector3.zero);
                    else b.Encapsulate(p);
                    first = false;
                }
            }
            return b;
        }

        // ---------------------------------------------------------------- decals

        /// <summary>
        /// URP decal projectors at the MK_DECAL_&lt;kind&gt;_&lt;n&gt; markers, looking straight down, their size the
        /// marker's scale (width, length along its forward). A shallow box: the cars driving through are barely touched.
        /// </summary>
        static int PlaceLobbyDecals(Transform root, System.Random random)
        {
            var decalRoot = new GameObject("Decals").transform;
            decalRoot.SetParent(root, false);
            var materials = LobbyDecals.ToDictionary(d => d.kind, d => d.textures.Select(t => LobbyDecalMaterial(t, d.opacity)).ToArray());
            int count = 0;
            foreach (var marker in FindAllPrefixed(root, "MK_DECAL_"))
            {
                string kind = marker.name.Split('_')[2];
                if (!materials.TryGetValue(kind, out var set)) continue;
                var go = new GameObject($"Decal_{kind}_{++count:000}");
                go.transform.SetParent(decalRoot, false);
                // The decal textures run along their u: the projector's x goes along the marker's forward (its length,
                // the empty's Blender Y scale - Unity's z), its y across (the width).
                var right = Vector3.ProjectOnPlane(marker.right, Vector3.up).normalized;
                go.transform.SetPositionAndRotation(marker.position + Vector3.up * 0.2f, Quaternion.LookRotation(Vector3.down, right));
                var projector = go.AddComponent<DecalProjector>();
                projector.material = set[random.Next(set.Length)];
                var size = marker.lossyScale;
                projector.size = new Vector3(Mathf.Abs(size.z), Mathf.Abs(size.x), 0.45f);
                projector.pivot = new Vector3(0f, 0f, 0.225f);
                projector.fadeFactor = 1f;
                projector.drawDistance = 160f;
            }
            return count;
        }

        static Material LobbyDecalMaterial(string texture, float opacity)
        {
            string path = $"{LobbyArt}/LobbyDecal_{texture}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Shader Graphs/Decal"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("Base_Map", LobbyTexture($"LobbyDecal_{texture}.png", TextureImporterType.Default, true, true));
            if (m.HasProperty("_DecalBlend")) m.SetFloat("_DecalBlend", opacity);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- materials

        /// <summary>The grounds' URP Lit materials: colour, relief and smoothness tiled by the ground's size, the slow macro shade as the detail map.</summary>
        static Dictionary<string, Material> LobbyGroundMaterials()
        {
            var macro = LobbyTexture("LobbyMacro.png", TextureImporterType.Default, true, false);
            var result = new Dictionary<string, Material>();
            foreach (var (key, textures, tile, smooth, tint) in LobbyGrounds)
            {
                string path = $"{LobbyArt}/LobbyGround_{key}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m)
                {
                    m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(m, path);
                }
                var scale = Vector2.one / tile;
                m.SetTexture("_BaseMap", LobbyTexture($"Lobby{textures}_Albedo.png", TextureImporterType.Default, true, false));
                m.SetTextureScale("_BaseMap", scale);
                m.SetColor("_BaseColor", tint);
                m.SetTexture("_BumpMap", LobbyTexture($"Lobby{textures}_Normal.png", TextureImporterType.NormalMap, false, false));
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
                if (smooth > 1f)
                {
                    // A polished floor: one smoothness all over, not the pavers' own.
                    m.SetTexture("_MetallicGlossMap", null);
                    m.DisableKeyword("_METALLICSPECGLOSSMAP");
                    m.SetFloat("_Smoothness", 0.78f);
                }
                else
                {
                    m.SetTexture("_MetallicGlossMap", LobbyTexture($"Lobby{textures}_Mask.png", TextureImporterType.Default, false, false));
                    m.EnableKeyword("_METALLICSPECGLOSSMAP");
                    m.SetFloat("_Smoothness", smooth);
                }
                m.SetFloat("_Metallic", 0f);
                // The detail map: the macro shade over many tiles (x2 multiply: 0.5 grey changes nothing). Its UVs
                // are the base map's (already tiled), so its scale is a fraction of a tile.
                m.SetTexture("_DetailAlbedoMap", macro);
                m.SetTextureScale("_DetailAlbedoMap", Vector2.one * (tile / LobbyMacroMeters));
                m.SetFloat("_DetailAlbedoMapScale", 1f);
                m.EnableKeyword("_DETAIL_MULX2");
                m.enableInstancing = true;
                EditorUtility.SetDirty(m);
                result[key] = m;
            }
            return result;
        }

        /// <summary>A lobby texture with its import set for its use: repeat-wrapped, mipmapped, sharp at grazing angles.</summary>
        static Texture2D LobbyTexture(string file, TextureImporterType type, bool sRGB, bool alpha)
        {
            string path = $"{LobbyTextures}/{file}";
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                bool decal = file.StartsWith("LobbyDecal_");
                var wrap = decal ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (importer.textureType != type || importer.sRGBTexture != sRGB || importer.alphaIsTransparency != alpha || importer.wrapMode != wrap
                    || importer.alphaSource != TextureImporterAlphaSource.FromInput
                    || importer.anisoLevel != 8 || importer.maxTextureSize != 2048 || importer.textureCompression != TextureImporterCompression.CompressedHQ)
                {
                    importer.textureType = type;
                    importer.sRGBTexture = sRGB;
                    importer.alphaIsTransparency = alpha;
                    importer.alphaSource = TextureImporterAlphaSource.FromInput; // the masks keep their smoothness in alpha
                    importer.wrapMode = wrap;
                    importer.mipmapEnabled = true;
                    importer.anisoLevel = 8;
                    importer.filterMode = FilterMode.Trilinear;
                    importer.maxTextureSize = 2048;
                    importer.textureCompression = TextureImporterCompression.CompressedHQ;
                    importer.SaveAndReimport();
                }
            }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!texture) Debug.LogWarning($"[CarParty] Lobby texture {path} is missing: run ArtSource/Lobby/_build/lobby_textures.py.");
            return texture;
        }

        // The sign's letters: the palette lit by itself.
        static Material LobbyGlowMaterial()
        {
            string path = $"{LobbyArt}/LobbyGarage_Glow.mat";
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
            m.SetColor("_EmissionColor", Color.white * 1.8f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

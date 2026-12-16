using System.Collections.Generic;
using System.Linq;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.TrackGen.Game.EditorTools
{
    /// <summary>Builds Map_Lobby.unity: a ~1.1 km circuit round a flat infield holding the pit, workshop, tyre bay, showroom and drift park.</summary>
    public static class LobbyTrackBuilder
    {
        const string LobbyScenePath = "Assets/_Game/Scenes/Maps/Map_Lobby.unity";
        const string TracksFolder = "Assets/_Game/TrackGen/Tracks";
        const string DefinitionPath = TracksFolder + "/Lobby_Motorpark.asset";
        const string MaterialsFolder = "Assets/_Game/TrackGen/Materials";
        const string AsphaltPath = MaterialsFolder + "/M_TrackGen_Asphalt.mat";
        const string MeadowBiomePath = "Assets/_Game/TrackGen/Biomes/Biome_Meadow.asset";
        const string PineBiomePath = "Assets/_Game/TrackGen/Biomes/Biome_PineHills.asset";
        const string LobbyProps = "Assets/_Game/TrackGen/Prefabs/Lobby";
        const string LobbyKitPath = "Assets/_Game/TrackGen/Biomes/Biome_LobbyKit.asset";
        const string LobbyArt = "Assets/_Game/Art/Lobby/";
        const string WorkshopPrefabs = "Assets/_Game/Prefabs/Party/Workshop/";
        const string DriftProps = "Assets/_Game/Art/Drift/Prefabs/Individual/";

        /// <summary>The race track whose road, kerbs, walls and land the lobby wears.</summary>
        const string LobbyLook = "Meadow";

        /// <summary>Matches PrototypeBuilder.Lobby.LobbyOrigin.</summary>
        static readonly Vector3 LobbyOrigin = new(0f, 0f, -600f);

        readonly struct Seg
        {
            public readonly float length, radius, degrees, rise, bank;
            Seg(float length, float radius, float degrees, float rise, float bank)
            {
                this.length = length; this.radius = radius; this.degrees = degrees; this.rise = rise; this.bank = bank;
            }
            public bool IsStraight => radius <= 0f;
            public static Seg S(float length, float rise = 0f) => new(length, 0f, 0f, rise, 0f);
            public static Seg A(float radius, float degrees, float rise = 0f, float bank = 0f) => new(0f, radius, degrees, rise, bank);
            public Seg WithLength(float l) => new(l, radius, degrees, rise, bank);
            public Seg WithRise(float r) => new(length, radius, degrees, r, bank);
        }

        static Seg S(float l, float r = 0f) => Seg.S(l, r);
        static Seg A(float radius, float deg, float r = 0f, float bank = 0f) => Seg.A(radius, deg, r, bank);

        // counter-clockwise, ~1.1 km, 15 m wide, round the paddock and drift park
        // starts at (0, 0, -36) heading east (+X); the left side is the infield (+Z)
        // turns sum to -360 degrees
        static readonly Seg[] LobbyLayout =
        {
            S(95f),
            A(42f, -90f),
            S(46f, 1.5f),
            A(40f, -90f, 1.5f),
            S(34f),
            A(30f, 50f, 0.5f),
            S(18f),
            A(28f, -100f, 0.5f),
            S(18f),
            A(30f, 50f, -1.0f),
            S(34f),
            A(40f, -90f, -1.5f),
            S(46f, -1.5f),
            A(42f, -90f),
            S(95f),
        };

        [MenuItem("Car Party/Track Generator/Build Lobby Track Scene")]
        public static void BuildLobbyMenu()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildLobby(resetLayout: false);
        }

        [MenuItem("Car Party/Track Generator/Reset Lobby Track Layout")]
        public static void ResetLobbyMenu()
        {
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Reset Lobby Track",
                    "Reset Lobby_Motorpark.asset and rebuild Map_Lobby.unity from the Track Generator layout?", "Reset", "Cancel"))
                return;
            BuildLobby(resetLayout: true);
        }

        public static string BuildLobby(bool resetLayout = true)
        {
            EnsureFolder(TracksFolder);

            var definition = AssetDatabase.LoadAssetAtPath<TrackDefinition>(DefinitionPath);
            bool fresh = !definition;
            if (fresh)
            {
                definition = ScriptableObject.CreateInstance<TrackDefinition>();
                AssetDatabase.CreateAsset(definition, DefinitionPath);
            }

            if (fresh || resetLayout) ApplyLobbyDefinition(definition);
            ApplyCircuitKit(definition);

            // the scene that is there keeps what was put in it (ball, loose props): only its generator is brought up to date
            if (!resetLayout && AssetDatabase.LoadAssetAtPath<SceneAsset>(LobbyScenePath)) return Refresh(definition);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // NewScene(Single) unloads unreferenced assets, so load the definition again
            definition = AssetDatabase.LoadAssetAtPath<TrackDefinition>(DefinitionPath);
            var lobbyGo = new GameObject("Lobby");
            SceneManager.MoveGameObjectToScene(lobbyGo, scene);
            lobbyGo.transform.position = LobbyOrigin;

            var generator = lobbyGo.AddComponent<TrackGenerator>();
            generator.Definition = definition;
            generator.BuildOnLoad = true;

            lobbyGo.AddComponent<TrackDriveSurfaces>();

            var lobbySetup = lobbyGo.AddComponent<TrackLobbySetup>();
            AssignLobbySetupReferences(lobbySetup);

            var asphalt = AssetDatabase.LoadAssetAtPath<Material>(AsphaltPath);
            if (asphalt) generator.SetBandMaterial(BandType.Asphalt, asphalt);
            TrackGenMenu.FillMissingMaterials(generator);
            RaceLook.Apply(generator, LobbyLook);

            // ball sits on the lobby root, outside Generated, so rebuilds keep it
            CreateLobbyBall(lobbyGo.transform, new Vector3(-4f, 1.5f, -16f));

            // marker so PrototypeBuilder.LobbyLocked() leaves this lobby alone
            new GameObject("LOBBY_TRACKGEN").transform.SetParent(lobbyGo.transform, false);

            var result = generator.Generate();

            // exact lap length makes the pit opening span -80..+80
            if (fresh || resetLayout)
            {
                UpdatePitBarrierGap(definition, result.length);
                result = generator.Generate();
            }

            EditorSceneManager.SaveScene(scene, LobbyScenePath);
            EnsureInBuildSettings(LobbyScenePath);
            return Report(definition, result);
        }

        /// <summary>The lobby's own scene opened beside the others, its generator given today's look and settings, built once to check it, saved.</summary>
        static string Refresh(TrackDefinition definition)
        {
            var scene = SceneManager.GetSceneByPath(LobbyScenePath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Additive);
            try
            {
                var generator = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<TrackGenerator>(true)).FirstOrDefault(g => g);
                if (!generator) throw new System.InvalidOperationException($"{LobbyScenePath} has no Track Generator: reset the lobby layout to make it again.");
                generator.Definition = definition;
                var setup = generator.GetComponent<TrackLobbySetup>();
                if (setup) AssignLobbySetupReferences(setup);
                TrackGenMenu.FillMissingMaterials(generator);
                RaceLook.Apply(generator, LobbyLook);
                EditorUtility.SetDirty(generator);
                var result = generator.Generate();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                EnsureInBuildSettings(LobbyScenePath);
                return Report(definition, result);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>The race tracks' curved stands and fences; no generated pit lane, the lobby has its own paddock there.</summary>
        static void ApplyCircuitKit(TrackDefinition definition)
        {
            GulfNightKit.ApplyCircuit(definition);
            definition.pit.enabled = false;
            definition.circuit = LobbyKit(definition.circuit);
            // room for the town beyond the woods
            definition.terrain.margin = 300f;
            definition.terrain.resolution = HeightmapResolution._513; // it loads with the game: kept quick
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The race tracks' circuit kit with a town scattered round it: villas at the wood's edge, flats behind, a few towers far off.</summary>
        static TrackBiome LobbyKit(TrackBiome from)
        {
            var kit = AssetDatabase.LoadAssetAtPath<TrackBiome>(LobbyKitPath);
            bool fresh = !kit;
            if (fresh) kit = ScriptableObject.CreateInstance<TrackBiome>();
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(from), kit);
            kit.name = "Biome_LobbyKit";
            GameObject Building(string name) => LoadPrefab($"Assets/_Game/TrackGen/Biomes/GulfNight/Models/{name}.fbx");
            var city = kit.venue.city;
            city.enabled = true;
            city.low = new[] { Building("GV_Villa"), Building("GV_Villa"), Building("GV_Villa"), Building("GV_Shops") };
            city.mid = new[] { Building("GV_Block0"), Building("GV_Block1"), Building("GV_Hotel"), Building("GV_Block0") };
            city.high = new[] { Building("GV_Block0"), Building("GV_Block1"), Building("GV_Tower2"), Building("GV_Hotel"), Building("GV_Tower0") };
            city.clearance = 140f;
            city.lot = 44f;
            city.density = 0.42f;
            // in loose knots, open country between them
            city.patchiness = 0.47f;
            city.patchScale = 130f;
            city.midFrom = 225f;
            city.highFrom = 275f;
            city.max = 110;
            if (fresh) AssetDatabase.CreateAsset(kit, LobbyKitPath);
            EditorUtility.SetDirty(kit);
            return kit;
        }

        static string Report(TrackDefinition definition, TrackBuildResult result)
        {
            var errors = result.issues.Where(i => i.severity == TrackIssueSeverity.Error).Select(i => i.message).ToList();
            var warnings = result.issues.Where(i => i.severity == TrackIssueSeverity.Warning).Select(i => i.message).ToList();
            string report = $"[TrackGen] {LobbyScenePath}: {result.length:0} m, {definition.controlPoints.Count} control points, " +
                            $"pit opening 160 m, drift pad 64x64 m; {errors.Count} errors, {warnings.Count} warnings." +
                            string.Concat(errors.Select(e => "\n  ERROR " + e)) +
                            string.Concat(warnings.Select(w => "\n  warn " + w));
            if (errors.Count > 0) Debug.LogWarning(report);
            else Debug.Log(report);
            return report;
        }

        static void ApplyLobbyDefinition(TrackDefinition definition)
        {
            var closed = Close(LobbyLayout);
            var sketch = new TrackSketch(new Vector3(0f, 0f, -36f), heading: 90f, halfWidth: 7.5f);
            foreach (var s in closed)
            {
                if (s.IsStraight) sketch.Straight(s.length, s.rise);
                else sketch.Arc(s.radius, s.degrees, s.rise, s.bank);
            }

            Undo.RecordObject(definition, "Configure Lobby Track");
            definition.closed = true;
            definition.controlPoints = sketch.Build(closed: true);

            definition.bands ??= new TrackBandSettings();
            definition.bands.grassWidth = 2.5f;
            definition.bands.runoffMin = 6f;
            definition.bands.runoffMax = 18f;

            definition.barriers ??= new TrackBarrierSettings();
            definition.barriers.enabled = true;
            definition.barriers.concreteAroundStart = 95f;
            definition.barriers.gaps = new List<BarrierGap>
            {
                // placeholder wrap gap, refined after the first Generate()
                new() { right = false, startDistance = 950f, endDistance = 80f },
            };

            definition.terrain ??= new TrackTerrainSettings();
            definition.terrain.enabled = true;
            definition.terrain.margin = 240f;
            definition.terrain.seed = 42;
            definition.terrain.amplitude = 14f;
            definition.terrain.scale = 480f;
            definition.terrain.heightOffset = 4f;
            definition.terrain.rockSlope = 38f;
            definition.terrain.erosion = 0.45f;
            definition.terrain.flatZones = new List<TerrainFlatZone>
            {
                // paddock, pit lane and drift park: x -88..91, z -28.5..59
                new()
                {
                    center = new Vector2(1.5f, 15.25f),
                    size = new Vector2(179f, 87.5f),
                    height = 0f,
                    blend = 10f,
                    sink = 0.08f,
                },
            };

            definition.trackside ??= new TracksideSettings();
            definition.trackside.enabled = true;
            definition.trackside.startGrandstandLength = 60f;
            definition.trackside.cornerGrandstandLength = 36f;

            definition.debris ??= new TrackDebrisSettings();
            definition.debris.enabled = true;
            definition.debris.intensity = 0.45f;

            var biome = AssetDatabase.LoadAssetAtPath<TrackBiome>(MeadowBiomePath)
                        ?? AssetDatabase.LoadAssetAtPath<TrackBiome>(PineBiomePath)
                        ?? TrackGenMenu.DefaultBiome();
            definition.biome = biome;

            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
        }

        static void UpdatePitBarrierGap(TrackDefinition definition, float lapLength)
        {
            if (lapLength <= 200f) return;
            definition.barriers.gaps = new List<BarrierGap>
            {
                // infield side open 88 m either side of the start: a 176 m pit frontage
                new() { right = false, startDistance = lapLength - 88f, endDistance = 88f },
            };
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
        }

        static void AssignLobbySetupReferences(TrackLobbySetup setup)
        {
            var so = new SerializedObject(setup);

            SetObj(so, "concreteMaterial", LoadMat(LobbyArt + "LobbyGround_Concrete.mat") ?? LoadMat(MaterialsFolder + "/M_TrackGen_Concrete.mat"));
            SetObj(so, "driftAsphaltMaterial", LoadMat(LobbyArt + "LobbyGround_AsphaltWorn.mat") ?? LoadMat(AsphaltPath));
            SetObj(so, "pavingMaterial", LoadMat(LobbyArt + "LobbyGround_Paving.mat") ?? LoadMat(LobbyArt + "LobbyGround_Concrete.mat"));
            SetObj(so, "pitFloorMaterial", Floor("M_Lobby_PitFloor", new Color(0.46f, 0.48f, 0.5f), new Color(0.53f, 0.54f, 0.55f), 0.72f, 6f, 0.6f, m => m.SetVector("_Lane", new Vector4(6f, 166f, 11.5f, 4.6f))));
            SetObj(so, "driftFloorMaterial", Floor("M_Lobby_DriftFloor", new Color(0.25f, 0.265f, 0.295f), new Color(0.31f, 0.325f, 0.355f), 0.62f, 0f, 1f, m =>
            {
                // the two rings, from the yard's corner (TrackLobbySetup.RingSouth, RingNorth)
                m.SetVector("_RingA", new Vector4(32f, 18f, 9.6f, 2.7f));
                m.SetVector("_RingB", new Vector4(32f, 46f, 9.6f, 2.7f));
            }));
            SetObj(so, "plazaFloorMaterial", Floor("M_Lobby_PlazaFloor", new Color(0.62f, 0.61f, 0.58f), new Color(0.68f, 0.67f, 0.64f), 0.5f, 2f, 0f, null));
            SetObj(so, "showroomTileMaterial", LoadMat(LobbyArt + "LobbyGround_ShowroomTile.mat") ?? LoadMat(LobbyArt + "LobbyGround_Concrete.mat"));
            SetObj(so, "glassMaterial", LoadMat(LobbyArt + "LobbyGlass.mat"));
            SetObj(so, "glowMaterial", LoadMat(LobbyArt + "LobbyGarage_Glow.mat"));

            SetObj(so, "paintWhiteMaterial", PaintMat("M_LobbyPaint_White", new Color(0.95f, 0.95f, 0.93f)));
            SetObj(so, "paintYellowMaterial", PaintMat("M_LobbyPaint_Yellow", new Color(0.96f, 0.78f, 0.14f)));
            SetObj(so, "paintRedMaterial", PaintMat("M_LobbyPaint_Red", new Color(0.84f, 0.16f, 0.16f)));
            SetObj(so, "paintGreenMaterial", PaintMat("M_LobbyPaint_Green", new Color(0.24f, 0.88f, 0.36f)));
            SetObj(so, "paintDarkMaterial", PaintMat("M_LobbyPaint_Dark", new Color(0.16f, 0.17f, 0.19f)));

            SetObjArray(so, "workshopStructures", new[]
            {
                LoadPrefab(WorkshopPrefabs + "Structure_01.prefab"),
                LoadPrefab(WorkshopPrefabs + "Structure_02.prefab"),
                LoadPrefab(WorkshopPrefabs + "Structure_03.prefab"),
                LoadPrefab(WorkshopPrefabs + "Structure_04.prefab"),
            });
            SetObjArray(so, "workshopRoofOccluders", new[]
            {
                LoadPrefab(WorkshopPrefabs + "RoofOccluder_01.prefab"),
                LoadPrefab(WorkshopPrefabs + "RoofOccluder_02.prefab"),
                LoadPrefab(WorkshopPrefabs + "RoofOccluder_03.prefab"),
                LoadPrefab(WorkshopPrefabs + "RoofOccluder_04.prefab"),
            });
            SetObj(so, "workshopConduit", LoadPrefab(WorkshopPrefabs + "Conduit.prefab"));
            SetObj(so, "workshopBoundaryFront", LoadPrefab(WorkshopPrefabs + "BoundaryFront.prefab"));
            SetObj(so, "workshopBoundaryRear", LoadPrefab(WorkshopPrefabs + "BoundaryRear.prefab"));
            SetObj(so, "workshopOfficeEnd", LoadPrefab(WorkshopPrefabs + "Office_End.prefab"));
            SetObj(so, "workshopStorageEnd", LoadPrefab(WorkshopPrefabs + "Storage_End.prefab"));
            SetObj(so, "pitGarage", LoadPrefab("Assets/_Game/TrackGen/Biomes/GulfNight/Models/GV_PitGarageLobby.fbx"));
            SetObj(so, "pitGarageEnd", LoadPrefab("Assets/_Game/TrackGen/Biomes/GulfNight/Models/GV_PitEnd.fbx"));

            SetObj(so, "conePrefab", Prop("TrafficCone"));
            SetObj(so, "tireBarrierPrefab", Prop("TireBarrier"));
            SetObj(so, "floodlightPrefab", Prop("Floodlight"));
            SetObj(so, "serviceTentPrefab", Prop("ServiceTent"));
            SetObj(so, "flagBannerPrefab", Prop("FlagBanner"));
            SetObj(so, "toolChestPrefab", Prop("ToolChest"));
            SetObj(so, "tireRackPrefab", Prop("TireRack"));
            SetObj(so, "sponsorBarrierPrefab", Prop("SponsorBarrier"));
            SetObj(so, "grandstandPrefab", Prop("Grandstand"));
            SetObj(so, "containerPrefab", Prop("Container"));
            SetObj(so, "eventDisplayPrefab", Prop("EventDisplay"));
            SetObj(so, "crowdFencePrefab", Prop("CrowdFence"));
            SetObj(so, "generatorPrefab", Prop("Generator"));
            SetObj(so, "floorJackPrefab", Prop("FloorJack"));
            SetObj(so, "spareWheelPrefab", Prop("SpareWheel"));
            SetObj(so, "oilDrumPrefab", Prop("OilDrum"));
            SetObj(so, "cargoCratePrefab", Prop("CargoCrate"));
            SetObj(so, "flightCasePrefab", Prop("FlightCase"));
            SetObj(so, "palletPrefab", Prop("Pallet"));
            SetObj(so, "spectatorStandingPrefab", Prop("SpectatorStanding"));
            SetObj(so, "spectatorCheeringPrefab", Prop("SpectatorCheering"));

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(setup);
        }

        static void CreateLobbyBall(Transform parent, Vector3 localPos)
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "LobbyBall";
            ball.transform.SetParent(parent, false);
            ball.transform.localPosition = localPos;
            ball.transform.localScale = Vector3.one * 3f;

            var mat = LoadMat("Assets/_Game/Materials/BeachBall.mat") ?? LoadMat("Assets/_Game/Materials/Ball.mat");
            if (mat) ball.GetComponent<Renderer>().sharedMaterial = mat;

            // the beach balls' bounce (PrototypeBuilder.BeachBall): a light, springy ball, not a 40 kg dead weight
            ball.GetComponent<SphereCollider>().sharedMaterial =
                AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/_Game/Materials/BeachBall.physicMaterial");
            var rb = ball.AddComponent<Rigidbody>();
            rb.mass = 9f;
            rb.linearDamping = 0.45f;
            rb.angularDamping = 0.35f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        static Seg[] Close(Seg[] layout)
        {
            float turn = layout.Where(s => !s.IsStraight).Sum(s => s.degrees);
            if (Mathf.Abs(Mathf.Abs(turn) - 360f) > 0.01f)
                throw new System.InvalidOperationException($"The layout turns {turn}°, not ±360°.");

            var headings = new float[layout.Length];
            Vector2 end = Vector2.zero;
            float h = 0f;
            for (int k = 0; k < layout.Length; k++)
            {
                headings[k] = h;
                var s = layout[k];
                if (s.IsStraight) end += Dir(h) * s.length;
                else
                {
                    end += Dir(h + s.degrees * 0.5f) * (2f * s.radius * Mathf.Sin(Mathf.Abs(s.degrees) * 0.5f * Mathf.Deg2Rad));
                    h += s.degrees;
                }
            }

            float minStraight = Mathf.Min(15f, layout.Where(s => s.IsStraight).Min(s => s.length));
            var straights = Enumerable.Range(1, layout.Length - 2).Where(k => layout[k].IsStraight).ToArray();
            int bi = -1, bj = -1;
            float best = float.MaxValue, bli = 0f, blj = 0f;
            foreach (int i in straights)
            foreach (int j in straights)
            {
                if (i == j) continue;
                Vector2 fi = Dir(headings[i]), fj = Dir(headings[j]);
                float det = fi.x * fj.y - fj.x * fi.y;
                if (Mathf.Abs(det) < 1e-4f) continue;
                float li = (-end.x * fj.y + end.y * fj.x) / det;
                float lj = (-end.y * fi.x + end.x * fi.y) / det;
                if (layout[i].length + li < minStraight || layout[j].length + lj < minStraight) continue;
                float cost = Mathf.Abs(li) + Mathf.Abs(lj);
                if (cost < best) (best, bi, bj, bli, blj) = (cost, i, j, li, lj);
            }
            if (bi < 0) throw new System.InvalidOperationException("No two straights close this layout.");

            var closed = (Seg[])layout.Clone();
            closed[bi] = closed[bi].WithLength(closed[bi].length + bli);
            closed[bj] = closed[bj].WithLength(closed[bj].length + blj);

            float rise = closed.Sum(s => s.rise);
            if (Mathf.Abs(rise) > 1e-4f)
            {
                var pool = Enumerable.Range(1, closed.Length - 2).Where(k => closed[k].IsStraight).ToList();
                float total = pool.Sum(k => closed[k].length);
                foreach (int k in pool) closed[k] = closed[k].WithRise(closed[k].rise - rise * closed[k].length / total);
            }
            return closed;
        }

        static Vector2 Dir(float heading) => new(Mathf.Sin(heading * Mathf.Deg2Rad), Mathf.Cos(heading * Mathf.Deg2Rad));

        static Material PaintMat(string name, Color color)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat) return mat;
            EnsureFolder(MaterialsFolder);
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.SetColor("_Color", color);
            mat.SetFloat("_Smoothness", 0.2f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>A yard's ground; made once, then the inspector's to change.</summary>
        static Material Floor(string name, Color colour, Color alt, float sheen, float slab, float rubber, System.Action<Material> more)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var mat = LoadMat(path);
            if (mat) return mat;
            var shader = Shader.Find("CarParty/Lobby Ground");
            if (!shader) throw new System.InvalidOperationException("CarParty/Lobby Ground is missing.");
            mat = new Material(shader) { name = name };
            mat.SetColor("_Color", colour);
            mat.SetColor("_ColorAlt", alt);
            mat.SetFloat("_Smoothness", sheen);
            mat.SetFloat("_Slab", slab);
            mat.SetFloat("_Rubber", rubber);
            more?.Invoke(mat);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>One of the drift props in one piece: thirty parts each, they were most of what the lobby drew.</summary>
        static GameObject Prop(string name)
        {
            var prefab = LoadPrefab(DriftProps + name + ".prefab");
            if (!prefab) return null;
            EnsureFolder(LobbyProps);
            return DriftTracks.OnePiece(prefab, LobbyProps, LobbyProps + "/LobbyProps.asset");
        }

        static Material LoadMat(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);
        static GameObject LoadPrefab(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

        static void SetObj(SerializedObject so, string prop, Object value)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.objectReferenceValue = value;
        }

        static void SetObjArray(SerializedObject so, string prop, Object[] values)
        {
            var p = so.FindProperty(prop);
            if (p == null) return;
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        static void EnsureInBuildSettings(string scenePath)
        {
            var builds = EditorBuildSettings.scenes.ToList();
            if (!builds.Any(b => b.path == scenePath))
            {
                builds.Add(new EditorBuildSettingsScene(scenePath, true));
                EditorBuildSettings.scenes = builds.ToArray();
            }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}

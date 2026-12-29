using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    public class TrackBuildResult
    {
        public TrackSpline spline;
        public TrackSample[] samples;
        public TrackAnalysis analysis;
        public CrossSection[] sections;
        public List<BarrierRun> barrierRuns = new();
        public RaceLayout race;
        public List<(GameObject piece, BarrierType type)> barriers = new();
        public Terrain terrain;
        public List<GameObject> bridges = new();
        public bool terrainBuilt;
        public List<TracksideProp> trackside = new();
        public int scatterCount;
        public List<DecalStrip> marks = new();
        public List<(GameObject thing, LooseKind kind)> loose = new();
        public PitPlan pit;
        public List<MastPlacement> masts = new();
        public List<CurvedStand> stands = new();
        public List<VenueThing> city = new();
        public int venueLights;

        public List<(string stage, double ms)> stageTimes = new();

        public List<RenderCost> costs = new();
        public int treeInstances;
        public float length;
        public List<TrackIssue> issues = new();
        public int chunkCount, vertexCount, triangleCount;
        public double milliseconds;

        public bool HasErrors => issues.Exists(i => i.severity == TrackIssueSeverity.Error);
    }

    public struct RenderCost
    {
        public string part;
        public int renderers, materialSlots, shadowCasters, triangles, vertices, colliders, lodGroups;
    }

    /// <summary>Builds a track from a <see cref="TrackDefinition"/> into the "Generated" child, replaced on every build.</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-500)]
    public class TrackGenerator : MonoBehaviour
    {
        public const string GeneratedRootName = "Generated";
        public const string RoadRootName = "Road";
        const string BarrierRootName = "Barriers";
        const string TerrainName = "Terrain";
        const string BridgeRootName = "Bridges";
        const string TracksideRootName = "Trackside";
        const string DebrisRootName = "Debris";
        public const string VenueRootName = "Venue";
        public const string PitLaneName = "PitLane";

        [SerializeField] TrackDefinition definition;
        [Tooltip("Asphalt.")]
        [SerializeField] Material roadMaterial;
        [SerializeField] Material edgeLineMaterial, kerbMaterial, grassMaterial, gravelMaterial, runoffMaterial;
        [SerializeField] Material tyreWallMaterial, armcoMaterial, concreteMaterial;
        [SerializeField] Material seatMaterial, boardMaterial, stripeMaterial, marshalMaterial;
        [Tooltip("The marks' atlas material: must blend by vertex alpha (URP Particles/Unlit, transparent).")]
        [SerializeField] Material decalMaterial;
        [SerializeField] Material coneMaterial;
        [Tooltip("URP Terrain/Lit material assigned to the generated Terrain so it renders in player builds (URP defaultTerrainMaterial is editor-only).")]
        [SerializeField] Material terrainMaterial;
        [Tooltip("The land's grass: mown, tall and flowering tufts (GrassKit). Empty: the biome's billboard blades.")]
        [SerializeField] GameObject[] grassTufts = System.Array.Empty<GameObject>();
        [Tooltip("What stands beside the road (TracksideKit).")]
        [SerializeField] TrackDressing dressing;

        public TrackDressing Dressing
        {
            get => dressing;
            set => dressing = value;
        }

        public GameObject[] GrassTufts
        {
            get => grassTufts;
            set => grassTufts = value;
        }

        [SerializeField] TrackValidationLimits validation = new();
        [Tooltip("Build the track when its scene loads (play mode and builds) and never save what is built: the scene keeps " +
                 "only this component and its definition. In the editor it is built as a preview when the scene opens.")]
        [SerializeField] bool buildOnLoad;

        public TrackDefinition Definition
        {
            get => definition;
            set => definition = value;
        }

        public Material RoadMaterial
        {
            get => roadMaterial;
            set => roadMaterial = value;
        }

        public Material TerrainMaterial
        {
            get => terrainMaterial;
            set => terrainMaterial = value;
        }

        public TrackValidationLimits Validation => validation;

        public bool BuildOnLoad
        {
            get => buildOnLoad;
            set => buildOnLoad = value;
        }

        readonly List<Object> owned = new();

        void Awake()
        {
            if (!buildOnLoad || !Application.isPlaying) return;
            Generate();
            // static batching at runtime, except the loose cones and tyres
            var root = transform.Find(GeneratedRootName);
            if (!root) return;
            foreach (var part in new[] { RoadRootName, BarrierRootName, BridgeRootName, TracksideRootName, VenueRootName })
            {
                var child = root.Find(part);
                if (child) Batch(child.gameObject);
            }
            var marks = root.Find(DebrisRootName + "/Marks");
            if (marks) StaticBatchingUtility.Combine(marks.gameObject);
        }

        // the batch holds a copy of every corner: the stands', tyre walls' and town's own meshes (the heavy ones, read by nothing else)
        // would stay in memory beside it for the whole race
        void Batch(GameObject part)
        {
            var heavy = new List<(MeshFilter filter, Mesh own)>();
            foreach (var filter in part.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh && (filter.sharedMesh.name.StartsWith("Grandstand_") || filter.sharedMesh.name.StartsWith("TyreWall_")
                    || filter.sharedMesh.name.StartsWith(TownBlocks.NamePrefix)))
                    heavy.Add((filter, filter.sharedMesh));
            StaticBatchingUtility.Combine(part);
            foreach (var (filter, own) in heavy)
                if (filter.sharedMesh != own && owned.Remove(own)) DestroyGenerated(own);
        }

#if UNITY_EDITOR
        void OnEnable()
        {
            if (!buildOnLoad || Application.isPlaying) return;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this && isActiveAndEnabled && !Application.isPlaying && !UnityEditor.BuildPipeline.isBuildingPlayer
                    && definition && !transform.Find(GeneratedRootName))
                    Generate();
            };
        }
#endif

        void OnDestroy()
        {
            if (!buildOnLoad) return;
            var root = transform.Find(GeneratedRootName);
            if (root)
            {
                // static batching swapped in combined meshes
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh && filter.sharedMesh.name.StartsWith("Combined Mesh") && !owned.Contains(filter.sharedMesh))
                        owned.Add(filter.sharedMesh);
            }
            foreach (var o in owned)
                if (o) DestroyGenerated(o);
            owned.Clear();
        }

        void Own(Transform root)
        {
            owned.Clear();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh && !owned.Contains(filter.sharedMesh) && !TrackPlacedModel.Owns(filter)) owned.Add(filter.sharedMesh);
            foreach (var meshCollider in root.GetComponentsInChildren<MeshCollider>(true))
                if (meshCollider.sharedMesh && !owned.Contains(meshCollider.sharedMesh) && !TrackPlacedModel.Owns(meshCollider))
                    owned.Add(meshCollider.sharedMesh);
            foreach (var terrain in root.GetComponentsInChildren<Terrain>(true))
            {
                if (terrain.terrainData && !owned.Contains(terrain.terrainData)) owned.Add(terrain.terrainData);
                if (terrain.materialTemplate && terrain.materialTemplate != terrainMaterial && !owned.Contains(terrain.materialTemplate))
                    owned.Add(terrain.materialTemplate);
            }
#if UNITY_EDITOR
            owned.RemoveAll(o => UnityEditor.EditorUtility.IsPersistent(o));
#endif
        }

        void KeepOutOfScene(Transform root)
        {
            // a build step (the quay) has replaced its meshes from the last build by now
            owned.RemoveAll(o => !o);
            if (Application.isPlaying) return;
            const HideFlags notSaved = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags |= notSaved;
            foreach (var o in owned) o.hideFlags |= notSaved;
        }

        // submesh (BandType) order; a missing one falls back to asphalt
        // a venue's band look wins over the generator's own
        public Material[] BandMaterials
        {
            get
            {
                var look = Venue?.bands;
                return new[]
                {
                    Road,
                    Pick(look?.edgeLine, edgeLineMaterial),
                    Pick(look?.kerb, kerbMaterial),
                    Pick(look?.grass, grassMaterial),
                    Pick(look?.gravel, gravelMaterial),
                    Pick(look?.runoff, runoffMaterial),
                };
            }
        }

        Material Pick(Material venue, Material own) => venue ? venue : own ? own : Road;

        /// <summary>The venue's own asphalt if it has one, else the generator's.</summary>
        Material Road => Venue?.bands?.asphalt ? Venue.bands.asphalt : roadMaterial;

        /// <summary>The biome's venue if it has one switched on, else the circuit kit's.</summary>
        public TrackVenue Venue => VenueOf(definition);

        static TrackVenue VenueOf(TrackDefinition definition)
        {
            if (!definition) return null;
            var own = definition.biome ? definition.biome.Venue : null;
            if (own != null) return own;
            return definition.circuit ? definition.circuit.Venue : null;
        }

        public void SetBandMaterial(BandType band, Material material)
        {
            switch (band)
            {
                case BandType.Asphalt: roadMaterial = material; break;
                case BandType.EdgeLine: edgeLineMaterial = material; break;
                case BandType.Kerb: kerbMaterial = material; break;
                case BandType.Grass: grassMaterial = material; break;
                case BandType.Gravel: gravelMaterial = material; break;
                case BandType.Runoff: runoffMaterial = material; break;
            }
        }

        public Material GetBandMaterial(BandType band) => band == BandType.None ? null : BandMaterials[(int)band];

        public Material GetBarrierMaterial(BarrierType type) => type switch
        {
            BarrierType.TyreWall => tyreWallMaterial,
            BarrierType.Armco => armcoMaterial,
            _ => Venue?.bands.concreteWall ? Venue.bands.concreteWall : concreteMaterial,
        };

        public Material GetPropMaterial(string slot) => slot switch
        {
            "Seat" => seatMaterial,
            "Board" => boardMaterial,
            "Stripe" => stripeMaterial,
            "Marshal" => marshalMaterial,
            "Decal" => decalMaterial,
            "Cone" => coneMaterial,
            _ => null,
        };

        public void SetPropMaterial(string slot, Material material)
        {
            switch (slot)
            {
                case "Seat": seatMaterial = material; break;
                case "Board": boardMaterial = material; break;
                case "Stripe": stripeMaterial = material; break;
                case "Marshal": marshalMaterial = material; break;
                case "Decal": decalMaterial = material; break;
                case "Cone": coneMaterial = material; break;
            }
        }

        public void SetBarrierMaterial(BarrierType type, Material material)
        {
            switch (type)
            {
                case BarrierType.TyreWall: tyreWallMaterial = material; break;
                case BarrierType.Armco: armcoMaterial = material; break;
                default: concreteMaterial = material; break;
            }
        }

        public bool HasOwnBandMaterial(BandType band) => band switch
        {
            BandType.Asphalt => roadMaterial,
            BandType.EdgeLine => edgeLineMaterial,
            BandType.Kerb => kerbMaterial,
            BandType.Grass => grassMaterial,
            BandType.Gravel => gravelMaterial,
            BandType.Runoff => runoffMaterial,
            _ => false,
        };

        public TrackBuildResult LastResult { get; private set; }

        /// <summary>No meshes. Without <paramref name="driving"/> it is cheap enough to run on every handle drag.</summary>
        public TrackBuildResult Analyse(bool driving = true) => LastResult = Analyse(definition, validation, driving);

        /// <summary>The land round a track, worked out off the main thread while its scene is read; the scene's own shaper has its say in <see cref="BuildTerrain"/>.</summary>
        public static System.Threading.Tasks.Task WorkAhead(TrackDefinition definition) => MapAhead.Start(definition, () =>
        {
            var result = Analyse(definition, new TrackValidationLimits(), true);
            if (result.sections == null || definition.terrain == null || !definition.terrain.enabled) return null;
            var settings = LandSettings(definition, result.pit);
            settings.shaper = null;
            return new TrackTerrainBuilder(new TrackLine(result.samples, definition.closed, result.length), result.sections, settings);
        });

        // the pit's ground is levelled with the straight
        static TrackTerrainSettings LandSettings(TrackDefinition definition, PitPlan pit) =>
            definition.terrain.WithFlatZones(pit != null ? pit.zones : System.Array.Empty<TerrainFlatZone>());

        static TrackBuildResult Analyse(TrackDefinition definition, TrackValidationLimits validation, bool driving)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var result = new TrackBuildResult();
            if (!definition || !definition.HasEnoughPoints)
            {
                result.issues.Add(new TrackIssue(TrackIssueSeverity.Error, 0, 0,
                    definition ? $"Needs at least {definition.MinimumPoints} control points." : "No track definition."));
                return result;
            }

            result.spline = new TrackSpline(definition.controlPoints, definition.closed, definition.sampling.alpha);
            var table = new ArcLengthTable(result.spline);
            result.length = table.TotalLength;
            result.samples = TrackSampler.Sample(result.spline, table, definition.sampling);
            result.issues = TrackValidator.Validate(result.samples, validation);
            definition.analysis ??= new TrackAnalysisSettings();
            definition.bands ??= new TrackBandSettings();
            if (driving)
            {
                result.analysis = TrackAnalyzer.Analyse(result.samples, definition.closed, result.length, definition.analysis,
                    result.issues);
                var line = new TrackLine(result.samples, definition.closed, result.length);
                result.sections = BandAssigner.Assign(line, result.analysis, definition.bands);
                definition.barriers ??= new TrackBarrierSettings();
                definition.race ??= new RaceLayoutSettings();
                // the pit lane opens the wall at its entry and exit
                definition.pit ??= new TrackPitSettings();
                var venuePit = VenueOf(definition)?.pit;
                bool buildings = venuePit != null && venuePit.garage;
                result.pit = VenuePlanner.PlanPit(line, result.sections, definition.pit, buildings ? PitRowLength(venuePit) : 30f, result.issues);
                VenuePlanner.ClearKerbs(result.pit, result.sections);
                VenuePlanner.Level(line, result.sections, result.pit, buildings ? venuePit.garageDepth : 0f);
                var barriers = result.pit != null ? definition.barriers.WithGaps(result.pit.Gaps) : definition.barriers;
                if (barriers.enabled) result.barrierRuns = BarrierPlanner.Plan(line, result.sections, barriers, result.analysis);
                result.race = RaceLayoutPlanner.Plan(line, result.analysis, result.sections, definition.race, result.issues);
            }
            result.milliseconds = watch.Elapsed.TotalMilliseconds;
            return result;
        }

        /// <summary>Without <paramref name="withTerrain"/> the land and bridges are left as they were (the slowest part).</summary>
        public TrackBuildResult Generate(bool withTerrain = true)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var stage = System.Diagnostics.Stopwatch.StartNew();
            var result = Analyse();
            void Lap(string name)
            {
                result.stageTimes.Add((name, stage.Elapsed.TotalMilliseconds));
                stage.Restart();
            }
            Lap("Spline, analysis, bands, race layout");
            var root = GeneratedRoot();
            var roadRoot = ClearChild(root, RoadRootName);
            if (result.samples == null) return result;

            definition.terrain ??= new TrackTerrainSettings();
            var heights = new RoadMeshBuilder.BandHeights
            {
                kerb = definition.bands.kerbCrown,
                gravel = definition.bands.gravelDepth,
                skipGrass = definition.terrain.enabled && definition.terrain.terrainVerges,
            };
            var chunks = RoadMeshBuilder.Build(result.samples, result.sections, heights, definition.closed, result.length,
                definition.road);
            var materials = BandMaterials;
            var chunkObjects = new List<GameObject>(chunks.Count);
            foreach (var chunk in chunks)
            {
                var go = new GameObject(chunk.mesh.name);
                go.transform.SetParent(roadRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = chunk.mesh;
                var meshRenderer = go.AddComponent<MeshRenderer>();
                meshRenderer.sharedMaterials = chunk.bands != null
                    ? System.Array.ConvertAll(chunk.bands, b => materials[(int)b])
                    : new[] { Road };
                // flat ground would only shadow itself
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                MarkStatic(go);
                if (definition.road.generateColliders) go.AddComponent<MeshCollider>().sharedMesh = chunk.mesh;
                result.vertexCount += chunk.mesh.vertexCount;
                for (int i = 0; i < chunk.mesh.subMeshCount; i++) result.triangleCount += (int)chunk.mesh.GetIndexCount(i) / 3;
                chunkObjects.Add(go);
            }
            result.chunkCount = chunks.Count;
            if (result.pit != null) BuildPitLane(roadRoot, result);
            Lap("Road mesh");

            BuildBarriers(root, result);
            if (result.pit != null) BuildPitWallCap(roadRoot, result);
            Lap("Barriers");
            BuildDebris(root, result);
            Lap("Marks and loose things");
            definition.terrain ??= new TrackTerrainSettings();
            if (withTerrain)
            {
                BuildTerrain(root, result);
                Lap("Land, trees, grass, trackside, bridges");
            }
            else
            {
                var existing = root.Find(TerrainName);
                result.terrain = existing ? existing.GetComponent<Terrain>() : null;
            }

            var map = root.GetComponent<TrackSurfaceMap>();
            if (!map) map = root.gameObject.AddComponent<TrackSurfaceMap>();
            map.Bake(result.samples, result.sections);

            // owns only the generator's meshes, not the build steps'
            if (buildOnLoad) Own(root);
            foreach (var step in GetComponents<ITrackBuildStep>())
                using (BuildClock.Step(step.GetType().Name)) step.OnTrackBuilt(this, result, chunkObjects);
            Lap("Surface map and build steps");
            using (BuildClock.Step("Measure")) Measure(root, result);
            if (buildOnLoad) KeepOutOfScene(root);
            result.milliseconds = watch.Elapsed.TotalMilliseconds;
            return result;
        }

        static void Measure(Transform root, TrackBuildResult result)
        {
            result.costs.Clear();
            foreach (Transform part in root)
            {
                var cost = new RenderCost { part = part.name };
                foreach (var meshRenderer in part.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var filter = meshRenderer.GetComponent<MeshFilter>();
                    if (!filter || !filter.sharedMesh) continue;
                    // only LOD0 counts, far meshes replace it
                    var group = meshRenderer.GetComponentInParent<LODGroup>();
                    if (group && group.GetLODs().Length > 1 && System.Array.IndexOf(group.GetLODs()[0].renderers, meshRenderer) < 0) continue;
                    cost.renderers++;
                    cost.materialSlots += meshRenderer.sharedMaterials.Length;
                    if (meshRenderer.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) cost.shadowCasters++;
                    var mesh = filter.sharedMesh;
                    cost.vertices += mesh.vertexCount;
                    for (int i = 0; i < mesh.subMeshCount; i++) cost.triangles += (int)mesh.GetIndexCount(i) / 3;
                }
                cost.colliders = part.GetComponentsInChildren<Collider>(true).Length;
                cost.lodGroups = part.GetComponentsInChildren<LODGroup>(true).Length;
                result.costs.Add(cost);
            }
            var terrain = root.GetComponentInChildren<Terrain>(true);
            result.treeInstances = terrain && terrain.terrainData ? terrain.terrainData.treeInstanceCount : 0;
        }

        static void MarkStatic(GameObject go)
        {
#if UNITY_EDITOR
            UnityEditor.GameObjectUtility.SetStaticEditorFlags(go,
                UnityEditor.StaticEditorFlags.BatchingStatic | UnityEditor.StaticEditorFlags.OccludeeStatic);
#endif
        }

        void BuildDebris(Transform root, TrackBuildResult result)
        {
            var debrisRoot = ClearChild(root, DebrisRootName);
            definition.debris ??= new TrackDebrisSettings();
            if (!definition.debris.enabled || result.analysis == null || result.sections == null) return;
            var line = new TrackLine(result.samples, definition.closed, result.length);
            int seed = definition.terrain != null ? definition.terrain.seed : 1;

            result.marks = DebrisPlanner.PlanMarks(line, result.analysis, result.sections, definition.debris, seed);
            if (result.marks.Count > 0)
            {
                var heights = new RoadMeshBuilder.BandHeights { kerb = definition.bands.kerbCrown, gravel = definition.bands.gravelDepth };
                var mesh = DebrisMeshBuilder.Marks(line, result.marks, result.sections, heights, definition.debris.lift, "Marks");
                var go = new GameObject("Marks");
                go.transform.SetParent(debrisRoot, false);
                MarkStatic(go);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var meshRenderer = go.AddComponent<MeshRenderer>();
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (decalMaterial) meshRenderer.sharedMaterial = decalMaterial;
            }

            Mesh cone = null, tyre = null;
            int index = 0;
            foreach (var thing in DebrisPlanner.PlanLoose(line, result.analysis, result.sections, definition.debris))
            {
                bool isCone = thing.kind == LooseKind.Cone;
                var mesh = isCone ? cone ??= DebrisMeshBuilder.Cone("Cone") : tyre ??= DebrisMeshBuilder.LooseTyre("LooseTyre");
                var go = new GameObject($"{thing.kind}_{index++:00}");
                go.transform.SetParent(debrisRoot, false);
                go.transform.SetLocalPositionAndRotation(thing.pose.position + thing.pose.rotation * Vector3.up * 0.02f, thing.pose.rotation);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = isCone
                    ? new[] { coneMaterial, boardMaterial ? boardMaterial : coneMaterial }
                    : new[] { tyreWallMaterial };
                var meshCollider = go.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = mesh;
                meshCollider.convex = true;
                var body = go.AddComponent<Rigidbody>();
                body.mass = isCone ? 3f : 9f;
                body.linearDamping = 0.05f;
                body.angularDamping = 0.3f;
                TrackLooseProp.MakeSwept(body);
                var prop = go.AddComponent<TrackLooseProp>();
                prop.SetHome(go.transform.localPosition, go.transform.localRotation);
                result.loose.Add((go, thing.kind));
            }
        }

        void BuildBarriers(Transform root, TrackBuildResult result)
        {
            var barrierRoot = ClearChild(root, BarrierRootName);
            if (result.barrierRuns.Count == 0) return;
            var line = new TrackLine(result.samples, definition.closed, result.length);
            int runIndex = 0;
            foreach (var run in result.barrierRuns)
            {
                string name = $"{run.type}_{(run.right ? "R" : "L")}{runIndex++:00}";
                var pieces = BarrierMeshBuilder.Build(line, result.sections, run, definition.barriers, definition.bands.gravelDepth,
                    definition.road.chunkLength, name);
                var material = GetBarrierMaterial(run.type);
                foreach (var piece in pieces)
                {
                    var go = new GameObject(piece.visual.name);
                    go.transform.SetParent(barrierRoot, false);
                    MarkStatic(go);
                    if (piece.looks != null)
                    {
                        foreach (var look in piece.looks)
                        {
                            var part = new GameObject("Tyres");
                            part.transform.SetParent(go.transform, false);
                            MarkStatic(part);
                            var near = Part(part.transform, "Near", look.near, material);
                            var far = Part(part.transform, "Far", look.far, material);
                            far.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            var group = part.AddComponent<LODGroup>();
                            group.SetLODs(new[] { new LOD(0.5f, new Renderer[] { near }), new LOD(0.004f, new Renderer[] { far }) });
                            group.RecalculateBounds();
                            NearWithin(group, 40f);
                            group.fadeMode = LODFadeMode.CrossFade;
                            group.animateCrossFading = true;
                            result.vertexCount += look.near.vertexCount;
                            result.triangleCount += (int)look.near.GetIndexCount(0) / 3;
                        }
                    }
                    else
                    {
                        go.AddComponent<MeshFilter>().sharedMesh = piece.visual;
                        var meshRenderer = go.AddComponent<MeshRenderer>();
                        if (material) meshRenderer.sharedMaterial = material;
                    }
                    // collider is the plain strip, not the posts and tyres
                    var meshCollider = go.AddComponent<MeshCollider>();
                    meshCollider.sharedMesh = piece.collider;
                    result.barriers.Add((go, run.type));
                    if (piece.looks != null) continue;
                    result.vertexCount += piece.visual.vertexCount;
                    result.triangleCount += (int)piece.visual.GetIndexCount(0) / 3;
                }
            }
        }

        // a long piece is measured from its middle: the near level holds until its nearer end is this far (m) at the default Detail
        static void NearWithin(LODGroup group, float metres) => NearShare(group, FarLook.At(group.size, group.size * 0.5f + metres));

        static void NearShare(LODGroup group, float share)
        {
            var lods = group.GetLODs();
            lods[0].screenRelativeTransitionHeight = share;
            group.SetLODs(lods);
        }

        static MeshRenderer Part(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            MarkStatic(go);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = go.AddComponent<MeshRenderer>();
            if (material) meshRenderer.sharedMaterial = material;
            return meshRenderer;
        }

        void BuildTerrain(Transform root, TrackBuildResult result)
        {
            var old = root.Find(TerrainName);
            if (old)
            {
                DestroyMemoryTerrainData(old);
                DestroyGenerated(old.gameObject);
            }
            var bridgeRoot = ClearChild(root, BridgeRootName);
            var tracksideRoot = ClearChild(root, TracksideRootName);
            var venueRoot = ClearChild(root, VenueRootName);
            result.terrainBuilt = true;
            if (!definition.terrain.enabled || result.sections == null) return;

            var line = new TrackLine(result.samples, definition.closed, result.length);
            var venue = Venue;
            // a component beside the generator may carve the land (mesas round a desert track)
            var shaper = definition.terrain.shaper = GetComponent<ITerrainShaper>();
            TrackTerrainBuilder land;
            using (BuildClock.Step("Land"))
            {
                land = MapAhead.Take<TrackTerrainBuilder>(definition);
                if (land == null) land = new TrackTerrainBuilder(line, result.sections, LandSettings(definition, result.pit));
                else if (shaper != null) land.Shape(shaper);
            }

            // trackside things need particular spots, so they go first
            definition.trackside ??= new TracksideSettings();
            var occupancy = new Occupancy();
            VenuePlanner.Claim(line, result.pit, venue != null && venue.pit.garage ? venue.pit.garageDepth : 0f, occupancy);
            float waterY = LowestHeight(result.samples) + (venue != null ? venue.surroundings.waterLevel : 0f);
            bool water = venue != null && venue.surroundings.water;
            bool curvedStands = venue != null && venue.stands.curved;
            if (curvedStands)
                result.stands = CurvedStandPlanner.Plan(line, result.analysis, result.sections, land, venue.stands, definition.trackside,
                    result.pit, definition.bands.gravelDepth, occupancy);
            result.trackside = TracksidePlanner.Plan(line, result.analysis, result.sections, land, definition.trackside,
                definition.bands.gravelDepth, occupancy, grandstands: !curvedStands);
            if (venue != null)
            {
                result.masts = VenuePlanner.PlanMasts(line, result.sections, land, venue.floodlights, definition.bands.gravelDepth, occupancy);
                var start = result.samples[0].tangent;
                result.city = VenuePlanner.PlanCity(line, land, venue.city, CityRadii(venue.city), water ? waterY : (float?)null,
                    Mathf.Atan2(start.x, start.z) * Mathf.Rad2Deg, definition.terrain.seed, occupancy);
            }
            var dressed = DressingPlanner.Plan(line, result.analysis, result.sections, land, dressing, definition.bands.gravelDepth,
                definition.terrain.seed, occupancy, water ? p => land.GroundAt(p.x, p.y) < waterY + 0.6f : null);
            var biome = definition.biome;
            List<ScatterInstance> scatter;
            using (BuildClock.Step("Scatter")) scatter = ScatterPlanner.Plan(line, result.analysis, land, biome ? biome.scatter : null, definition.terrain.seed, occupancy);
            // nothing grows under water
            if (water) scatter.RemoveAll(s => s.position.y < waterY + 0.4f);
            result.scatterCount = scatter.Count;

            var data = TerrainDataFor();
            var layers = biome && biome.terrainLayers != null && biome.terrainLayers.Length >= 3 && System.Array.TrueForAll(biome.terrainLayers, l => l)
                ? biome.terrainLayers : definition.terrain.layers;
            using (BuildClock.Step("Terrain data")) land.Apply(data, layers);
            // grass avoids trackside things only, it grows round trunks
            using (BuildClock.Step("Vegetation")) land.ApplyVegetation(data, biome, scatter, PropFootprints(result.trackside), grassTufts);
            using (BuildClock.Step("Trackside")) BuildTrackside(tracksideRoot, result.trackside);
            DressingPlanner.Build(tracksideRoot, dressed);
            if (venue != null) using (BuildClock.Step("Venue")) BuildVenue(venueRoot, result, line, land, venue, water ? waterY : (float?)null);

            GameObject go;
            using (BuildClock.Step("Terrain object")) go = Terrain.CreateTerrainGameObject(data);
            go.name = TerrainName;
            go.transform.SetParent(root, false);
            // terrain ignores parent rotation and scale
            go.transform.position = transform.TransformPoint(land.TerrainOrigin);
            result.terrain = go.GetComponent<Terrain>();
            if (terrainMaterial)
            {
                result.terrain.materialTemplate = terrainMaterial;
            }
            else if (!result.terrain.materialTemplate)
            {
                var shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
                if (shader) result.terrain.materialTemplate = new Material(shader) { name = "TrackGen_Terrain_Fallback" };
            }
            result.terrain.drawInstanced = true;
            result.terrain.treeDistance = 1500f;
            result.terrain.treeBillboardDistance = 180f;
            result.terrain.treeCrossFadeLength = 30f;
            result.terrain.detailObjectDistance = grassTufts.Length > 0 ? 88f : 120f;

            foreach (var bridge in BridgeBuilder.Build(line, result.sections, land, definition.terrain, definition.bands.gravelDepth))
            {
                var piece = new GameObject(bridge.mesh.name);
                piece.transform.SetParent(bridgeRoot, false);
                MarkStatic(piece);
                piece.AddComponent<MeshFilter>().sharedMesh = bridge.mesh;
                var meshRenderer = piece.AddComponent<MeshRenderer>();
                var material = GetBarrierMaterial(BarrierType.Concrete);
                if (material) meshRenderer.sharedMaterial = material;
                piece.AddComponent<MeshCollider>().sharedMesh = bridge.mesh;
                result.bridges.Add(piece);
            }
        }

        static Occupancy PropFootprints(List<TracksideProp> props)
        {
            var footprint = new Occupancy(4f);
            foreach (var prop in props)
            {
                if (prop.kind == TracksideKind.BrakeBoard) continue;
                Vector3 along = prop.pose.rotation * Vector3.right, back = prop.pose.rotation * Vector3.back;
                float half = prop.kind == TracksideKind.Grandstand ? prop.length * 0.5f : 1.5f;
                float depth = prop.kind == TracksideKind.Grandstand ? prop.count * 0.85f + 1f : 2.5f;
                for (float a = -half; a <= half; a += 1.5f)
                for (float d = -0.5f; d <= depth; d += 1.5f)
                {
                    var p = prop.pose.position + along * a + back * d;
                    footprint.Add(new Vector2(p.x, p.z), 1.2f);
                }
            }
            return footprint;
        }

        void BuildTrackside(Transform parent, List<TracksideProp> props)
        {
            var structure = GetBarrierMaterial(BarrierType.Concrete);
            int index = 0;
            var stands = Venue?.stands;
            var kit = TrackKit.Instance;
            foreach (var prop in props)
            {
                if (prop.kind == TracksideKind.Grandstand && stands != null && stands.module)
                {
                    BuildStand(parent, prop, stands, $"Grandstand_{index++:00}");
                    continue;
                }
                var model = kit ? kit.Model(prop) : null;
                if (model)
                {
                    PlaceModel(model, parent, prop.pose.position, prop.pose.rotation).name = $"{prop.kind}_{index++:00}";
                    continue;
                }
                Mesh mesh;
                Material[] materials;
                switch (prop.kind)
                {
                    case TracksideKind.Grandstand:
                        mesh = TracksideMeshBuilder.Grandstand(prop.length, prop.count, $"Grandstand_{index:00}");
                        materials = new[] { structure, seatMaterial ? seatMaterial : structure };
                        break;
                    case TracksideKind.BrakeBoard:
                        mesh = TracksideMeshBuilder.BrakeBoard(prop.count, $"BrakeBoard{prop.count}_{index:00}");
                        materials = new[] { boardMaterial ? boardMaterial : structure, stripeMaterial ? stripeMaterial : structure };
                        break;
                    default:
                        mesh = TracksideMeshBuilder.MarshalPost($"MarshalPost_{index:00}");
                        materials = new[] { structure, marshalMaterial ? marshalMaterial : structure };
                        break;
                }
                var go = new GameObject(mesh.name);
                go.transform.SetParent(parent, false);
                go.transform.SetLocalPositionAndRotation(prop.pose.position, prop.pose.rotation);
                MarkStatic(go);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = materials;
                index++;
            }
        }

        static float LowestHeight(TrackSample[] samples)
        {
            float lowest = float.MaxValue;
            foreach (var s in samples) lowest = Mathf.Min(lowest, s.position.y);
            return samples.Length > 0 ? lowest : 0f;
        }

        /// <summary>A stand of modelled sections side by side, its ends closed; the same footprint as the plain one.</summary>
        void BuildStand(Transform parent, TracksideProp prop, VenueStands stands, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            // a little sunk, so the ground's small rises never show under the front wall
            go.transform.SetLocalPositionAndRotation(prop.pose.position + Vector3.down * 0.25f, prop.pose.rotation);
            float width = Mathf.Max(1f, stands.moduleWidth);
            int count = Mathf.Max(1, Mathf.RoundToInt(prop.length / width));
            for (int i = 0; i < count; i++)
                PlaceModel(stands.module, go.transform, new Vector3((i - (count - 1) * 0.5f) * width, 0f, 0f), Quaternion.identity);
            if (stands.end)
            {
                float half = count * width * 0.5f;
                // modelled for the stand's -x end (its stairs outside, on -x); mirrored for the +x end
                PlaceModel(stands.end, go.transform, new Vector3(-half, 0f, 0f), Quaternion.identity);
                PlaceModel(stands.end, go.transform, new Vector3(half, 0f, 0f), Quaternion.identity, new Vector3(-1f, 1f, 1f));
            }
        }

        static GameObject PlaceModel(GameObject prefab, Transform parent, Vector3 position, Quaternion rotation, Vector3? scale = null)
        {
            var go = Instantiate(prefab, parent, false);
            go.name = prefab.name;
            go.transform.SetLocalPositionAndRotation(position, rotation);
            if (scale.HasValue) go.transform.localScale = scale.Value;
            go.AddComponent<TrackPlacedModel>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) MarkStatic(t.gameObject);
            return go;
        }

        void BuildPitLane(Transform parent, TrackBuildResult result)
        {
            var line = new TrackLine(result.samples, definition.closed, result.length);
            var mesh = VenueMeshBuilder.PitLane(line, result.pit, PitLaneName);
            var lane = new GameObject(PitLaneName);
            lane.transform.SetParent(parent, false);
            MarkStatic(lane);
            lane.AddComponent<MeshFilter>().sharedMesh = mesh;
            var laneRenderer = lane.AddComponent<MeshRenderer>();
            var laneMaterial = definition.pit.laneMaterial;
            laneRenderer.sharedMaterials = new[] { laneMaterial ? laneMaterial : Road, GetBandMaterial(BandType.EdgeLine) };
            laneRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (definition.road.generateColliders) lane.AddComponent<MeshCollider>().sharedMesh = mesh;

            // its own wall where it runs outside the track's barrier, and the garages' fronts closed
            VenueMeshBuilder.PitWalls(line, result.pit, definition.barriers.colliderHeight, out var runs, out var wallCollider, "PitWall_Collider");
            var wall = new GameObject("PitWall");
            wall.transform.SetParent(parent, false);
            MarkStatic(wall);
            wall.AddComponent<MeshCollider>().sharedMesh = wallCollider; // cleared with the wall, as barrier colliders are
            var sections = PitSections.Instance;
            if (!sections) return;
            const float across = VenueMeshBuilder.WallThick / PitSections.WallThick;
            float height = definition.barriers.concreteHeight;
            foreach (var (feet, outward) in runs)
            {
                for (int k = 0; k < feet.Length; k++) feet[k] += outward[k] * (VenueMeshBuilder.WallThick * 0.5f);
                Section(sections, PitSections.Wall, wall.transform, feet, outward, new Vector2(across, height / PitSections.WallHeight));
                Section(sections, PitSections.Cap, wall.transform, Raised(feet, height), outward, new Vector2(across, 1f));
            }
        }

        static Vector3[] Raised(Vector3[] path, float by) => System.Array.ConvertAll(path, p => p + Vector3.up * by);

        static void Section(PitSections sections, string section, Transform parent, IReadOnlyList<Vector3> path, IReadOnlyList<Vector3> outward, Vector2 scale)
        {
            var go = sections.Lay(section, parent, "Pit_" + section, path, outward, scale);
            if (go) MarkStatic(go);
        }

        /// <summary>The painted coping on the track's own concrete barrier where it is the pit wall, from the lane's way in to its way out.</summary>
        void BuildPitWallCap(Transform parent, TrackBuildResult result)
        {
            var pit = result.pit;
            var sections = PitSections.Instance;
            if (!sections) return;
            var line = new TrackLine(result.samples, definition.closed, result.length);
            var concrete = new HashSet<int>();
            foreach (var run in result.barrierRuns)
                if (run.type == BarrierType.Concrete && run.right == pit.right) concrete.UnionWith(BarrierMeshBuilder.RunSamples(line, run));

            var path = new List<Vector3>();
            var outward = new List<Vector3>();
            for (int k = pit.entryEnd; k <= pit.exitStart + 1; k++)
            {
                if (k <= pit.exitStart && concrete.Contains(pit.samples[k]))
                {
                    int i = pit.samples[k];
                    var way = pit.Outward(line.samples[i]);
                    // on the middle of the barrier's narrow top
                    path.Add(BarrierPlanner.FootAt(line.samples[i], result.sections[i], pit.right, definition.bands.gravelDepth)
                        + way * 0.25f + Vector3.up * definition.barriers.concreteHeight);
                    outward.Add(way);
                    continue;
                }
                if (path.Count > 1) Section(sections, PitSections.Cap, parent, path, outward, new Vector2(0.58f, 0.8f));
                path.Clear();
                outward.Clear();
            }
        }

        /// <summary>
        /// The full-width stretch asked for the pit's row of bays (m): a little over the row itself, since the merges' soft
        /// ends reach a few metres into what the planner leaves for it.
        /// </summary>
        static float PitRowLength(VenuePit pit) => Mathf.Max(1, pit.bays) * Mathf.Max(1f, pit.bayWidth) + 8f;

        /// <summary>Pit buildings, floodlights, water, skyline and boats.</summary>
        void BuildVenue(Transform parent, TrackBuildResult result, TrackLine line, TrackTerrainBuilder land, TrackVenue venue, float? waterY)
        {
            var pit = result.pit;
            var settings = venue.pit;
            if (pit != null)
            {
                var rows = new GameObject("PitBuilding").transform;
                rows.SetParent(parent, false);
                float from = pit.along[pit.middleFrom], to = pit.along[pit.middleTo];
                float bay = Mathf.Max(1f, settings.bayWidth);
                int bays = Mathf.Min(Mathf.FloorToInt((to - from) / bay), Mathf.Max(1, settings.bays));
                if (settings.garage && bays > 0)
                {
                    float start = from + (to - from - bays * bay) * 0.5f;
                    for (int b = 0; b < bays; b++)
                    {
                        var (at, facing) = PitPose(line, pit, start + (b + 0.5f) * bay, pit.frontOffset);
                        var garage = PlaceModel(settings.garage, rows, at, facing);
                        var team = settings.teamColours != null && settings.teamColours.Length > 0
                            ? settings.teamColours[b % settings.teamColours.Length] : null;
                        Recolour(garage, "GV_Team", team);
                        // the team's name across the band, the box's number over the door
                        if (settings.signFont)
                            PitSigns.Dress(garage.transform, bay * 0.5f, PitSigns.Teams[b % PitSigns.Teams.Length], b + 1, settings.signFont,
                                settings.signMaterial, team ? team.color : (Color?)null);
                        if (settings.pitBox)
                        {
                            // painted on the working lane, in front of its bay
                            var (box, boxFacing) = PitPose(line, pit, start + (b + 0.5f) * bay, pit.frontOffset - WorkingLane * 0.5f);
                            Recolour(PlaceModel(settings.pitBox, rows, box + Vector3.up * 0.03f, boxFacing), "GV_Team", team);
                        }
                    }
                    var sections = PitSections.Instance;
                    if (sections)
                    {
                        // the ramp up to each garage's floor, and the drain between the working and the fast lane
                        List<Vector3> lip = new(), drain = new(), outward = new();
                        for (int b = 0; b <= bays * 4; b++)
                        {
                            var (at, facing) = PitPose(line, pit, start + b * bay * 0.25f, pit.frontOffset);
                            var way = facing * Vector3.back;
                            outward.Add(way);
                            lip.Add(at - way * 0.2f + Vector3.up * 0.02f);
                            drain.Add(at - way * (WorkingLane + 0.35f) + Vector3.up * 0.02f);
                        }
                        Section(sections, PitSections.Lip, rows, lip, outward, Vector2.one);
                        Section(sections, PitSections.Drain, rows, drain, outward, Vector2.one);
                    }
                    if (settings.gantry)
                    {
                        // over the lane where the bays begin and end, facing the cars coming down it
                        float middle = (pit.lineOffset + pit.frontOffset) * 0.5f;
                        foreach (float a in new[] { start - 6f, start + bays * bay + 6f })
                        {
                            var (at, _) = PitPose(line, pit, a, middle);
                            int k = 0;
                            while (k < pit.along.Length - 2 && pit.along[k + 1] < a) k++;
                            PlaceModel(settings.gantry, rows, at, Quaternion.LookRotation(-pit.Forward(line, k), Vector3.up));
                        }
                    }
                    if (settings.garageEnd)
                    {
                        // the end piece closes the row's -x end as modelled (its stair core outside, on -x), mirrored for the +x end
                        var (first, facing) = PitPose(line, pit, start, pit.frontOffset);
                        var (last, _) = PitPose(line, pit, start + bays * bay, pit.frontOffset);
                        bool lastIsPlusX = Vector3.Dot(facing * Vector3.right, last - first) > 0f;
                        PlaceModel(settings.garageEnd, rows, lastIsPlusX ? first : last, facing);
                        PlaceModel(settings.garageEnd, rows, lastIsPlusX ? last : first, facing, new Vector3(-1f, 1f, 1f));
                    }
                }
                if (settings.wallStand)
                {
                    float wallSide = (pit.lineOffset + pit.wallOffset) * 0.5f;
                    for (float a = from + settings.wallStandSpacing * 0.5f; a < to; a += settings.wallStandSpacing)
                    {
                        var (at, facing) = PitPose(line, pit, a, wallSide);
                        PlaceModel(settings.wallStand, rows, at, facing * Quaternion.Euler(0f, 180f, 0f));
                    }
                }
            }

            var lights = venue.floodlights;
            if (lights.mast && result.masts.Count > 0)
            {
                var masts = new GameObject("Floodlights").transform;
                masts.SetParent(parent, false);
                // none standing in the water
                if (waterY.HasValue) result.masts.RemoveAll(m => m.pose.position.y < waterY.Value + 0.2f);
                foreach (var mast in result.masts)
                {
                    var go = PlaceModel(lights.mast, masts, mast.pose.position, mast.pose.rotation);
                    // the floodlight prefab brings its lamp and knows when to light it; a bare model gets one here
                    var own = go.GetComponent<TrackFloodlight>();
                    if (!mast.lit)
                    {
                        if (own) own.FaceOnly();
                        continue;
                    }
                    if (!own)
                    {
                        var lamp = new GameObject("Lamp");
                        lamp.transform.SetParent(go.transform, false);
                        own = go.AddComponent<TrackFloodlight>();
                        own.Set(lamp.AddComponent<Light>(), 0f, 0f, 0f);
                    }
                    var light = own.Lamp;
                    own.Set(light, lights.intensity, lights.range, 340f);
                    light.transform.localPosition = new Vector3(0f, lights.lampAt.x, lights.lampAt.y);
                    var target = result.samples[mast.sample].position;
                    var from = mast.pose.position + mast.pose.rotation * light.transform.localPosition;
                    light.transform.rotation = transform.rotation * Quaternion.LookRotation(target - from, Vector3.up);
                    light.type = LightType.Spot;
                    light.color = lights.colour;
                    light.intensity = lights.intensity;
                    light.range = lights.range;
                    light.spotAngle = lights.spotAngle;
                    light.innerSpotAngle = lights.spotAngle * 0.55f;
                    light.shadows = LightShadows.None;
                    light.renderMode = LightRenderMode.Auto;
                    light.enabled = false;
                    result.venueLights++;
                }
            }

            int seed = definition.terrain.seed;
            if (result.stands.Count > 0)
            {
                var standsRoot = new GameObject("Grandstands").transform;
                standsRoot.SetParent(parent, false);
                var st = venue.stands;
                var crowd = st.crowdColours != null ? System.Array.FindAll(st.crowdColours, c => c) : System.Array.Empty<Material>();
                var materials = new List<Material> { st.structure, st.seat, st.walls ? st.walls : st.structure, st.membrane, st.steel, st.fascia };
                for (int k = 0; k < result.stands.Count; k++)
                {
                    var stand = result.stands[k];
                    var standGo = new GameObject($"Grandstand_{k:00}").transform;
                    standGo.SetParent(standsRoot, false);
                    // in pieces about 40 m long, so each is culled on its own and drops its fans when far
                    int stations = stand.front.Count;
                    int pieces = Mathf.Max(1, Mathf.RoundToInt(stand.Length / 40f));
                    for (int p = 0; p < pieces; p++)
                    {
                        int from = (stations - 1) * p / pieces, to = (stations - 1) * (p + 1) / pieces;
                        if (to <= from) continue;
                        var piece = stand.Slice(from, to);
                        string name = $"Grandstand_{k:00}_{p:00}";
                        int fanSeed = seed * 101 + k * 31 + p;
                        var near = CurvedStandBuilder.Build(piece, st, name, p == 0, p == pieces - 1);
                        var fans = st.crowdCards ? CurvedStandBuilder.Fans(piece, st, crowd.Length, fanSeed, name + "_Fans") : null;
                        var far = CurvedStandBuilder.Build(piece, st, name + "_Far", p == 0, p == pieces - 1, detail: false);
                        var go = new GameObject(name);
                        go.transform.SetParent(standGo, false);
                        MarkStatic(go);
                        var nearRenderer = Part(go.transform, "Near", near, null);
                        nearRenderer.sharedMaterials = materials.GetRange(0, Mathf.Min(materials.Count, near.subMeshCount)).ToArray();
                        if (fans)
                        {
                            // cards near and far, so they belong to no level; they sit in the roof's shadow: theirs would be drawn for nothing
                            var fanRenderer = Part(go.transform, "Fans", fans, null);
                            fanRenderer.sharedMaterial = st.crowdCards;
                            fanRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        }
                        var farRenderer = Part(go.transform, "Far", far, null);
                        farRenderer.sharedMaterials = materials.GetRange(0, Mathf.Min(materials.Count, far.subMeshCount)).ToArray();
                        farRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        var group = go.AddComponent<LODGroup>();
                        group.SetLODs(new[] { new LOD(0.5f, new Renderer[] { nearRenderer }), new LOD(0f, new Renderer[] { farRenderer }) });
                        group.RecalculateBounds();
                        NearWithin(group, 45f);
                        group.fadeMode = LODFadeMode.CrossFade;
                        group.animateCrossFading = true;
                    }
                }
            }

            if (venue.fences.enabled && venue.fences.mesh && result.barrierRuns.Count > 0)
            {
                var fenceRoot = new GameObject("Fences").transform;
                fenceRoot.SetParent(parent, false);
                int index = 0;
                foreach (var run in result.barrierRuns)
                {
                    if (run.type == BarrierType.TyreWall) continue;
                    var mesh = VenueMeshBuilder.Fence(line, result.sections, run, definition.barriers, definition.bands.gravelDepth, venue.fences,
                        $"Fence_{index++:00}");
                    var go = new GameObject(mesh.name);
                    go.transform.SetParent(fenceRoot, false);
                    MarkStatic(go);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var fenceRenderer = go.AddComponent<MeshRenderer>();
                    fenceRenderer.sharedMaterials = new[] { venue.fences.posts ? venue.fences.posts : GetBarrierMaterial(BarrierType.Armco), venue.fences.mesh };
                    fenceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            if (result.city.Count > 0)
            {
                var town = new GameObject("City").transform;
                town.SetParent(parent, false);
                var blocks = new List<(GameObject model, Vector3 position, Quaternion rotation)>();
                foreach (var building in result.city)
                {
                    var kind = CityKind(venue.city, building);
                    if (!kind) continue;
                    if (TownBlocks.Plain(kind)) blocks.Add((kind, building.pose.position, building.pose.rotation));
                    else FarLook.Add(PlaceModel(kind, town, building.pose.position, building.pose.rotation), 170f);
                }
                foreach (var (mesh, materials) in TownBlocks.Build(blocks)) Part(town, mesh.name, mesh, null).sharedMaterials = materials;
            }

            var around = venue.surroundings;
            if (around.skyline != null && around.skyline.Length > 0 && around.skylineCount > 0)
            {
                var skyline = new GameObject("Skyline").transform;
                skyline.SetParent(parent, false);
                var kinds = System.Array.FindAll(around.skyline, g => g);
                var horizon = new List<(GameObject model, Vector3 position, Quaternion rotation)>();
                foreach (var tower in VenuePlanner.PlanSkyline(land, kinds.Length, around.skylineCount, seed))
                {
                    var p = tower.pose.position;
                    if (waterY.HasValue) p.y = Mathf.Max(p.y, waterY.Value - 2f);
                    p += Vector3.down * 0.5f;
                    if (TownBlocks.Plain(kinds[tower.index])) horizon.Add((kinds[tower.index], p, tower.pose.rotation));
                    else PlaceModel(kinds[tower.index], skyline, p, tower.pose.rotation);
                }
                foreach (var (mesh, materials) in TownBlocks.Build(horizon)) Part(skyline, mesh.name, mesh, null).sharedMaterials = materials;
            }

            if (waterY.HasValue)
            {
                if (around.waterSurface)
                {
                    var mesh = VenueMeshBuilder.Water(land.Size, "Water");
                    var water = new GameObject("Water");
                    water.transform.SetParent(parent, false);
                    water.transform.localPosition = new Vector3(land.Origin.x, waterY.Value, land.Origin.y);
                    MarkStatic(water);
                    water.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var waterRenderer = water.AddComponent<MeshRenderer>();
                    if (around.waterMaterial) waterRenderer.sharedMaterial = around.waterMaterial;
                    waterRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }

                if (around.yacht && around.yachtCount > 0)
                {
                    var marina = new GameObject("Marina").transform;
                    marina.SetParent(parent, false);
                    foreach (var boat in VenuePlanner.PlanYachts(land, waterY.Value, around.yachtCount, seed))
                        PlaceModel(around.yacht, marina, boat.pose.position, boat.pose.rotation);
                }
            }
        }

        // the slow lane in front of the garages, where the cars stop (m)
        const float WorkingLane = 6f;

        static float[][] CityRadii(VenueCity city)
        {
            float[] Of(GameObject[] kinds) => kinds == null ? System.Array.Empty<float>()
                : System.Array.ConvertAll(kinds, k => k ? ScatterPlanner.Footprint.Of(k).radius * 0.8f + 3f : 0f);
            return new[] { Of(city.low), Of(city.mid), Of(city.high) };
        }

        GameObject CityKind(VenueCity city, VenueThing thing)
        {
            var kinds = thing.ring == 0 ? city.low : thing.ring == 1 ? city.mid : city.high;
            return kinds != null && thing.index < kinds.Length ? kinds[thing.index] : null;
        }

        /// <summary>A point <paramref name="along"/> m down the pit, <paramref name="offset"/> m out, facing back at the track.</summary>
        static (Vector3 position, Quaternion facing) PitPose(TrackLine line, PitPlan pit, float along, float offset)
        {
            int k = 0;
            while (k < pit.along.Length - 2 && pit.along[k + 1] < along) k++;
            float span = Mathf.Max(1e-4f, pit.along[k + 1] - pit.along[k]);
            float t = Mathf.Clamp01((along - pit.along[k]) / span);
            var position = Vector3.Lerp(pit.Point(line, k, offset), pit.Point(line, k + 1, offset), t);
            var outward = pit.Outward(line.samples[pit.samples[k]]);
            return (position, Quaternion.LookRotation(-outward, Vector3.up));
        }

        /// <summary>Every slot showing a material of this name takes <paramref name="material"/> instead.</summary>
        static void Recolour(GameObject go, string slot, Material material)
        {
            if (!material) return;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] && materials[i].name == slot)
                    {
                        materials[i] = material;
                        changed = true;
                    }
                if (changed) r.sharedMaterials = materials;
            }
        }

        // editor: an asset next to the definition, reused so references stay good; otherwise in memory
        TerrainData TerrainDataFor()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying && !buildOnLoad && UnityEditor.EditorUtility.IsPersistent(definition))
            {
                string path = System.IO.Path.ChangeExtension(UnityEditor.AssetDatabase.GetAssetPath(definition), null) + "_Terrain.asset";
                var existing = UnityEditor.AssetDatabase.LoadAssetAtPath<TerrainData>(path);
                if (existing) return existing;
                var created = new TerrainData { name = definition.name + "_Terrain" };
                UnityEditor.AssetDatabase.CreateAsset(created, path);
                return created;
            }
#endif
            return new TerrainData { name = (definition ? definition.name : "Track") + "_Terrain" };
        }

        public void Clear()
        {
            var root = transform.Find(GeneratedRootName);
            if (!root) return;
            DestroyMemoryTerrainData(root);
            DestroyWithMeshes(root.gameObject);
        }

        static void DestroyMemoryTerrainData(Transform under)
        {
#if UNITY_EDITOR
            foreach (var terrain in under.GetComponentsInChildren<Terrain>(true))
                if (terrain.terrainData && !UnityEditor.EditorUtility.IsPersistent(terrain.terrainData))
                    DestroyGenerated(terrain.terrainData);
#endif
        }

        Transform GeneratedRoot()
        {
            var root = transform.Find(GeneratedRootName);
            if (root) return root;
            var go = new GameObject(GeneratedRootName);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        static Transform ClearChild(Transform parent, string name)
        {
            var old = parent.Find(name);
            if (old) DestroyWithMeshes(old.gameObject);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        // meshes are ours alone, destroying only the objects would leak them
        static void DestroyWithMeshes(GameObject go)
        {
            // placed models share their meshes with their prefab (until static batching swaps in a combined one)
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh && (!TrackPlacedModel.Owns(filter) || filter.sharedMesh.name.StartsWith("Combined Mesh")))
                    DestroyGenerated(filter.sharedMesh);
            foreach (var meshCollider in go.GetComponentsInChildren<MeshCollider>(true))
                if (meshCollider.sharedMesh && !TrackPlacedModel.Owns(meshCollider)) DestroyGenerated(meshCollider.sharedMesh);
            DestroyGenerated(go);
        }

        static void DestroyGenerated(Object o)
        {
#if UNITY_EDITOR
            if (UnityEditor.EditorUtility.IsPersistent(o)) return;
#endif
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}

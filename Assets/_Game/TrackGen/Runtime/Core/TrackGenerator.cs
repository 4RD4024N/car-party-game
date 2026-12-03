using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>What one build produced, kept in memory for the editor's views and stats.</summary>
    public class TrackBuildResult
    {
        public TrackSpline spline;
        public TrackSample[] samples;
        public TrackAnalysis analysis;
        /// <summary>What lies either side of the road at each sample (with the driving analysis only).</summary>
        public CrossSection[] sections;
        /// <summary>Barrier runs and the race's layout (with the driving analysis only).</summary>
        public List<BarrierRun> barrierRuns = new();
        public RaceLayout race;
        /// <summary>The barrier pieces built (full builds only), with their type, for build steps.</summary>
        public List<(GameObject piece, BarrierType type)> barriers = new();
        /// <summary>The land and the bridges (full builds with terrain only).</summary>
        public Terrain terrain;
        public List<GameObject> bridges = new();
        public bool terrainBuilt;
        /// <summary>Grandstands, brake boards, marshal posts, and how many things were scattered (with terrain only).</summary>
        public List<TracksideProp> trackside = new();
        public int scatterCount;
        /// <summary>The marks on the track and the loose things to knock over (full builds only).</summary>
        public List<DecalStrip> marks = new();
        public List<(GameObject thing, LooseKind kind)> loose = new();

        /// <summary>How long each stage of the build took (ms), in order.</summary>
        public List<(string stage, double ms)> stageTimes = new();

        /// <summary>What the build costs to draw, per part of the track (full builds only).</summary>
        public List<RenderCost> costs = new();
        public int treeInstances;
        public float length;
        public List<TrackIssue> issues = new();
        public int chunkCount, vertexCount, triangleCount;
        public double milliseconds;

        public bool HasErrors => issues.Exists(i => i.severity == TrackIssueSeverity.Error);
    }

    /// <summary>What one part of the track costs to draw and to collide with.</summary>
    public struct RenderCost
    {
        public string part;
        public int renderers, materialSlots, shadowCasters, triangles, vertices, colliders, lodGroups;
    }

    /// <summary>
    /// Builds a track from a <see cref="TrackDefinition"/> under this object: the steps run in order (spline, samples,
    /// validation, analysis, cross-sections, barrier plan, race layout, road mesh, barriers, surface map, then any
    /// <see cref="ITrackBuildStep"/>s on this object)
    /// and each one's output is plain data for the next. Everything it makes lives under the
    /// "Generated" child and is replaced on every build; nothing else in the scene is touched.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-500)] // built before anything else in its scene wakes up
    public class TrackGenerator : MonoBehaviour
    {
        public const string GeneratedRootName = "Generated";
        const string RoadRootName = "Road";
        const string BarrierRootName = "Barriers";
        const string TerrainName = "Terrain";
        const string BridgeRootName = "Bridges";
        const string TracksideRootName = "Trackside";
        const string DebrisRootName = "Debris";

        [SerializeField] TrackDefinition definition;
        [Tooltip("Asphalt.")]
        [SerializeField] Material roadMaterial;
        [SerializeField] Material edgeLineMaterial, kerbMaterial, grassMaterial, gravelMaterial, runoffMaterial;
        [SerializeField] Material tyreWallMaterial, armcoMaterial, concreteMaterial;
        [SerializeField] Material seatMaterial, boardMaterial, stripeMaterial, marshalMaterial;
        [Tooltip("The marks' atlas material: must blend by vertex alpha (URP Particles/Unlit, transparent).")]
        [SerializeField] Material decalMaterial;
        [SerializeField] Material coneMaterial;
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

        public TrackValidationLimits Validation => validation;

        public bool BuildOnLoad
        {
            get => buildOnLoad;
            set => buildOnLoad = value;
        }

        /// <summary>What a build made while playing (meshes, the land's data): not assets, so destroyed with the track.</summary>
        readonly List<Object> owned = new();

        void Awake()
        {
            if (!buildOnLoad || !Application.isPlaying) return;
            Generate();
            // What was built never moves: batched as the editor's static flags would have had it at build time. Not the
            // loose cones and tyres, which move.
            var root = transform.Find(GeneratedRootName);
            if (!root) return;
            foreach (var part in new[] { RoadRootName, BarrierRootName, BridgeRootName, TracksideRootName })
            {
                var child = root.Find(part);
                if (child) StaticBatchingUtility.Combine(child.gameObject);
            }
            var marks = root.Find(DebrisRootName + "/Marks");
            if (marks) StaticBatchingUtility.Combine(marks.gameObject);
        }

#if UNITY_EDITOR
        void OnEnable()
        {
            if (!buildOnLoad || Application.isPlaying) return;
            // A preview for the editor, built once the scene has finished opening (never while a player is built).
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
                // Static batching swapped in its combined meshes: those go too.
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh && filter.sharedMesh.name.StartsWith("Combined Mesh") && !owned.Contains(filter.sharedMesh))
                        owned.Add(filter.sharedMesh);
            }
            foreach (var o in owned)
                if (o) DestroyGenerated(o);
            owned.Clear();
        }

        /// <summary>
        /// A track built on load: the meshes and the land's data the generator made are remembered so they go with the track
        /// (they are no assets, and nothing else would ever free them).
        /// </summary>
        void Own(Transform root)
        {
            owned.Clear();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh && !owned.Contains(filter.sharedMesh)) owned.Add(filter.sharedMesh);
            foreach (var meshCollider in root.GetComponentsInChildren<MeshCollider>(true))
                if (meshCollider.sharedMesh && !owned.Contains(meshCollider.sharedMesh)) owned.Add(meshCollider.sharedMesh);
            foreach (var terrain in root.GetComponentsInChildren<Terrain>(true))
                if (terrain.terrainData && !owned.Contains(terrain.terrainData)) owned.Add(terrain.terrainData);
#if UNITY_EDITOR
            owned.RemoveAll(o => UnityEditor.EditorUtility.IsPersistent(o));
#endif
        }

        /// <summary>A track built on load, in the editor: everything under the root is left out of the saved scene and a player build.</summary>
        void KeepOutOfScene(Transform root)
        {
            if (Application.isPlaying) return;
            const HideFlags notSaved = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags |= notSaved;
            foreach (var o in owned) o.hideFlags |= notSaved;
        }

        /// <summary>Materials in submesh (<see cref="BandType"/>) order; a missing one falls back to the asphalt's.</summary>
        public Material[] BandMaterials => new[]
        {
            roadMaterial,
            edgeLineMaterial ? edgeLineMaterial : roadMaterial,
            kerbMaterial ? kerbMaterial : roadMaterial,
            grassMaterial ? grassMaterial : roadMaterial,
            gravelMaterial ? gravelMaterial : roadMaterial,
            runoffMaterial ? runoffMaterial : roadMaterial,
        };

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
            _ => concreteMaterial,
        };

        /// <summary>Trackside materials: "Seat", "Board", "Stripe", "Marshal" (structure uses the concrete wall's).</summary>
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

        /// <summary>True when the band has a material of its own (not the asphalt's stand-in).</summary>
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

        /// <summary>The last build (null until one ran since the scripts were loaded).</summary>
        public TrackBuildResult LastResult { get; private set; }

        /// <summary>
        /// Samples, checks and (with <paramref name="driving"/>) the driving analysis, no meshes. Without the driving analysis
        /// it is cheap enough to run on every handle drag; the editor runs the full one when the mouse lets go.
        /// </summary>
        public TrackBuildResult Analyse(bool driving = true)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var result = new TrackBuildResult();
            if (!definition || !definition.HasEnoughPoints)
            {
                result.issues.Add(new TrackIssue(TrackIssueSeverity.Error, 0, 0,
                    definition ? $"Needs at least {definition.MinimumPoints} control points." : "No track definition."));
                LastResult = result;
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
                if (definition.barriers.enabled) result.barrierRuns = BarrierPlanner.Plan(line, result.sections, definition.barriers);
                result.race = RaceLayoutPlanner.Plan(line, result.analysis, result.sections, definition.race, result.issues);
            }
            result.milliseconds = watch.Elapsed.TotalMilliseconds;
            LastResult = result;
            return result;
        }

        /// <summary>
        /// The whole track: analysis, then everything built in place of the old. Without <paramref name="withTerrain"/> the
        /// land and bridges are left as they were (they take the longest; the editor rebuilds them on request).
        /// </summary>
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
                // One material per kept submesh, in its band's order (empty bands were dropped from the chunk).
                meshRenderer.sharedMaterials = chunk.bands != null
                    ? System.Array.ConvertAll(chunk.bands, b => materials[(int)b])
                    : new[] { roadMaterial };
                // Flat ground: its shadow would fall on itself. It still receives the cars' and barriers' shadows.
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                MarkStatic(go);
                if (definition.road.generateColliders) go.AddComponent<MeshCollider>().sharedMesh = chunk.mesh;
                result.vertexCount += chunk.mesh.vertexCount;
                for (int i = 0; i < chunk.mesh.subMeshCount; i++) result.triangleCount += (int)chunk.mesh.GetIndexCount(i) / 3;
                chunkObjects.Add(go);
            }
            result.chunkCount = chunks.Count;
            Lap("Road mesh");

            BuildBarriers(root, result);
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

            // The band lookup the game's surface physics (and anything else) asks at run time.
            var map = root.GetComponent<TrackSurfaceMap>();
            if (!map) map = root.gameObject.AddComponent<TrackSurfaceMap>();
            map.Bake(result.samples, result.sections);

            // What the generator itself made (not the build steps', whose gates use Unity's own primitive meshes).
            if (buildOnLoad) Own(root);
            foreach (var step in GetComponents<ITrackBuildStep>()) step.OnTrackBuilt(this, result, chunkObjects);
            Lap("Surface map and build steps");
            Measure(root, result);
            if (buildOnLoad) KeepOutOfScene(root);
            result.milliseconds = watch.Elapsed.TotalMilliseconds;
            return result;
        }

        /// <summary>What each part under the generated root costs: renderers, material slots, shadows, triangles, colliders.</summary>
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
                    // Only what is drawn up close counts: a LOD group's far meshes are drawn instead, never as well.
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

        /// <summary>
        /// Never moves, so Unity may batch it with its neighbours and cull it behind occluders (editor only: the flags are
        /// read when the scene is built or played).
        /// </summary>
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

            // The marks: one mesh, no shadows, nothing to collide with.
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

            // The loose things: asleep until something hits them; the game's set-up puts them back every round.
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
                    if (piece.distant)
                    {
                        // Tyre walls: every stack up close, one banded strip further away, nothing when tiny. The size the
                        // LOD group judges by is the whole piece (up to a chunk long), so close means its middle within
                        // about 150 m.
                        var near = Part(go.transform, "Near", piece.visual, material);
                        var far = Part(go.transform, "Far", piece.distant, material);
                        far.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        var group = go.AddComponent<LODGroup>();
                        group.SetLODs(new[] { new LOD(0.5f, new Renderer[] { near }), new LOD(0.01f, new Renderer[] { far }) });
                        group.RecalculateBounds();
                    }
                    else
                    {
                        go.AddComponent<MeshFilter>().sharedMesh = piece.visual;
                        var meshRenderer = go.AddComponent<MeshRenderer>();
                        if (material) meshRenderer.sharedMaterial = material;
                    }
                    // What a car hits is the plain strip, not the posts and tyres it sees.
                    var meshCollider = go.AddComponent<MeshCollider>();
                    meshCollider.sharedMesh = piece.collider;
                    result.barriers.Add((go, run.type));
                    result.vertexCount += piece.visual.vertexCount;
                    result.triangleCount += (int)piece.visual.GetIndexCount(0) / 3;
                }
            }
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
            result.terrainBuilt = true;
            if (!definition.terrain.enabled || result.sections == null) return;

            var line = new TrackLine(result.samples, definition.closed, result.length);
            var land = new TrackTerrainBuilder(line, result.sections, definition.terrain);

            // Trackside things first (they need particular spots), then the biome's growth around them.
            definition.trackside ??= new TracksideSettings();
            var occupancy = new Occupancy();
            result.trackside = TracksidePlanner.Plan(line, result.analysis, result.sections, land, definition.trackside,
                definition.bands.gravelDepth, occupancy);
            var biome = definition.biome;
            var scatter = ScatterPlanner.Plan(line, result.analysis, land, biome ? biome.scatter : null, definition.terrain.seed, occupancy);
            result.scatterCount = scatter.Count;

            var data = TerrainDataFor();
            var layers = biome && biome.terrainLayers != null && biome.terrainLayers.Length >= 3 && System.Array.TrueForAll(biome.terrainLayers, l => l)
                ? biome.terrainLayers : definition.terrain.layers;
            land.Apply(data, layers);
            // Grass keeps clear of the trackside things only (not of every tree: it grows round their trunks).
            land.ApplyVegetation(data, biome, scatter, PropFootprints(result.trackside));
            BuildTrackside(tracksideRoot, result.trackside);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = TerrainName;
            go.transform.SetParent(root, false);
            // A terrain ignores its parents' rotation and scale; the generator is expected to have neither.
            go.transform.position = transform.TransformPoint(land.TerrainOrigin);
            result.terrain = go.GetComponent<Terrain>();
            result.terrain.drawInstanced = true;
            result.terrain.treeDistance = 1500f;
            result.terrain.treeBillboardDistance = 180f;
            result.terrain.treeCrossFadeLength = 30f;
            result.terrain.detailObjectDistance = 120f;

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

        /// <summary>The ground under grandstands and marshal posts, as circles every couple of metres.</summary>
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
            foreach (var prop in props)
            {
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

        /// <summary>
        /// The terrain's data: in the editor, an asset next to the definition (a scene cannot hold terrain data itself), made
        /// once and refilled on every build so references to it stay good; otherwise (playing, or built on load) a fresh one
        /// in memory.
        /// </summary>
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

        /// <summary>Removes everything the generator made.</summary>
        public void Clear()
        {
            var root = transform.Find(GeneratedRootName);
            if (!root) return;
            DestroyMemoryTerrainData(root);
            DestroyWithMeshes(root.gameObject);
        }

        // Terrain data made in memory (no asset behind it) is the generator's to destroy; an asset is left alone.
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

        // The meshes are made by the generator and owned by nobody else: destroy them with their objects, or they leak.
        static void DestroyWithMeshes(GameObject go)
        {
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh) DestroyGenerated(filter.sharedMesh);
            foreach (var meshCollider in go.GetComponentsInChildren<MeshCollider>(true))
                if (meshCollider.sharedMesh) DestroyGenerated(meshCollider.sharedMesh); // already gone if it was the filter's
            DestroyGenerated(go);
        }

        static void DestroyGenerated(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}

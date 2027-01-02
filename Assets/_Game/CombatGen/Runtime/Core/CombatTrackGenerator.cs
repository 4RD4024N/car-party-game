using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>Builds a combat map from a <see cref="CombatTrackDefinition"/>: plan, road, land, biome, then pieces and build steps; uses TrackGen's builders, not its TrackGenerator.</summary>
    [ExecuteAlways]
    public class CombatTrackGenerator : MonoBehaviour
    {
        public const string GeneratedRootName = "Generated";
        public const string RoadRootName = "Road";
        const string TerrainName = "Terrain";
        const string BridgeRootName = "Bridges";

        [SerializeField] CombatTrackDefinition definition;
        [SerializeField] Material asphaltMaterial, dirtRoadMaterial, shoulderMaterial, bridgeMaterial;
        [Tooltip("The dirt road's texture and tiling on a shader that blends by vertex alpha: dirt carried over the asphalt " +
                 "where the surface changes.")]
        [SerializeField] Material seamMaterial;
        [Tooltip("URP Terrain/Lit for the land (the default terrain material is editor-only).")]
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

        [Tooltip("Build the map when its scene loads and never save what is built: the scene keeps only this component and " +
                 "its definition. In the editor it is built as a preview when the scene opens.")]
        [SerializeField] bool buildOnLoad;

        public CombatTrackDefinition Definition
        {
            get => definition;
            set => definition = value;
        }

        public bool BuildOnLoad
        {
            get => buildOnLoad;
            set => buildOnLoad = value;
        }

        public void SetMaterials(Material asphalt, Material dirt, Material shoulder, Material bridge, Material terrain, Material seam)
        {
            seamMaterial = seam;
            asphaltMaterial = asphalt;
            dirtRoadMaterial = dirt;
            shoulderMaterial = shoulder;
            bridgeMaterial = bridge;
            terrainMaterial = terrain;
        }

        public CombatBuild LastBuild { get; private set; }

        [Tooltip("Railings along bridges (TrackGen's armco).")]
        [SerializeField] Material railingMaterial;

        public Material RailingMaterial
        {
            get => railingMaterial ? railingMaterial : PropMaterial;
            set => railingMaterial = value;
        }

        [Tooltip("Lakes' surface (CarParty/Map Water).")]
        [SerializeField] Material waterMaterial;

        public Material WaterMaterial
        {
            get => waterMaterial;
            set => waterMaterial = value;
        }

        [Tooltip("Markings the pieces paint (chevrons on ramps): the boost pads' material.")]
        [SerializeField] Material markMaterial;

        public Material MarkMaterial
        {
            get => markMaterial;
            set => markMaterial = value;
        }

        /// <summary>For things the pieces make themselves (ramps): the bridge's concrete, else the asphalt.</summary>
        public Material PropMaterial => bridgeMaterial ? bridgeMaterial : asphaltMaterial;

        void Awake()
        {
            if (!buildOnLoad || !Application.isPlaying) return;
            Generate();
            var road = transform.Find($"{GeneratedRootName}/{RoadRootName}");
            if (road) StaticBatchingUtility.Combine(road.gameObject);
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
            if (buildOnLoad) Clear();
        }

        public CombatBuild Generate()
        {
            var total = System.Diagnostics.Stopwatch.StartNew();
            var stage = System.Diagnostics.Stopwatch.StartNew();
            var build = new CombatBuild { generator = this };
            LastBuild = build;
            if (!definition) return build;
            using (BuildClock.Step("Plan"))
            {
                var ahead = MapAhead.Take<Worked>(definition);
                build.plan = ahead?.plan ?? CombatPlan.Make(definition);
                build.land = ahead?.land;
            }
            build.stageTimes.AddRange(build.plan.stageTimes);
            void Lap(string name)
            {
                build.stageTimes.Add((name, stage.Elapsed.TotalMilliseconds));
                stage.Restart();
            }

            Clear();
            // a plan with errors is built anyway in play (a map that loads beats an empty scene); the editor shows them
            if (build.plan.samples == null) return build;
            if (build.plan.HasErrors)
            {
                if (!Application.isPlaying) return build;
                foreach (var issue in build.plan.issues)
                    if (issue.severity == TrackIssueSeverity.Error) Debug.LogError($"[CombatGen] {name}: {issue.message}", this);
            }
            var root = new GameObject(GeneratedRootName).transform;
            root.SetParent(transform, false);
            build.root = root;

            BuildRoad(build);
            Lap("Road mesh");
            BuildLand(build);
            BuildWater(build);
            Lap("Land and scatter");

            var map = root.gameObject.AddComponent<TrackSurfaceMap>();
            map.Bake(build.plan.samples, build.plan.sections);
            root.gameObject.AddComponent<CombatRoadSurfaces>().Set(build.plan.surfaces);

            using (BuildClock.Step("Pieces"))
                foreach (var span in build.plan.pieces) CombatPieces.Get(span.piece)?.Build(build, span);
            using (BuildClock.Step("Corner cuts")) build.cornerCuts = CornerCuts.Find(build);
            if (build.cornerCuts.Count > 0)
            {
                int rocks = CornerCuts.Block(build, build.cornerCuts);
                build.plan.issues.Add(new TrackIssue(TrackIssueSeverity.Warning, 0, 0,
                    $"{build.cornerCuts.Count} corner cuts across the land blocked with {rocks} rocks."));
            }
            foreach (var step in GetComponents<ICombatBuildStep>())
                using (BuildClock.Step(step.GetType().Name)) step.OnCombatBuilt(build);
            using (BuildClock.Step("Build rules")) CombatBuildRules.CheckAll(build, build.plan.issues);
            owned.AddRange(build.made);
            Lap("Pieces and build steps");

            if (buildOnLoad && !Application.isPlaying)
            {
                const HideFlags notSaved = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags |= notSaved;
            }
            build.milliseconds = total.Elapsed.TotalMilliseconds;
            return build;
        }

        sealed class Worked
        {
            public CombatPlan plan;
            public TrackTerrainBuilder land;
        }

        /// <summary>The plan and its land, worked out off the main thread while the scene is read (<see cref="MapAhead"/>).</summary>
        public static System.Threading.Tasks.Task WorkAhead(CombatTrackDefinition definition) => MapAhead.Start(definition, () =>
        {
            var worked = new Worked { plan = CombatPlan.Make(definition) };
            if (worked.plan.samples != null && definition.terrain.enabled) worked.land = Land(worked.plan, LandSettings(worked.plan));
            return worked;
        });

        static TrackTerrainBuilder Land(CombatPlan plan, TrackTerrainSettings settings) => new(plan.line, plan.sections, settings);

        /// <summary>The land's settings for a plan, with everything that shapes it in order.</summary>
        public static TrackTerrainSettings LandSettings(CombatPlan plan)
        {
            var definition = plan.definition;
            var settings = definition.terrain.WithFlatZones(System.Array.Empty<TerrainFlatZone>());
            if (definition.roadStyle) settings.dirtAroundBarrier = definition.roadStyle.earthFringe;
            settings.shaper = new ShaperChain(new EdgeShaper(plan.left, plan.right, definition.edges.blendOut, plan.seed, plan.samples),
                new EdgeSmoother(plan.left, plan.right, definition.edges.blendOut),
                CombatSea.Beach(plan),
                new CutShaper(plan.terrainCuts, plan.samples, plan.length),
                new BasinShaper(plan.basins, plan.samples, plan.length),
                new EdgeGuard(plan.left, plan.right, plan.samples, plan.length, BridgeSpans(plan)));
            return settings;
        }

        void BuildRoad(CombatBuild build)
        {
            var plan = build.plan;
            var roadRoot = new GameObject(RoadRootName).transform;
            roadRoot.SetParent(build.root, false);
            var heights = new RoadMeshBuilder.BandHeights { gravel = plan.ShoulderDepth, skipGrass = true };
            var runs = RoadSurfacePlanner.Runs(plan.surfaces);

            BuildSeams(build, roadRoot, heights);
            if (runs.Count <= 1)
            {
                var surface = runs.Count == 1 ? runs[0].surface : RoadSurface.Asphalt;
                foreach (var chunk in RoadMeshBuilder.Build(plan.samples, plan.sections, heights, true, plan.length, definition.road))
                    AddChunk(build, roadRoot, chunk, surface);
                return;
            }

            // one surface per run; each run's last row is the next one's first, so no gap
            int n = plan.samples.Length;
            foreach (var (from, to, surface) in runs)
            {
                int count = to - from + 2;
                var samples = new TrackSample[count];
                var sections = new CrossSection[count];
                for (int k = 0; k < count; k++)
                {
                    int i = (from + k) % n;
                    samples[k] = plan.samples[i];
                    sections[k] = plan.sections[i];
                    if (from + k >= n) samples[k].distance += plan.length;
                }
                string name = $"Road_{surface}_{from:0000}";
                foreach (var chunk in RoadMeshBuilder.Build(samples, sections, heights, false, plan.length, definition.road, name))
                    AddChunk(build, roadRoot, chunk, surface);
            }
        }

        void BuildSeams(CombatBuild build, Transform parent, RoadMeshBuilder.BandHeights heights)
        {
            var plan = build.plan;
            var seam = Pick(definition.roadStyle ? definition.roadStyle.seam : null, seamMaterial);
            if (!seam || SeamBlend.Seams(plan.surfaces).Count == 0) return;
            var mesh = SeamBlend.Build(plan, plan.SurfaceSettings, heights, plan.seed);
            owned.Add(mesh);
            WriteEdgeData(plan, mesh); // the ruts run on from the road under it
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = go.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = seam;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            MarkStatic(go);
        }

        void AddChunk(CombatBuild build, Transform parent, RoadMeshBuilder.Chunk chunk, RoadSurface surface)
        {
            var go = new GameObject(chunk.mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = chunk.mesh;
            var meshRenderer = go.AddComponent<MeshRenderer>();
            var style = definition.roadStyle;
            var asphalt = Pick(style ? style.asphalt : null, asphaltMaterial);
            var road = surface == RoadSurface.Dirt ? Pick(style ? style.dirt : null, Pick(dirtRoadMaterial, asphalt)) : asphalt;
            var shoulder = Pick(style ? style.shoulder : null, shoulderMaterial);
            var line = style ? style.edgeLineMaterial : null;
            meshRenderer.sharedMaterials = chunk.bands != null
                ? System.Array.ConvertAll(chunk.bands, b => b == BandType.Gravel && shoulder ? shoulder : b == BandType.EdgeLine && line ? line : road)
                : new[] { road };
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            MarkStatic(go);
            WriteEdgeData(build.plan, chunk.mesh);
            if (definition.road.generateColliders) go.AddComponent<MeshCollider>().sharedMesh = chunk.mesh;
            owned.Add(chunk.mesh);
            build.vertexCount += chunk.mesh.vertexCount;
            for (int i = 0; i < chunk.mesh.subMeshCount; i++) build.triangleCount += (int)chunk.mesh.GetIndexCount(i) / 3;
            build.roadChunks.Add(go);
        }

        /// <summary>UV2 for the road shader: metres in from the nearest road edge (negative on the shoulder) and across from the true middle.</summary>
        static void WriteEdgeData(CombatPlan plan, Mesh mesh)
        {
            var uv0 = new List<Vector2>();
            mesh.GetUVs(0, uv0);
            var edge = new List<Vector2>(uv0.Count);
            var tidy = new List<Vector2>(uv0.Count);
            foreach (var uv in uv0)
            {
                var s = SeamBlend.Interpolate(plan, uv.y, out _);
                float lateral = uv.x;
                float inFromEdge = lateral >= 0f ? s.widthRight - lateral : s.widthLeft + lateral;
                edge.Add(new Vector2(inFromEdge, lateral - 0.5f * (s.widthRight - s.widthLeft)));
                tidy.Add(new Vector2(plan.Clean(uv.y), 0f));
            }
            mesh.SetUVs(2, edge);
            // UV3.x: how tidy the road is here (1 on a bridge): the shader leaves earth off it
            mesh.SetUVs(3, tidy);
        }

        // the stretches over a bridge (and a little past its ends), where the land under the road is meant to be low
        static List<(float from, float to)> BridgeSpans(CombatPlan plan)
        {
            var spans = new List<(float, float)>();
            foreach (var span in plan.pieces)
                if (span.piece == "bridge") spans.Add((span.from - 5f, span.to + 5f));
            return spans;
        }

        void BuildLand(CombatBuild build)
        {
            var plan = build.plan;
            if (!definition.terrain.enabled) return;
            var settings = LandSettings(plan);
            var land = build.land;
            if (land == null)
                using (BuildClock.Step("Land")) land = build.land = Land(plan, settings);
            build.sea = new CombatSea(plan, land.Origin, land.Size);
            if (build.sea.exists) plan.fallZones.Add(build.sea.Fall());
            // landmarks before the trees, so the scatter leaves them room (and no lake or other road under them)
            Landmarks.Place(build, definition.landmarks,
                p => NearOtherRoad(land, p) || InWater(build, p, land.GroundAt(p.x, p.y)));

            // nor on a bank's face: a stack of logs halfway up a rock wall
            var dressed = DressingPlanner.Plan(plan.line, plan.analysis, plan.sections, land, dressing, plan.ShoulderDepth, plan.seed,
                build.occupancy, p => NearOtherRoad(land, p) || land.SlopeAt(p.x, p.y) > 24f || InWater(build, p, land.GroundAt(p.x, p.y)));
            var dressingRoot = new GameObject("Dressing").transform;
            dressingRoot.SetParent(build.root, false);
            DressingPlanner.Build(dressingRoot, dressed);

            var biome = definition.biome;
            var rules = Rules(biome);
            // the edges' own things first (tree belts), so the biome's scatter leaves them room
            var things = new List<EdgeThing>();
            var random = CombatSeed.Random(plan.seed, "edge.things");
            foreach (var run in plan.edgeRuns)
                if (EdgeKinds.At(run.kind) is IEdgeScatter edge) edge.Scatter(plan, run, random, things);
            things.RemoveAll(t => NearOtherRoad(land, t.position) || InWater(build, t.position, land.GroundAt(t.position.x, t.position.y)));
            foreach (var t in things) build.occupancy.Add(t.position, 1.8f);

            List<ScatterInstance> scatter;
            using (BuildClock.Step("Scatter"))
                scatter = ScatterPlanner.Plan(plan.line, plan.analysis, land, rules, definition.terrain.seed ^ plan.seed, build.occupancy);
            // nothing grows under a lake
            // by the land under it, not the instance's height: a model whose pivot sits above its foot would pass
            scatter.RemoveAll(s => InWater(build, new Vector2(s.position.x, s.position.z), land.GroundAt(s.position.x, s.position.z)));
            int planted = scatter.Count; // the biome's own; the belts' trees come after them, with trunks of their own
            build.edgeTrees = AddEdgeTrees(build, rules, things, scatter, random);
            using (BuildClock.Step("Scatter colliders")) build.scatterColliders = AddScatterColliders(build, rules, scatter, planted);
            build.scatterCount = scatter.Count;

            var data = new TerrainData { name = "CombatGen_Terrain" };
            owned.Add(data);
            var layers = biome && biome.terrainLayers != null && biome.terrainLayers.Length >= 3
                         && System.Array.TrueForAll(biome.terrainLayers, l => l)
                ? biome.terrainLayers
                : definition.terrain.layers;
            using (BuildClock.Step("Terrain data")) land.Apply(data, layers);
            using (BuildClock.Step("Vegetation")) land.ApplyVegetation(data, biome, scatter, null, grassTufts);

            GameObject go;
            using (BuildClock.Step("Terrain object")) go = Terrain.CreateTerrainGameObject(data);
            go.name = TerrainName;
            go.transform.SetParent(build.root, false);
            go.transform.position = transform.TransformPoint(land.TerrainOrigin);
            build.terrain = go.GetComponent<Terrain>();
            if (terrainMaterial) build.terrain.materialTemplate = terrainMaterial;
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
                if (shader)
                {
                    build.terrain.materialTemplate = new Material(shader) { name = "CombatGen_Terrain_Fallback" };
                    owned.Add(build.terrain.materialTemplate);
                }
            }
            build.terrain.drawInstanced = true;
            build.terrain.treeDistance = 1500f;
            build.terrain.treeBillboardDistance = 180f;
            build.terrain.treeCrossFadeLength = 30f;
            build.terrain.detailObjectDistance = grassTufts.Length > 0 ? 88f : 120f;

            var bridgeRoot = new GameObject(BridgeRootName).transform;
            bridgeRoot.SetParent(build.root, false);
            foreach (var bridge in BridgeBuilder.Build(plan.line, plan.sections, land, settings, plan.ShoulderDepth))
            {
                var piece = new GameObject(bridge.mesh.name);
                piece.transform.SetParent(bridgeRoot, false);
                MarkStatic(piece);
                piece.AddComponent<MeshFilter>().sharedMesh = bridge.mesh;
                piece.AddComponent<MeshRenderer>().sharedMaterial = bridgeMaterial ? bridgeMaterial : asphaltMaterial;
                piece.AddComponent<MeshCollider>().sharedMesh = bridge.mesh;
                owned.Add(bridge.mesh);
            }
        }

        // a tree planted for one stretch of road may stand by another (between hairpin legs): not on its verge
        static bool NearOtherRoad(TrackTerrainBuilder land, Vector2 p)
        {
            var field = land.field;
            int res = field.resolution;
            int x = Mathf.Clamp(Mathf.RoundToInt((p.x - field.origin.x) / field.size.x * (res - 1)), 0, res - 1);
            int z = Mathf.Clamp(Mathf.RoundToInt((p.y - field.origin.y) / field.size.y * (res - 1)), 0, res - 1);
            var cell = field.At(x, z);
            return cell.segment >= 0 && cell.pastRoad < 4f;
        }

        static bool InWater(CombatBuild build, Vector2 p, float ground)
        {
            if (build.sea.Covers(p, ground)) return true;
            foreach (var basin in build.plan.basins)
            {
                if (basin.UnderWater(p, 2f) && ground < basin.waterLevel + 0.6f) return true;
                // a valley's floor stays open, so the valley reads as one
                if (basin.OnFloor(p)) return true;
            }
            return false;
        }

        const string WaterName = "Water";
        const int WaterRing = 64;

        /// <summary>Each lake's surface: a flat ellipse a little wider than its water, its edges under the bowl's rim.</summary>
        void BuildWater(CombatBuild build)
        {
            if (build.sea.exists) BuildSea(build);
            var water = definition.water ? definition.water : waterMaterial;
            if (!water) return;
            foreach (var basin in build.plan.basins)
            {
                if (basin.kind != BasinKind.Lake) continue;
                var reach = basin.WaterReach + Vector2.one * 4f;
                var across = basin.Across;
                var vertices = new Vector3[WaterRing + 1];
                var triangles = new int[WaterRing * 3];
                vertices[0] = new Vector3(basin.centre.x, basin.waterLevel, basin.centre.y);
                for (int k = 0; k < WaterRing; k++)
                {
                    float a = k * Mathf.PI * 2f / WaterRing;
                    var p = basin.centre + across * (Mathf.Cos(a) * reach.x) + basin.along * (Mathf.Sin(a) * reach.y);
                    vertices[k + 1] = new Vector3(p.x, basin.waterLevel, p.y);
                    triangles[k * 3] = 0;
                    triangles[k * 3 + 1] = (k + 1) % WaterRing + 1;
                    triangles[k * 3 + 2] = k + 1;
                }
                var mesh = new Mesh { name = "Lake", vertices = vertices, triangles = triangles };
                owned.Add(mesh);
                // the turn of the ring decides which side faces up
                if (Vector3.Cross(vertices[2] - vertices[0], vertices[1] - vertices[0]).y < 0f)
                    for (int k = 0; k < WaterRing; k++) (triangles[k * 3 + 1], triangles[k * 3 + 2]) = (triangles[k * 3 + 2], triangles[k * 3 + 1]);
                mesh.triangles = triangles;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var go = new GameObject(WaterName);
                go.transform.SetParent(build.root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var meshRenderer = go.AddComponent<MeshRenderer>();
                meshRenderer.sharedMaterial = water;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        void BuildSea(CombatBuild build)
        {
            foreach (var (mesh, material) in new[] { (build.sea.Surface(), definition.sea), (build.sea.Bed(), PropMaterial) })
            {
                owned.Add(mesh);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(build.root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var meshRenderer = go.AddComponent<MeshRenderer>();
                meshRenderer.sharedMaterial = material;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (!definition.seaBoat || definition.seaBoats <= 0) return;
            var boats = new GameObject("Boats").transform;
            boats.SetParent(build.root, false);
            foreach (var boat in VenuePlanner.PlanYachts(build.land, build.sea.level, definition.seaBoats, build.plan.seed))
            {
                var at = new Vector2(boat.pose.position.x, boat.pose.position.z);
                if (!build.sea.Covers(at, build.land.GroundAt(at.x, at.y))) continue;
                var made = Instantiate(definition.seaBoat, boats);
                made.name = definition.seaBoat.name;
                made.transform.SetLocalPositionAndRotation(boat.pose.position, boat.pose.rotation * definition.seaBoat.transform.localRotation);
            }
        }

        // how tall a rule's thing stands at its largest (m): only real trees make a belt (a cactus or a bush does not)
        static float Tall(ScatterRule rule)
        {
            float top = 0f;
            foreach (var filter in rule.prefab.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh)
                    top = Mathf.Max(top, filter.sharedMesh.bounds.max.y * filter.transform.lossyScale.y + filter.transform.position.y);
            return top * rule.scale.y;
        }

        const string EdgeTreesName = "EdgeTrees";
        const int CollidersPerHolder = 64;
        /// <summary>A tree's trunk collider radius at scale 1 (m), for models a tree tall at scale 1 (the trees' trunks stand on their pivots, ThemeKit).</summary>
        const float TrunkRadius = 0.4f;
        /// <summary>A trunk is at most this share of the tree's height across (radius), for models a unit tall scaled up.</summary>
        const float TrunkShare = 0.035f;
        const float TrunkMin = 0.15f, TrunkMax = 0.55f;

        // as thick as a trunk of this size: a palm's slim stem must not stand in a fat invisible post
        static float TrunkRadiusFor(ScatterRule rule, float scale, float heightScale)
        {
            float tall = Tall(rule) / Mathf.Max(0.01f, rule.scale.y) * heightScale;
            return Mathf.Clamp(Mathf.Min(TrunkRadius * scale, TrunkShare * tall), TrunkMin, TrunkMax);
        }

        const string ScatterCollidersName = "ScatterColliders";
        /// <summary>The biome's trees and rocks get colliders this far past the road's edge (m): what a car off the road can reach.</summary>
        const float ColliderReach = 50f;
        /// <summary>A kind standing this tall at its largest (m) is solid (trees, a saguaro); smaller ones (bushes, ferns) are driven through.</summary>
        const float SolidTall = 4f;
        /// <summary>And this one is at least this tall (m), so a young one barely up stays soft too.</summary>
        const float SolidMin = 2.5f;
        /// <summary>A rock shows at least this much above the ground (m) to get a collider: one barely out of the grass is driven over.</summary>
        const float RockMinShowing = 0.5f;
        /// <summary>A rock's box covers this much of its footprint, so its corners stay inside the stone.</summary>
        const float RockFill = 0.7f;

        /// <summary>Colliders for the biome's trees and rocks within <see cref="ColliderReach"/> of the road: trunk for a tree, upright box for a rock; bushes and grass stay soft.</summary>
        int AddScatterColliders(CombatBuild build, List<ScatterRule> rules, List<ScatterInstance> scatter, int count)
        {
            var land = build.land;
            var field = land.field;
            int res = field.resolution;
            var root = new GameObject(ScatterCollidersName).transform;
            root.SetParent(build.root, false);
            MarkStatic(root.gameObject);
            var tall = new float[rules.Count];
            var tree = new bool[rules.Count];
            for (int r = 0; r < rules.Count; r++)
            {
                if (rules[r] == null || !rules[r].prefab) continue;
                tall[r] = Tall(rules[r]);
                tree[r] = rules[r].bury <= 0f && tall[r] >= SolidTall;
            }
            GameObject holder = null;
            int trunks = 0, rocks = 0;
            for (int k = 0; k < count; k++)
            {
                var s = scatter[k];
                if (s.rule < 0 || s.rule >= rules.Count || rules[s.rule] == null || !rules[s.rule].prefab) continue;
                var rule = rules[s.rule];
                bool rock = rule.bury > 0f;
                if (!tree[s.rule] && !rock) continue;
                int x = Mathf.Clamp(Mathf.RoundToInt((s.position.x - field.origin.x) / field.size.x * (res - 1)), 0, res - 1);
                int z = Mathf.Clamp(Mathf.RoundToInt((s.position.z - field.origin.y) / field.size.y * (res - 1)), 0, res - 1);
                var cell = field.At(x, z);
                if (cell.segment < 0 || cell.pastRoad > ColliderReach) continue;
                float heightScale = s.heightScale > 0f ? s.heightScale : s.scale;
                float ground = land.GroundAt(s.position.x, s.position.z);
                if (tree[s.rule])
                {
                    if (tall[s.rule] / Mathf.Max(0.01f, rule.scale.y) * heightScale < SolidMin) continue;
                    if (trunks % CollidersPerHolder == 0)
                    {
                        holder = new GameObject($"Trunks_{trunks / CollidersPerHolder:000}");
                        holder.transform.SetParent(root, false);
                        MarkStatic(holder);
                    }
                    float height = Mathf.Clamp(tall[s.rule] / Mathf.Max(0.01f, rule.scale.y) * heightScale, 2f, 8f);
                    var trunk = holder.AddComponent<CapsuleCollider>();
                    trunk.direction = 1;
                    trunk.radius = TrunkRadiusFor(rule, s.scale, heightScale);
                    trunk.height = height;
                    trunk.center = new Vector3(s.position.x, ground + height * 0.5f - 0.2f, s.position.z);
                    trunks++;
                    continue;
                }
                var bounds = ModelBounds(rule.prefab);
                if (bounds.size == Vector3.zero) continue;
                var size = Vector3.Scale(bounds.size, new Vector3(s.scale, heightScale, s.scale));
                float top = s.position.y + bounds.max.y * heightScale;
                if (top - ground < RockMinShowing) continue;
                var go = new GameObject($"Rock_{rocks:000}");
                go.transform.SetParent(root, false);
                go.transform.SetLocalPositionAndRotation(new Vector3(s.position.x, 0f, s.position.z), Quaternion.Euler(0f, s.yaw * Mathf.Rad2Deg, 0f));
                MarkStatic(go);
                float bottom = ground - 1f;
                var box = go.AddComponent<BoxCollider>();
                var centre = new Vector3(bounds.center.x * s.scale, 0f, bounds.center.z * s.scale);
                box.center = new Vector3(centre.x, 0.5f * (top + bottom), centre.z);
                box.size = new Vector3(size.x * RockFill, top - bottom, size.z * RockFill);
                rocks++;
            }
            return trunks + rocks;
        }

        // a prefab's models' bounds, in its own space, from the mesh bounds (no Read/Write needed)
        static Bounds ModelBounds(GameObject prefab)
        {
            bool any = false;
            var bounds = new Bounds();
            var toRoot = prefab.transform.worldToLocalMatrix;
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh) continue;
                var matrix = toRoot * filter.transform.localToWorldMatrix;
                var b = filter.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var p = matrix.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents,
                        new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f)));
                    if (!any) bounds = new Bounds(p, Vector3.zero);
                    else bounds.Encapsulate(p);
                    any = true;
                }
            }
            return bounds;
        }

        /// <summary>The belts' trees as terrain trees of the biome's tree kinds, each with a round collider for its trunk.</summary>
        int AddEdgeTrees(CombatBuild build, List<ScatterRule> rules, List<EdgeThing> things, List<ScatterInstance> scatter,
            System.Random random)
        {
            var trees = new List<int>();
            for (int r = 0; r < rules.Count; r++)
                if (rules[r] != null && rules[r].prefab && rules[r].bury <= 0f && Tall(rules[r]) >= 7f) trees.Add(r);
            if (trees.Count == 0 || things.Count == 0) return 0;

            var holderRoot = new GameObject(EdgeTreesName).transform;
            holderRoot.SetParent(build.root, false);
            GameObject holder = null;
            for (int k = 0; k < things.Count; k++)
            {
                var t = things[k];
                int rule = trees[random.Next(trees.Count)];
                float scale = random.Range(rules[rule].scale.x, rules[rule].scale.y) * 0.9f;
                float ground = build.land.GroundAt(t.position.x, t.position.y);
                scatter.Add(new ScatterInstance
                {
                    rule = rule,
                    position = new Vector3(t.position.x, ground - 0.1f, t.position.y),
                    yaw = random.Range(0f, Mathf.PI * 2f),
                    scale = scale,
                    heightScale = scale * random.Range(0.9f, 1.15f),
                });
                if (k % CollidersPerHolder == 0)
                {
                    holder = new GameObject($"Trunks_{k / CollidersPerHolder:000}");
                    holder.transform.SetParent(holderRoot, false);
                    MarkStatic(holder);
                }
                var trunk = holder.AddComponent<CapsuleCollider>();
                trunk.direction = 1;
                // as thick as a trunk of this size, not the belt's spacing: a palm's slim stem stood in a fat invisible post
                trunk.radius = Mathf.Min(t.radius, TrunkRadiusFor(rules[rule], scale, scale));
                trunk.height = 8f;
                trunk.center = new Vector3(t.position.x, ground + 3.8f, t.position.y);
            }
            return things.Count;
        }

        // the biome's rules, but no nearer the shoulder than the clearance (TrackGen keeps them well back from barriers)
        List<ScatterRule> Rules(TrackBiome biome)
        {
            var rules = new List<ScatterRule>();
            if (!biome || biome.scatter == null) return rules;
            var fields = typeof(ScatterRule).GetFields();
            foreach (var rule in biome.scatter)
            {
                if (rule == null)
                {
                    rules.Add(null);
                    continue;
                }
                var copy = new ScatterRule();
                foreach (var field in fields) field.SetValue(copy, field.GetValue(rule));
                copy.minBeyondBarrier = definition.scatterClearance;
                // a terrain tree only turns about the vertical: stones keep to gentle ground, well sunk
                if (copy.bury > 0f)
                {
                    copy.maxSlope = Mathf.Min(copy.maxSlope, definition.stoneMaxSlope);
                    copy.bury = Mathf.Max(copy.bury, 0.4f);
                }
                // combat roads have no corners to see out of; cover belongs to the pieces
                copy.keepOutOfSightlines = false;
                rules.Add(copy);
            }
            return rules;
        }

        // what the last build made; shared assets (prefab meshes, Unity's cube) never go in
        readonly List<Object> owned = new();

        public void Clear()
        {
            var old = transform.Find(GeneratedRootName);
            if (owned.Count > 0)
            {
                foreach (var o in owned)
                    if (o) Remove(o);
                owned.Clear();
            }
#if UNITY_EDITOR
            // after a script reload the list is gone: in the editor, anything not saved as an asset was made by a build
            else if (old)
            {
                foreach (var filter in old.GetComponentsInChildren<MeshFilter>(true)) RemoveUnsaved(filter.sharedMesh);
                foreach (var meshCollider in old.GetComponentsInChildren<MeshCollider>(true)) RemoveUnsaved(meshCollider.sharedMesh);
                foreach (var terrain in old.GetComponentsInChildren<Terrain>(true))
                {
                    RemoveUnsaved(terrain.terrainData);
                    if (terrain.materialTemplate && terrain.materialTemplate != terrainMaterial) RemoveUnsaved(terrain.materialTemplate);
                }
            }
#endif
            if (old) Remove(old.gameObject);
        }

#if UNITY_EDITOR
        static void RemoveUnsaved(Object o)
        {
            if (o && !UnityEditor.EditorUtility.IsPersistent(o)) Remove(o);
        }
#endif

        static void Remove(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        static Material Pick(Material preferred, Material fallback) => preferred ? preferred : fallback;

        static void MarkStatic(GameObject go)
        {
#if UNITY_EDITOR
            UnityEditor.GameObjectUtility.SetStaticEditorFlags(go,
                UnityEditor.StaticEditorFlags.BatchingStatic | UnityEditor.StaticEditorFlags.OccludeeStatic);
#endif
        }
    }
}

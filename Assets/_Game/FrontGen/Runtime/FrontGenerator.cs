using System.Collections.Generic;
using CarParty.Fx;
using CarParty.Impact;
using CarParty.Modes;
using CarParty.Surfaces;
using CarParty.TrackGen;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.FrontGen
{
    /// <summary>Builds a minefield map from a <see cref="FrontDefinition"/> as its scene loads (every machine alike, from the seed): land, the line round the strip, growth, landmarks, gates and light. The scene keeps only this component.</summary>
    [ExecuteAlways]
    public class FrontGenerator : MonoBehaviour
    {
        public const string GeneratedRootName = "Generated";
        const int PaintTexels = 1024;

        [SerializeField] FrontDefinition definition;

        public FrontDefinition Definition
        {
            get => definition;
            set => definition = value;
        }

        public FrontPlan Plan { get; private set; }
        public Transform Root { get; private set; }
        public double Milliseconds { get; private set; }
        public int Scattered { get; private set; }

        readonly List<Object> owned = new();

        void Awake()
        {
            if (Application.isPlaying) Generate();
        }

#if UNITY_EDITOR
        void OnEnable()
        {
            if (Application.isPlaying) return;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this && isActiveAndEnabled && !Application.isPlaying && !UnityEditor.BuildPipeline.isBuildingPlayer
                    && definition && !transform.Find(GeneratedRootName))
                    Generate();
            };
        }
#endif

        void OnDestroy() => Clear();

        public void Generate()
        {
            Clear();
            if (!definition || !definition.theme) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            FrontPlan plan;
            using (BuildClock.Step("Front plan")) plan = Plan = MapAhead.Take<FrontPlan>(definition) ?? Work(definition);
            Root = new GameObject(GeneratedRootName).transform;
            Root.SetParent(transform, false);

            var occupancy = new Occupancy();
            foreach (var l in plan.landmarks) occupancy.Add(l.position, l.what.room);
            foreach (var (middle, radius, _) in plan.holes) occupancy.Add(middle, radius);

            FrontBorder border;
            using (BuildClock.Step("Front line")) border = BuildBorder(plan);
            var stores = PlanStores(plan, occupancy);
            Terrain land, planted;
            using (BuildClock.Step("Front land")) land = BuildLand(plan, border, occupancy, out planted);
            using (BuildClock.Step("Front landmarks")) PlaceThings(plan, stores);
            Physics.SyncTransforms();
            BuildGates(plan, land);
            Light(definition.theme.light);
            Root.gameObject.AddComponent<MineFront>().Set(definition.lane, land, planted, plan.Beyond, definition.theme.trail, definition.theme.dust);
            DriveSurfaces.Forget();

            if (!Application.isPlaying)
                foreach (var t in Root.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags |= HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            Milliseconds = watch.Elapsed.TotalMilliseconds;
        }

        public static FrontPlan Work(FrontDefinition definition)
        {
            var plan = new FrontPlan(definition);
            plan.BuildLand();
            return plan;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void OfferToWorkAhead() => Core.MapPrep.Add(d => d is FrontDefinition front && front.theme ? MapAhead.Start(front, () => Work(front)) : null);

        // ---- the land

        Terrain BuildLand(FrontPlan plan, FrontBorder border, Occupancy occupancy, out Terrain planted)
        {
            var theme = definition.theme;
            int res = plan.resolution;
            // room below for craters, above for their rims
            float bottom = plan.lowest - 4f, range = plan.highest - plan.lowest + 6f;
            var data = new TerrainData { name = "Front_Terrain" };
            owned.Add(data);
            data.heightmapResolution = res;
            data.size = new Vector3(plan.size.x, range, plan.size.y);
            var heights = new float[res, res];
            Rows.Each(res, z =>
            {
                for (int x = 0; x < res; x++) heights[z, x] = (plan.heights[z, x] - bottom) / range;
            });
            data.SetHeights(0, 0, heights);

            // the land's shader reads the paint alone; the layers only make room for four of them
            var layers = new TerrainLayer[4];
            for (int i = 0; i < layers.Length; i++)
            {
                layers[i] = new TerrainLayer { name = "Front_" + i };
                owned.Add(layers[i]);
            }
            data.terrainLayers = layers;
            data.alphamapResolution = PaintTexels;
            var paint = plan.Paint(PaintTexels);
            data.SetAlphamaps(0, 0, paint);

            // trees, rocks and grass stand on a copy of the land that is never drawn or dug: one hole in a terrain has it set up all it carries anew
            var woods = new TerrainData { name = "Front_Woods", heightmapResolution = res };
            owned.Add(woods);
            woods.size = data.size;
            woods.SetHeights(0, 0, heights);
            Vegetation(plan, border, occupancy, woods, bottom, range, paint);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Ground";
            go.transform.SetParent(Root, false);
            go.transform.localPosition = new Vector3(-plan.size.x * 0.5f, bottom, -plan.size.y * 0.5f);
            var terrain = go.GetComponent<Terrain>();
            if (theme.land) terrain.materialTemplate = theme.land;
            terrain.drawInstanced = true;
            var stand = new GameObject("Woods").AddComponent<Terrain>();
            stand.transform.SetParent(go.transform, false);
            stand.terrainData = woods;
            stand.drawHeightmap = false;
            stand.allowAutoConnect = false;
            if (theme.land) stand.materialTemplate = theme.land;
            stand.treeDistance = 1500f;
            stand.treeBillboardDistance = 180f;
            stand.treeCrossFadeLength = 30f;
            stand.detailObjectDistance = 110f;
            planted = stand;
            if (theme.surface) DriveSurfaceTag.Set(go, theme.surface);
            return terrain;
        }

        void Vegetation(FrontPlan plan, FrontBorder border, Occupancy occupancy, TerrainData woods, float bottom, float range, float[,,] paint)
        {
            var theme = definition.theme;
            var rules = theme.biome ? theme.biome.scatter : new List<ScatterRule>();
            var scatter = FrontScatter.Plan(plan, rules, occupancy);
            Scattered = scatter.Count + border.rocks.Count;
            var prototypes = new List<TreePrototype>();
            var kindOf = new Dictionary<int, int>();
            for (int r = 0; r < rules.Count; r++)
            {
                if (rules[r] == null || !rules[r].prefab) continue;
                kindOf[r] = prototypes.Count;
                prototypes.Add(new TreePrototype { prefab = rules[r].prefab });
            }
            int firstRock = prototypes.Count;
            var feet = new List<ScatterPlanner.Footprint>();
            foreach (var rock in theme.rocks)
            {
                prototypes.Add(new TreePrototype { prefab = rock });
                feet.Add(ScatterPlanner.Footprint.Of(rock));
            }
            woods.treePrototypes = prototypes.ToArray();

            var trees = new List<TreeInstance>(Scattered);
            foreach (var s in scatter) Plant(kindOf[s.rule], s.position, s.yaw, s.scale, s.heightScale);
            var random = plan.Random(7);
            if (feet.Count > 0)
                foreach (var (at, size) in border.rocks)
                {
                    int kind = random.Next(feet.Count);
                    float scale = size * 0.5f / Mathf.Max(0.05f, feet[kind].radius), tall = scale * FrontPlan.Next(random, 1f, 1.5f);
                    float y = plan.HeightAt(at.x, at.y) - feet[kind].Sink(scale, tall, 0.2f, plan.SlopeAt(at.x, at.y));
                    Plant(firstRock + kind, new Vector3(at.x, y, at.y), FrontPlan.Next(random, 0f, Mathf.PI * 2f), scale, tall);
                }
            woods.SetTreeInstances(trees.ToArray(), false);

            var biome = theme.biome;
            if (!biome || !biome.grassTexture || biome.grassDensity <= 0) return;
            int cells = plan.resolution - 1;
            woods.SetDetailResolution(cells, 32);
            woods.SetDetailScatterMode(DetailScatterMode.InstanceCountMode); // counts, not a share of the ground
            woods.detailPrototypes = new[] { Blades(0.4f, 0.8f, 0.12f, 0.26f), Blades(0.5f, 1.1f, 0.32f, 0.75f) };
            var low = new int[cells, cells];
            var high = new int[cells, cells];
            float px = FrontPlan.Next(random, 0f, 5000f), pz = FrontPlan.Next(random, 0f, 5000f), density = biome.grassDensity, patchy = biome.grassPatchiness;
            Rows.Each(cells, z =>
            {
                for (int x = 0; x < cells; x++)
                {
                    int u = Mathf.Min(PaintTexels - 1, x * PaintTexels / cells), v = Mathf.Min(PaintTexels - 1, z * PaintTexels / cells);
                    if (paint[v, u, 0] < 0.75f || paint[v, u, 3] > 0.3f) continue;
                    var p = plan.PointOf(x, z);
                    float d = plan.Beyond(p.x, p.y);
                    if (d > -1f && d < 2.2f) continue; // the line's pieces stand here
                    if (d < 0f)
                    {
                        low[z, x] = Mathf.Max(1, Mathf.RoundToInt(density * 0.5f));
                        continue;
                    }
                    if (d > 210f || !occupancy.Free(p, 0.3f)) continue;
                    float n = Mathf.PerlinNoise(p.x / 48f + px, p.y / 48f + pz);
                    if (n >= patchy) high[z, x] = Mathf.RoundToInt(density * Mathf.InverseLerp(patchy, 1f, n) + 1f);
                    else low[z, x] = Mathf.RoundToInt(density * 0.4f);
                }
            });
            woods.SetDetailLayer(0, 0, 0, low);
            woods.SetDetailLayer(0, 0, 1, high);

            void Plant(int kind, Vector3 at, float yaw, float scale, float tall) => trees.Add(new TreeInstance
            {
                prototypeIndex = kind,
                position = new Vector3(at.x / plan.size.x + 0.5f, (at.y - bottom) / range, at.z / plan.size.y + 0.5f),
                widthScale = scale, heightScale = tall > 0f ? tall : scale, rotation = yaw, color = Color.white, lightmapColor = Color.white,
            });

            DetailPrototype Blades(float thin, float wide, float lowest, float tallest) => new()
            {
                prototypeTexture = biome.grassTexture, renderMode = DetailRenderMode.GrassBillboard,
                healthyColor = biome.grassHealthy, dryColor = biome.grassDry,
                minWidth = thin, maxWidth = wide, minHeight = lowest, maxHeight = tallest, noiseSpread = 0.4f,
            };
        }

        // ---- the line

        FrontBorder BuildBorder(FrontPlan plan)
        {
            var border = new FrontBorder(plan);
            var theme = definition.theme;
            var parent = new GameObject("Line").transform;
            parent.SetParent(Root, false);
            for (int i = 0; i < border.pieces.Count; i++)
            {
                var piece = border.pieces[i];
                var go = new GameObject($"Line_{i:00}");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = piece.middle;
                var near = Show(piece.near, "Near", ShadowCastingMode.On);
                var far = Show(piece.far, "Far", ShadowCastingMode.Off);
                var lod = go.AddComponent<LODGroup>();
                lod.fadeMode = LODFadeMode.None;
                // by its length: near up to about 65 m from its middle, gone past about 700
                lod.SetLODs(new[] { new LOD(0.55f, new[] { near }), new LOD(0.05f, new[] { far }) });
                lod.RecalculateBounds();

                Renderer Show(FrontSketch sketch, string name, ShadowCastingMode shadows)
                {
                    var paints = new List<FrontPaint>();
                    var mesh = sketch.Make(go.name + name, paints);
                    owned.Add(mesh);
                    var child = new GameObject(name);
                    child.transform.SetParent(go.transform, false);
                    child.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = child.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = paints.ConvertAll(Material).ToArray();
                    renderer.shadowCastingMode = shadows;
                    return renderer;
                }
            }

            var wall = new GameObject("Barrier");
            wall.transform.SetParent(Root, false);
            var barrier = FrontBorder.Barrier(plan);
            owned.Add(barrier);
            var slide = new PhysicsMaterial("FrontBarrier") { dynamicFriction = 0.15f, staticFriction = 0.15f, frictionCombine = PhysicsMaterialCombine.Minimum };
            owned.Add(slide);
            var wallCollider = wall.AddComponent<MeshCollider>();
            wallCollider.sharedMesh = barrier;
            wallCollider.sharedMaterial = slide;
            ImpactSurfaceTag.Set(wall, ImpactSurface.Wood);
            return border;

            Material Material(FrontPaint paint) => paint switch
            {
                FrontPaint.Sandbag => theme.sandbag,
                FrontPaint.SandbagAlt => theme.sandbagAlt,
                FrontPaint.Timber => theme.timber,
                FrontPaint.TimberDark => theme.timberDark,
                FrontPaint.Steel => theme.steel,
                _ => theme.wire,
            };
        }

        // ---- things

        List<(GameObject prefab, Vector2 at, float yaw)> PlanStores(FrontPlan plan, Occupancy occupancy)
        {
            var result = new List<(GameObject, Vector2, float)>();
            var theme = definition.theme;
            var kinds = theme.stores.FindAll(s => s);
            if (kinds.Count == 0) return result;
            var random = plan.Random(8);
            for (int heap = 0, attempt = 0; heap < theme.storeHeaps && attempt < theme.storeHeaps * 8; attempt++)
            {
                var at = plan.LineAt(FrontPlan.Next(random, 0f, plan.Length));
                var middle = at.position + at.outward * FrontPlan.Next(random, 8.5f, 13f);
                if (plan.SlopeAt(middle.x, middle.y) > 16f || !occupancy.Free(middle, 2.4f)) continue;
                occupancy.Add(middle, 2.4f);
                heap++;
                float yaw = Mathf.Atan2(at.outward.x, at.outward.y) * Mathf.Rad2Deg;
                int count = random.Next(2, 5);
                for (int i = 0; i < count; i++)
                {
                    float a = (i + (float)random.NextDouble() * 0.5f) / count * Mathf.PI * 2f;
                    result.Add((kinds[random.Next(kinds.Count)], middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.35f, yaw + FrontPlan.Next(random, -25f, 25f) + random.Next(4) * 90f));
                }
            }
            return result;
        }

        void PlaceThings(FrontPlan plan, List<(GameObject prefab, Vector2 at, float yaw)> stores)
        {
            var parent = new GameObject("Things").transform;
            parent.SetParent(Root, false);
            foreach (var l in plan.landmarks) Stand(l.what.prefab, l.position, l.yaw, l.what.scale, l.what.bury, 0.02f);
            foreach (var (prefab, at, yaw) in stores) Stand(prefab, at, yaw, 1f, 0f, 0.012f);

            void Stand(GameObject prefab, Vector2 at, float yaw, float scale, float bury, float gone)
            {
                var foot = ScatterPlanner.Footprint.Of(prefab);
                // on the lowest ground under it, so no corner hangs in the air
                float r = Mathf.Min(foot.radius * scale * 0.6f, 5f), y = plan.HeightAt(at.x, at.y);
                for (int k = 0; k < 4; k++) y = Mathf.Min(y, plan.HeightAt(at.x + (k < 2 ? r : -r), at.y + (k % 2 == 0 ? r : -r)));
                var go = Instantiate(prefab, parent);
                go.name = prefab.name;
                go.transform.localPosition = new Vector3(at.x, y - (foot.bottom + bury * foot.height) * scale, at.y);
                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
                go.transform.localScale = prefab.transform.localScale * scale;
                if (go.GetComponentInChildren<LODGroup>()) return;
                var renderers = go.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) return;
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(gone, renderers) });
                lod.RecalculateBounds();
            }
        }

        void BuildGates(FrontPlan plan, Terrain land)
        {
            var lane = definition.lane;
            var gates = new GameObject("Gates").transform;
            gates.SetParent(Root, false);
            float half = lane.HalfWidth + definition.verge * 0.5f;
            foreach (float z in new[] { -lane.HalfLength, lane.HalfLength })
            {
                bool start = z < 0f;
                var middle = new Vector3(0f, plan.HeightAt(0f, z), z);
                PartyGate.Chequered(gates, start ? "StartGate" : "FinishGate", gates.TransformPoint(middle), transform.rotation, half);
                foreach (int side in new[] { -1, 1 })
                {
                    var post = new GameObject("GatePost");
                    post.transform.SetParent(gates, false);
                    post.transform.localPosition = middle + new Vector3(side * half, 2.5f, 0f);
                    post.AddComponent<BoxCollider>().size = new Vector3(0.45f, 7f, 0.45f);
                    ImpactSurfaceTag.Set(post, ImpactSurface.MetalBarrier);
                }
                var line = new GameObject(start ? "StartLine" : "FinishLine").transform;
                line.SetParent(gates, false);
                line.localPosition = middle;
                var grid = new List<Transform>();
                for (int i = 0; start && i < lane.columns; i++)
                {
                    var slot = new GameObject("Slot").transform;
                    slot.SetParent(line, false);
                    float x = (i + 0.5f) * lane.cell - lane.HalfWidth;
                    slot.localPosition = new Vector3(x, plan.HeightAt(x, z - 8f) - middle.y, -8f);
                    grid.Add(slot);
                }
                RaceGateKit.StartPaint(line, line, half - 0.3f, half - 0.3f, grid, onEarth: true);
            }
            foreach (var filter in gates.GetComponentsInChildren<MeshFilter>()) owned.Add(filter.sharedMesh);
        }

        void Light(FrontTheme.Light light)
        {
            var air = Root.gameObject.AddComponent<DriftAtmosphere>();
            air.Configure(light.sunAngles, light.sunColour, light.sunIntensity, light.fogColour, light.fogDensity, light.skyColour,
                light.ambientSky, light.ambientEquator, light.ambientGround, 1f);
            air.Sky((SkyStyle)light.skyStyle).ClearToSky();
        }

        // ---- away again

        public void Clear()
        {
            Plan = null;
            var old = transform.Find(GeneratedRootName);
#if UNITY_EDITOR
            // after a script reload the list is gone: whatever is no asset was made by a build
            if (old && owned.Count == 0)
            {
                foreach (var filter in old.GetComponentsInChildren<MeshFilter>(true)) Unsaved(filter.sharedMesh);
                foreach (var wall in old.GetComponentsInChildren<MeshCollider>(true)) Unsaved(wall.sharedMesh);
                foreach (var terrain in old.GetComponentsInChildren<Terrain>(true)) Unsaved(terrain.terrainData);
            }
            void Unsaved(Object o)
            {
                if (o && !UnityEditor.AssetDatabase.Contains(o)) owned.Add(o);
            }
#endif
            if (old) Remove(old.gameObject);
            foreach (var o in owned) if (o) Remove(o);
            owned.Clear();
        }

        static void Remove(Object what)
        {
            if (Application.isPlaying) Destroy(what);
            else DestroyImmediate(what);
        }
    }
}

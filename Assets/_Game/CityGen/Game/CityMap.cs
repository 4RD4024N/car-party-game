using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Impact;
using CarParty.Modes;
using CarParty.Surfaces;
using CarParty.TrackGen;
using Unity.Jobs;
using UnityEngine;

namespace CarParty.Cities.Game
{
    /// <summary>Builds a <see cref="CityDefinition"/> under this object when the scene loads; the scene keeps only the definition. In the editor it shows a preview that is never saved.</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-500)]
    public class CityMap : MonoBehaviour
    {
        public const string RootName = "Generated";
        const float WaterLevel = -1.4f;

        [SerializeField] CityDefinition definition;

        readonly List<Object> owned = new();

        public CityDefinition Definition
        {
            get => definition;
            set => definition = value;
        }

        public CityPlan Plan { get; private set; }

        /// <summary>Hırsız Polis' places, when they were worked out along with the city; else null.</summary>
        public CityCopsPlan Cops { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void OfferToWorkAhead() => Core.MapPrep.Add(d =>
        {
            if (d is not CityDefinition city || !city.skeleton || !city.kit) return null;
            var clump = CityWork.Clump.Of(city.kit);
            return MapAhead.Start(city, () => CityWork.Make(city, clump, false, true));
        });

        void Awake()
        {
            if (Application.isPlaying) Build();
        }

#if UNITY_EDITOR
        void OnEnable()
        {
            if (Application.isPlaying) return;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this && isActiveAndEnabled && !Application.isPlaying && !UnityEditor.BuildPipeline.isBuildingPlayer && !transform.Find(RootName)) Build();
            };
        }
#endif

        void OnDestroy() => Clear();

        public void Clear()
        {
            var old = transform.Find(RootName);
            if (old) Fx.MapCulling.Remove(old.gameObject);
            if (old) Remove(old.gameObject);
            foreach (var mesh in owned)
                if (mesh) Remove(mesh);
            owned.Clear();
        }

        public CityPlan Build()
        {
            Clear();
            if (!definition || !definition.skeleton || !definition.kit) return null;
            // the long check is for the editor: a seed in the game has been through it
            CityWork work;
            using (BuildClock.Step("City plan"))
                work = MapAhead.Take<CityWork>(definition) ?? CityWork.Make(definition, CityWork.Clump.Of(definition.kit), !Application.isPlaying, false);
            Plan = work.plan;
            Cops = work.cops;
            foreach (var problem in Plan.problems) Debug.LogWarning($"[City] {definition.displayName}: {problem}", this);

            var root = Child(transform, RootName);
            using (BuildClock.Step("City ground")) Ground(Child(root, "Ground"), work);
            using (BuildClock.Step("City buildings")) Buildings(Child(root, "Buildings"));
            using (BuildClock.Step("City edges")) Edges(Child(root, "Edges"));
            using (BuildClock.Step("City props")) Props(Child(root, "Props"));
            using (BuildClock.Step("City parkedcars")) Parked(Child(root, "ParkedCars"));
            // what cars knock loose or shove, on every machine alike; put back at each round's countdown
            root.gameObject.AddComponent<CitySweep>();
            Fx.MapCulling.Add(root.gameObject, root.GetComponentsInChildren<MeshRenderer>());
            if (Application.isPlaying)
            {
                // houses and garden edges never move: drawn in a few batches by material (palette, windows)
                StaticBatchingUtility.Combine(root.Find("Edges").gameObject);
                var buildings = root.Find("Buildings");
                // only meshes kept readable (the kit's houses); a roof unit straight from its model file is drawn as it is
                var houses = buildings.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh && f.sharedMesh.isReadable).Select(f => f.gameObject).ToArray();
                if (houses.Length > 0) StaticBatchingUtility.Combine(houses, buildings.gameObject);
            }
            else
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags |= HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            DriveSurfaces.Forget();
            return Plan;
        }

        struct Cook : IJobParallelFor
        {
            [Unity.Collections.ReadOnly] public Unity.Collections.NativeArray<EntityId> meshes;
            public void Execute(int i) => Physics.BakeMesh(meshes[i], false);
        }

        static Vector3 V3(Vector2 p, float y = 0f) => new(p.x, y, p.y);

        Vector3 On(Vector2 p, float lift = 0f) => new(p.x, Plan.Height(p) + lift, p.y);

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        void Ground(Transform parent, CityWork work)
        {
            var meshes = work.pieces.ConvertAll(p => p.Make());
            owned.AddRange(meshes);
            // what cars drive on, cooked side by side; given to its collider below it is only picked up
            var solid = new List<int>();
            for (int i = 0; i < meshes.Count; i++)
                if (work.pieces[i].collider) solid.Add(i);
            using (var baked = new Unity.Collections.NativeArray<EntityId>(solid.ConvertAll(i => meshes[i].GetEntityId()).ToArray(), Unity.Collections.Allocator.TempJob))
                new Cook { meshes = baked }.Schedule(baked.Length, 1).Complete();

            for (int i = 0; i < meshes.Count; i++)
            {
                var (piece, mesh) = (work.pieces[i], meshes[i]);
                var go = Child(parent, piece.name).gameObject;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = piece.look == CityLook.Ways && definition.kit.ways ? definition.kit.ways : piece.look is CityLook.Setts or CityLook.Ways && definition.kit.setts ? definition.kit.setts : piece.look == CityLook.Earth && definition.kit.earth ? definition.kit.earth
                    : piece.look == CityLook.Site && definition.kit.site ? definition.kit.site : definition.kit.palette;
                renderer.enabled = !piece.unseen;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (!piece.collider) continue;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                Tag(go, piece.ground);
                if (work.grass[i] != null) GrassOn(go.transform, work.grass[i]);
            }
            if (!definition.kit.water) return;
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Sea";
            Remove(water.GetComponent<Collider>());
            water.transform.SetParent(parent, false);
            water.transform.localPosition = Vector3.up * WaterLevel;
            water.transform.localScale = new Vector3(160f, 1f, 160f);
            var sea = water.GetComponent<MeshRenderer>();
            sea.sharedMaterial = definition.kit.water;
            sea.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A piece's grass; none drawn beyond about 45 m. Only for the eye: no box.</summary>
        void GrassOn(Transform ground, CityWork.Grass grass)
        {
            var vertices = grass.vertices;
            var clumps = new Mesh { name = "CityGrass", indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            clumps.SetVertices(vertices);
            clumps.SetNormals(grass.normals);
            if (grass.uvs.Count == vertices.Count) clumps.SetUVs(0, grass.uvs);
            if (grass.colours.Count == vertices.Count) clumps.SetColors(grass.colours);
            clumps.SetTriangles(grass.triangles, 0);
            clumps.RecalculateBounds();
            owned.Add(clumps);
            var go = Child(ground, "Grass").gameObject;
            go.AddComponent<MeshFilter>().sharedMesh = clumps;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = definition.kit.grassMaterials[0];
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // measured to the patch's middle: about 45 m past its edge
            float across = Mathf.Max(clumps.bounds.size.x, clumps.bounds.size.z);
            Until(go, 45f + across * 0.5f, across);
        }

        static void Tag(GameObject go, CityGround ground)
        {
            string name = ground switch { CityGround.Asphalt => "Asphalt", CityGround.Grass => "Grass", CityGround.Stone => "Stone", CityGround.Dirt => "Dirt", _ => "Concrete" };
            var surface = DriveSurfaceRegistry.Instance ? DriveSurfaceRegistry.Instance.Find(name) : null;
            if (surface) DriveSurfaceTag.Set(go, surface);
            else Debug.LogError($"[City] No drive surface {name}.");
        }

        void Buildings(Transform parent)
        {
            foreach (var building in Plan.buildings)
            {
                if (!building.model.model) continue;
                float floor = building.floor + CityMeshBuilder.KerbHeight;
                var go = Solid(parent, building.model.model.name, V3(building.at, floor + (building.size.y - building.foundation) * 0.5f), V3(building.front),
                    building.size + Vector3.up * building.foundation);
                // under balconies and awnings there is only air
                if (building.model.overhang > 0f)
                {
                    float open = building.model.overhang * building.size.z / building.model.size.z;
                    var box = go.GetComponent<BoxCollider>();
                    box.size -= Vector3.forward * open;
                    box.center = Vector3.back * (open * 0.5f);
                }
                var look = Model(go.transform, building.model.model, building.model.size, building.size);
                var kit = definition.kit;
                look.localPosition = Vector3.up * (building.foundation * 0.5f);
                var looks = building.model.looks;
                if (looks.Length > 0)
                {
                    var mesh = looks[building.look % looks.Length];
                    look.GetComponentInChildren<MeshFilter>().sharedMesh = mesh;
                    // its glass in the shared window shader (CarParty/Building Facade)
                    if (mesh.subMeshCount > 1 && kit.glass)
                        look.GetComponentInChildren<MeshRenderer>().sharedMaterials = mesh.subMeshCount > 2 ? new[] { kit.paint, kit.glass, kit.lamp } : new[] { kit.paint, kit.glass };
                }
                if (building.model.flatRoof) RoofUnits(go.transform, building);
                float step = building.model.overhang * building.size.z / building.model.size.z;
                Slab(go.transform, new Vector3(0f, building.size.y * -0.5f, step * -0.5f), new Vector3(building.size.x - 0.1f, building.foundation, building.size.z - step - 0.1f), 1);
            }
        }

        void RoofUnits(Transform parent, CityBuilding building)
        {
            var unit = definition.kit.Find(PropKind.RoofUnit);
            if (unit == null || !unit.model || building.outside) return;
            RoofBoard(parent, building);
            var random = new System.Random(building.look);
            var units = Child(parent, "RoofUnits");
            for (int i = 1 + random.Next(3); i > 0; i--)
            {
                var size = unit.size * (0.6f + 0.4f * (float)random.NextDouble());
                var at = Child(units, "Unit");
                at.localPosition = new Vector3(building.size.x * 0.3f * ((float)random.NextDouble() * 2f - 1f), (building.size.y + building.foundation + size.y) * 0.5f - 0.35f,
                    building.size.z * 0.3f * ((float)random.NextDouble() * 2f - 1f));
                Model(at, unit.model, unit.size, size, unit);
            }
            Until(units.gameObject, 160f, 4f);
        }

        // an advertisement over the street on a flat roof here and there
        void RoofBoard(Transform parent, CityBuilding building)
        {
            var board = definition.kit.Find(PropKind.Billboard);
            if (board == null || !board.model || building.look % 5 != 0 || building.size.x < board.size.x + 1f) return;
            var at = Child(parent, "RoofBoard");
            at.localPosition = new Vector3(0f, (building.size.y + building.foundation + board.size.y) * 0.5f - 0.3f, building.size.z * 0.5f - 1.6f);
            Model(at, board.model, board.size, board.size, board);
            Until(at.gameObject, 320f, board.size.x);
        }

        /// <summary>A box to run into, its +Z along <paramref name="front"/>.</summary>
        static GameObject Solid(Transform parent, string name, Vector3 middle, Vector3 front, Vector3 size, ImpactSurface surface = ImpactSurface.Concrete)
        {
            var go = Child(parent, name).gameObject;
            go.transform.SetLocalPositionAndRotation(middle, Quaternion.LookRotation(front));
            go.AddComponent<BoxCollider>().size = size;
            ImpactSurfaceTag.Set(go, surface);
            return go;
        }

        // the models' pivot is in the middle of their box and their front looks along -Z
        Transform Model(Transform parent, GameObject model, Vector3 natural, Vector3 size, CityKit.Thing dress = null)
        {
            var look = Instantiate(model, parent, false);
            look.name = "Model";
            look.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
            look.transform.localScale = new Vector3(size.x / natural.x, size.y / natural.y, size.z / natural.z);
            foreach (var c in look.GetComponentsInChildren<Collider>()) Remove(c);
            foreach (var r in look.GetComponentsInChildren<Renderer>())
            {
                var materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = definition.kit.paint;
                r.sharedMaterials = materials;
            }
            // its glass and lamps in materials of their own
            if (dress != null && dress.mesh)
            {
                look.GetComponentInChildren<MeshFilter>().sharedMesh = dress.mesh;
                look.GetComponentInChildren<MeshRenderer>().sharedMaterials = dress.materials;
            }
            return look.transform;
        }

        void Edges(Transform parent)
        {
            // a garden's edge: mostly clipped hedge on a low plinth, else a wall of stone, cream or brick
            foreach (var wall in Plan.walls)
            {
                if (wall.look % 5 < 3) HedgeRow(parent, wall);
                else Wall(parent, wall.from, wall.to, wall.height, wall.thickness, Mathf.Max(wall.solid, wall.height), wall.look % 3 == 0 ? Stone : wall.look % 3 == 1 ? Cream : Brick);
            }
            // low to look over, high enough that no jump clears it
            foreach (var line in Plan.shore)
            {
                Vector2 from = line[0];
                for (int i = 1; i < line.Count; i++)
                {
                    if (i < line.Count - 1 && Vector2.Distance(from, line[i]) < 8f) continue;
                    Vector2 inward = CityGeometry.Left((line[i] - from).normalized) * 0.35f;
                    if (!CityGeometry.Inside(Plan.land, (from + line[i]) * 0.5f + inward * 4f)) inward = -inward;
                    Wall(parent, from + inward, line[i] + inward, 0.7f, 0.5f, 5f, Stone);
                    from = line[i];
                }
            }
            // a closed street's concrete blocks (props) are low to look over; no jump clears what stands in them
            foreach (var barrier in Plan.barriers)
            {
                Vector2 across = CityGeometry.Left(barrier.along) * (barrier.width * 0.5f), at = barrier.at - barrier.inward * (barrier.kind == CityEnd.Police ? 5.2f : 0f);
                Wall(parent, at - across, at + across, 1f, 0.6f, 6f, -1);
            }
            // not among the edges: those are melted into batches when the map loads, and a panel has to come loose
            var fences = Child(parent.parent, "Fences");
            foreach (var fence in Plan.fences) Fence(fences, fence);
            foreach (var pier in definition.skeleton.piers) Pier(parent, pier);
            Rocks(parent);
        }

        /// <summary>Panels end to end along the ground, each one a car can tear loose.</summary>
        void Fence(Transform parent, CityFence fence)
        {
            var kit = definition.kit;
            var panel = (int)fence.kind < kit.fences.Length ? kit.fences[(int)fence.kind] : null;
            if (!panel) return;
            float height = fence.kind == FenceKind.ChainHigh ? 4.2f : fence.kind == FenceKind.Chain ? 1.9f : 2.2f;
            int count = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(fence.from, fence.to) / CityKit.FencePanel));
            for (int i = 0; i < count; i++)
            {
                Vector3 a = On(Vector2.Lerp(fence.from, fence.to, i / (float)count), CityMeshBuilder.PlotHeight), b = On(Vector2.Lerp(fence.from, fence.to, (i + 1f) / count), CityMeshBuilder.PlotHeight);
                float length = Vector3.Distance(a, b);
                if (length < 0.3f) continue;
                var go = Solid(parent, "Fence", (a + b) * 0.5f + Vector3.up * (height * 0.5f), b - a, new Vector3(0.16f, height, length), ImpactSurface.MetalBarrier);
                var look = Instantiate(panel, go.transform, false);
                look.name = "Model";
                look.transform.localPosition = Vector3.down * (height * 0.5f);
                look.transform.localScale = new Vector3(1f, 1f, length / CityKit.FencePanel);
                go.AddComponent<CityKnockable>().Setup(3.5f, 28f, fence.kind == FenceKind.Hoarding ? ImpactSound.Wood : ImpactSound.Metal, null, null, true);
                Until(go, 150f, 3f);
            }
        }

        void Pier(Transform parent, CitySkeleton.Pier pier)
        {
            Vector3 a = V3(pier.from, 0.25f), b = V3(pier.to, 0.25f);
            var deck = Child(parent, "Pier");
            deck.SetLocalPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(b - a));
            float length = Vector3.Distance(a, b);
            Slab(deck, Vector3.zero, new Vector3(pier.width, 0.35f, length), Wood);
            for (float z = -length * 0.5f + 1f; z < length * 0.5f; z += 5f)
                foreach (float x in new[] { -0.5f, 0.5f })
                    Slab(deck, new Vector3(x * (pier.width - 0.3f), -0.6f, z), new Vector3(0.4f, 3.2f, 0.4f), DarkWood);
        }

        void Rocks(Transform parent)
        {
            var kinds = definition.kit.rocks;
            if (kinds.Length == 0) return;
            var random = new System.Random(definition.seed * 31 + 5);
            foreach (var line in Plan.shore)
            {
                float length = CityGeometry.Length(line);
                for (float s = 3f; s < length; s += 3f + 5f * (float)random.NextDouble())
                {
                    Vector2 p = CityGeometry.At(line, s, out var dir), away = CityGeometry.Left(dir);
                    if (CityGeometry.Inside(Plan.land, p + away)) away = -away;
                    var rock = Instantiate(kinds[random.Next(kinds.Length)], parent, false);
                    rock.name = "Rock";
                    foreach (var r in rock.GetComponentsInChildren<Renderer>()) r.sharedMaterial = definition.kit.rock;
                    rock.transform.SetLocalPositionAndRotation(V3(p + away * (0.8f + 2f * (float)random.NextDouble()), WaterLevel - 0.35f), Quaternion.Euler(0f, random.Next(360), 0f));
                    rock.transform.localScale *= 1.1f + 1.5f * (float)random.NextDouble();
                    foreach (var c in rock.GetComponentsInChildren<Collider>()) Remove(c);
                }
            }
        }

        // cells of the palette
        const int Stone = 0, Plinth = 1, Cream = 2, Brick = 3, Red = 4, White = 5, Hedge = 6, Wood = 7, DarkWood = 8;
        static readonly Vector2Int[] SlabColours = { new(10, 4), new(5, 8), new(8, 3), new(7, 3), new(7, 8), new(15, 15), new(8, 15), new(4, 1), new(11, 2) };
        readonly Mesh[] slabs = new Mesh[9];

        /// <summary>A plain box of one palette colour; the mesh is one for all of that colour.</summary>
        void Slab(Transform parent, Vector3 at, Vector3 size, int colour)
        {
            if (!slabs[colour])
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                var box = Instantiate(cube.GetComponent<MeshFilter>().sharedMesh);
                Remove(cube);
                var uv = new Vector2[box.vertexCount];
                for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2((SlabColours[colour].x + 0.5f) / 16f, (SlabColours[colour].y + 0.5f) / 16f);
                box.uv = uv;
                box.name = "CitySlab";
                owned.Add(box);
                slabs[colour] = box;
            }
            var look = Child(parent, "Slab");
            look.localPosition = at;
            look.localScale = size;
            look.gameObject.AddComponent<MeshFilter>().sharedMesh = slabs[colour];
            look.gameObject.AddComponent<MeshRenderer>().sharedMaterial = definition.kit.palette;
        }

        // along the ground in short lengths, sunk a little so the hill never shows under it
        void Wall(Transform parent, Vector2 from, Vector2 to, float height, float thickness, float solidHeight, int colour)
        {
            const float sunk = 0.3f;
            int pieces = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / 8f));
            for (int i = 0; i < pieces; i++)
            {
                Vector3 a = On(Vector2.Lerp(from, to, i / (float)pieces)), b = On(Vector2.Lerp(from, to, (i + 1f) / pieces));
                if ((b - a).sqrMagnitude < 0.01f) continue;
                float length = Vector3.Distance(a, b) + thickness * 0.4f;
                var go = Solid(parent, "Wall", (a + b) * 0.5f + Vector3.up * ((solidHeight - sunk) * 0.5f), b - a, new Vector3(thickness, solidHeight + sunk, length));
                if (colour >= 0) Slab(go.transform, Vector3.up * ((height - solidHeight) * 0.5f), new Vector3(thickness, height + sunk, length), colour);
            }
        }

        /// <summary>A clipped hedge along a garden's edge: a box nobody drives through, drawn as the kit's hedge lengths set in from the
        /// kerb, short of the houses at both ends and each a little higher or lower than the next, so no two faces ever lie on one another.</summary>
        void HedgeRow(Transform parent, CityWall wall)
        {
            var kit = definition.kit;
            if (kit.hedges.Length == 0)
            {
                Wall(parent, wall.from, wall.to, wall.height, 0.7f, Mathf.Max(wall.solid, wall.height), Hedge);
                return;
            }
            float total = Vector2.Distance(wall.from, wall.to);
            if (total < 0.6f) return;
            Vector2 dir = (wall.to - wall.from) / total;
            // the plan's line is 0.3 m in from the plot's edge, on its left
            Vector2 inward = CityGeometry.Left(dir) * 0.15f;
            Vector2 from = wall.from + inward + dir * 0.25f, to = wall.to + inward - dir * 0.25f;
            float length = Vector2.Distance(from, to);
            Wall(parent, from, to, wall.height, 0.8f, Mathf.Max(wall.solid, wall.height), -1);
            if (length < 0.4f) return;
            int count = Mathf.Max(1, Mathf.RoundToInt(length / 3f));
            float each = length / count;
            var random = new System.Random(wall.look * 7919 + Mathf.RoundToInt(wall.from.x * 13f + wall.from.y * 31f));
            for (int i = 0; i < count; i++)
            {
                Vector2 a = from + dir * (each * i), b = from + dir * (each * (i + 1));
                int kind = 0;
                for (int k = 1; k < kit.hedges.Length; k++)
                    if (Mathf.Abs(kit.hedgeLengths[k] - each) < Mathf.Abs(kit.hedgeLengths[kind] - each)) kind = k;
                // sunk to the lower end, so it never floats on a slope
                float foot = Mathf.Min(Plan.Height(a), Plan.Height(b)) - 0.12f;
                float high = wall.height * (0.94f + 0.1f * (float)random.NextDouble()) + 0.12f;
                var look = Child(parent, "Hedge");
                look.SetLocalPositionAndRotation(V3((a + b) * 0.5f, foot), Quaternion.LookRotation(V3(dir)));
                look.localScale = new Vector3(1f, high, each / kit.hedgeLengths[kind]);
                look.gameObject.AddComponent<MeshFilter>().sharedMesh = kit.hedges[kind];
                look.gameObject.AddComponent<MeshRenderer>().sharedMaterials = kit.floraMaterials.Length > 0 ? kit.floraMaterials : new[] { kit.palette };
            }
        }

        void Props(Transform parent)
        {
            var kit = definition.kit;
            foreach (var prop in Plan.props)
            {
                Vector3 foot = prop.afloat ? V3(prop.at, prop.lift) : On(prop.at, prop.lift < -100f ? CityMeshBuilder.PlotHeight : prop.lift);
                if (prop.kind is PropKind.Tree or PropKind.StreetTree)
                {
                    Tree(parent, prop, foot, prop.kind == PropKind.Tree ? kit.trees : kit.streetTrees, prop.kind == PropKind.Tree ? kit.treeModelHeights : kit.streetTreeModelHeights);
                    continue;
                }
                if (prop.kind == PropKind.Parasol)
                {
                    Parasol(parent, foot, prop.variant);
                    continue;
                }
                if (prop.kind is PropKind.Bush or PropKind.Boulder)
                {
                    Wild(parent, prop, foot);
                    continue;
                }
                var thing = kit.Find(prop.kind);
                if (thing == null || !thing.model) continue;
                if (thing.prefab)
                {
                    Finished(parent, prop, thing, foot);
                    continue;
                }
                var go = thing.solid == Vector3.zero ? Child(parent, prop.kind.ToString()).gameObject
                    : Solid(parent, prop.kind.ToString(), Vector3.zero, Vector3.forward, thing.solid, prop.kind is PropKind.Lamp or PropKind.BusStop ? ImpactSurface.MetalBarrier : ImpactSurface.Concrete);
                go.transform.SetLocalPositionAndRotation(foot + Vector3.up * (thing.size.y * 0.5f), Quaternion.LookRotation(V3(prop.front)));
                var model = Model(go.transform, thing.model, thing.size, thing.size, thing);
                // turned about: the model's front looks along -Z
                model.localPosition = V3(thing.centre);
                if (thing.breakSpeed > 0f && thing.solid != Vector3.zero) Knockable(go, model, thing);
                if (prop.kind is not (PropKind.Skyline or PropKind.Ferry or PropKind.Crane)) Until(go, thing.size.y > 4f ? 200f : 90f, Mathf.Max(thing.size.x, thing.size.y, thing.size.z));
            }
        }

        /// <summary>A prefab of the city's own as it is: lamps that light the road at night, lights that change, gates that open.</summary>
        void Finished(Transform parent, CityProp prop, CityKit.Thing thing, Vector3 foot)
        {
            var turn = Quaternion.LookRotation(V3(prop.front));
            GameObject go;
            if (thing.solid == Vector3.zero)
            {
                go = Child(parent, prop.kind.ToString()).gameObject;
                go.transform.SetLocalPositionAndRotation(foot, turn);
            }
            else
                go = Solid(parent, prop.kind.ToString(), foot + Vector3.up * (thing.solid.y * 0.5f), V3(prop.front), thing.solid,
                    prop.kind is PropKind.Booth or PropKind.Bricks or PropKind.Pipes ? ImpactSurface.Concrete : ImpactSurface.MetalBarrier);
            var look = Instantiate(thing.model, go.transform, false);
            look.name = "Model";
            look.transform.localPosition = Vector3.down * (thing.solid.y * 0.5f);
            // no box: what is round brings colliders of its own shape
            if (thing.solid == Vector3.zero && look.GetComponentInChildren<Collider>()) ImpactSurfaceTag.Set(go, ImpactSurface.Concrete);
            if (look.TryGetComponent(out CitySignal signal)) signal.Setup(prop.variant);
            if (look.TryGetComponent(out CityGate gate)) gate.Setup(prop.variant % 2 == 0);
            if (thing.breakSpeed > 0f && thing.solid != Vector3.zero) go.AddComponent<CityKnockable>().Setup(thing.breakSpeed, thing.mass, (ImpactSound)thing.sound, null, null);
            if (prop.kind is PropKind.Fountain or PropKind.Lamp or PropKind.LampDouble or PropKind.Signal && look.TryGetComponent(out LODGroup steps))
            {
                // the fountain's fine model to 45 m, the plain one to 260 m, whatever the detail setting; there are hundreds of poles: 28 m, then as far as the setting lets the rest
                bool pole = prop.kind != PropKind.Fountain;
                float near = pole ? 28f : 45f, far = pole ? 260f * Reach() : 260f;
                var lods = steps.GetLODs();
                for (int i = 0; i < lods.Length; i++) lods[i].screenRelativeTransitionHeight = Mathf.Clamp(steps.size / ((i == 0 ? near : far) * 1.155f) * QualitySettings.lodBias, 0.003f, i == 0 ? 0.8f : 0.5f);
                steps.SetLODs(lods);
            }
            if (!go.GetComponentInChildren<LODGroup>())
                // a post or a bin is a few pixels long before a gate is
                Until(go, thing.size.y > 4f ? 260f : Mathf.Max(thing.size.x, thing.size.y, thing.size.z) < 1.3f ? 60f : 110f, Mathf.Max(thing.size.x, thing.size.y, thing.size.z));
        }

        /// <summary>Makes a street thing one a hard hit knocks loose, or shatters into the kit's pieces of it (asleep under it until then).</summary>
        void Knockable(GameObject go, Transform model, CityKit.Thing thing)
        {
            var pieces = new List<GameObject>();
            foreach (var mesh in thing.pieces)
            {
                if (!mesh) continue;
                var piece = Child(go.transform, "Piece").gameObject;
                piece.transform.SetLocalPositionAndRotation(model.localPosition, model.localRotation);
                piece.transform.localScale = model.localScale;
                piece.AddComponent<MeshFilter>().sharedMesh = mesh;
                piece.AddComponent<MeshRenderer>().sharedMaterial = thing.kind == PropKind.BusStop && Mathf.FloorToInt(mesh.uv[0].x * 16f) == 15 && Mathf.FloorToInt(mesh.uv[0].y * 16f) == 4
                    ? definition.kit.pane : definition.kit.paint;
                piece.SetActive(false);
                pieces.Add(piece);
            }
            go.AddComponent<CityKnockable>().Setup(thing.breakSpeed, thing.mass, (ImpactSound)thing.sound, model.gameObject, pieces.ToArray());
        }

        readonly Mesh[] parasols = new Mesh[4];
        static readonly Vector2Int[] ParasolColours = { new(7, 8), new(12, 8), new(1, 13), new(2, 13) };

        // a café table under its parasol: one small mesh of palette colours, four to choose from
        void Parasol(Transform parent, Vector3 foot, int variant)
        {
            int kind = variant % parasols.Length;
            if (!parasols[kind]) owned.Add(parasols[kind] = ParasolMesh(ParasolColours[kind]));
            var go = Solid(parent, "Parasol", foot + Vector3.up * 0.4f, Vector3.forward, new Vector3(1.1f, 0.8f, 1.1f), ImpactSurface.Wood);
            var look = Child(go.transform, "Look");
            look.SetLocalPositionAndRotation(Vector3.down * 0.4f, Quaternion.Euler(0f, variant % 45, 0f));
            look.gameObject.AddComponent<MeshFilter>().sharedMesh = parasols[kind];
            look.gameObject.AddComponent<MeshRenderer>().sharedMaterial = definition.kit.palette;
            Until(go, 85f, 2.8f);
            go.AddComponent<CityKnockable>().Setup(2.5f, 25f, ImpactSound.Wood, null, null);
        }

        static Mesh ParasolMesh(Vector2Int colour)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            void Face(Vector2Int cell, params Vector3[] p)
            {
                for (int i = 1; i < p.Length - 1; i++)
                    foreach (var v in new[] { p[0], p[i], p[i + 1] })
                    {
                        vertices.Add(v);
                        uvs.Add(new Vector2((cell.x + 0.5f) / 16f, (cell.y + 0.5f) / 16f));
                    }
            }
            void Turned(Vector2Int a, Vector2Int b, float r0, float y0, float r1, float y1)
            {
                for (int i = 0; i < 8; i++)
                {
                    Vector3 u = new(Mathf.Cos(i * Mathf.PI / 4f), 0f, Mathf.Sin(i * Mathf.PI / 4f)), v = new(Mathf.Cos((i + 1) * Mathf.PI / 4f), 0f, Mathf.Sin((i + 1) * Mathf.PI / 4f));
                    Vector3 p = u * r0 + Vector3.up * y0, q = v * r0 + Vector3.up * y0, s = v * r1 + Vector3.up * y1, t = u * r1 + Vector3.up * y1;
                    Face(i % 2 == 0 ? a : b, p, t, s, q);
                }
            }
            Vector2Int white = new(15, 15), wood = new(4, 1);
            Turned(colour, white, 1.6f, 2.25f, 0.02f, 2.85f);
            Turned(white, colour, 0.02f, 2.6f, 1.6f, 2.25f);
            Turned(wood, wood, 0.06f, 0f, 0.06f, 2.7f);
            Turned(wood, wood, 0.6f, 0.68f, 0.6f, 0.78f);
            Turned(wood, wood, 0.6f, 0.78f, 0.02f, 0.78f);
            var triangles = new int[vertices.Count];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
            var mesh = new Mesh { name = "CityParasol" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void Tree(Transform parent, CityProp prop, Vector3 foot, GameObject[] kinds, float[] heights)
        {
            if (kinds.Length == 0) return;
            int kind = prop.variant % kinds.Length;
            var trunk = Solid(parent, "Tree", foot + Vector3.up * 1.4f, Vector3.forward, new Vector3(0.45f, 3f, 0.45f));
            var tree = Instantiate(kinds[kind], trunk.transform, false);
            float natural = kind < heights.Length && heights[kind] > 0f ? heights[kind] : 1f;
            tree.transform.SetLocalPositionAndRotation(Vector3.down * 1.5f, Quaternion.Euler(0f, prop.variant % 360, 0f));
            tree.transform.localScale = Vector3.one * (prop.height / natural);
            foreach (var c in tree.GetComponentsInChildren<Collider>()) Remove(c);
            // a park tree has a bush or two at its foot (no box: a car brushes through them)
            var bushes = definition.kit.bushes;
            if (prop.kind != PropKind.Tree || bushes.Length == 0 || prop.variant % 3 == 0) return;
            int many = 1 + prop.variant % 2;
            for (int i = 0; i < many; i++)
            {
                float angle = (prop.variant * 0.37f + i * 2.4f) % (Mathf.PI * 2f);
                Vector2 at = prop.at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (1.6f + 0.5f * i);
                var bush = Instantiate(bushes[(prop.variant + i) % bushes.Length], parent, false);
                bush.name = "Bush";
                bush.transform.SetLocalPositionAndRotation(On(at, foot.y - Plan.Height(prop.at) - 0.05f), Quaternion.Euler(0f, (prop.variant * 53 + i * 97) % 360, 0f));
                bush.transform.localScale = Vector3.one * (0.8f + 0.1f * ((prop.variant + i) % 4));
            }
        }

        /// <summary>A bush a car brushes through, or a boulder it does not.</summary>
        void Wild(Transform parent, CityProp prop, Vector3 foot)
        {
            bool bush = prop.kind == PropKind.Bush;
            var kinds = bush ? definition.kit.bushes : definition.kit.rocks;
            if (kinds.Length == 0) return;
            var go = Instantiate(kinds[prop.variant % kinds.Length], parent, false);
            go.name = prop.kind.ToString();
            if (!bush) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = definition.kit.rock;
            go.transform.SetLocalPositionAndRotation(foot + Vector3.down * (bush ? 0.05f : 0.15f), Quaternion.Euler(0f, prop.variant % 360, 0f));
            go.transform.localScale *= prop.height;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Remove(c);
            if (!go.GetComponentInChildren<LODGroup>()) Until(go, bush ? 65f : 90f, prop.height * 1.3f);
            if (!bush) Solid(parent, "BoulderBox", foot + Vector3.up * (0.4f * prop.height), Vector3.forward, Vector3.one * (1.1f * prop.height));
        }

        // how much of its distance the detail setting leaves a thing
        static float Reach() => QualitySettings.lodBias >= 2f ? 1f : QualitySettings.lodBias >= 1f ? 0.75f : 0.5f;

        /// <summary>Not drawn beyond about this many metres (at a 60 degree view); medium detail three quarters of it, low half.</summary>
        static void Until(GameObject go, float metres, float size)
        {
            metres *= Reach();
            var group = go.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(Mathf.Clamp(size / (metres * 1.155f) * QualitySettings.lodBias, 0.003f, 0.5f), go.GetComponentsInChildren<Renderer>()) });
            group.RecalculateBounds();
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = true;
        }

        /// <summary>The game's own car models at the kerbs, dressed exactly as Park It dresses its parked cars (TrafficCar.Dress in a street paint,
        /// a street car of CarLodTable); solid, and a hit rocks one on its springs and shoves it along (<see cref="CityParkedCar"/>).
        /// Not drawn beyond about 110 m.</summary>
        void Parked(Transform parent)
        {
            var library = definition.kit.carLibrary as CarModelLibrary;
            if (!library || library.Count == 0) return;
            var patrol = Enumerable.Range(0, library.Count).Where(i => library[i].model && System.Array.IndexOf(CopsAndRobbersMode.PoliceCars, library[i].model.name) >= 0).ToList();
            foreach (var car in Plan.parked)
            {
                var root = Child(parent, car.police ? "PatrolCar" : "ParkedCar");
                // its wheels on the slope, both along and across
                Vector3 ahead = On(car.at + car.front * 1.4f) - On(car.at - car.front * 1.4f);
                Vector2 side = CityGeometry.Left(car.front) * 0.8f;
                Vector3 up = Vector3.Cross(ahead, On(car.at - side) - On(car.at + side));
                float lift = Plan.blocks.Exists(b => b.kind is BlockKind.CarPark or BlockKind.Police && b.plot.Count > 2 && CityGeometry.Inside(b.plot, car.at)) ? CityMeshBuilder.PlotHeight : 0.01f;
                root.SetLocalPositionAndRotation(On(car.at, lift), Quaternion.LookRotation(ahead, up.y > 0f ? up : -up));

                // the seed's choice, so every machine parks the same car in the same paint
                var random = new System.Random(car.look);
                int model = car.police && patrol.Count > 0 ? patrol[car.look % patrol.Count] : library.Selectable(random.Next(library.Count));
                var bounds = TrafficCar.Dress(root, library, model, car.police ? (Color)CopsAndRobbersMode.PoliceBlue : TrafficSim.Palette[random.Next(TrafficSim.Palette.Length)], out _, out var material,
                    drawnTo: 110f);
                if (material) owned.Add(material);
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                    if (r.bounds.size.magnitude < 2.5f && r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (car.police && !car.quiet && definition.kit.beacon)
                {
                    var beacon = Instantiate(definition.kit.beacon, root.Find("Chassis"), false);
                    beacon.name = "Beacon";
                    beacon.transform.position = root.TransformPoint(new Vector3(bounds.center.x, bounds.max.y - 0.03f, bounds.center.z - 0.1f));
                }
                var box = root.gameObject.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
                ImpactSurfaceTag.Set(root.gameObject, ImpactSurface.MetalCar);
                var rb = root.gameObject.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                root.gameObject.AddComponent<CityParkedCar>().Setup(root.Find("Chassis"));
                // a model with no street car of its own
                if (!root.GetComponentInChildren<LODGroup>()) Until(root.gameObject, 70f, bounds.size.z);
            }
        }

        static void Remove(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}

using System;
using System.Collections.Generic;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Impact;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Visual crash damage: dents, scratches (UV3: x scratches, y soot), cracked glass, smoke; replayed on every machine, no effect on handling</summary>
    [RequireComponent(typeof(CarController))]
    public partial class CarDamage : MonoBehaviour
    {
        [Tooltip("Impact (closing speed, m/s) below which a hit leaves no mark.")]
        [SerializeField] float minImpact = 4f;
        [Tooltip("Impact at which a dent is as deep and wide as it gets.")]
        [SerializeField] float fullImpact = 24f;
        [Tooltip("Dent depth (m) of the lightest and the hardest hit.")]
        [SerializeField] Vector2 depth = new(0.05f, 0.3f);
        [Tooltip("Dent radius (m) of the lightest and the hardest hit.")]
        [SerializeField] Vector2 radius = new(0.55f, 1.3f);
        [Tooltip("The furthest any point of the body is pushed in, however often it is hit (m).")]
        [SerializeField] float maxDent = 0.42f;
        [Tooltip("Share of a dent that is uneven crumple rather than a smooth push.")]
        [SerializeField, Range(0f, 1f)] float crumple = 0.35f;
        [Tooltip("Damage (Amount) from which the engine smokes; it turns black near 1.")]
        [SerializeField, Range(0f, 1f)] float smokeFrom = 0.35f;

        class Part
        {
            public Transform space;
            public float[] bodyWeight;
            public MeshFilter filter;
            public Mesh mesh; // this car's own copy; null while it still wears the model's (Own)
            public Stock source;
            public Vector3[] stock; // shared with every car of the model: never written to
            // this car's own, null until the first hit on this part (Touch)
            public Vector3[] moved, offsets;
            public List<Vector2> mask; // per vertex: x scratches, y soot (UV3)
            public float scale;
            public Bounds reach; // box of the stock vertices: a hit clear of it skips the part
            public bool bent, marked; // moved / mask changed, not on the mesh yet (ShowDamage)
            public bool gone; // a split panel lying in the road: hidden on the car, takes no dents till mended

            public Vector2[] Grain => source.grain; // null until worked out

            /// <summary>This car's own copy of the mesh, made when it is first bent, cut or marked (or a little ahead, LateUpdate):
            /// copying all of a car's parts took most of the frame it was built in.</summary>
            public Mesh Own()
            {
                if (mesh || !filter) return mesh;
                // what it wears now: a plate may have got a new text since
                var worn = filter.sharedMesh;
                if (!worn || worn.vertexCount != stock.Length) return null;
                mesh = Instantiate(worn);
                mesh.name = worn.name + " (dented)";
                mesh.MarkDynamic();
                return filter.sharedMesh = mesh;
            }

            /// <summary>Makes room for this part's dents and marks; most parts of most cars are never hit.</summary>
            public void Touch()
            {
                if (moved != null) return;
                MakeRoom();
                (moved, offsets, mask) = room;
                room = default;
            }

            // made ahead (LateUpdate) and not in the frame of the crash, where a whole side's worth came to a megabyte
            (Vector3[] moved, Vector3[] offsets, List<Vector2> mask) room;

            public bool HasRoom => moved != null || room.moved != null;

            public void MakeRoom()
            {
                if (HasRoom) return;
                int count = stock.Length;
                if (Rooms.TryGetValue(count, out var left) && left.Count > 0)
                {
                    room = left.Pop();
                    roomsHeld -= count;
                    Array.Clear(room.offsets, 0, count);
                    room.mask.Clear();
                    room.mask.AddRange(NoMarks(count));
                }
                else room = (new Vector3[count], new Vector3[count], CleanMask(count));
                Array.Copy(stock, room.moved, count);
            }

            /// <summary>The body is gone: the next car's parts of the same size take these.</summary>
            public void GiveBack()
            {
                if (moved != null) room = (moved, offsets, mask);
                moved = offsets = null;
                mask = null;
                int count = stock.Length;
                if (room.moved != null && roomsHeld + count <= MostRoomsHeld)
                {
                    if (!Rooms.TryGetValue(count, out var left)) Rooms[count] = left = new();
                    left.Push(room);
                    roomsHeld += count;
                }
                room = default;
            }
        }

        // by vertex count; kept up to this many vertices in all (some 16 MB)
        const int MostRoomsHeld = 500_000;
        static readonly Dictionary<int, Stack<(Vector3[] moved, Vector3[] offsets, List<Vector2> mask)>> Rooms = new();
        static int roomsHeld;

        // what binding a car reads off a model's mesh, kept for the next car (and the next round) with the same one
        class Stock
        {
            public Vector3[] points;
            public Bounds reach;
            public bool marked; // comes with a UV3 of its own
            public volatile Vector2[] grain;
            public bool grainAsked;
            Matrix4x4 boxedBy;
            Bounds box;
            bool boxed;

            /// <summary>The points' box after a transform: the same one for every car of the model.</summary>
            public Bounds BoxIn(in Matrix4x4 to)
            {
                if (boxed && Near(boxedBy, to)) return box;
                boxed = true;
                boxedBy = to;
                return box = BoxOf(points, to);
            }

            // well under a millimetre on a car
            static bool Near(in Matrix4x4 a, in Matrix4x4 b)
            {
                float limit = 1e-4f * Mathf.Max(1e-3f, a.GetColumn(0).magnitude);
                for (int i = 0; i < 12; i++)
                    if (Mathf.Abs(a[i % 3 + i / 3 * 4] - b[i % 3 + i / 3 * 4]) > (i < 9 ? limit : 2e-4f)) return false;
                return true;
            }
        }

        static readonly Dictionary<Mesh, Stock> Stocks = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStocks()
        {
            Stocks.Clear();
            Rooms.Clear();
            roomsHeld = 0;
        }

        static readonly List<Mesh> gone = new();

        /// <summary>Lets go of the points of meshes destroyed since: tuning parts are made anew with every body a car gets.</summary>
        internal static void ForgetGoneMeshes()
        {
            gone.Clear();
            foreach (var mesh in Stocks.Keys) if (!mesh) gone.Add(mesh);
            foreach (var mesh in gone) Stocks.Remove(mesh);
            gone.Clear();
        }

        static Stock StockOf(Mesh mesh)
        {
            if (Stocks.TryGetValue(mesh, out var known) && known.points.Length == mesh.vertexCount) return known;
            var stock = new Stock { points = mesh.vertices, marked = mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord3) };
            stock.reach = BoxOf(stock.points, Matrix4x4.identity);
            return Stocks[mesh] = stock;
        }

        /// <summary>A body mesh's points, those of the models read once for all cars: not to be written to.</summary>
        internal static Vector3[] StockPoints(Mesh mesh) => Stocks.TryGetValue(mesh, out var known) ? known.points : mesh.vertices;

        static List<Vector2> CleanMask(int count) => new(NoMarks(count));

        static ArraySegment<Vector2> NoMarks(int count)
        {
            if (noMarks.Length < count) noMarks = new Vector2[count];
            return new ArraySegment<Vector2>(noMarks, 0, count);
        }

        /// <summary>The size of a hit on the body (see <see cref="ShapeOf"/>).</summary>
        public struct DentShape
        {
            /// <summary>Dent depth and radius (m); depth 0: no dent.</summary>
            public float depth, radius;
            /// <summary>How far the dent is drawn out along the car (1: round).</summary>
            public float stretch;
            /// <summary>How far the scratch is drawn out along the car (a scrape marks a long band).</summary>
            public float scratchStretch;
            /// <summary>Scratch strength (0..1, 1 takes the paint to bare metal at the middle) and its radius (m).</summary>
            public float scratch, scratchRadius;
        }

        /// <summary>The numbers a dent is made from (the component's own, for <see cref="ShapeOf"/>).</summary>
        public struct DentSettings
        {
            public float minImpact, fullImpact;
            public Vector2 depth, radius;
            public static DentSettings Default => new() { minImpact = 4f, fullImpact = 24f, depth = new(0.05f, 0.3f), radius = new(0.55f, 1.3f) };
        }

        DentSettings Settings => new() { minImpact = minImpact, fullImpact = fullImpact, depth = depth, radius = radius };

        static readonly int ScratchColorId = Shader.PropertyToID("_ScratchColor");
        float scratchColorStrength;

        public event Action Repaired;

        /// <summary>Raised on every machine for every hit this body takes (after its dent): the lamps check it.</summary>
        public event ImpactHandler HitTaken;

        class Glass
        {
            public Renderer renderer;
            public int slot;
            public Material stock, cracked;
            public Vector3 localCentre, localExtents;
            public bool isCracked;
        }

        readonly List<Glass> glass = new();
        // dent (m, summed round a pane) from which it cracks
        const float CrackFrom = 0.14f;
        // how near a pane (m, from its box) a wreck-hard hit cracks it and throws glass
        const float WreckGlassReach = 2f;
        static readonly string[] GlassWords = { "glass", "window", "windshield", "windscreen" };

        /// <summary>The panes this body has (0: no separate glass, see docs/IMPACT_TASKS.md CH-04).</summary>
        public int GlassCount => glass.Count;
        public int CrackedCount
        {
            get
            {
                int n = 0;
                foreach (var g in glass) if (g.isCracked) n++;
                return n;
            }
        }

        readonly List<Part> parts = new();
        readonly List<(Vector3 point, float depth, float radius)> dents = new();
        const int MaxDents = 64; // remembered for DentAt (the body keeps denting past it)
        Transform body;
        Vector3 localCentre;
        Vector3 localExtents;
        ParticleSystem smoke;
        CarController car;
        GameState lastState = (GameState)(-1);

        /// <summary>How battered the car is, 0..1 (every hit at full depth).</summary>
        public float Amount { get; private set; }

        /// <summary>The mesh is this car's own copy, free to be bent and cut.</summary>
        public bool Owns(Mesh mesh) => parts.Exists(p => p.mesh == mesh);

        /// <summary>The car's own copy of what this part of its body wears, made now if it has none; null when it is no part that dents.</summary>
        public Mesh OwnMesh(MeshFilter filter)
        {
            foreach (var part in parts)
                if (part.filter == filter) return part.Own();
            return null;
        }

        /// <summary>Takes the freshly built body (CarVisuals): drops old copies, prepares new parts.</summary>
        static readonly Unity.Profiling.ProfilerMarker BindMarker = new("Car build: damage"),
            DentMarker = new("Car damage: dent"), TearMarker = new("Car damage: tear off"),
            ShowMarker = new("Car damage: show");

        public void Bind(Transform bodyRoot, IEnumerable<string> wheelNodes)
        {
            using var _ = BindMarker.Auto();
            Release();
            body = bodyRoot;
            if (!body) return;
            var wheels = new List<Transform>();
            foreach (string node in wheelNodes)
            {
                var wheel = FindDeep(body, node);
                if (wheel) wheels.Add(wheel);
            }

            var bounds = new Bounds();
            bool any = false;
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh || !filter.sharedMesh.isReadable) continue;
                if (wheels.Exists(w => filter.transform == w || filter.transform.IsChildOf(w))) continue;
                var renderer = filter.GetComponent<Renderer>();
                if (renderer)
                {
                    var box = InCar(renderer.localBounds, filter.transform);
                    if (!any) bounds = box;
                    else bounds.Encapsulate(box);
                    any = true;
                }
                var part = NewPart(filter.transform, null, StockOf(filter.sharedMesh), null);
                part.filter = filter;
                // a mesh that comes with marks of its own is wiped, which the model's must not be
                if (part.source.marked && part.Own()) part.mesh.SetUVs(3, CleanMask(part.stock.Length));
                parts.Add(part);
            }
            // skinned imported mesh holds body and wheels: damp by wheel-bone weight so wheels keep shape
            foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var source = skin.sharedMesh;
                if (!source || !source.isReadable) continue;
                var box = InCar(skin.localBounds, skin.rootBone ? skin.rootBone : skin.transform);
                if (!any) bounds = box; else bounds.Encapsulate(box);
                any = true;
                var kept = StockOf(source);
                var mesh = Instantiate(source);
                mesh.name = source.name + " (dented)";
                mesh.MarkDynamic();
                skin.sharedMesh = mesh;
                var stock = kept.points;
                var weights = mesh.boneWeights;
                var wheelBone = new bool[skin.bones.Length];
                for (int i = 0; i < wheelBone.Length; i++)
                    wheelBone[i] = skin.bones[i] && wheels.Exists(w => skin.bones[i] == w || skin.bones[i].IsChildOf(w));
                float WheelWeight(int index) => index >= 0 && index < wheelBone.Length && wheelBone[index] ? 1f : 0f;
                var bodyWeight = new float[stock.Length];
                for (int i = 0; i < stock.Length; i++)
                {
                    if (i >= weights.Length) { bodyWeight[i] = 1f; continue; }
                    var w = weights[i];
                    bodyWeight[i] = 1f - Mathf.Clamp01(w.weight0 * WheelWeight(w.boneIndex0) + w.weight1 * WheelWeight(w.boneIndex1)
                        + w.weight2 * WheelWeight(w.boneIndex2) + w.weight3 * WheelWeight(w.boneIndex3));
                }
                parts.Add(NewPart(skin.transform, mesh, kept, bodyWeight));
            }
            localCentre = any ? bounds.center : transform.InverseTransformPoint(body.position);
            localExtents = any ? Vector3.Scale(bounds.extents, transform.lossyScale) : Vector3.one;
            Amount = 0f;
            dents.Clear();
            taken.Clear();
            Builds++;
            copyNext = 0;
            scratchColorStrength = 0f;
            FindGlass();
            FindPanels(wheels);
            if (!Application.isPlaying) return;
            var fresh = parts.FindAll(p => !p.source.grainAsked);
            if (fresh.Count == 0) return;
            foreach (var part in fresh) part.source.grainAsked = true;
            System.Threading.Tasks.Task.Run(() =>
            {
                foreach (var part in fresh) part.source.grain = Grain(part.stock, part.scale);
            });
        }

        // the box in the car's own space: a world box would differ with the way the car faced when it was built
        Bounds InCar(Bounds box, Transform space)
        {
            var to = transform.worldToLocalMatrix * space.localToWorldMatrix;
            Vector3 e = box.extents, x = to.MultiplyVector(new Vector3(e.x, 0f, 0f)), y = to.MultiplyVector(new Vector3(0f, e.y, 0f)),
                z = to.MultiplyVector(new Vector3(0f, 0f, e.z));
            var half = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
                Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            return new Bounds(to.MultiplyPoint3x4(box.center), half * 2f);
        }

        void FindGlass()
        {
            DropCracked();
            glass.Clear();
            if (!body) return;
            foreach (var renderer in body.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                Mesh mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh
                    : renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                for (int i = 0; i < materials.Length; i++)
                {
                    var m = materials[i];
                    if (!m || !IsGlass(m.name)) continue;
                    Bounds b = renderer.bounds;
                    if (mesh && i < mesh.subMeshCount)
                    {
                        var local = mesh.GetSubMesh(i).bounds;
                        var t = renderer.transform;
                        b = new Bounds(t.TransformPoint(local.center), Vector3.Scale(local.size, t.lossyScale));
                    }
                    glass.Add(new Glass
                    {
                        renderer = renderer, slot = i, stock = m,
                        localCentre = transform.InverseTransformPoint(b.center), localExtents = b.extents,
                    });
                }
            }
        }

        static bool IsGlass(string name)
        {
            string lower = name.ToLowerInvariant();
            foreach (var word in GlassWords)
                if (lower.Contains(word)) return true;
            return false;
        }

        // a pane with enough dent round it cracks for good; a wreck-hard hit on one (roof, upside-down landing) also throws glass
        void CheckGlass(in ImpactEvent e, Vector3 localHit)
        {
            foreach (var g in glass)
            {
                // a door's window goes with the door
                if (!g.renderer || !g.renderer.gameObject.activeInHierarchy) continue;
                Vector3 worldCentre = transform.TransformPoint(g.localCentre);
                float near = Mathf.Max(g.localExtents.x, Mathf.Max(g.localExtents.y, g.localExtents.z)) + 0.3f;
                // distance to the pane's box, not its middle: one glass material often holds every window
                Vector3 offset = localHit - g.localCentre;
                Vector3 outside = new(Mathf.Max(0f, Mathf.Abs(offset.x) - g.localExtents.x), Mathf.Max(0f, Mathf.Abs(offset.y) - g.localExtents.y),
                    Mathf.Max(0f, Mathf.Abs(offset.z) - g.localExtents.z));
                float hitDistance = outside.magnitude;
                if (e.Tier == ImpactTier.Wreck && hitDistance < WreckGlassReach)
                {
                    // a wreck on a pane cracks it whatever the dents (a flat wall dents the bumper, not the glass)
                    if (!g.isCracked) Crack(g, localHit);
                    if (Quiet) continue;
                    Vector3 outward = (worldCentre - transform.TransformPoint(localCentre)).normalized;
                    var shards = new ImpactEvent
                    {
                        point = worldCentre, normal = outward, speed = 14f, equivalent = 8f, surface = ImpactSurface.Glass,
                        other = ImpactOther.World,
                    };
                    FxBursts.Impact(shards, Color.white, Vector3.zero);
                    Audio.OneShotPool.Play(Audio.SoundBank.ImpactClip(Audio.ImpactSound.Glass, UnityEngine.Random.Range(0, Audio.SoundBank.ImpactVariants)),
                        worldCentre, 0.8f, UnityEngine.Random.Range(0.9f, 1.1f), true, 0, 70f);
                }
                if (g.isCracked) continue;
                float total = 0f;
                foreach (var (point, depthAt, r) in dents)
                {
                    float d = Mathf.Max(0f, (point - g.localCentre).magnitude - near * 0.6f);
                    if (d < r) total += depthAt * (1f - d / r);
                }
                if (total >= CrackFrom) Crack(g, localHit);
            }
        }

        // cracks spread from the point of the pane nearest the hit (car space)
        void Crack(Glass g, Vector3 localHit)
        {
            if (!g.cracked) g.cracked = CrackedGlass(g);
            if (g.cracked && g.cracked.HasProperty(CrackCenterId) && g.renderer)
            {
                Vector3 nearest = g.localCentre + Vector3.Max(-g.localExtents, Vector3.Min(g.localExtents, localHit - g.localCentre));
                Vector3 objectSpace = g.renderer.transform.InverseTransformPoint(transform.TransformPoint(nearest));
                float scale = Mathf.Max(1e-4f, g.renderer.transform.lossyScale.x);
                g.cracked.SetVector(CrackCenterId, new Vector4(objectSpace.x, objectSpace.y, objectSpace.z, 0.9f / scale));
            }
            if (!g.cracked)
            {
                g.isCracked = true; // no material to draw it with: counts as cracked anyway
                return;
            }
            var materials = g.renderer.sharedMaterials;
            if (g.slot < materials.Length)
            {
                materials[g.slot] = g.cracked;
                g.renderer.sharedMaterials = materials;
            }
            g.isCracked = true;
        }

        void Uncrack()
        {
            foreach (var g in glass)
            {
                if (!g.isCracked || !g.renderer) continue;
                var materials = g.renderer.sharedMaterials;
                if (g.slot < materials.Length)
                {
                    materials[g.slot] = g.stock;
                    g.renderer.sharedMaterials = materials;
                }
                g.isCracked = false;
            }
        }

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap"), BaseColorId = Shader.PropertyToID("_BaseColor"),
            SmoothnessId = Shader.PropertyToID("_Smoothness"), CrackId = Shader.PropertyToID("_Crack"),
            CrackCenterId = Shader.PropertyToID("_CrackCenter");
        static Shader damageShader;

        // cracked pane: opaque glass on the damage shader, cracks drawn in object space (most car glass has no UVs);
        // clear glass with UVs gets a crack texture; clear glass without UVs stays as is (null)
        Material CrackedGlass(Glass g)
        {
            Color tint = g.stock.HasProperty(BaseColorId) ? g.stock.GetColor(BaseColorId) : Color.white;
            bool opaque = !g.stock.HasProperty("_Surface") || g.stock.GetFloat("_Surface") < 0.5f;
            // the car's own glass cracks as it is; CarDirt keeps the cracked pane as dirty as the rest
            if (g.stock.shader && g.stock.shader.name is CarVisuals.GlassShaderName or CarVisuals.PaneShaderName)
            {
                var pane = new Material(g.stock) { name = g.stock.name + " (cracked)" };
                pane.SetFloat(CrackId, 1f);
                if (TryGetComponent(out CarVisuals visuals)) visuals.GrimedMaterials.Add(pane);
                return pane;
            }
            if (opaque)
            {
                if (!damageShader) damageShader = Shader.Find("CarParty/Car Paint Damage");
                if (!damageShader) return null;
                var m = new Material(damageShader) { name = g.stock.name + " (cracked)" };
                m.SetColor(BaseColorId, new Color(tint.r, tint.g, tint.b, 1f));
                if (g.stock.HasProperty(BaseMapId) && g.stock.GetTexture(BaseMapId)) m.SetTexture(BaseMapId, g.stock.GetTexture(BaseMapId));
                if (g.stock.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, g.stock.GetFloat(SmoothnessId));
                m.SetFloat(CrackId, 1f);
                return m;
            }
            Mesh mesh = g.renderer is SkinnedMeshRenderer skin ? skin.sharedMesh
                : g.renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (!mesh || !mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)) return null;
            var clear = new Material(g.stock) { name = g.stock.name + " (cracked)" };
            // crack lines solid on clear glass, as clear as before elsewhere
            if (clear.HasProperty(BaseMapId)) clear.SetTexture(BaseMapId, CrackTexture(tint.a));
            if (clear.HasProperty(BaseColorId)) clear.SetColor(BaseColorId, new Color(tint.r, tint.g, tint.b, 1f));
            return clear;
        }
        static readonly Dictionary<int, Texture2D> CrackTextures = new();

        // spider-web crack texture per pane clearness, light grey on a clear background
        static Texture2D CrackTexture(float paneAlpha)
        {
            int key = Mathf.RoundToInt(paneAlpha * 100f);
            if (CrackTextures.TryGetValue(key, out var cached) && cached) return cached;
            const int Size = 256;
            var pixels = new Color32[Size * Size];
            byte clear = (byte)Mathf.Clamp(Mathf.RoundToInt(paneAlpha * 255f), 0, 255);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, clear);
            var random = new System.Random(4242);
            var line = new Color32(225, 230, 235, 235);
            void Plot(int x, int y)
            {
                x = ((x % Size) + Size) % Size;
                y = ((y % Size) + Size) % Size;
                pixels[y * Size + x] = line;
            }
            void Line(float x0, float y0, float x1, float y1)
            {
                int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)));
                for (int s = 0; s <= steps; s++)
                {
                    float t = steps == 0 ? 0f : s / (float)steps;
                    Plot(Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)));
                }
            }
            for (int star = 0; star < 3; star++)
            {
                float cx = (float)random.NextDouble() * Size, cy = (float)random.NextDouble() * Size;
                int rays = 7 + random.Next(5);
                var ends = new Vector2[rays];
                for (int r = 0; r < rays; r++)
                {
                    float angle = (r + (float)random.NextDouble() * 0.6f) / rays * Mathf.PI * 2f;
                    float length = 40f + (float)random.NextDouble() * 90f;
                    float x = cx, y = cy;
                    for (float walked = 0f; walked < length; walked += 8f)
                    {
                        angle += ((float)random.NextDouble() - 0.5f) * 0.5f;
                        float nx = x + Mathf.Cos(angle) * 8f, ny = y + Mathf.Sin(angle) * 8f;
                        Line(x, y, nx, ny);
                        x = nx;
                        y = ny;
                    }
                    ends[r] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                }
                for (int ring = 1; ring <= 3; ring++)
                {
                    float radius = ring * (12f + (float)random.NextDouble() * 10f);
                    for (int r = 0; r < rays; r++)
                    {
                        float a0 = (r + 0.1f) / rays * Mathf.PI * 2f, a1 = (r + 0.9f) / rays * Mathf.PI * 2f;
                        Line(cx + Mathf.Cos(a0) * radius, cy + Mathf.Sin(a0) * radius, cx + Mathf.Cos(a1) * radius * 0.95f, cy + Mathf.Sin(a1) * radius * 0.95f);
                    }
                }
            }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = "GlassCracks", wrapMode = TextureWrapMode.Repeat };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            CrackTextures[key] = texture;
            return texture;
        }

        // always zeros: what a new mask is filled from
        static Vector2[] noMarks = Array.Empty<Vector2>();

        static Part NewPart(Transform space, Mesh mesh, Stock stock, float[] bodyWeight)
        {
            // clean mask: whatever UV3 held is not damage (a mesh without one reads as clean)
            if (mesh && stock.marked) mesh.SetUVs(3, CleanMask(stock.points.Length));
            return new Part
            {
                space = space, mesh = mesh, source = stock, stock = stock.points, bodyWeight = bodyWeight,
                scale = Mathf.Max(1e-5f, space.lossyScale.x), reach = stock.reach,
            };
        }

        // Bounds.Encapsulate over every vertex took most of a car's binding
        static Bounds BoxOf(Vector3[] points, in Matrix4x4 to)
        {
            var box = new Bounds();
            if (points.Length == 0) return box;
            Vector3 min = to.MultiplyPoint3x4(points[0]), max = min;
            bool same = to.isIdentity;
            for (int i = 1; i < points.Length; i++)
            {
                var p = same ? points[i] : to.MultiplyPoint3x4(points[i]);
                if (p.x < min.x) min.x = p.x;
                if (p.x > max.x) max.x = p.x;
                if (p.y < min.y) min.y = p.y;
                if (p.y > max.y) max.y = p.y;
                if (p.z < min.z) min.z = p.z;
                if (p.z > max.z) max.z = p.z;
            }
            box.SetMinMax(min, max);
            return box;
        }

        /// <summary>How deep the body is pushed in around worldPoint (m), 0 untouched.</summary>
        public float DentAt(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            float total = 0f;
            foreach (var (point, depth, r) in dents)
            {
                float d2 = (local - point).sqrMagnitude;
                if (d2 >= r * r) continue;
                float falloff = 1f - d2 / (r * r);
                total += depth * falloff * falloff;
            }
            return Mathf.Min(total, maxDent);
        }

        /// <summary>A hit at point (world) at impact m/s closing speed.</summary>
        public void Hit(Vector3 point, float impact) => Hit(ImpactEvent.Legacy(point, impact));

        /// <summary>A hit: dent sized by energy and surface, stretched when sliding, plus a scratch</summary>
        public void Hit(in ImpactEvent e)
        {
            Vector3 point = e.point;
            if (!float.IsFinite(e.equivalent) || !float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(point.z)) return;
            if (parts.Count == 0) return;
            // a hit far outside the car is not a hit on it (and bogus ones can't pile up dents)
            if ((transform.InverseTransformPoint(point) - localCentre).sqrMagnitude > 100f) return;
            Remember(e);
            try { Dent(e); }
            finally { HitTaken?.Invoke(e); }
        }

        // the hit is reckoned at once; the meshes follow over the next frames, so a crash (or a pile-up) doesn't hitch
        const float ShowBudget = 0.002f;   // s a frame, all cars together; every car shows at least one part
        static int showFrame;
        static float showSpent;
        int showNext;

        void LateUpdate()
        {
            if (showFrame != Time.frameCount)
            {
                showFrame = Time.frameCount;
                showSpent = 0f;
            }
            bool any = false;
            for (int n = parts.Count; n > 0; n--)
            {
                if (showNext >= parts.Count) showNext = 0;
                var part = parts[showNext];
                if (part.bent || part.marked)
                {
                    if (any && showSpent >= ShowBudget) return;
                    float from = Time.realtimeSinceStartup;
                    Show(part);
                    showSpent += Time.realtimeSinceStartup - from;
                    any = true;
                }
                showNext++;
            }
            if (any || copyFrame == Time.frameCount) return;
            // nothing to show: one more part gets its own mesh and room for its dents, one a frame for all cars together, so that the first hit finds them made
            while (copyNext < parts.Count)
            {
                var part = parts[copyNext++];
                if (part.mesh && part.HasRoom) continue;
                copyFrame = Time.frameCount;
                part.Own();
                part.MakeRoom();
                return;
            }
        }

        static int copyFrame;
        int copyNext;

        static void Show(Part part)
        {
            if ((part.bent || part.marked) && part.Own())
            {
                using var _ = ShowMarker.Auto();
                if (part.bent)
                {
                    part.mesh.vertices = part.moved;
                    part.mesh.RecalculateNormals();
                    part.mesh.RecalculateBounds();
                }
                if (part.marked && part.mask != null) part.mesh.SetUVs(3, part.mask);
            }
            part.bent = part.marked = false;
        }

        void ShowAll()
        {
            foreach (var part in parts) Show(part);
        }

        static MatchRules.WreckLevel Wrecking => GameManager.Instance ? GameManager.Instance.Rules.Wrecking : MatchRules.WreckLevel.Full;

        void Dent(in ImpactEvent e)
        {
            if (Wrecking == MatchRules.WreckLevel.Off) return;
            using var _ = DentMarker.Auto();
            Vector3 point = e.point;
            var shape = ShapeOf(e, Settings);
            // past the dent list's end the body still dents (only DentAt stops counting)
            bool dentIt = shape.depth > 0f;
            if (!dentIt && shape.scratch <= 0f) return;

            // inward, mostly level: a side hit pushes the door in, not down; a hit from above (roof) pushes down
            Vector3 centre = transform.TransformPoint(localCentre);
            Vector3 inward = centre - point;
            float above = Vector3.Dot(point - centre, transform.up);
            if (above < 0.35f) inward = Vector3.ProjectOnPlane(inward, transform.up) + transform.up * (Vector3.Dot(inward, transform.up) * 0.3f);
            if (inward.sqrMagnitude < 1e-6f) return;
            inward.Normalize();
            Vector3 along = Vector3.ProjectOnPlane(transform.forward, inward);
            if (along.sqrMagnitude < 0.01f) along = Vector3.ProjectOnPlane(transform.right, inward);
            along.Normalize();

            bool dented = false;
            foreach (var part in parts)
            {
                if (!part.space || part.gone) continue;
                var space = part.space;
                Vector3 local = space.InverseTransformPoint(point);
                // skip parts the hit can't reach: no vertex is nearer than the part's box, stretch only widens by that factor
                float far = Mathf.Max(dentIt ? shape.radius * Mathf.Max(1f, shape.stretch) : 0f,
                    shape.scratch > 0f ? shape.scratchRadius * Mathf.Max(1f, shape.scratchStretch) : 0f) / part.scale;
                if (part.reach.SqrDistance(local) >= far * far) continue;
                part.Touch();
                Vector3 push = space.InverseTransformDirection(inward) * ((dentIt ? shape.depth : 0f) / part.scale);
                Vector3 localAlong = space.InverseTransformDirection(along).normalized;
                bool changed = Deform(part.stock, part.offsets, part.moved, part.bodyWeight, local, push, localAlong,
                    shape.radius / part.scale, shape.stretch, maxDent / part.scale, crumple, part.scale, dentIt, part.Grain);
                bool scratched = Scratch(part.stock, part.mask, part.bodyWeight, local, localAlong, shape.scratchRadius / part.scale,
                    shape.scratchStretch, shape.scratch, 0f);
                if (changed)
                {
                    part.bent = true;
                    dented = true;
                }
                part.marked |= scratched;
            }
            if (!Application.isPlaying) ShowAll();
            if (shape.scratch > 0f) TakeScratchColour(e, shape.scratch);
            if (!dented) return;
            Amount = Mathf.Min(1f, Amount + shape.depth / maxDent * 0.25f);
            Vector3 localHit = transform.InverseTransformPoint(point);
            if (dents.Count < MaxDents) dents.Add((localHit, shape.depth, shape.radius));
            if (glass.Count > 0) CheckGlass(e, localHit);
            WearPanels(e, localHit, shape);
        }

        /// <summary>Dent and scratch from equivalent speed (none below minImpact), scaled by the surface's dent factor; same on every machine</summary>
        public static DentShape ShapeOf(in ImpactEvent e, DentSettings s)
        {
            var shape = new DentShape { stretch = 1f, scratchStretch = 1f };
            float v = float.IsFinite(e.equivalent) ? Mathf.Max(0f, e.equivalent) : 0f;
            float speed = float.IsFinite(e.speed) ? Mathf.Max(0f, e.speed) : 0f;
            float slide = float.IsFinite(e.slide) ? Mathf.Max(0f, e.slide) : 0f;
            float sliding = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.9f, slide / (slide + speed + 1e-3f)));
            shape.scratchStretch = 1f + 2.5f * sliding;
            // plastic and soft things (dent factor under 0.2: cone, hay) never bend the body (docs/IMPACT_PLAN.md 6.1)
            if (v >= s.minImpact && ImpactSurfaceTable.Current[e.surface].dentScale >= 0.2f)
            {
                float t = Mathf.InverseLerp(s.minImpact, s.fullImpact, v);
                shape.depth = Mathf.Lerp(s.depth.x, s.depth.y, t);
                shape.radius = Mathf.Lerp(s.radius.x, s.radius.y, t);
            }
            // light scratch: a touch marks the paint, a hard hit takes it off; soft things and glass barely mark
            if (v >= 1f || slide >= 2f)
            {
                float soft = e.surface is ImpactSurface.Soft or ImpactSurface.Glass ? 0.3f : 1f;
                shape.scratch = Mathf.Clamp01(0.08f + 0.018f * v + 0.2f * sliding) * soft;
                shape.scratchRadius = Mathf.Max(shape.radius * 0.7f, 0.2f + 0.012f * v);
            }
            return shape;
        }

        /// <summary>Pushes vertices around local by push, falling off within radius and stretched along; deterministic, false when nothing moved</summary>
        public static bool Deform(Vector3[] stock, Vector3[] offsets, Vector3[] moved, float[] bodyWeight, Vector3 local, Vector3 push,
            Vector3 along, float radius, float stretch, float limit, float crumple, float scale, bool dent = true, Vector2[] grain = null)
        {
            if (!dent || push.sqrMagnitude <= 0f || radius <= 0f) return false;
            if (stock.Length <= DeformChunk)
                return Deform(stock, offsets, moved, bodyWeight, local, push, along, radius, stretch, limit, crumple, scale, grain, 0, stock.Length);
            // every vertex on its own: the order and the thread make no difference to the result
            int changed = 0;
            System.Threading.Tasks.Parallel.For(0, (stock.Length + DeformChunk - 1) / DeformChunk, k =>
            {
                int from = k * DeformChunk;
                if (Deform(stock, offsets, moved, bodyWeight, local, push, along, radius, stretch, limit, crumple, scale, grain,
                        from, Mathf.Min(stock.Length, from + DeformChunk)))
                    System.Threading.Interlocked.Exchange(ref changed, 1);
            });
            return changed != 0;
        }

        const int DeformChunk = 2048;

        static bool Deform(Vector3[] stock, Vector3[] offsets, Vector3[] moved, float[] bodyWeight, Vector3 local, Vector3 push,
            Vector3 along, float radius, float stretch, float limit, float crumple, float scale, Vector2[] grain, int from, int to)
        {
            float r2 = radius * radius;
            float squash = 1f / Mathf.Max(1f, stretch);
            bool changed = false;
            for (int i = from; i < to; i++)
            {
                Vector3 v = stock[i];
                float d2 = Ellipse(v - local, along, squash);
                if (d2 >= r2) continue;
                float falloff = 1f - d2 / r2;
                falloff *= falloff;
                if (bodyWeight != null) falloff *= bodyWeight[i];
                if (falloff <= 0f) continue;
                // crumple: a smooth ripple from the vertex's own position, so seam copies (and every machine) move alike and no seams
                // open; broad (about 3 per m) so the panel buckles in waves, not spikes from one vertex to the next
                Vector2 g = grain != null ? grain[i] : GrainAt(v, scale);
                float ripple = 1f + crumple * (g.x * 2f - 1f);
                Vector3 offset = offsets[i] + push * (falloff * ripple);
                offsets[i] = Saturate(offset, limit * (1f - crumple * 0.8f + crumple * 1.6f * g.y));
                moved[i] = v + offsets[i];
                changed = true;
            }
            return changed;
        }

        /// <summary>Adds scratch (x) and soot (y) to the mask with the dent's falloff; false when nothing changed</summary>
        public static bool Scratch(Vector3[] stock, List<Vector2> mask, float[] bodyWeight, Vector3 local, Vector3 along, float radius,
            float stretch, float scratch, float soot)
        {
            if (mask == null || radius <= 0f || (scratch <= 0f && soot <= 0f)) return false;
            float r2 = radius * radius;
            float squash = 1f / Mathf.Max(1f, stretch);
            bool changed = false;
            for (int i = 0; i < stock.Length; i++)
            {
                float d2 = Ellipse(stock[i] - local, along, squash);
                if (d2 >= r2) continue;
                float falloff = 1f - d2 / r2;
                if (bodyWeight != null) falloff *= bodyWeight[i];
                if (falloff <= 0f) continue;
                var m = mask[i];
                m.x = Mathf.Min(1f, m.x + scratch * falloff);
                m.y = Mathf.Min(1f, m.y + soot * falloff);
                mask[i] = m;
                changed = true;
            }
            return changed;
        }

        // the noise a vertex crumples by, from its own position: x the ripple, y its push limit (a battered panel stays crumpled).
        // Most of a dent's cost, and the same for every hit: worked out once, in the background, when the car is built
        static Vector2 GrainAt(Vector3 v, float scale) =>
            new(SmoothNoise(v * (3f * scale)), SmoothNoise(v * (4f * scale) + new Vector3(3.1f, 1.7f, 5.3f)));

        /// <summary><see cref="GrainAt"/> for every vertex, for <see cref="Deform(Vector3[],Vector3[],Vector3[],float[],Vector3,Vector3,Vector3,float,float,float,float,float,bool,Vector2[])"/>.</summary>
        public static Vector2[] Grain(Vector3[] stock, float scale)
        {
            var grain = new Vector2[stock.Length];
            for (int i = 0; i < grain.Length; i++) grain[i] = GrainAt(stock[i], scale);
            return grain;
        }

        // eases the offset's length towards limit instead of cutting: free to 60 %, then each push counts less
        static Vector3 Saturate(Vector3 offset, float limit)
        {
            float length = offset.magnitude;
            float knee = limit * 0.6f;
            if (length <= knee || length < 1e-6f) return offset;
            float room = limit - knee;
            float eased = knee + room * (1f - Mathf.Exp(-(length - knee) / room));
            return offset * (eased / length);
        }

        // squared distance with the stretch-axis part shrunk: an ellipse round the hit
        static float Ellipse(Vector3 d, Vector3 along, float squash)
        {
            if (squash >= 0.999f) return d.sqrMagnitude;
            float a = Vector3.Dot(d, along);
            Vector3 across = d - along * a;
            a *= squash;
            return across.sqrMagnitude + a * a;
        }

        /// <summary>Soot round worldPoint (smashed lamp, smoking bonnet), amount at the middle, gone at radius m.</summary>
        public void Soot(Vector3 worldPoint, float radius, float amount)
        {
            if (!float.IsFinite(worldPoint.x + worldPoint.y + worldPoint.z) || !(radius > 0f) || !(amount > 0f)) return;
            foreach (var part in parts)
            {
                if (!part.space || part.gone) continue;
                Vector3 local = part.space.InverseTransformPoint(worldPoint);
                float far = radius / part.scale;
                if (part.reach.SqrDistance(local) >= far * far) continue;
                part.Touch();
                if (Scratch(part.stock, part.mask, part.bodyWeight, local, Vector3.forward, radius / part.scale, 1f, 0f, amount) && part.Own())
                    part.mesh.SetUVs(3, part.mask);
            }
        }

        // the smear a scratch leaves: what was hit (cone's orange, tyre's black); another car leaves none
        void TakeScratchColour(in ImpactEvent e, float strength)
        {
            if (e.surface == ImpactSurface.MetalCar) return;
            Color colour = ImpactSurfaceTable.Current[e.surface].scratchColor;
            if (colour.a <= 0f || strength < scratchColorStrength * 0.6f) return;
            var visuals = GetComponent<CarVisuals>();
            var paint = visuals ? visuals.PaintMaterial : null;
            if (!paint || !paint.HasProperty(ScratchColorId)) return;
            colour.a = 1f;
            paint.SetColor(ScratchColorId, colour);
            scratchColorStrength = strength;
        }

        /// <summary>Back to the stock body: no dents, no scratches, no soot.</summary>
        public void Repair()
        {
            PutOutBlast();
            foreach (var part in parts)
            {
                if (part.moved == null) continue;
                part.bent = part.marked = false;
                Array.Clear(part.offsets, 0, part.offsets.Length);
                Array.Copy(part.stock, part.moved, part.stock.Length);
                if (!part.mesh) continue;
                part.mesh.vertices = part.stock;
                part.mesh.RecalculateNormals();
                part.mesh.RecalculateBounds();
            }
            Amount = 0f;
            dents.Clear();
            taken.Clear();
            ClearPaint();
            Uncrack();
            MendPanels();
            Repaired?.Invoke();
        }

        /// <summary>The paint made good (scratches and soot gone); the dents stay (a repair kit's polish).</summary>
        public void RepairPaint()
        {
            ClearPaint();
            Repaired?.Invoke();
        }

        void ClearPaint()
        {
            foreach (var part in parts)
            {
                if (part.mask == null) continue;
                for (int i = 0; i < part.mask.Count; i++) part.mask[i] = Vector2.zero;
                if (part.mesh) part.mesh.SetUVs(3, part.mask);
            }
            scratchColorStrength = 0f;
        }

        void Update()
        {
            WatchRepairKit();
            UpdateSmoke();
            DrawMend();
            // a fresh round or the lobby starts with a whole car, alike on every machine
            var gm = GameManager.Instance;
            if (!gm || !gm.IsSpawned) return;
            var state = gm.State;
            if (state == lastState) return;
            if (state is GameState.Countdown or GameState.Lobby) Repair();
            lastState = state;
        }

        // a battered engine smokes from the bonnet, more and darker the worse; in the derby (zone wear) the game's own damage drives it:
        // front wear smokes the bonnet (black near the end, a lick of flame), rear wear the back
        void UpdateSmoke()
        {
            SmokeFlow.Part(smoke);
            SmokeFlow.Part(rearSmoke);
            if (!car) car = GetComponent<CarController>();
            bool alive = car && car.IsInWorld;
            var wear = car ? car.Wear : Vector4.zero;
            bool derby = wear != Vector4.zero;
            bool burning = car && car.Burning;
            float front = derby ? Mathf.InverseLerp(0.35f, 1f, wear.x) : Mathf.InverseLerp(smokeFrom, 1f, Amount);
            bool frontOn = alive && (burning || (derby ? wear.x >= 0.35f : Amount >= smokeFrom));
            if (burning) front = Mathf.Max(front, 0.95f);
            DriveSmoke(ref smoke, frontOn, front, localCentre + new Vector3(0f, localExtents.y * 0.6f, localExtents.z * 0.65f));
            float rear = derby ? Mathf.InverseLerp(0.5f, 1f, wear.y) : 0f;
            bool rearOn = alive && derby && wear.y >= 0.5f;
            DriveSmoke(ref rearSmoke, rearOn, rear * 0.7f, localCentre + new Vector3(0f, -localExtents.y * 0.3f, -localExtents.z * 0.95f));
            if (alive && (burning || (derby && wear.x >= 0.85f)) && Time.time >= nextFlame)
            {
                nextFlame = Time.time + (burning ? UnityEngine.Random.Range(0.18f, 0.5f) : UnityEngine.Random.Range(0.35f, 1.2f));
                FxBursts.Flame(transform.TransformPoint(localCentre + new Vector3(0f, localExtents.y * 0.7f, localExtents.z * 0.6f)), 0.5f);
            }
        }

        ParticleSystem rearSmoke;
        float nextFlame;

        void DriveSmoke(ref ParticleSystem system, bool on, float level, Vector3 localPosition)
        {
            if (!on)
            {
                if (system)
                {
                    var off = system.emission;
                    off.enabled = false;
                }
                return;
            }
            if (!system) system = CreateSmoke();
            if (!system) return;
            system.transform.localPosition = localPosition;
            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = Mathf.Lerp(4f, 26f, level);
            var main = system.main;
            float grey = Mathf.Lerp(0.55f, 0.08f, level);
            main.startColor = new Color(grey, grey, grey, Mathf.Lerp(0.35f, 0.7f, level));
        }

        // the derby repair kit mends every zone at once: seen as wear falling on 3+ zones together; paint is made good with it
        Vector4 lastWear;
        void WatchRepairKit()
        {
            if (!car) car = GetComponent<CarController>();
            if (!car) return;
            var wear = car.Wear;
            int mended = 0;
            for (int i = 0; i < 4; i++)
                if (lastWear[i] - wear[i] > 0.05f) mended++;
            lastWear = wear;
            // only mid-round: wear cleared at a round's end is not a kit
            var gm = GameManager.Instance;
            if (mended < 3 || !gm || gm.State != GameState.Playing) return;
            RepairPaint();
            ShowMend();
        }

        /// <summary>Green crosses off the body and a line of light over it: a repair kit at work. The mending is <see cref="Repair"/>'s.</summary>
        public void ShowMend()
        {
            var at = transform.TransformPoint(localCentre);
            FxBursts.Repair(at, Mathf.Max(2f, localExtents.magnitude));
            mendShell = new CarShell(gameObject);
            mendAt = Time.time;
        }

        // the mend seen on the car itself: a line of green light sweeping it from the wheels to the roof (twice)
        const float MendSweep = 0.55f;
        CarShell mendShell;
        float mendAt;

        void DrawMend()
        {
            if (mendShell == null) return;
            float k = (Time.time - mendAt) / (MendSweep * 2f);
            if (k >= 1f)
            {
                mendShell = null;
                return;
            }
            mendShell.Draw(CarShell.Overlay, new Color(0.35f, 1.6f, 0.6f, 1f), 1f - k * k * k, 0f, Mathf.Repeat(k * 2f, 1f));
        }

        ParticleSystem CreateSmoke()
        {
            var fx = GetComponent<CarFx>();
            var material = fx ? fx.SmokeMaterial : null;
            if (!material) return null;
            var go = new GameObject("EngineSmoke");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.gravityModifier = -0.15f;
            main.maxParticles = 120;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            if (FxLibrary.Dress(ps, FxKind.Smoke, 0.2f))
            {
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var spin = ps.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            }
            else go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            ps.Play();
            return ps;
        }

        void OnDestroy()
        {
            Snuff(blastFire);
            Release();
        }

        void Release()
        {
            foreach (var part in parts)
            {
                if (part.mesh) Destroy(part.mesh);
                part.GiveBack();
            }
            parts.Clear();
            Uncrack();
            DropCracked();
            glass.Clear();
        }

        void DropCracked()
        {
            TryGetComponent(out CarVisuals visuals);
            foreach (var g in glass)
            {
                if (!g.cracked) continue;
                if (visuals) visuals.GrimedMaterials.Remove(g.cracked);
                Destroy(g.cracked);
            }
        }

        static float Hash(Vector3 p)
        {
            float h = Mathf.Sin(Vector3.Dot(p, new Vector3(12.9898f, 78.233f, 37.719f))) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        // value noise 0..1, smooth between whole-number points: neighbouring vertices get near values
        static float SmoothNoise(Vector3 p)
        {
            Vector3 i = new(Mathf.Floor(p.x), Mathf.Floor(p.y), Mathf.Floor(p.z));
            Vector3 f = p - i;
            f = new Vector3(f.x * f.x * (3f - 2f * f.x), f.y * f.y * (3f - 2f * f.y), f.z * f.z * (3f - 2f * f.z));
            float Corner(float x, float y, float z) => Hash(i + new Vector3(x, y, z));
            float x00 = Mathf.Lerp(Corner(0, 0, 0), Corner(1, 0, 0), f.x), x10 = Mathf.Lerp(Corner(0, 1, 0), Corner(1, 1, 0), f.x);
            float x01 = Mathf.Lerp(Corner(0, 0, 1), Corner(1, 0, 1), f.x), x11 = Mathf.Lerp(Corner(0, 1, 1), Corner(1, 1, 1), f.x);
            return Mathf.Lerp(Mathf.Lerp(x00, x10, f.y), Mathf.Lerp(x01, x11, f.y), f.z);
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = FindDeep(child, name);
                if (found) return found;
            }
            return null;
        }
    }
}

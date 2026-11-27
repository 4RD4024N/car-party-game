using CarParty.Localization;
using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Cars;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The minefield race: a long, walled strip of dirt marked in squares, mines hidden under many of them, the finish at
    /// the far end. A car on a mine is thrown back and up and stalls for a moment; the mine is spent, its crater left
    /// for all to see. Every square a car has crossed safely is marked with its tyre tracks, so the ones behind learn the
    /// way from the ones in front - or from where they blew up. There is always a way through. The first car over the
    /// finish line scores; the rest get a little longer to come in.
    /// <para>
    /// Where the mines are is the host's alone; the squares as everyone sees them - untouched, crossed, blown - are
    /// <see cref="PartyModeNet"/> cells, and the blasts its <see cref="PartyModeNet.Boom"/>.
    /// </para>
    /// </summary>
    public partial class MineRaceMode : GameMode
    {
        [Header("Track")]
        [SerializeField] Vector3 center = new(-2800f, 300f, 0f);
        [SerializeField] int columns = 8;
        [SerializeField] int rows = 100;
        [SerializeField] float cell = 5f;

        [Header("Rules")]
        [Tooltip("Share of the squares off the safe ways that hide a mine.")]
        [SerializeField, Range(0f, 0.6f)] float mineShare = 0.3f;
        [SerializeField] float stallSeconds = 1.2f;
        [Tooltip("Seconds the others get to finish once the first car is in.")]
        [SerializeField] float afterFirst = 20f;

        const byte Untouched = 0, Crossed = 1, Blown = 2;

        static readonly Color Dirt = new(0.4f, 0.33f, 0.24f);
        static readonly Color Concrete = new(0.5f, 0.5f, 0.5f);
        static readonly Color Warning = new(0.9f, 0.75f, 0.1f);

        Transform root;
        GameObject[] marks;
        byte[] shown;
        Mesh[] sandMeshes;
        MeshCollider[] sandColliders;
        Material sandMaterial;
        struct TyreSample { public Vector3 left, right, center; public float distance; }
        struct TyreSegment { public Vector3 a, b, c, d, center; public float v0, v1, intensity; }
        readonly Dictionary<CarController.Wheel, TyreSample> tyreLast = new();
        readonly List<TyreSegment> tyreSegments = new();
        readonly HashSet<CarController.Wheel> activeTyres = new();
        Mesh tyreMesh;
        Material tyreMaterial;
        ParticleSystem sandSpray;
        readonly Dictionary<CarController.Wheel, float> sandEmission = new();
        const int MaxTrailSegments = 4000;
        bool wasTrailRound;
        const int SandChunkRows = 10;
        const int SandStep = 1;
        const int RiskRows = 8; // 40 m at the default cell size
        int RiskSections => (rows + RiskRows - 1) / RiskRows;


        // Host
        bool[] mines;
        readonly List<NetworkPlayer> finished = new();
        readonly Dictionary<NetworkPlayer, Vector3> lastSafe = new();
        readonly Dictionary<NetworkPlayer, Pose> previousPosition = new();
        readonly Dictionary<NetworkPlayer, float> stalledUntil = new();
        readonly Dictionary<NetworkPlayer, int> blownUp = new(); // mines driven onto, per player, for the match's titles
        bool playing;

        float HalfWidth => columns * cell * 0.5f;
        float HalfLength => rows * cell * 0.5f;
        int CellCount => columns * rows;

        public override string DisplayName => Loc.T("mode.mine.name");
        public override string Instructions => ArenaInstructions;

        public override bool IsRoundOver
        {
            get
            {
                if (TimeRemaining <= 0f) return true;
                if (!playing) return false;
                var racing = (Players ?? new List<NetworkPlayer>()).Where(p => p && p.IsInWorld).ToList();
                return racing.Count > 0 && racing.All(finished.Contains);
            }
        }

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in finished)
                if (p) yield return ("feat.mine.finish", "featunit.mine.finish", p, 1f);
            foreach (var (p, count) in blownUp)
                if (p && count > 0) yield return ("feat.mine.blown", "featunit.mine.blown", p, count);
        }

        protected override bool BuildsMap => true;

        protected override void ClearMap()
        {
            if (root) Destroy(root.gameObject);
            root = null;
            salt = null;
            marks = null;
            shown = null;
            if (sandMeshes != null) foreach (var mesh in sandMeshes) if (mesh) Destroy(mesh);
            sandMeshes = null;
            sandColliders = null;
            if (sandMaterial) Destroy(sandMaterial);
            sandMaterial = null;
            tyreLast.Clear();
            tyreSegments.Clear();
            activeTyres.Clear();
            sandEmission.Clear();
            sandSpray = null;
            if (tyreMesh) Destroy(tyreMesh);
            if (tyreMaterial) Destroy(tyreMaterial);
            tyreMesh = null;
            tyreMaterial = null;
            wasTrailRound = false;
        }

        // ================= The track (every machine) =================

        Vector3 CellMiddle(int index)
        {
            int c = index % columns, r = index / columns;
            return center + new Vector3((c + 0.5f) * cell - HalfWidth, 0f, (r + 0.5f) * cell - HalfLength);
        }

        // Stable, continuous offsets derived from the host's seed; no random state is shared with other systems.
        Vector3 MinePosition(int index)
        {
            if (MineRetroOn) return CellMiddle(index);
            uint seed = (uint)(PartyModeNet.Instance ? PartyModeNet.Instance.MazeSeed : 1);
            uint h = unchecked((uint)index * 747796405u + seed * 2891336453u + 277803737u);
            h ^= h >> 16; h *= 2246822519u; h ^= h >> 13;
            float x = ((h & 65535u) / 65535f - 0.5f) * cell * 0.7f;
            h ^= h >> 15; h *= 3266489917u; h ^= h >> 16;
            float z = ((h & 65535u) / 65535f - 0.5f) * cell * 0.7f;
            Vector3 position = CellMiddle(index) + new Vector3(x, 0f, z);
            position.y += SandBaseHeight(position.x, position.z);
            return position;
        }

        // Seeded by the shared round seed and mine index: every client reconstructs the same crater.
        float CraterRandom(int index, uint salt)
        {
            uint seed = (uint)(PartyModeNet.Instance ? PartyModeNet.Instance.MazeSeed : 1);
            uint h = unchecked((uint)index * 747796405u + seed * 2891336453u + salt * 277803737u);
            h ^= h >> 16; h = unchecked(h * 2246822519u); h ^= h >> 13;
            h = unchecked(h * 3266489917u); h ^= h >> 16;
            return (h & 0x00ffffffu) / 16777215f;
        }

        float CraterRadius(int index) => Mathf.Lerp(2.6f, 5.2f, CraterRandom(index, 1));

        // Elliptical basins with a gently uneven outline; the value also drives the sand shader's exposed layer.
        float CraterDepression(int index, Vector3 offset)
        {
            float angle = CraterRandom(index, 2) * Mathf.PI * 2f;
            float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);
            float x = ca * offset.x - sa * offset.z, z = sa * offset.x + ca * offset.z;
            float aspect = Mathf.Lerp(0.72f, 1.18f, CraterRandom(index, 3));
            float theta = Mathf.Atan2(z, x);
            float phase = CraterRandom(index, 4) * Mathf.PI * 2f;
            float roughness = Mathf.Lerp(0.02f, 0.18f, CraterRandom(index, 5));
            float outline = 1f + roughness * (0.65f * Mathf.Sin(theta * 3f + phase) + 0.35f * Mathf.Sin(theta * 5f - phase));
            float distance = Mathf.Sqrt(x * x + z * z / (aspect * aspect));
            float t = Mathf.Clamp01(1f - distance / (CraterRadius(index) * outline));
            return t * t * (3f - 2f * t);
        }

        int CellAt(Vector3 position)
        {
            Vector3 local = position - center;
            int c = Mathf.FloorToInt((local.x + HalfWidth) / cell), r = Mathf.FloorToInt((local.z + HalfLength) / cell);
            if (c < 0 || r < 0 || c >= columns || r >= rows) return -1;
            return r * columns + c;
        }

        void BuildTrack()
        {
            root = ArenaKit.Root("MineField");
            float length = HalfLength * 2f + 70f;
            // Keep the approach and finish outside the deformable field solid.
            ArenaKit.Box(root, "StartFloor", center + new Vector3(0f, -0.5f, -HalfLength - 15f), new Vector3(HalfWidth * 2f + 12f, 1f, 30f), Dirt);
            ArenaKit.Box(root, "FinishFloor", center + new Vector3(0f, -0.5f, HalfLength + 20f), new Vector3(HalfWidth * 2f + 12f, 1f, 40f), Dirt);
            BuildSand();
            BuildTyreTrails();
            var flat = new FlatMarks();
            // The start and the finish: concrete strips, a chequered line, an arch over each.
            flat.Add(Concrete, center + new Vector3(0f, 0.015f, -HalfLength - 15f), HalfWidth * 2f, 30f);
            flat.Add(Concrete, center + new Vector3(0f, 0.015f, HalfLength + 20f), HalfWidth * 2f, 40f);
            for (int k = 0; k < columns * 2; k++)
                for (int row = 0; row < 2; row++)
                    flat.Add((k + row) % 2 == 0 ? Color.white : Color.black,
                        center + new Vector3((k + 0.5f) * cell * 0.5f - HalfWidth, 0.03f, HalfLength + (row + 0.5f) * 1.25f), cell * 0.5f, 1.25f);
            flat.Build(root);
            foreach (float z in new[] { -HalfLength, HalfLength })
            {
                foreach (float s in new[] { -1f, 1f })
                    ArenaKit.Box(root, "ArchPost", center + new Vector3(s * (HalfWidth + 1.5f), 4f, z), new Vector3(1.5f, 8f, 1.5f), Concrete, art: "MineArchPost");
                ArenaKit.Box(root, "Arch", center + new Vector3(0f, 8.5f, z), new Vector3(HalfWidth * 2f + 5f, 1.5f, 1.5f), Warning, collider: false,
                    art: z > 0f ? "MineFinishArch" : "MineStartArch");
            }

            // The walls the whole way, warning signs and wire beyond them, an end wall behind the start and the finish.
            foreach (float s in new[] { -1f, 1f })
            {
                ArenaKit.Box(root, "MineWall", center + new Vector3(s * (HalfWidth + 0.6f), 1f, 5f), new Vector3(1.2f, 2f, length), Concrete, art: "MineWall");
                for (float z = -HalfLength; z <= HalfLength; z += 40f)
                    ArenaKit.Box(root, "MineSign", center + new Vector3(s * (HalfWidth + 3f), 1.5f, z + 20f), new Vector3(1.4f, 3f, 0.2f), Warning,
                        Quaternion.LookRotation(new Vector3(-s, 0f, 0f)), collider: false, art: "MineSign");
                for (float z = -HalfLength; z <= HalfLength; z += 20f)
                    ArenaKit.Box(root, "Wire", center + new Vector3(s * (HalfWidth + 5f), 0.75f, z), new Vector3(0.6f, 1.5f, 20f), Concrete, collider: false, art: "MineWire");
            }
            ArenaKit.LongBox(root, "EndWall", center + new Vector3(0f, 1f, -HalfLength - 30.6f), new Vector3(HalfWidth * 2f + 2.4f, 2f, 1.2f), Concrete, "MineWall");
            ArenaKit.LongBox(root, "EndWall", center + new Vector3(0f, 1f, HalfLength + 40.6f), new Vector3(HalfWidth * 2f + 2.4f, 2f, 1.2f), Concrete, "MineWall");

            marks = new GameObject[CellCount];
            shown = new byte[CellCount];
        }

        // Every machine: tyre tracks on the squares crossed, a crater where a mine went off.
        void Update()
        {
            if (marks == null) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool mine = net && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd
                        && net.CellCount == CellCount;
            bool[] dirty = null;
            List<int> newCraters = null;
            for (int i = 0; i < CellCount; i++)
            {
                byte state = mine ? net.Cell(i) : Untouched;
                if (state == shown[i]) continue;
                if (state == Blown || shown[i] == Blown)
                {
                    if (state == Blown) (newCraters ??= new List<int>()).Add(i);
                    dirty ??= new bool[sandMeshes.Length];
                    int chunk = (i / columns) / SandChunkRows;
                    dirty[chunk] = true;
                    // A crater can cross a chunk boundary.
                    if (chunk > 0) dirty[chunk - 1] = true;
                    if (chunk + 1 < dirty.Length) dirty[chunk + 1] = true;
                }
                shown[i] = state;
                if (marks[i]) Destroy(marks[i]);
                marks[i] = state switch
                {
                    Crossed => null,
                    Blown => null,
                    _ => null,
                };
            }
            if (dirty != null)
            {
                RefreshSand(dirty);
                ReprojectTyreTrails(dirty, newCraters);
                salt?.OnCells(shown, Blown, MinePosition, CraterRadius);
            }
            bool trailRound = mine && gm.State == GameState.Playing;
            if (trailRound && !wasTrailRound)
            {
                tyreSegments.Clear();
                tyreLast.Clear();
                sandEmission.Clear();
                if (sandSpray) sandSpray.Clear();
                if (tyreMesh) tyreMesh.Clear();
            }
            wasTrailRound = trailRound;
            if (trailRound) UpdateTrails();
            else { tyreLast.Clear(); sandEmission.Clear(); }
        }

        // Vary the section density from the shared round seed.
        int RiskLevel(int section)
        {
            if (section == 0) return 1;
            int group = (section - 1) / 3, slot = (section - 1) % 3;
            int offset = Mathf.Min(2, Mathf.FloorToInt(CraterRandom(group, 90) * 3f));
            return 1 + (slot + offset) % 3;
        }

        // Fixed world-space noise makes neighbouring chunks and all clients agree, without network traffic.
        // Flatten near the start and finish so the height field meets the concrete approaches.
        float SandBaseHeight(float x, float z)
        {
            if (salt != null) return 0f; // a flat crust
            float lx = x - center.x, lz = z - center.z;
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((HalfLength - Mathf.Abs(lz)) / 12f));
            float dunes = Mathf.PerlinNoise(lx * 0.035f + 17.2f, lz * 0.035f + 41.7f) - 0.5f;
            float detail = Mathf.PerlinNoise(lx * 0.095f + 63f, lz * 0.095f + 12f) - 0.5f;
            return (dunes * 1.1f + detail * 0.18f) * fade;
        }

        // A height field per short strip. All peers rebuild from the replicated blown cells, including late joins.
        void BuildSand()
        {
            int chunks = (rows + SandChunkRows - 1) / SandChunkRows;
            sandMeshes = new Mesh[chunks];
            sandColliders = new MeshCollider[chunks];
            var shader = Resources.Load<Shader>("Shaders/MineSand");
            if (shader)
            {
                sandMaterial = new Material(shader) { name = "MineSand_Runtime" };
                if (Savanna) MineSavannaArena.TintSand(sandMaterial);
                if (salt != null)
                {
                    sandMaterial.SetColor("_SandColor", MineSaltArena.Mud);
                    sandMaterial.SetColor("_DeepColor", MineSaltArena.MudDeep);
                }
                var library = CarParty.Fx.SurfaceLibrary.Instance;
                if (library)
                {
                    for (int i = 0; i < library.SurfaceNames.Count; i++)
                    {
                        if (library.SurfaceNames[i] != "Sand") continue;
                        library.Bind(sandMaterial);
                        sandMaterial.SetFloat("_SurfaceIndex", i);
                        sandMaterial.SetFloat("_HasSand", 1f);
                        break;
                    }
                }
            }
            for (int k = 0; k < chunks; k++)
            {
                var go = new GameObject("Sand_" + k);
                go.transform.SetParent(root, false);
                go.transform.position = center + new Vector3(-HalfWidth, 0f, -HalfLength + k * SandChunkRows * cell);
                var mesh = new Mesh { name = "MineSand_" + k };
                mesh.MarkDynamic();
                sandMeshes[k] = mesh;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = sandMaterial ? sandMaterial : ArenaKit.Lit(Dirt);
                sandColliders[k] = go.AddComponent<MeshCollider>();
            }
            RefreshSand();
        }

        void RefreshSand(bool[] dirty = null)
        {
            if (sandMeshes == null) return;
            int nx = Mathf.CeilToInt(columns * cell / SandStep);
            for (int k = 0; k < sandMeshes.Length; k++)
            {
                if (dirty != null && !dirty[k]) continue;
                int nz = Mathf.CeilToInt(Mathf.Min(SandChunkRows, rows - k * SandChunkRows) * cell / SandStep);
                float width = columns * cell, length = Mathf.Min(SandChunkRows, rows - k * SandChunkRows) * cell;
                var vertices = new Vector3[(nx + 1) * (nz + 1)];
                var uv = new Vector2[vertices.Length];
                var triangles = new List<int>(nx * nz * 6);
                var colors = new Color[vertices.Length];
                for (int z = 0; z <= nz; z++) for (int x = 0; x <= nx; x++)
                {
                    float px = x * width / nx, pz = z * length / nz;
                    Vector3 world = center + new Vector3(-HalfWidth + px, 0f, -HalfLength + k * SandChunkRows * cell + pz);
                    float height = SandBaseHeight(world.x, world.z);
                    float crater = 0f;
                    if (shown != null)
                    {
                        int c0 = Mathf.FloorToInt(px / cell), r0 = Mathf.FloorToInt((world.z - center.z + HalfLength) / cell);
                        for (int r = Mathf.Max(0, r0 - 2); r <= Mathf.Min(rows - 1, r0 + 2); r++)
                            for (int c = Mathf.Max(0, c0 - 2); c <= Mathf.Min(columns - 1, c0 + 2); c++)
                            {
                                int i = r * columns + c;
                                if (shown[i] != Blown) continue;
                                Vector3 mid = MinePosition(i);
                                Vector3 offset = world - mid;
                                // Maximum extent is under 7.3 m, including the irregular outline.
                                if (offset.x * offset.x + offset.z * offset.z > 7.4f * 7.4f) continue;
                                float depression = CraterDepression(i, offset);
                                float depth = Mathf.Lerp(0.7f, 2.1f, CraterRandom(i, 6));
                                height -= depth * depression;
                                crater = Mathf.Max(crater, depression);
                            }
                    }
                    int v = z * (nx + 1) + x;
                    vertices[v] = new Vector3(px, height, pz);
                    colors[v] = new Color(crater, 0f, 0f, 1f);
                    uv[v] = new Vector2(px / 5f, (pz + k * SandChunkRows * cell) / 5f);
                    if (x == nx || z == nz) continue;
                    if (salt != null && !salt.Field.HasFloorAt(world + new Vector3(0.5f, 0f, 0.5f))) continue;
                    if (Savanna && !MineSavannaLayout.SandAt(px + 0.5f - HalfWidth, -HalfLength + k * SandChunkRows * cell + pz + 0.5f)) continue;
                    int next = v + nx + 1;
                    triangles.Add(v); triangles.Add(next); triangles.Add(v + 1);
                    triangles.Add(v + 1); triangles.Add(next); triangles.Add(next + 1);
                }
                var mesh = sandMeshes[k];
                mesh.Clear(); mesh.vertices = vertices; mesh.uv = uv; mesh.colors = colors;
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                sandColliders[k].sharedMesh = null;
                sandColliders[k].sharedMesh = mesh;
            }
        }

        void BuildTyreTrails()
        {
            var shader = Resources.Load<Shader>("Shaders/MineTyreTrace");
            if (!shader) return;
            tyreMaterial = new Material(shader) { name = "MineTyreTrace_Runtime" };
            if (salt != null) tyreMaterial.SetColor("_TraceColor", MineSaltArena.TrailColour);
            var go = new GameObject("SandTyreTrails");
            go.transform.SetParent(root, false);
            tyreMesh = new Mesh { name = "SandTyreTrails" };
            tyreMesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = tyreMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = tyreMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // Geometry is built from actual wheel contacts, including the ground probes on remote cars.
        void UpdateTrails()
        {
            if (!tyreMesh || sandColliders == null) return;
            bool changed = false;
            activeTyres.Clear();
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || !p.Car || !p.IsInWorld || p.TeleportPending) continue;
                var car = p.Car;
                foreach (var wheel in car.Wheels)
                {
                    if (wheel == null || !wheel.anchor || !wheel.grounded) continue;
                    Vector3 origin = wheel.anchor.position;
                    int chunk = Mathf.FloorToInt((origin.z - center.z + HalfLength) / (SandChunkRows * cell));
                    if (chunk < 0 || chunk >= sandColliders.Length) continue;
                    var ray = new Ray(origin, -car.transform.up);
                    float reach = Mathf.Max(0.5f, wheel.suspensionLength + car.WheelRadius + 0.3f);
                    if (!sandColliders[chunk].Raycast(ray, out var hit, reach)) continue;
                    activeTyres.Add(wheel);
                    Vector3 point = hit.point;
                    EmitSand(car, wheel, hit);
                    if (!tyreLast.TryGetValue(wheel, out var last))
                    {
                        tyreLast[wheel] = new TyreSample { center = point };
                        continue;
                    }
                    Vector3 delta = point - last.center;
                    float length = delta.magnitude;
                    if (length < 0.35f) continue;
                    if (length > 3f) { tyreLast[wheel] = new TyreSample { center = point }; continue; }
                    Vector3 side = Vector3.Cross(hit.normal, delta.normalized).normalized * 0.19f;
                    if (!SandPoint(point - side, out var left) || !SandPoint(point + side, out var right))
                    { tyreLast.Remove(wheel); continue; }
                    left += Vector3.up * TrailLift; right += Vector3.up * TrailLift;
                    if (last.left != Vector3.zero)
                    {
                        float slip = Mathf.Max(wheel.slide, Mathf.Clamp01(Mathf.Abs(Vector3.Dot(car.transform.right, car.Velocity)) / 6f));
                        tyreSegments.Add(new TyreSegment { a = last.left, b = last.right, c = left, d = right,
                            center = (last.center + point) * 0.5f, v0 = last.distance, v1 = last.distance + length,
                            intensity = Mathf.Lerp(0.65f, 1f, Mathf.Clamp01(slip)) });
                        changed = true;
                    }
                    tyreLast[wheel] = new TyreSample { center = point, left = left, right = right, distance = last.distance + length };
                }
            }
            foreach (var wheel in tyreLast.Keys.Where(w => !activeTyres.Contains(w)).ToList()) tyreLast.Remove(wheel);
            foreach (var wheel in sandEmission.Keys.Where(w => !activeTyres.Contains(w)).ToList()) sandEmission.Remove(wheel);
            if (tyreSegments.Count > MaxTrailSegments)
            { tyreSegments.RemoveRange(0, tyreSegments.Count - MaxTrailSegments); changed = true; }
            if (changed) RebuildTyreMesh();
        }

        // One shared world-space system keeps particles behind the cars and limits the effect's cost.
        void EmitSand(CarController car, CarController.Wheel wheel, RaycastHit hit)
        {
            Vector3 velocity = Vector3.ProjectOnPlane(car.Velocity, hit.normal);
            float speed = velocity.magnitude;
            float slip = Mathf.Max(wheel.slide, Mathf.Clamp01(Mathf.Abs(Vector3.Dot(car.transform.right, velocity)) / 6f));
            if (speed < 1.5f && slip < 0.15f) { sandEmission.Remove(wheel); return; }
            if (!sandSpray)
            {
                var fx = car.GetComponent<CarParty.Fx.CarFx>();
                if (!fx || !fx.SmokeMaterial || !root) return;
                var go = new GameObject("MineSandSpray");
                go.transform.SetParent(root, false);
                sandSpray = go.AddComponent<ParticleSystem>();
                sandSpray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = sandSpray.main;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 600;
                main.gravityModifier = 0.1f;
                var emission = sandSpray.emission;
                emission.enabled = false;
                var shape = sandSpray.shape;
                shape.enabled = false;
                var size = sandSpray.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.8f));
                var colour = sandSpray.colorOverLifetime;
                colour.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
                colour.color = gradient;
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = fx.SmokeMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                sandSpray.Play();
            }
            float strength = Mathf.Clamp01(speed / 18f + slip * 0.55f);
            float accumulated = sandEmission.GetValueOrDefault(wheel) + Mathf.Lerp(9f, 25f, strength) * Time.deltaTime;
            int count = Mathf.Min(5, Mathf.FloorToInt(accumulated));
            sandEmission[wheel] = Mathf.Min(1f, accumulated - count);
            if (count == 0) return;
            Vector3 backward = speed > 0.3f ? -velocity.normalized : -car.transform.forward;
            for (int i = 0; i < count; i++)
            {
                var puff = new ParticleSystem.EmitParams
                {
                    position = hit.point + hit.normal * 0.24f + backward * Random.Range(0.2f, 0.5f),
                    velocity = backward * Random.Range(1.5f, 3.0f) + hit.normal * Random.Range(0.8f, 1.7f)
                               + car.transform.right * Random.Range(-0.55f, 0.55f),
                    startSize = Random.Range(0.4f, 0.65f) * Mathf.Lerp(0.85f, 1.25f, strength),
                    startLifetime = Random.Range(0.7f, 1.15f),
                    startColor = salt != null
                        ? new Color(MineSaltArena.DustColour.r, MineSaltArena.DustColour.g, MineSaltArena.DustColour.b, Mathf.Lerp(0.42f, 0.65f, strength))
                        : new Color(0.76f, 0.60f, 0.40f, Mathf.Lerp(0.42f, 0.65f, strength)),
                    rotation = Random.Range(0f, 360f),
                };
                sandSpray.Emit(puff, 1);
            }
        }

        bool SandPoint(Vector3 point, out Vector3 ground)
        {
            ground = point;
            if (MineRetroOn) { ground.y = center.y; return true; }
            if (sandColliders == null) return false;
            int chunk = Mathf.FloorToInt((point.z - center.z + HalfLength) / (SandChunkRows * cell));
            if (chunk < 0 || chunk >= sandColliders.Length) return false;
            var ray = new Ray(new Vector3(point.x, center.y + 5f, point.z), Vector3.down);
            if (!sandColliders[chunk].Raycast(ray, out var hit, 10f)) return false;
            ground = hit.point;
            return true;
        }

        // Deformed chunks change height: keep surviving tracks attached to the new collider, including crater slopes.
        void ReprojectTyreTrails(bool[] dirty, List<int> newCraters)
        {
            tyreLast.Clear(); // never join a previous sample across a freshly changed surface
            if (!tyreMesh || tyreSegments.Count == 0) return;
            var updated = new List<TyreSegment>(tyreSegments.Count);
            foreach (var segment in tyreSegments)
            {
                int first = Mathf.FloorToInt((Mathf.Min(segment.a.z, segment.b.z, segment.c.z, segment.d.z) - center.z + HalfLength) / (SandChunkRows * cell));
                int last = Mathf.FloorToInt((Mathf.Max(segment.a.z, segment.b.z, segment.c.z, segment.d.z) - center.z + HalfLength) / (SandChunkRows * cell));
                bool affected = false;
                for (int k = Mathf.Max(0, first); k <= Mathf.Min(dirty.Length - 1, last); k++) affected |= dirty[k];
                if (!affected) { updated.Add(segment); continue; }
                Vector3 start = (segment.a + segment.b) * 0.5f, end = (segment.c + segment.d) * 0.5f;
                int parts = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(start, end) / 0.5f), 1, 8);
                for (int part = 0; part < parts; part++)
                {
                    float t0 = (float)part / parts, t1 = (float)(part + 1) / parts;
                    Vector3 a = Vector3.Lerp(segment.a, segment.c, t0), b = Vector3.Lerp(segment.b, segment.d, t0);
                    Vector3 c = Vector3.Lerp(segment.a, segment.c, t1), d = Vector3.Lerp(segment.b, segment.d, t1);
                    Vector3 middle = (a + b + c + d) * 0.25f;
                    bool erased = false;
                    if (newCraters != null) foreach (int index in newCraters)
                    {
                        Vector3 offset = middle - MinePosition(index);
                        if (offset.x * offset.x + offset.z * offset.z < 7.4f * 7.4f && CraterDepression(index, offset) > 0.55f)
                        { erased = true; break; }
                    }
                    if (erased || !SandPoint(a, out a) || !SandPoint(b, out b) || !SandPoint(c, out c) || !SandPoint(d, out d)) continue;
                    Vector3 lift = Vector3.up * TrailLift;
                    updated.Add(new TyreSegment { a = a + lift, b = b + lift, c = c + lift, d = d + lift,
                        center = (a + b + c + d) * 0.25f, v0 = Mathf.Lerp(segment.v0, segment.v1, t0),
                        v1 = Mathf.Lerp(segment.v0, segment.v1, t1), intensity = segment.intensity });
                }
            }
            if (updated.Count > MaxTrailSegments) updated.RemoveRange(0, updated.Count - MaxTrailSegments);
            tyreSegments.Clear();
            tyreSegments.AddRange(updated);
            RebuildTyreMesh();
        }

        void RebuildTyreMesh()
        {
            if (!tyreMesh) return;
            var vertices = new List<Vector3>(tyreSegments.Count * 4);
            var uv = new List<Vector2>(tyreSegments.Count * 4);
            var colors = new List<Color>(tyreSegments.Count * 4);
            var indices = new List<int>(tyreSegments.Count * 6);
            foreach (var s in tyreSegments)
            {
                int v = vertices.Count;
                vertices.Add(s.a); vertices.Add(s.b); vertices.Add(s.c); vertices.Add(s.d);
                uv.Add(new Vector2(0, s.v0)); uv.Add(new Vector2(1, s.v0));
                uv.Add(new Vector2(0, s.v1)); uv.Add(new Vector2(1, s.v1));
                var color = new Color(1, 1, 1, s.intensity);
                colors.Add(color); colors.Add(color); colors.Add(color); colors.Add(color);
                indices.Add(v); indices.Add(v + 2); indices.Add(v + 1);
                indices.Add(v + 1); indices.Add(v + 2); indices.Add(v + 3);
            }
            tyreMesh.Clear(); tyreMesh.SetVertices(vertices); tyreMesh.SetUVs(0, uv); tyreMesh.SetColors(colors);
            tyreMesh.SetTriangles(indices, 0); tyreMesh.RecalculateBounds();
        }

        // ================= Round (host) =================

        public override Pose GetSpawnPose(int slot)
        {
            if (MineRetroOn) return MineRetroSpawn(slot);
            if (Savanna) return MineSavannaArena.SpawnPose(center, slot);
            if (salt != null) return MineSaltField.SpawnPose(slot);
            int i = Mathf.Abs(slot);
            float x = ((i % columns) + 0.5f) * cell - HalfWidth;
            float z = -HalfLength - 8f - (i / columns) * 7f;
            return new Pose(center + new Vector3(x, 0.6f, z), Quaternion.identity);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            finished.Clear();
            lastSafe.Clear();
            previousPosition.Clear();
            stalledUntil.Clear();
            blownUp.Clear();
            playing = false;
            var net = PartyModeNet.Instance;
            if (net) { net.SetMazeSeed(Random.Range(1, int.MaxValue)); net.ResetCells(CellCount); }
            LayMines();
        }

        // Two winding safe ways from start to finish, mines under a share of everything else (none in the first and
        // last rows).
        void LayMines()
        {
            if (MineRetroOn) { LayMineRetro(); return; }
            if (salt != null)
            {
                mines = salt.Field.LayMines(mineShare, RiskLevel, new System.Random(Random.Range(1, int.MaxValue)));
                return;
            }
            mines = new bool[CellCount];
            if (Savanna)
            {
                MineSavannaLayout.LayMines(mines, new System.Random(Random.Range(int.MinValue, int.MaxValue)), mineShare / 0.3f);
                return;
            }
            var safe = new bool[CellCount];
            for (int way = 0; way < 2; way++)
            {
                int c = Random.Range(0, columns);
                for (int r = 0; r < rows; r++)
                {
                    safe[r * columns + c] = true;
                    float roll = Random.value;
                    int next = Mathf.Clamp(c + (roll < 0.25f ? -1 : roll > 0.75f ? 1 : 0), 0, columns - 1);
                    if (next != c) safe[r * columns + next] = true; // a sideways step is safe on both squares
                    c = next;
                }
            }
            // Each section gets an exact quota, rather than an independent roll for each square.
            for (int section = 0; section < RiskSections; section++)
            {
                int start = section * RiskRows, end = Mathf.Min(rows, start + RiskRows);
                var candidates = new List<int>();
                int usableRows = 0;
                for (int r = start; r < end; r++)
                {
                    if (r < 2 || r >= rows - 1) continue;
                    usableRows++;
                    for (int c = 0; c < columns; c++)
                        if (!safe[r * columns + c]) candidates.Add(r * columns + c);
                }
                for (int i = candidates.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
                }
                float density = mineShare * RiskLevel(section) / 3f;
                int quota = Mathf.Min(candidates.Count, Mathf.RoundToInt(usableRows * columns * density));
                for (int i = 0; i < quota; i++) mines[candidates[i]] = true;
            }
        }

        public override void OnPlayingStarted() => playing = true;

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            var net = PartyModeNet.Instance;
            if (!playing || !net || net.CellCount != CellCount || mines == null) return;
            float now = Time.time;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                if (p.TeleportPending) { previousPosition.Remove(p); continue; }
                if (stalledUntil.TryGetValue(p, out float until) && now >= until)
                {
                    stalledUntil.Remove(p);
                    p.SetInputEnabled(true);
                }
                Vector3 position = p.transform.position;
                if (position.y < center.y - 10f)
                {
                    Respawn(p);
                    continue;
                }
                // Thrown out over a salt wall (the guard above it should stop that): no way back in on its own.
                if (salt != null && MineSaltField.OffCourse(position))
                {
                    Respawn(p);
                    continue;
                }
                if (!finished.Contains(p) && PastFinish(position))
                {
                    finished.Add(p);
                    p.SetModeValue(100);
                    if (finished.Count == 1) TimeRemaining = Mathf.Min(TimeRemaining, afterFirst);
                    continue;
                }
                int index = CellAt(position);
                if (index < 0) { previousPosition.Remove(p); continue; }
                if (!finished.Contains(p)) p.SetModeValue(Mathf.Max(p.ModeValue, ProgressAt(index, position)));
                var current = new Pose(position, Quaternion.Euler(0f, p.transform.eulerAngles.y, 0f));
                Pose previous = previousPosition.TryGetValue(p, out var old) ? old : current;
                previousPosition[p] = current;
                if ((current.position - previous.position).sqrMagnitude > 400f) previous = current;
                // Sweep the full car footprint, including wheels and track width, between server samples.
                // This prevents a safe-looking wheel track from being laid over an armed mine.
                Vector2 min = new(-1f, -2f), max = new(1f, 2f);
                float bottomOffset = -0.6f;
                if (p.Car)
                {
                    var bounds = p.Car.BodyBounds;
                    min = new Vector2(bounds.min.x, bounds.min.z);
                    max = new Vector2(bounds.max.x, bounds.max.z);
                    bottomOffset = bounds.min.y;
                    foreach (var wheel in p.Car.Wheels)
                    {
                        if (wheel == null || !wheel.anchor) continue;
                        Vector3 local = p.Car.transform.InverseTransformPoint(wheel.anchor.position);
                        bottomOffset = Mathf.Min(bottomOffset, local.y - wheel.suspensionLength - p.Car.WheelRadius);
                        min = Vector2.Min(min, new Vector2(local.x - 0.25f, local.z - 0.25f));
                        max = Vector2.Max(max, new Vector2(local.x + 0.25f, local.z + 0.25f));
                    }
                    var scale = p.Car.transform.lossyScale;
                    bottomOffset *= Mathf.Abs(scale.y);
                    min = new Vector2(min.x * Mathf.Abs(scale.x), min.y * Mathf.Abs(scale.z));
                    max = new Vector2(max.x * Mathf.Abs(scale.x), max.y * Mathf.Abs(scale.z));
                }
                min -= Vector2.one * 0.35f;
                max += Vector2.one * 0.35f;
                float travel = Vector3.Distance(previous.position, current.position);
                int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(travel / 0.5f, Quaternion.Angle(previous.rotation, current.rotation) / 8f)), 1, 64);
                int hit = -1;
                float first = float.MaxValue;
                for (int i = 0; i < mines.Length; i++)
                {
                    if (!mines[i]) continue;
                    Vector3 m = MinePosition(i);
                    // Cheap broad phase before checking the rotated footprint at each sample.
                    Vector2 a = new(previous.position.x, previous.position.z), b = new(current.position.x, current.position.z);
                    Vector2 q = new(m.x, m.z), ab = b - a;
                    float t = ab.sqrMagnitude > 0.001f ? Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude) : 0f;
                    float radius = new Vector2(Mathf.Max(Mathf.Abs(min.x), Mathf.Abs(max.x)), Mathf.Max(Mathf.Abs(min.y), Mathf.Abs(max.y))).magnitude + 0.5f;
                    if ((q - (a + t * ab)).sqrMagnitude > radius * radius) continue;
                    // Other craters may have changed the surface underneath this mine.
                    if (SandPoint(m, out var surface)) m.y = surface.y;
                    for (int step = 0; step <= steps; step++)
                    {
                        float at = (float)step / steps;
                        if (at >= first) break;
                        Vector3 sample = Vector3.Lerp(previous.position, current.position, at);
                        Quaternion turn = Quaternion.Slerp(previous.rotation, current.rotation, at);
                        if (!InsideMineFootprint(m, sample, turn, min, max, bottomOffset)) continue;
                        hit = i;
                        first = at;
                        break;
                    }
                }
                if (MineRetroOn && hit < 0 && mines[index]) hit = index; // on a mined cell at all, even along its edge
                if (hit >= 0) { Blow(hit, p); continue; }
                if (MineRetroOn) MineRetroGrid.Open(net, mineRetroCounts, index);
                else if (InCellMask(index) && net.Cell(index) == Untouched) net.SetCell(index, Crossed);
                if (SandPoint(position, out var ground) && position.y + bottomOffset <= ground.y + 0.4f)
                    lastSafe[p] = position;
            }
        }

        // The footprint must overlap the mine and the bottom of the car must be close to its surface.
        static bool InsideMineFootprint(Vector3 mine, Vector3 position, Quaternion rotation, Vector2 min, Vector2 max, float bottomOffset)
        {
            if (position.y + bottomOffset > mine.y + 0.35f) return false;
            Vector3 local = Quaternion.Inverse(rotation) * (mine - position);
            return local.x >= min.x && local.x <= max.x && local.z >= min.y && local.z <= max.y;
        }

        void Blow(int index, NetworkPlayer victim)
        {
            var net = PartyModeNet.Instance;
            mines[index] = false;
            net.SetCell(index, Blown);
            Vector3 point = MinePosition(index);
            net.MineBoom(point + Vector3.up * 0.2f, 5f);
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                // From its body, not its middle: a car beside the mine is caught by the flank nearest it.
                float d = Blasts.BodyDistance(p, point);
                float share = p == victim ? 1f : Mathf.Clamp01(1f - d / 6f);
                if (share <= 0f) continue;
                // Felt where it meets the hull: under the nose it tips the nose up, beside a flank it throws the car aside.
                Blasts.Strike(p, point, 6f * share, 9f * share, Mathf.Lerp(1f, 0.15f, share));
                p.SettleAfterMine();
                p.PlayHitEverywhere(p.transform.position + Vector3.up * 0.5f, 10f + 20f * share);
            }
            victim.SetInputEnabled(false);
            stalledUntil[victim] = Time.time + stallSeconds;
            blownUp[victim] = blownUp.GetValueOrDefault(victim) + 1;
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (playing && player.IsInWorld) Respawn(player);
        }

        void Respawn(NetworkPlayer p)
        {
            if (lastSafe.TryGetValue(p, out var safe)) p.Teleport(safe, RespawnFacing(safe));
            else PlaceAtSpawn(p);
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            finished.Remove(player);
            lastSafe.Remove(player);
            previousPosition.Remove(player);
            stalledUntil.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            foreach (var p in stalledUntil.Keys.Where(p => p)) p.SetInputEnabled(true);
            stalledUntil.Clear();
            var net = PartyModeNet.Instance;
            if (net) net.ResetCells(CellCount);
            if (finished.Count > 0) return new List<NetworkPlayer> { finished[0] };
            var all = (Players ?? new List<NetworkPlayer>()).Where(p => p).ToList();
            int best = all.Count > 0 ? all.Max(p => p.ModeValue) : 0;
            return best > 0 ? all.Where(p => p.ModeValue == best).ToList() : new List<NetworkPlayer>();
        }

        // The places behind the winner: the ones in, in the order they came in, then the rest by how far up the strip.
        public override float Placing(NetworkPlayer player)
        {
            int through = finished.IndexOf(player);
            return through >= 0 ? 1000f - through : player ? player.ModeValue : 0f;
        }

        /// <summary>Bots: how many rows ahead they plan their way through the squares.</summary>
        const int PlanRows = 10;
        // Bots, what a square costs to drive over: crossed or blown is known safe (a mine under a square goes off the
        // first time a car is on it), an untouched one may hide a mine; a step sideways costs a little on its own.
        const float BlownCost = 0.3f, SideStepCost = 1.2f;
        // What an untouched square costs the bot planning now: the bold ones break new ground sooner than follow the
        // tracks (so they don't all queue in one line).
        float untouchedCost = 5f;
        float[] planCost = System.Array.Empty<float>();
        int[] planFrom = System.Array.Empty<int>();
        int[] planPath = System.Array.Empty<int>();

        // Bots: a way through the next rows over the fewest untouched squares - the tyre tracks of the cars in front and
        // the craters they left - then onto its next square (the first one to the side, or two rows on while it goes
        // straight). Quicker on a way known to be safe. Past the finish: on to its far end, out of the way.
        // No map of the arena for bots: a long strip the mode routes square by square.
        public override bool BotsUseGrid => false;

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            untouchedCost = Mathf.Lerp(6f, 2.5f, Aggression(bot));
            if (Savanna) planPrefersRisk = MineSavannaLayout.BotPrefersRisk(Aggression(bot), bot.Slot);
            var net = PartyModeNet.Instance;
            if (!playing || !net || net.CellCount != CellCount) return BotGoal.None;
            if (MineRetroOn) return MineRetroBotGoal(bot, net);
            if (salt != null)
            {
                if (finished.Contains(bot)) return BotGoal.DriveTo(MineSaltField.RestSpot(bot.Slot), 0f).AvoidingCars();
                salt.Field.Plan(bot.transform.position, untouchedCost, out var saltAim, out bool known, out bool straight);
                // Slower than the strip's 24 / 18: these are bends.
                return BotGoal.DriveTo(saltAim, known ? 20f : 15f, boost: known && straight).AvoidingCars();
            }
            Vector3 position = bot.transform.position;
            if (finished.Contains(bot))
            {
                if (Savanna) return BotGoal.DriveTo(MineSavannaArena.ParkingSpot(center, bot.Slot), 0f).AvoidingCars();
                float lane = ((Mathf.Abs(bot.Slot) % columns) + 0.5f) * cell - HalfWidth;
                return BotGoal.DriveTo(center + new Vector3(lane, 0f, HalfLength + 28f), 0f).AvoidingCars();
            }
            Vector3 local = position - center;
            int column = Mathf.Clamp(Mathf.FloorToInt((local.x + HalfWidth) / cell), 0, columns - 1);
            int here = CellAt(position);
            // Still before the field (row -1) or on it.
            int row = here >= 0 ? here / columns : local.z < -HalfLength ? -1 : rows - 1;
            if (row >= rows - 1) return BotGoal.DriveTo(center + new Vector3(local.x, 0f, HalfLength + 20f), 14f).AvoidingCars();

            int depth = Mathf.Min(PlanRows, rows - 1 - row);
            if (planCost.Length < depth * columns)
            {
                planCost = new float[PlanRows * columns];
                planFrom = new int[PlanRows * columns];
            }
            for (int k = 0; k < depth; k++)
            {
                int r = row + 1 + k;
                for (int c = 0; c < columns; c++)
                {
                    float best = float.MaxValue;
                    int from = c;
                    for (int pc = Mathf.Max(0, c - 1); pc <= Mathf.Min(columns - 1, c + 1); pc++)
                    {
                        float before = k == 0 ? (pc == column ? 0f : float.MaxValue) : planCost[(k - 1) * columns + pc];
                        if (before == float.MaxValue) continue;
                        // A step to the side passes a corner: over one of the two squares beside it, the safer one.
                        float step = pc == c ? 0f : SideStepCost + Mathf.Min(SquareCost(net, r - 1, c), SquareCost(net, r, pc));
                        float total = before + step + (pc == column ? -0.01f : 0f); // ties: the way it already goes
                        if (total < best)
                        {
                            best = total;
                            from = pc;
                        }
                    }
                    planCost[k * columns + c] = best == float.MaxValue ? best : best + SquareCost(net, r, c);
                    planFrom[k * columns + c] = from;
                }
            }
            int end = column;
            for (int c = 0; c < columns; c++)
                if (planCost[(depth - 1) * columns + c] < planCost[(depth - 1) * columns + end] - 0.01f) end = c;
            // Back along the way, square by square, to the rows just ahead.
            if (planPath.Length < PlanRows) planPath = new int[PlanRows];
            for (int k = depth - 1; k >= 0; k--)
            {
                planPath[k] = end;
                end = planFrom[k * columns + end];
            }
            // Straight on: two rows ahead while the way goes straight there. The first square off to the side: there
            // first, not cutting across to the one beyond it.
            int ahead = depth > 1 && planPath[0] == column && planPath[1] == column ? 1 : 0;
            int target = row + 1 + ahead, aimColumn = planPath[ahead];
            bool safe = true;
            for (int k = 0; k <= ahead; k++) safe &= net.Cell((row + 1 + k) * columns + planPath[k]) != Untouched;
            Vector3 aim = CellMiddle(target * columns + aimColumn);
            if (target >= rows - 1) aim += Vector3.forward * 20f;
            // The risk is per square, not per second: no point crawling over them.
            return BotGoal.DriveTo(aim, safe ? 24f : 18f, boost: safe && ahead == 1).AvoidingCars();
        }

        // Bots: what one square costs on the way (outside the field: nothing).
        float SquareCost(PartyModeNet net, int r, int c)
        {
            if (r < 0 || r >= rows || c < 0 || c >= columns) return 0f;
            byte state = net.Cell(r * columns + c);
            float extra = Savanna ? MineSavannaLayout.BotExtraCost(c, r, planPrefersRisk) : 0f;
            return extra + (state == Crossed ? 0f : state == Blown ? BlownCost : untouchedCost);
        }

        // ================= The HUD as data (every machine, replicated state only; task M-01) =================
        // How far up the strip each car is, as a share, is its ModeValue (100: over the line); a car blown up is held
        // by the host, which every machine sees as its input going off. Nothing of the host's is read.

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1;
        int hudBooms;
        float hudStalledAt = -1f;

        public override HudArchetype HudLayout => HudArchetype.Race;

        /// <summary>The strip's length up to the finish line (m): what ModeValue's 100 % stands for.</summary>
        float StripMetres => rows * cell;

        static bool Over(NetworkPlayer p) => p && p.ModeValue >= 100;

        // Over the line first (in the order this machine saw them come in), then the rest by how far up.
        List<NetworkPlayer> HudOrder()
        {
            if (hudOrderFrame == Time.frameCount) return hudOrder;
            hudOrderFrame = Time.frameCount;
            hudOrder.Clear();
            hudOrder.AddRange(NetworkPlayer.All.Where(Over).OrderBy(p => hud.DoneAt(p) < 0f ? float.MaxValue : hud.DoneAt(p)));
            hudOrder.AddRange(NetworkPlayer.All.Where(p => p && p.IsInWorld && !Over(p)).OrderByDescending(p => p.ModeValue));
            return hudOrder;
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            if (quiet)
            {
                hudBooms = 0;
                hudStalledAt = -1f;
            }
            var local = NetworkPlayer.Local;
            bool anyOver = NetworkPlayer.All.Any(p => hud.DoneAt(p) >= 0f);
            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                bool over = Over(p);
                bool newlyOver = over && hud.DoneAt(p) < 0f;
                hud.MarkDone(p, over);
                if (newlyOver && !quiet)
                {
                    HudEvents.Raise(HudEvent.Feed(HudIcon.Finish, p));
                    if (!anyOver && p != local && local && !Over(local))
                        HudEvents.Raise(HudEvent.Center(new HudText("hud.race.firstin", player: p),
                            new HudText("hud.race.closing.sub", Mathf.Ceil(GameManager.Instance.RoundTimeRemaining))));
                    anyOver = true;
                }
                hud.Changed(p, p.ModeValue, out _);
                if (!hud.Stalled(p) || quiet || !p.IsInWorld) continue;
                // A mine under it: the host holds the car a moment (stallSeconds).
                HudEvents.Raise(HudEvent.Feed(HudIcon.Mine, p));
                if (p != local) continue;
                hudBooms++;
                hudStalledAt = Time.time;
                HudEvents.Raise(HudEvent.Center(new HudText("hud.mine.boom"), new HudText("hud.mine.boom.sub")));
            }
            hud.TrackLocal(local);
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            var order = HudOrder();
            int index = order.IndexOf(player);
            if (Over(player))
            {
                entry.Rank = index + 1;
                entry.State = HudRankState.Finished;
                entry.Progress = 1f;
                float at = hud.DoneAt(player);
                if (at >= 0f)
                {
                    entry.Kind = HudValueKind.Seconds;
                    entry.Value = at;
                }
                else entry.ValueKey = "hud.state.finished";
                return entry;
            }
            if (!player.IsInWorld)
            {
                entry.State = HudRankState.Watching;
                return entry;
            }
            // Level on the strip: the same place (the first of them).
            int first = index;
            while (first > 0 && !Over(order[first - 1]) && order[first - 1].ModeValue == player.ModeValue) first--;
            entry.Rank = first + 1;
            entry.Kind = HudValueKind.Metres;
            entry.Value = player.ModeValue / 100f * StripMetres;
            entry.Progress = Mathf.Clamp01(player.ModeValue / 100f);
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = "map.mine." + Arena;
            var local = NetworkPlayer.Local;
            if (local && hudBooms > 0)
                into.Counters.Add(new HudCounter { Icon = HudIcon.Mine, Key = "hud.mine.booms", Value = hudBooms, Team = -1 });
            var gm = GameManager.Instance;
            if (gm && NetworkPlayer.All.Any(Over))
                into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.race.closing", gm.RoundTimeRemaining));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            var order = HudOrder();
            int rank = order.IndexOf(local) + 1;
            if (Over(local))
            {
                into.Main = rank == 1 ? new HudText("hud.race.won") : new HudText("hud.race.finished", rank);
                into.Done = true;
                into.Sub = new HudText("hud.race.watch");
                return;
            }
            into.Main = new HudText("hud.race.rank", rank, order.Count);
            into.Sub = new HudText("hud.race.metresleft", Mathf.Ceil((100 - local.ModeValue) / 100f * StripMetres));
            into.Trend = hud.Trend(rank);
            if (hud.StillFor > 3f) into.Hint = new HudText("hud.hint.safe");
            else if (MineRetroOn) into.Hint = new HudText("hud.mine.retro");
        }

        // Held after a mine: the stop as a slot running down (the same seconds on every machine).
        public override void FillHudSlots(NetworkPlayer local, List<HudSlot> into)
        {
            if (!local || local.InputEnabled || hudStalledAt < 0f) return;
            float left = 1f - (Time.time - hudStalledAt) / Mathf.Max(0.1f, stallSeconds);
            if (left <= 0f) return;
            var slot = HudSlot.Make(HudIcon.Mine, null, "hud.mine.boom");
            slot.Cooldown = Mathf.Clamp01(left);
            into.Add(slot);
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Impact;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Loose things to knock over on the maps that had none: lines of traffic cones and stacks of crates along the walls
    /// and kerbs a car can drive up to, networked like the city's (NetworkProp: the host simulates, everyone sees the
    /// same). Found on each map by itself, so a rebuilt or a new map gets them too:
    /// <list type="number">
    /// <item>The ground a car can reach: a grid of rays down from above, flooded out from the map's starts (its links
    /// into the Playground, <see cref="MapLinks"/>) over level steps without a wall in between.</item>
    /// <item>The spots by a wall: reachable cells whose way on is blocked by something solid (never a cliff edge).</item>
    /// <item>Kept clear of the play: every linked marker (starts, checkpoints, zones, goals) and every trigger.</item>
    /// <item>Spread out, a few per map, the same ones every time (seeded by the map's name).</item>
    /// </list>
    /// In the editor's upkeep (<see cref="PrototypeBuilder"/>.Auto): a map without the current
    /// <see cref="LoosePropsRoot"/> gets them; bump its version to lay them out again everywhere.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const string LoosePropsRoot = "LooseProps_v1";
        const string LoosePropsPrefix = "LooseProps_v";

        /// <summary>The maps that get loose things: the ones that had none, not the dyno, the tiny hexagon or a preview.</summary>
        static readonly string[] LoosePropMaps =
        {
            "Map_Drift_Canyon", "Map_Drift_Pass", "Map_Drift_Port", "Map_Drift_Airfield",
            "Map_Combat_Dino", "Map_Combat_Travertine", "Map_Combat_Future", "Map_Combat_Poligon",
            "Map_Race_Highland", "Map_Hill_01", "Map_Hill_02", "Map_Hill_03", "Map_Hill_04",
            "Map_Park_03", "Map_Park_Cinema", "Map_Park_Stop", "Map_Parking", "Map_Cops_Prison",
            // The room: no cones (it has its street's things), beach balls to play with while waiting.
            LobbyMap,
        };
        const string LobbyMap = "Map_Lobby";

        const float PropCell = 2.5f;           // the grid's step (m)
        const float PropStep = 0.5f;           // the highest step a car takes between cells (m)
        const float PropClearOfPlay = 10f;     // from a linked marker (m)
        const float PropClearOfTrigger = 4f;   // from a trigger's box (m)
        const float PropSpacing = 24f;         // between two groups (m)
        const float PropOffWall = 1.4f;        // a group's distance from its wall (m)
        const int PropMaxCells = 160000;

        public static void PlaceLoosePropsIfOutOfDate()
        {
            var due = LoosePropMaps.Select(name => $"{MapsFolder}/{name}.unity")
                .Where(path => File.Exists(path) && !RootNames(File.ReadAllText(path)).Contains(LoosePropsRoot)).ToList();
            if (due.Count == 0) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string path in due)
                {
                    try { PlaceLooseProps(path); }
                    catch (System.Exception e)
                    {
                        Debug.LogError($"[CarParty] Loose props for {Path.GetFileNameWithoutExtension(path)} failed.");
                        Debug.LogException(e);
                    }
                }
            }
            finally
            {
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Loose Props (again)")]
        public static void PlaceLoosePropsAgain()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            foreach (string name in LoosePropMaps)
            {
                string path = $"{MapsFolder}/{name}.unity";
                if (File.Exists(path)) PlaceLooseProps(path);
            }
            if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
        }

        static void PlaceLooseProps(string path)
        {
            string mapName = Path.GetFileNameWithoutExtension(path);
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                if (root.name.StartsWith(LoosePropsPrefix)) Object.DestroyImmediate(root);
            Physics.SyncTransforms();

            // What to keep clear of, and where cars start.
            var markers = new List<Vector3>();
            var starts = new List<Vector3>();
            foreach (var links in Object.FindObjectsByType<MapLinks>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var link in links.Links)
                {
                    bool start = link.field.ToLowerInvariant().Contains("spawn") || link.field.ToLowerInvariant().Contains("start");
                    foreach (var value in link.values)
                    {
                        Transform t = value switch { Transform tr => tr, GameObject go => go.transform, Component c => c.transform, _ => null };
                        if (!t || t.gameObject.scene != scene) continue;
                        markers.Add(t.position);
                        if (start) starts.Add(t.position);
                    }
                }
            var triggers = new List<Bounds>();
            var solids = new List<Collider>();
            foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!c.enabled) continue;
                if (c.isTrigger)
                {
                    var b = c.bounds;
                    b.Expand(PropClearOfTrigger * 2f);
                    triggers.Add(b);
                }
                else solids.Add(c);
            }
            // A map without links of its own (the drift courses): its start line, where it is drawn (the drift maps'
            // "Start" is the line's painted mesh, its object's own position means nothing), and its course.
            if (starts.Count == 0)
            {
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    string n = t.name;
                    if (n != "Start" && n != "Gate_Start" && !n.Contains("Spawn")) continue;
                    starts.Add(t.TryGetComponent(out Renderer r) ? r.bounds.center : t.position);
                }
                var course = CarParty.Modes.DriftCourses.ForScene(mapName);
                if (course != null)
                {
                    var line = course.Line3(3f);
                    for (int i = 0; i < line.Count; i += 20) starts.Add(line[i]);
                }
            }
            if (starts.Count == 0) starts.AddRange(markers);
            if (solids.Count == 0 || starts.Count == 0)
            {
                Debug.Log($"[CarParty] Loose props: {mapName} has no starts to go from; none placed.");
                MarkDone(scene, path);
                return;
            }

            // The ground's grid, around the starts.
            Bounds area = new(starts[0], Vector3.zero);
            foreach (var s in starts) area.Encapsulate(s);
            var world = solids[0].bounds;
            foreach (var c in solids) world.Encapsulate(c.bounds);
            area.Expand(new Vector3(500f, 0f, 500f));
            float minX = Mathf.Max(area.min.x, world.min.x), maxX = Mathf.Min(area.max.x, world.max.x);
            float minZ = Mathf.Max(area.min.z, world.min.z), maxZ = Mathf.Min(area.max.z, world.max.z);
            int nx = Mathf.Max(1, Mathf.CeilToInt((maxX - minX) / PropCell)), nz = Mathf.Max(1, Mathf.CeilToInt((maxZ - minZ) / PropCell));
            float top = world.max.y + 5f, depth = world.size.y + 20f;
            Vector3 Centre(int x, int z) => new(minX + (x + 0.5f) * PropCell, 0f, minZ + (z + 0.5f) * PropCell);

            // Each cell's floors: level ground with room for a car above it (under a gate, a bridge, a roof there may be
            // more than one), read as the flood reaches it. A step picks the floor nearest the height it comes from.
            var floors = new Dictionary<int, float[]>();
            float Ground(int x, int z, float near)
            {
                int key = z * nx + x;
                if (!floors.TryGetValue(key, out var list))
                {
                    var c = Centre(x, z);
                    var hits = Physics.RaycastAll(new Vector3(c.x, top, c.z), Vector3.down, depth, ~0, QueryTriggerInteraction.Ignore);
                    System.Array.Sort(hits, (a, b) => b.point.y.CompareTo(a.point.y));
                    var found = new List<float>();
                    for (int i = 0; i < hits.Length; i++)
                    {
                        if (hits[i].normal.y < 0.92f) continue;
                        // Headroom: nothing within 1.6 m above it, but a layer lying on it (a road on terrain, a decal).
                        float above = i > 0 ? hits[i - 1].point.y - hits[i].point.y : float.MaxValue;
                        if (above > 0.3f && above < 1.6f) continue;
                        found.Add(hits[i].point.y);
                    }
                    floors[key] = list = found.ToArray();
                }
                float best = float.NaN, gap = float.MaxValue;
                foreach (float y in list)
                    if (Mathf.Abs(y - near) < gap)
                    {
                        gap = Mathf.Abs(y - near);
                        best = y;
                    }
                return best;
            }
            var heightOf = new Dictionary<int, float>();

            // Flood out from the starts; note every reachable cell with a wall beside it.
            var reached = new HashSet<int>();
            var queue = new Queue<(int x, int z)>();
            foreach (var s in starts)
            {
                int sx = Mathf.FloorToInt((s.x - minX) / PropCell), sz = Mathf.FloorToInt((s.z - minZ) / PropCell);
                // The start's own cell, or one next to it (a start on a kerb, under a banner).
                for (int r = 0; r < 9; r++)
                {
                    int x = sx + r % 3 - 1, z = sz + r / 3 - 1;
                    if (r == 0) (x, z) = (sx, sz);
                    if (x < 0 || z < 0 || x >= nx || z >= nz) continue;
                    float g = Ground(x, z, s.y);
                    if (float.IsNaN(g) || Mathf.Abs(g - s.y) > 10f) continue;
                    heightOf[z * nx + x] = g;
                    if (reached.Add(z * nx + x)) queue.Enqueue((x, z));
                }
            }
            var walls = new List<(Vector3 point, Vector3 normal)>();
            var dirs = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
            while (queue.Count > 0 && reached.Count < PropMaxCells)
            {
                var (x, z) = queue.Dequeue();
                float h = heightOf[z * nx + x];
                var from = Centre(x, z) + Vector3.up * (h + 0.7f);
                RaycastHit nearestWall = default;
                bool walled = false;
                foreach (var (dx, dz) in dirs)
                {
                    int ax = x + dx, az = z + dz;
                    if (ax < 0 || az < 0 || ax >= nx || az >= nz) continue;
                    var dir = new Vector3(dx, 0f, dz);
                    if (Physics.Raycast(from, dir, out var hit, PropCell, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (Mathf.Abs(hit.normal.y) < 0.5f && (!walled || hit.distance < nearestWall.distance))
                        {
                            nearestWall = hit;
                            walled = true;
                        }
                        continue;
                    }
                    float ah = Ground(ax, az, h);
                    if (float.IsNaN(ah) || Mathf.Abs(ah - h) > PropStep) continue;
                    if (reached.Add(az * nx + ax))
                    {
                        heightOf[az * nx + ax] = ah;
                        queue.Enqueue((ax, az));
                    }
                }
                if (walled) walls.Add((nearestWall.point, Vector3.ProjectOnPlane(nearestWall.normal, Vector3.up).normalized));
            }

            bool Clear(Vector3 p) =>
                markers.All(m => (m - p).sqrMagnitude > PropClearOfPlay * PropClearOfPlay) && !triggers.Any(b => b.Contains(p));

            // Spread out over the walls, the same every time.
            var random = new System.Random(mapName.Aggregate(17, (h, ch) => h * 31 + ch));
            var order = walls.OrderBy(_ => random.Next()).ToList();
            bool lobby = mapName == LobbyMap;
            int groups = lobby ? 0 : Mathf.Clamp(reached.Count / 450, 3, 12);
            var picked = new List<Vector3>();
            var parent = new GameObject(LoosePropsRoot).transform;
            var crateLook = CreateMaterial("Crate", new Color(0.72f, 0.5f, 0.28f), 0.15f);
            var coneLook = CreateMaterial("Cone", new Color(1f, 0.4f, 0.1f), 0.4f);
            int props = 0;
            foreach (var (point, normal) in order)
            {
                if (picked.Count >= groups) break;
                if (normal.sqrMagnitude < 0.5f) continue;
                Vector3 site = point + normal * PropOffWall;
                if (!Clear(site) || picked.Any(p => (p - site).sqrMagnitude < PropSpacing * PropSpacing)) continue;
                Vector3 along = Vector3.Cross(Vector3.up, normal);
                int placed = random.Next(3) == 0
                    ? CrateStack(parent, site, along, crateLook)
                    : ConeLine(parent, site, along, 3 + random.Next(3), coneLook);
                if (placed == 0) continue;
                picked.Add(site);
                props += placed;
            }
            // The room's beach balls: in the open, near where the cars wait, apart from each other.
            if (lobby)
            {
                var balls = new List<Vector3>();
                foreach (int key in reached.OrderBy(_ => random.Next()))
                {
                    if (balls.Count >= LobbyBalls.Length) break;
                    var c = Centre(key % nx, key / nx);
                    Vector3 site = new(c.x, heightOf[key], c.z);
                    float fromStart = starts.Min(st => Vector3.Distance(st, site));
                    if (fromStart < 12f || fromStart > 40f || !triggers.All(b => !b.Contains(site))
                        || markers.Any(m => (m - site).sqrMagnitude < 36f) || balls.Any(b => (b - site).sqrMagnitude < 100f)) continue;
                    float size = LobbyBalls[balls.Count];
                    // Room for it: nothing in the ball's space.
                    if (Physics.CheckSphere(site + Vector3.up * (size * 0.5f + 0.1f), size * 0.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    BeachBall(parent, site, size);
                    balls.Add(site);
                    props++;
                }
            }
            // Too few walls (an open field, a yard): in the open, kept well clear of the play.
            if (picked.Count < groups)
            {
                var open = reached.OrderBy(_ => random.Next()).Take(4000).ToList();
                foreach (int key in open)
                {
                    if (picked.Count >= groups) break;
                    var c = Centre(key % nx, key / nx);
                    Vector3 site = new(c.x, heightOf[key], c.z);
                    if (!Clear(site) || markers.Any(m => (m - site).sqrMagnitude < 4f * PropClearOfPlay * PropClearOfPlay)
                        || picked.Any(p => (p - site).sqrMagnitude < PropSpacing * PropSpacing)) continue;
                    float yaw = random.Next(360);
                    Vector3 along = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    int placed = random.Next(2) == 0
                        ? CrateStack(parent, site, along, crateLook)
                        : ConeLine(parent, site, along, 3 + random.Next(3), coneLook);
                    if (placed == 0) continue;
                    picked.Add(site);
                    props += placed;
                }
            }
            if (reached.Count == 0) Debug.Log($"[CarParty] Loose props: {mapName}: no ground found at its {starts.Count} starts, e.g. {starts[0]}.");
            Debug.Log($"[CarParty] Loose props: {mapName} - {props} things in {picked.Count} groups ({reached.Count} cells reached, {walls.Count} by walls).");
            MarkDone(scene, path);
        }

        static void MarkDone(UnityEngine.SceneManagement.Scene scene, string path)
        {
            if (!scene.GetRootGameObjects().Any(r => r.name == LoosePropsRoot)) new GameObject(LoosePropsRoot);
            SaveWithNetworkIds(scene, path);
        }

        // A spot's floor under a footprint of half-size `half`, with nothing in the way; NaN when not.
        static float PropFloor(Vector3 at, Vector3 half, Quaternion rotation)
        {
            if (!Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.92f)
                return float.NaN;
            float floor = hit.point.y;
            if (Physics.CheckBox(new Vector3(at.x, floor + half.y + 0.05f, at.z), half, rotation, ~0, QueryTriggerInteraction.Ignore))
                return float.NaN;
            return floor;
        }

        /// <summary>The room's beach balls' sizes (m across): a big one and two smaller.</summary>
        static readonly float[] LobbyBalls = { 2.4f, 1.6f, 1.6f };

        /// <summary>
        /// A beach ball: big, light and very bouncy, floating along in the air (high drag), striped red, white, blue,
        /// yellow and green. Networked like the football (the host simulates it, every car can bump it).
        /// </summary>
        static void BeachBall(Transform parent, Vector3 floor, float size)
        {
            var ball = Solid(PrimitiveType.Sphere, "BeachBall", parent, floor + Vector3.up * (size * 0.5f + 0.05f),
                new Vector3(0f, size * 37f, 90f), Vector3.one * size, BeachBallMaterial());
            ball.GetComponent<SphereCollider>().sharedMaterial = BeachBallPhysics();
            AddBody(ball, 3f + size * 2f);
            var body = ball.GetComponent<Rigidbody>();
            body.linearDamping = 0.45f;
            body.angularDamping = 0.35f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            ImpactSurfaceTag.Set(ball, ImpactSurface.Rubber);
            MakeNetworked(ball);
        }

        static PhysicsMaterial BeachBallPhysics()
        {
            const string path = Root + "/Materials/BeachBall.physicMaterial";
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (!material)
            {
                material = new PhysicsMaterial("BeachBall");
                AssetDatabase.CreateAsset(material, path);
            }
            material.bounciness = 0.85f;
            material.dynamicFriction = 0.3f;
            material.staticFriction = 0.3f;
            material.bounceCombine = PhysicsMaterialCombine.Maximum;
            EditorUtility.SetDirty(material);
            return material;
        }

        // Its stripes round the sphere's longitude (the sphere's u), white caps at the poles.
        static Material BeachBallMaterial()
        {
            const string texturePath = Root + "/Art/Props/BeachBall.png";
            if (!File.Exists(texturePath))
            {
                const int w = 256, h = 128;
                var colours = new[]
                {
                    new Color(0.93f, 0.16f, 0.16f), Color.white, new Color(0.13f, 0.42f, 0.9f),
                    new Color(1f, 0.84f, 0.12f), Color.white, new Color(0.2f, 0.72f, 0.3f),
                };
                var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = y / (float)(h - 1);
                    Color c = v < 0.1f || v > 0.9f ? Color.white : colours[x * colours.Length / w];
                    texture.SetPixel(x, y, c);
                }
                texture.Apply();
                File.WriteAllBytes(texturePath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(texturePath);
            }
            var material = CreateMaterial("BeachBall", Color.white, 0.55f);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            EditorUtility.SetDirty(material);
            return material;
        }

        static int ConeLine(Transform parent, Vector3 site, Vector3 along, int count, Material look)
        {
            int placed = 0;
            var rotation = Quaternion.LookRotation(along, Vector3.up);
            for (int i = 0; i < count; i++)
            {
                Vector3 at = site + along * ((i - (count - 1) * 0.5f) * 1.6f);
                float floor = PropFloor(at, new Vector3(0.3f, 0.35f, 0.3f), rotation);
                if (float.IsNaN(floor)) continue;
                var cone = Solid(PrimitiveType.Cylinder, "Cone", parent, new Vector3(at.x, floor + 0.4f, at.z), Vector3.zero,
                    new Vector3(0.5f, 0.4f, 0.5f), look);
                AddBody(cone, 3f);
                MakeNetworked(cone);
                DressCone(cone);
                placed++;
            }
            return placed;
        }

        static int CrateStack(Transform parent, Vector3 site, Vector3 along, Material look)
        {
            const float size = 1.1f;
            var rotation = Quaternion.LookRotation(along, Vector3.up);
            float floor = PropFloor(site, new Vector3(size * 1.05f, size * 0.95f, size * 0.55f), rotation);
            if (float.IsNaN(floor)) return 0;
            float yaw = rotation.eulerAngles.y;
            int placed = 0;
            // Two side by side and one on top.
            foreach (var (offset, row) in new[] { (-0.51f, 0), (0.51f, 0), (0f, 1) })
            {
                Vector3 at = site + along * (offset * size);
                var crate = Solid(PrimitiveType.Cube, "Crate", parent, new Vector3(at.x, floor + size * 0.5f + row * size, at.z),
                    new Vector3(0f, yaw + row * 12f, 0f), Vector3.one * size, look);
                AddBody(crate, 25f);
                MakeNetworked(crate);
                DressCrate(crate);
                placed++;
            }
            return placed;
        }
    }
}

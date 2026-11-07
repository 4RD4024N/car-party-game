#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    /// <summary>
    /// Every map of every mode, played by six bots and checked for two things: faces of different objects (or of one)
    /// lying in the same plane, facing the same way and overlapping (z-fighting), and places a car leaves the world
    /// without the mode noticing (holes in the floor colliders, open edges, no fall check). Needs no GPU (run it with
    /// -nographics): the "stills" are top-down height maps drawn on the CPU with the findings marked. Results go to
    /// Recordings/MapAudit (or MAPAUDIT_OUT): audit.txt (one line a map), a detail file and a PNG per map.
    /// MAPAUDIT_ONLY: comma-separated substrings of the map labels (Mode/Map) to run. Explicit: not part of a test run.
    /// </summary>
    [Explicit, Category("Playtest")]
    [PrebuildSetup(typeof(MapAuditNoStaticBatching)), PostBuildCleanup(typeof(MapAuditNoStaticBatching))]
    public class MapAuditPlaytest
    {
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("MAPAUDIT_OUT") is { Length: > 0 } o ? o : "Recordings/MapAudit");
        const float PlaneTolerance = 0.002f;     // 2 mm
        const float MinOverlap = 0.0004f;        // 4 cm2
        const float DriveSeconds = 22f;
        readonly List<string> problems = new();
        readonly List<string> summary = new();
        int unreadableMeshes;

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator AuditEveryMap()
        {
            Directory.CreateDirectory(Folder);
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Listen;
            try
            {
                yield return SceneManager.LoadSceneAsync("Playground");
                yield return null;
                SessionManager.Instance.StartSolo(5);
                yield return Wait(() => NetworkPlayer.All.Count == 6 && GameManager.Instance && GameManager.Instance.IsSpawned, 30f);
                var gm = GameManager.Instance;
                MakeLocalABot();
                Time.captureFramerate = 60;
                string[] only = (Environment.GetEnvironmentVariable("MAPAUDIT_ONLY") ?? string.Empty)
                    .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                var scenesField = typeof(GameMode).GetField("mapScenes", BindingFlags.Instance | BindingFlags.NonPublic);
                var modes = gm.Modes.ToList();
                for (int index = 0; index < modes.Count; index++)
                {
                    var mode = modes[index];
                    if (!mode) continue;
                    foreach (var (label, apply, restore) in Variants(mode, scenesField))
                    {
                        if (only.Length > 0 && !only.Any(s => label.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                        apply();
                        yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                        gm.SelectMode(index);
                        yield return null;
                        gm.RequestStartMatch();
                        yield return Wait(() => gm.State == GameState.Playing, 150f);
                        if (gm.State != GameState.Playing)
                        {
                            summary.Add($"{label}: never started ({gm.State})");
                            Debug.LogError($"[MapAudit] {label}: never started");
                        }
                        else
                        {
                            Debug.Log($"[MapAudit] {label}: playing on {mode.MapKey}");
                            yield return AuditMap(label + " [" + mode.MapKey + "]", Safe(label), mode, gm);
                        }
                        gm.RequestEndMatch();
                        yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                        restore();
                    }
                }
            }
            finally
            {
                Time.captureFramerate = 0;
                Application.logMessageReceived -= Listen;
                summary.Add($"unreadable meshes skipped: {unreadableMeshes}");
                File.WriteAllLines(Path.Combine(Folder, "audit.txt"), summary);
                File.WriteAllLines(Path.Combine(Folder, "errors.txt"), problems);
            }
        }

        // Every map a mode can be played on: code arenas through onlyArena / onlyMap, scenes through mapScenes.
        static IEnumerable<(string, Action, Action)> Variants(GameMode mode, FieldInfo scenesField)
        {
            var type = mode.GetType();
            string name = type.Name;
            var onlyArena = FindField(type, "onlyArena");
            var onlyMap = FindField(type, "onlyMap");
            // A scene mode's onlyMap is a scene name (football): its maps go through mapScenes below.
            if (onlyMap != null && onlyMap.FieldType != typeof(int)) onlyMap = null;
            if (onlyArena != null || onlyMap != null)
            {
                var field = onlyArena ?? onlyMap;
                int count = 1;
                if (onlyMap != null && FindField(type, "maps")?.GetValue(mode) is ICollection maps) count = maps.Count;
                else if (FindProperty(type, "CodeMapCount")?.GetValue(mode) is int c) count = c;
                for (int i = 0; i < Mathf.Max(1, count); i++)
                {
                    int arena = i;
                    yield return ($"{name}/#{arena}", () => field.SetValue(mode, arena), () => field.SetValue(mode, -1));
                }
                yield break;
            }
            var scenes = (string[])scenesField.GetValue(mode);
            // The dyno's halls are one per player count: with six cars only the six-bay one is ever played.
            if (scenes != null && scenes.Length > 1 && FindField(type, "bakedPlayerLayouts")?.GetValue(mode) is true)
            {
                string hall = scenes[Mathf.Clamp(NetworkPlayer.All.Count - 1, 0, scenes.Length - 1)];
                yield return ($"{name}/{hall}", () => scenesField.SetValue(mode, new[] { hall }), () => scenesField.SetValue(mode, scenes));
                yield break;
            }
            if (scenes != null && scenes.Length > 1)
            {
                foreach (string scene in scenes)
                {
                    string s = scene;
                    yield return ($"{name}/{s}", () => scenesField.SetValue(mode, new[] { s }), () => scenesField.SetValue(mode, scenes));
                }
                yield break;
            }
            yield return ($"{name}/main", () => { }, () => { });
        }

        static FieldInfo FindField(Type type, string name)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            return null;
        }

        static PropertyInfo FindProperty(Type type, string name)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (p != null) return p;
            }
            return null;
        }

        static string Safe(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_').ToArray());

        // ================= One map =================

        IEnumerator AuditMap(string label, string file, GameMode mode, GameManager gm)
        {
            yield return PlayFor(2f);
            var detail = new StringBuilder();
            detail.AppendLine($"# {label}");

            // --- z-fighting ---
            var fights = ZScan(out int triangleCount, out int rendererCount);
            var visible = fights.Where(f => f.VisibleArea >= MinOverlap).OrderByDescending(f => f.VisibleArea).ToList();
            var covered = fights.Where(f => f.VisibleArea < MinOverlap).OrderByDescending(f => f.Area).ToList();
            detail.AppendLine($"renderers {rendererCount}, triangles {triangleCount}; coplanar overlaps: {visible.Count} visible pairs, {covered.Count} covered pairs");
            foreach (var f in visible.Take(80))
                detail.AppendLine($"  ZF {f.Area * 1e4f:0}cm2 (visible {f.VisibleArea * 1e4f:0}) x{f.Count} at {V(f.Where)} n{V(f.Normal)}{(f.Same ? " SAME" : "")}{(f.SameMaterial ? " same-material" : "")}{(f.Duplicate ? " DUPLICATE" : "")}: {f.A}  <>  {f.B}");
            foreach (var f in covered.Take(20))
                detail.AppendLine($"  zf-covered {f.Area * 1e4f:0}cm2 x{f.Count} at {V(f.Where)} n{V(f.Normal)}: {f.A}  <>  {f.B}");

            // --- floor grid ---
            var heights = NetworkPlayer.All.Where(p => p && p.IsInWorld).Select(p => p.transform.position.y).OrderBy(y => y).ToList();
            if (heights.Count == 0) heights = Enumerable.Range(0, 6).Select(s => mode.GetSpawnPose(s).position.y).OrderBy(y => y).ToList();
            float refY = heights[heights.Count / 2];
            var grid = FloorGrid(refY, NetworkPlayer.All.Where(p => p && p.IsInWorld).Select(p => p.transform.position));
            detail.AppendLine($"floor grid: {grid.Nx}x{grid.Nz} step {grid.Step:0.00} m over {V(grid.Min)}..{V(grid.Max)}, lowest floor {grid.Lowest:0.0}, cars at {refY:0.0}, reachable {grid.ReachCount * grid.Step * grid.Step:0} m2");
            foreach (var h in grid.Holes.OrderByDescending(h => h.Cells).Take(30))
                detail.AppendLine($"  HOLE {h.Cells * grid.Step * grid.Step:0.0}m2 ({h.SizeX:0.0}x{h.SizeZ:0.0} m) at {V(h.Center)} floor around {h.FloorY:0.0}");
            detail.AppendLine($"  open edge (no wall, world ends): {grid.OpenEdge.Count * grid.Step:0} m");

            // --- drop test: a car put under the map; the mode has to take it back or out ---
            string drop = "skipped (round over)";
            if (gm.State == GameState.Playing)
            {
                var car = NetworkPlayer.All.Where(p => p && p.IsInWorld && !p.TeleportPending).OrderBy(p => p.IsOwner ? 1 : 0).FirstOrDefault();
                if (!car) drop = "skipped (no car in the world)";
                else
                {
                    var below = new Vector3((grid.Min.x + grid.Max.x) * 0.5f, grid.Lowest - 25f, (grid.Min.z + grid.Max.z) * 0.5f);
                    car.Teleport(below, Quaternion.identity);
                    float t0 = Time.time;
                    // Wait until it is there (the teleport goes through its owner), then give the mode 5 s.
                    while (Time.time - t0 < 2f && car && car.transform.position.y > grid.Lowest - 20f) yield return null;
                    bool arrived = car && car.transform.position.y <= grid.Lowest - 20f;
                    t0 = Time.time;
                    while (Time.time - t0 < 5f && car && car.IsInWorld && car.transform.position.y < grid.Lowest - 15f && gm.State == GameState.Playing) yield return null;
                    if (!arrived) drop = "teleport did not arrive";
                    else if (!car) drop = "caught (car gone)";
                    else if (gm.State != GameState.Playing) drop = "caught (round ended)";
                    else if (!car.IsInWorld) drop = "caught (taken out)";
                    else if (car.transform.position.y >= grid.Lowest - 15f) drop = $"caught (back at {V(car.transform.position)})";
                    else
                    {
                        drop = $"NOT CAUGHT (still falling at y {car.transform.position.y:0})";
                        var pose = mode.GetSpawnPose(car.Slot);
                        car.Teleport(pose.position, pose.rotation, freshStart: true);
                    }
                }
            }
            detail.AppendLine($"drop test: {drop}");

            // --- bots drive; any car far below the floor and left there is a fall the mode does not catch ---
            float killY = grid.Lowest - 20f;
            var falls = new List<(string who, Vector3 from, Vector3 at)>();
            var lastGood = new Dictionary<NetworkPlayer, Vector3>();
            var lowSince = new Dictionary<NetworkPlayer, float>();
            float end = Time.time + DriveSeconds;
            while (Time.time < end && gm.State == GameState.Playing)
            {
                foreach (var p in NetworkPlayer.All)
                {
                    if (!p) continue;
                    var pos = p.transform.position;
                    if (!p.IsInWorld || p.TeleportPending || pos.y >= killY) { lowSince.Remove(p); if (p.IsInWorld && pos.y > grid.Lowest - 2f) lastGood[p] = pos; continue; }
                    if (!lowSince.ContainsKey(p)) lowSince[p] = Time.time;
                    else if (Time.time - lowSince[p] > 3f)
                    {
                        lastGood.TryGetValue(p, out var from);
                        falls.Add((p.DisplayName, from, pos));
                        lowSince.Remove(p);
                        var pose = mode.GetSpawnPose(p.Slot);
                        p.Teleport(pose.position, pose.rotation, freshStart: true);
                    }
                }
                yield return null;
            }
            foreach (var f in falls) detail.AppendLine($"  FALL (not caught) {f.who}: left the world near {V(f.from)}, at {V(f.at)} 3 s later");

            DrawMap(file, grid, visible, falls);
            File.WriteAllText(Path.Combine(Folder, file + ".txt"), detail.ToString());
            string line = $"{label}: zfight visible {visible.Count} pairs ({visible.Sum(f => f.VisibleArea) * 1e4f:0} cm2), covered {covered.Count}; holes {grid.Holes.Count}; open edge {grid.OpenEdge.Count * grid.Step:0} m; falls not caught {falls.Count}; drop test {drop}";
            summary.Add(line);
            Debug.Log("[MapAudit] " + line);
            File.WriteAllLines(Path.Combine(Folder, "audit.txt"), summary);
        }

        static string V(Vector3 v) => $"({v.x:0.0},{v.y:0.00},{v.z:0.0})";

        // ================= Z-fighting =================

        struct Tri
        {
            public Vector3 A, B, C, N;
            public float D;
            public int Renderer, Material;
            public Vector2 P0, P1, P2;
            public float MinU, MaxU, MinV, MaxV;
        }

        static readonly Dictionary<Material, int> materialIds = new();
        static int MaterialId(Material m)
        {
            if (!materialIds.TryGetValue(m, out int id)) materialIds[m] = id = materialIds.Count;
            return id;
        }

        class Fight
        {
            public string A, B;
            public bool Same, SameMaterial, Duplicate;
            public float Area, VisibleArea;
            public int Count;
            public Vector3 Where, Normal;
            float best;
            public void Add(float area, bool hidden, Vector3 at, Vector3 n)
            {
                Area += area;
                if (!hidden) VisibleArea += area;
                Count++;
                if (!hidden && area > best || Count == 1) { best = area; Where = at; Normal = n; }
            }
        }

        static bool IsPlayerThing(Component c) => c.GetComponentInParent<NetworkPlayer>() != null;

        static bool Moves(Component c)
        {
            var rb = c.GetComponentInParent<Rigidbody>();
            return rb && !rb.isKinematic;
        }

        static string PathOf(Transform t)
        {
            string s = t.name;
            for (int i = 0; i < 2 && t.parent; i++) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }

        readonly Dictionary<Mesh, (Vector3[] v, int[][] sub)> meshCache = new();

        (Vector3[] v, int[][] sub)? Read(Mesh mesh)
        {
            if (meshCache.TryGetValue(mesh, out var cached)) return cached.v == null ? null : cached;
            (Vector3[] v, int[][] sub) data = (null, null);
            try
            {
                if (mesh.isReadable)
                {
                    var subs = new int[mesh.subMeshCount][];
                    for (int s = 0; s < subs.Length; s++) subs[s] = mesh.GetTopology(s) == MeshTopology.Triangles ? mesh.GetTriangles(s) : Array.Empty<int>();
                    data = (mesh.vertices, subs);
                }
                else if (FromCache(mesh) is { } fromDisk)
                {
                    data = fromDisk;
                }
                else
                {
                    using var all = Mesh.AcquireReadOnlyMeshData(mesh);
                    var md = all[0];
                    var verts = new NativeArray<Vector3>(md.vertexCount, Allocator.Temp);
                    md.GetVertices(verts);
                    var subs = new int[md.subMeshCount][];
                    for (int s = 0; s < subs.Length; s++)
                    {
                        var desc = md.GetSubMesh(s);
                        if (desc.topology != MeshTopology.Triangles) { subs[s] = Array.Empty<int>(); continue; }
                        var idx = new NativeArray<int>(desc.indexCount, Allocator.Temp);
                        md.GetIndices(idx, s);
                        subs[s] = idx.ToArray();
                        idx.Dispose();
                    }
                    data = (verts.ToArray(), subs);
                    verts.Dispose();
                }
            }
            catch (Exception e)
            {
                data = (null, null);
                Debug.LogWarning($"[MapAudit] mesh {mesh.name} unreadable: {e.Message}");
            }
            if (data.v == null || data.v.Length == 0) { unreadableMeshes++; Debug.LogWarning($"[MapAudit] mesh {mesh.name} skipped (readable {mesh.isReadable})"); meshCache[mesh] = (null, null); return null; }
            meshCache[mesh] = data;
            return data;
        }

        // Imported models are not readable while playing: ScanScenesInEditMode / DumpMeshCache write the ones a play
        // run missed (listed in missing.txt) here, keyed by their asset, and the next play run reads them back.
        static readonly string CacheFolder = Path.GetFullPath("Recordings/MapAudit/meshcache");

        static string CacheKey(Mesh mesh) =>
            UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string guid, out long id) ? $"{guid}_{id}" : null;

        static (Vector3[] v, int[][] sub)? FromCache(Mesh mesh)
        {
            string key = CacheKey(mesh);
            if (key == null) return null;
            string file = Path.Combine(CacheFolder, key + ".bin");
            if (!File.Exists(file))
            {
                Directory.CreateDirectory(CacheFolder);
                File.AppendAllText(Path.Combine(CacheFolder, "missing.txt"), key + "\n");
                return null;
            }
            using var r = new BinaryReader(File.OpenRead(file));
            var v = new Vector3[r.ReadInt32()];
            for (int i = 0; i < v.Length; i++) v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var sub = new int[r.ReadInt32()][];
            for (int s = 0; s < sub.Length; s++)
            {
                sub[s] = new int[r.ReadInt32()];
                for (int i = 0; i < sub[s].Length; i++) sub[s][i] = r.ReadInt32();
            }
            return (v, sub);
        }

        /// <summary>Edit mode: the meshes play runs could not read (missing.txt), written to the cache. -executeMethod</summary>
        public static void DumpMeshCache()
        {
            Directory.CreateDirectory(CacheFolder);
            string list = Path.Combine(CacheFolder, "missing.txt");
            // No list yet: every imported mesh of the game's art that is not readable.
            var keys = File.Exists(list)
                ? File.ReadAllLines(list).Where(l => l.Contains('_')).Distinct().ToList()
                : UnityEditor.AssetDatabase.FindAssets("t:Mesh", new[] { "Assets/_Game/Art" })
                    .Select(UnityEditor.AssetDatabase.GUIDToAssetPath).Distinct()
                    .SelectMany(UnityEditor.AssetDatabase.LoadAllAssetsAtPath).OfType<Mesh>()
                    .Where(m => !m.isReadable).Select(CacheKey).Where(k => k != null).Distinct().ToList();
            int written = 0;
            foreach (string key in keys)
            {
                string file = Path.Combine(CacheFolder, key + ".bin");
                if (File.Exists(file)) continue;
                string guid = key.Substring(0, key.IndexOf('_'));
                long id = long.Parse(key.Substring(key.IndexOf('_') + 1));
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var mesh = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>()
                    .FirstOrDefault(m => UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m, out _, out long l) && l == id);
                if (!mesh) continue;
                using var w = new BinaryWriter(File.Create(file));
                var v = mesh.vertices;
                w.Write(v.Length);
                foreach (var p in v) { w.Write(p.x); w.Write(p.y); w.Write(p.z); }
                w.Write(mesh.subMeshCount);
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var t = mesh.GetTopology(s) == MeshTopology.Triangles ? mesh.GetTriangles(s) : Array.Empty<int>();
                    w.Write(t.Length);
                    foreach (int i in t) w.Write(i);
                }
                written++;
            }
            if (File.Exists(list)) File.Delete(list);
            Debug.Log($"[MapAudit] mesh cache: {written} written");
        }

        bool skipAnimated;
        int AnimatedSkipped;

        // Moved by a script or an animation while played (cable cars, birds, cranes): where the editor has it is not
        // where it is seen.
        static readonly System.Text.RegularExpressions.Regex Movers = new("Cableway|Wander|Spin|Pumpjack|Tumbleweed|Orbit|Wave|Sway|Gull|Cheer|Rotator|Motion|Flock|Bob|Swing|Rotate|Fan|Flag|Mover|Animat|Crowd|Traffic");

        static bool Animated(Transform t)
        {
            for (; t; t = t.parent)
            {
                if (t.GetComponent<Animator>() || t.GetComponent<Animation>()) return true;
                foreach (var b in t.GetComponents<MonoBehaviour>())
                    if (b && Movers.IsMatch(b.GetType().Name)) return true;
            }
            return false;
        }

        List<Fight> ZScan(out int triangleCount, out int rendererCount)
        {
            var names = new List<string>();
            var poses = new List<Matrix4x4>();
            var tris = new List<Tri>();
            // LOD groups: only the nearest level is drawn with the others.
            var lodOthers = new HashSet<Renderer>();
            foreach (var lod in Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
            {
                var levels = lod.GetLODs();
                for (int i = 1; i < levels.Length; i++) foreach (var r in levels[i].renderers) if (r) lodOthers.Add(r);
            }
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!mr.enabled || !mr.gameObject.activeInHierarchy || mr.forceRenderingOff || lodOthers.Contains(mr)) continue;
                if (mr.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                if (IsPlayerThing(mr) || Moves(mr)) continue;
                if (skipAnimated && Animated(mr.transform)) { AnimatedSkipped++; continue; }
                var mf = mr.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                var data = Read(mf.sharedMesh);
                if (data == null) continue;
                var (verts, subs) = data.Value;
                bool batched = mr.isPartOfStaticBatch;
                int first = batched ? mr.subMeshStartIndex : 0;
                Matrix4x4 m = batched ? Matrix4x4.identity : mr.localToWorldMatrix; // a static batch: vertices already in the world
                var mats = mr.sharedMaterials;
                int id = names.Count;
                poses.Add(mr.localToWorldMatrix);
                names.Add(PathOf(mr.transform) + (batched ? "" : " {" + mf.sharedMesh.name + "}"));
                for (int s = 0; s < mats.Length; s++)
                {
                    int sub = first + s;
                    if (sub >= subs.Length) break;
                    var mat = mats[s];
                    if (!mat || mat.renderQueue > 2500) continue; // transparent: blends, does not fight
                    var ix = subs[sub];
                    for (int k = 0; k + 2 < ix.Length; k += 3)
                    {
                        Vector3 a = m.MultiplyPoint3x4(verts[ix[k]]), b = m.MultiplyPoint3x4(verts[ix[k + 1]]), c = m.MultiplyPoint3x4(verts[ix[k + 2]]);
                        var cross = Vector3.Cross(b - a, c - a);
                        float twice = cross.magnitude;
                        if (twice < 2e-4f) continue; // under 1 cm2: never a visible fight
                        var n = cross / twice;
                        tris.Add(new Tri { A = a, B = b, C = c, N = n, D = Vector3.Dot(n, a), Renderer = id, Material = MaterialId(mat) });
                    }
                }
            }
            triangleCount = tris.Count;
            rendererCount = names.Count;

            var fights = new Dictionary<(int, int), Fight>();
            // Same facing: grouped by the normal, rounded.
            foreach (var group in tris.GroupBy(t => (Mathf.RoundToInt(t.N.x * 40f), Mathf.RoundToInt(t.N.y * 40f), Mathf.RoundToInt(t.N.z * 40f))))
            {
                var list = group.ToList();
                if (list.Count < 2) continue;
                var n0 = list[0].N;
                var u = Vector3.Cross(n0, Mathf.Abs(n0.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var v = Vector3.Cross(n0, u);
                for (int i = 0; i < list.Count; i++)
                {
                    var t = list[i];
                    t.P0 = new Vector2(Vector3.Dot(t.A, u), Vector3.Dot(t.A, v));
                    t.P1 = new Vector2(Vector3.Dot(t.B, u), Vector3.Dot(t.B, v));
                    t.P2 = new Vector2(Vector3.Dot(t.C, u), Vector3.Dot(t.C, v));
                    t.MinU = Mathf.Min(t.P0.x, Mathf.Min(t.P1.x, t.P2.x)); t.MaxU = Mathf.Max(t.P0.x, Mathf.Max(t.P1.x, t.P2.x));
                    t.MinV = Mathf.Min(t.P0.y, Mathf.Min(t.P1.y, t.P2.y)); t.MaxV = Mathf.Max(t.P0.y, Mathf.Max(t.P1.y, t.P2.y));
                    list[i] = t;
                }
                // Planes: runs of triangles whose distances lie within the tolerance of the next.
                list.Sort((a, b) => a.D.CompareTo(b.D));
                int start = 0;
                for (int i = 1; i <= list.Count; i++)
                {
                    if (i < list.Count && list[i].D - list[i - 1].D <= PlaneTolerance) continue;
                    if (i - start >= 2) Sweep(list, start, i, n0, u, v, fights, names, poses);
                    start = i;
                }
            }
            return fights.Values.ToList();
        }

        static void Sweep(List<Tri> list, int from, int to, Vector3 n, Vector3 u, Vector3 v, Dictionary<(int, int), Fight> fights, List<string> names, List<Matrix4x4> poses)
        {
            var run = list.GetRange(from, to - from);
            run.Sort((a, b) => a.MinU.CompareTo(b.MinU));
            var active = new List<int>();
            var poly = new List<Vector2>(8);
            var next = new List<Vector2>(8);
            for (int i = 0; i < run.Count; i++)
            {
                var ti = run[i];
                active.RemoveAll(j => run[j].MaxU <= ti.MinU + 1e-4f);
                foreach (int j in active)
                {
                    var tj = run[j];
                    if (Mathf.Abs(ti.D - tj.D) > PlaneTolerance) continue;
                    if (tj.MaxV <= ti.MinV + 1e-4f || tj.MinV >= ti.MaxV - 1e-4f) continue;
                    if (Vector3.Dot(ti.N, tj.N) < 0.9998f) continue;
                    float area = Overlap(ti, tj, poly, next, out var centroid);
                    if (area < 1e-5f) continue;
                    var at = u * centroid.x + v * centroid.y + n * ti.D;
                    // Hidden: the spot is inside some other solid just in front of the faces.
                    bool hidden = Physics.CheckSphere(at + ti.N * 0.012f, 0.006f, ~0, QueryTriggerInteraction.Ignore);
                    var key = ti.Renderer < tj.Renderer ? (ti.Renderer, tj.Renderer) : (tj.Renderer, ti.Renderer);
                    if (!fights.TryGetValue(key, out var f)) fights[key] = f = new Fight { A = names[key.Item1], B = names[key.Item2], Same = key.Item1 == key.Item2, SameMaterial = ti.Material == tj.Material,
                        Duplicate = key.Item1 != key.Item2 && poses[key.Item1] == poses[key.Item2] };
                    f.Add(area, hidden, at, ti.N);
                }
                active.Add(i);
            }
        }

        // The area two triangles of one plane share (the first clipped by the second's edges).
        static float Overlap(in Tri a, in Tri b, List<Vector2> poly, List<Vector2> next, out Vector2 centroid)
        {
            centroid = default;
            poly.Clear();
            poly.Add(a.P0); poly.Add(a.P1); poly.Add(a.P2);
            Vector2 q0 = b.P0, q1 = b.P1, q2 = b.P2;
            float orient = Cross(q1 - q0, q2 - q0) >= 0f ? 1f : -1f;
            for (int e = 0; e < 3 && poly.Count > 0; e++)
            {
                Vector2 s = e == 0 ? q0 : e == 1 ? q1 : q2, t = e == 0 ? q1 : e == 1 ? q2 : q0;
                next.Clear();
                for (int k = 0; k < poly.Count; k++)
                {
                    Vector2 p = poly[k], r = poly[(k + 1) % poly.Count];
                    float dp = orient * Cross(t - s, p - s), dr = orient * Cross(t - s, r - s);
                    if (dp >= 0f) next.Add(p);
                    if (dp >= 0f != dr >= 0f) next.Add(p + (r - p) * (dp / (dp - dr)));
                }
                (poly, next) = (next, poly);
            }
            if (poly.Count < 3) return 0f;
            float area = 0f;
            Vector2 c = default;
            for (int k = 0; k < poly.Count; k++)
            {
                Vector2 p = poly[k], r = poly[(k + 1) % poly.Count];
                float w = Cross(p, r);
                area += w;
                c += (p + r) * w;
            }
            if (Mathf.Abs(area) < 1e-9f) return 0f;
            centroid = c / (3f * area);
            return Mathf.Abs(area) * 0.5f;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        // ================= Floor =================

        class Hole
        {
            public int Cells;
            public Vector3 Center;
            public float SizeX, SizeZ, FloorY;
        }

        class Grid
        {
            public int Nx, Nz;
            public float Step, Lowest;
            public Vector3 Min, Max;
            public float[] H;
            public List<Hole> Holes = new();
            public List<int> OpenEdge = new();
            public HashSet<int> HoleCells = new();
            public bool[] Reach;
            public int ReachCount;
            public bool Has(int x, int z) => x >= 0 && z >= 0 && x < Nx && z < Nz && !float.IsNaN(H[z * Nx + x]);
        }

        static readonly IComparer<RaycastHit> ByDistance = Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

        static bool Solid(Collider c) => c && !c.isTrigger && !IsPlayerThing(c) && !(c.attachedRigidbody && !c.attachedRigidbody.isKinematic);

        static Grid FloorGrid(float refY, IEnumerable<Vector3> cars)
        {
            var g = new Grid();
            bool any = false;
            Bounds b = default;
            foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (!c.enabled || !c.gameObject.activeInHierarchy || !Solid(c)) continue;
                if (c is TerrainCollider) { }
                var cb = c.bounds;
                if (cb.size.x > 5000f || cb.size.z > 5000f) continue;
                if (!any) { b = cb; any = true; } else b.Encapsulate(cb);
            }
            if (!any) b = new Bounds(Vector3.zero, Vector3.one * 10f);
            g.Min = b.min; g.Max = b.max;
            float extent = Mathf.Max(b.size.x, b.size.z);
            g.Step = Mathf.Max(0.5f, extent / 900f);
            g.Nx = Mathf.Max(1, Mathf.CeilToInt(b.size.x / g.Step));
            g.Nz = Mathf.Max(1, Mathf.CeilToInt(b.size.z / g.Step));
            g.H = new float[g.Nx * g.Nz];
            var hits = new RaycastHit[16];
            float top = b.max.y + 2f, length = b.size.y + 4f;
            g.Lowest = float.PositiveInfinity;
            for (int z = 0; z < g.Nz; z++)
            for (int x = 0; x < g.Nx; x++)
            {
                var from = new Vector3(g.Min.x + (x + 0.5f) * g.Step, top, g.Min.z + (z + 0.5f) * g.Step);
                int count = Physics.RaycastNonAlloc(from, Vector3.down, hits, length, ~0, QueryTriggerInteraction.Ignore);
                Array.Sort(hits, 0, count, ByDistance);
                // The floor a car is on: an upward face with room for a car above it, the highest not far over the
                // cars (not a stadium's lid); none of those: the highest such face at all.
                float best = float.NaN, fallback = float.NaN, above = float.PositiveInfinity;
                for (int k = 0; k < count; k++)
                {
                    var hit = hits[k];
                    if (!Solid(hit.collider)) continue;
                    float y = hit.point.y;
                    bool floor = hit.normal.y > 0.3f && above - y >= 1.2f;
                    above = y;
                    if (!floor) continue;
                    if (float.IsNaN(fallback)) fallback = y;
                    if (y <= refY + 6f) { best = y; break; }
                }
                if (float.IsNaN(best)) best = fallback;
                g.H[z * g.Nx + x] = best;
                if (!float.IsNaN(best)) g.Lowest = Mathf.Min(g.Lowest, best);
            }
            if (float.IsInfinity(g.Lowest)) g.Lowest = b.min.y;

            // Where a car can get: from the cars' cells over steps a wheel climbs (or a short drop).
            g.Reach = new bool[g.H.Length];
            var frontier = new Queue<int>();
            foreach (var car in cars)
            {
                int cx = Mathf.FloorToInt((car.x - g.Min.x) / g.Step), cz = Mathf.FloorToInt((car.z - g.Min.z) / g.Step);
                if (!g.Has(cx, cz) || g.Reach[cz * g.Nx + cx]) continue;
                g.Reach[cz * g.Nx + cx] = true;
                frontier.Enqueue(cz * g.Nx + cx);
            }
            float climb = Mathf.Max(0.7f, g.Step * 1.2f);
            while (frontier.Count > 0)
            {
                int i = frontier.Dequeue();
                int x = i % g.Nx, z = i / g.Nx;
                g.ReachCount++;
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, nz = z + dz;
                    if (!g.Has(nx, nz)) continue;
                    int ni = nz * g.Nx + nx;
                    if (g.Reach[ni]) continue;
                    float d = g.H[ni] - g.H[i];
                    if (d > climb || d < -6f) continue;
                    g.Reach[ni] = true;
                    frontier.Enqueue(ni);
                }
            }
            bool NearReach(int x, int z)
            {
                for (int a = -2; a <= 2; a++) for (int b2 = -2; b2 <= 2; b2++)
                {
                    int nx = x + a, nz = z + b2;
                    if (nx >= 0 && nz >= 0 && nx < g.Nx && nz < g.Nz && g.Reach[nz * g.Nx + nx]) return true;
                }
                return false;
            }

            // Holes: no floor in a cell with floor on all four sides close by (a gap, not the world's end).
            int reach = Mathf.Max(2, Mathf.CeilToInt(6f / g.Step));
            bool Enclosed(int x, int z)
            {
                int found = 0;
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    for (int r = 1; r <= reach; r++)
                        if (g.Has(x + dx * r, z + dz * r)) { found++; break; }
                return found == 4;
            }
            var seen = new bool[g.H.Length];
            for (int z = 0; z < g.Nz; z++)
            for (int x = 0; x < g.Nx; x++)
            {
                int i = z * g.Nx + x;
                if (seen[i] || g.Has(x, z) || !Enclosed(x, z) || !NearReach(x, z)) continue;
                var hole = new Hole();
                var queue = new Queue<(int, int)>();
                queue.Enqueue((x, z)); seen[i] = true;
                int minX = x, maxX = x, minZ = z, maxZ = z;
                float floorSum = 0f; int floorN = 0;
                bool open = false;
                while (queue.Count > 0)
                {
                    var (cx, cz) = queue.Dequeue();
                    hole.Cells++;
                    g.HoleCells.Add(cz * g.Nx + cx);
                    minX = Math.Min(minX, cx); maxX = Math.Max(maxX, cx); minZ = Math.Min(minZ, cz); maxZ = Math.Max(maxZ, cz);
                    foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int nx = cx + dx, nz = cz + dz;
                        if (nx < 0 || nz < 0 || nx >= g.Nx || nz >= g.Nz) { open = true; continue; }
                        int ni = nz * g.Nx + nx;
                        if (g.Has(nx, nz)) { floorSum += g.H[ni]; floorN++; continue; }
                        if (seen[ni]) continue;
                        seen[ni] = true;
                        if (!Enclosed(nx, nz)) { open = true; continue; }
                        queue.Enqueue((nx, nz));
                    }
                }
                if (open && hole.Cells > 400) continue; // the outside, reaching in
                hole.SizeX = (maxX - minX + 1) * g.Step;
                hole.SizeZ = (maxZ - minZ + 1) * g.Step;
                hole.FloorY = floorN > 0 ? floorSum / floorN : 0f;
                hole.Center = new Vector3(g.Min.x + (minX + maxX + 1) * 0.5f * g.Step, hole.FloorY, g.Min.z + (minZ + maxZ + 1) * 0.5f * g.Step);
                if (hole.SizeX < 1.2f && hole.SizeZ < 1.2f && hole.Cells <= 2) continue; // narrower than a wheel
                g.Holes.Add(hole);
            }

            // Open edges: floor whose neighbour is nothing at all, with nothing standing in the way at a car's height.
            for (int z = 0; z < g.Nz; z++)
            for (int x = 0; x < g.Nx; x++)
            {
                if (!g.Has(x, z) || !g.Reach[z * g.Nx + x]) continue;
                float h = g.H[z * g.Nx + x];
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, nz = z + dz;
                    bool outside = nx < 0 || nz < 0 || nx >= g.Nx || nz >= g.Nz;
                    if (!outside && g.Has(nx, nz)) continue;
                    if (!outside && g.HoleCells.Contains(nz * g.Nx + nx)) continue;
                    var from = new Vector3(g.Min.x + (x + 0.5f) * g.Step, h + 0.6f, g.Min.z + (z + 0.5f) * g.Step);
                    var dir = new Vector3(dx, 0f, dz);
                    bool blocked = false;
                    int count = Physics.RaycastNonAlloc(from - dir * g.Step * 0.5f, dir, hits, g.Step * 2f + 0.5f, ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < count && !blocked; k++) if (Solid(hits[k].collider)) blocked = true;
                    if (!blocked) { g.OpenEdge.Add(z * g.Nx + x); break; }
                }
            }
            return g;
        }

        void DrawMap(string file, Grid g, List<Fight> fights, List<(string who, Vector3 from, Vector3 at)> falls)
        {
            int scale = Mathf.Clamp(1024 / Mathf.Max(g.Nx, g.Nz), 1, 4);
            int w = g.Nx * scale, h = g.Nz * scale;
            if (w * h > 4096 * 4096) return;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var px = new Color32[w * h];
            float lo = g.Lowest, hi = lo + 1f;
            foreach (float y in g.H) if (!float.IsNaN(y)) hi = Mathf.Max(hi, y);
            for (int z = 0; z < g.Nz; z++)
            for (int x = 0; x < g.Nx; x++)
            {
                int i = z * g.Nx + x;
                float y = g.H[i];
                Color32 c = float.IsNaN(y) ? new Color32(20, 10, 30, 255) : (Color32)Color.Lerp(new Color(0.15f, 0.25f, 0.15f), new Color(0.9f, 0.9f, 0.85f), (y - lo) / (hi - lo));
                if (!float.IsNaN(y) && !g.Reach[i]) c = new Color32((byte)(c.r / 2), (byte)(c.g / 2), (byte)(c.b / 2 + 60), 255);
                if (g.HoleCells.Contains(i)) c = new Color32(255, 0, 255, 255);
                for (int a = 0; a < scale; a++) for (int b2 = 0; b2 < scale; b2++) px[(z * scale + a) * w + x * scale + b2] = c;
            }
            void Dot(Vector3 p, Color32 c, int r)
            {
                int cx = Mathf.RoundToInt((p.x - g.Min.x) / g.Step * scale), cz = Mathf.RoundToInt((p.z - g.Min.z) / g.Step * scale);
                for (int a = -r; a <= r; a++) for (int b2 = -r; b2 <= r; b2++)
                {
                    int x = cx + a, z = cz + b2;
                    if (x >= 0 && z >= 0 && x < w && z < h) px[z * w + x] = c;
                }
            }
            foreach (int i in g.OpenEdge) Dot(new Vector3(g.Min.x + (i % g.Nx + 0.5f) * g.Step, 0f, g.Min.z + (i / g.Nx + 0.5f) * g.Step), new Color32(255, 220, 0, 255), 0);
            foreach (var f in fights) Dot(f.Where, new Color32(255, 0, 0, 255), 2);
            foreach (var f in falls) Dot(f.from, new Color32(0, 255, 255, 255), 4);
            tex.SetPixels32(px);
            tex.Apply(false);
            File.WriteAllBytes(Path.Combine(Folder, file + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        // ================= Scene maps in edit mode =================

        /// <summary>
        /// The z-fighting scan over every map scene opened in the editor (not playing): imported models are not readable
        /// in play mode, and static batching merges them there. -executeMethod CarParty.Tests.MapAuditPlaytest.ScanScenesInEditMode
        /// </summary>
        public static void ScanScenesInEditMode()
        {
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            Directory.CreateDirectory(Folder);
            var audit = new MapAuditPlaytest { skipAnimated = true };
            var lines = new List<string>();
            string only = Environment.GetEnvironmentVariable("MAPAUDIT_ONLY") ?? string.Empty;
            var paths = UnityEditor.AssetDatabase.FindAssets("t:Scene", new[] { "Assets/_Game/Scenes/Maps" })
                .Select(UnityEditor.AssetDatabase.GUIDToAssetPath).OrderBy(x => x).ToList();
            foreach (string path in paths)
            {
                string name = Path.GetFileNameWithoutExtension(path);
                if (only.Length > 0 && !only.Split(',').Any(o => name.IndexOf(o, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                try
                {
                    UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                    Physics.SyncTransforms();
                    audit.meshCache.Clear();
                    audit.AnimatedSkipped = 0;
                    var fights = audit.ZScan(out int tris, out int rends);
                    var visible = fights.Where(f => f.VisibleArea >= MinOverlap).OrderByDescending(f => f.VisibleArea).ToList();
                    var covered = fights.Where(f => f.VisibleArea < MinOverlap).OrderByDescending(f => f.Area).ToList();
                    var detail = new StringBuilder();
                    detail.AppendLine($"# scene {name}: renderers {rends}, triangles {tris}; {visible.Count} visible pairs, {covered.Count} covered pairs");
                    foreach (var f in visible.Take(150))
                        detail.AppendLine($"  ZF {f.Area * 1e4f:0}cm2 (visible {f.VisibleArea * 1e4f:0}) x{f.Count} at {V(f.Where)} n{V(f.Normal)}{(f.Same ? " SAME" : "")}{(f.SameMaterial ? " same-material" : "")}{(f.Duplicate ? " DUPLICATE" : "")}: {f.A}  <>  {f.B}");
                    foreach (var f in covered.Take(30))
                        detail.AppendLine($"  zf-covered {f.Area * 1e4f:0}cm2 x{f.Count} at {V(f.Where)} n{V(f.Normal)}: {f.A}  <>  {f.B}");
                    File.WriteAllText(Path.Combine(Folder, "scene_" + Safe(name) + ".txt"), detail.ToString());
                    int diff = visible.Count(f => !f.SameMaterial);
                    lines.Add($"scene {name}: renderers {rends} ({audit.AnimatedSkipped} moving skipped), triangles {tris}; different-material visible {diff}; zfight visible {visible.Count} pairs ({visible.Sum(f => f.VisibleArea) * 1e4f:0} cm2), covered {covered.Count}");
                }
                catch (Exception e)
                {
                    lines.Add($"scene {name}: FAILED {e.GetType().Name}: {e.Message}");
                }
                File.WriteAllLines(Path.Combine(Folder, "scenes.txt"), lines);
            }
            lines.Add($"unreadable meshes skipped: {audit.unreadableMeshes}");
            File.WriteAllLines(Path.Combine(Folder, "scenes.txt"), lines);
        }

        // ================= Harness =================

        void Listen(string message, string stack, LogType type)
        {
            if (type is not (LogType.Error or LogType.Exception or LogType.Assert)) return;
            string line = $"{type}: {message}";
            if (type == LogType.Exception) line += "\n    " + stack.Replace("\n", "\n    ");
            if (problems.Count < 300 && !problems.Contains(line)) problems.Add(line);
        }

        static void MakeLocalABot()
        {
            var local = NetworkPlayer.Local;
            if (!local) return;
            var field = typeof(NetworkPlayer).GetField("isBot", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field?.GetValue(local) is NetworkVariable<bool> isBot) isBot.Value = true;
            var input = local.GetComponent<CarParty.Cars.CarInput>();
            if (input) input.enabled = false;
            if (!local.GetComponent<BotDriver>()) local.gameObject.AddComponent<BotDriver>();
        }

        static IEnumerator PlayFor(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        static IEnumerator Wait(Func<bool> condition, float realSeconds)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            if (!condition()) Debug.LogWarning("[MapAudit] gave up waiting");
        }

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
            Time.captureFramerate = 0;
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                float end = Time.realtimeSinceStartup + 5f;
                while (NetworkManager.Singleton.IsListening && Time.realtimeSinceStartup < end) yield return null;
            }
        }
    }

    /// <summary>
    /// Static batching off for the audit's play run (put back after): batched renderers draw a "Combined Mesh" that a
    /// play run cannot read, so without this most of a scene's static art is never checked for z-fighting.
    /// </summary>
    public class MapAuditNoStaticBatching : IPrebuildSetup, IPostBuildCleanup
    {
        const string Key = "MapAudit.StaticBatchingWas";

        static MethodInfo Find(string name, int args) => typeof(UnityEditor.PlayerSettings)
            .GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .FirstOrDefault(m => m.Name == name && m.GetParameters().Length == args && m.GetParameters()[0].ParameterType == typeof(UnityEditor.BuildTarget));

        public void Setup()
        {
            var get = Find("GetStaticBatchingForPlatform", 1);
            var set = Find("SetStaticBatchingForPlatform", 2);
            if (get == null || set == null) { Debug.LogWarning("[MapAudit] static batching switch not found; batched meshes stay unread"); return; }
            var target = UnityEditor.EditorUserBuildSettings.activeBuildTarget;
            bool was = (bool)get.Invoke(null, new object[] { target });
            UnityEditor.SessionState.SetInt(Key, was ? 1 : 0);
            if (was) set.Invoke(null, new object[] { target, false });
            Debug.Log($"[MapAudit] static batching off for the audit (was {was})");
        }

        public void Cleanup()
        {
            int was = UnityEditor.SessionState.GetInt(Key, -1);
            var set = Find("SetStaticBatchingForPlatform", 2);
            if (was == 1 && set != null) set.Invoke(null, new object[] { UnityEditor.EditorUserBuildSettings.activeBuildTarget, true });
            UnityEditor.SessionState.EraseInt(Key);
        }
    }
}
#endif

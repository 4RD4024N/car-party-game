using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CarParty.Core;
using CarParty.Modes;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// What capture the flag's two green fields share (the golf club, PrototypeBuilder.CtfGolf.cs, and the forest camp, PrototypeBuilder.CtfForest.cs):
    /// the mode's centre read from the Playground, the scene's stamp, the palette's variants, the <see cref="MapLinks"/> that hand the mode its bases and starts
    /// (MK_BASE_RED / MK_BASE_BLUE, MK_SPAWN_RED_n / MK_SPAWN_BLUE_n), the loose things' bodies, particles, and the check of a built scene against the mode's contract.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        // the bots' map of a modelled flag field: CaptureTheFlagMode.BotArea, the field's 140 x 76 and 30 more each way
        static readonly Vector3 CtfLandBotArea = new(170f, 40f, 106f);

        /// <summary>CaptureTheFlagMode's centre, as the Playground has it: the model's root stands there</summary>
        static Vector3 CtfLandOrigin()
        {
            var fallback = new Vector3(0f, 300f, 1000f);
            if (!File.Exists(PlaygroundScenePath)) return fallback;
            var match = Regex.Match(File.ReadAllText(PlaygroundScenePath).Replace("\r\n", "\n"),
                @"m_EditorClassIdentifier: CarParty\.Runtime::CarParty\.Modes\.CaptureTheFlagMode\n(?:  (?!center:).*\n)*?  center: \{x: ([-\d.eE+]+), y: ([-\d.eE+]+), z: ([-\d.eE+]+)\}");
            if (!match.Success) return fallback;
            float Value(int group) => float.Parse(match.Groups[group].Value, System.Globalization.CultureInfo.InvariantCulture);
            return new Vector3(Value(1), Value(2), Value(3));
        }

        static string CtfLandStamp(string modelPath, int version)
        {
            var bytes = File.Exists(modelPath) ? File.ReadAllBytes(modelPath) : new byte[0];
            return Hash128.Compute(System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes))
                                   + "|" + CtfLandOrigin().ToString("F2") + "|v" + version).ToString().Substring(0, 10);
        }

        /// <summary>Model present, scene missing or built from another model / centre / version</summary>
        static bool CtfLandOutOfDate(string modelPath, string scenePath, string stampPrefix, int version)
        {
            if (!File.Exists(modelPath)) return false;
            return !File.Exists(scenePath) || !File.ReadAllText(scenePath).Contains("m_Name: " + stampPrefix + CtfLandStamp(modelPath, version));
        }

        // a changed model of either field is rebuilt by the next upkeep
        class CtfLandImports : AssetPostprocessor
        {
            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                foreach (string raw in imported)
                {
                    string path = raw.Replace('\\', '/');
                    if (path.EndsWith(CtfGolfModelPath) || path.EndsWith(Root + "/Art/Arenas/CtfForestMap.fbx")) playgroundDue = true;
                }
            }
        }

        /// <summary>A variant of the city palette's material (water's sheen, lit windows), made once and kept as an asset</summary>
        static Material CtfLandMaterial(string field, string name, float smoothness, float emission, Color? tint = null)
        {
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            string path = $"{Root}/Art/Arenas/Palette_{field}_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", palette);
            m.SetColor("_BaseColor", tint ?? Color.white);
            m.SetFloat("_Smoothness", smoothness);
            if (emission > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", palette);
                m.SetColor("_EmissionColor", Color.white * emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The scene's links: the mode's two base markers and each team's starts, in the markers' order</summary>
        static MapLinks CtfLandLinks(Transform root)
        {
            string component = $"{typeof(CaptureTheFlagMode).FullName}, {typeof(CaptureTheFlagMode).Assembly.GetName().Name}";
            Object[] Marks(string prefix) => FindAllPrefixed(root, prefix).Cast<Object>().ToArray();
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "redBase", array = false, values = Marks("MK_BASE_RED") },
                new() { target = "GameSystems", component = component, field = "blueBase", array = false, values = Marks("MK_BASE_BLUE") },
                new() { target = "GameSystems", component = component, field = "redSpawns", array = true, values = Marks("MK_SPAWN_RED_") },
                new() { target = "GameSystems", component = component, field = "blueSpawns", array = true, values = Marks("MK_SPAWN_BLUE_") },
            });
            EditorUtility.SetDirty(links);
            return links;
        }

        /// <summary>What a kind of loose thing (BRK_kind_nn) is made of: its weight, its sound, and its shape where the model's box is not it</summary>
        struct CtfLandLoose
        {
            public float mass;
            public Impact.ImpactSurface surface;
            // a round thing: a standing capsule (radius, height) over a flat foot, so it stays up until hit and rolls after
            public float radius, height;
            // or boxes (centre, size) in the thing's own space, y up from its foot; neither: the model's box
            public (Vector3 centre, Vector3 size)[] boxes;
            // a tall thing on a small foot: its weight this high over the foot (0: where the colliders put it), so it does not tip by itself on uneven ground
            public float weightAt;
        }

        /// <summary>Gives each loose thing its kind's collider, mass and sound; returns how many of each kind</summary>
        static Dictionary<string, int> CtfLandSetLoose(Transform root, Dictionary<string, CtfLandLoose> kinds)
        {
            var counts = new Dictionary<string, int>();
            foreach (var body in root.GetComponentsInChildren<Rigidbody>(true))
            {
                if (!body.name.StartsWith("BRK_")) continue;
                string kind = body.name.Split('_')[1];
                if (!kinds.TryGetValue(kind, out var k)) continue;
                var go = body.gameObject;
                if (k.radius > 0f || k.boxes != null)
                    foreach (var c in go.GetComponents<Collider>()) Object.DestroyImmediate(c);
                if (k.radius > 0f)
                {
                    var capsule = go.AddComponent<CapsuleCollider>();
                    capsule.direction = 1;
                    capsule.radius = k.radius;
                    capsule.height = Mathf.Max(k.height - 0.12f, k.radius * 2f);
                    capsule.center = new Vector3(0f, 0.12f + capsule.height * 0.5f, 0f);
                    var foot = go.AddComponent<BoxCollider>();
                    foot.size = new Vector3(k.radius * 1.3f, 0.24f, k.radius * 1.3f);
                    foot.center = new Vector3(0f, 0.12f, 0f);
                }
                else if (k.boxes != null)
                    foreach (var (centre, size) in k.boxes)
                    {
                        var box = go.AddComponent<BoxCollider>();
                        box.center = centre;
                        box.size = size;
                    }
                // stood on the ground the cars drive on (the mesh between its points is not quite the plan's height): the highest under its foot
                Physics.SyncTransforms();
                float ground = float.MinValue;
                Vector3 at = body.transform.position;
                foreach (var off in new[] { Vector3.zero, new Vector3(0.15f, 0f, 0.15f), new Vector3(-0.15f, 0f, 0.15f), new Vector3(0.15f, 0f, -0.15f), new Vector3(-0.15f, 0f, -0.15f) })
                {
                    int under = Physics.RaycastNonAlloc(at + off + Vector3.up * 2.5f, Vector3.down, CtfLandHits, 6f, ~0, QueryTriggerInteraction.Ignore);
                    float top = float.MinValue;
                    for (int h = 0; h < under; h++)
                        if (!CtfLandHits[h].collider.attachedRigidbody) top = Mathf.Max(top, CtfLandHits[h].point.y);
                    ground = Mathf.Max(ground, top);
                }
                if (ground > float.MinValue) body.transform.position = new Vector3(at.x, ground + 0.02f, at.z);
                body.mass = k.mass;
                if (k.weightAt > 0f)
                {
                    body.automaticCenterOfMass = false;
                    body.centerOfMass = new Vector3(0f, k.weightAt, 0f);
                }
                body.interpolation = RigidbodyInterpolation.Interpolate;
                Impact.ImpactSurfaceTag.Set(go, k.surface);
                counts[kind] = counts.TryGetValue(kind, out int n) ? n + 1 : 1;
            }
            return counts;
        }

        static ParticleSystem CtfLandParticles(Transform parent, string name, Vector3 at, Material material, int most)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.startColor = Color.white;
            main.maxParticles = most;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        static void CtfLandFade(ParticleSystem ps, float full, float hold)
        {
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, full), new GradientAlphaKey(1f, hold), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
        }

        /// <summary>A thing that a script moves: an upright carrier where it stands, the thing under it as modelled, nothing of it static</summary>
        static Transform CtfLandCarrier(Transform thing, Transform parent, string name)
        {
            var carrier = new GameObject(name).transform;
            carrier.SetParent(parent, false);
            var heading = Vector3.ProjectOnPlane(thing.forward, Vector3.up);
            carrier.SetPositionAndRotation(thing.position, heading.sqrMagnitude > 0.01f ? Quaternion.LookRotation(heading.normalized) : Quaternion.identity);
            thing.SetParent(carrier, true);
            foreach (var child in thing.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
            return carrier;
        }

        static readonly RaycastHit[] CtfLandHits = new RaycastHit[32];
        static readonly Collider[] CtfLandOverlaps = new Collider[32];

        /// <summary>
        /// Checks a built field against CaptureTheFlagMode's contract (CaptureTheFlagMode.Modelled.cs): the links and their markers (bases and starts on the ground,
        /// starts apart, clear and looking away from their own base), a bot's map of the field read off the colliders the way BotGrid reads it
        /// (both bases and every start joined), no way out (rays from every drivable cell, at a wheel's, a roof's and a jump's height, meet a collider inside the bots' area),
        /// ground heights the flag's drop and the reset can use, the loose things' bodies, and the scene's place in the mode's list and the build.
        /// </summary>
        static bool CheckCtfLand(string tag, string scenePath, string sceneName, int looseAtLeast)
        {
            bool ok = true;
            void Fail(string what)
            {
                ok = false;
                Debug.LogError($"[{tag}] FAIL " + what);
            }

            Vector3 origin = CtfLandOrigin();
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var all = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
            Physics.SyncTransforms();

            bool Static(Collider c) => !c.attachedRigidbody || c.attachedRigidbody.isKinematic;

            // CaptureTheFlagMode.ModelledGroundY: the highest static collider under a point 4 m over this one
            float Ground(Vector3 at)
            {
                int n = Physics.RaycastNonAlloc(new Vector3(at.x, at.y + 4f, at.z), Vector3.down, CtfLandHits, 120f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.NegativeInfinity;
                for (int i = 0; i < n; i++)
                    if (Static(CtfLandHits[i].collider)) best = Mathf.Max(best, CtfLandHits[i].point.y);
                return best;
            }

            // the links and their markers
            var links = roots.SelectMany(r => r.GetComponentsInChildren<MapLinks>(true)).FirstOrDefault();
            Transform[] Linked(string field, bool array)
            {
                var link = links ? links.Links.FirstOrDefault(l => l.field == field) : null;
                if (link == null || link.array != array || link.target != "GameSystems" || !link.component.StartsWith(typeof(CaptureTheFlagMode).FullName))
                {
                    Fail($"no map link for {field}");
                    return new Transform[0];
                }
                var marks = link.values.OfType<Transform>().ToArray();
                if (marks.Length != link.values.Length) Fail($"{field} links something that is no marker");
                return marks;
            }
            var redBase = Linked("redBase", false);
            var blueBase = Linked("blueBase", false);
            var redSpawns = Linked("redSpawns", true);
            var blueSpawns = Linked("blueSpawns", true);
            if (redBase.Length != 1 || blueBase.Length != 1) Fail("a base marker is missing");
            if (redSpawns.Length < 4 || redSpawns.Length > 8 || blueSpawns.Length != redSpawns.Length) Fail($"starts: {redSpawns.Length} red, {blueSpawns.Length} blue (4 to 8 each)");
            if (!ok) return false;
            Vector3 red = redBase[0].position, blue = blueBase[0].position;
            if (red.x >= blue.x) Fail("red's base is not on the -x side");

            // the bots' map, as BotGrid builds it: 2.5 m cells, the floor nearest the centre's height, shut where a car's capsule meets something, linked over small steps
            const float cell = 2.5f, carRadius = 0.95f, stepUp = 1.1f, floorBand = 6f;
            var min = origin - CtfLandBotArea * 0.5f;
            int w = Mathf.CeilToInt(CtfLandBotArea.x / cell), d = Mathf.CeilToInt(CtfLandBotArea.z / cell);
            var open = new bool[w * d];
            var floor = new float[w * d];
            Vector3 Centre(int i) => new(min.x + cell * 0.5f + i % w * cell, floor[i], min.z + cell * 0.5f + i / w * cell);
            int CellAt(Vector3 p)
            {
                int x = Mathf.RoundToInt((p.x - min.x - cell * 0.5f) / cell), z = Mathf.RoundToInt((p.z - min.z - cell * 0.5f) / cell);
                return x < 0 || z < 0 || x >= w || z >= d ? -1 : x + z * w;
            }
            for (int i = 0; i < w * d; i++)
            {
                floor[i] = origin.y;
                Vector3 at = Centre(i);
                int n = Physics.RaycastNonAlloc(new Vector3(at.x, origin.y + CtfLandBotArea.y * 0.5f + 10f, at.z), Vector3.down, CtfLandHits, CtfLandBotArea.y * 0.5f + 10f + floorBand, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                for (int k = 0; k < n; k++)
                {
                    var hit = CtfLandHits[k];
                    if (hit.collider.attachedRigidbody || hit.normal.y < 0.7f) continue;
                    float off = Mathf.Abs(hit.point.y - origin.y);
                    if (off > floorBand || off >= best) continue;
                    best = off;
                    floor[i] = hit.point.y;
                }
                if (best == float.MaxValue) continue;
                Vector3 ground = Centre(i);
                int m = Physics.OverlapCapsuleNonAlloc(ground + Vector3.up * (0.35f + carRadius), ground + Vector3.up * 1.45f, carRadius, CtfLandOverlaps, ~0, QueryTriggerInteraction.Ignore);
                bool shut = false;
                for (int k = 0; k < m; k++) shut |= !CtfLandOverlaps[k].attachedRigidbody;
                open[i] = !shut;
            }
            bool Wall(Vector3 a, Vector3 b)
            {
                foreach (float up in new[] { 0.6f, 1.4f })
                {
                    Vector3 from = a + Vector3.up * up, delta = b + Vector3.up * up - from;
                    int n = Physics.RaycastNonAlloc(from, delta.normalized, CtfLandHits, delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n; k++)
                        if (!CtfLandHits[k].collider.attachedRigidbody && CtfLandHits[k].normal.y < 0.6f) return true;
                }
                return false;
            }
            var seen = new HashSet<int>();
            var todo = new Stack<int>();
            int start = CellAt(red);
            if (start < 0 || !open[start]) Fail("red's base is not on drivable ground");
            else
            {
                seen.Add(start);
                todo.Push(start);
            }
            while (todo.Count > 0)
            {
                int i = todo.Pop(), x = i % w, z = i / w;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, nz = z + dz, j = nx + nz * w;
                    if ((dx == 0 && dz == 0) || nx < 0 || nz < 0 || nx >= w || nz >= d || !open[j] || seen.Contains(j)) continue;
                    if (Mathf.Abs(floor[i] - floor[j]) > stepUp || Wall(Centre(i), Centre(j))) continue;
                    seen.Add(j);
                    todo.Push(j);
                }
            }
            int openCount = open.Count(o => o), cutOff = openCount - seen.Count;
            bool Reached(Vector3 p) => seen.Contains(CellAt(p));
            float lowest = float.MaxValue, highest = float.MinValue, widest = 0f, deepest = 0f;
            foreach (int i in seen)
            {
                lowest = Mathf.Min(lowest, floor[i] - origin.y);
                highest = Mathf.Max(highest, floor[i] - origin.y);
                Vector3 at = Centre(i) - origin;
                widest = Mathf.Max(widest, Mathf.Abs(at.x));
                deepest = Mathf.Max(deepest, Mathf.Abs(at.z));
            }
            Debug.Log($"[{tag}] Bot map: {w} x {d} cells of {cell} m, {openCount} drivable, {seen.Count} joined to red's base, {cutOff} cut off; " +
                      $"the joined ground reaches {widest:F1} m along x and {deepest:F1} m along z, heights {lowest:F2}..{highest:F2}; blue's base joined: {Reached(blue)}");
            if (!Reached(blue)) Fail("no way from red's base to blue's over the bots' map");
            if (cutOff > openCount / 50)
            {
                var lost = Enumerable.Range(0, w * d).Where(i => open[i] && !seen.Contains(i)).ToList();
                Fail($"{cutOff} drivable cells are cut off from the bases, such as " + string.Join(" ", lost.Where((_, k) => k % Mathf.Max(1, lost.Count / 14) == 0).Select(i => $"{Centre(i) - origin:F0}")));
            }

            // bases and starts
            void OnGround(Transform mark)
            {
                float y = Ground(mark.position);
                if (Mathf.Abs(y - mark.position.y) > 0.2f) Fail($"{mark.name} is {mark.position.y - y:F2} m off the ground");
                if (!Reached(mark.position)) Fail($"{mark.name} is not on ground a car can drive to");
            }
            OnGround(redBase[0]);
            OnGround(blueBase[0]);
            float nearestPair = float.MaxValue, tightest = float.MaxValue;
            foreach (var (starts, home) in new[] { (redSpawns, red), (blueSpawns, blue) })
            {
                for (int i = 0; i < starts.Length; i++)
                {
                    var s = starts[i];
                    OnGround(s);
                    for (int j = i + 1; j < starts.Length; j++) nearestPair = Mathf.Min(nearestPair, Vector3.Distance(s.position, starts[j].position));
                    Vector3 forward = s.forward, away = Vector3.ProjectOnPlane(s.position - home, Vector3.up).normalized;
                    if (Mathf.Abs(forward.y) > 0.2f) Fail($"{s.name} does not look level ({forward:F2}): export axes?");
                    else if (Vector3.Dot(Vector3.ProjectOnPlane(forward, Vector3.up).normalized, away) < 0.3f) Fail($"{s.name} does not look away from its base");
                    // the car as ModelledSpawn puts it: 0.6 m over the marker; nothing solid in it, and room round it
                    int m = Physics.OverlapBoxNonAlloc(s.position + Vector3.up * 1.5f, new Vector3(1.1f, 0.7f, 2.4f), CtfLandOverlaps, Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, Vector3.up).normalized), ~0, QueryTriggerInteraction.Ignore);
                    if (m > 0) Fail($"{s.name} is inside {CtfLandOverlaps[0].name}");
                    for (int k = 0; k < 16; k++)
                    {
                        var dir = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
                        if (Physics.Raycast(s.position + Vector3.up * 1.1f, dir, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore)) tightest = Mathf.Min(tightest, hit.distance);
                    }
                }
            }
            Debug.Log($"[{tag}] Markers: red's base {red - origin:F2}, blue's {blue - origin:F2} (from the centre), {redSpawns.Length} + {blueSpawns.Length} starts, " +
                      $"nearest two {nearestPair:F1} m apart, the nearest thing to any of them {tightest:F1} m away");
            if (nearestPair < 6f) Fail("two starts are nearer than 6 m");
            if (tightest < 3.5f) Fail("something stands within 3.5 m of a start");

            // no way out: from every joined cell, rays all round meet a static collider inside the bots' area
            int casts = 0, gaps = 0;
            float farthest = 0f;
            foreach (int i in seen)
            {
                if ((i % w + i / w) % 2 == 1) continue;
                Vector3 from = Centre(i);
                for (int k = 0; k < 16; k++)
                foreach (float height in new[] { 0.5f, 3f, 9f })
                {
                    var dir = Quaternion.Euler(0f, k * 22.5f + 7f, 0f) * Vector3.forward;
                    casts++;
                    int n = Physics.RaycastNonAlloc(from + Vector3.up * height, dir, CtfLandHits, 400f, ~0, QueryTriggerInteraction.Ignore);
                    float nearest = float.MaxValue;
                    Vector3 at = default;
                    for (int q = 0; q < n; q++)
                        if (Static(CtfLandHits[q].collider) && CtfLandHits[q].distance < nearest)
                        {
                            nearest = CtfLandHits[q].distance;
                            at = CtfLandHits[q].point - origin;
                        }
                    if (nearest == float.MaxValue || Mathf.Abs(at.x) > CtfLandBotArea.x * 0.5f || Mathf.Abs(at.z) > CtfLandBotArea.z * 0.5f) gaps++;
                    else farthest = Mathf.Max(farthest, Mathf.Max(Mathf.Abs(at.x) / (CtfLandBotArea.x * 0.5f), Mathf.Abs(at.z) / (CtfLandBotArea.z * 0.5f)));
                }
            }
            Debug.Log($"[{tag}] Containment: {casts} rays out from the drivable cells at 0.5, 3 and 9 m, gaps {gaps}; the farthest wall at {farthest * 100f:F0}% of the bots' area");
            if (gaps > 0 || casts == 0) Fail("the field leaves gaps");

            // the flag's drop and the reset read the ground from 4 m over a point: within the mode's limits everywhere, and the same floor the bots drive on
            int overhung = 0;
            foreach (int i in seen)
                if (Mathf.Abs(Ground(Centre(i)) - floor[i]) > 0.3f) overhung++;
            Debug.Log($"[{tag}] Heights: drivable ground {lowest:F2}..{highest:F2} m from the centre's height (a dropped flag is lost under -8, a car is put back under -8), " +
                      $"{overhung} cells where the drop reads another level than the bots' floor");
            if (lowest < -6f || highest > 12f) Fail("ground outside the heights the mode plays at");
            if (overhung > seen.Count / 40) Fail("the drop height disagrees with the floor in many places");

            // loose things: a body, a collider, a network id and a sound each, resting on the ground, none at a base or a start
            var loose = all.Where(t => t.name.StartsWith("BRK_")).ToList();
            int badLoose = 0;
            foreach (var t in loose)
            {
                bool whole = t.TryGetComponent(out Rigidbody body) && !body.isKinematic && t.GetComponents<Collider>().Length > 0 && t.GetComponent<NetworkObject>()
                             && t.GetComponent<Impact.ImpactSurfaceTag>();
                float y = Ground(t.position);
                bool placed = Mathf.Abs(y - t.position.y) < 0.3f && Vector3.Distance(t.position, red) > 9f && Vector3.Distance(t.position, blue) > 9f
                              && redSpawns.Concat(blueSpawns).All(s => Vector3.Distance(s.position, t.position) > 3f);
                if (whole && placed) continue;
                badLoose++;
                Debug.LogWarning($"[{tag}] loose {t.name}: whole {whole}, placed {placed} ({t.position.y - y:F2} m over the ground)");
            }
            Debug.Log($"[{tag}] Loose things: {loose.Count} ({string.Join(", ", loose.GroupBy(t => t.name.Split('_')[1]).Select(g => $"{g.Count()} {g.Key}"))}), {badLoose} wrong");
            if (loose.Count < looseAtLeast || badLoose > 0) Fail("the loose things are not as planned");

            bool inBuild = EditorBuildSettings.scenes.Any(b => b.path == scenePath && b.enabled);
            var listed = File.Exists(PlaygroundScenePath) ? CtfMapScenesInFile(File.ReadAllText(PlaygroundScenePath)) : null;
            Debug.Log($"[{tag}] Registered: in the build {inBuild}, CaptureTheFlagMode.mapScenes [{(listed == null ? "?" : string.Join(", ", listed))}], centre {origin}");
            if (!inBuild || listed == null || !listed.Contains(sceneName)) Fail("the scene is not registered");
            return ok;
        }
    }
}

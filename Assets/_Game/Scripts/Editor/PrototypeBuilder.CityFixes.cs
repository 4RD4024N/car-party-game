using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Repairs for the city model, found by measuring rather than by hand:
    /// Kerbs: every low vertical face of the road meshes (a kerb, a traffic island's edge, a step) with road at its
    /// foot gets an invisible ramp collider in front of it, so a car at speed rolls up onto it instead of striking its
    /// edge and being thrown into the air.
    /// Gaps: "light from above onto a plane below" - a ray straight down every half metre over the whole city; where a
    /// ray passes through everything and reaches the plane under the city there is a hole (like the slots beside the
    /// tunnel's mouth). Holes next to drivable ground (not water: the stream and the sea put cars back by themselves)
    /// are walled with invisible colliders. A light-and-plane rig can also be put in the scene to see the same thing.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const string KerbRootName = "CityKerbRamps";
        const string GapRootName = "CityGapFill";
        const string ProbeName = "CityGapProbe";
        const float GapCell = 0.5f;

        [MenuItem("Car Party/City: Fix Kerbs And Gaps", priority = 3)]
        public static void FixCityInPlayground()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            var city = GameObject.Find("City");
            if (!city)
            {
                Debug.LogError("[CarParty] The Playground scene has no City.");
                return;
            }
            FixCityGround(city);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Adds the kerb ramps and the gap walls to a built city (replacing earlier ones).</summary>
        static void FixCityGround(GameObject city)
        {
            foreach (var name in new[] { KerbRootName, GapRootName })
            {
                var old = city.transform.Find(name);
                if (old) Object.DestroyImmediate(old.gameObject);
            }
            Physics.SyncTransforms();
            // Loose props (lamp posts, benches...) are not ground: out of the way while measuring.
            var loose = city.GetComponentsInChildren<Collider>().Where(c => c.attachedRigidbody && !c.attachedRigidbody.isKinematic && c.enabled).ToList();
            foreach (var c in loose) c.enabled = false;
            Physics.SyncTransforms();
            try
            {
                int ramps = AddKerbRamps(city);
                int walls = FillGaps(city);
                Debug.Log($"[CarParty] City fixed: {ramps} kerb ramps, {walls} gap walls.");
            }
            finally
            {
                foreach (var c in loose) c.enabled = true;
            }
        }

        // ================= Kerbs =================

        static int AddKerbRamps(GameObject city)
        {
            var root = new GameObject(KerbRootName).transform;
            root.SetParent(city.transform, false);
            int count = 0, faces = 0, tooTall = 0, noRoad = 0;
            var perObject = new Dictionary<string, int>();
            var done = new HashSet<Vector3Int>();
            // Only the road surfaces' own faces (kerbs, islands, medians). Not SOLID_ things: a ramp up to a canal's
            // rail or a parked car's sill would throw cars over it.
            foreach (var filter in city.GetComponentsInChildren<MeshFilter>())
            {
                string name = filter.gameObject.name;
                if (!name.StartsWith("ROAD_")) continue;
                if (!filter.sharedMesh || !filter.GetComponent<MeshCollider>()) continue;
                var mesh = filter.sharedMesh;
                var vertices = mesh.vertices;
                var triangles = mesh.triangles;
                var t = filter.transform;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = t.TransformPoint(vertices[triangles[i]]);
                    Vector3 b = t.TransformPoint(vertices[triangles[i + 1]]);
                    Vector3 c = t.TransformPoint(vertices[triangles[i + 2]]);
                    if (!KerbFace(a, b, c, out Vector3 b0, out Vector3 b1, out float topY, out Vector3 outward)) continue;
                    faces++;
                    if (!RoadAtFoot(b0, b1, topY, outward, out outward, out float roadY))
                    {
                        noRoad++;
                        continue;
                    }
                    float height = topY - roadY;
                    if (height > 0.5f)
                    {
                        tooTall++;
                        continue;
                    }
                    // One ramp per stretch of kerb (both triangles of a face, and faces meshed twice, share it).
                    Vector3 mid = (b0 + b1) * 0.5f;
                    if (!done.Add(new Vector3Int(Mathf.RoundToInt(mid.x * 4f), Mathf.RoundToInt(roadY * 4f), Mathf.RoundToInt(mid.z * 4f)))) continue;
                    b0.y = b1.y = roadY;
                    AddRamp(root, b0, b1, height, outward);
                    count++;
                    perObject[name] = perObject.GetValueOrDefault(name) + 1;
                }
            }
            // Made inactive while measuring (so the road probes never land on a ramp just made); on now.
            foreach (var box in root.GetComponentsInChildren<BoxCollider>(true)) box.enabled = true;
            Debug.Log($"[CarParty] Kerb faces found: {faces}; with road at the foot and a low enough step: {count} ramps " +
                      $"({noRoad} with no road at the foot, {tooTall} too tall to be a kerb). By object: " +
                      string.Join(", ", perObject.OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value}")));
            return count;
        }

        /// <summary>
        /// A near-vertical triangle with a level foot (two corners at the bottom), no more than a metre and a half tall
        /// (kerbs are often modelled reaching down under the road): its foot, its top's height, which way it faces (flat).
        /// </summary>
        static bool KerbFace(Vector3 a, Vector3 b, Vector3 c, out Vector3 b0, out Vector3 b1, out float topY, out Vector3 outward)
        {
            b0 = b1 = outward = Vector3.zero;
            topY = 0f;
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-8f) return false;
            normal.Normalize();
            if (Mathf.Abs(normal.y) > 0.4f) return false; // a floor or a slope, not a face
            var corners = new[] { a, b, c }.OrderBy(v => v.y).ToArray();
            if (corners[1].y - corners[0].y > 0.03f) return false; // its foot isn't level
            topY = corners[2].y;
            float height = topY - corners[0].y;
            if (height < 0.06f || height > 1.5f) return false;
            b0 = corners[0];
            b1 = corners[1];
            if ((b1 - b0).sqrMagnitude < 0.0025f) return false;
            outward = new Vector3(normal.x, 0f, normal.z).normalized;
            return outward.sqrMagnitude > 0.5f;
        }

        /// <summary>
        /// Road in front of the face (on its own side first, then the other), lower than the face's top by a kerb's
        /// height: which side, and the road's height there.
        /// </summary>
        static bool RoadAtFoot(Vector3 b0, Vector3 b1, float topY, Vector3 outward, out Vector3 side, out float roadY)
        {
            Vector3 foot = (b0 + b1) * 0.5f;
            foreach (var direction in new[] { outward, -outward })
            {
                Vector3 probe = new Vector3(foot.x, topY + 0.3f, foot.z) + direction * 0.6f;
                if (!Physics.Raycast(probe, Vector3.down, out var hit, 2f, ~(1 << Networking.NetworkProp.PropLayer), QueryTriggerInteraction.Ignore))
                    continue;
                // Flat road, between the face's foot and a few centimetres under its top.
                if (hit.normal.y < 0.85f || hit.point.y < foot.y - 0.05f || hit.point.y > topY - 0.06f) continue;
                side = direction;
                roadY = hit.point.y;
                return true;
            }
            side = outward;
            roadY = foot.y;
            return false;
        }

        static void AddRamp(Transform root, Vector3 b0, Vector3 b1, float height, Vector3 outward)
        {
            float run = Mathf.Clamp(height * 4f, 0.4f, 1.2f);
            Vector3 along = (b1 - b0).normalized;
            Vector3 foot = (b0 + b1) * 0.5f;
            // The slope: from the road, run metres out, up to the kerb's top edge.
            Vector3 slope = (-outward * run + Vector3.up * height).normalized;
            Vector3 up = Vector3.Cross(slope, along);
            if (up.y < 0f) up = -up;
            Vector3 middle = foot + outward * (run * 0.5f) + Vector3.up * (height * 0.5f);
            const float thickness = 0.3f;
            var go = new GameObject("COL_kerb_ramp");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(middle - up * (thickness * 0.5f), Quaternion.LookRotation(slope, up));
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(Vector3.Distance(b0, b1) + 0.04f, thickness, Mathf.Sqrt(run * run + height * height));
            box.enabled = false;
            MakeStatic(go);
        }

        // ================= Gaps =================

        static int FillGaps(GameObject city)
        {
            var solids = city.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.attachedRigidbody).ToList();
            if (solids.Count == 0) return 0;
            var bounds = solids[0].bounds;
            foreach (var c in solids) bounds.Encapsulate(c.bounds);
            var water = city.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("WATER_")).Select(r => r.bounds).ToList();
            var tunnels = city.GetComponentsInChildren<Renderer>().Where(r => r.name.Contains("tunnel")).Select(r => r.bounds).ToList();

            int nx = Mathf.CeilToInt(bounds.size.x / GapCell), nz = Mathf.CeilToInt(bounds.size.z / GapCell);
            var hit = new bool[nx, nz];
            var drivable = new bool[nx, nz];
            var height = new float[nx, nz];
            float top = bounds.max.y + 5f, depth = bounds.size.y + 40f; // down to the "plane" under the city
            int mask = ~(1 << Networking.NetworkProp.PropLayer);
            for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                var origin = new Vector3(bounds.min.x + (x + 0.5f) * GapCell, top, bounds.min.z + (z + 0.5f) * GapCell);
                if (!Physics.Raycast(origin, Vector3.down, out var h, depth, mask, QueryTriggerInteraction.Ignore)) continue;
                hit[x, z] = true;
                height[x, z] = h.point.y;
                drivable[x, z] = h.normal.y > 0.6f;
            }

            // Holes beside drivable ground, not under water; each walled from below its lowest neighbour to above its highest.
            var root = new GameObject(GapRootName).transform;
            root.SetParent(city.transform, false);
            var holes = new List<Vector3>();
            var low = new float[nx, nz];
            var high = new float[nx, nz];
            var wall = new bool[nx, nz];
            for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                if (hit[x, z]) continue;
                float lo = float.MaxValue, hi = float.MinValue;
                for (int dx = -2; dx <= 2; dx++)
                for (int dz = -2; dz <= 2; dz++)
                {
                    int ax = x + dx, az = z + dz;
                    if (ax < 0 || az < 0 || ax >= nx || az >= nz || !drivable[ax, az]) continue;
                    lo = Mathf.Min(lo, height[ax, az]);
                    hi = Mathf.Max(hi, height[ax, az]);
                }
                if (hi == float.MinValue) continue;
                var point = new Vector3(bounds.min.x + (x + 0.5f) * GapCell, hi, bounds.min.z + (z + 0.5f) * GapCell);
                if (water.Any(w => point.x >= w.min.x && point.x <= w.max.x && point.z >= w.min.z && point.z <= w.max.z)) continue;
                wall[x, z] = true;
                low[x, z] = Mathf.Floor((lo - 3f) * 2f) / 2f;
                high[x, z] = Mathf.Ceil((hi + 2f) * 2f) / 2f;
                holes.Add(point);
            }

            // Runs along X of equal height make one box each.
            int boxes = 0;
            for (int z = 0; z < nz; z++)
            {
                int x = 0;
                while (x < nx)
                {
                    if (!wall[x, z]) { x++; continue; }
                    int start = x;
                    while (x < nx && wall[x, z] && low[x, z] == low[start, z] && high[x, z] == high[start, z]) x++;
                    float x0 = bounds.min.x + start * GapCell, x1 = bounds.min.x + x * GapCell;
                    var go = new GameObject("COL_gap_wall");
                    go.transform.SetParent(root, false);
                    float y0 = low[start, z], y1 = high[start, z];
                    go.transform.position = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, bounds.min.z + (z + 0.5f) * GapCell);
                    go.AddComponent<BoxCollider>().size = new Vector3(x1 - x0, y1 - y0, GapCell);
                    MakeStatic(go);
                    boxes++;
                }
            }

            int nearTunnel = holes.Count(h => tunnels.Any(b => { var e = b; e.Expand(20f); return e.Contains(h) || (h.x >= e.min.x && h.x <= e.max.x && h.z >= e.min.z && h.z <= e.max.z); }));
            Debug.Log($"[CarParty] Gap scan over {bounds.size.x:0}×{bounds.size.z:0} m: {holes.Count} hole cells beside drivable ground " +
                      $"({nearTunnel} by the tunnel), walled with {boxes} boxes. First: " +
                      string.Join(" ", ClusterCentres(holes).Take(20).Select(p => $"({p.x:0},{p.y:0.0},{p.z:0})")));
            return boxes;
        }

        /// <summary>Rough cluster centres of hole cells, for the log (cells within 3 m of a cluster join it).</summary>
        static IEnumerable<Vector3> ClusterCentres(List<Vector3> points)
        {
            var clusters = new List<(Vector3 sum, int count)>();
            foreach (var p in points)
            {
                int index = clusters.FindIndex(c => Vector3.Distance(c.sum / c.count, p) < 3f);
                if (index < 0) clusters.Add((p, 1));
                else clusters[index] = (clusters[index].sum + p, clusters[index].count + 1);
            }
            return clusters.OrderByDescending(c => c.count).Select(c => c.sum / c.count);
        }

        // ================= Light probe =================

        /// <summary>
        /// The same test by eye: a strong light straight down over the city and a white plane under it, both editor-only.
        /// Wherever the plane is lit, light got through the city - a hole. Run again to take it away.
        /// </summary>
        [MenuItem("Car Party/City: Light Gap Probe (toggle)", priority = 4)]
        public static void ToggleCityGapProbe()
        {
            var existing = GameObject.Find(ProbeName);
            if (existing)
            {
                Object.DestroyImmediate(existing);
                return;
            }
            var city = GameObject.Find("City");
            if (!city)
            {
                Debug.LogError("[CarParty] Open the Playground scene (with the City) first.");
                return;
            }
            var renderers = city.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);

            var probe = new GameObject(ProbeName) { tag = "EditorOnly" };
            var lightObject = new GameObject("TopLight");
            lightObject.transform.SetParent(probe.transform, false);
            lightObject.transform.SetPositionAndRotation(bounds.center + Vector3.up * (bounds.extents.y + 50f), Quaternion.Euler(90f, 0f, 0f));
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 4f;
            light.color = new Color(1f, 0.25f, 0.2f);
            light.shadows = LightShadows.Hard;

            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "CatchPlane";
            plane.transform.SetParent(probe.transform, false);
            plane.transform.position = new Vector3(bounds.center.x, bounds.min.y - 15f, bounds.center.z);
            plane.transform.localScale = new Vector3(bounds.size.x / 10f + 2f, 1f, bounds.size.z / 10f + 2f);
            Object.DestroyImmediate(plane.GetComponent<Collider>());
            Selection.activeGameObject = plane;
            Debug.Log("[CarParty] Gap probe placed: look at the plane under the city from below; red light on it = a hole.");
        }
    }
}

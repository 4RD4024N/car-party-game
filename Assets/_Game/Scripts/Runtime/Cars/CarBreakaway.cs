using System.Collections.Generic;
using System.Threading.Tasks;
using CarParty.Impact;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Parts that come loose in crashes; visual only, picked from CarDamage.HitTaken so every machine matches</summary>
    [DisallowMultipleComponent]
    public class CarBreakaway : MonoBehaviour
    {
        // piece size (largest side, m) and triangle limits; hit reach (m, plus per m/s)
        const float MinSize = 0.07f, MaxSize = 1.35f, Reach = 0.25f, ReachPerSpeed = 0.03f;
        const int MinTriangles = 4, MaxTriangles = 4000, MaxPiecesPerMesh = 80;
        const int Budget = 8;
        static readonly string[] SkipMeshes = { "interior", "under", "glass", "cabin" };
        static readonly string[] SkipMaterials = { "glass", "window", "windshield", "windscreen", "lens", "lamp", "light" };

        class Piece
        {
            public int[] triangles; // packed: submesh << 22 | triangle index in that submesh
            public Bounds bounds;
            public int[] vertices;
        }

        class Shells
        {
            public Piece[] pieces;
        }

        class Holder
        {
            public MeshFilter filter;
            public Mesh mesh;
            public Source source;
            public Shells Shells => source.shells.Result; // waits for them if the first hit comes sooner than they are done
            public int[][] stock => source.triangles;
            public readonly HashSet<int> removed = new();
            public readonly Dictionary<int, GameObject> loose = new();
            public readonly HashSet<int> gone = new();
        }

        // a mesh's triangles as the model has them, and its shells: worked out once, off the main thread (cars of a model share them)
        class Source
        {
            public int[][] triangles;
            public Task<Shells> shells;
        }

        static readonly Dictionary<(string, int, int), Source> Cache = new();
        static readonly Unity.Profiling.ProfilerMarker GatherMarker = new("Car breakaway: gather"), CutMarker = new("Car breakaway: cut");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => Cache.Clear();

        readonly List<Holder> holders = new();
        CarController car;
        CarDamage damage;
        Transform body;
        int lost, bodySeen = -1;

        void Awake()
        {
            car = GetComponent<CarController>();
            damage = GetComponent<CarDamage>();
        }

        void OnEnable()
        {
            if (!damage) damage = GetComponent<CarDamage>();
            if (!damage) return;
            damage.HitTaken += OnHit;
            damage.Repaired += Restore;
        }

        void OnDisable()
        {
            if (!damage) return;
            damage.HitTaken -= OnHit;
            damage.Repaired -= Restore;
        }

        Transform CurrentBody() => transform.Find("Body");

        // a new body's parts are looked over as soon as it stands there, not in the frame of its first crash
        void LateUpdate()
        {
            if (!car || bodySeen == car.BodyVersion || !CarDamage.PartsComeOff) return;
            bodySeen = car.BodyVersion;
            TakeBody();
        }

        bool TakeBody()
        {
            var now = CurrentBody();
            if (!now) return false;
            if (now != body)
            {
                body = now;
                holders.Clear();
                lost = 0;
            }
            if (holders.Count == 0) Gather();
            return true;
        }

        void OnHit(in ImpactEvent e)
        {
            if (!CarDamage.PartsComeOff || e.equivalent < ImpactEvent.SmashFrom || lost >= Budget) return;
            if (!TakeBody()) return;
            bool wreck = e.equivalent >= ImpactEvent.WreckFrom;
            float reach = Reach + ReachPerSpeed * e.equivalent;

            // nearest pieces by box, in mesh space scaled to metres
            var near = new List<(float distance, Holder holder, int index)>();
            foreach (var h in holders)
            {
                if (!h.filter) continue;
                Vector3 local = h.filter.transform.InverseTransformPoint(e.point);
                float scale = Mathf.Max(1e-4f, h.filter.transform.lossyScale.x);
                var pieces = h.Shells.pieces;
                for (int i = 0; i < pieces.Length; i++)
                {
                    if (h.gone.Contains(i)) continue;
                    float d = Mathf.Sqrt(pieces[i].bounds.SqrDistance(local)) * scale;
                    if (d <= reach) near.Add((d, h, i));
                }
            }
            if (near.Count == 0) return;
            near.Sort((a, b) => a.distance.CompareTo(b.distance));
            int take = wreck ? 2 : 1;
            for (int k = 0; k < near.Count && take > 0 && lost < Budget; k++, take--)
            {
                var (_, h, i) = near[k];
                if (wreck || h.loose.ContainsKey(i)) TearOff(h, i, e);
                else Loosen(h, i, e);
            }
        }

        void Gather()
        {
            using var _ = GatherMarker.Auto();
            var lampRig = body.Find("LampRig");
            var wheels = new List<Transform>();
            foreach (var w in car ? car.Wheels : default)
                if (w.visual) wheels.Add(w.visual);
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                if (lampRig && filter.transform.IsChildOf(lampRig)) continue;
                if (wheels.Exists(w => filter.transform.IsChildOf(w))) continue;
                if (HasParentNamed(filter.transform, "Hat")) continue;
                // a split model's panels come off whole (CarDamage)
                if (HasParentNamed(filter.transform, CarDamage.PanelPrefix)) continue;
                string n = filter.name.ToLowerInvariant();
                if (System.Array.Exists(SkipMeshes, n.Contains)) continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!renderer) continue;
                holders.Add(new Holder { filter = filter, mesh = mesh, source = SourceOf(mesh, renderer, filter.transform.lossyScale.x) });
            }
        }

        static bool HasParentNamed(Transform t, string prefix)
        {
            for (; t; t = t.parent)
                if (t.name.StartsWith(prefix)) return true;
            return false;
        }

        static Source SourceOf(Mesh mesh, Renderer renderer, float scale)
        {
            var key = (mesh.name.Replace("(Clone)", "").Replace("(dented)", "").Trim(), mesh.vertexCount, (int)mesh.GetIndexCount(0));
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var triangles = new int[mesh.subMeshCount][];
            for (int s = 0; s < triangles.Length; s++) triangles[s] = mesh.GetTriangles(s);
            var vertices = CarDamage.StockPoints(mesh);
            var names = System.Array.ConvertAll(renderer.sharedMaterials, m => m ? m.name.ToLowerInvariant() : "");
            return Cache[key] = new Source { triangles = triangles, shells = Task.Run(() => ShellsOf(vertices, triangles, names, scale)) };
        }

        // any thread
        static Shells ShellsOf(Vector3[] vertices, int[][] triangles, string[] materials, float scale)
        {
            // weld by position (1 mm): exports split vertices at seams and hard edges
            var weld = new int[vertices.Length];
            var at = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < vertices.Length; i++)
            {
                var q = Vector3Int.RoundToInt(vertices[i] * (1000f * scale));
                if (!at.TryGetValue(q, out int id)) at[q] = id = at.Count;
                weld[i] = id;
            }
            var parent = new int[at.Count];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int x)
            {
                while (parent[x] != x) x = parent[x] = parent[parent[x]];
                return x;
            }

            for (int s = 0; s < triangles.Length; s++)
            {
                var t = triangles[s];
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    int a = Find(weld[t[k]]), b = Find(weld[t[k + 1]]), c = Find(weld[t[k + 2]]);
                    parent[b] = a;
                    parent[Find(c)] = a;
                }
            }

            // a shell touching glass or a lamp is left alone
            var shells = new Dictionary<int, List<int>>();
            var spoiled = new HashSet<int>();
            for (int s = 0; s < triangles.Length; s++)
            {
                string material = s < materials.Length ? materials[s] : "";
                bool skip = System.Array.Exists(SkipMaterials, material.Contains);
                var t = triangles[s];
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    int root = Find(weld[t[k]]);
                    if (skip) spoiled.Add(root);
                    if (!shells.TryGetValue(root, out var list)) shells[root] = list = new List<int>();
                    list.Add(s << 22 | k / 3);
                }
            }

            var pieces = new List<Piece>();
            foreach (var (root, list) in shells)
            {
                if (spoiled.Contains(root) || list.Count < MinTriangles || list.Count > MaxTriangles) continue;
                var used = new HashSet<int>();
                foreach (int packed in list)
                {
                    var t = triangles[packed >> 22];
                    int k = (packed & 0x3FFFFF) * 3;
                    used.Add(t[k]);
                    used.Add(t[k + 1]);
                    used.Add(t[k + 2]);
                }
                var b = new Bounds(vertices[First(used)], Vector3.zero);
                foreach (int v in used) b.Encapsulate(vertices[v]);
                float size = Mathf.Max(b.size.x, b.size.y, b.size.z) * scale;
                if (size < MinSize || size > MaxSize) continue;
                pieces.Add(new Piece { triangles = list.ToArray(), bounds = b, vertices = new List<int>(used).ToArray() });
            }
            // biggest first when a busy model has more than enough
            pieces.Sort((x, y) => y.triangles.Length.CompareTo(x.triangles.Length));
            if (pieces.Count > MaxPiecesPerMesh) pieces.RemoveRange(MaxPiecesPerMesh, pieces.Count - MaxPiecesPerMesh);
            return new Shells { pieces = pieces.ToArray() };
        }

        static int First(HashSet<int> set)
        {
            foreach (int v in set) return v;
            return 0;
        }

        void Loosen(Holder h, int index, in ImpactEvent e)
        {
            var piece = h.Shells.pieces[index];
            var copy = Extract(h, index);
            if (!copy) return;
            var verts = Points;
            // hangs from the end far from the hit, which still holds
            Vector3 hit = h.filter.transform.InverseTransformPoint(e.point);
            Vector3 pivot = verts[piece.vertices[0]];
            float best = -1f;
            foreach (int v in piece.vertices)
            {
                float d = (verts[v] - hit).sqrMagnitude;
                if (d > best)
                {
                    best = d;
                    pivot = verts[v];
                }
            }
            var hinge = new GameObject("LoosePart");
            hinge.transform.SetParent(h.filter.transform, false);
            hinge.transform.localPosition = pivot;
            copy.transform.SetParent(hinge.transform, false);
            copy.transform.localPosition = -pivot;
            hinge.AddComponent<LoosePart>().Setup(pivot, piece.bounds.center, h.filter.transform);
            h.loose[index] = hinge;
            lost++;
        }

        void TearOff(Holder h, int index, in ImpactEvent e)
        {
            GameObject piece;
            if (h.loose.TryGetValue(index, out var hinge) && hinge)
            {
                h.loose.Remove(index);
                piece = hinge.transform.childCount > 0 ? hinge.transform.GetChild(0).gameObject : null;
                if (piece) piece.transform.SetParent(null, true);
                Destroy(hinge);
            }
            else
            {
                piece = Extract(h, index);
                if (piece) piece.transform.SetParent(null, true);
                lost++;
            }
            h.gone.Add(index);
            if (!piece) return;
            if (damage.Quiet)
            {
                Destroy(piece);
                return;
            }
            if (TryGetComponent(out CarDirt dirt)) dirt.LeaveOn(piece);
            Vector3 centre = piece.GetComponent<Renderer>().bounds.center;
            Vector3 away = centre - transform.position;
            away = Vector3.ProjectOnPlane(away, transform.up).normalized;
            Vector3 velocity = (car ? car.Velocity * 0.9f : Vector3.zero) + away * (1.5f + 0.12f * e.equivalent) + Vector3.up * 2.2f;
            piece.AddComponent<FallenPart>().Launch(velocity, GetComponentsInChildren<Collider>());
        }

        // a body's points and triangles are over a megabyte: read into the same lists for every piece, not into new arrays in the
        // middle of a crash. Points stay as read until the next piece
        static readonly List<Vector3> Points = new(), Normals = new(), PiecePoints = new(), PieceNormals = new();
        static readonly List<Vector2> Uvs = new(), PieceUvs = new();
        static readonly List<int> Kept = new();
        static readonly Dictionary<int, int> PieceIndex = new();

        GameObject Extract(Holder h, int index)
        {
            if (!h.filter) return null;
            var dented = damage.OwnMesh(h.filter);
            if (dented) h.mesh = dented;
            if (h.filter.sharedMesh != h.mesh) return null;
            // what CarDamage did not copy for this car is shared (the police light bar is Unity's own cube): cut a copy of it,
            // or the hole shows on everything else in the game drawn with that mesh
            if (!damage.Owns(h.mesh) && !(h.filter.TryGetComponent(out OwnedMesh mine) && mine.mesh == h.mesh))
            {
                h.mesh = Instantiate(h.mesh);
                h.filter.sharedMesh = h.mesh;
                h.filter.gameObject.AddComponent<OwnedMesh>().mesh = h.mesh;
            }
            using var _ = CutMarker.Auto();
            var piece = h.Shells.pieces[index];
            var mesh = h.mesh;
            List<Vector3> verts = Points, normals = Normals, pv = PiecePoints, pn = PieceNormals;
            List<Vector2> uv = Uvs, pu = PieceUvs;
            mesh.GetVertices(verts);
            mesh.GetNormals(normals);
            mesh.GetUVs(0, uv);
            var map = PieceIndex;
            map.Clear();
            pv.Clear();
            pn.Clear();
            pu.Clear();
            var bySub = new SortedDictionary<int, List<int>>();
            foreach (int packed in piece.triangles)
            {
                int s = packed >> 22, k = (packed & 0x3FFFFF) * 3;
                var t = h.stock[s];
                if (!bySub.TryGetValue(s, out var list)) bySub[s] = list = new List<int>();
                for (int j = 0; j < 3; j++)
                {
                    int v = t[k + j];
                    if (!map.TryGetValue(v, out int n))
                    {
                        map[v] = n = pv.Count;
                        pv.Add(verts[v]);
                        pn.Add(normals.Count > v ? normals[v] : Vector3.up);
                        pu.Add(uv.Count > v ? uv[v] : Vector2.zero);
                    }
                    list.Add(n);
                }
                h.removed.Add(packed);
            }
            var own = new Mesh { name = mesh.name + " (piece)" };
            own.SetVertices(pv);
            own.SetNormals(pn);
            own.SetUVs(0, pu);
            own.subMeshCount = bySub.Count;
            var renderer = h.filter.GetComponent<MeshRenderer>();
            var source = renderer.sharedMaterials;
            var materials = new Material[bySub.Count];
            int sub = 0;
            foreach (var (s, list) in bySub)
            {
                own.SetTriangles(list, sub, false);
                materials[sub] = s < source.Length ? source[s] : source[^1];
                sub++;
            }
            own.RecalculateBounds();

            foreach (int s in bySub.Keys)
            {
                var keep = Kept;
                keep.Clear();
                var t = h.stock[s];
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    if (h.removed.Contains(s << 22 | k / 3)) continue;
                    keep.Add(t[k]);
                    keep.Add(t[k + 1]);
                    keep.Add(t[k + 2]);
                }
                mesh.SetTriangles(keep, s, false);
            }

            var go = new GameObject("CarPiece", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(h.filter.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = own;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterials = materials;
            r.shadowCastingMode = renderer.shadowCastingMode;
            go.AddComponent<OwnedMesh>().mesh = own;
            return go;
        }

        void Restore()
        {
            foreach (var h in holders)
            {
                foreach (var hinge in h.loose.Values)
                    if (hinge) Destroy(hinge);
                h.loose.Clear();
                h.gone.Clear();
                if (h.removed.Count > 0 && h.filter && h.filter.sharedMesh == h.mesh)
                    for (int s = 0; s < h.mesh.subMeshCount; s++) h.mesh.SetTriangles(h.stock[s], s, false);
                h.removed.Clear();
            }
            lost = 0;
        }
    }

    /// <summary>Destroys a runtime mesh with the object that shows it.</summary>
    public class OwnedMesh : MonoBehaviour
    {
        public Mesh mesh;

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
        }
    }

    /// <summary>A body piece hanging from one end: sags and swings as a damped spring, like the hats.</summary>
    public class LoosePart : MonoBehaviour
    {
        const float Frequency = 2.2f, Damping = 0.12f, Sag = 16f, MaxAngle = 55f, PerAccel = 2.2f, Step = 1f / 120f;

        Vector3 axisA, axisB;
        Vector2 angle, velocity;
        float stiffness, damper, pending;
        Vector3 lastPosition, lastVelocity, smoothAccel;
        bool primed;
        Transform space;

        public void Setup(Vector3 pivot, Vector3 centre, Transform meshSpace)
        {
            space = meshSpace;
            float w = 2f * Mathf.PI * Frequency;
            stiffness = w * w;
            damper = 2f * Damping * w;
            // swings about the axis across its length (droop) and the one along the drop
            Vector3 along = centre - pivot;
            Vector3 up = space.InverseTransformDirection(space.root.up);
            axisA = Vector3.Cross(up, along).normalized;
            if (axisA.sqrMagnitude < 0.5f) axisA = Vector3.right;
            axisB = up.normalized;
            velocity = new Vector2(Sag * 6f, 0f);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt < 1e-4f) return;
            Vector3 position = transform.position;
            Vector3 v = (position - lastPosition) / dt;
            bool finite = float.IsFinite(v.x + v.y + v.z) && float.IsFinite(angle.x + angle.y) && float.IsFinite(smoothAccel.x + smoothAccel.y + smoothAccel.z);
            if (!finite) angle = velocity = Vector2.zero;
            if (!primed || !finite || (position - lastPosition).sqrMagnitude > 25f)
            {
                primed = true;
                lastPosition = position;
                lastVelocity = smoothAccel = Vector3.zero;
                return;
            }
            Vector3 accel = Vector3.ClampMagnitude((v - lastVelocity) / dt, 60f);
            smoothAccel = Vector3.Lerp(smoothAccel, accel, 1f - Mathf.Exp(-dt / 0.035f));
            lastPosition = position;
            lastVelocity = v;
            // its inertia in hinge space becomes a push on each swing
            Vector3 push = transform.parent ? transform.parent.InverseTransformDirection(-smoothAccel) : -smoothAccel;
            Vector3 sideA = Vector3.Cross(axisA, Vector3.down), sideB = Vector3.Cross(axisB, Vector3.forward);
            Vector2 drive = new Vector2(Vector3.Dot(push, sideA), Vector3.Dot(push, sideB)) * PerAccel;

            pending = Mathf.Min(pending + dt, 0.1f);
            while (pending >= Step)
            {
                pending -= Step;
                Vector2 target = new Vector2(Sag, 0f) * stiffness + drive * stiffness * 0.1f;
                velocity += (target - stiffness * angle - damper * velocity) * Step;
                angle += velocity * Step;
            }
            angle = Vector2.ClampMagnitude(angle, MaxAngle);
            transform.localRotation = Quaternion.AngleAxis(angle.x, axisA) * Quaternion.AngleAxis(angle.y, axisB);
        }
    }

    /// <summary>A piece torn off a car: tumbles on each machine by itself, lies on the road a while, then sinks away.</summary>
    public class FallenPart : MonoBehaviour
    {
        const float Life = 22f, Sink = 1.5f, Density = 120f; // kg per m³ of its box: light panels
        const int MaxAround = 40;
        static readonly Queue<FallenPart> Around = new();

        static readonly List<Material> Worn = new();
        float born;
        Renderer shown;

        public void Launch(Vector3 velocity, Collider[] ignore)
        {
            while (Around.Count >= MaxAround)
            {
                var oldest = Around.Dequeue();
                if (oldest) Destroy(oldest.gameObject);
            }
            Around.Enqueue(this);
            shown = GetComponent<Renderer>();
            var filter = GetComponent<MeshFilter>();
            Bounds b = filter.sharedMesh.bounds;
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = Vector3.Max(b.size, Vector3.one * 0.03f);
            if (ignore != null)
                foreach (var c in ignore)
                    if (c) Physics.IgnoreCollision(box, c);
            var rb = gameObject.AddComponent<Rigidbody>();
            Vector3 world = Vector3.Scale(box.size, transform.lossyScale);
            rb.mass = Mathf.Clamp(world.x * world.y * world.z * Density, 1.5f, 30f);
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.linearVelocity = velocity;
            rb.angularVelocity = Random.onUnitSphere * Random.Range(3f, 9f);
            born = Time.time;
        }

        void Update()
        {
            float age = Time.time - born;
            // paint belongs to the car: if it is gone (player left), the piece goes too
            if (shown)
            {
                shown.GetSharedMaterials(Worn);
                foreach (var m in Worn) if (!m) age = Life;
            }
            if (age > Life - Sink)
            {
                if (TryGetComponent(out Rigidbody rb) && !rb.isKinematic)
                {
                    rb.isKinematic = true;
                    foreach (var c in GetComponents<Collider>()) c.enabled = false;
                }
                transform.position += Vector3.down * (0.4f * Time.deltaTime);
            }
            if (age >= Life) Destroy(gameObject);
        }
    }
}

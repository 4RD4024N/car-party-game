using System.Collections.Generic;
using CarParty.Impact;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Parts that come loose in crashes: a hard hit (Smash) near a bumper, a mirror, a spoiler, a door handle or any other
    /// separate piece of the body leaves it hanging - swinging on the end that is still attached as the car moves - and
    /// the next hard hit there, or a wreck-hard one at once, tears it off to tumble away and lie on the road for a while.
    /// <para>
    /// The pieces are found on the model itself, whatever model it is: the body's meshes split into their connected
    /// shells (vertices welded by position), keeping those of a bumper's to a handle's size, not glass or lamps. A piece
    /// comes off by taking its triangles out of the body's mesh (the dented copy CarDamage keeps, so dents go on working)
    /// and giving them to a mesh of its own. Put back when the car is repaired or its body changes.
    /// </para>
    /// Only the look, from the hits every machine hears (CarDamage.HitTaken): every machine picks the same pieces (the
    /// nearest to the hit, in the car's own space); the fallen ones tumble on each machine by itself.
    /// </summary>
    [DisallowMultipleComponent]
    public class CarBreakaway : MonoBehaviour
    {
        // A piece's size (its largest side, m) and triangles to come off; how near a hit it must be (m, plus per m/s).
        const float MinSize = 0.07f, MaxSize = 1.35f, Reach = 0.25f, ReachPerSpeed = 0.03f;
        const int MinTriangles = 4, MaxTriangles = 4000, MaxPiecesPerMesh = 80;
        // How many pieces one car may lose (loose or off) before it is repaired.
        const int Budget = 8;
        static readonly string[] SkipMeshes = { "interior", "under", "glass", "cabin" };
        static readonly string[] SkipMaterials = { "glass", "window", "windshield", "windscreen", "lens", "lamp", "light" };

        class Piece
        {
            public int[] triangles; // packed: submesh << 22 | triangle index in that submesh
            public Bounds bounds;   // in the mesh's space
            public int[] vertices;  // the vertices it uses
        }

        class Shells
        {
            public Piece[] pieces;
        }

        class Holder
        {
            public MeshFilter filter;
            public Mesh mesh;
            public Shells shells;
            public int[][] stock; // the mesh's triangles per submesh as they came
            public readonly HashSet<int> removed = new();
            public readonly Dictionary<int, GameObject> loose = new(); // piece index → its hanging copy
            public readonly HashSet<int> gone = new();
        }

        // Each mesh's shells, worked out once (every car of that model shares them).
        static readonly Dictionary<(string, int, int), Shells> Cache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => Cache.Clear();

        readonly List<Holder> holders = new();
        CarController car;
        CarDamage damage;
        Transform body;
        int lost;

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

        void OnHit(in ImpactEvent e)
        {
            if (e.equivalent < ImpactEvent.SmashFrom || lost >= Budget) return;
            var now = CurrentBody();
            if (!now) return;
            if (now != body)
            {
                body = now;
                holders.Clear();
                lost = 0;
            }
            if (holders.Count == 0) Gather();
            bool wreck = e.equivalent >= ImpactEvent.WreckFrom;
            float reach = Reach + ReachPerSpeed * e.equivalent;

            // The nearest pieces to the hit (by their boxes, in each mesh's own space scaled to metres).
            var near = new List<(float distance, Holder holder, int index)>();
            foreach (var h in holders)
            {
                if (!h.filter) continue;
                Vector3 local = h.filter.transform.InverseTransformPoint(e.point);
                float scale = Mathf.Max(1e-4f, h.filter.transform.lossyScale.x);
                for (int i = 0; i < h.shells.pieces.Length; i++)
                {
                    if (h.gone.Contains(i)) continue;
                    float d = Mathf.Sqrt(h.shells.pieces[i].bounds.SqrDistance(local)) * scale;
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

        // The body's meshes and their pieces.
        void Gather()
        {
            var lampRig = body.Find("LampRig");
            var wheels = new List<Transform>();
            foreach (var w in car ? car.Wheels : new List<CarController.Wheel>())
                if (w.visual) wheels.Add(w.visual);
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                if (lampRig && filter.transform.IsChildOf(lampRig)) continue;
                if (wheels.Exists(w => filter.transform.IsChildOf(w))) continue;
                if (HasParentNamed(filter.transform, "Hat")) continue;
                string n = filter.name.ToLowerInvariant();
                if (System.Array.Exists(SkipMeshes, n.Contains)) continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!renderer) continue;
                var shells = ShellsOf(mesh, renderer.sharedMaterials, filter.transform.lossyScale.x);
                if (shells.pieces.Length == 0) continue;
                var holder = new Holder { filter = filter, mesh = mesh, shells = shells, stock = new int[mesh.subMeshCount][] };
                for (int s = 0; s < mesh.subMeshCount; s++) holder.stock[s] = mesh.GetTriangles(s);
                holders.Add(holder);
            }
        }

        static bool HasParentNamed(Transform t, string prefix)
        {
            for (; t; t = t.parent)
                if (t.name.StartsWith(prefix)) return true;
            return false;
        }

        static Shells ShellsOf(Mesh mesh, Material[] materials, float scale)
        {
            var key = (mesh.name.Replace("(Clone)", "").Trim(), mesh.vertexCount, (int)mesh.GetIndexCount(0));
            if (Cache.TryGetValue(key, out var cached)) return cached;

            var vertices = mesh.vertices;
            // Welded by position (1 mm): an export splits vertices along seams and hard edges.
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

            var triangles = new int[mesh.subMeshCount][];
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                triangles[s] = mesh.GetTriangles(s);
                var t = triangles[s];
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    int a = Find(weld[t[k]]), b = Find(weld[t[k + 1]]), c = Find(weld[t[k + 2]]);
                    parent[b] = a;
                    parent[Find(c)] = a;
                }
            }

            // Each shell's triangles; a shell touching glass or a lamp is left alone.
            var shells = new Dictionary<int, List<int>>();
            var spoiled = new HashSet<int>();
            for (int s = 0; s < triangles.Length; s++)
            {
                string material = s < materials.Length && materials[s] ? materials[s].name.ToLowerInvariant() : "";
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
            // The biggest first, when a busy model has more than enough.
            pieces.Sort((x, y) => y.triangles.Length.CompareTo(x.triangles.Length));
            if (pieces.Count > MaxPiecesPerMesh) pieces.RemoveRange(MaxPiecesPerMesh, pieces.Count - MaxPiecesPerMesh);
            var result = new Shells { pieces = pieces.ToArray() };
            Cache[key] = result;
            return result;
        }

        static int First(HashSet<int> set)
        {
            foreach (int v in set) return v;
            return 0;
        }

        // ---------------- Loose: hanging on ----------------

        void Loosen(Holder h, int index, in ImpactEvent e)
        {
            var piece = h.shells.pieces[index];
            var copy = Extract(h, index, out Vector3[] verts);
            if (!copy) return;
            // It hangs from its far end from the hit (that end still holds), dropping a little.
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
                piece = Extract(h, index, out _);
                if (piece) piece.transform.SetParent(null, true);
                lost++;
            }
            h.gone.Add(index);
            if (!piece) return;
            Vector3 centre = piece.GetComponent<Renderer>().bounds.center;
            Vector3 away = centre - transform.position;
            away = Vector3.ProjectOnPlane(away, transform.up).normalized;
            Vector3 velocity = (car ? car.Velocity * 0.9f : Vector3.zero) + away * (1.5f + 0.12f * e.equivalent) + Vector3.up * 2.2f;
            piece.AddComponent<FallenPart>().Launch(velocity, GetComponentsInChildren<Collider>());
        }

        /// <summary>The piece's triangles out of the body's mesh, into a new object at the same place (under the mesh's transform).</summary>
        GameObject Extract(Holder h, int index, out Vector3[] verts)
        {
            verts = null;
            if (!h.filter || h.filter.sharedMesh != h.mesh) return null;
            var piece = h.shells.pieces[index];
            var mesh = h.mesh;
            verts = mesh.vertices;
            var normals = mesh.normals;
            var uv = mesh.uv;

            // Its own mesh: its vertices as they are now (dented), its triangles per submesh.
            var map = new Dictionary<int, int>();
            var pv = new List<Vector3>();
            var pn = new List<Vector3>();
            var pu = new List<Vector2>();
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
                        pn.Add(normals.Length > v ? normals[v] : Vector3.up);
                        pu.Add(uv.Length > v ? uv[v] : Vector2.zero);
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

            // Out of the body.
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var keep = new List<int>(h.stock[s].Length);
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

        /// <summary>Every piece back on the body (a repair, a new round).</summary>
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

    /// <summary>
    /// A body piece hanging from one end (CarBreakaway): it sags under its weight and swings about its hinge as the car
    /// speeds up, brakes, turns and bumps, a damped spring like the hats'.
    /// </summary>
    public class LoosePart : MonoBehaviour
    {
        const float Frequency = 2.2f, Damping = 0.12f, Sag = 16f, MaxAngle = 55f, PerAccel = 2.2f, Step = 1f / 120f;

        Vector3 axisA, axisB; // the two ways it swings, in the hinge's space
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
            // Swings about the axis across its length (drooping) and the one along the drop (out and in).
            Vector3 along = centre - pivot;
            Vector3 up = space.InverseTransformDirection(space.root.up);
            axisA = Vector3.Cross(up, along).normalized;
            if (axisA.sqrMagnitude < 0.5f) axisA = Vector3.right;
            axisB = up.normalized;
            // The first droop: a kick downwards.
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
            // Its inertia, in the hinge's space, turned into a push on each swing.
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

    /// <summary>A piece torn off a car: tumbles on its own (each machine its own), lies on the road a while, then sinks away.</summary>
    public class FallenPart : MonoBehaviour
    {
        const float Life = 22f, Sink = 1.5f, Density = 120f; // kg per m³ of its box: light panels
        const int MaxAround = 40;
        static readonly Queue<FallenPart> Around = new();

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
            // Its paint belongs to the car: gone with it (the player left), the piece goes too.
            if (shown && System.Array.Exists(shown.sharedMaterials, m => !m)) age = Life;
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

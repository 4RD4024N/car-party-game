using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The derby's "Kaykay Parkı" (docs/MapPlan.md 3.12.4): a seaside concrete skate park on a sunny afternoon. A big bowl
    /// in the middle (3 m deep, the repair kit drops on its floor), a kidney bowl in two opposite corners, a spine ramp
    /// between each kidney and the big bowl, rails and palm planters on the open deck. Every hit comes downhill.
    /// Edge: a 3.5 m wall all round, colliders only over it up to a lid. The ground is one mesh collider, the models' own
    /// rings and grids (<see cref="DerbySkateLayout"/>, written by ArtSource/Maps/_build/DerbySkate.py); a car below the
    /// bowl floors is caught by the mode's fall check (centre - 10).
    /// </summary>
    public partial class DerbyMode
    {
        const int DerbySkateIndex = 3;
        const float SkateCage = 18f;
        bool IsDerbySkate => Arena == DerbySkateIndex;
        MeshCollider skateGround;

        static readonly Color SkateConcrete = new(0.784f, 0.78f, 0.753f);  // #C8C7C0
        static readonly Color SkatePromenade = new(0.722f, 0.71f, 0.678f); // #B8B5AD
        static readonly Color SkateSand = new(0.902f, 0.827f, 0.659f);     // #E6D3A8
        static readonly Color SkateSea = new(0.475f, 0.765f, 0.91f);       // #79C3E8

        /// <summary>The kit's floor under this arena's middle, from the centre: on the big bowl's floor here.</summary>
        float DerbySkateKitFloor => IsDerbySkate ? -DerbySkateLayout.BigBowlDepth : 0f;

        void BuildDerbySkate()
        {
            root = ArenaKit.Root("DerbySkatePark");
            var rig = root.gameObject.AddComponent<DerbySkateRig>();

            SkateGround(rig);
            foreach (var (key, at, size, yaw) in DerbySkateLayout.Terrain)
            {
                var part = ArenaKit.Box(root, key, center + at, size, SkateConcrete, Quaternion.Euler(0f, yaw, 0f), collider: false, art: key);
                if (!ArenaKit.HasModel(key)) part.SetActive(false);
            }
            SkateWalls();
            SkateFurniture(rig);
            SkateShore(rig);
            Air(new Vector3(44f, -55f, 0f), new Color(1f, 0.93f, 0.8f), 1.65f, new Color(0.78f, 0.87f, 0.93f), 0.0013f,
                new Color(0.42f, 0.7f, 0.96f), new Color(0.6f, 0.76f, 0.96f), new Color(0.92f, 0.86f, 0.74f), new Color(0.62f, 0.58f, 0.5f), 1.1f);
        }

        void SkateGround(DerbySkateRig rig)
        {
            var source = DerbySkateLayout.GroundVertices;
            var vertices = new Vector3[source.Length / 3];
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] = new Vector3(source[i * 3], source[i * 3 + 1], source[i * 3 + 2]);
            var mesh = new Mesh { name = "DerbySkateGround", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(DerbySkateLayout.GroundTriangles, 0);
            mesh.RecalculateBounds();
            rig.Own(mesh);
            var go = new GameObject("DerbySkateGround");
            go.transform.SetParent(root, false);
            go.transform.position = center;
            skateGround = go.AddComponent<MeshCollider>();
            skateGround.sharedMesh = mesh;
        }

        void SkateWalls()
        {
            float x = DerbySkateLayout.HalfX, z = DerbySkateLayout.HalfZ, c = DerbySkateLayout.Chamfer;
            var corners = new[]
            {
                new Vector2(x - c, z), new Vector2(x, z - c), new Vector2(x, c - z), new Vector2(x - c, -z),
                new Vector2(c - x, -z), new Vector2(-x, c - z), new Vector2(-x, z - c), new Vector2(c - x, z),
            };
            Vector3 size = DerbySkateLayout.WallSize;
            float outward = size.x * 0.5f;
            for (int i = 0; i < corners.Length; i++)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % corners.Length];
                Vector2 line = b - a;
                float length = line.magnitude;
                Vector2 dir = line / length;
                Vector2 normal = new(dir.y, -dir.x);
                if (Vector2.Dot(normal, a + b) < 0f) normal = -normal;
                var turn = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y));
                int pieces = Mathf.Max(1, Mathf.RoundToInt(length / size.z));
                float each = length / pieces;
                for (int k = 0; k < pieces; k++)
                {
                    Vector2 mid = a + dir * ((k + 0.5f) * each) + normal * outward;
                    // Laid end to end at exactly their length: the model has no end caps, nothing overlaps.
                    ArenaKit.Box(root, "DerbySkateWall", center + new Vector3(mid.x, size.y * 0.5f - 0.01f, mid.y), new Vector3(size.x, size.y, each), SkateConcrete, turn, art: "DerbySkateWall");
                    Invisible("DerbySkateWallAbove", center + new Vector3(mid.x, size.y + (SkateCage - size.y) * 0.5f, mid.y),
                        new Vector3(size.x, SkateCage - size.y, each + 0.4f), turn);
                }
                // A post over each corner, turned between the two walls (no face in their planes).
                Vector2 before = (corners[i] - corners[(i + corners.Length - 1) % corners.Length]).normalized;
                Vector2 beforeOut = new(before.y, -before.x);
                if (Vector2.Dot(beforeOut, corners[i]) < 0f) beforeOut = -beforeOut;
                Vector2 bisect = (beforeOut + normal).normalized;
                Vector2 at = corners[i] + bisect * 0.95f;
                ArenaKit.Box(root, "DerbySkatePost", center + new Vector3(at.x, 1.8f, at.y), new Vector3(1.4f, 3.8f, 1.4f), SkateConcrete,
                    Quaternion.LookRotation(new Vector3(bisect.x, 0f, bisect.y)), collider: false);
            }
            Invisible("DerbySkateLid", center + Vector3.up * (SkateCage + 1f), new Vector3(x * 2f + 8f, 2f, z * 2f + 8f), Quaternion.identity);
        }

        void SkateFurniture(DerbySkateRig rig)
        {
            Vector3 rail = DerbySkateLayout.RailSize, planter = DerbySkateLayout.PlanterSize;
            foreach (var r in DerbySkateLayout.Rails)
                ArenaKit.Box(root, "DerbySkateRail", center + new Vector3(r.x, rail.y * 0.5f - 0.01f, r.y), rail, SkateConcrete,
                    Quaternion.Euler(0f, r.z, 0f), art: "DerbySkateRail");
            int n = 0;
            foreach (var p in DerbySkateLayout.Planters)
            {
                ArenaKit.Box(root, "DerbySkatePlanter", center + new Vector3(p.x, planter.y * 0.5f - 0.01f, p.y), planter, SkateConcrete, art: "DerbySkatePlanter");
                SkatePalm(rig, center + new Vector3(p.x, 0.84f, p.y), 0.8f, n++ * 47f);
            }
        }

        void SkatePalm(DerbySkateRig rig, Vector3 foot, float scale, float yaw)
        {
            var pivot = new GameObject("PalmPivot").transform;
            pivot.SetParent(root, false);
            pivot.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            Vector3 size = DerbySkateLayout.PalmSize * scale;
            var palm = ArenaKit.Box(pivot, "DerbySkatePalm", foot + Vector3.up * size.y * 0.5f, size, new Color(0.31f, 0.56f, 0.27f),
                pivot.rotation, collider: false, art: "DerbySkatePalm");
            if (!ArenaKit.HasModel("DerbySkatePalm")) palm.SetActive(false);
            Fx.SurfaceLibrary.AttachToObject(palm);
            rig.Sway(pivot, 1.6f, 0.9f + yaw % 0.5f, yaw);
        }

        // Looks only, nothing of it collides, all of it outside the wall: the boardwalk, the beach, the sea, the pier.
        void SkateShore(DerbySkateRig rig)
        {
            // Frames round the deck, never under it: the bowls go down through where a whole slab would be.
            void Frame(string name, Color colour, float top, float depth, float x0, float x1, float z0, float z1) =>
                ArenaKit.Box(root, name, center + new Vector3((x0 + x1) * 0.5f, top - depth * 0.5f, (z0 + z1) * 0.5f),
                    new Vector3(x1 - x0, depth, z1 - z0), colour, collider: false);

            const float walkTop = -0.06f, walkDepth = 6f, sandTop = -1.1f, sandDepth = 8f, seaTop = -6f;
            Frame("Boardwalk", SkatePromenade, walkTop, walkDepth, -100f, 100f, 55f, 76f);
            Frame("Boardwalk", SkatePromenade, walkTop, walkDepth, -100f, 100f, -76f, -55f);
            Frame("Boardwalk", SkatePromenade, walkTop, walkDepth, 79f, 100f, -55f, 55f);
            Frame("Boardwalk", SkatePromenade, walkTop, walkDepth, -100f, -79f, -55f, 55f);
            Frame("Beach", SkateSand, sandTop, sandDepth, -420f, 420f, 75f, 130f);
            Frame("Beach", SkateSand, sandTop, sandDepth, -420f, 420f, -320f, -75f);
            Frame("Beach", SkateSand, sandTop, sandDepth, 99f, 420f, -75f, 75f);
            Frame("Beach", SkateSand, sandTop, sandDepth, -420f, -99f, -75f, 75f);
            Frame("Sea", SkateSea, seaTop, 1f, -1500f, 1500f, -1500f, 1500f);

            GameObject Scenery(string key, Vector3 foot, Vector3 size, float yaw)
            {
                var go = ArenaKit.Box(root, key, center + foot + Vector3.up * (size.y * 0.5f - 0.01f), size, SkateConcrete, Quaternion.Euler(0f, yaw, 0f), collider: false, art: key);
                if (!ArenaKit.HasModel(key)) go.SetActive(false);
                return go;
            }

            // The sign over the south wall, facing the bowl, with the surf shops either side of it.
            Scenery("DerbySkateSign", new Vector3(0f, walkTop, -62f), DerbySkateLayout.SignSize, 0f);
            foreach (float x in new[] { -75f, -53f, -31f, 31f, 53f, 75f })
                Scenery("DerbySkateShop", new Vector3(x, walkTop, -68f), DerbySkateLayout.ShopSize, 0f);

            // Palms along the wall on the boardwalk.
            var random = new System.Random(5150);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (float x = -70f; x <= 70f; x += 14f)
                SkatePalm(rig, center + new Vector3(x + R(-2f, 2f), walkTop - 0.01f, 64f + R(-2f, 4f)), R(0.95f, 1.25f), R(0f, 360f));
            foreach (float side in new[] { -1f, 1f })
                for (float z = -42f; z <= 42f; z += 14f)
                    SkatePalm(rig, center + new Vector3(side * (88f + R(-2f, 4f)), walkTop - 0.01f, z + R(-2f, 2f)), R(0.95f, 1.25f), R(0f, 360f));

            // The beach: lifeguard towers and umbrellas between the boardwalk and the water.
            Scenery("DerbySkateLifeguard", new Vector3(-42f, sandTop, 102f), DerbySkateLayout.LifeguardSize, 0f);
            Scenery("DerbySkateLifeguard", new Vector3(78f, sandTop, 106f), DerbySkateLayout.LifeguardSize, 12f);
            for (int i = 0; i < 34; i++)
                Scenery("DerbySkateParasol", new Vector3(R(-240f, 240f), sandTop, R(84f, 124f)), DerbySkateLayout.ParasolSize, R(0f, 360f));

            // The pier out over the water, its big wheel turning at the far end: seen over the north wall.
            Scenery("DerbySkatePier", new Vector3(30f, seaTop - 0.5f, 165f), DerbySkateLayout.PierSize, 0f);
            float deckTop = seaTop - 0.5f + 5.5f;
            Scenery("DerbySkateWheelStand", new Vector3(30f, deckTop, 180f), DerbySkateLayout.WheelStandSize, 0f);
            var hub = new GameObject("WheelHub").transform;
            hub.SetParent(root, false);
            hub.position = center + new Vector3(30f, deckTop + 15f, 180f);
            var wheel = ArenaKit.Box(hub, "DerbySkateWheel", hub.position + DerbySkateLayout.WheelBoxFromHub, DerbySkateLayout.WheelSize, SkateConcrete, collider: false, art: "DerbySkateWheel");
            if (!ArenaKit.HasModel("DerbySkateWheel")) wheel.SetActive(false);
            rig.Spin(hub, 7f);

            // Gulls circling, over the park and out over the beach.
            var flock = new GameObject("Gulls").transform;
            flock.SetParent(root, false);
            flock.position = center;
            for (int i = 0; i < 9; i++)
            {
                var gull = ArenaKit.Box(flock, "DerbySkateGull", center, DerbySkateLayout.GullSize, Color.white, collider: false, art: "DerbySkateGull");
                if (!ArenaKit.HasModel("DerbySkateGull"))
                {
                    gull.SetActive(false);
                    continue;
                }
                rig.Circle(gull.transform, R(45f, 120f), R(14f, 30f), R(0.12f, 0.22f) * (i % 3 == 0 ? -1f : 1f), R(0f, 6.28f));
            }
        }

        /// <summary>Slot's start on the open deck, nose to the big bowl.</summary>
        Pose DerbySkateSpawn(int slot)
        {
            var spawns = DerbySkateLayout.Spawns;
            Vector2 s = spawns[Mathf.Abs(slot) % spawns.Length];
            Vector3 position = center + new Vector3(s.x, 0.6f, s.y);
            return new Pose(position, ArenaKit.Flat(center - position));
        }

        /// <summary>
        /// Where a stuck car goes back on its wheels: a few metres in from where it is, inside the wall, off the rails and
        /// planters and off the spine's crest, on the ground that is really there (it may be down in a bowl).
        /// </summary>
        Vector3 DerbySkateRespawnPoint(Vector3 position)
        {
            Vector3 offset = position - center;
            var local = new Vector2(offset.x, offset.z);
            if (local.sqrMagnitude > 9f) local -= local.normalized * 3f;
            local = SkateInside(local);
            for (int pass = 0; pass < 3; pass++)
                foreach (var (a, b, keep) in DerbySkateLayout.KeepOut)
                {
                    Vector2 line = b - a;
                    float t = line.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector2.Dot(local - a, line) / line.sqrMagnitude) : 0f;
                    Vector2 near = a + line * t;
                    Vector2 away = local - near;
                    if (away.sqrMagnitude >= keep * keep) continue;
                    local = near + (away.sqrMagnitude > 1e-4f ? away.normalized : Vector2.up) * (keep + 0.1f);
                }
            local = SkateInside(local);
            float y = center.y;
            var ray = new Ray(center + new Vector3(local.x, 30f, local.y), Vector3.down);
            if (skateGround && skateGround.Raycast(ray, out RaycastHit hit, 60f)) y = hit.point.y;
            return new Vector3(center.x + local.x, y + 0.8f, center.z + local.y);
        }

        // Five metres inside the wall, chamfers included.
        static Vector2 SkateInside(Vector2 p)
        {
            const float margin = 5f;
            float hx = DerbySkateLayout.HalfX - margin, hz = DerbySkateLayout.HalfZ - margin;
            p.x = Mathf.Clamp(p.x, -hx, hx);
            p.y = Mathf.Clamp(p.y, -hz, hz);
            float limit = DerbySkateLayout.HalfX + DerbySkateLayout.HalfZ - DerbySkateLayout.Chamfer - margin * Mathf.Sqrt(2f);
            float over = Mathf.Abs(p.x) + Mathf.Abs(p.y) - limit;
            if (over > 0f)
            {
                p.x -= Mathf.Sign(p.x) * over * 0.5f;
                p.y -= Mathf.Sign(p.y) * over * 0.5f;
            }
            return p;
        }
    }
}

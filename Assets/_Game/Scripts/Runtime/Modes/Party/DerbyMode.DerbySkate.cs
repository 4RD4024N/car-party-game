using System.Linq;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Kaykay Parkı: seaside skate park with a 3 m bowl in the middle; the place itself is PartyDerby.py's.</summary>
    public partial class DerbyMode
    {
        const int DerbySkateIndex = 3;
        bool IsDerbySkate => Arena == DerbySkateIndex;
        Collider[] skateGround = System.Array.Empty<Collider>();

        float DerbySkateKitFloor => IsDerbySkate ? -DerbySkateLayout.BigBowlDepth : 0f;

        void BuildDerbySkate()
        {
            LoadMap("derby_skate", "DerbySkatePark");
            if (!map) return;
            skateGround = map.GetComponentsInChildren<Collider>().Where(c => c.name.StartsWith("FLOOR_")).ToArray();
            if (!ArenaKit.HasModel("DerbySkateGull")) return;
            var rig = root.gameObject.AddComponent<DerbySkateRig>();
            var random = new System.Random(5150);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var flock = new GameObject("Gulls").transform;
            flock.SetParent(root, false);
            flock.position = center;
            for (int i = 0; i < 9; i++)
                rig.Circle(ArenaKit.Box(flock, "DerbySkateGull", center, new Vector3(1.8f, 0.3f, 0.655f), Color.white, collider: false, art: "DerbySkateGull").transform,
                    R(45f, 120f), R(14f, 30f), R(0.12f, 0.22f) * (i % 3 == 0 ? -1f : 1f), R(0f, 6.28f));
        }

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
            foreach (var ground in skateGround)
                if (ground && ground.Raycast(ray, out RaycastHit hit, 60f)) y = hit.point.y;
            return new Vector3(center.x + local.x, y + 0.8f, center.z + local.y);
        }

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

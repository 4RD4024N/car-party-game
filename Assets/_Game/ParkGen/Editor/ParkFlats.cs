using System.Collections.Generic;
using System.Linq;
using CarParty.Cities.EditorTools;
using UnityEngine;
using UnityEngine.Rendering;
using static CarParty.ParkGen.EditorTools.ParkKit;

namespace CarParty.ParkGen.EditorTools
{
    /// <summary>Streets of flats round a place, their windows lit after dark.</summary>
    public static class ParkFlats
    {
        /// <summary>A block of flats: shops under balconies, front along +Z; plain on the sides nobody looks at.</summary>
        public static Mesh Block(string name, float w, float d, int floors, Vector2Int plaster, Vector2Int trim, bool near)
        {
            const float ground = 4f, storey = 3.05f;
            float high = ground + floors * storey;
            var h = new CityHouseKit.Draft();
            foreach (var (yaw, out1, half, face) in new[] { (0f, d * 0.5f, w * 0.5f, 0), (180f, d * 0.5f, w * 0.5f, 1), (90f, w * 0.5f, d * 0.5f, 2), (-90f, w * 0.5f, d * 0.5f, 3) })
            {
                h.On(yaw, out1);
                h.Pane(-half, half, -0.6f, high, 0f, plaster);
                if (face == 1) continue; // every block shows the place its front
                int n = Mathf.Max(2, Mathf.RoundToInt(half * 2f / (face == 0 ? 3.6f : 4.4f)));
                float step = (half * 2f - 0.8f) / n;
                if (face == 0)
                {
                    h.Pane(-half + 0.5f, half - 0.5f, 0.4f, 3f, 0.05f, CityFacades.ShopGlassCell);
                    h.Box(-half, half, 3.1f, 3.8f, 0f, near ? 1.1f : 0.2f, trim);
                    if (near) for (int i = 0; i <= n; i++) h.Box(-half + 0.4f + i * step - 0.2f, -half + 0.4f + i * step + 0.2f, 0f, 3.1f, 0f, 0.22f, plaster, "bdu");
                }
                for (int f = 0; f < floors; f++)
                {
                    float y = ground + f * storey;
                    for (int i = 0; i < n; i++)
                    {
                        float x = -half + 0.4f + (i + 0.5f) * step;
                        bool wide = face == 0 && i % 3 != 1;
                        h.Pane(x - step * (wide ? 0.4f : 0.24f), x + step * (wide ? 0.4f : 0.24f), y + (wide ? 0.15f : 0.9f), y + 2.4f, 0.05f, CityFacades.GlassCell);
                    }
                    if (face != 0) continue;
                    if (!near) { h.Box(-half, half, y - 0.12f, y + 0.75f, 0f, 0.8f, trim, "bd"); continue; }
                    for (int i = 0; i < n; i++)
                    {
                        if (i % 3 == 1) continue;
                        float x = -half + 0.4f + (i + 0.5f) * step;
                        h.Box(x - step * 0.5f, x + step * 0.5f, y - 0.14f, y + 0.02f, 0f, 1.35f, trim, "b");
                        h.Box(x - step * 0.5f, x + step * 0.5f, y + 0.02f, y + 0.9f, 1.25f, 1.35f, (f + i) % 5 == 0 ? Turf : trim, "bd");
                        h.Box(x - step * 0.5f, x - step * 0.5f + 0.1f, y + 0.02f, y + 2.9f, 0f, 1.3f, plaster, "bdu");
                    }
                }
            }
            h.Free();
            float hw = w * 0.5f, hd = d * 0.5f;
            h.Box(-hw - 0.15f, hw + 0.15f, high, high + 0.8f, -hd - 0.15f, hd + 0.15f, trim, "d");
            h.Box(-2.4f, 2.4f, high + 0.8f, high + 3.4f, -hd + 1f, -hd + 5f, plaster, "d");
            if (near)
                // the roofs' water heaters
                foreach (float x in new[] { -hw * 0.7f, -hw * 0.45f, hw * 0.45f, hw * 0.7f })
                {
                    h.Box(x - 0.9f, x + 0.9f, high + 1.8f, high + 2.5f, 0.1f, 0.8f, White, "");
                    h.Face(Dark, new Vector3(x + 0.9f, high + 1f, 2.2f), new Vector3(x + 0.9f, high + 1.9f, 0.7f), new Vector3(x - 0.9f, high + 1.9f, 0.7f), new Vector3(x - 0.9f, high + 1f, 2.2f));
                }
            var loose = h.Loose(name);
            var split = CityFacades.Split(loose, name);
            UnityEngine.Object.DestroyImmediate(loose);
            return split;
        }

        /// <summary>Copies of meshes with walls and glass as one of each.</summary>
        public static void Row(Transform root, string assets, string name, IEnumerable<(Mesh mesh, Vector3 at, float yaw)> blocks)
        {
            var all = blocks.Select(b => (b.mesh, place: Matrix4x4.TRS(b.at, Quaternion.Euler(0f, b.yaw, 0f), Vector3.one))).ToArray();
            var parts = Enumerable.Range(0, 2).Select(k =>
            {
                var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                m.CombineMeshes(all.Where(b => b.mesh.subMeshCount > k).Select(b => new CombineInstance { mesh = b.mesh, subMeshIndex = k, transform = b.place }).ToArray(), true, true);
                return new CombineInstance { mesh = m };
            }).ToArray();
            var whole = new Mesh { name = name.Replace(" ", ""), indexFormat = IndexFormat.UInt32 };
            whole.CombineMeshes(parts, false, false);
            foreach (var p in parts) UnityEngine.Object.DestroyImmediate(p.mesh);
            Show(root, name, Keep(whole, assets), false, ParkKit.Ground, Windows);
        }
    }
}

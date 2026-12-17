using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Car curling's winter hall round the sheet: a snowy floating island, stands with a blocky crowd, the release arch,
    /// a scoreboard islet past the house and snowy peaks far off. Looks only (no colliders), one mesh per material</summary>
    public partial class CurlingMode
    {
        static readonly Color DecoSnow = new(0.9f, 0.94f, 0.98f);
        static readonly Color DecoIceEdge = new(0.72f, 0.86f, 0.98f);
        static readonly Color DecoNavy = new(0.1f, 0.15f, 0.3f);
        static readonly Color DecoPine = new(0.12f, 0.4f, 0.27f);
        static readonly Color DecoBark = new(0.42f, 0.28f, 0.18f);
        static readonly Color DecoPeak = new(0.5f, 0.57f, 0.7f);
        static readonly Color DecoGreen = new(0.2f, 0.78f, 0.36f);
        static readonly Color DecoOrange = new(0.98f, 0.52f, 0.14f);
        static readonly Color[] DecoSkins = { new(0.96f, 0.78f, 0.62f), new(0.66f, 0.45f, 0.32f) };

        // the snow the hall stands in: under the sheet's, lane's and bench's top (0), above their slabs' feet
        const float DeckY = -0.9f;

        Material decoYellow, decoGreen;
        readonly List<Mesh> decoMeshes = new();

        void Decorate()
        {
            MergeShapes();
            decoYellow = ArenaKit.Glow(new Color(LineYellow.r, LineYellow.g, LineYellow.b, 0.85f), 1.8f);
            decoGreen = ArenaKit.Glow(new Color(DecoGreen.r, DecoGreen.g, DecoGreen.b, 0.85f), 1.8f);
            var rng = new System.Random(5113);
            var d = new Deco();

            SheetTrim(d);
            Island(d, rng);
            Stands(d, rng);
            Arch(d);
            Scoreboard(d, rng);
            Groves(d, rng);
            d.Build(root, center, decoMeshes);

            // far peaks stay out of MapLook's bounds, or its ground grid and reflection would stretch to cover them
            var far = new Deco();
            Peaks(far, rng);
            far.Build(root, center, decoMeshes, true);
        }

        void ClearDecor()
        {
            foreach (var m in decoMeshes)
                if (m) Destroy(m);
            decoMeshes.Clear();
            if (decoYellow) Destroy(decoYellow);
            if (decoGreen) Destroy(decoGreen);
            decoYellow = decoGreen = null;
        }

        /// <summary>The plain shapes (floors, bumpers, rings, the giant stones) drawn as one mesh per material; their colliders and surface tags stay</summary>
        void MergeShapes()
        {
            var groups = new Dictionary<(Material, ShadowCastingMode), List<CombineInstance>>();
            var toRoot = root.worldToLocalMatrix;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || r.name is "ReleaseGlow" or "FlatMarks" || (shotMark && r.transform == shotMark)) continue;
                var filter = r.GetComponent<MeshFilter>();
                var material = r.sharedMaterial;
                if (!filter || !filter.sharedMesh || !material || r.sharedMaterials.Length != 1 || material == releaseGlow || material == shotGlow) continue;
                var key = (material, r.shadowCastingMode);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<CombineInstance>();
                for (int s = 0; s < filter.sharedMesh.subMeshCount; s++)
                    list.Add(new CombineInstance { mesh = filter.sharedMesh, subMeshIndex = s, transform = toRoot * r.localToWorldMatrix });
                r.enabled = false;
            }
            foreach (var ((material, shadows), list) in groups)
            {
                var mesh = new Mesh { name = "CurlingMerged", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(list.ToArray(), true, true);
                decoMeshes.Add(mesh);
                var go = new GameObject("CurlingMerged");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = shadows;
            }
        }

        // the sheet itself: paler ice along its sides, a navy edge round the house, glowing hog line, green beside the house
        void SheetTrim(Deco d)
        {
            d.Shadows = false;
            d.Paint(DecoIceEdge);
            foreach (float s in Sides)
                d.Flat(s * (SheetHalf - 0.45f), 0.005f, SheetEnd * 0.5f, 0.9f, SheetEnd);
            d.Paint(DecoNavy);
            d.Annulus(new Vector3(0f, 0.03f, ButtonZ), HouseRadius, HouseRadius + 0.35f, 48);

            d.Paint(decoYellow);
            d.Block(-SheetHalf, SheetHalf, 0.03f, 0.05f, FarHog - 0.3f, FarHog + 0.3f);
            foreach (float s in Sides)
            {
                d.Block(s * (SheetHalf + 0.05f), s * (SheetHalf + 0.95f), 1.32f, 1.6f, FarHog - 0.7f, FarHog + 0.7f);
                d.Block(s * (LaneHalf + 0.05f), s * (LaneHalf + 0.95f), 1.32f, 1.6f, -1.1f, 0.1f);
            }
            d.Paint(decoGreen);
            foreach (float s in Sides)
                d.Block(s * (SheetHalf + 0.05f), s * (SheetHalf + 0.95f), 1.32f, 1.6f, ButtonZ - HouseRadius * 0.5f, ButtonZ + HouseRadius * 0.5f);
            d.Shadows = true;
        }

        static readonly float[] Sides = { -1f, 1f };

        // the hall floats: a snow deck round everything, rock tapering to a point below. Its back edge stops short of the sheet's
        // end so a car slid off the back still falls clear
        void Island(Deco d, System.Random rng)
        {
            const int n = 32;
            const float halfX = DeckHalfX, zMid = DeckMidZ, halfZ = DeckHalfZ;
            var rings = new Vector3[4][];
            for (int k = 0; k < rings.Length; k++) rings[k] = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, c = Mathf.Cos(a), s = Mathf.Sin(a);
                // a rounded box (superellipse) so the stands' and stones' corners sit on snow
                float x = halfX * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 1f / 3f), z = halfZ * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 1f / 3f);
                float pull = 1f - Rand(rng, 0f, 0.03f);
                rings[0][i] = new Vector3(x * pull, DeckY, zMid + z * pull);
                rings[1][i] = new Vector3(x * pull * 0.99f, DeckY - 1.6f, zMid + z * pull * 0.99f);
                float m = Rand(rng, 0.62f, 0.78f), l = Rand(rng, 0.3f, 0.45f);
                rings[2][i] = new Vector3(x * m, -16f - Rand(rng, 0f, 4f), zMid + z * m);
                rings[3][i] = new Vector3(x * l, -36f - Rand(rng, 0f, 6f), zMid + z * l);
            }
            d.Shadows = true;
            d.Loft(rings, new[] { DecoSnow, Granite, Granite }, new Vector3(0f, -64f, -6f), Granite, DecoSnow);
        }

        const float DeckHalfX = 46f, DeckMidZ = -1.5f, DeckHalfZ = 78.5f;

        /// <summary>The point on the snow deck, drawn in towards the middle until something <paramref name="margin"/> wide fits inside its edge</summary>
        static Vector3 OnDeck(float x, float z, float margin)
        {
            for (int i = 0; i < 60; i++)
            {
                float u = Mathf.Abs(x) / (DeckHalfX * 0.97f - margin), v = Mathf.Abs(z - DeckMidZ) / (DeckHalfZ * 0.97f - margin);
                if (Mathf.Pow(u, 6f) + Mathf.Pow(v, 6f) <= 1f) break;
                x *= 0.96f;
                z = DeckMidZ + (z - DeckMidZ) * 0.96f;
            }
            return new Vector3(x, DeckY, z);
        }

        void Stands(Deco d, System.Random rng)
        {
            const float z0 = 4f, z1 = 44f, back = 30.4f;
            Color[] shirts = { RingRed, RingBlue, LineYellow, DecoGreen, DecoOrange, RingWhite };
            Color[] banners = { RingRed, RingBlue, LineYellow, RingBlue, RingRed };
            foreach (float s in Sides)
            {
                for (int i = 0; i < 4; i++)
                {
                    float front = 18f + 2.6f * i, top = DeckY + 1.3f * (i + 1);
                    d.Paint(Bench);
                    d.Block(s * front, s * back, DeckY, top, z0, z1);
                    d.Block(s * front, s * back, DeckY, top + 0.5f, z0 - 0.6f, z0);
                    d.Block(s * front, s * back, DeckY, top + 0.5f, z1, z1 + 0.6f);
                    // the seat row's edge in the bumpers' blue
                    d.Paint(Bumper);
                    d.Block(s * front, s * (front + 0.5f), top, top + 0.14f, z0, z1);

                    for (float z = z0 + 0.8f; z < z1 - 0.6f; z += 1.15f)
                    {
                        if (rng.NextDouble() < 0.14) continue;
                        float x = s * (front + 1.4f + Rand(rng, -0.2f, 0.2f)), at = z + Rand(rng, -0.15f, 0.15f);
                        var shirt = shirts[rng.Next(shirts.Length)];
                        d.Paint(shirt);
                        d.Block(x - 0.3f, x + 0.3f, top, top + 0.95f, at - 0.36f, at + 0.36f);
                        if (rng.NextDouble() < 0.22)
                        {
                            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                            d.Block(x - 0.1f, x + 0.1f, top + 0.7f, top + 1.6f, at + side * 0.36f, at + side * 0.56f);
                        }
                        d.Paint(DecoSkins[rng.Next(DecoSkins.Length)]);
                        d.Block(x - 0.23f, x + 0.23f, top + 0.95f, top + 1.41f, at - 0.23f, at + 0.23f);
                        if (rng.NextDouble() < 0.4)
                        {
                            // a winter hat in another colour than the shirt
                            var hat = shirts[rng.Next(shirts.Length)];
                            d.Paint(hat == shirt ? RingWhite : hat);
                            d.Block(x - 0.26f, x + 0.26f, top + 1.38f, top + 1.6f, at - 0.26f, at + 0.26f);
                        }
                    }
                }
                // back wall with banners towards the sheet and flags on top
                d.Paint(Bench);
                d.Block(s * back, s * (back + 1.2f), DeckY, 8f, z0 - 0.6f, z1 + 0.6f);
                d.Paint(Bumper);
                d.Block(s * (back - 0.1f), s * (back + 1.3f), 8f, 8.4f, z0 - 0.7f, z1 + 0.7f);
                for (int b = 0; b < banners.Length; b++)
                {
                    float zc = z0 + 4f + b * 8f;
                    d.Paint(banners[b]);
                    d.Block(s * (back - 0.25f), s * back, 5.9f, 7.8f, zc - 3f, zc + 3f);
                    d.Paint(RingWhite);
                    d.Block(s * (back - 0.32f), s * (back - 0.25f), 6.6f, 7.0f, zc - 3f, zc + 3f);

                    float pole = s * (back + 0.6f);
                    d.Paint(Cap);
                    d.Block(pole - 0.2f, pole + 0.2f, 8.4f, 13f, zc - 0.2f, zc + 0.2f);
                    d.Paint(shirts[(b + (s > 0f ? 1 : 3)) % 5]);
                    d.Block(pole - 0.08f, pole + 0.08f, 11.2f, 12.9f, zc + 0.2f, zc + 3f);
                }
            }
        }

        // the release line's arch: two red posts outside the sheet's corners, the beam high above the run-up camera,
        // a curling-stone badge towards the thrower and a glowing strip under it
        void Arch(Deco d)
        {
            foreach (float s in Sides)
            {
                d.Paint(Bench);
                d.Block(s * 15.3f, s * 18.7f, DeckY, 0.4f, -1.7f, 1.7f);
                d.Paint(RingRed);
                d.Block(s * 15.8f, s * 18.2f, 0.4f, 13.6f, -1.2f, 1.2f);
                d.Paint(RingWhite);
                d.Block(s * 15.7f, s * 18.3f, 3.2f, 4f, -1.3f, 1.3f);
                d.Block(s * 15.7f, s * 18.3f, 7.2f, 8f, -1.3f, 1.3f);
            }
            d.Paint(RingRed);
            d.Block(-18.2f, 18.2f, 11f, 13.6f, -1.2f, 1.2f);
            d.Paint(RingWhite);
            d.Block(-18.6f, 18.6f, 13.6f, 14.1f, -1.5f, 1.5f);
            d.Shadows = false;
            d.Paint(decoYellow);
            d.Block(-15.6f, 15.6f, 10.75f, 11f, -0.45f, 0.45f);
            d.Shadows = true;
            Badge(d, new Vector3(0f, 12.3f, -1.2f), 7.4f);
        }

        // curling-stone target rings standing up, facing -Z (the thrower), each a little proud of the last
        static void Badge(Deco d, Vector3 at, float diameter)
        {
            var face = Quaternion.Euler(-90f, 0f, 0f);
            (float size, float depth, Color color)[] rings =
            {
                (1.06f, 0.15f, DecoNavy), (1f, 0.3f, RingBlue), (0.68f, 0.45f, RingWhite), (0.4f, 0.6f, RingRed), (0.15f, 0.75f, RingWhite),
            };
            foreach (var (size, depth, color) in rings)
            {
                d.Paint(color);
                float r = diameter * 0.5f * size;
                d.Frustum(at, face, r, r, depth, 24, 0f);
            }
        }

        // past the house, on its own floating rock: a big board without lettering (two team blocks, score lamps, the badge)
        void Scoreboard(Deco d, System.Random rng)
        {
            const float zc = 113f, front = 108.4f;
            const int n = 14;
            var rings = new Vector3[4][];
            for (int k = 0; k < rings.Length; k++) rings[k] = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, pull = 1f - Rand(rng, 0f, 0.08f);
                float x = Mathf.Cos(a) * 22f * pull, z = Mathf.Sin(a) * 12f * pull;
                rings[0][i] = new Vector3(x, -2f, zc + z);
                rings[1][i] = new Vector3(x * 0.98f, -3.3f, zc + z * 0.98f);
                float m = Rand(rng, 0.55f, 0.72f), l = Rand(rng, 0.22f, 0.34f);
                rings[2][i] = new Vector3(x * m, -11f - Rand(rng, 0f, 3f), zc + z * m);
                rings[3][i] = new Vector3(x * l, -22f - Rand(rng, 0f, 4f), zc + z * l);
            }
            d.Loft(rings, new[] { DecoSnow, Granite, Granite }, new Vector3(2f, -36f, zc), Granite, DecoSnow);

            d.Paint(Bench);
            foreach (float s in Sides) d.Block(s * 7.4f, s * 10.2f, -2f, 1f, front + 0.4f, front + 2.4f);
            d.Paint(ShotGold);
            d.Block(-16f, 16f, 0.6f, 11.4f, front + 0.2f, front + 2f);
            d.Paint(DecoNavy);
            d.Block(-15.2f, 15.2f, 1.4f, 10.6f, front, front + 1.8f);
            d.Paint(RingRed);
            d.Block(-14.2f, -6.4f, 6.6f, 9.8f, front - 0.2f, front);
            d.Paint(RingBlue);
            d.Block(6.4f, 14.2f, 6.6f, 9.8f, front - 0.2f, front);
            Badge(d, new Vector3(0f, 6f, front), 8.4f);

            // score lamps under each team block: some lit
            for (int i = 0; i < 3; i++)
            {
                float x = 7f + i * 2.5f;
                d.Paint(i < 2 ? decoYellow : ArenaKit.Lit(RingWhite));
                d.Block(-x - 1.6f, -x - 0.2f, 2.6f, 4f, front - 0.2f, front);
                d.Paint(i < 1 ? decoYellow : ArenaKit.Lit(RingWhite));
                d.Block(x + 0.2f, x + 1.6f, 2.6f, 4f, front - 0.2f, front);
            }
            d.Shadows = false;
            d.Paint(decoYellow);
            for (float x = -15f; x <= 15.01f; x += 2.5f) d.Block(x - 0.35f, x + 0.35f, 11.4f, 12.1f, front + 0.6f, front + 1.4f);
            d.Shadows = true;

            foreach (float s in Sides)
            {
                Tree(d, new Vector3(s * Rand(rng, 13f, 15f), -2f, zc + Rand(rng, -1f, 3f)), Rand(rng, 1.3f, 1.7f), rng);
                Tree(d, new Vector3(s * Rand(rng, 17f, 19f), -2f, zc + Rand(rng, -4f, 0f)), Rand(rng, 0.9f, 1.2f), rng);
                Mound(d, new Vector3(s * 11.5f, -2f, front + 4f), 1.8f, 1.2f, rng);
            }
        }

        // snowy pines and snow piled against the boards, kept off the run-up camera's line and the bench
        void Groves(Deco d, System.Random rng)
        {
            foreach (float s in Sides)
            {
                for (float z = -47f; z < -6f; z += 7f)
                {
                    Tree(d, OnDeck(s * Rand(rng, 11.5f, 16f), z + Rand(rng, -1.5f, 1.5f), 1.6f * 2f), Rand(rng, 1.1f, 1.6f), rng);
                    Tree(d, OnDeck(s * Rand(rng, 19f, 26f), z + 3.5f + Rand(rng, -1.5f, 1.5f), 2.1f * 2f), Rand(rng, 1.4f, 2.1f), rng);
                }
                for (int i = 0; i < 3; i++)
                    Tree(d, OnDeck(s * Rand(rng, 25f, 40f), Rand(rng, -76f, -56f), 2.2f * 2f), Rand(rng, 1.3f, 2.2f), rng);
                for (int i = 0; i < 4; i++)
                    Tree(d, OnDeck(s * Rand(rng, 37f, 42f), 4f + i * 11f + Rand(rng, -2f, 2f), 2.2f * 2f), Rand(rng, 1.5f, 2.2f), rng);
                for (int i = 0; i < 4; i++)
                    Tree(d, OnDeck(s * Rand(rng, 19f, 34f), Rand(rng, 67f, 71f), 2f * 2f), Rand(rng, 1.2f, 2f), rng);

                for (float z = -50f; z < -3f; z += 3.2f)
                    Mound(d, OnDeck(s * 8.4f, z + Rand(rng, -0.6f, 0.6f), 1.5f), Rand(rng, 1.1f, 1.5f), Rand(rng, 1f, 1.4f), rng);
                for (float z = 3f; z < 74f; z += 3.4f)
                    Mound(d, OnDeck(s * 15.6f, z + Rand(rng, -0.6f, 0.6f), 1.5f), Rand(rng, 1.1f, 1.5f), Rand(rng, 0.9f, 1.3f), rng);
            }
        }

        // a ring of sharp snowy peaks far round the hall, their feet lost in the haze far below
        void Peaks(Deco d, System.Random rng)
        {
            const int count = 16;
            d.Shadows = false;
            for (int p = 0; p < count; p++)
            {
                float a = (p + Rand(rng, -0.3f, 0.3f)) * Mathf.PI * 2f / count, dist = Rand(rng, 330f, 470f);
                var foot = new Vector3(Mathf.Sin(a) * dist, -170f, 10f + Mathf.Cos(a) * dist);
                float height = Rand(rng, 190f, 290f), radius = Rand(rng, 85f, 140f), phase = Rand(rng, 0f, 6.28f);
                int sides = rng.Next(6, 8);
                var rings = new[] { new Vector3[sides], new Vector3[sides] };
                var lean = new Vector3(Rand(rng, -0.12f, 0.12f), 0f, Rand(rng, -0.12f, 0.12f)) * radius;
                for (int i = 0; i < sides; i++)
                {
                    float t = phase + i * Mathf.PI * 2f / sides;
                    var dir = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t));
                    rings[0][i] = foot + dir * radius * Rand(rng, 0.8f, 1.1f);
                    rings[1][i] = foot + lean * 0.62f + Vector3.up * height * 0.64f + dir * radius * 0.36f * Rand(rng, 0.8f, 1.15f);
                }
                d.Loft(rings, new[] { DecoPeak }, foot + lean + Vector3.up * height, DecoSnow, null);
            }
            d.Shadows = true;
        }

        // a sharp pine: trunk and three tiers, each with a snowy top
        static void Tree(Deco d, Vector3 foot, float size, System.Random rng)
        {
            float yaw = Rand(rng, 0f, 60f);
            var turn = Quaternion.Euler(0f, yaw, 0f);
            d.Paint(DecoBark);
            d.Box(foot + Vector3.up * size * 0.7f, new Vector3(0.6f, 1.4f, 0.6f) * size, turn);
            (float r, float y, float h)[] tiers = { (2f, 1f, 2.2f), (1.6f, 2.6f, 2f), (1.15f, 4f, 1.9f) };
            foreach (var (r, y, h) in tiers)
            {
                d.Paint(DecoPine);
                d.Frustum(foot + Vector3.up * y * size, turn, r * size, r * 0.32f * size, h * size, 6, 0f, DecoSnow);
            }
            d.Paint(DecoSnow);
            d.Frustum(foot + Vector3.up * 5.9f * size, turn, 1.15f * 0.34f * size, 0f, 0.9f * size, 6, 0f);
        }

        static void Mound(Deco d, Vector3 foot, float radius, float height, System.Random rng)
        {
            d.Paint(DecoSnow);
            d.Frustum(foot, Quaternion.Euler(0f, Rand(rng, 0f, 60f), 0f), radius, radius * 0.55f, height, 6, 0f);
        }

        static float Rand(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);

        /// <summary>Flat-shaded triangles gathered per material, in the arena's local space; Build makes one renderer per material</summary>
        sealed class Deco
        {
            readonly Dictionary<(Material, bool), (List<Vector3> v, List<Vector3> n, List<int> t)> parts = new();
            Material paint;
            public bool Shadows = true;

            public void Paint(Color color) => paint = ArenaKit.Lit(color);
            public void Paint(Material material) => paint = material;

            /// <summary>Triangle turned to face away from <paramref name="inside"/></summary>
            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-12f || !paint) return;
                if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f)
                {
                    (b, c) = (c, b);
                    n = -n;
                }
                n.Normalize();
                var key = (paint, Shadows);
                if (!parts.TryGetValue(key, out var p)) parts[key] = p = (new List<Vector3>(), new List<Vector3>(), new List<int>());
                int first = p.v.Count;
                p.v.Add(a);
                p.v.Add(b);
                p.v.Add(c);
                p.n.Add(n);
                p.n.Add(n);
                p.n.Add(n);
                p.t.Add(first);
                p.t.Add(first + 1);
                p.t.Add(first + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
            {
                Tri(a, b, c, inside);
                Tri(a, c, d, inside);
            }

            static readonly int[][] Faces = { new[] { 0, 2, 6, 4 }, new[] { 1, 3, 7, 5 }, new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 }, new[] { 0, 1, 3, 2 }, new[] { 4, 5, 7, 6 } };
            readonly Vector3[] corners = new Vector3[8];

            public void Box(Vector3 middle, Vector3 size, Quaternion turn)
            {
                for (int i = 0; i < 8; i++)
                {
                    var unit = new Vector3((i & 1) - 0.5f, ((i >> 1) & 1) - 0.5f, ((i >> 2) & 1) - 0.5f);
                    corners[i] = middle + turn * Vector3.Scale(unit, size);
                }
                foreach (var f in Faces) Quad(corners[f[0]], corners[f[1]], corners[f[2]], corners[f[3]], middle);
            }

            /// <summary>Axis-aligned box between two corners (either order on each axis)</summary>
            public void Block(float x0, float x1, float y0, float y1, float z0, float z1)
            {
                var min = new Vector3(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Min(z0, z1));
                var max = new Vector3(Mathf.Max(x0, x1), Mathf.Max(y0, y1), Mathf.Max(z0, z1));
                Box((min + max) * 0.5f, max - min, Quaternion.identity);
            }

            public void Flat(float x, float y, float z, float sizeX, float sizeZ)
            {
                Vector3 m = new(x, y, z), dx = new(sizeX * 0.5f, 0f, 0f), dz = new(0f, 0f, sizeZ * 0.5f);
                Quad(m - dx - dz, m - dx + dz, m + dx + dz, m + dx - dz, m - Vector3.up);
            }

            public void Annulus(Vector3 middle, float inner, float outer, int segments)
            {
                for (int i = 0; i < segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments, b = (i + 1) * Mathf.PI * 2f / segments;
                    Vector3 da = new(Mathf.Cos(a), 0f, Mathf.Sin(a)), db = new(Mathf.Cos(b), 0f, Mathf.Sin(b));
                    Quad(middle + da * inner, middle + da * outer, middle + db * outer, middle + db * inner, middle - Vector3.up);
                }
            }

            /// <summary>Faceted cylinder, frustum or cone standing on <paramref name="foot"/> along the turn's up; the top face may take its own colour</summary>
            public void Frustum(Vector3 foot, Quaternion turn, float bottom, float top, float height, int sides, float phase, Color? topColor = null)
            {
                var rings = new[] { new Vector3[sides], new Vector3[sides] };
                Vector3 up = turn * Vector3.up * height;
                for (int i = 0; i < sides; i++)
                {
                    float a = phase + i * Mathf.PI * 2f / sides;
                    var dir = turn * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    rings[0][i] = foot + dir * bottom;
                    rings[1][i] = foot + up + dir * top;
                }
                Vector3 inside = foot + up * 0.5f;
                var side = paint;
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    if (top > 0f) Quad(rings[0][i], rings[0][j], rings[1][j], rings[1][i], inside);
                    else Tri(rings[0][i], rings[0][j], foot + up, inside);
                }
                for (int i = 1; i < sides - 1; i++) Tri(rings[0][0], rings[0][i], rings[0][i + 1], inside);
                if (top > 0f)
                {
                    if (topColor.HasValue) Paint(topColor.Value);
                    for (int i = 1; i < sides - 1; i++) Tri(rings[1][0], rings[1][i], rings[1][i + 1], inside);
                    paint = side;
                }
            }

            /// <summary>Rings joined band by band (band k in <paramref name="bands"/>[k]) closing in a point; the first ring may be capped</summary>
            public void Loft(Vector3[][] rings, Color[] bands, Vector3 tip, Color tipColor, Color? cap)
            {
                int n = rings[0].Length;
                for (int k = 0; k + 1 < rings.Length; k++)
                {
                    Paint(bands[Mathf.Min(k, bands.Length - 1)]);
                    Vector3 inside = (Middle(rings[k]) + Middle(rings[k + 1])) * 0.5f;
                    for (int i = 0; i < n; i++)
                    {
                        int j = (i + 1) % n;
                        Quad(rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i], inside);
                    }
                }
                var last = rings[rings.Length - 1];
                Paint(tipColor);
                Vector3 toTip = (Middle(last) + tip) * 0.5f;
                for (int i = 0; i < n; i++) Tri(last[i], last[(i + 1) % n], tip, toTip);
                if (!cap.HasValue) return;
                Paint(cap.Value);
                Vector3 c = Middle(rings[0]);
                Vector3 below = c + (tip - c).normalized;
                for (int i = 0; i < n; i++) Tri(c, rings[0][i], rings[0][(i + 1) % n], below);
            }

            static Vector3 Middle(Vector3[] ring)
            {
                Vector3 sum = Vector3.zero;
                foreach (var p in ring) sum += p;
                return sum / ring.Length;
            }

            public void Build(Transform parent, Vector3 origin, List<Mesh> owned, bool backdrop = false)
            {
                foreach (var ((material, shadows), (v, n, t)) in parts)
                {
                    var mesh = new Mesh { name = "CurlingDecor", indexFormat = IndexFormat.UInt32 };
                    mesh.SetVertices(v);
                    mesh.SetNormals(n);
                    mesh.SetTriangles(t, 0);
                    mesh.RecalculateBounds();
                    owned.Add(mesh);
                    var go = new GameObject("CurlingDecor");
                    go.transform.SetParent(parent, false);
                    go.transform.position = origin;
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    if (backdrop) go.AddComponent<Fx.MapBackdrop>();
                }
            }
        }
    }
}

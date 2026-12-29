using System.Collections.Generic;
using CarParty.Surfaces;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A built minefield map: its strip and the land under it. Mines gone off are dug into the land itself (heights and paint), and filled in again for the next round. Every machine alike.</summary>
    [DisallowMultipleComponent]
    public class MineFront : MonoBehaviour
    {
        /// <summary>The minefield map that is loaded now, or null.</summary>
        public static MineFront Current { get; private set; }

        public MineLane Lane { get; private set; }
        public Terrain Land { get; private set; }
        /// <summary>What the tyres leave and throw up here.</summary>
        public Color Trail { get; private set; }
        public Color Dust { get; private set; }

        const float RimHeight = 0.14f, Reach = 7.4f;
        // paint layers of the land: grass, earth, rock, burnt
        const int Earth = 1, Burnt = 3;

        struct Crater
        {
            public Vector2 middle;
            public float radius, depth, cos, sin, aspect, phase, roughness;

            /// <summary>0 outside .. 1 in the middle: a lopsided bowl with an uneven outline.</summary>
            public float Bowl(float x, float z, out float rim)
            {
                x -= middle.x;
                z -= middle.y;
                rim = 0f;
                if (x * x + z * z > Reach * Reach) return 0f;
                float u = cos * x - sin * z, v = sin * x + cos * z;
                float theta = Mathf.Atan2(v, u);
                float outline = 1f + roughness * (0.65f * Mathf.Sin(theta * 3f + phase) + 0.35f * Mathf.Sin(theta * 5f - phase));
                float share = Mathf.Sqrt(u * u + v * v / (aspect * aspect)) / (radius * outline);
                rim = Mathf.Clamp01(1f - Mathf.Abs(share - 1.05f) / 0.3f);
                float t = Mathf.Clamp01(1f - share);
                return t * t * (3f - 2f * t);
            }
        }

        readonly Dictionary<int, Crater> craters = new();
        TerrainData data, meadow;
        // the untouched strip: heightmap and paint windows, columns from heightFrom / paintFrom
        float[,] heights;
        float[,,] paint;
        int heightFrom, paintFrom;
        // the grass that stood where it is burnt now, by layer
        int[][,] grass;
        System.Func<float, float, float> beyond;

        /// <summary>Ready to play on. <paramref name="outside"/>: metres past the edge of the strip's ground at a local x and z (negative inside). <paramref name="planted"/>: the undug copy of the land its grass grows on.</summary>
        public void Set(MineLane lane, Terrain land, Terrain planted, System.Func<float, float, float> outside, Color trail, Color dust)
        {
            Lane = lane;
            Land = land;
            data = land.terrainData;
            meadow = planted.terrainData;
            beyond = outside;
            Trail = trail;
            Dust = dust;
            float half = lane.HalfWidth + lane.bend + 12f, left = transform.position.x - land.transform.position.x;
            int res = data.heightmapResolution;
            heightFrom = Mathf.Clamp(Mathf.FloorToInt((left - half) / data.size.x * (res - 1)), 0, res - 2);
            int heightTo = Mathf.Clamp(Mathf.CeilToInt((left + half) / data.size.x * (res - 1)), heightFrom + 1, res - 1);
            heights = data.GetHeights(heightFrom, 0, heightTo - heightFrom + 1, res);
            int texels = data.alphamapResolution;
            paintFrom = Mathf.Clamp(Mathf.FloorToInt((left - half) / data.size.x * texels), 0, texels - 1);
            int paintTo = Mathf.Clamp(Mathf.CeilToInt((left + half) / data.size.x * texels), paintFrom + 1, texels);
            paint = data.alphamapLayers > Burnt ? data.GetAlphamaps(paintFrom, 0, paintTo - paintFrom, texels) : null;
            int kinds = meadow.detailPrototypes.Length;
            grass = new int[kinds][,];
            for (int l = 0; l < kinds; l++) grass[l] = meadow.GetDetailLayer(0, 0, meadow.detailWidth, meadow.detailHeight, l);
            craters.Clear();
            unpainted.Clear();
            Current = this;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        public Vector3 Local(Vector3 world) => world - transform.position;

        public float Height(Vector3 world) => Land.SampleHeight(world) + Land.transform.position.y;

        /// <summary>The land under a point, craters included.</summary>
        public Vector3 OnGround(Vector3 world)
        {
            world.y = Height(world);
            return world;
        }

        public Vector3 Normal(Vector3 world)
        {
            var local = world - Land.transform.position;
            return data.GetInterpolatedNormal(local.x / data.size.x, local.z / data.size.z);
        }

        /// <summary>Metres past the wire at a point: over 0 a car is out of the strip.</summary>
        public float Outside(Vector3 world)
        {
            var local = Local(world);
            return beyond != null ? beyond(local.x, local.z) : 0f;
        }

        public Vector3 MinePosition(int index, int seed) => OnGround(transform.position + Lane.MineSpot(index, seed));

        /// <summary>0..1: how deep in one of the craters a point is.</summary>
        public float Bowl(int index, Vector3 world)
        {
            if (!craters.TryGetValue(index, out var crater)) return 0f;
            var local = Local(world);
            return crater.Bowl(local.x, local.z, out _);
        }

        /// <summary>Digs the mines of <paramref name="blown"/> and fills in those of <paramref name="whole"/>.</summary>
        public void Dig(IReadOnlyList<int> blown, IReadOnlyList<int> whole, int seed)
        {
            var spots = new List<Vector2>();
            foreach (int index in whole)
                if (craters.Remove(index, out var gone)) spots.Add(gone.middle);
            foreach (int index in blown)
            {
                var at = Lane.MineSpot(index, seed);
                float turn = MineLane.Chance(index, seed, 2) * Mathf.PI * 2f;
                craters[index] = new Crater
                {
                    middle = new Vector2(at.x, at.z),
                    radius = Mathf.Lerp(2.6f, 5.2f, MineLane.Chance(index, seed, 1)),
                    depth = Mathf.Lerp(0.7f, 2.1f, MineLane.Chance(index, seed, 6)),
                    cos = Mathf.Cos(turn),
                    sin = Mathf.Sin(turn),
                    aspect = Mathf.Lerp(0.72f, 1.18f, MineLane.Chance(index, seed, 3)),
                    phase = MineLane.Chance(index, seed, 4) * Mathf.PI * 2f,
                    roughness = Mathf.Lerp(0.02f, 0.18f, MineLane.Chance(index, seed, 5)),
                };
                spots.Add(new Vector2(at.x, at.z));
            }
            if (spots.Count == 0) return;
            dugAt = Time.frameCount;
            foreach (var spot in spots) Redraw(spot);
            data.SyncHeightmap();
            // the burnt earth goes on one spot a frame from the next: under the blast nobody sees it come, and a whole strip filled in at once would hold the game up
            foreach (var spot in spots) unpainted.Enqueue(spot);
            if (!Application.isPlaying) while (unpainted.Count > 0) Paint(unpainted.Dequeue());
        }

        readonly Queue<Vector2> unpainted = new();
        int dugAt;

        void Update()
        {
            if (unpainted.Count > 0 && Time.frameCount > dugAt + 1) Paint(unpainted.Dequeue());
        }

        List<Crater> Near(Vector2 spot)
        {
            var near = new List<Crater>();
            foreach (var crater in craters.Values)
                if ((crater.middle - spot).sqrMagnitude < 4f * Reach * Reach) near.Add(crater);
            return near;
        }

        // the land's corner in the strip's space
        Vector3 Corner => Land.transform.position - transform.position;

        // no blades left hanging over a hole
        void Mow(Vector2 spot, List<Crater> near, Vector3 corner)
        {
            if (grass.Length == 0) return;
            int wide = meadow.detailWidth, deep = meadow.detailHeight;
            float stepX = data.size.x / wide, stepZ = data.size.z / deep;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((spot.x - Reach - corner.x) / stepX), 0, wide - 1), x1 = Mathf.Clamp(Mathf.CeilToInt((spot.x + Reach - corner.x) / stepX), x0, wide - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((spot.y - Reach - corner.z) / stepZ), 0, deep - 1), z1 = Mathf.Clamp(Mathf.CeilToInt((spot.y + Reach - corner.z) / stepZ), z0, deep - 1);
            for (int l = 0; l < grass.Length; l++)
            {
                var part = new int[z1 - z0 + 1, x1 - x0 + 1];
                bool any = false;
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    if (grass[l][z, x] == 0) continue;
                    any = true;
                    bool burnt = false;
                    foreach (var crater in near)
                        burnt |= crater.Bowl(corner.x + (x + 0.5f) * stepX, corner.z + (z + 0.5f) * stepZ, out float rim) > 0f || rim > 0f;
                    if (!burnt) part[z - z0, x - x0] = grass[l][z, x];
                }
                if (any) meadow.SetDetailLayer(x0, z0, l, part);
            }
        }

        // the land round a crater anew from the untouched one: craters may overlap
        void Redraw(Vector2 spot)
        {
            var near = Near(spot);
            var corner = Corner;
            int res = data.heightmapResolution, wide = heights.GetLength(1);
            float stepX = data.size.x / (res - 1), stepZ = data.size.z / (res - 1);
            int x0 = Mathf.Clamp(Mathf.FloorToInt((spot.x - Reach - corner.x) / stepX), heightFrom, heightFrom + wide - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((spot.x + Reach - corner.x) / stepX), x0, heightFrom + wide - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((spot.y - Reach - corner.z) / stepZ), 0, res - 1);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((spot.y + Reach - corner.z) / stepZ), z0, res - 1);
            var part = new float[z1 - z0 + 1, x1 - x0 + 1];
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                float down = 0f, up = 0f;
                foreach (var crater in near)
                {
                    float bowl = crater.Bowl(corner.x + x * stepX, corner.z + z * stepZ, out float rim);
                    down += bowl * crater.depth;
                    up = Mathf.Max(up, rim * RimHeight);
                }
                part[z - z0, x - x0] = Mathf.Clamp01(heights[z, x - heightFrom] + (up - down) / data.size.y);
            }
            data.SetHeightsDelayLOD(x0, z0, part);

            Mow(spot, near, corner);
        }

        void Paint(Vector2 spot)
        {
            if (paint == null) return;
            var near = Near(spot);
            var corner = Corner;
            int texels = data.alphamapResolution, layers = paint.GetLength(2), across = paint.GetLength(1);
            float texelX = data.size.x / texels, texelZ = data.size.z / texels;
            int u0 = Mathf.Clamp(Mathf.FloorToInt((spot.x - Reach - corner.x) / texelX), paintFrom, paintFrom + across - 1);
            int u1 = Mathf.Clamp(Mathf.CeilToInt((spot.x + Reach - corner.x) / texelX), u0, paintFrom + across - 1);
            int v0 = Mathf.Clamp(Mathf.FloorToInt((spot.y - Reach - corner.z) / texelZ), 0, texels - 1);
            int v1 = Mathf.Clamp(Mathf.CeilToInt((spot.y + Reach - corner.z) / texelZ), v0, texels - 1);
            var coat = new float[v1 - v0 + 1, u1 - u0 + 1, layers];
            for (int v = v0; v <= v1; v++)
            for (int u = u0; u <= u1; u++)
            {
                float bare = 0f, burnt = 0f;
                foreach (var crater in near)
                {
                    float bowl = crater.Bowl(corner.x + (u + 0.5f) * texelX, corner.z + (v + 0.5f) * texelZ, out float rim);
                    bare = Mathf.Max(bare, Mathf.Clamp01(bowl * 6f), rim);
                    burnt = Mathf.Max(burnt, Mathf.Clamp01(bowl * 1.6f), rim * 0.3f);
                }
                for (int l = 0; l < layers; l++)
                {
                    float was = paint[v, u - paintFrom, l];
                    coat[v - v0, u - u0, l] = l == Burnt ? Mathf.Max(was, burnt) : l == Earth ? Mathf.Lerp(was, 1f, bare) : was * (1f - bare);
                }
            }
            data.SetAlphamaps(u0, v0, coat);
        }
    }
}

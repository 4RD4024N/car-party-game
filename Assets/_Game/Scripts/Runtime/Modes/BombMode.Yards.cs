using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The bomb's two other arenas, built in code on every machine alike as the factory is (BombMode.Arena.cs), the same
    /// size and the same start rings round the middle:
    /// <list type="bullet">
    /// <item><b>The scrapyard</b> - a dirt yard fenced in corrugated sheet: a car crusher in the middle; mazes of crushed
    /// cars stacked one to three high in two corners; a slalom of wrecks to the north; a scrap handler swinging its magnet
    /// to the south; to the east a ramp up onto a deck of crushed cars and down again; tyre mountains to the south-east;
    /// the workshop to the north-west. The handler's magnet drops a block on the yard now and then (the factory's crane
    /// drop).</item>
    /// <item><b>The quarry</b> - a pit walled in by layered rock: along its north side a bench three metres up, two ramps
    /// to it and the explosives store on it; in the middle the crusher on its legs (drive under it) and its conveyor out
    /// east to a gravel heap; haul trucks and an excavator to the south; rock piles to the west. Now and then a boulder
    /// breaks off the face and rolls across the pit along one of its open lanes.</item>
    /// </list>
    /// </summary>
    public partial class BombMode
    {
        static readonly Color Dirt = new(0.45f, 0.37f, 0.29f);
        static readonly Color Limestone = new(0.78f, 0.75f, 0.68f);
        static readonly Color ScrapGrey = new(0.52f, 0.54f, 0.56f);
        static readonly string[] CubeKeys = { "ScrapCubeRed", "ScrapCubeBlue", "ScrapCubeGreen", "ScrapCubeWhite", "ScrapCubeYellow" };
        static readonly Color[] CubeColors =
        {
            new(0.69f, 0.23f, 0.18f), new(0.18f, 0.37f, 0.62f), new(0.24f, 0.48f, 0.29f), new(0.85f, 0.85f, 0.82f), new(0.85f, 0.7f, 0.19f),
        };

        // A wall of 10 m pieces round the arena (the model repeats, not stretched), its face toward the middle as the
        // factory's wall is.
        void PieceWalls(string art, float thickness, float height, Color color)
        {
            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                Vector3 outward = turn * Vector3.forward, sideways = turn * Vector3.right;
                var along = turn * Quaternion.Euler(0f, 90f, 0f);
                for (int k = 0; k < 15; k++)
                {
                    float s = -70f + k * 10f;
                    Vector3 middle = center + outward * (Half + thickness * 0.5f) + sideways * s;
                    // Every other piece a little slimmer and lower: the 5 cm where neighbours overlap shows one face, not two.
                    float inset = k % 2 == 0 ? 0f : 0.03f;
                    ArenaKit.Box(arenaRoot, "Wall", middle + Vector3.up * (height - inset) * 0.5f, new Vector3(thickness - inset, height - inset, 10.05f), color, along, art: art);
                }
            }
        }

        // ================= The scrapyard =================

        void BuildScrapyard()
        {
            arenaRoot = ArenaKit.Root("BombScrapyard");
            ArenaKit.Box(arenaRoot, "Floor", At(0f, 0f, -0.5f), new Vector3(Half * 2f + 4f, 1f, Half * 2f + 4f), Dirt, art: "ScrapFloor");
            PieceWalls("ScrapFence", 1.5f, 3.2f, ScrapGrey);

            // The crusher in the middle, its name on it.
            ArenaKit.Box(arenaRoot, "Crusher", At(0f, 0f, 2.5f), new Vector3(12f, 5f, 6f), ScrapGrey, art: "ScrapCrusher");
            foreach (float s in new[] { -1f, 1f })
                ArenaKit.Label(arenaRoot, "CrusherSign", At(0f, s * 3.05f, 3.9f), Quaternion.LookRotation(new Vector3(0f, 0f, -s)), "PRES", 0.35f, HazardDark);
            Barrels(-8f, 6f, 3);
            Barrels(8f, -6f, 3);

            CubeMaze(1f);
            CubeMaze(-1f);
            WreckSlalom();
            ScrapHandler();
            CubeDeck();
            TyreMountains();
            Kickers();
            Shed(-46f, 46f, "ATÖLYE");
            foreach (var (x, z, yaw) in new[] { (-50f, 42f, 15f), (-42f, 50f, 80f) })
                ArenaKit.Box(arenaRoot, "Wreck", At(x, z, 0.7f), new Vector3(2f, 1.4f, 4.4f), CubeColors[1], Quaternion.Euler(0f, yaw, 0f), art: "ScrapHulk");
            Barrels(-34f, 58f, 4);
            Floodlights();
            foreach (var r in arenaRoot.GetComponentsInChildren<Renderer>())
                if (r.bounds.size.y < 0.2f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // A crushed car (2.2 wide, 4 long, 1.4 high), level 0 on the ground.
        void Cube(float x, float z, float yaw, int level, System.Random random)
        {
            int pick = random.Next(CubeKeys.Length);
            ArenaKit.Box(arenaRoot, "Crushed car", At(x, z, 0.7f + level * 1.4f), new Vector3(2.2f, 1.4f, 4f), CubeColors[pick],
                Quaternion.Euler(0f, yaw + (float)(random.NextDouble() - 0.5) * 6f, 0f), art: CubeKeys[pick]);
        }

        // Rows of crushed cars, lanes between and gaps through, one to three high: NE (side 1) and SW (side -1).
        void CubeMaze(float side)
        {
            var random = new System.Random(side > 0f ? 61 : 67);
            float[] rows = { 42f, 50f, 58f };
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < 6; c++)
                {
                    // A gap in each row, a different one each, to weave through.
                    if (c == (r * 2 + 1) % 6) continue;
                    float across = 40f + c * 4.2f;
                    float x = side > 0f ? across : -rows[r];
                    float z = side > 0f ? rows[r] : -across;
                    int height = 1 + (r + c) % 3;
                    for (int level = 0; level < height; level++) Cube(x, z, side > 0f ? 90f : 0f, level, random);
                }
        }

        // North: wrecks parked askew down the avenue, a slalom.
        void WreckSlalom()
        {
            var random = new System.Random(5);
            foreach (var (x, z, yaw) in new[] { (-15f, 44f, 35f), (0f, 47f, -40f), (15f, 44f, 30f), (-8f, 57f, -25f), (8f, 57f, 40f) })
                ArenaKit.Box(arenaRoot, "Wreck", At(x, z, 0.7f), new Vector3(2f, 1.4f, 4.4f), CubeColors[random.Next(CubeColors.Length)],
                    Quaternion.Euler(0f, yaw, 0f), art: "ScrapHulk");
        }

        // South: the scrap handler, its magnet swinging from the end of its stick (looks only: the drops are the hazard's).
        void ScrapHandler()
        {
            const float x = 0f, z = -56f;
            var body = ArenaKit.Box(arenaRoot, "Handler", At(x, z, 6f), new Vector3(10f, 12f, 4f), Hazard, art: "ScrapHandler");
            // The collider only round its tracks and body (the boom stands over the lane).
            var box = body.GetComponent<BoxCollider>();
            if (box)
            {
                box.center = new Vector3(0f, -0.3f, 0f);
                box.size = new Vector3(0.6f, 0.4f, 1f);
            }
            var pivot = new GameObject("MagnetPivot").transform;
            pivot.SetParent(arenaRoot, false);
            pivot.position = At(x - 5f, z, 6.2f);
            var chain = ArenaKit.Box(pivot, "Chain", pivot.position + Vector3.down * 1.4f, new Vector3(0.12f, 2.8f, 0.12f), HazardDark, collider: false);
            var magnet = ArenaKit.Box(pivot, "Magnet", pivot.position + Vector3.down * 3.4f, new Vector3(2.6f, 1.2f, 2.6f), ScrapGrey,
                collider: false, art: "ScrapMagnet");
            pivot.gameObject.AddComponent<CarParty.Fx.DriftWave>().Configure(Vector3.right, 7f, 4.2f, 0f);
            // A crushed car stuck to it.
            ArenaKit.Box(pivot, "Held car", pivot.position + Vector3.down * 4.7f, new Vector3(2.2f, 1.4f, 4f), CubeColors[0], collider: false, art: CubeKeys[0]);
        }

        // East: a deck of crushed cars two high, a ramp up each end, along the avenue (over it, or round it).
        void CubeDeck()
        {
            var random = new System.Random(19);
            const float x = 50f, half = 9f, top = 2.8f;
            for (int level = 0; level < 2; level++)
                for (int i = 0; i < 4; i++)
                    for (int j = 0; j < 5; j++)
                        Cube(x - 3.3f + i * 2.2f, -8f + j * 4f, 0f, level, random);
            Ramp(At(x, 26f), At(x, half + 1f, top), 8.4f, DarkConcrete, "BombRamp");
            Ramp(At(x, -26f), At(x, -half - 1f, top), 8.4f, DarkConcrete, "BombRamp");
        }

        // South-east: tyre mountains, loose tyres round them.
        void TyreMountains()
        {
            foreach (var (x, z, d) in new[] { (44f, -46f, 8f), (57f, -58f, 7f), (59f, -40f, 6f) })
                ArenaKit.Cylinder(arenaRoot, "Tyre pile", At(x, z, 1.6f), d, 3.2f, HazardDark, collider: true, art: "ScrapTyrePile");
            foreach (var (x, z, n) in new[] { (36f, -56f, 3), (48f, -32f, 2), (62f, -50f, 4) })
                for (int k = 0; k < n; k++)
                    ArenaKit.Cylinder(arenaRoot, "Tyres", At(x, z, 0.3f + k * 0.6f), 2.2f, 0.6f, HazardDark, collider: true, art: "BombTyre");
        }

        // Where the magnet drops its blocks: the open ground (the rings, the lanes, the avenues' mouths).
        static readonly Vector2[] ScrapDropSpots =
        {
            new(0f, 26f), new(18f, 18f), new(26f, 0f), new(18f, -18f), new(0f, -26f), new(-18f, -18f), new(-26f, 0f), new(-18f, 18f),
            new(0f, 36f), new(-24f, -36f), new(30f, -24f), new(-34f, 6f), new(-30f, -16f),
            new(30f, 65f), new(-30f, 65f), new(30f, -65f), new(-30f, -65f), new(65f, 32f), new(-65f, 30f), new(65f, -30f), new(-65f, -30f),
        };

        IEnumerable<Vector3> ScrapyardNav()
        {
            for (int k = 0; k < 8; k++)
            {
                Vector3 p = Quaternion.Euler(0f, k * 45f + 22.5f, 0f) * Vector3.forward * 26f;
                yield return At(p.x, p.z, 0.5f);
            }
            foreach (var (x, z) in new[]
                     {
                         (65f, 65f), (65f, -65f), (-65f, 65f), (-65f, -65f), (65f, 0f), (-65f, 0f), (0f, 65f), (0f, -65f),
                         (65f, 30f), (65f, -30f), (-65f, 30f), (-65f, -30f), (30f, 65f), (-30f, 65f), (30f, -65f), (-30f, -65f),
                         // the avenues
                         (0f, 36f), (-8f, 51f), (8f, 51f), (0f, 61f), (-20f, -44f), (20f, -44f), (12f, -64f), (-12f, -64f),
                         (38f, 0f), (61f, 0f), (50f, 18f), (50f, -18f), (-36f, 0f), (-56f, 0f), (-54f, 18f), (-34f, -18f),
                         // the mazes' lanes
                         (38f, 46f), (64f, 46f), (38f, 54f), (64f, 54f), (-46f, -38f), (-54f, -38f), (-46f, -64f), (-54f, -64f),
                         // the workshop and the tyre corner
                         (-46f, 38f), (-46f, 52f), (-36f, 46f), (-59f, 46f), (40f, -38f), (52f, -50f), (36f, -64f),
                     })
                yield return At(x, z, 0.5f);
            // On top of the deck of cars.
            yield return At(50f, 0f, 3.3f);
        }

        // ================= The quarry =================

        const float BenchTop = 3f, BenchFace = 52f;

        void BuildQuarry()
        {
            arenaRoot = ArenaKit.Root("BombQuarry");
            ArenaKit.Box(arenaRoot, "Floor", At(0f, 0f, -0.5f), new Vector3(Half * 2f + 4f, 1f, Half * 2f + 4f), Limestone, art: "QuarryFloor");
            PieceWalls("QuarryCliff", 2f, 8f, Limestone);
            Bench();
            CrusherPlant();
            Fleet();
            foreach (var (x, z, d) in new[] { (-50f, -8f, 6f), (-58f, 16f, 5f), (-48f, -44f, 6f), (-58f, -58f, 5f), (56f, -56f, 5f) })
                ArenaKit.Cylinder(arenaRoot, "Rock pile", At(x, z, 1.25f), d, 2.5f, Limestone, collider: true, art: "QuarryRocks");
            ArenaKit.Cylinder(arenaRoot, "Gravel heap", At(-56f, -20f, 2.5f), 8f, 5f, Limestone, collider: true, art: "QuarryGravelPile");
            Floodlights();
            foreach (var r in arenaRoot.GetComponentsInChildren<Renderer>())
                if (r.bounds.size.y < 0.2f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Along the north side a bench three metres up, its face rock, a ramp up to it at each end, the explosives store on it.
        void Bench()
        {
            float depth = Half - BenchFace;
            ArenaKit.Box(arenaRoot, "Bench", At(0f, BenchFace + depth * 0.5f, BenchTop * 0.5f), new Vector3(Half * 2f, BenchTop, depth), Limestone).
                GetComponent<Renderer>().enabled = false;
            for (int k = 0; k < 9; k++)
                ArenaKit.Box(arenaRoot, "Bench top", At(-64f + k * 16f, BenchFace + depth * 0.5f, BenchTop - 0.24f), new Vector3(16f, 0.5f, depth),
                    Limestone, collider: false, art: "QuarryBenchTop");
            for (int k = 0; k < 14; k++)
                ArenaKit.Box(arenaRoot, "Bench face", At(-65f + k * 10f, BenchFace - 0.9f, BenchTop * 0.5f + 0.1f), new Vector3(2f, 3.2f, 10.05f),
                    Limestone, Quaternion.Euler(0f, 90f, 0f), collider: false, art: "QuarryLedge");
            foreach (float x in new[] { -44f, 44f })
                Ramp(At(x, BenchFace - 17f), At(x, BenchFace + 0.5f, BenchTop), 8f, Limestone, "QuarryRamp");
            ArenaKit.Label(arenaRoot, "QuarrySign", At(0f, BenchFace - 2.1f, BenchTop + 0.4f), Quaternion.identity, "TAŞ OCAĞI", 0.9f, Hazard);

            // The explosives store: a low concrete bunker, its door to the pit, crates of explosives round it.
            ArenaKit.Box(arenaRoot, "Magazine", At(-6f, 63f, BenchTop + 1.6f), new Vector3(12f, 3.2f, 8f), DarkConcrete);
            ArenaKit.Box(arenaRoot, "MagazineRoof", At(-6f, 63f, BenchTop + 3.35f), new Vector3(12.6f, 0.3f, 8.6f), Concrete, collider: false);
            ArenaKit.Box(arenaRoot, "MagazineDoor", At(-6f, 58.95f, BenchTop + 1.2f), new Vector3(2.4f, 2.4f, 0.12f), new Color(0.62f, 0.18f, 0.14f), collider: false);
            ArenaKit.Label(arenaRoot, "MagazineSign", At(-6f, 58.85f, BenchTop + 2.75f), Quaternion.identity, "PATLAYICI", 0.4f, Hazard);
            foreach (var (x, z, n) in new[] { (4f, 58f, 3), (6f, 61f, 2), (-17f, 59f, 4), (-15f, 62f, 2) })
                for (int k = 0; k < n; k++)
                    ArenaKit.Box(arenaRoot, "Explosives", At(x + (k % 2) * 1.3f, z, BenchTop + 0.5f + (k / 2) * 1f), new Vector3(1.2f, 1f, 1.2f),
                        new Color(0.72f, 0.16f, 0.13f), art: "QuarryTNT");
        }

        // The crusher on its legs in the middle (drive under it), its conveyor out east on trestles to a gravel heap.
        void CrusherPlant()
        {
            ArenaKit.Box(arenaRoot, "Crusher", At(0f, 0f, 5f), new Vector3(10f, 10f, 10f), Hazard, collider: false, art: "QuarryCrusher");
            foreach (float sx in new[] { -3.6f, 3.6f })
                foreach (float sz in new[] { -3.6f, 3.6f })
                    ArenaKit.Box(arenaRoot, "CrusherLeg", At(sx, sz, 2.6f), new Vector3(1f, 5.2f, 1f), Steel).GetComponent<Renderer>().enabled = false;
            // Its body under the hopper hangs low: a block to steer round under the deck.
            ArenaKit.Box(arenaRoot, "CrusherBody", At(0f, 0f, 3.8f), new Vector3(3.2f, 2.8f, 3.2f), Steel).GetComponent<Renderer>().enabled = false;
            for (int k = 0; k < 5; k++)
                ArenaKit.Box(arenaRoot, "Conveyor", At(10f + k * 10f, 0f, 7.2f), new Vector3(2.2f, 1.2f, 10.05f), Steel,
                    Quaternion.Euler(0f, 90f, 0f), collider: false, art: "QuarryConveyor");
            foreach (float x in new[] { 16f, 38f, 52f })
                ArenaKit.Box(arenaRoot, "Trestle", At(x, 0f, 3.6f), new Vector3(2.4f, 7.2f, 1.2f), Steel, Quaternion.Euler(0f, 90f, 0f), art: "QuarryTrestle");
            ArenaKit.Cylinder(arenaRoot, "Gravel heap", At(56f, 0f, 2.5f), 10f, 5f, Limestone, collider: true, art: "QuarryGravelPile");
        }

        // South: two haul trucks parked, an excavator digging at the face.
        void Fleet()
        {
            ArenaKit.Box(arenaRoot, "Haul truck", At(-22f, -50f, 2.6f), new Vector3(5f, 5.2f, 10f), Hazard, Quaternion.Euler(0f, 20f, 0f), art: "QuarryTruck");
            ArenaKit.Box(arenaRoot, "Haul truck", At(16f, -55f, 2.6f), new Vector3(5f, 5.2f, 10f), Hazard, Quaternion.Euler(0f, -100f, 0f), art: "QuarryTruck");
            ArenaKit.Box(arenaRoot, "Excavator", At(44f, -50f, 2.5f), new Vector3(4.5f, 5f, 9f), Hazard, Quaternion.Euler(0f, 150f, 0f), art: "QuarryExcavator");
        }

        // The boulders: off the face at one end of an open lane, rolling to the other (either way along it).
        readonly HazardClock boulders = new(new Vector2(10f, 18f));
        static readonly (Vector2 a, Vector2 b)[] BoulderLanes =
        {
            (new(-62f, -64f), new(62f, -64f)), (new(-64f, -60f), new(-64f, 44f)), (new(64f, -56f), new(64f, 44f)),
            (new(-62f, -30f), new(62f, -30f)), (new(-62f, 30f), new(62f, 30f)), (new(-30f, -62f), new(-30f, 44f)),
            (new(30f, -40f), new(30f, 44f)),
        };
        const float BoulderSize = 3.4f, BoulderSpeed = 13f;

        void TickQuarryHazards()
        {
            if (!boulders.Due) return;
            var (a, b) = BoulderLanes[Random.Range(0, BoulderLanes.Length)];
            if (Random.value < 0.5f) (a, b) = (b, a);
            Vector3 from = At(a.x, a.y), to = At(b.x, b.y);
            boulders.Start(new ArenaHazard
            {
                Kind = ArenaHazard.Boulder, Warn = 2.5f, Duration = Vector3.Distance(from, to) / BoulderSpeed, A = from, B = to, Size = BoulderSize,
            });
        }

        IEnumerable<Vector3> QuarryNav()
        {
            for (int k = 0; k < 8; k++)
            {
                Vector3 p = Quaternion.Euler(0f, k * 45f + 22.5f, 0f) * Vector3.forward * 26f;
                yield return At(p.x, p.z, 0.5f);
            }
            foreach (var (x, z) in new[]
                     {
                         (65f, -65f), (-65f, -65f), (65f, 0f), (-65f, 0f), (0f, -65f), (65f, 30f), (65f, -30f), (-65f, 30f), (-65f, -30f),
                         (30f, -65f), (-30f, -65f), (64f, 45f), (-64f, 45f), (0f, 44f), (22f, 44f), (-22f, 44f),
                         // under the crusher and along the conveyor
                         (0f, -5.5f), (0f, 5.5f), (27f, 4f), (27f, -4f), (45f, 5f), (45f, -5f),
                         // round the fleet and the piles
                         (0f, -46f), (32f, -42f), (-36f, -40f), (-40f, -20f), (-44f, 6f), (52f, -28f), (48f, 18f),
                         // the ramps' feet
                         (-44f, 32f), (44f, 32f),
                     })
                yield return At(x, z, 0.5f);
            // Up the ramps and along the bench.
            foreach (float x in new[] { -44f, 44f }) yield return At(x, BenchFace - 8f, BenchTop * 0.5f + 0.5f);
            foreach (float x in new[] { -60f, -44f, -24f, 14f, 30f, 44f, 60f }) yield return At(x, BenchFace + 4f, BenchTop + 0.5f);
        }
    }
}

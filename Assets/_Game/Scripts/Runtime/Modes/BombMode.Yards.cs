using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The scrapyard (two round lots joined by a neck, a hill in the west one) and the quarry (an uneven pit in three steps),
    /// on their modelled lands (BombMode.Arena.Land.cs). The outlines' numbers are those of ArtSource/Maps/_build/BombLands.py.
    /// </summary>
    public partial class BombMode
    {
        static readonly Color Limestone = new(0.78f, 0.75f, 0.68f);
        static readonly Color ScrapGrey = new(0.52f, 0.54f, 0.56f);
        static readonly string[] CubeKeys = { "ScrapCubeRed", "ScrapCubeBlue", "ScrapCubeGreen", "ScrapCubeWhite", "ScrapCubeYellow" };
        static readonly Color[] CubeColors =
        {
            new(0.69f, 0.23f, 0.18f), new(0.18f, 0.37f, 0.62f), new(0.24f, 0.48f, 0.29f), new(0.85f, 0.85f, 0.82f), new(0.85f, 0.7f, 0.19f),
        };

        static readonly Vector2 LotA = new(-38f, 6f), LotB = new(38f, -6f);
        const float LotARadius = 36f, LotBRadius = 38f, HillHeight = 3.4f, DeckTop = 2.78f;

        Vector3 InLot(Vector2 lot, float bearing, float radius, float y = 0f) => At(lot.x, lot.y) + Polar(bearing, radius, y);

        void BuildScrapyard()
        {
            arenaRoot = ArenaKit.Root("BombScrapyard");
            Land("Scrapyard", Color.white);

            // the crusher stands in the neck: a way past on either side
            ArenaKit.Box(arenaRoot, "Crusher", At(0f, 0f, 2.5f), new Vector3(12f, 5f, 6f), ScrapGrey, Quaternion.Euler(0f, 9f, 0f), art: "ScrapCrusher");
            Barrels(-1f, 14.5f, 3);
            Barrels(1f, -14.5f, 3);

            ScrapHandler(LotA.x, LotA.y, HillHeight);
            foreach (float s in new[] { -1f, 1f })
                Ramp(At(LotB.x, LotB.y + s * 26f), At(LotB.x, LotB.y + s * 10f, DeckTop), 8.4f, DarkConcrete, "BombRamp");

            // the east lot: wrecks on one side of the deck, tyres on the other
            var random = new System.Random(5);
            foreach (var (x, z, yaw) in new[] { (-14f, 14f, 35f), (-20f, 2f, -30f), (-13f, -9f, 25f), (-17f, -20f, -55f) })
                ArenaKit.Box(arenaRoot, "Wreck", At(LotB.x + x, LotB.y + z, 0.7f), new Vector3(2f, 1.4f, 4.4f), CubeColors[random.Next(CubeColors.Length)],
                    Quaternion.Euler(0f, yaw, 0f), art: "ScrapHulk");
            foreach (var (x, z, d) in new[] { (17f, 11f, 8f), (19f, -12f, 7f) })
                ArenaKit.Cylinder(arenaRoot, "Tyre pile", At(LotB.x + x, LotB.y + z, 1.6f), d, 3.2f, HazardDark, collider: true, art: "ScrapTyrePile");
            foreach (var (x, z, n) in new[] { (12f, 1f, 3), (22f, 0f, 2), (11f, -19f, 4) })
                for (int k = 0; k < n; k++)
                    ArenaKit.Cylinder(arenaRoot, "Tyres", At(LotB.x + x, LotB.y + z, 0.3f + k * 0.6f), 2.2f, 0.6f, HazardDark, collider: true, art: "BombTyre");
            FlatThingsThrowNoShade();
            Air(new Vector3(27f, 128f, 0f), new Color(1f, 0.86f, 0.68f), 1.6f, new Color(0.93f, 0.76f, 0.56f), 0.0035f, new Color(0.62f, 0.68f, 0.78f),
                new Color(0.6f, 0.62f, 0.72f), new Color(0.72f, 0.58f, 0.46f), new Color(0.36f, 0.29f, 0.24f), SkyStyle.GoldenHour);
        }

        // the magnet's crane on top of the hill, a car swinging from it
        void ScrapHandler(float x, float z, float foot)
        {
            var body = ArenaKit.Box(arenaRoot, "Handler", At(x, z, foot + 6f), new Vector3(10f, 12f, 4f), Hazard, art: "ScrapHandler");
            var box = body.GetComponent<BoxCollider>();
            if (box)
            {
                box.center = new Vector3(0f, -0.3f, 0f);
                box.size = new Vector3(0.6f, 0.4f, 1f);
            }
            var pivot = new GameObject("MagnetPivot").transform;
            pivot.SetParent(arenaRoot, false);
            pivot.position = At(x - 5f, z, foot + 8.2f);
            ArenaKit.Box(pivot, "Chain", pivot.position + Vector3.down * 1.4f, new Vector3(0.2f, 2.8f, 0.2f), HazardDark, collider: false);
            ArenaKit.Box(pivot, "Magnet", pivot.position + Vector3.down * 3.4f, new Vector3(2.6f, 1.2f, 2.6f), ScrapGrey,
                collider: false, art: "ScrapMagnet");
            pivot.gameObject.AddComponent<DriftWave>().Configure(Vector3.right, 9f, 4.2f, 0f);
            ArenaKit.Box(pivot, "Held car", pivot.position + Vector3.down * 4.7f, new Vector3(2.2f, 1.4f, 4f), CubeColors[0], collider: false, art: CubeKeys[0]);
        }

        // turn about, one in each lot
        Pose ScrapSpawnPose(int slot)
        {
            int i = Mathf.Abs(slot);
            bool west = i % 2 == 0;
            int k = i / 2;
            float bearing = (k % 8) * 45f + (k / 8) * 22.5f + (west ? 0f : 22.5f);
            Vector3 at = InLot(west ? LotA : LotB, bearing, west ? 21.8f : 30.5f, 0.6f);
            return new Pose(at, Quaternion.Euler(0f, bearing + 90f, 0f));
        }

        static readonly Vector2[] ScrapDropSpots =
        {
            new(-38f, 28f), new(-38f, -16f), new(-60f, 6f), new(-17f, 9f), new(-54f, 21f), new(-54f, -9f), new(-24f, 25f), new(-22f, -11f),
            new(0f, 9f), new(0f, -9.5f), new(17f, 4f), new(38f, 25f), new(38f, -37f), new(68f, -6f), new(58f, 15f), new(58f, -28f), new(17f, -26f), new(13f, -6f),
        };

        IEnumerable<Vector3> ScrapyardNav()
        {
            for (int k = 0; k < 12; k++)
            {
                yield return InLot(LotA, k * 30f, 21.5f, 0.5f);
                yield return InLot(LotA, k * 30f, 32.5f, 0.5f);
                yield return InLot(LotB, k * 30f, 30.5f, 0.5f);
            }
            for (int k = 0; k < 6; k++)
            {
                yield return InLot(LotA, k * 60f, 13f, 2f);
                yield return InLot(LotA, k * 60f, 6.6f, HillHeight + 0.5f);
            }
            foreach (var (x, z) in new[] { (-8f, 10f), (8f, 9f), (-8f, -9f), (8f, -10f), (0f, 9.5f), (0f, -9.5f), (28f, 6f), (28f, -14f), (48f, 2f), (48f, -14f), (25f, 4f), (56f, -5f) })
                yield return At(x, z, 0.5f);
            foreach (float s in new[] { -1f, 1f })
            {
                yield return At(LotB.x, LotB.y + s * 18f, DeckTop * 0.5f + 0.5f);
                yield return At(LotB.x, LotB.y + s * 8f, DeckTop + 0.5f);
            }
        }

        // ------------------------------------------------------------------ the quarry

        const float PitStep = 4f;

        static readonly (float radius, float seed)[] PitRings = { (36f, 0f), (54f, 0.25f), (71f, 0.45f) };

        /// <summary>How far from the middle a step's foot is at a bearing: 0 the floor's edge, 1 the first bench's, 2 the last wall.</summary>
        static float PitRadius(float bearing, int ring)
        {
            float a = bearing * Mathf.Deg2Rad;
            var (radius, seed) = PitRings[ring];
            return radius * (1f + 0.085f * Mathf.Sin(2f * a + 1f + seed) + 0.05f * Mathf.Sin(3f * a + 2.1f + seed) + 0.025f * Mathf.Sin(7f * a + seed * 3f));
        }

        void BuildQuarry()
        {
            arenaRoot = ArenaKit.Root("BombQuarry");
            Land("Quarry", Color.white);
            CrusherPlant();
            Fleet();
            Magazine();
            FlatThingsThrowNoShade();
            Air(new Vector3(56f, 35f, 0f), new Color(1f, 0.97f, 0.9f), 1.65f, new Color(0.8f, 0.87f, 0.93f), 0.0014f, new Color(0.3f, 0.56f, 0.92f),
                new Color(0.55f, 0.7f, 0.92f), new Color(0.72f, 0.69f, 0.62f), new Color(0.42f, 0.39f, 0.34f), SkyStyle.Day);
        }

        // on a bench, its back to the wall behind
        Vector3 OnBench(int bench, float bearing, float fromWall) =>
            center + Polar(bearing, PitRadius(bearing, bench) - fromWall, PitStep * bench);

        void Magazine()
        {
            const float bearing = 350f;
            var turn = Quaternion.Euler(0f, bearing, 0f);
            Vector3 foot = OnBench(2, bearing, 5.5f);
            ArenaKit.Box(arenaRoot, "Magazine", foot + Vector3.up * 1.6f, new Vector3(12f, 3.2f, 7f), DarkConcrete, turn);
            ArenaKit.Box(arenaRoot, "MagazineRoof", foot + Vector3.up * 3.35f, new Vector3(12.6f, 0.3f, 7.6f), Concrete, turn, collider: false);
            ArenaKit.Box(arenaRoot, "MagazineDoor", foot + turn * new Vector3(0f, 1.2f, -3.55f), new Vector3(2.4f, 2.4f, 0.12f), new Color(0.62f, 0.18f, 0.14f), turn, collider: false);
            foreach (var (x, z, n) in new[] { (9f, 1f, 4), (11.5f, 3f, 2), (-9f, 2f, 4), (-11f, 0f, 2) })
                for (int k = 0; k < n; k++)
                    ArenaKit.Box(arenaRoot, "Explosives", foot + turn * new Vector3(x + (k % 2) * 1.3f, 0.5f + (k / 2) * 1f, z), new Vector3(1.2f, 1f, 1.2f),
                        new Color(0.72f, 0.16f, 0.13f), turn, art: "QuarryTNT");
        }

        void CrusherPlant()
        {
            ArenaKit.Box(arenaRoot, "Crusher", At(0f, 0f, 5f), new Vector3(10f, 10f, 10f), Hazard, collider: false, art: "QuarryCrusher");
            foreach (float sx in new[] { -3.6f, 3.6f })
                foreach (float sz in new[] { -3.6f, 3.6f })
                    ArenaKit.Box(arenaRoot, "CrusherLeg", At(sx, sz, 2.6f), new Vector3(1f, 5.2f, 1f), Steel).GetComponent<Renderer>().enabled = false;
            ArenaKit.Box(arenaRoot, "CrusherBody", At(0f, 0f, 3.8f), new Vector3(3.2f, 2.8f, 3.2f), Steel).GetComponent<Renderer>().enabled = false;
            ArenaKit.Cylinder(arenaRoot, "Gravel heap", OnBench(1, 78f, 3.6f) + Vector3.up * 1.5f, 6f, 3f, Limestone, collider: true, art: "QuarryGravelPile");
            ArenaKit.Cylinder(arenaRoot, "Gravel heap", OnBench(2, 78f, 3.6f) + Vector3.up * 1.5f, 6f, 3f, Limestone, collider: true, art: "QuarryGravelPile");
            // the belt carries stone up to the silo
            var random = new System.Random(3);
            for (int k = 0; k < 9; k++)
            {
                float size = 0.7f + (float)random.NextDouble() * 0.5f;
                var stone = ArenaKit.Box(arenaRoot, "Belt stone", At(4f, 0f, 7f), new Vector3(size * 1.3f, size, size), Limestone,
                    Quaternion.Euler(0f, k * 47f, 8f), collider: false);
                stone.AddComponent<BeltStone>().Configure(At(4f, 0f, 7.25f + size * 0.5f), At(60.5f, 0f, 15.15f + size * 0.5f), k / 9f, 16f);
            }
        }

        void Fleet()
        {
            foreach (var (bench, bearing, out_, yaw, key) in new[]
                     {
                         (1, 128f, 4f, 8f, "QuarryTruck"), (1, 338f, 4f, -10f, "QuarryTruck"), (2, 215f, 5f, 24f, "QuarryExcavator"), (2, 30f, 5f, 170f, "QuarryTruck"),
                     })
            {
                bool digger = key == "QuarryExcavator";
                ArenaKit.Box(arenaRoot, digger ? "Excavator" : "Haul truck", OnBench(bench, bearing, out_) + Vector3.up * (digger ? 2.5f : 2.6f),
                    digger ? new Vector3(4.5f, 5f, 9f) : new Vector3(5f, 5.2f, 10f), Hazard, Quaternion.Euler(0f, bearing + 90f + yaw, 0f), art: key);
            }
        }

        // straight over the pit's floor, past the mill on either side
        readonly HazardClock boulders = new(new Vector2(10f, 18f));
        const float BoulderSize = 3.4f, BoulderSpeed = 13f;

        void TickQuarryHazards()
        {
            if (!boulders.Due) return;
            float bearing = Random.Range(0, 8) * 45f;
            var turn = Quaternion.Euler(0f, bearing, 0f);
            float side = Random.value < 0.5f ? -13f : 13f, half = 25f;
            Vector3 from = center + turn * new Vector3(side, 0f, -half), to = center + turn * new Vector3(side, 0f, half);
            boulders.Start(new ArenaHazard
            {
                Kind = ArenaHazard.Boulder, Warn = 2.5f, Duration = Vector3.Distance(from, to) / BoulderSpeed, A = from, B = to, Size = BoulderSize,
            });
        }

        IEnumerable<Vector3> QuarryNav()
        {
            for (int k = 0; k < 12; k++)
            {
                float b = k * 30f;
                yield return center + Polar(b, 25.5f, 0.5f);
                yield return center + Polar(b + 15f, 11f, 0.5f);
            }
            for (int k = 0; k < 24; k++)
            {
                float b = k * 15f + 5f;
                // beside a slope only the outer half is bench
                yield return center + Polar(b, PitRadius(b, 0) + (b % 180f is > 15f and < 70f ? 12.5f : 7f), PitStep + 0.5f);
                yield return center + Polar(b, PitRadius(b, 1) + (b % 180f is > 101f and < 146f ? 12.5f : 7f), PitStep * 2f + 0.5f);
            }
            // the four slopes, foot to top along their middle
            foreach (var (from, to, ring) in new[] { (20f, 66f, 0), (200f, 246f, 0), (106f, 142f, 1), (286f, 322f, 1) })
                foreach (float t in new[] { -0.12f, 0.08f, 0.35f, 0.65f, 0.95f, 1.1f })
                {
                    float b = Mathf.LerpUnclamped(from, to, t);
                    yield return center + Polar(b, PitRadius(b, ring) + (t < 0f ? -3f : 4.6f), PitStep * (ring + Mathf.Clamp01(t)) + 0.6f);
                }
        }
    }

    /// <summary>A stone going up a belt over and over.</summary>
    public class BeltStone : MonoBehaviour
    {
        Vector3 from, to;
        float phase, seconds = 16f;

        public void Configure(Vector3 from, Vector3 to, float phase, float seconds)
        {
            this.from = from;
            this.to = to;
            this.phase = phase;
            this.seconds = seconds;
            Update();
        }

        void Update() => transform.position = Vector3.Lerp(from, to, Mathf.Repeat(PortClock.Now / seconds + phase, 1f));
    }
}

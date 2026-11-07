using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The flag's "Orman Kampı": a misty morning in a pine camp cut in two by a river gully, 10 m wide and 3 m deep, that
    /// runs across the middle along Z from a waterfall in the north to a grated cave in the south. Three log bridges cross
    /// it (a wide gated one in the centre, a narrow one on each flank); each bank has two plank ramps down into the gully,
    /// and the shallow river (25 cm) is driven through, under the bridges too. Mirror-symmetric about x = 0.
    /// <para>
    /// Heights over the field's top (y 0): shelf -3, channel bed -3.3, water -3.05 (5 cm below the shelf's lip), deck +0.12.
    /// The ramps are 7 m wide notches cut 10 m into the bank at |z| 11.5 .. 18.5, between the bridges, so every part of the
    /// gully has a way out; the rock ends close the two pockets behind the flank bridges.
    /// </para>
    /// </summary>
    public partial class CaptureTheFlagMode
    {
        const float RiverLip = 5f;              // half the gully's width
        const float RiverShelf = -3f, RiverBed = -3.3f, RiverWaterLevel = -3.05f;
        const float RiverChannel = 2f;          // half the channel's flat bed; the shingle slopes up from there to the shelf
        const float RiverSlopeEnd = 4.5f;
        const float RiverRampIn = 11.5f, RiverRampOut = 18.5f, RiverRampLength = 10f;
        const float RiverRockFace = 28.5f;      // the rock ends fill the gully beyond this |z|
        const float RiverBridgeHalf = 7f;       // the bridges reach this |x|, on the banks
        const float RiverDeckTop = 0.12f;
        const float RiverWideHalf = 6f, RiverNarrowHalf = 2.5f, RiverNarrowZ = 25f;
        const float RiverPile = 3.6f;           // |x| of the bridges' piers

        void BuildForestRiver()
        {
            root = ArenaKit.Root("FlagArena_ForestRiver");
            var floor = new Color(0.43f, 0.66f, 0.29f);
            var wood = new Color(0.55f, 0.4f, 0.25f);
            var wall = new Color(0.42f, 0.29f, 0.18f);
            var block = new Color(0.55f, 0.52f, 0.47f);
            var rock = new Color(0.5f, 0.47f, 0.42f);

            foreach (float s in new[] { -1f, 1f })
            {
                // The banks. Their colliders are 4 m deep: their sides are the gully's and the notches' walls.
                Solid("Bank", At(s * 42.5f, -2f, 0f), new Vector3(55f, 4f, size.y));
                float lipX = s * (RiverLip + RiverRampLength * 0.5f);
                float northLength = size.y * 0.5f - RiverRampOut;
                Solid("Bank", At(lipX, -2f, RiverRampOut + northLength * 0.5f), new Vector3(RiverRampLength, 4f, northLength));
                Solid("Bank", At(lipX, -2f, -RiverRampOut - northLength * 0.5f), new Vector3(RiverRampLength, 4f, northLength));
                Solid("Bank", At(lipX, -2f, 0f), new Vector3(RiverRampLength, 4f, RiverRampIn * 2f));
                ArenaKit.Box(root, "BankArt", At(s * 37.5f, -0.5f, 0f), new Vector3(65f, 1f, size.y), floor, s > 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f),
                    collider: false, art: "CtfForestRiverBank");

                // The gully's bed: the shingle slope and the shelf (the flat channel between them comes once, below).
                TiltedSolid("Shingle", s * (RiverChannel + RiverSlopeEnd) * 0.5f, (RiverBed + RiverShelf) * 0.5f, s, RiverSlopeEnd - RiverChannel, RiverShelf - RiverBed, 0.8f, size.y, 0f);
                Solid("Shelf", At(s * (RiverSlopeEnd + RiverLip) * 0.5f, RiverShelf - 0.5f, 0f), new Vector3(RiverLip - RiverSlopeEnd, 1f, size.y));

                // Two ramps down from this bank; the art's high end (its model +Z) to the bank.
                foreach (float n in new[] { -1f, 1f })
                {
                    float middleZ = n * (RiverRampIn + RiverRampOut) * 0.5f;
                    float middleX = s * (RiverLip + RiverRampLength * 0.5f);
                    TiltedSolid("Ramp", middleX, RiverShelf * 0.5f, s, RiverRampLength, -RiverShelf, 1.5f, RiverRampOut - RiverRampIn, middleZ, 0.5f);
                    ArenaKit.Box(root, "RampArt", At(middleX, -1.485f, middleZ), new Vector3(8f, 3.27f, 10.03f), wood, Quaternion.Euler(0f, s * 90f, 0f),
                        collider: false, art: "CtfForestRiverRamp");
                }

                // The bridge ends sloping down onto this bank, and the piers in the gully under each bridge.
                foreach (var (z, half) in new[] { (0f, RiverWideHalf), (RiverNarrowZ, RiverNarrowHalf), (-RiverNarrowZ, RiverNarrowHalf) })
                {
                    float rise = RiverBridgeHalf - RiverLip;
                    TiltedSolid("Deck", s * (RiverLip + rise * 0.5f), RiverDeckTop * 0.5f, -s, rise, RiverDeckTop, 0.3f, half * 2f, z);
                    Solid("Pier", At(s * RiverPile, (RiverBed - 0.5f) * 0.5f, z), new Vector3(0.6f, -RiverBed - 0.5f, half * 2f));
                }

                // The rails along both sides of the bridges' decks.
                foreach (float n in new[] { -1f, 1f })
                {
                    Solid("Rail", At(0f, 0.5f, s * n * (RiverNarrowZ + n * (RiverNarrowHalf - 0.125f))), new Vector3(RiverBridgeHalf * 2f, 1.4f, 0.25f));
                }
                Solid("Rail", At(0f, 0.5f, s * (RiverWideHalf - 0.25f)), new Vector3(RiverBridgeHalf * 2f, 1.4f, 0.5f));
            }

            // The flat of the channel, the decks over the river, the rock at either end of the gully.
            Solid("Channel", At(0f, RiverBed - 0.5f, 0f), new Vector3(RiverChannel * 2f, 1f, size.y));
            foreach (var (z, half) in new[] { (0f, RiverWideHalf), (RiverNarrowZ, RiverNarrowHalf), (-RiverNarrowZ, RiverNarrowHalf) })
                Solid("Deck", At(0f, (RiverDeckTop - 0.5f) * 0.5f, z), new Vector3(RiverLip * 2f, RiverDeckTop + 0.5f, half * 2f));
            float rockLength = size.y * 0.5f - RiverRockFace;
            foreach (float n in new[] { -1f, 1f })
                Solid("Rock", At(0f, 0.35f, n * (RiverRockFace + rockLength * 0.5f)), new Vector3(10.4f, 7.3f, rockLength));

            // The art of the gully and its river.
            ArenaKit.Box(root, "GullyArt", At(0f, -1.6f, 0f), new Vector3(10.4f, 3.4f, 58f), rock, collider: false, art: "CtfForestRiverGully");
            ArenaKit.Box(root, "Water", At(0f, RiverWaterLevel + 0.015f, 0f), new Vector3(8.6f, 0.03f, 58f), new Color(0.47f, 0.76f, 0.91f), collider: false, art: "CtfForestRiverWater");
            ArenaKit.Box(root, "Falls", At(0f, 1f, 33f), new Vector3(11f, 8.6f, 9.52f), rock, collider: false, art: "CtfForestRiverFalls");
            ArenaKit.Box(root, "Cave", At(0f, 1f, -33.25f), new Vector3(11f, 8.6f, 9.7f), rock, collider: false, art: "CtfForestRiverCave");
            // The models run along their Z, which this turn lays along X: their red-pennant end (model -Z) to the red base.
            var acrossRiver = Quaternion.Euler(0f, 90f, 0f);
            ArenaKit.Box(root, "BridgeWide", At(0f, 1.15f, 0f), new Vector3(12f, 8.9f, 14f), wood, acrossRiver, collider: false, art: "CtfForestRiverBridgeWide");
            foreach (float n in new[] { -1f, 1f })
                ArenaKit.Box(root, "BridgeNarrow", At(0f, -0.05f, n * RiverNarrowZ), new Vector3(5f, 6.5f, 14f), wood, acrossRiver, collider: false, art: "CtfForestRiverBridgeNarrow");

            // The palisade, with the wall's own joints (each piece a hair slimmer in turn), and the invisible shell and lid over it.
            const float h = 3f;
            void WallRun(Vector3 middle, float length, bool alongX)
            {
                int pieces = Mathf.Max(1, Mathf.RoundToInt(length / 10f));
                float each = length / pieces;
                var turn = alongX ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
                Vector3 along = alongX ? Vector3.right : Vector3.forward;
                for (int i = 0; i < pieces; i++)
                {
                    float slim = i % 2 == 1 ? 0.02f : 0f;
                    ArenaKit.Box(root, "Wall", middle + along * ((i + 0.5f) * each - length * 0.5f) + Vector3.up * (h - slim) * 0.5f,
                        new Vector3(1f - slim, h - slim, each + 0.02f), wall, turn, art: "CtfForestWall");
                }
            }
            WallRun(At(0f, 0f, size.y * 0.5f), size.x + 2f, true);
            WallRun(At(0f, 0f, -size.y * 0.5f), size.x + 2f, true);
            WallRun(At(size.x * 0.5f, 0f, 0f), size.y - 1f, false);
            WallRun(At(-size.x * 0.5f, 0f, 0f), size.y - 1f, false);
            foreach (float s in new[] { -1f, 1f })
            {
                Solid("Shell", At(s * (size.x * 0.5f + 1.5f), 13f, 0f), new Vector3(2f, 26f, size.y + 6f));
                Solid("Shell", At(0f, 13f, s * (size.y * 0.5f + 1.5f)), new Vector3(size.x + 2f, 26f, 2f));
            }
            Solid("Lid", At(0f, 25.5f, 0f), new Vector3(size.x + 6f, 1f, size.y + 6f));

            // The cover in the pine belts, the same on both banks.
            foreach (float s in new[] { -1f, 1f })
            {
                ArenaKit.Box(root, "Middle", At(s * 24f, 1.44f, 0f), new Vector3(8f, 3f, 14f), block, art: "CtfForestMiddle");
                foreach (float n in new[] { -1f, 1f })
                {
                    ArenaKit.Box(root, "Flank", At(s * 28f, 1.44f, n * 24f), new Vector3(14f, 3f, 4f), block, art: "CtfForestFlankLong");
                    ArenaKit.Box(root, "Flank", At(s * 35f, 1.44f, n * 10.5f), new Vector3(4f, 3f, 10f), block, art: "CtfForestFlankShort");
                }
                foreach (var (x, z, k) in FieldPines)
                {
                    Prop("Pine", At(s * x, -0.06f, z), new Vector3(6f * k, 11f * k, 6f * k), new Color(0.2f, 0.36f, 0.16f), x * 37f + z * 11f, "CtfForestTree");
                    Solid("Trunk", At(s * x, 2f, z), new Vector3(0.9f * k, 4f, 0.9f * k));
                }
                // The team's camp behind its base: a tent and a fire in each corner.
                foreach (float n in new[] { -1f, 1f })
                {
                    ArenaKit.Box(root, "Tent", At(s * 62f, 1.47f, n * 24f), new Vector3(4f, 3f, 4f), new Color(0.85f, 0.78f, 0.55f), Quaternion.Euler(0f, s > 0f ? 90f : -90f, 0f), art: "CtfForestTent");
                    var fire = ArenaKit.Box(root, "Campfire", At(s * 57f, 0.57f, n * 28f), new Vector3(2f, 1.2f, 2f), new Color(0.5f, 0.4f, 0.3f), art: "CtfForestCampfire");
                    FxEmitters.SmokeColumn(root, fire.transform.position + Vector3.up * 0.4f, 0.35f);
                }
            }

            // The bases: the team's ring on the clearing.
            foreach (var team in new[] { RedTeam, BlueTeam })
            {
                Color c = team == RedTeam ? (Color)Red : Blue;
                ArenaKit.Cylinder(root, $"Base_{team}", BaseOf(team) + Vector3.up * 0.03f, captureRadius * 2f, 0.06f, c,
                    art: team == RedTeam ? "CtfBase_Red" : "CtfBase_Blue");
            }
            redVisual = FlagVisual(Red, "Flag_Red");
            blueVisual = FlagVisual(Blue, "Flag_Blue");

            ForestRiverWorld();
            ForestRiverLife();
        }

        // x, z (mirrored in x), size: the pines inside the field. Their canopies start over a car's roof, only the trunks stop it.
        static readonly (float x, float z, float k)[] FieldPines =
        {
            (26f, 13f, 1.05f), (26.5f, -13.5f, 0.95f), (16.5f, 21f, 1f), (17f, -21f, 1.1f), (18f, 31f, 1.1f), (19f, -32f, 0.95f),
            (29f, 31f, 1f), (30f, -30.5f, 1.1f), (39f, 33f, 0.95f), (40f, -33f, 1f), (43f, 22f, 1.1f), (43f, -23f, 1f),
            (49f, 30f, 1f), (50f, -31f, 1.05f), (61f, 33f, 1.1f), (61f, -33f, 1f), (40f, 0f, 1.15f),
        };

        static readonly float[] RiverSpawnLanes = { -19f, -3.5f, 3.5f, 19f };

        Vector3 At(float x, float y, float z) => center + new Vector3(x, y, z);

        // A collider and nothing to see.
        GameObject Solid(string name, Vector3 at, Vector3 boxSize)
        {
            var go = ArenaKit.Box(root, name, at, boxSize, Color.gray);
            go.GetComponent<Renderer>().enabled = false;
            return go;
        }

        // A box whose top is the slope from (x - s * run/2, y - rise/2) up to (x + s * run/2, y + rise/2), (x, y) the middle of
        // that top, s the side it rises toward. Past its low end it reaches on a little (extraLow) into what is there.
        void TiltedSolid(string name, float x, float y, float s, float run, float rise, float thick, float width, float z, float extraLow = 0f)
        {
            float a = Mathf.Atan2(rise, run);
            float length = Mathf.Sqrt(run * run + rise * rise);
            var up = new Vector2(-s * Mathf.Sin(a), Mathf.Cos(a));
            var along = new Vector2(s * Mathf.Cos(a), Mathf.Sin(a));
            Vector2 c = new Vector2(x, y) - up * (thick * 0.5f) - along * (extraLow * 0.5f);
            var go = ArenaKit.Box(root, name, At(c.x, c.y, z), new Vector3(length + extraLow, thick, width), Color.gray, Quaternion.Euler(0f, 0f, s * a * Mathf.Rad2Deg));
            go.GetComponent<Renderer>().enabled = false;
        }

        void ForestRiverWorld()
        {
            var random = new System.Random(45);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            // The ground outside the walls in four strips (none over the gully), a far floor deep below them, the ridges behind.
            var meadow = new Color(0.31f, 0.48f, 0.27f);
            const float margin = 120f;
            foreach (float s in new[] { -1f, 1f })
            {
                ArenaKit.Box(root, "Ground", At(s * (size.x + margin) * 0.5f, -0.62f, 0f), new Vector3(margin, 1f, size.y), meadow, collider: false);
                ArenaKit.Box(root, "Ground", At(0f, -0.62f, s * (size.y + margin) * 0.5f), new Vector3(size.x + margin * 2f, 1f, margin), meadow, collider: false);
            }
            ArenaKit.Box(root, "FarGround", At(0f, -6.5f, 0f), new Vector3(1400f, 1f, 1400f), new Color(0.2f, 0.33f, 0.2f), collider: false);
            // Pines all round: thick against the palisade, then the forest.
            for (int i = 0; i < 80; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                float rx = size.x * 0.5f + R(5f, 60f), rz = size.y * 0.5f + R(5f, 60f);
                float k = R(0.85f, 1.45f);
                float px = Mathf.Cos(a) * rx, pz = Mathf.Sin(a) * rz;
                // (On the slant the oval comes inside the field's corners: none of them in there.)
                if (Mathf.Abs(px) < size.x * 0.5f + 4f && Mathf.Abs(pz) < size.y * 0.5f + 4f) continue;
                Prop("Pine", center + new Vector3(px, -0.18f, pz), new Vector3(6f * k, 11f * k, 6f * k), new Color(0.2f, 0.36f, 0.16f), R(0f, 360f), "CtfForestTree");
            }
            foreach (var (x, z, yaw, k) in new[] { (0f, 300f, 0f, 1.4f), (-220f, 240f, -35f, 1f), (240f, 220f, 40f, 1.1f), (-300f, -60f, -90f, 1.2f), (310f, -40f, 90f, 1f), (0f, -310f, 180f, 1.3f), (230f, -230f, 140f, 1f), (-230f, -240f, 215f, 1.1f) })
                Prop("Ridge", At(x, -6.1f, z), new Vector3(220f * k, 60f * k, 30f * k), new Color(0.3f, 0.36f, 0.3f), yaw, "CtfForestRiverRidge");

            // A misty morning: a low pale sun through the pines, the river valley's haze.
            Air(new Vector3(24f, -40f, 0f), new Color(1f, 0.9f, 0.74f), 1.3f, new Color(0.74f, 0.81f, 0.8f), 0.0055f,
                new Color(0.66f, 0.78f, 0.86f), new Color(0.6f, 0.72f, 0.88f), new Color(0.8f, 0.84f, 0.76f), new Color(0.35f, 0.42f, 0.3f), 1f);
        }

        void ForestRiverLife()
        {
            var life = new GameObject("RiverLife").AddComponent<CtfForestRiverLife>();
            life.transform.SetParent(root, false);
            var logs = new List<Transform>();
            if (ArenaKit.HasModel("CtfForestRiverLog"))
            {
                for (int i = 0; i < 3; i++)
                {
                    var log = ArenaKit.Box(root, "DriftLog", At(0f, RiverWaterLevel, 0f), new Vector3(0.7f, 0.66f, 3.23f), new Color(0.4f, 0.3f, 0.2f), collider: false, art: "CtfForestRiverLog");
                    logs.Add(log.transform);
                }
            }
            var birds = new List<Transform>();
            if (ArenaKit.HasModel("CtfForestRiverBird"))
            {
                for (int i = 0; i < 5; i++)
                {
                    var bird = ArenaKit.Box(root, "Bird", At(0f, 22f, 0f), new Vector3(1.4f, 0.3f, 0.6f), Color.black, collider: false, art: "CtfForestRiverBird");
                    birds.Add(bird.transform);
                }
            }
            var streaks = new List<Transform>();
            var foam = new Color(0.93f, 0.97f, 0.98f);
            for (int i = 0; i < 6; i++)
                streaks.Add(ArenaKit.Box(root, "FallStreak", At(0f, 0f, 28.12f), new Vector3(0.28f, 1.3f, 0.06f), foam, collider: false).transform);
            var pool = ArenaKit.Cylinder(root, "FallFoam", At(0f, RiverWaterLevel + 0.03f, 27.2f), 6f, 0.02f, foam).transform;
            life.Begin(At(0f, RiverWaterLevel, 0f), RiverRockFace, logs, birds, streaks, pool);
        }

        // ================= For the mode's own logic (see the integration notes) =================

        /// <summary>Starts: four abreast in front of the clearing, in the lanes the cover leaves open, the rest behind them; all facing the river.</summary>
        Pose ForestRiverSpawn(string team, int index)
        {
            float side = team == RedTeam ? -1f : 1f;
            float lane = RiverSpawnLanes[index % 4];
            float x = index >= 4 ? 52f : 44.5f;
            return new Pose(At(side * x, 0.6f, lane), ArenaKit.Flat(Vector3.right * -side));
        }

        /// <summary>The map the bots route over, with its cell lines placed so two lanes fit each narrow bridge.</summary>
        Bounds ForestRiverBotArea => new(center, new Vector3(160f, 24f, 100f));

        /// <summary>The ground's height over the field's top here, leaving out the bridges and the rock ends.</summary>
        float ForestRiverGround(float x, float z)
        {
            x = Mathf.Abs(x);
            z = Mathf.Abs(z);
            if (x <= RiverChannel) return RiverBed;
            if (x <= RiverSlopeEnd) return Mathf.Lerp(RiverBed, RiverShelf, (x - RiverChannel) / (RiverSlopeEnd - RiverChannel));
            if (x <= RiverLip) return RiverShelf;
            if (x < RiverLip + RiverRampLength && z > RiverRampIn && z < RiverRampOut) return RiverShelf * (RiverLip + RiverRampLength - x) / RiverRampLength;
            return 0f;
        }

        static bool OverBridge(float x, float z) =>
            Mathf.Abs(x) < RiverBridgeHalf && (Mathf.Abs(z) < RiverWideHalf || Mathf.Abs(Mathf.Abs(z) - RiverNarrowZ) < RiverNarrowHalf);

        /// <summary>A dropped flag's height where it fell: on the bridge it was on, or down in the gully, on the water.</summary>
        float ForestRiverFlagY(Vector3 at)
        {
            Vector3 local = at - center;
            if (OverBridge(local.x, local.z) && local.y > -1.2f) return center.y + RiverDeckTop + 0.02f;
            return center.y + Mathf.Max(ForestRiverGround(local.x, local.z), RiverWaterLevel) + 0.1f;
        }

        /// <summary>
        /// The reset key's spot: where the car is, a little over the ground it is on (not lifted out of the gully and dropped
        /// back in). Under a bridge, out from under it along the river: the bots' map has no way out from under there.
        /// </summary>
        Vector3 ForestRiverResetSpot(Vector3 at)
        {
            Vector3 local = at - center;
            if (local.y > -1.2f) return new Vector3(at.x, center.y + 0.8f, at.z);
            float x = local.x, z = local.z;
            if (Mathf.Abs(x) < RiverBridgeHalf)
            {
                if (Mathf.Abs(z) < RiverWideHalf + 1f) z = (z < 0f ? -1f : 1f) * (RiverWideHalf + 2.5f);
                else if (Mathf.Abs(z) > RiverNarrowZ - RiverNarrowHalf - 1f) z = (z < 0f ? -1f : 1f) * (RiverNarrowZ - RiverNarrowHalf - 2.5f);
            }
            return At(x, ForestRiverGround(x, z) + 0.8f, z);
        }
    }
}

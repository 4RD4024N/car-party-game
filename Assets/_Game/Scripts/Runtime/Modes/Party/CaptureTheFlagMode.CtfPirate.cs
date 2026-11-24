using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// "Korsan Koyu": a pirate cove at golden hour, the same 140 x 76 field with its own layout, mirrored in X. The bases
    /// are two beached ships at the ends: the flag stands on the deck (+3 m), reached by a pair of gangplanks. In the
    /// middle a sandy island with a two-faced skull rock and the treasure tunnel through it, round it a lagoon 0.4 m deep
    /// (drivable, it takes the speed, see <see cref="CtfPirateRig"/>), on the flanks two sandbars joined to the beaches by
    /// rope bridges, the dry and fast way round.
    /// <para>
    /// All coordinates are (x, z) from the arena's middle; the sand's top is at the centre's height. The models and their
    /// boxes come from ArtSource/Maps/_build/CtfPirate.py (CtfPirate_report.json), the ground's height is the same function
    /// on the same grid there. The ground's collider has holes under the hulls and the gangplanks: there the bots' map
    /// (<see cref="BotGrid"/>) reads the deck and the planks, not the sand hidden under them.
    /// </para>
    /// </summary>
    public partial class CaptureTheFlagMode
    {
        public const string PirateArenaName = "Korsan Koyu";

        internal const float PirateBed = -0.45f, PirateWaterY = -0.05f;
        const float PirateDeck = 3f, PirateShipX = 56f;
        const float PirateBank = 3.5f;
        const float PirateHullHalfX = 7f, PirateHullHalfZ = 18f;
        const float PiratePlankFootX = 35f, PiratePlankTopX = 49f, PiratePlankZ = 7f, PiratePlankHalfZ = 4f;
        const float PirateBridgeZ = 27f, PirateBridgeHalfZ = 3f;
        const int PirateGridX = 71, PirateGridZ = 39;
        const float PirateGridStep = 2f, PirateGridX0 = -71f, PirateGridZ0 = -39f;
        // The rope bridge's top along x, from the sandbar to the beach: up a short ramp, a little sag, down again.
        static readonly (float x, float y)[] PirateBridgeTop = { (11f, 0f), (15f, 0.9f), (25f, 0.72f), (35f, 0.9f), (39f, 0f) };

        static readonly Color PirateSand = new(0.902f, 0.827f, 0.659f);
        static readonly Color PirateLagoon = new(0.361f, 0.78f, 0.949f);
        static readonly Color PirateWood = new(0.451f, 0.298f, 0.18f);
        static readonly Color PirateRock = new(0.553f, 0.518f, 0.471f);
        static readonly Color PirateLeaf = new(0.31f, 0.56f, 0.27f);

        /// <summary>This round is on the cove (from the arena's name: no index to keep in step with the others).</summary>
        bool OnPirate => ArenaName == PirateArenaName;

        // ================= The ground =================

        /// <summary>Metres outside the land at (x, z), negative on it: the island, the two sandbars, the beaches.</summary>
        internal static float PirateOutside(float x, float z)
        {
            float ax = Mathf.Abs(x), az = Mathf.Abs(z);
            float island = (Mathf.Sqrt(x / 22f * (x / 22f) + z / 16f * (z / 16f)) - 1f) * 16f;
            float bar = (Mathf.Sqrt(x / 16f * (x / 16f) + (az - 28f) / 6.5f * ((az - 28f) / 6.5f)) - 1f) * 6.5f;
            float beach = 33f + 7f * (az / 38f) * (az / 38f) - ax;
            return Mathf.Min(island, Mathf.Min(bar, beach));
        }

        /// <summary>The ground's height at (x, z) from the sand's top: 0 on land, down a bank to the lagoon's bed.</summary>
        internal static float PirateHeight(float x, float z)
        {
            float d = PirateOutside(x, z);
            if (d <= 0f) return 0f;
            float t = Mathf.Min(d / PirateBank, 1f);
            return PirateBed * t * t * (3f - 2f * t);
        }

        // Under a hull or a gangplank there is no ground: their own colliders close it (see the class's comment).
        static bool PirateGroundHole(float x, float z)
        {
            float ax = Mathf.Abs(x), az = Mathf.Abs(z);
            return (ax > 49f && ax < 63f && az < 13f) || (ax > PiratePlankFootX && ax < PiratePlankTopX && az > 3f && az < 11f);
        }

        // ================= Hooks for the mode's main file =================

        /// <summary>Where a team's flag stands at home: on the ship's deck here, on the floor elsewhere.</summary>
        Vector3 FlagHomeOf(string team) => BaseOf(team) + Vector3.up * ((OnPirate ? PirateDeck : 0f) + 0.1f);

        /// <summary>The flag's height where it is dropped at <paramref name="at"/>: on what is under it (a deck, a plank, the bed).</summary>
        float PirateDropY(Vector3 at) => PirateGroundY(at) + 0.1f;

        /// <summary>The fixed ground right under a point (a deck, a plank, a bridge, the lagoon's bed), not any roof above it.</summary>
        float PirateGroundY(Vector3 at)
        {
            var from = new Vector3(at.x, at.y + 1.2f, at.z);
            int n = Physics.RaycastNonAlloc(from, Vector3.down, PirateHits, 8f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
                if (!PirateHits[i].collider.attachedRigidbody && PirateHits[i].normal.y > 0.5f && PirateHits[i].point.y > best)
                    best = PirateHits[i].point.y;
            return best > float.NegativeInfinity ? best : center.y + PirateHeight(at.x - center.x, at.z - center.z);
        }

        static readonly RaycastHit[] PirateHits = new RaycastHit[16];

        /// <summary>The height of the floor the reset key puts a car back on at <paramref name="at"/>: the arena's, here what is under the car.</summary>
        float ResetFloorY(Vector3 at) => OnPirate ? PirateGroundY(at) : center.y;

        /// <summary>A flag is only captured up on the deck, not from the sand against the hull.</summary>
        bool PirateCanCapture(NetworkPlayer carrier) => carrier.transform.position.y > center.y + PirateDeck - 0.8f;

        // The starts on each team's beach, in front of its ship and clear of its gangplanks, facing the middle.
        static readonly Vector2[] PirateStarts =
        {
            new(45f, 15f), new(45f, -15f), new(45f, 22f), new(45f, -22f),
            new(39f, 17f), new(39f, -17f), new(42f, 0f), new(36f, 0f),
        };

        /// <summary>The start of the <paramref name="index"/>th car of a team.</summary>
        Pose PirateSpawn(string team, int index)
        {
            float s = team == RedTeam ? -1f : 1f;
            Vector2 spot = PirateStarts[index % PirateStarts.Length];
            float row = index / PirateStarts.Length * 6f;
            var position = center + new Vector3(s * (spot.x - row), 0.6f, spot.y);
            return new Pose(position, ArenaKit.Flat(new Vector3(-s, 0f, 0f)));
        }

        // ================= Bots =================

        /// <summary>
        /// A goal as a bot here can drive it: nothing on a ship is reached except by a gangplank, up at its foot and down
        /// at its top; goals inside a hull or in the slot between the planks move onto the deck; every third bot takes the
        /// dry way over the rope bridges. Everything else is the goal as it was.
        /// </summary>
        BotGoal PirateRouted(NetworkPlayer bot, BotGoal goal)
        {
            if (!goal.Active) return goal;
            Vector3 from = bot.transform.position - center;
            Vector3 to = goal.Target - center;

            // Asked to wait in the slot between the planks (the guard, by its flag): on the deck, by the flag.
            if (Mathf.Abs(to.x) > PiratePlankFootX && Mathf.Abs(to.x) < PiratePlankTopX && Mathf.Abs(to.z) < 3f && goal.Speed < 1f)
                to = new Vector3(Mathf.Sign(to.x) * 52f, PirateDeck, 0f);

            int shipOfTo = PirateShipOf(to);
            if (shipOfTo != 0)
            {
                // Anything aimed inside a hull is aimed at the deck's open part.
                to.x = shipOfTo * Mathf.Clamp(Mathf.Abs(to.x), 50.2f, 61.8f);
                to.z = Mathf.Clamp(to.z, -10.6f, 10.6f);
                to.y = PirateDeck;
            }

            bool onDeck = PirateShipOf(from) != 0 && from.y > PirateDeck - 1.2f;
            bool onPlank = PirateOnPlank(from);
            int here = onDeck ? PirateShipOf(from) : onPlank ? (from.x > 0f ? 1 : -1) : 0;
            float laneZ = (from.z >= 0f ? 1f : -1f) * PiratePlankZ;

            if (here != 0 && here != shipOfTo)
            {
                // Leaving: off the deck by the top of the nearer plank, down to its foot.
                goal.Target = center + (onDeck
                    ? new Vector3(here * (PiratePlankTopX + 1.5f), PirateDeck, laneZ)
                    : new Vector3(here * (PiratePlankFootX - 2f), 0f, laneZ));
                if (onDeck && Mathf.Abs(from.z - laneZ) < 3f && Mathf.Abs(from.x) < PiratePlankTopX + 3f)
                    goal.Target = center + new Vector3(here * (PiratePlankFootX - 2f), 0f, laneZ);
                goal.Speed = Mathf.Max(goal.Speed, 14f);
                goal.Boost = false;
                return goal;
            }
            if (shipOfTo != 0 && here == 0)
            {
                // Coming aboard: to the foot of the nearer plank, then straight up it.
                bool atFoot = Mathf.Abs(from.z - laneZ) < PiratePlankHalfZ && Mathf.Abs(from.x) > PiratePlankFootX - 6f
                              && Mathf.Abs(from.x) < PiratePlankTopX && from.x * shipOfTo > 0f;
                goal.Target = center + (atFoot
                    ? new Vector3(shipOfTo * (PiratePlankTopX + 2f), PirateDeck, laneZ)
                    : new Vector3(shipOfTo * (PiratePlankFootX - 3f), 0f, laneZ));
                goal.Speed = Mathf.Max(goal.Speed, 16f);
                goal.Boost = false;
                if (!atFoot) PirateDryWay(bot, from, shipOfTo * PirateShipX, ref goal);
                return goal;
            }
            if (shipOfTo != 0 && here == shipOfTo && onPlank)
            {
                goal.Target = center + new Vector3(shipOfTo * (PiratePlankTopX + 2f), PirateDeck, laneZ);
                goal.Speed = Mathf.Max(goal.Speed, 16f);
                goal.Boost = false;
                return goal;
            }
            goal.Target = center + to;
            PirateDryWay(bot, from, to.x, ref goal);
            return goal;
        }

        static readonly float[] PirateBridgeEnds = { -39f, -11f, 11f, 39f };

        // The dry way, for every third bot crossing the field along a flank: on to the next end of a rope bridge on its way
        // to toX. A bot just beside the near end, not on the bridge yet, still goes to that end first.
        void PirateDryWay(NetworkPlayer bot, Vector3 from, float toX, ref BotGoal goal)
        {
            if (bot.Slot % 3 != 1 || Mathf.Abs(toX - from.x) <= 25f || (Mathf.Abs(from.z) <= 20f && Mathf.Abs(from.x) <= 36f)) return;
            float dir = Mathf.Sign(toX - from.x);
            float side = from.z >= 0f ? 1f : -1f;
            bool offBridge = Mathf.Abs(from.z - side * PirateBridgeZ) > PirateBridgeHalfZ;
            foreach (float x in PirateBridgeEnds)
            {
                float wx = dir > 0f ? x : -x;
                float ahead = (wx - from.x) * dir;
                if (ahead < 3f && !(offBridge && ahead > -2f)) continue;
                if ((toX - wx) * dir < 0f) return;
                goal.Target = center + new Vector3(wx, 0.5f, side * PirateBridgeZ);
                goal.Speed = Mathf.Max(goal.Speed, 18f);
                return;
            }
        }

        // Which ship's hull (from above) a point lies over: 1 the +x one, -1 the -x one, 0 neither.
        static int PirateShipOf(Vector3 local)
        {
            if (Mathf.Abs(local.z) > PirateHullHalfZ) return 0;
            float ax = Mathf.Abs(local.x);
            if (ax < PirateShipX - PirateHullHalfX || ax > PirateShipX + PirateHullHalfX) return 0;
            return local.x > 0f ? 1 : -1;
        }

        static bool PirateOnPlank(Vector3 local)
        {
            float ax = Mathf.Abs(local.x), az = Mathf.Abs(local.z);
            return ax > PiratePlankFootX && ax < PiratePlankTopX && Mathf.Abs(az - PiratePlankZ) < PiratePlankHalfZ
                   && local.y > (ax - PiratePlankFootX) / 14f * PirateDeck - 0.3f;
        }

        // ================= Building =================

        /// <summary>The whole arena, on every machine alike.</summary>
        void BuildPirate()
        {
            root = ArenaKit.Root("FlagArena_Pirate");
            var rig = root.gameObject.AddComponent<CtfPirateRig>();
            rig.Setup(center);
            var random = new System.Random(4721);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

            PirateGround(rig);
            PirateWalls();
            foreach (float s in new[] { -1f, 1f }) PirateBaseShip(rig, s);
            PirateSkull(rig);
            foreach (float s in new[] { -1f, 1f })
            {
                PirateBridge(s, 1f, rig);
                PirateBridge(s, -1f, rig);
            }
            PirateDressing(rig, R);
            PirateWorld(rig, R);

            // The bases: the team's ring on the deck, 5 mm over its planks, as wide as the deck.
            foreach (var team in new[] { RedTeam, BlueTeam })
            {
                Color c = team == RedTeam ? (Color)Red : Blue;
                ArenaKit.Cylinder(root, $"Base_{team}", BaseOf(team) + Vector3.up * (PirateDeck + 0.035f), 13f, 0.06f, c,
                    art: team == RedTeam ? "CtfBase_Red" : "CtfBase_Blue");
            }
            redVisual = FlagVisual(Red, "Flag_Red");
            blueVisual = FlagVisual(Blue, "Flag_Blue");

            var air = new GameObject("Atmosphere");
            air.transform.SetParent(root, false);
            air.transform.position = center;
            // The shared daylight (docs/MapRevision/ART_BIBLE.md §1): a bright tropical cove, so the two teams' colours read
            // (the old 17 deg, 1.7 golden hour turned the whole cove one orange); the sun kept over the sea, a touch of lagoon.
            air.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky().UsePreset(MapLookPreset.Day, new MapLookTweak
            {
                OverrideSunYaw = true, SunYaw = -65f, Tint = new Color(0.45f, 0.8f, 0.86f), TintAmount = 0.08f,
            });
        }

        Vector3 PirateAt(float x, float y, float z) => center + new Vector3(x, y, z);

        /// <summary>A model's box with no collider, its middle at (x, y, z); left out when its model has not come.</summary>
        GameObject PirateLook(string name, float x, float y, float z, Vector3 boxSize, Color colour, string key, float yaw = 0f, bool keepPlain = false)
        {
            var go = ArenaKit.Box(root, name, PirateAt(x, y, z), boxSize, colour, Quaternion.Euler(0f, yaw, 0f), collider: false, art: key);
            if (!keepPlain && !ArenaKit.HasModel(key)) go.SetActive(false);
            return go;
        }

        /// <summary>An invisible box that stops cars, in world space.</summary>
        void PirateStop(string name, Vector3 middle, Vector3 boxSize, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(middle, rotation ?? Quaternion.identity);
            go.AddComponent<BoxCollider>().size = boxSize;
        }

        /// <summary>An invisible solid ramp from (x0, y0) to (x1, y1) along x, its sides at z0, z1, its foot under the bed.</summary>
        void PirateWedge(CtfPirateRig rig, string name, float x0, float y0, float x1, float y1, float z0, float z1)
        {
            const float Under = -1.5f;
            var mesh = new Mesh { name = name };
            mesh.SetVertices(new[]
            {
                new Vector3(x0, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x0, y0, z1),
                new Vector3(x0, Under, z0), new Vector3(x1, Under, z0), new Vector3(x1, Under, z1), new Vector3(x0, Under, z1),
            });
            mesh.SetTriangles(new[] { 0, 3, 2, 0, 2, 1, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7 }, 0);
            mesh.RecalculateBounds();
            rig.Own(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = center;
            var collider = go.AddComponent<MeshCollider>();
            collider.convex = true;
            collider.sharedMesh = mesh;
        }

        void PirateGround(CtfPirateRig rig)
        {
            PirateLook("Floor", 0f, PirateBed * 0.5f, 0f, new Vector3(142f, -PirateBed, 78f), PirateSand, "CtfPirateFloor", keepPlain: true);
            // The water, opaque: a car stands in it to its hubs. 5 cm under the lip, its lip 10 cm down at the walls.
            PirateLook("Water", 0f, PirateWaterY - 0.05f, 0f, new Vector3(142f, 0.1f, 78f), PirateLagoon, "CtfPirateWater");

            // The collider: the same grid as the model, without the quads under the hulls and planks.
            int nx = PirateGridX + 1, nz = PirateGridZ + 1;
            var vertices = new Vector3[nx * nz];
            for (int k = 0; k < nz; k++)
            for (int i = 0; i < nx; i++)
            {
                float x = PirateGridX0 + i * PirateGridStep, z = PirateGridZ0 + k * PirateGridStep;
                vertices[i + k * nx] = new Vector3(x, PirateHeight(x, z), z);
            }
            var triangles = new System.Collections.Generic.List<int>(PirateGridX * PirateGridZ * 6);
            for (int k = 0; k < PirateGridZ; k++)
            for (int i = 0; i < PirateGridX; i++)
            {
                float xm = PirateGridX0 + (i + 0.5f) * PirateGridStep, zm = PirateGridZ0 + (k + 0.5f) * PirateGridStep;
                if (PirateGroundHole(xm, zm)) continue;
                int a = i + k * nx, b = a + 1, c = a + nx, d = c + 1;
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
            var mesh = new Mesh { name = "PirateGround", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            rig.Own(mesh);
            var surface = new GameObject("GroundCollider");
            surface.transform.SetParent(root, false);
            surface.transform.position = center;
            surface.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        void PirateWalls()
        {
            const float H = 3f;
            void Run(Vector3 middle, float length, bool alongX)
            {
                int pieces = Mathf.Max(1, Mathf.RoundToInt(length / 10f));
                float each = length / pieces;
                var turn = alongX ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
                Vector3 along = alongX ? Vector3.right : Vector3.forward;
                // The pieces have no end caps and meet exactly end to end: nothing lies double at a joint.
                for (int i = 0; i < pieces; i++)
                    ArenaKit.Box(root, "Wall", middle + along * ((i + 0.5f) * each - length * 0.5f) + Vector3.up * H * 0.5f,
                        new Vector3(1f, H, each), PirateRock, turn, art: "CtfPirateWall");
                // The wall stands at the sand's height: over the lagoon its foot closes the gap down to the bed, inside its faces.
                ArenaKit.Box(root, "WallFoot", middle + Vector3.up * -0.2f, new Vector3(0.76f, 0.8f, length), PirateRock, turn, collider: false);
            }
            Run(center + new Vector3(0f, 0f, size.y * 0.5f), size.x + 2f, true);
            Run(center + new Vector3(0f, 0f, -size.y * 0.5f), size.x + 2f, true);
            Run(center + new Vector3(size.x * 0.5f, 0f, 0f), size.y - 1f, false);
            Run(center + new Vector3(-size.x * 0.5f, 0f, 0f), size.y - 1f, false);

            // The containment shell, flush with the walls' inner faces, from under the bed up to 12 m, and a lid at 25 m.
            float ix = size.x * 0.5f - 0.5f, iz = size.y * 0.5f - 0.5f;
            PirateStop("Shell", PirateAt(ix + 1f, 5.5f, 0f), new Vector3(2f, 13f, size.y));
            PirateStop("Shell", PirateAt(-ix - 1f, 5.5f, 0f), new Vector3(2f, 13f, size.y));
            PirateStop("Shell", PirateAt(0f, 5.5f, iz + 1f), new Vector3(size.x + 4f, 13f, 2f));
            PirateStop("Shell", PirateAt(0f, 5.5f, -iz - 1f), new Vector3(size.x + 4f, 13f, 2f));
            PirateStop("Lid", PirateAt(0f, 26f, 0f), new Vector3(size.x + 4f, 2f, size.y + 4f));
        }

        // One base: the ship, its sails, its colliders, its two gangplanks. s = -1 the red one (-x), 1 the blue one (+x).
        void PirateBaseShip(CtfPirateRig rig, float s)
        {
            float x = s * PirateShipX;
            // The bulwark's gaps are on the model's -X: turned round on the red side, they face the middle on both. The
            // two ships are one turned half round, the bow to +z on blue and to -z on red.
            float yaw = s > 0f ? 0f : 180f;
            float bow = s > 0f ? 1f : -1f;
            PirateLook("Ship", x, 5f, 0f, new Vector3(14f, 10f, 36f), PirateWood, "CtfPirateShip", yaw);

            // The hull's strakes stand 15 cm inside the hole in the sand: sand under its rim, 3 cm down, so no sea shows there.
            ArenaKit.Box(root, "HullSand", PirateAt(x, -0.28f, 0f), new Vector3(14.6f, 0.5f, 26.6f), PirateSand, collider: false);

            // The hull, solid down below the sand; the deck is its top. The castles close the deck at z = +-12.
            PirateStop("Hull", PirateAt(x, 0.75f, 0f), new Vector3(14f, 4.5f, 24f));
            foreach (float e in new[] { -1f, 1f })
            {
                PirateStop("Castle", PirateAt(x, 2.75f, e * 13.5f), new Vector3(14f, 8.5f, 3f));
                PirateStop("Castle", PirateAt(x, 2.75f, e * 15.9f), new Vector3(11.5f, 8.5f, 1.8f));
                PirateStop("Castle", PirateAt(x, 2.75f, e * 17.4f), new Vector3(7f, 8.5f, 1.2f));
            }
            // The deck's rails: the 1.2 m bulwark of the model, an invisible wall to 3.5 m. Open for the planks.
            float railY = PirateDeck + 1.75f;
            PirateStop("DeckRail", PirateAt(x + s * 6.8f, railY, 0f), new Vector3(0.4f, 3.5f, 24f));
            foreach (var (z0, z1) in new[] { (-12f, -11f), (-3f, 3f), (11f, 12f) })
                PirateStop("DeckRail", PirateAt(x - s * 6.8f, railY, (z0 + z1) * 0.5f), new Vector3(0.4f, 3.5f, z1 - z0));

            // The two cannons on the deck's sea side, up against the rail.
            foreach (float e in new[] { -1f, 1f })
                PirateStop("Cannon", PirateAt(x + s * 6.1f, PirateDeck + 0.45f, e * 9f), new Vector3(1.3f, 0.9f, 1f));

            // The gangplanks: a solid wedge from the sand to the deck, rails on both sides.
            foreach (float e in new[] { -1f, 1f })
            {
                float z = e * PiratePlankZ;
                float x0 = s * PiratePlankFootX, x1 = s * PiratePlankTopX;
                PirateLook("Gangplank", s * 42f, 4.157f * 0.5f, z, new Vector3(8f, 4.157f, 14f), PirateWood, "CtfPirateGangplank", s * 90f);
                PirateWedge(rig, "PlankRamp", x0, 0f, x1, PirateDeck, z - PiratePlankHalfZ, z + PiratePlankHalfZ);
                float slope = Mathf.Atan2(PirateDeck, 14f) * Mathf.Rad2Deg;
                float length = Mathf.Sqrt(14f * 14f + PirateDeck * PirateDeck);
                foreach (float side in new[] { -1f, 1f })
                    PirateStop("PlankRail", PirateAt(s * 42f, PirateDeck * 0.5f + 1.2f, z + side * 3.85f), new Vector3(length, 2.4f, 0.3f),
                        Quaternion.Euler(0f, 0f, s * slope));
            }

            // Two sails in the team's colour, swaying from their yards; a smaller one on the higher stern castle.
            string sail = s > 0f ? "CtfPirateSailBlue" : "CtfPirateSailRed";
            Color colour = s > 0f ? (Color)Blue : Red;
            foreach (var (e, k) in new[] { (1f, 1f), (-1f, 0.8f) })
            {
                var pivot = new GameObject("SailPivot").transform;
                pivot.SetParent(root, false);
                pivot.position = PirateAt(x, 9.15f, bow * e * 14.4f);
                var look = ArenaKit.Box(pivot, "Sail", pivot.position + new Vector3(0f, -1.75f, 0f), new Vector3(8.4f, 3.5f, 1.13f), colour, null, false, sail);
                if (!ArenaKit.HasModel(sail)) look.SetActive(false);
                look.transform.localPosition = new Vector3(0f, -1.75f, 0.135f);
                pivot.localScale = Vector3.one * k;
                rig.AddSail(pivot, Quaternion.Euler(0f, (s > 0f ? -32f : 32f) * e, 0f), e * 1.3f + s);
            }

            // Stern lanterns.
            rig.AddLamp(PirateAt(x, 7.8f, -bow * 13.3f), new Color(1f, 0.74f, 0.42f), 16f, 2.2f);
        }

        void PirateSkull(CtfPirateRig rig)
        {
            PirateLook("SkullRock", 0f, 6f, 0f, new Vector3(24f, 12f, 20f), PirateRock, "CtfPirateSkullRock");
            // The rock either side of the tunnel, stepped to its plan; the roof over it, 5.5 m up.
            foreach (float e in new[] { -1f, 1f })
            {
                PirateStop("Rock", PirateAt(0f, 5.5f, e * 5.45f), new Vector3(23.2f, 13f, 3.9f));
                PirateStop("Rock", PirateAt(0f, 5.5f, e * 8.1f), new Vector3(21f, 13f, 1.4f));
                PirateStop("Rock", PirateAt(0f, 5.5f, e * 9.4f), new Vector3(16f, 13f, 1.2f));
                // The chamber's treasure, its front on the tunnel's wall.
                PirateLook("Treasure", 0f, 0.70f, e * 4.25f, new Vector3(10f, 1.42f, 1.5f), new Color(0.88f, 0.69f, 0.19f), "CtfPirateTreasure", e > 0f ? 0f : 180f);
            }
            PirateStop("Roof", PirateAt(0f, 9f, 0f), new Vector3(23.2f, 7f, 7f));
            rig.AddLamp(PirateAt(0f, 4.2f, 0f), new Color(1f, 0.8f, 0.42f), 15f, 3.2f);

            // The eyes: an ember in each socket, breathing.
            Color ember = new(1f, 0.55f, 0.16f);
            foreach (float s in new[] { -1f, 1f })
            foreach (float e in new[] { -1f, 1f })
            {
                var eye = ArenaKit.Cylinder(root, "Eye", PirateAt(s * 11.8f, 7.8f, e * 3.65f), 1.5f, 0.03f, ember);
                eye.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                var renderer = eye.GetComponent<Renderer>();
                var material = ArenaKit.Glow(ember, 2f);
                rig.Own(material);
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rig.AddGlow(material, ember, 1.1f, 3.2f, s * 1.7f + e);
            }
        }

        // A rope bridge between a sandbar and a beach. side = which end of the field in x; e = which flank in z.
        void PirateBridge(float side, float e, CtfPirateRig rig)
        {
            float z = e * PirateBridgeZ;
            PirateLook("RopeBridge", side * 25f, 0.818f, z, new Vector3(6f, 2.54f, 28f), PirateWood, "CtfPirateRopeBridge", 90f);
            for (int i = 0; i + 1 < PirateBridgeTop.Length; i++)
            {
                var (ax, ay) = PirateBridgeTop[i];
                var (bx, by) = PirateBridgeTop[i + 1];
                float x0 = side * ax, x1 = side * bx;
                PirateWedge(rig, "BridgeDeck", Mathf.Min(x0, x1), x0 < x1 ? ay : by, Mathf.Max(x0, x1), x0 < x1 ? by : ay,
                    z - PirateBridgeHalfZ, z + PirateBridgeHalfZ);
                // Waist-high rails: a car slides along them rather than into the water.
                float dx = x1 - x0, dy = by - ay;
                float length = Mathf.Sqrt(dx * dx + dy * dy);
                var turn = Quaternion.Euler(0f, 0f, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
                foreach (float s in new[] { -1f, 1f })
                    PirateStop("BridgeRail", PirateAt((x0 + x1) * 0.5f, (ay + by) * 0.5f + 0.5f, z + s * 2.9f), new Vector3(length, 1f, 0.2f), turn);
            }
        }

        void PirateDressing(CtfPirateRig rig, System.Func<float, float, float> R)
        {
            void Palm(float x, float z)
            {
                // The trunk's foot at (x, z), its model's middle off to one side. Its pivot is the foot, so it sways from there.
                var pivot = new GameObject("PalmPivot").transform;
                pivot.SetParent(root, false);
                pivot.position = PirateAt(x, -0.02f, z);
                var look = ArenaKit.Box(pivot, "Palm", pivot.position, new Vector3(6.2f, 6.56f, 6.18f), PirateLeaf, null, false, "CtfPiratePalm");
                if (!ArenaKit.HasModel("CtfPiratePalm")) look.SetActive(false);
                look.transform.localPosition = new Vector3(1.352f, 3.28f, 0.306f);
                pivot.localScale = Vector3.one * R(1f, 1.25f);
                rig.AddPalm(pivot, Quaternion.Euler(0f, R(0f, 360f), 0f), R(0f, 6f));
                PirateStop("PalmTrunk", PirateAt(x, 2f, z), new Vector3(0.8f, 4f, 0.8f));
            }
            void Barrels(float x, float z)
            {
                // Three on the sand and one on top, slightly off: no two tops or sides in one plane.
                foreach (var (dx, dz, turn) in new[] { (-0.75f, -0.45f, 10f), (0.75f, -0.4f, 50f), (0.02f, 0.8f, 95f) })
                    ArenaKit.Box(root, "Barrel", PirateAt(x + dx, 0.74f, z + dz), new Vector3(1.2f, 1.5f, 1.2f), PirateWood,
                        Quaternion.Euler(0f, turn, 0f), art: "CtfPirateBarrel");
                ArenaKit.Box(root, "Barrel", PirateAt(x + 0.05f, 2.24f, z - 0.06f), new Vector3(1.1f, 1.45f, 1.1f), PirateWood,
                    Quaternion.Euler(0f, 30f, 0f), collider: false, art: "CtfPirateBarrel");
            }

            // Everything mirrored: neither team has the better field.
            foreach (float s in new[] { -1f, 1f })
            foreach (float e in new[] { -1f, 1f })
            {
                // The island: palms and barrels off the tunnel's line.
                Palm(s * 16f, e * 9f);
                Palm(s * 8f, e * 13f);
                Barrels(s * 18f, e * 6.5f);
                PirateLook("Chest", s * 13f, 0.715f, e * 12f, new Vector3(1.84f, 1.45f, 1.27f), PirateWood, "CtfPirateChest", s * 40f + e * 15f);
                PirateStop("ChestSolid", PirateAt(s * 13f, 0.72f, e * 12f), new Vector3(1.8f, 1.44f, 1.3f), Quaternion.Euler(0f, s * 40f + e * 15f, 0f));
                // The sandbars, off the line between the bridges.
                Palm(s * 6f, e * 32f);
                Barrels(s * 5f, e * 23f);
                // Rocks standing in the lagoon: cover, between the island and the beach.
                float turn = s * e * 25f;
                PirateLook("Rock", s * 27f, PirateBed + 1.5f, e * 15f, new Vector3(6f, 3f, 5f), PirateRock, "CtfPirateRock", turn);
                PirateStop("RockSolid", PirateAt(s * 27f, PirateBed + 1.5f, e * 15f), new Vector3(4.6f, 3f, 3.6f), Quaternion.Euler(0f, turn, 0f));
                // A moored rowboat in the shallows.
                var boat = PirateLook("Rowboat", s * 22f, PirateWaterY + 0.14f, e * 20f, new Vector3(2.2f, 0.98f, 5.5f), PirateWood, "CtfPirateRowboat", s * e * 70f);
                rig.AddBobber(boat.transform, s + e, 0.05f);
                PirateStop("RowboatSolid", PirateAt(s * 22f, 0.1f, e * 20f), new Vector3(1.7f, 1.4f, 5f), Quaternion.Euler(0f, s * e * 70f, 0f));
                // The beaches, round the ships.
                Palm(s * 44f, e * 34f);
                Palm(s * 50f, e * 32f);
                Palm(s * 60f, e * 30f);
                Palm(s * 66f, e * 24f);
                Barrels(s * 46f, e * 30f);
                Barrels(s * 68f, e * 6f);
            }
            foreach (float e in new[] { -1f, 1f }) Palm(0f, e * 33f);
        }

        void PirateWorld(CtfPirateRig rig, System.Func<float, float, float> R)
        {
            // The open sea under it all, one plane 2 m and more below everything.
            ArenaKit.Box(root, "Sea", PirateAt(0f, -3.1f, 0f), new Vector3(1600f, 1f, 1600f), new Color(0.2f, 0.62f, 0.72f), collider: false);

            // The cove's bluffs round the ends, open to the sea to the north and the south.
            foreach (float degrees in new[] { 0f, 25f, 50f, 70f, 110f, 130f, 155f, 180f, 205f, 230f, 250f, 290f, 310f, 335f })
            {
                float a = degrees * Mathf.Deg2Rad;
                float x = Mathf.Cos(a) * 100f, z = Mathf.Sin(a) * 74f;
                float yaw = Mathf.Atan2(x, z) * Mathf.Rad2Deg;
                PirateLook("Bluff", x, 9f, z, new Vector3(44f, 26f, 18f), PirateRock, "CtfPirateCliff", yaw);
            }
            // Sea stacks in the two openings, and a ship riding at anchor far out in each.
            foreach (var (x, z, k) in new[] { (-34f, 92f, 3.2f), (30f, 110f, 4f), (46f, -94f, 2.8f), (-22f, -112f, 4.2f), (0f, 128f, 5f), (6f, -130f, 5.5f) })
                PirateLook("Stack", x, -3f + 1.5f * k, z, new Vector3(6f * k, 3f * k, 5f * k), PirateRock, "CtfPirateRock", x * 3f);
            foreach (var (x, z, yaw) in new[] { (-70f, 170f, 70f), (64f, -176f, 255f) })
            {
                var ship = PirateLook("Anchored", x, 2.4f, z, new Vector3(14f, 10f, 36f), PirateWood, "CtfPirateShip", yaw);
                rig.AddBobber(ship.transform, x, 0.25f);
            }

            // Gulls wheeling over the lagoon.
            for (int i = 0; i < 7; i++)
            {
                var gull = PirateLook("Gull", 0f, 20f, 0f, new Vector3(1.9f, 0.4f, 0.96f), new Color(0.95f, 0.95f, 0.93f), "CtfPirateGull");
                rig.AddGull(gull.transform, PirateAt(R(-30f, 30f), R(15f, 24f), R(-12f, 12f)), R(24f, 62f), R(0.18f, 0.34f) * (i % 2 == 0 ? 1f : -1f), R(0f, 6f));
            }
        }
    }
}

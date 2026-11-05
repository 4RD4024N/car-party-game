using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The king's three courtyards, built in code on every machine alike: the castle garden (hedges, a statue), the
    /// desert kasbah (adobe walls, a bazaar of stalls across the field, an oasis with a well and palms in the middle,
    /// houses on the flanks) and the ice castle (walls of ice blocks, pine groves, a frozen lake round an ice crystal
    /// fenced by a broken ring of ice, igloos and snowmen). Each has a castle at either end in the same place, so the
    /// kings' starts and the bots' castle roads hold on all three; the field between is each one's own.
    /// </summary>
    public partial class KingCarMode
    {
        const int Arenas = 3;
        const int GardenArena = 0, DesertArena = 1, IceArena = 2;
        static readonly string[] ArenaNames = { "Kale Bahçesi", "Çöl Kalesi", "Buz Kalesi" };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this courtyard (0 garden, 1 desert, 2 ice), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        static readonly Color Sand = new(0.902f, 0.827f, 0.659f);       // #E6D3A8
        static readonly Color Adobe = new(0.851f, 0.78f, 0.62f);        // #D9C79E
        static readonly Color Snow = new(0.957f, 0.925f, 0.847f);       // #F4ECD8
        static readonly Color IceBlue = new(0.749f, 0.918f, 0.98f);     // #BFEAFA
        static readonly Color Bark = new(0.478f, 0.353f, 0.188f);       // #7A5A30

        /// <summary>Host, before a round: another courtyard than last time.</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        protected override void BuildMap()
        {
            switch (Arena)
            {
                case DesertArena: BuildDesert(); break;
                case IceArena: BuildIceCastle(); break;
                default: BuildCourtyard(); break;
            }
        }

        // ================= Bot roads: the field's own =================

        // Points on the middle line (x, z), once.
        IEnumerable<(float x, float z)> ArenaRoadPoints() => Arena switch
        {
            DesertArena => new[] { (-16f, 0f), (16f, 0f), (-30f, 0f), (30f, 0f), (-54f, 0f), (54f, 0f) },
            IceArena => new[] { (-17f, 0f), (17f, 0f), (-30f, 0f), (30f, 0f), (-53f, 0f), (53f, 0f), (-5f, 0f), (5f, 0f) },
            _ => new[] { (-25f, 0f), (25f, 0f), (-50f, 0f), (50f, 0f) },
        };

        // Points on one half of the field (x, z > 0), mirrored to the other.
        IEnumerable<(float x, float z)> ArenaHalfPoints() => Arena switch
        {
            DesertArena => new[]
            {
                (0f, 32f), (-27f, 32f), (27f, 32f), (-56f, 32f), (56f, 32f), // the bazaar's gaps
                (0f, 42f), (-27f, 42f), (27f, 42f), (0f, 22f), (-27f, 22f), (27f, 22f), (-54f, 22f), (54f, 22f), // either side of it
                (0f, 17f), (-13f, 12f), (13f, 12f), (-32f, 12f), (32f, 12f), (-54f, 12f), (54f, 12f), // round the oasis and the stalls
            },
            IceArena => new[]
            {
                (0f, 17f), (0f, 9f), (-6f, 6f), (6f, 6f), // through the ring of ice to the crystal
                (-17f, 17f), (17f, 17f), (-30f, 16f), (30f, 16f), (-53f, 18f), (53f, 18f), // round the ring
                (0f, 34f), (-26f, 27f), (26f, 27f), (-26f, 41f), (26f, 41f), (-48f, 28f), (48f, 28f), (-17f, 34f), (17f, 34f), // the groves
                (0f, 44f), (-44f, 10f), (44f, 10f),
            },
            _ => new[]
            {
                (-15f, 30f), (15f, 30f), (0f, 30f), (0f, 42f), (-50f, 20f), (50f, 20f), // the hedge rows' gap
                (-18f, 12f), (18f, 12f), (0f, 20f), // round the middle hedge
            },
        };

        // ================= Shared: the walls and the castles =================

        // A wall laid as pieces of at most 10 m, each its own model (not one stretched across the yard).
        void SegmentedWall(Vector3 middle, float length, bool alongZ, string art, Color color, float height = 6f)
        {
            int pieces = Mathf.Max(1, Mathf.CeilToInt(length / 10f));
            float piece = length / pieces;
            Vector3 along = alongZ ? Vector3.forward : Vector3.right;
            var turn = alongZ ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            for (int i = 0; i < pieces; i++)
            {
                Vector3 at = middle + along * ((i + 0.5f) * piece - length * 0.5f);
                ArenaKit.Box(root, "Wall", at + Vector3.up * height * 0.5f, new Vector3(1.5f, height, piece + 0.02f), color, turn, art: art);
            }
        }

        // The outer wall and a castle at each end, as the garden's but in this courtyard's pieces.
        void Castles(string wall, string tower, string gate, Color stone)
        {
            SegmentedWall(At(-HalfX - 0.75f, 0f), HalfZ * 2f + 3f, true, wall, stone);
            SegmentedWall(At(HalfX + 0.75f, 0f), HalfZ * 2f + 3f, true, wall, stone);
            SegmentedWall(At(0f, -HalfZ - 0.75f), HalfX * 2f + 3f, false, wall, stone);
            SegmentedWall(At(0f, HalfZ + 0.75f), HalfX * 2f + 3f, false, wall, stone);
            foreach (float s in new[] { -1f, 1f })
            {
                float front = s * (HalfZ - 23f), back = s * HalfZ;
                SegmentedWall(At(-20f, (front + back) * 0.5f), 23f, true, wall, stone);
                SegmentedWall(At(20f, (front + back) * 0.5f), 23f, true, wall, stone);
                SegmentedWall(At(-13.5f, front), 13f, false, wall, stone);
                SegmentedWall(At(13.5f, front), 13f, false, wall, stone);
                foreach (float x in new[] { -20f, 20f })
                    ArenaKit.Box(root, "Tower", At(x, front, 6f), new Vector3(6f, 12f, 6f), stone, art: tower);
                var facing = Quaternion.LookRotation(new Vector3(0f, 0f, -s));
                ArenaKit.Box(root, "Gate", At(0f, front, 7f), new Vector3(14f, 2f, 2f), stone, facing, collider: false, art: gate);
                string banner = s < 0f ? "KingBannerRed" : "KingBannerBlue";
                Color color = s < 0f ? (Color)Red : Blue;
                foreach (float x in new[] { -10f, 10f })
                    ArenaKit.Box(root, "Banner", At(x, front - s * 0.9f, 3.5f), new Vector3(2f, 4f, 0.2f), color, facing, collider: false, art: banner);
                ArenaKit.Box(root, "Throne", At(0f, back - s * 4f, 1.25f), new Vector3(3f, 2.5f, 2f), Gold, facing, art: "KingThrone");
            }
        }

        // A tree: a trunk to hit (no model of its own) and the whole tree drawn over it (no collider).
        void Tree(float x, float z, string art, Vector3 size, float trunk = 0.8f)
        {
            ArenaKit.Box(root, "Trunk", At(x, z, 3.5f), new Vector3(trunk, 7f, trunk), Bark).GetComponent<Renderer>().enabled = false;
            var tree = ArenaKit.Box(root, "Tree", At(x, z, size.y * 0.5f), size, Bark,
                Quaternion.Euler(0f, Mathf.Abs(x * 37f + z * 11f) % 360f, 0f), collider: false, art: art);
            if (!ArenaKit.HasModel(art)) tree.SetActive(false);
        }

        void Air(Vector3 sunAngles, Color sun, float strength, Color fog, float density, Color sky, Color ambientSky, Color ambientEquator,
            Color ambientGround, float ambient)
        {
            // At the courtyard (the root is at the world's origin, far off): its reach is measured from here.
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            var air = at.AddComponent<DriftAtmosphere>();
            air.Configure(sunAngles, sun, strength, fog, density, sky, ambientSky, ambientEquator, ambientGround, ambient);
            air.ClearToSky();
        }

        // ================= The desert kasbah =================

        void BuildDesert()
        {
            root = ArenaKit.Root("KingDesert");
            ArenaKit.Box(root, "Floor", At(0f, 0f, -0.5f), new Vector3(HalfX * 2f + 4f, 1f, HalfZ * 2f + 4f), Sand, art: "KingDesertFloor");
            Castles("KingDesertWall", "KingDesertTower", "KingDesertGate", Adobe);

            // The oasis: a well in the middle of the pool, six palms round it.
            ArenaKit.Box(root, "Well", At(0f, 0f, 1.5f), new Vector3(4f, 3f, 4f), Adobe, art: "KingDesertWell");
            for (int k = 0; k < 6; k++)
            {
                float a = (30f + k * 60f) * Mathf.Deg2Rad;
                Tree(Mathf.Cos(a) * 11f, Mathf.Sin(a) * 11f, "KingDesertPalm", new Vector3(5.4f, 8f, 5.6f));
            }

            foreach (float s in new[] { -1f, 1f })
            {
                // The bazaar: a row of stalls across the field, gaps between to drive through, awnings toward the middle.
                foreach (float x in new[] { -48f, -39f, -15f, 15f, 39f, 48f })
                    ArenaKit.Box(root, "Stall", At(x, s * 32f, 2f), new Vector3(3.5f, 4f, 8f), Adobe, Quaternion.Euler(0f, s > 0f ? 90f : -90f, 0f),
                        art: "KingDesertStall");
                // Two stalls end-on by the oasis, cover for whoever runs the middle.
                foreach (float x in new[] { -22f, 22f })
                    ArenaKit.Box(root, "Stall", At(x, s * 12f, 2f), new Vector3(3.5f, 4f, 8f), Adobe, Quaternion.Euler(0f, x > 0f ? 0f : 180f, 0f),
                        art: "KingDesertStall");
                // Palms along the castle approaches.
                foreach (var (x, z) in new[] { (-25f, 50f), (25f, 50f), (-52f, 16f), (-36f, 47f), (36f, 47f) })
                    Tree(x * s, z * s, "KingDesertPalm", new Vector3(5.4f, 8f, 5.6f));
            }
            // Houses on the flanks: the garden's low walls' place, lanes either side of them.
            foreach (float x in new[] { -44f, 44f })
                ArenaKit.Box(root, "House", At(x, 0f, 3.1f), new Vector3(10f, 6.2f, 14f), Adobe, Quaternion.Euler(0f, x > 0f ? 0f : 180f, 0f),
                    art: "KingDesertHouse");

            // A hot afternoon: a high white sun, a pale dusty sky, warm haze.
            Air(new Vector3(48f, -55f, 0f), new Color(1f, 0.93f, 0.8f), 1.75f, new Color(0.93f, 0.84f, 0.7f), 0.0018f,
                new Color(0.66f, 0.78f, 0.92f), new Color(0.62f, 0.72f, 0.9f), new Color(1f, 0.87f, 0.7f), new Color(0.75f, 0.64f, 0.48f), 1.05f);
            Shadowless();
        }

        // ================= The ice castle =================

        void BuildIceCastle()
        {
            root = ArenaKit.Root("KingIce");
            ArenaKit.Box(root, "Floor", At(0f, 0f, -0.5f), new Vector3(HalfX * 2f + 4f, 1f, HalfZ * 2f + 4f), Snow, art: "KingIceFloor");
            Castles("KingIceWall", "KingIceTower", "KingIceGate", IceBlue);

            // The crystal on the frozen lake, a broken ring of ice blocks round it (a gap on each axis).
            ArenaKit.Box(root, "Crystal", At(0f, 0f, 5f), new Vector3(4.5f, 10f, 4.5f), IceBlue, art: "KingIceCrystal");
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    ArenaKit.Box(root, "IceBlock", At(sx * 11f, sz * 11f, 1.5f), new Vector3(2f, 3f, 10f), IceBlue,
                        Quaternion.LookRotation(new Vector3(sx, 0f, -sz)), art: "KingIceBlock");

            foreach (float s in new[] { -1f, 1f })
            {
                // The groves across the field: pines (their trunks to hit), an ice wall each side of the middle lane.
                foreach (float x in new[] { -52f, -45f, -38f, -12f, -6.5f, 6.5f, 12f, 38f, 45f, 52f })
                    Tree(x, s * (34f + (Mathf.Abs(x) % 3f)), "KingIcePine", new Vector3(5f, 9f, 5f), 0.9f);
                foreach (float x in new[] { -26f, 26f })
                    ArenaKit.Box(root, "IceBlock", At(x, s * 34f, 1.5f), new Vector3(2f, 3f, 10f), IceBlue, Quaternion.Euler(0f, 90f, 0f),
                        art: "KingIceBlock");
                // Pines along the castle approaches, snowmen keeping watch.
                foreach (var (x, z) in new[] { (-25f, 50f), (25f, 50f), (-53f, 52f), (53f, 40f), (-36f, 58f), (36f, 58f) })
                    Tree(x * s, z * s, "KingIcePine", new Vector3(5f, 9f, 5f), 0.9f);
                foreach (var (x, z) in new[] { (-24f, 5f), (30f, 46f) })
                    ArenaKit.Box(root, "Snowman", At(x * s, z * s, 1.5f), new Vector3(2f, 3f, 2f), Snow,
                        Quaternion.LookRotation(new Vector3(-x * s, 0f, -z * s)), art: "KingIceSnowman");
            }
            // Igloos on the flanks.
            foreach (var (x, z) in new[] { (-44f, 0f), (44f, 0f), (-46f, -14f), (46f, 14f) })
                ArenaKit.Box(root, "Igloo", At(x, z, 1.75f), new Vector3(6f, 3.5f, 6f), Snow, Quaternion.LookRotation(new Vector3(-x, 0f, 0f)),
                    art: "KingIceIgloo");

            // A clear cold day: a low white sun, a pale blue sky, cold bright haze; snow falling.
            Air(new Vector3(26f, 35f, 0f), new Color(0.92f, 0.96f, 1f), 1.45f, new Color(0.84f, 0.9f, 0.97f), 0.0024f,
                new Color(0.72f, 0.82f, 0.94f), new Color(0.68f, 0.78f, 0.96f), new Color(0.86f, 0.9f, 1f), new Color(0.78f, 0.82f, 0.9f), 1.1f);
            ArenaWeather.Snow(root, At(0f, 0f, 30f), new Vector3(HalfX * 2f + 20f, 1f, HalfZ * 2f + 20f));
            Shadowless();
        }

        // Flat markings cast no shadow.
        void Shadowless()
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>())
                if (r.bounds.size.y < 0.2f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}

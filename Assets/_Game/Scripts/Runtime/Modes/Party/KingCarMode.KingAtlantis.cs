using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Batık Atlantis, the king's fourth courtyard: sunlit shallow ruins under the sea. Two temples are the castles (their
    /// walls where every castle's are, so the kings' starts and the castle roads hold). Collapsed colonnades split the
    /// field into three lanes, and the middle one drops into a sunken plaza, 3 m down, with a ramp on each side and a
    /// giant two-faced statue head in the middle.
    /// <para>
    /// The plaza is railed (a low balustrade, its collider 2.4 m high) and its ramps walled, so the only ways in and out
    /// are the four ramps: a car can't fall in by accident, and neither a bot's road nor its straight line ever crosses
    /// the rim. The plaza's road points sit at its own floor, which <see cref="AtlantisNavigation"/> gives the graph.
    /// Fish, kelp, caustics and shafts (<see cref="KingAtlantisRig"/>) are looks only, with no colliders.
    /// </para>
    /// </summary>
    public partial class KingCarMode
    {
        const int AtlantisArena = 3;

        const float AtlantisPlazaHalf = 24f, AtlantisPlazaFloor = -3f;       // ArtSource/Maps/_build/KingAtlantis.py: the same
        const float AtlantisRampBottom = 12f, AtlantisRampHalf = 6f;
        const float AtlantisRailTop = 2.4f;                          // the rail's and the cheek walls' colliders over the field
        const float AtlantisSlabBottom = -4f;

        static readonly Color AtlantisStone = new(0.74f, 0.71f, 0.64f);  // #BDB5A2
        static readonly Color AtlantisSand = new(0.902f, 0.827f, 0.659f);

        bool atlantisModelled;

        void BuildAtlantis()
        {
            root = ArenaKit.Root("KingAtlantis");
            atlantisModelled = ArenaKit.HasModel("KingAtlantisFloor");
            var random = new System.Random(3113); // the same ruins on every machine
            var rig = root.gameObject.AddComponent<KingAtlantisRig>();

            AtlantisGround();
            AtlantisPlazaWorks();
            AtlantisTemples(rig);
            AtlantisEdge();
            AtlantisColonnades();
            AtlantisSideLanes();
            AtlantisDressing();
            AtlantisKelp(rig, random);
            AtlantisFarRuins();

            // Fish: round the head, along the lanes, one big slow school high over everything. None has a collider.
            rig.AddSchool(root, At(0f, 0f, 6.5f), 14f, 14f, 0.28f, "KingAtlantisFishB", new Vector3(0.29f, 0.62f, 0.95f), 12, random);
            rig.AddSchool(root, At(0f, 42f, 5f), 19f, 9f, -0.24f, "KingAtlantisFish", new Vector3(0.37f, 0.7f, 1.3f), 9, random);
            rig.AddSchool(root, At(0f, -42f, 5f), 19f, 9f, 0.22f, "KingAtlantisFishB", new Vector3(0.29f, 0.62f, 0.95f), 12, random);
            rig.AddSchool(root, At(44f, 10f, 6f), 10f, 36f, 0.16f, "KingAtlantisFish", new Vector3(0.37f, 0.7f, 1.3f), 9, random);
            rig.AddSchool(root, At(-44f, -10f, 6f), 10f, 36f, -0.17f, "KingAtlantisFish", new Vector3(0.37f, 0.7f, 1.3f), 9, random);
            rig.AddSchool(root, At(0f, 0f, 19f), 48f, 62f, 0.07f, "KingAtlantisFishB", new Vector3(0.58f, 1.24f, 1.9f), 15, random);

            // Sunlight through shallow water: a high pale sun, clear blue-green fog; the fog's colour behind everything.
            var sunAngles = new Vector3(72f, -32f, 0f);
            var water = new Color(0.11f, 0.5f, 0.58f);
            var air = new GameObject("Atmosphere");
            air.transform.SetParent(root, false);
            air.transform.position = center;
            air.AddComponent<DriftAtmosphere>().Within(480f).ClearToSky().Sky(Fx.SkyStyle.Underwater)
                .Configure(sunAngles, new Color(0.78f, 0.97f, 0.93f), 1.4f, water, 0.0046f, water,
                    new Color(0.5f, 0.84f, 0.88f), new Color(0.3f, 0.66f, 0.7f), new Color(0.2f, 0.42f, 0.42f), 1.15f);

            rig.SetMiddle(center);
            rig.Caustics(AtlantisFloors(), AtlantisRampQuads());
            rig.Shafts(center, sunAngles, HalfX - 2f, HalfZ - 2f, 18, random);

            // Bubbles rising off the sea floor: the snow's particles, sent up.
            var bubbles = ArenaWeather.Snow(root, At(0f, 0f, 0.5f), new Vector3(HalfX * 2f, 1f, HalfZ * 2f), 90f);
            if (bubbles)
            {
                var ps = bubbles.GetComponent<ParticleSystem>();
                var main = ps.main;
                main.gravityModifier = -0.035f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
                main.startColor = new Color(0.8f, 0.97f, 1f, 0.55f);
            }
            Shadowless();
        }

        // ================= The ground =================

        GameObject AtlantisArt(Transform parent, string name, Vector3 at, Vector3 size, string art, Quaternion? turn = null)
        {
            var piece = ArenaKit.Box(parent, name, at, size, AtlantisStone, turn, collider: false, art: art);
            if (!ArenaKit.HasModel(art)) piece.SetActive(false);
            return piece;
        }

        // A collider with no look of its own once the models are in (without them it shows, so the map still reads).
        GameObject AtlantisSolid(string name, Vector3 at, Vector3 size, Quaternion? turn = null, Color? plain = null)
        {
            var solid = ArenaKit.Box(root, name, at, size, plain ?? AtlantisStone, turn);
            solid.GetComponent<Renderer>().enabled = !atlantisModelled;
            return solid;
        }

        // A round post: a capsule the cars slide round, its model drawn apart.
        void AtlantisPost(float x, float z, float baseY, float diameter, float height)
        {
            var post = ArenaKit.Cylinder(root, "Post", At(x, z, baseY + height * 0.5f), diameter, height, AtlantisStone, collider: true);
            post.GetComponent<Renderer>().enabled = !atlantisModelled;
        }

        void AtlantisGround()
        {
            float thick = -AtlantisSlabBottom, midY = AtlantisSlabBottom * 0.5f;
            float outX = HalfX + 2f, outZ = HalfZ + 2f;
            foreach (float s in new[] { -1f, 1f })
            {
                float depth = outZ - AtlantisPlazaHalf;
                AtlantisSolid("Field", At(0f, s * (AtlantisPlazaHalf + depth * 0.5f), midY), new Vector3(outX * 2f, thick, depth), plain: AtlantisSand);
                float width = outX - AtlantisPlazaHalf;
                AtlantisSolid("Field", At(s * (AtlantisPlazaHalf + width * 0.5f), 0f, midY), new Vector3(width, thick, AtlantisPlazaHalf * 2f), plain: AtlantisSand);
            }
            AtlantisSolid("PlazaFloor", At(0f, 0f, AtlantisPlazaFloor - 0.5f), new Vector3(AtlantisPlazaHalf * 2f + 1f, 1f, AtlantisPlazaHalf * 2f + 1f), plain: AtlantisSand);
            AtlantisArt(root, "Floor", At(0f, 0f, -0.5f), new Vector3(outX * 2f, 1f, outZ * 2f), "KingAtlantisFloor");
            // The sea bed round everything, far below the mode's fall check.
            ArenaKit.Box(root, "SeaBed", At(0f, 0f, -26.5f), new Vector3(1700f, 1f, 1700f), new Color(0.28f, 0.52f, 0.5f), collider: false);
        }

        // A box on one side of the plaza: (x, z) as on the +Z side, turned k quarters round the middle.
        void AtlantisPlazaBox(string name, int k, float x, float z, float sizeX, float sizeZ)
        {
            for (int i = 0; i < k; i++) (x, z) = (-z, x);
            if (k % 2 == 1) (sizeX, sizeZ) = (sizeZ, sizeX);
            float bottom = AtlantisPlazaFloor;
            AtlantisSolid(name, At(x, z, (bottom + AtlantisRailTop) * 0.5f), new Vector3(sizeX, AtlantisRailTop - bottom, sizeZ));
        }

        void AtlantisPlazaWorks()
        {
            AtlantisArt(root, "Plaza", At(0f, 0f, (AtlantisPlazaFloor + 1.2f) * 0.5f), new Vector3(AtlantisPlazaHalf * 2f + 2f, 1.2f - AtlantisPlazaFloor, AtlantisPlazaHalf * 2f + 2f), "KingAtlantisPlaza");

            float run = AtlantisPlazaHalf - AtlantisRampBottom, drop = -AtlantisPlazaFloor;
            float slope = Mathf.Sqrt(run * run + drop * drop);
            const float deep = 6f, past = 2f; // below the top surface; on past its foot, under the floor
            for (int k = 0; k < 4; k++)
            {
                // The ramp: a thick slab whose top is the slope itself, from the rim (y 0) to the floor; nothing to drive under.
                var outward = Quaternion.Euler(0f, k * -90f, 0f) * Vector3.forward;
                Vector3 rim = At(0f, 0f) + outward * AtlantisPlazaHalf;
                Vector3 downSlope = (-outward * run + Vector3.down * drop) / slope;
                Vector3 normal = Vector3.Cross(downSlope, Vector3.Cross(Vector3.up, downSlope)).normalized;
                if (normal.y < 0f) normal = -normal;
                Vector3 middle = rim + downSlope * ((slope + past) * 0.5f) - normal * (deep * 0.5f);
                AtlantisSolid("Ramp", middle, new Vector3(AtlantisRampHalf * 2f, deep, slope + past), Quaternion.LookRotation(downSlope, normal));

                // The rail either side of the opening, the corner post, the cheek walls down the ramp.
                foreach (float sx in new[] { -1f, 1f })
                {
                    AtlantisPlazaBox("Rail", k, sx * 15.5f, AtlantisPlazaHalf + 0.5f, 17f, 1f);
                    AtlantisPlazaBox("Cheek", k, sx * (AtlantisRampHalf + 0.5f), 18.25f, 1f, 13.5f);
                }
                AtlantisPlazaBox("RailPost", k, AtlantisPlazaHalf + 0.5f, AtlantisPlazaHalf + 0.5f, 1f, 1f);
            }

            // The head: drawn 10 x 8 x 10 on the floor, an octagon of two boxes to hit.
            float headY = AtlantisPlazaFloor + 4f;
            AtlantisArt(root, "Head", At(0f, 0f, headY - 0.01f), new Vector3(10f, 8f, 10f), "KingAtlantisHead");
            AtlantisSolid("HeadSolid", At(0f, 0f, headY), new Vector3(9f, 8f, 9f));
            AtlantisSolid("HeadSolid", At(0f, 0f, headY), new Vector3(9f, 8f, 9f), Quaternion.Euler(0f, 45f, 0f));
        }

        // The floors the caustics lie on, at floor height.
        IEnumerable<(float x0, float x1, float z0, float z1, float y)> AtlantisFloors()
        {
            float cx = center.x, cz = center.z, y = center.y;
            yield return (cx - HalfX, cx + HalfX, cz + AtlantisPlazaHalf, cz + HalfZ, y);
            yield return (cx - HalfX, cx + HalfX, cz - HalfZ, cz - AtlantisPlazaHalf, y);
            yield return (cx + AtlantisPlazaHalf, cx + HalfX, cz - AtlantisPlazaHalf, cz + AtlantisPlazaHalf, y);
            yield return (cx - HalfX, cx - AtlantisPlazaHalf, cz - AtlantisPlazaHalf, cz + AtlantisPlazaHalf, y);
            yield return (cx - AtlantisPlazaHalf, cx + AtlantisPlazaHalf, cz - AtlantisPlazaHalf, cz + AtlantisPlazaHalf, y + AtlantisPlazaFloor);
        }

        IEnumerable<(Vector3 a, Vector3 b, Vector3 c, Vector3 d)> AtlantisRampQuads()
        {
            for (int k = 0; k < 4; k++)
            {
                Vector3 Turned(float x, float y, float z)
                {
                    for (int i = 0; i < k; i++) (x, z) = (-z, x);
                    return At(x, z, y);
                }
                // Faces up from this order: the same turning sense on all four.
                yield return (Turned(AtlantisRampHalf, 0f, AtlantisPlazaHalf), Turned(AtlantisRampHalf, AtlantisPlazaFloor, AtlantisRampBottom), Turned(-AtlantisRampHalf, AtlantisPlazaFloor, AtlantisRampBottom), Turned(-AtlantisRampHalf, 0f, AtlantisPlazaHalf));
            }
        }

        // ================= The temples: the castles' walls where they always are =================

        void AtlantisTemples(KingAtlantisRig rig)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                var facing = Quaternion.LookRotation(new Vector3(0f, 0f, -s));
                AtlantisArt(root, "Temple", At(0f, s * 71.95f, 7f - 0.01f), new Vector3(46f, 14f, 25.9f), "KingAtlantisTemple", facing);

                float front = s * (HalfZ - 23f);
                foreach (float sx in new[] { -1f, 1f })
                {
                    AtlantisSolid("TempleWall", At(sx * 13.5f, front, 3f), new Vector3(13f, 6f, 1.5f));
                    AtlantisSolid("TempleWall", At(sx * 20f, s * 73.5f, 3f), new Vector3(1.5f, 6f, 23f));
                    AtlantisSolid("TempleTower", At(sx * 20f, front, 6f), new Vector3(6f, 12f, 6f));
                    AtlantisPost(sx * 8f, s * 60.2f, 0f, 1.7f, 8f);
                    foreach (float d in new[] { 68f, 74f, 80f })
                        AtlantisPost(sx * 17f, s * d, 0f, 1.9f, 7f);
                }
                AtlantisSolid("TempleBack", At(0f, s * 84.15f, 3f), new Vector3(38.5f, 6f, 1.5f));

                // The team's banners, its throne, and over the pediment a turning beacon of its colour.
                string banner = s < 0f ? "KingBannerRed" : "KingBannerBlue";
                Color color = s < 0f ? (Color)Red : Blue;
                foreach (float x in new[] { -10f, 10f })
                    ArenaKit.Box(root, "Banner", At(x, front - s * 0.9f, 3.5f), new Vector3(2f, 4f, 0.2f), color, facing, collider: false, art: banner);
                ArenaKit.Box(root, "Throne", At(0f, s * (HalfZ - 4f), 1.24f), new Vector3(3f, 2.5f, 2f), Gold, facing, art: "KingThrone");

                var beacon = ArenaKit.Box(root, "Beacon", At(0f, s * 61.2f, 16f), new Vector3(1.5f, 1.5f, 1.5f), color, collider: false);
                var glow = beacon.GetComponent<Renderer>();
                glow.sharedMaterial = rig.Own(ArenaKit.Glow(new Color(color.r, color.g, color.b, 0.9f), 2.4f));
                glow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rig.AddBeacon(beacon.transform);
            }
        }

        // ================= The edge =================

        void AtlantisEdge()
        {
            float runZ = HalfZ * 2f + 3f, runX = HalfX * 2f;
            foreach (float s in new[] { -1f, 1f })
            {
                // Colliders in one piece; the art in pieces laid end to end, the long walls past the short ones' ends.
                AtlantisSolid("EdgeWall", At(s * (HalfX + 0.75f), 0f, 3f), new Vector3(1.5f, 6f, runZ));
                AtlantisSolid("EdgeWall", At(0f, s * (HalfZ + 0.75f), 3f), new Vector3(runX, 6f, 1.5f));
                AtlantisWallArt(At(s * (HalfX + 0.75f), 0f, 3f - 0.01f), runZ, true);
                AtlantisWallArt(At(0f, s * (HalfZ + 0.75f), 3f - 0.01f), runX, false);

                // The shell: nothing gets over the walls or lands on them.
                var shellX = ArenaKit.Box(root, "Shell", At(s * (HalfX + 0.5f), 0f, 18f), new Vector3(1f, 24f, runZ), AtlantisStone);
                shellX.GetComponent<Renderer>().enabled = false;
                var shellZ = ArenaKit.Box(root, "Shell", At(0f, s * (HalfZ + 0.5f), 18f), new Vector3(runX + 2f, 24f, 1f), AtlantisStone);
                shellZ.GetComponent<Renderer>().enabled = false;
            }
            var lid = ArenaKit.Box(root, "ShellLid", At(0f, 0f, 30.5f), new Vector3(HalfX * 2f + 6f, 1f, HalfZ * 2f + 6f), AtlantisStone);
            lid.GetComponent<Renderer>().enabled = false;
        }

        void AtlantisWallArt(Vector3 middle, float length, bool alongZ)
        {
            int pieces = Mathf.Max(1, Mathf.RoundToInt(length / 10f));
            float piece = length / pieces;
            Vector3 along = alongZ ? Vector3.forward : Vector3.right;
            var turn = alongZ ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            for (int i = 0; i < pieces; i++)
                AtlantisArt(root, "Wall", middle + along * ((i + 0.5f) * piece - length * 0.5f), new Vector3(1.8f, 6f, piece), "KingAtlantisWall", turn);
        }

        // ================= The field =================

        const float AtlantisColonnadeX = 26f;

        // A column on the colonnade line (whole or snapped off: the same footing, the same place to hit).
        void AtlantisColumn(float x, float z, bool whole, float baseY = 0f)
        {
            float height = whole ? 9f : 3.6f;
            AtlantisArt(root, whole ? "Column" : "ColumnBroken", At(x, z, baseY + height * 0.5f - 0.01f), new Vector3(2.4f, height, 2.4f),
                whole ? "KingAtlantisColumn" : "KingAtlantisColumnBroken", Quaternion.Euler(0f, Mathf.Abs(x * 13f + z * 7f) % 360f, 0f));
            AtlantisPost(x, z, baseY, 2f, height);
        }

        void AtlantisLintel(float x, float z)
        {
            AtlantisArt(root, "Lintel", At(x, z, 9.02f + 0.8f), new Vector3(2f, 1.6f, 8.4f), "KingAtlantisLintel");
        }

        void AtlantisColonnades()
        {
            // The stations at every corner of the field are the same (28, 34, 40, a gap to cross by, then 52); which are
            // still standing differs, so no two look alike. Whole neighbours keep their lintel.
            foreach (var (sx, sz, a, b, c, d, lintel) in new[]
                     {
                         (1f, 1f, true, true, false, true, 31f),
                         (-1f, 1f, false, true, true, false, 37f),
                         (1f, -1f, false, true, true, true, 37f),
                         (-1f, -1f, true, true, false, false, 31f),
                     })
            {
                AtlantisColumn(sx * AtlantisColonnadeX, sz * 28f, a);
                AtlantisColumn(sx * AtlantisColonnadeX, sz * 34f, b);
                AtlantisColumn(sx * AtlantisColonnadeX, sz * 40f, c);
                AtlantisColumn(sx * AtlantisColonnadeX, sz * 52f, d);
                AtlantisLintel(sx * AtlantisColonnadeX, sz * lintel);
                // Two stumps in the middle lane, either side of the way to the ramp.
                AtlantisColumn(sx * 13f, sz * 31f, false);
            }
        }

        void AtlantisSideLanes()
        {
            foreach (float sx in new[] { -1f, 1f })
            {
                // A broken arch over each side lane at the middle line: through it, or inside or outside its piers.
                AtlantisArt(root, "Arch", At(sx * 44f, 0f, 4.5f - 0.01f), new Vector3(17f, 9f, 3f), "KingAtlantisArch", Quaternion.Euler(0f, sx > 0f ? 0f : 180f, 0f));
                foreach (float side in new[] { -1f, 1f })
                    AtlantisSolid("ArchPier", At(sx * 44f + side * 7f, 0f, 3.5f), new Vector3(3f, 7f, 3f));

                foreach (float sz in new[] { -1f, 1f })
                {
                    // Fallen columns, cover across the lane and along the wall.
                    ArenaKit.Box(root, "Fallen", At(sx * 44f, sz * 30f, 1.05f - 0.02f), new Vector3(2.2f, 2.1f, 10f), AtlantisStone,
                        Quaternion.Euler(0f, 90f + sx * sz * 12f, 0f), art: "KingAtlantisFallen");
                    ArenaKit.Box(root, "Fallen", At(sx * 52f, sz * 14f, 1.05f - 0.02f), new Vector3(2.2f, 2.1f, 10f), AtlantisStone,
                        Quaternion.Euler(0f, sx * sz * 8f, 0f), art: "KingAtlantisFallen");
                }
            }
        }

        // Corals and jars, solid, out of everybody's way: against the walls, in the corners of the plaza and the courts.
        void AtlantisDressing()
        {
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                foreach (var (x, z) in new[] { (57f, 70f), (57f, 50f), (57f, 25f), (54f, 82f), (29f, 82f) })
                    AtlantisCoral(sx * x, sz * z, 0f);
                AtlantisCoral(sx * 21f, sz * 21f, AtlantisPlazaFloor);
                AtlantisJar(sx * 58f, sz * 8f);
                AtlantisJar(sx * 8f, sz * 82.2f);
                AtlantisJar(sx * 22f, sz * 79f + sz * 3f);
            }
        }

        void AtlantisCoral(float x, float z, float y)
        {
            var turn = Quaternion.Euler(0f, Mathf.Abs(x * 29f + z * 17f) % 360f, 0f);
            AtlantisArt(root, "Coral", At(x, z, y + 2.35f * 0.5f - 0.01f), new Vector3(4f, 2.35f, 4f), "KingAtlantisCoral", turn);
            AtlantisSolid("CoralSolid", At(x, z, y + 0.75f), new Vector3(3f, 1.5f, 3f), turn);
        }

        void AtlantisJar(float x, float z)
        {
            AtlantisArt(root, "Amphora", At(x, z, 1f - 0.01f), new Vector3(1.2f, 2f, 1.2f), "KingAtlantisAmphora");
            AtlantisPost(x, z, 0f, 1f, 2f);
        }

        void AtlantisKelp(KingAtlantisRig rig, System.Random random)
        {
            float Between(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            void One(float x, float z, float y)
            {
                var pivot = new GameObject("Kelp").transform;
                pivot.SetParent(root, false);
                pivot.position = At(x, z, y - 0.01f);
                float height = Between(4.5f, 9.5f), width = height / 7f;
                var turn = Quaternion.Euler(0f, Between(0f, 360f), 0f);
                AtlantisArt(pivot, "KelpPlant", pivot.position + Vector3.up * height * 0.5f, new Vector3(1.95f * width, height, 1.23f * width), "KingAtlantisKelp", turn);
                rig.AddKelp(pivot, Between(0f, 6.28f), Between(5f, 9f));
            }

            foreach (float s in new[] { -1f, 1f })
            {
                for (int i = 0; i < 14; i++) One(s * Between(55f, 59f), Between(-84f, 84f), 0f);       // along the long walls
                for (int i = 0; i < 6; i++) One(s * Between(25f, 58f), 83f, 0f);                      // behind the temples
                for (int i = 0; i < 6; i++) One(s * Between(25f, 58f), -83f, 0f);
                foreach (float z in new[] { -40f, -28f, 28f, 40f })                                   // at the colonnades' feet
                    One(s * (AtlantisColonnadeX + Between(1.5f, 3.5f)), z + Between(-2f, 2f), 0f);
                foreach (float z in new[] { -1f, 1f })                                                // the plaza's corners
                    for (int i = 0; i < 3; i++) One(s * Between(16f, 23f), z * Between(16f, 23f), AtlantisPlazaFloor);
            }
        }

        // Far shapes on the sea bed, past the walls: the rest of the drowned city, in the haze. No colliders.
        void AtlantisFarRuins()
        {
            const float bed = -26f;
            foreach (float s in new[] { -1f, 1f })
            {
                AtlantisArt(root, "FarTemple", At(0f, s * 245f, bed + 25f), new Vector3(150f, 50f, 82f), "KingAtlantisTemple", Quaternion.LookRotation(new Vector3(0f, 0f, -s)));
                AtlantisArt(root, "FarArch", At(s * 170f, s * 20f, bed + 24f), new Vector3(90f, 48f, 16f), "KingAtlantisArch", Quaternion.Euler(0f, 90f, 0f));
                foreach (var (x, z, whole) in new[]
                         {
                             (110f, 40f, true), (120f, -35f, false), (150f, 95f, true), (165f, -110f, true), (95f, 140f, false), (70f, -170f, true), (125f, 165f, true),
                         })
                {
                    float height = whole ? 66f : 26f;
                    AtlantisArt(root, "FarColumn", At(s * x, s * z, bed + height * 0.5f), new Vector3(18f, height, 18f), whole ? "KingAtlantisColumn" : "KingAtlantisColumnBroken");
                }
                foreach (var (x, z) in new[] { (100f, -100f), (135f, 15f), (80f, 125f) })
                    AtlantisArt(root, "FarCoral", At(s * x, s * z, bed + 11f), new Vector3(46f, 22f, 46f), "KingAtlantisCoral", Quaternion.Euler(0f, x, 0f));
            }
        }

        // ================= Bot roads =================

        /// <summary>
        /// The road graph, built from the courtyard as it stands. Points at their own heights (a car's position plus the graph's
        /// sweep clears the ramps), so the plaza's are on its floor and the graph only links them through the ramps' tops.
        /// </summary>
        BotNavGraph AtlantisNavigation()
        {
            var points = new List<Vector3>();
            void Field(float x, float z) => points.Add(At(x, z, 0.5f));
            void Plaza(float x, float z) => points.Add(At(x, z, AtlantisPlazaFloor + 0.5f));

            foreach (float s in new[] { -1f, 1f })
            {
                // In the temple, through its gate, round its outside: as in every courtyard.
                foreach (var (x, z) in new[]
                         {
                             (0f, 74f), (-12f, 70f), (12f, 70f), (-12f, 79f), (12f, 79f),
                             (0f, 66f), (0f, 56f),
                             (-30f, 56f), (30f, 56f), (-40f, 74f), (40f, 74f), (-50f, 45f), (50f, 45f),
                         })
                    Field(x, s * z);

                // The middle lane: the ramp's top, round the stumps, up to the gate.
                foreach (var (x, z) in new[] { (0f, 27f), (0f, 35f), (-20f, 31f), (20f, 31f), (-15f, 42f), (15f, 42f), (0f, 46f), (-19f, 52f), (19f, 52f) })
                    Field(x, s * z);

                foreach (float sx in new[] { -1f, 1f })
                {
                    // The gap in the colonnade, then down the side lane past the fallen columns.
                    foreach (var (x, z) in new[] { (26f, 46f), (33f, 42f), (44f, 42f), (33f, 28f), (33f, 12f), (44f, 18f), (44f, 12f), (56f, 12f), (53f, 26f) })
                        Field(sx * x, s * z);
                    // The plaza's floor, either side of the head.
                    Plaza(sx * 10f, s * 10f);
                }
                Plaza(0f, s * 10f);
            }
            // The middle line: the side ramps' tops, through the arch and either side of it; the plaza's floor at the ramps' feet.
            foreach (float sx in new[] { -1f, 1f })
            {
                Field(sx * 27f, 0f);
                Field(sx * 44f, 0f);
                Field(sx * 56f, 0f);
                Plaza(sx * 10f, 0f);
            }
            return new BotNavGraph(points);
        }
    }
}

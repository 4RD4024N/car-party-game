using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>"Turnuva Meydanı": jousting courtyard split by a low tilt into two lanes; art from ArtSource/Maps/_build/KingJoust.py, motion in <see cref="KingJoustRig"/>.</summary>
    public partial class KingCarMode
    {
        const string JoustName = "Turnuva Meydanı";

        const float JoustPalisadeHeight = 3f, JoustKeepHeight = 6f, JoustWallThick = 1.5f;
        const float JoustSink = 0.01f;
        const float JoustLandBelow = 2f;  // meadow outside, under the field's floor (underside at -1)
        const float JoustShellTop = 26f;

        // tilt runs along z at x = 0, z -40 to 40: sections (from, to, pieces); gaps 8 m wide (6.6 m clear of posts) at z -26, 0, 26
        static readonly (float from, float to, int pieces)[] JoustTiltSections =
        {
            (-40f, -30f, 1), (-22f, -4f, 2), (4f, 22f, 2), (30f, 40f, 1),
        };

        // from KingJoust_report.json: the crowd's box in the stand's space, and the land's
        const float JoustStandCentreY = 7.5f;
        const float JoustCrowdOffsetX = 0.65f, JoustCrowdCentreY = 6.925f;
        static readonly Vector3 JoustStandSize = new(12f, 15f, 40f), JoustCrowdSize = new(7.4f, 6.15f, 37.56f);
        static readonly Vector3 JoustLandSize = new(1400f, 125.402f, 1400f);
        const float JoustLandCentreY = 62.087f;
        static readonly Vector3 JoustCloudSize = new(66.8f, 18f, 97.5f);

        static readonly Color JoustGrass = new(0.341f, 0.6f, 0.251f);
        static readonly Color JoustWood = new(0.478f, 0.353f, 0.235f);
        static readonly Color JoustStone = new(0.62f, 0.62f, 0.596f);
        static readonly Color JoustCloth = new(0.784f, 0.251f, 0.227f);
        static readonly Color JoustHay = new(0.859f, 0.722f, 0.361f);

        // the tilt's three gaps and the crossing either side of the middle one; the tilt blocks every other link
        // across x = 0 (the bots' sweep runs 0.9 to 3.1 m above the floor, the tilt is 1.6 m high)
        static readonly (float x, float z)[] JoustRoadPoints =
        {
            (0f, 0f), (0f, 26f), (0f, -26f),
            (-12f, 0f), (12f, 0f), (-24f, 0f), (24f, 0f), (-42f, 0f), (42f, 0f), (-54f, 0f), (54f, 0f),
        };

        static readonly (float x, float z)[] JoustHalfPoints =
        {
            (0f, 46f), (-12f, 46f), (12f, 46f),
            (-12f, 26f), (12f, 26f), (-24f, 26f), (24f, 26f),
            (-25f, 13f), (25f, 13f), (-25f, 38f), (25f, 38f),
            (-24f, 44f), (24f, 44f),
            (-42f, 13f), (42f, 13f), (-42f, 26f), (42f, 26f), (-42f, 38f), (42f, 38f),
            (-56f, 12f), (56f, 12f), (-56f, 38f), (56f, 38f),
        };

        void BuildKingJoust()
        {
            root = ArenaKit.Root("KingJoust");
            var rig = root.gameObject.AddComponent<KingJoustRig>();

            ArenaKit.Box(root, "Floor", At(0f, 0f, -0.5f), new Vector3(HalfX * 2f + 4f, 1f, HalfZ * 2f + 4f), JoustGrass, art: "KingJoustFloor");
            JoustOuterWall(rig);
            foreach (float s in new[] { -1f, 1f }) JoustCastle(s, rig);
            JoustTilt(rig);
            JoustField(rig);
            JoustShell();
            JoustOutside(rig);

            var air = new GameObject("Atmosphere");
            air.transform.SetParent(root, false);
            air.transform.position = center;
            air.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky()
                .Configure(new Vector3(54f, -38f, 0f), new Color(1f, 0.95f, 0.84f), 1.7f, new Color(0.74f, 0.86f, 0.98f), 0.0011f,
                    new Color(0.5f, 0.73f, 0.97f), new Color(0.58f, 0.76f, 1f), new Color(0.95f, 0.92f, 0.82f), new Color(0.44f, 0.56f, 0.32f), 1.1f);
        }

        // laid at exactly its length: the models have no end faces, so no joint flickers
        void JoustLaid(Vector3 middle, float length, int pieces, bool alongZ, string art, Color color, float height)
        {
            float piece = length / pieces;
            Vector3 along = alongZ ? Vector3.forward : Vector3.right;
            var turn = alongZ ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            for (int i = 0; i < pieces; i++)
            {
                Vector3 at = middle + along * ((i + 0.5f) * piece - length * 0.5f);
                ArenaKit.Box(root, "Wall", at + Vector3.up * (height * 0.5f - JoustSink), new Vector3(JoustWallThick, height, piece), color, turn, art: art);
            }
        }

        // palisade: each flank, and each end from the castle's back wall to the corner; a post closes each corner
        void JoustOuterWall(KingJoustRig rig)
        {
            const float offset = JoustWallThick * 0.5f;
            float inner = 20f + offset;
            foreach (float sx in new[] { -1f, 1f })
            {
                JoustLaid(At(sx * (HalfX + offset), 0f), HalfZ * 2f, 17, true, "KingJoustWall", JoustWood, JoustPalisadeHeight);
                foreach (float sz in new[] { -1f, 1f })
                {
                    JoustLaid(At(sx * (inner + HalfX) * 0.5f, sz * (HalfZ + offset)), HalfX - inner, 4, false, "KingJoustWall", JoustWood, JoustPalisadeHeight);
                    ArenaKit.Box(root, "CornerPost", At(sx * (HalfX + offset), sz * (HalfZ + offset), 2.2f - JoustSink), new Vector3(2.2f, 4.4f, 2.2f), JoustWood,
                        art: "KingJoustTiltPost");
                }
            }

            foreach (float sx in new[] { -1f, 1f })
                for (int i = 0; i <= 8; i++)
                {
                    float z = -80f + i * 20f;
                    JoustPole(At(sx * (HalfX + offset), z), rig);
                    if (i < 8) JoustBunting(At(sx * (HalfX + offset), z + 10f), 20f, true, rig);
                }
            foreach (float sz in new[] { -1f, 1f })
                foreach (float sx in new[] { -1f, 1f })
                {
                    float z = sz * (HalfZ + offset);
                    JoustPole(At(sx * 40f, z), rig);
                    JoustPole(At(sx * (HalfX + offset), z), rig);
                    JoustBunting(At(sx * 31f, z), 18f, false, rig);
                    JoustBunting(At(sx * (40f + HalfX + offset) * 0.5f, z), HalfX + offset - 40f, false, rig);
                }
        }

        void JoustPole(Vector3 foot, KingJoustRig rig)
        {
            if (!ArenaKit.HasModel("KingJoustPole")) return;
            ArenaKit.Box(root, "Pole", foot + Vector3.up * 5.4f, new Vector3(0.3f, 6f, 0.3f), JoustWood, collider: false, art: "KingJoustPole");
            JoustFlag(foot + Vector3.up * 7.5f, new Vector3(0.5f, 1.4f, 3f), rig);
        }

        void JoustBunting(Vector3 middleFoot, float length, bool alongZ, KingJoustRig rig)
        {
            if (!ArenaKit.HasModel("KingJoustBunting")) return;
            // top at the ends reaches the poles at 6.6 m; the sag's lowest tip is 5 m up, clear of cars
            var turn = alongZ ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            var line = ArenaKit.Box(root, "Bunting", middleFoot + Vector3.up * 5.8f, new Vector3(0.12f, 1.6f, length), JoustCloth, turn, collider: false, art: "KingJoustBunting");
            JoustNoShadow(line);
            rig.AddBunting(line.transform);
        }

        void JoustFlag(Vector3 hoist, Vector3 size, KingJoustRig rig)
        {
            bool blue = hoist.z > center.z;
            string art = blue ? "KingJoustPennantBlue" : "KingJoustPennant";
            if (!ArenaKit.HasModel(art)) return;
            var hinge = new GameObject("Pennant").transform;
            hinge.SetParent(root, false);
            hinge.SetPositionAndRotation(hoist, Quaternion.Euler(0f, 78f, 0f));
            var cloth = ArenaKit.Box(hinge, "Cloth", hoist + hinge.forward * size.z * 0.5f, size, JoustCloth, hinge.rotation, collider: false, art: art);
            JoustNoShadow(cloth);
            rig.AddFlag(hinge, cloth.transform);
        }

        void JoustCastle(float s, KingJoustRig rig)
        {
            float front = s * (HalfZ - 23f), back = s * HalfZ;
            const float offset = JoustWallThick * 0.5f;
            foreach (float sx in new[] { -1f, 1f })
            {
                JoustLaid(At(sx * 20f, (front + back) * 0.5f), 23f, 3, true, "KingJoustKeepWall", JoustStone, JoustKeepHeight);
                JoustLaid(At(sx * 13.75f, front), 12.5f, 2, false, "KingJoustKeepWall", JoustStone, JoustKeepHeight); // from 7.5, inside the jamb, to 20, inside the tower
                ArenaKit.Box(root, "Tower", At(sx * 20f, front, 9.5f - JoustSink), new Vector3(6f, 19f, 6f), JoustStone, art: "KingJoustTower");
                JoustFlag(At(sx * 20f, front, 17.7f), new Vector3(0.5f, 1.4f, 3f), rig);

                ArenaKit.Box(root, "Tower", At(sx * 20f, back + s * offset, 6.33f - JoustSink), new Vector3(4f, 12.66f, 4f), JoustStone, art: "KingJoustTower");
                JoustFlag(At(sx * 20f, back + s * offset, 11.8f), new Vector3(0.35f, 0.95f, 2f), rig);

                JoustSolid("Jamb", At(sx * 8f, front, 4f), new Vector3(2f, 8f, 2.4f));
            }
            JoustLaid(At(0f, back + s * offset), 41.5f, 5, false, "KingJoustKeepWall", JoustStone, JoustKeepHeight);

            var facing = Quaternion.LookRotation(new Vector3(0f, 0f, -s));
            ArenaKit.Box(root, "Gate", At(0f, front, 4.5f - JoustSink), new Vector3(18f, 9f, 2.4f), JoustStone, facing, collider: false, art: "KingJoustGate");
            string banner = s < 0f ? "KingBannerRed" : "KingBannerBlue";
            Color color = s < 0f ? (Color)Red : Blue;
            foreach (float x in new[] { -13f, 13f })
                ArenaKit.Box(root, "Banner", At(x, front - s * 0.9f, 3.5f), new Vector3(2f, 4f, 0.2f), color, facing, collider: false, art: banner);
            ArenaKit.Box(root, "Throne", At(0f, back - s * 4f, 1.25f), new Vector3(3f, 2.5f, 2f), Gold, facing, art: "KingThrone");
        }

        void JoustTilt(KingJoustRig rig)
        {
            const float height = 1.6f;
            foreach (var (from, to, pieces) in JoustTiltSections)
            {
                float piece = (to - from) / pieces;
                for (int i = 0; i < pieces; i++)
                    ArenaKit.Box(root, "Tilt", At(0f, from + (i + 0.5f) * piece, height * 0.5f - JoustSink), new Vector3(0.9f, height, piece), JoustWood,
                        art: "KingJoustTilt");
                foreach (float z in new[] { from, to })
                {
                    ArenaKit.Box(root, "TiltPost", At(0f, z, 2.2f - JoustSink), new Vector3(1.4f, 4.4f, 1.4f), JoustWood, art: "KingJoustTiltPost");
                    JoustFlag(At(0f, z, 3.8f), new Vector3(0.3f, 0.9f, 1.8f), rig);
                }
            }
        }

        void JoustField(KingJoustRig rig)
        {
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    JoustTent(sx * 34f, sz * 13f, sx);
                    JoustTent(sx * 34f, sz * 38f, sx);
                    JoustTent(sx * 50f, sz * 25f, sx);

                    // hay beside the tilt, kept off the gap roads (x 12) and the spawns
                    ArenaKit.Box(root, "Hay", At(sx * 8f, sz * 14f, 0.75f - JoustSink), new Vector3(2f, 1.5f, 3f), JoustHay,
                        Quaternion.Euler(0f, sx * sz * 12f, 0f), art: "KingJoustHay");
                    ArenaKit.Box(root, "Hay", At(sx * 8f, sz * 33f, 0.75f - JoustSink), new Vector3(2f, 1.5f, 3f), JoustHay,
                        Quaternion.Euler(0f, -sx * sz * 9f, 0f), art: "KingJoustHay");
                    ArenaKit.Box(root, "Hay", At(sx * 22f, sz * 50f, 0.75f - JoustSink), new Vector3(2f, 1.5f, 3f), JoustHay,
                        Quaternion.Euler(0f, 90f, 0f), art: "KingJoustHay");

                    ArenaKit.Box(root, "Lances", At(sx * 20f, sz * 40f, 2.5f - JoustSink), new Vector3(1.2f, 5f, 3f), JoustWood, art: "KingJoustLances");
                    ArenaKit.Box(root, "Lances", At(sx * 44f, sz * 8f, 2.5f - JoustSink), new Vector3(1.2f, 5f, 3f), JoustWood, art: "KingJoustLances");

                    // quintain per lane: post to hit, arm turning over the cars' heads (no collider)
                    ArenaKit.Box(root, "Quintain", At(sx * 22f, sz * 13f, 1.8f - JoustSink), new Vector3(1.6f, 3.6f, 1.6f), JoustWood, art: "KingJoustQuintain");
                    if (ArenaKit.HasModel("KingJoustQuintainArm"))
                    {
                        var arm = ArenaKit.Box(root, "QuintainArm", At(sx * 22f, sz * 13f, 3.7f), new Vector3(0.5f, 1.4f, 6f), JoustWood, collider: false, art: "KingJoustQuintainArm");
                        rig.AddSpinner(arm.transform, sx * sz * 42f);
                    }
                }
        }

        // pavilion: the model's primitive cylinder as a convex collider (a box sticks out a metre at the corners, a capsule lets a car under the foot)
        void JoustTent(float x, float z, float towardOutside)
        {
            var facing = Quaternion.LookRotation(new Vector3(-towardOutside, 0f, 0f));
            var tent = ArenaKit.Cylinder(root, "Tent", At(x, z, 3.5f - JoustSink), 6f, 7f, JoustCloth, art: "KingJoustTent");
            tent.transform.rotation = facing;
            var solid = tent.AddComponent<MeshCollider>();
            solid.sharedMesh = tent.GetComponent<MeshFilter>().sharedMesh;
            solid.convex = true;
        }

        // invisible solids on top of and round the walls, up to the ceiling
        void JoustShell()
        {
            const float thick = 1f;
            float x = HalfX + JoustWallThick + thick * 0.5f, z = HalfZ + JoustWallThick + thick * 0.5f;
            foreach (float s in new[] { -1f, 1f })
            {
                JoustSolid("Shell", At(s * x, 0f, JoustShellTop * 0.5f), new Vector3(thick, JoustShellTop, (z + thick) * 2f));
                JoustSolid("Shell", At(0f, s * z, JoustShellTop * 0.5f), new Vector3((x + thick) * 2f, JoustShellTop, thick));
            }
            JoustSolid("Ceiling", At(0f, 0f, JoustShellTop + 0.5f), new Vector3((x + thick) * 2f, 1f, (z + thick) * 2f));
        }

        void JoustSolid(string name, Vector3 at, Vector3 size, Quaternion? turn = null)
        {
            var solid = new GameObject(name);
            solid.transform.SetParent(root, false);
            solid.transform.SetPositionAndRotation(at, turn ?? Quaternion.identity);
            solid.AddComponent<BoxCollider>().size = size;
        }

        void JoustOutside(KingJoustRig rig)
        {
            float land = -JoustLandBelow;
            foreach (float sx in new[] { -1f, 1f })
            {
                // fronts stop 0.5 m short of the palisade's outer face (x 61.5)
                float x = sx * 68f;
                var facing = sx < 0f ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                foreach (float z in new[] { -42f, 0f, 42f })
                {
                    if (!ArenaKit.HasModel("KingJoustStand")) continue;
                    string art = z == 0f ? "KingJoustStandRoyal" : "KingJoustStand";
                    ArenaKit.Box(root, "Stand", At(x, z, land + JoustStandCentreY), JoustStandSize, JoustWood, facing, collider: false, art: art);
                    if (!ArenaKit.HasModel("KingJoustCrowd")) continue;
                    Vector3 crowdAt = At(x, z, land + JoustCrowdCentreY) + facing * new Vector3(JoustCrowdOffsetX, 0f, 0f);
                    var crowd = ArenaKit.Box(root, "Crowd", crowdAt, JoustCrowdSize, JoustCloth, facing, collider: false, art: "KingJoustCrowd");
                    JoustNoShadow(crowd);
                    rig.AddCrowd(crowd.transform);
                }
            }

            if (ArenaKit.HasModel("KingJoustTent"))
                foreach (float sz in new[] { -1f, 1f })
                    foreach (var (x, z) in new[] { (-30f, 96f), (-46f, 101f), (34f, 99f), (50f, 95f), (-14f, 104f), (12f, 97f) })
                    {
                        var turn = Quaternion.LookRotation(new Vector3(0f, 0f, -sz));
                        ArenaKit.Box(root, "CampTent", At(x, sz * z, land + 4.65f), new Vector3(8f, 9.3f, 8f), JoustCloth, turn, collider: false, art: "KingJoustTent");
                    }

            if (ArenaKit.HasModel("KingJoustLand"))
            {
                var ground = ArenaKit.Box(root, "Land", At(0f, 0f, land + JoustLandCentreY), JoustLandSize, JoustGrass, collider: false, art: "KingJoustLand");
                JoustNoShadow(ground);
            }

            if (ArenaKit.HasModel("KingJoustCloud"))
            {
                var sky = new GameObject("Clouds").transform;
                sky.SetParent(root, false);
                sky.position = center;
                var rnd = new System.Random(1187);
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI * 2f / 12f + (float)rnd.NextDouble() * 0.3f;
                    float r = 320f + (float)rnd.NextDouble() * 260f;
                    float y = 120f + (float)rnd.NextDouble() * 70f;
                    float scale = 0.7f + (float)rnd.NextDouble() * 0.8f;
                    var cloud = ArenaKit.Box(sky, "Cloud", center + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), JoustCloudSize * scale, Color.white,
                        Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f), collider: false, art: "KingJoustCloud");
                    JoustNoShadow(cloud);
                }
                rig.SetClouds(sky);
            }
        }

        static void JoustNoShadow(GameObject shape)
        {
            foreach (var r in shape.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}

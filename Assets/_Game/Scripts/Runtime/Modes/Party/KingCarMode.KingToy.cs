using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>"Oyuncak Odası": toy-room courtyard; a solid toy train runs a figure of eight (track within |z| &lt; 24) off the server's clock, see <see cref="KingToyRig"/>.
    /// Art: ArtSource/Maps/_build/KingToy.py (a part made at world numbers lands at world numbers).</summary>
    public partial class KingCarMode
    {
        const string KingToyName = "Oyuncak Odası";

        const float ToySink = 0.01f;
        const float ToyTier = 2.01f;            // a block's height in a stack: 1 cm over the one under it
        const float ToyRoomTop = 44f;
        const float ToyBedClear = 5.2f;         // the bed's lowest edge, the duvet's hem (the model's slats start at 5.4)
        const float ToyBedTop = 8f;
        const float ToyRugX = 37f, ToyRugHalfX = 10.5f, ToyRugHalfZ = 10f;
        const float ToyRugFloorTop = 0.1f;      // what the tyres meet inside the rim: the rug's layers run from 0.05 to 0.14

        static readonly Color ToyWood = new(0.69f, 0.478f, 0.271f);
        static readonly Color ToyPlastic = new(0.91f, 0.894f, 0.831f);
        static readonly Color ToyCloth = new(0.839f, 0.157f, 0.157f);
        static readonly Color ToyGreen = new(0.243f, 0.541f, 0.282f);

        static readonly string[] ToyBlocks = { "KingToyBlockRed", "KingToyBlockBlue", "KingToyBlockYellow", "KingToyBlockGreen" };
        static readonly Color[] ToyBlockColors =
        {
            new(0.839f, 0.157f, 0.157f), new(0.165f, 0.373f, 0.659f), new(0.98f, 0.851f, 0.251f), ToyGreen,
        };

        // down the middle line, under the bed and across the rugs (each rug's block is gone round by the half list)
        static readonly (float x, float z)[] KingToyRoadPoints =
        {
            (0f, 0f), (-8f, 0f), (8f, 0f), (-20f, 0f), (20f, 0f), (-28f, 0f), (28f, 0f), (-46f, 0f), (46f, 0f), (-56f, 0f), (56f, 0f),
        };

        static readonly (float x, float z)[] KingToyHalfPoints =
        {
            (0f, 15f), (0f, 26f), (0f, 33f), (0f, 40f),
            (-15f, 15f), (15f, 15f), (-22f, 14f), (22f, 14f),
            (-16f, 26f), (16f, 26f), (-28f, 30f), (28f, 30f),
            (-43f, 30f), (43f, 30f), (-44f, 40f), (44f, 40f), (-24f, 42f), (24f, 42f),
            (-56f, 30f), (56f, 30f), (-55f, 12f), (55f, 12f),
            (-37f, 13f), (37f, 13f),
        };

        void BuildKingToy()
        {
            root = ArenaKit.Root("KingToy");
            var holder = new GameObject("ToyRig");
            holder.transform.SetParent(root, false);
            holder.transform.position = center;
            var rig = holder.AddComponent<KingToyRig>();

            ArenaKit.Box(root, "Floor", At(0f, 0f, -0.5f), new Vector3(HalfX * 2f + 4f, 1f, HalfZ * 2f + 4f), ToyWood, art: "KingToyFloor");
            ToyRoom(rig);
            foreach (float s in new[] { -1f, 1f }) ToyCastle(s);
            ToyBed(rig);
            foreach (float s in new[] { -1f, 1f }) ToyRug(s);
            ToyBlockTowers();
            ToyArch();
            ToyProps(rig);
            ToyTrain(rig);

            // evening: low orange sun through the window on the +x wall; the dusk colour only shows if a camera looks past the walls
            var air = new GameObject("Atmosphere");
            air.transform.SetParent(root, false);
            air.transform.position = center;
            air.AddComponent<DriftAtmosphere>().Within(500f).ClearToSky()
                .Configure(new Vector3(20f, -90f, 0f), new Color(1f, 0.67f, 0.42f), 1.05f, new Color(0.42f, 0.29f, 0.25f), 0.0009f,
                    new Color(0.14f, 0.12f, 0.22f), new Color(0.62f, 0.5f, 0.56f), new Color(1f, 0.76f, 0.54f), new Color(0.52f, 0.36f, 0.26f), 1f);
        }

        // walls (skirting 2 cm behind their faces) and a ceiling; no sun shadow, the light comes in through them
        void ToyRoom(KingToyRig rig)
        {
            const float thick = 2f;
            float height = ToyRoomTop + thick;
            foreach (float s in new[] { -1f, 1f })
            {
                ToySolid("RoomWall", At(s * (HalfX + thick * 0.5f), 0f, height * 0.5f), new Vector3(thick, height, (HalfZ + thick) * 2f));
                ToySolid("RoomWall", At(0f, s * (HalfZ + thick * 0.5f), height * 0.5f), new Vector3((HalfX + thick) * 2f, height, thick));
            }
            ToySolid("Ceiling", At(0f, 0f, ToyRoomTop + thick * 0.5f), new Vector3((HalfX + thick) * 2f, thick, (HalfZ + thick) * 2f));

            ToyNoShadow(ToyProp("Room", At(0f, 0f, 22f), new Vector3(121.2f, 44f, 171.2f), "KingToyRoom"));

            foreach (float s in new[] { -1f, 1f })
            {
                if (!ArenaKit.HasModel("KingToyCurtain")) continue;
                var hinge = new GameObject("CurtainHinge").transform;
                hinge.SetParent(root, false);
                hinge.position = At(59.7f, s * 25.1f, 41.6f);
                var cloth = ArenaKit.Box(hinge, "Curtain", hinge.position + new Vector3(-0.5f, -13f, 0f), new Vector3(1f, 26f, 10f), ToyCloth, collider: false, art: "KingToyCurtain");
                ToyNoShadow(cloth);
                rig.AddCurtain(hinge, s);
            }
        }

        void ToyCastle(float s)
        {
            float front = s * (HalfZ - 23f), back = s * HalfZ;
            // The model is made for +z: its front wall 72 - 10 = 62 out. Mavi's stands as made, Kırmızı's turned half round.
            var turn = s < 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            ToyProp("Castle", At(0f, s * 71.74f, 12f), new Vector3(47.2f, 24f, 26.68f), s < 0f ? "KingToyCastleRed" : "KingToyCastleBlue", turn);

            foreach (float sx in new[] { -1f, 1f })
            {
                ToySolid("CastleWall", At(sx * 20f, s * 74.5f, 3.5f), new Vector3(1.5f, 7f, 21f));
                ToySolid("CastleWall", At(sx * 12.5f, front, 3.5f), new Vector3(9f, 7f, 1.5f));
                ToySolid("GatePost", At(sx * 7.5f, front, 4.5f), new Vector3(1f, 9f, 2.1f));
                ToySolidRound("Tower", At(sx * 20f, front, 6f), 6f, 12f);
            }

            var facing = Quaternion.LookRotation(new Vector3(0f, 0f, -s));
            string banner = s < 0f ? "KingBannerRed" : "KingBannerBlue";
            Color color = s < 0f ? (Color)Red : Blue;
            foreach (float x in new[] { -10f, 10f })
                ArenaKit.Box(root, "Banner", At(x, front - s * 0.9f, 3.5f), new Vector3(2f, 4f, 0.2f), color, facing, collider: false, art: banner);
            ArenaKit.Box(root, "Throne", At(0f, back - s * 4f, 1.25f), new Vector3(3f, 2.5f, 2f), Gold, facing, art: "KingThrone");
        }

        // legs at the corners only, so the field's road (and the train's) is clear under it
        void ToyBed(KingToyRig rig)
        {
            ToyProp("Bed", At(0f, 0f, ToyBedTop * 0.5f), new Vector3(24f, ToyBedTop, 30f), "KingToyBed");
            float height = ToyBedTop - ToyBedClear;
            ToySolid("BedTop", At(0f, 0f, ToyBedClear + height * 0.5f), new Vector3(24f, height, 30f));
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    ToySolidRound("BedLeg", At(sx * 10.5f, sz * 13.5f, ToyBedClear * 0.5f), 1.4f, ToyBedClear);

            if (!ArenaKit.HasModel("KingToyMobile")) return;
            // rod's top pokes through the ceiling; the model's box is off to one side of the rod
            var hinge = new GameObject("MobileHinge").transform;
            hinge.SetParent(root, false);
            hinge.position = At(0f, 0f, 22.1f);
            var mobile = ArenaKit.Box(hinge, "Mobile", hinge.position + new Vector3(1.05f, 11.071f, 0f), new Vector3(29.037f, 21.859f, 32.2f), ToyPlastic, collider: false, art: "KingToyMobile");
            SurfaceLibrary.AttachToObject(mobile);
            rig.AddSpinner(hinge, 11f);
        }

        void ToyRug(float s)
        {
            float x = s * ToyRugX;
            ToyNoShadow(ArenaKit.Box(root, "Rug", At(x, 0f, 0.125f), new Vector3(ToyRugHalfX * 2f, 0.25f, ToyRugHalfZ * 2f), ToyCloth, collider: false, art: "KingToyRug"));

            // rim arc 1.5 m wide, 0.25 high, crest 0.75 in: top of a round bar 1.25 m in radius, axis 1 m under the floor
            const float radius = 1.25f, axis = -1f, crest = 0.75f;
            foreach (float side in new[] { -1f, 1f })
            {
                ToyRimBar(At(x, side * (ToyRugHalfZ - crest), axis), 0, ToyRugHalfX * 2f - crest * 2f, radius);
                ToyRimBar(At(x + side * (ToyRugHalfX - crest), 0f, axis), 2, ToyRugHalfZ * 2f - crest * 2f, radius);
            }
            // floor inside the rim as high as the rug's layers; starts under the rim's slope
            const float inset = 1.2f;
            ToySolid("RugFloor", At(x, 0f, ToyRugFloorTop - 0.5f), new Vector3((ToyRugHalfX - inset) * 2f, 1f, (ToyRugHalfZ - inset) * 2f));

            ToyBlock(x, 0f, 0, 2, 12f, ToyRugFloorTop);
            ToyBlock(x, 0f, 1, 1, -6f, ToyRugFloorTop);
        }

        void ToyRimBar(Vector3 at, int direction, float between, float radius)
        {
            var bar = new GameObject("RugRim");
            bar.transform.SetParent(root, false);
            bar.transform.position = at;
            var capsule = bar.AddComponent<CapsuleCollider>();
            capsule.direction = direction;
            capsule.radius = radius;
            capsule.height = between + radius * 2f;
        }

        // 2 x 2 x 2 block in a stack, turned a little so no two sides share a plane; tier 0 stands on baseY
        void ToyBlock(float x, float z, int tier, int colour, float turn, float baseY = 0f)
        {
            int c = Mathf.Abs(colour) % ToyBlocks.Length;
            ArenaKit.Box(root, "Block", At(x, z, baseY + tier * ToyTier + 1f - ToySink), new Vector3(2f, 2f, 2f), ToyBlockColors[c], Quaternion.Euler(0f, turn, 0f), art: ToyBlocks[c]);
        }

        void ToyStack(float x, float z, int tiers, int colour)
        {
            for (int k = 0; k < tiers; k++)
                ToyBlock(x, z, k, colour + k, ToyTurn(x, z, k));
        }

        // turn never above 8 degrees: a stack's solids stay within 1.15 m of its axis (bot road points were checked)
        static float ToyTurn(float x, float z, int k) => Mathf.Repeat(Mathf.Abs(x * 7f + z * 13f) + k * 5.3f, 16f) - 8f;

        // blocks side by side along x, 2.3 m apart (corners still miss when turned fully), each its own height
        void ToyRow(float x, float z, int colour, params int[] tiers)
        {
            for (int i = 0; i < tiers.Length; i++)
                ToyStack(x + (i - (tiers.Length - 1) * 0.5f) * 2.3f, z, tiers[i], colour + i);
        }

        void ToyBlockTowers()
        {
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    int c = (sx > 0f ? 0 : 1) + (sz > 0f ? 0 : 2);
                    ToyStack(sx * 11f, sz * 22f, 4, c);
                    ToyRow(sx * 21f, sz * 33f, c + 1, 2, 3, 2);
                    ToyStack(sx * 37f, sz * 33.5f, 5, c + 2);
                    ToyRow(sx * 50f, sz * 34f, c + 3, 3, 2);
                    ToyRow(sx * 30f, sz * 46f, c, 1, 2, 1);
                    ToyStack(sx * 30.85f, sz * 69.85f, 3, c + 1);
                    ToyStack(sx * 33.15f, sz * 69.85f, 2, c + 2);
                    ToyStack(sx * 30.85f, sz * 72.15f, 2, c + 3);
                    ToyStack(sx * 33.15f, sz * 72.15f, 1, c);
                }
        }

        // arch on the middle line in front of each castle: two stacks and a bar over the road, 7 m wide, 6 high
        void ToyArch()
        {
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float x in new[] { -4.6f, 4.6f })
                    for (int k = 0; k < 3; k++)
                        ToyBlock(x, s * 33f, k, k + (x > 0f ? 0 : 1), (k - 1) * 4f);
                ArenaKit.Box(root, "ArchBar", At(0f, s * 33f, 3f * ToyTier + 0.5f), new Vector3(11f, 1f, 2.424f), ToyCloth, art: "KingToyPlank");
            }
        }

        void ToyProps(KingToyRig rig)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                // floor lamp shade (8 m round) stays inside the room; only the foot is solid
                Vector3 lamp = At(s * 51f, -s * 76f);
                ToyProp("Lamp", lamp + Vector3.up * (17.8f - ToySink), new Vector3(16f, 35.6f, 16f), "KingToyLamp");
                ToySolidRound("LampFoot", lamp + Vector3.up, 6f, 2f);
                ToyLamp(lamp + Vector3.up * 27f, 95f, 3.2f);

                Vector3 teddy = At(s * 55f, s * 60f);
                var look = Quaternion.LookRotation(new Vector3(-s * 55f, 0f, -s * 60f));
                ToyProp("Teddy", teddy + look * new Vector3(0f, 5.5f - ToySink, 0.537f), new Vector3(8.7f, 11f, 7.073f), "KingToyTeddy", look);
                ToySolidRound("TeddyBody", teddy + Vector3.up * 4.5f, 7.6f, 9f);
                foreach (float side in new[] { -1f, 1f })
                    ToySolidRound("TeddyFoot", teddy + look * new Vector3(side * 2.4f, 1.05f, 2.4f), 2.5f, 2.1f);

                ArenaKit.Box(root, "Books", At(-s * 55f + 0.006f, s * 60f, 3.026f - ToySink), new Vector3(9.812f, 6.052f, 13.6f), ToyCloth, art: "KingToyBooks");

                if (ArenaKit.HasModel("KingToyTop"))
                {
                    Vector3 tip = At(s * 38f, s * 42f);
                    var hinge = new GameObject("TopHinge").transform;
                    hinge.SetParent(root, false);
                    hinge.position = tip;
                    var top = ArenaKit.Box(hinge, "Top", tip + Vector3.up * 2.5f, new Vector3(5f, 5f, 5f), ToyCloth, collider: false, art: "KingToyTop");
                    SurfaceLibrary.AttachToObject(top);
                    rig.AddTop(hinge, 300f * s);
                }
                ToySolidRound("TopSolid", At(s * 38f, s * 42f, 2.5f), 3.4f, 5f);
            }
            ToyLamp(At(0f, 0f, 30f), 80f, 1.6f);
        }

        void ToyLamp(Vector3 at, float range, float level)
        {
            var glow = new GameObject("ToyLampLight");
            glow.transform.SetParent(root, false);
            glow.transform.position = at;
            var light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.78f, 0.5f);
            light.range = range;
            light.intensity = level;
            light.shadows = LightShadows.None;
        }

        // track is looks only, low enough to drive over; engine and two wagons are a kinematic body each, as big as their models
        void ToyTrain(KingToyRig rig)
        {
            ToyNoShadow(ToyProp("Track", At(0f, -0.002f, 0.0775f), new Vector3(110.991f, 0.155f, 46.965f), "KingToyTrack"));

            var engine = ToyCarriage("Engine", new Vector3(2f, 2f, 10f), ToyGreen, "KingToyTrain");
            rig.AddCarriage(engine, 0f, 3.3f, 1f);
            rig.AddCarriage(ToyCarriage("Wagon", new Vector3(2f, 1.9f, 6f), ToyCloth, "KingToyWagonA"), 8.5f, 2f, 0.95f);
            rig.AddCarriage(ToyCarriage("Wagon", new Vector3(2f, 1.9f, 6f), ToyCloth, "KingToyWagonB"), 15f, 2f, 0.95f);

            if (!ArenaKit.HasModel("KingToyPuff")) return;
            var steam = new GameObject("Steam").transform;
            steam.SetParent(root, false);
            rig.SetFunnel(engine.transform, new Vector3(0f, 1.1f, 3f));
            for (int i = 0; i < KingToyRig.Puffs; i++)
            {
                var puff = ArenaKit.Box(steam, "Puff", At(0f, 0f, -5f), Vector3.one, ToyPlastic, collider: false, art: "KingToyPuff");
                ToyNoShadow(puff);
                SurfaceLibrary.AttachToObject(puff);
                rig.AddPuff(puff.transform);
            }
        }

        Rigidbody ToyCarriage(string name, Vector3 size, Color color, string art)
        {
            var shape = ArenaKit.Box(root, name, At(0f, 0f, size.y * 0.5f), size, color, art: art);
            SurfaceLibrary.AttachToObject(shape);
            var body = shape.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            return body;
        }

        // looks-only piece, left out if its model is missing (a box this size would hide half the room)
        GameObject ToyProp(string name, Vector3 at, Vector3 size, string art, Quaternion? turn = null)
        {
            if (!ArenaKit.HasModel(art)) return null;
            return ArenaKit.Box(root, name, at, size, ToyPlastic, turn, collider: false, art: art);
        }

        void ToySolid(string name, Vector3 at, Vector3 size)
        {
            var solid = new GameObject(name);
            solid.transform.SetParent(root, false);
            solid.transform.position = at;
            solid.AddComponent<BoxCollider>().size = size;
        }

        // round solid with no art: the primitive cylinder as a convex collider (a capsule lets a car under the foot, a box sticks out)
        void ToySolidRound(string name, Vector3 at, float diameter, float height)
        {
            var round = ArenaKit.Cylinder(root, name, at, diameter, height, ToyPlastic);
            round.GetComponent<Renderer>().enabled = false;
            var solid = round.AddComponent<MeshCollider>();
            solid.sharedMesh = round.GetComponent<MeshFilter>().sharedMesh;
            solid.convex = true;
        }

        static void ToyNoShadow(GameObject shape)
        {
            if (!shape) return;
            foreach (var r in shape.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
